using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ObsidianMM.Core.Deployment;

namespace ObsidianMM.Deployment;

/// <summary>One line of the journal. Unused fields are omitted.</summary>
public sealed record JournalRecord
{
    [JsonPropertyName("t")]
    public required string Type { get; init; }

    [JsonPropertyName("tx")]
    public long? TransactionId { get; init; }

    [JsonPropertyName("inst")]
    public long? InstallationId { get; init; }

    [JsonPropertyName("root")]
    public string? GameRoot { get; init; }

    [JsonPropertyName("deploy")]
    public string? DeployRoot { get; init; }

    [JsonPropertyName("hash")]
    public string? PlanHash { get; init; }

    [JsonPropertyName("seq")]
    public int? Seq { get; init; }

    [JsonPropertyName("action")]
    public StepAction? Action { get; init; }

    [JsonPropertyName("path")]
    public string? RelativePath { get; init; }

    [JsonPropertyName("pre")]
    public string? PreSha256 { get; init; }

    [JsonPropertyName("post")]
    public string? PostSha256 { get; init; }

    [JsonPropertyName("backup")]
    public string? BackupPath { get; init; }

    [JsonPropertyName("temp")]
    public Guid? TemporaryId { get; init; }

    [JsonPropertyName("note")]
    public string? Note { get; init; }
}

/// <summary>What a journal file says about one transaction, as far as it was written before any crash.</summary>
public sealed record JournalState(
    string FilePath,
    JournalRecord Begin,
    IReadOnlyList<JournalRecord> Intents,
    IReadOnlySet<int> Done,
    string? Terminal)
{
    /// <summary>Records that could not be read and were not the torn last line. Any steps they held are unknown.</summary>
    public int DamagedRecords { get; init; }

    public IReadOnlyDictionary<int, Guid> TemporaryFiles { get; init; } = new Dictionary<int, Guid>();

    /// <summary>
    /// Temporary file names journaled before anything was written to them, by step (CQA-03). Such a file may be missing,
    /// partial or complete; its random name, journaled first, is what proves it is ours. Recovery's own restores add
    /// names here too.
    /// </summary>
    public IReadOnlyDictionary<int, IReadOnlyList<Guid>> PlannedTemporaryFiles { get; init; } = new Dictionary<int, IReadOnlyList<Guid>>();
}

/// <summary>What could be read from a journal file, whether or not it has a "begin" record.</summary>
public sealed record JournalContents(JournalState? State, int ReadableRecords, int DamagedRecords);

/// <summary>
/// Durable write-ahead journal for filesystem changes (one file per transaction in <c>State\journal</c>).
/// Each record is one JSON line, flushed to disk before the change it describes is made. The database cannot
/// cover file operations, so after a crash this journal is what lets recovery undo exactly what happened.
/// </summary>
public sealed class DeploymentJournal
{
    public const string Extension = ".journal";
    public const string Begin = "begin";
    public const string Intent = "intent";
    public const string TemporaryPlanned = "temporary-planned";
    public const string TemporaryWritten = "temporary-written";
    public const string DoneType = "done";
    public const string Commit = "commit";
    public const string RolledBack = "rolledback";
    public const string Blocked = "blocked";

    private static readonly JsonSerializerOptions Options = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _directory;

    public DeploymentJournal(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        _directory = directory;
    }

    public string DirectoryPath => _directory;

    public string CompletedDirectory => Path.Combine(_directory, "completed");

    public string PathFor(long transactionId) =>
        Path.Combine(_directory, transactionId.ToString("D10", CultureInfo.InvariantCulture) + Extension);

    public void Append(long transactionId, JournalRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        Directory.CreateDirectory(_directory);
        var line = JsonSerializer.Serialize(record, Options) + "\n";
        using var stream = new FileStream(PathFor(transactionId), FileMode.Append, FileAccess.Write, FileShare.Read);
        stream.Write(Encoding.UTF8.GetBytes(line));
        stream.Flush(flushToDisk: true);
    }

    /// <summary>Active journals, including those that still need their terminal state recorded in the database.</summary>
    public IReadOnlyList<JournalState> ReadPending()
    {
        if (!Directory.Exists(_directory))
        {
            return [];
        }

        return Directory.EnumerateFiles(_directory, "*" + Extension, SearchOption.TopDirectoryOnly)
            .Order(StringComparer.Ordinal)
            .Select(Read)
            .Where(s => s is not null)
            .Select(s => s!)
            .ToList();
    }

    /// <summary>Reads a journal; null if it has no readable "begin" record (see <see cref="Inspect"/>).</summary>
    public JournalState? Read(string path) => Inspect(path).State;

    /// <summary>
    /// Reads every record that can be read. A torn last line (crash mid-write) is ignored. An unreadable line anywhere
    /// else is counted as damage and reading goes on, so records after it are still seen (S02, BUG-002).
    /// </summary>
    public JournalContents Inspect(string path)
    {
        var text = File.ReadAllText(path, Encoding.UTF8);
        var lines = text.Split('\n');
        if (!text.EndsWith('\n'))
        {
            lines = lines[..^1]; // incomplete final record
        }

        JournalRecord? begin = null;
        var intents = new List<JournalRecord>();
        var done = new HashSet<int>();
        var temporaryFiles = new Dictionary<int, Guid>();
        var plannedTemporaryFiles = new Dictionary<int, List<Guid>>();
        string? terminal = null;
        int readable = 0, damaged = 0;

        var records = lines.Where(l => l.Length > 0).ToList();
        for (var i = 0; i < records.Count; i++)
        {
            JournalRecord? record;
            try
            {
                record = JsonSerializer.Deserialize<JournalRecord>(records[i], Options);
            }
            catch (JsonException)
            {
                record = null;
            }

            if (record is null)
            {
                if (i < records.Count - 1)
                {
                    damaged++; // The last line may be torn by a crash; anything earlier is damage.
                }

                continue;
            }

            readable++;
            switch (record.Type)
            {
                case Begin:
                    begin = record;
                    break;
                case Intent when record.Seq is not null:
                    intents.Add(record);
                    break;
                case TemporaryPlanned when record.Seq is int plannedStep && record.TemporaryId is Guid plannedId:
                    if (!plannedTemporaryFiles.TryGetValue(plannedStep, out var names))
                    {
                        plannedTemporaryFiles[plannedStep] = names = [];
                    }

                    names.Add(plannedId);
                    break;
                case TemporaryWritten when record.Seq is int temporaryStep && record.TemporaryId is Guid temporaryId:
                    temporaryFiles[temporaryStep] = temporaryId;
                    break;
                case DoneType when record.Seq is int seq:
                    done.Add(seq);
                    break;
                case Commit or RolledBack or Blocked:
                    terminal = record.Type;
                    break;
            }
        }

        var state = begin is null ? null : new JournalState(path, begin, intents, done, terminal)
        {
            DamagedRecords = damaged,
            TemporaryFiles = temporaryFiles,
            PlannedTemporaryFiles = plannedTemporaryFiles.ToDictionary(kv => kv.Key, kv => (IReadOnlyList<Guid>)kv.Value),
        };
        return new JournalContents(state, readable, damaged);
    }

    /// <summary>Moves a finished journal out of the pending folder, keeping it for diagnostics.</summary>
    public void Complete(long transactionId)
    {
        var path = PathFor(transactionId);
        if (!File.Exists(path))
        {
            return;
        }

        Directory.CreateDirectory(CompletedDirectory);

        // BUG-033: after a database restore a number can come back; an earlier completed journal is never replaced.
        var destination = Path.Combine(CompletedDirectory, Path.GetFileName(path));
        if (File.Exists(destination))
        {
            destination = Path.Combine(CompletedDirectory,
                Path.GetFileNameWithoutExtension(path) + "-" + Guid.NewGuid().ToString("N") + Path.GetExtension(path));
        }

        File.Move(path, destination);
    }
}
