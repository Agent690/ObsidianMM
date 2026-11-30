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

    [JsonPropertyName("note")]
    public string? Note { get; init; }
}

/// <summary>What a journal file says about one transaction, as far as it was written before any crash.</summary>
public sealed record JournalState(
    string FilePath,
    JournalRecord Begin,
    IReadOnlyList<JournalRecord> Intents,
    IReadOnlySet<int> Done,
    string? Terminal);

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

    /// <summary>Journals that never reached commit, rolled-back or blocked-and-acknowledged state.</summary>
    public IReadOnlyList<JournalState> ReadPending()
    {
        if (!Directory.Exists(_directory))
        {
            return [];
        }

        return Directory.EnumerateFiles(_directory, "*" + Extension, SearchOption.TopDirectoryOnly)
            .Order(StringComparer.Ordinal)
            .Select(Read)
            .Where(s => s is not null && s.Terminal is not (Commit or RolledBack))
            .Select(s => s!)
            .ToList();
    }

    /// <summary>Reads a journal. A torn last line (crash mid-write) is ignored; anything earlier is trusted.</summary>
    public JournalState? Read(string path)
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
        string? terminal = null;

        foreach (var line in lines.Where(l => l.Length > 0))
        {
            JournalRecord? record;
            try
            {
                record = JsonSerializer.Deserialize<JournalRecord>(line, Options);
            }
            catch (JsonException)
            {
                break; // Corruption: stop at the last good record.
            }

            switch (record?.Type)
            {
                case Begin:
                    begin = record;
                    break;
                case Intent when record.Seq is not null:
                    intents.Add(record);
                    break;
                case DoneType when record.Seq is int seq:
                    done.Add(seq);
                    break;
                case Commit or RolledBack or Blocked:
                    terminal = record.Type;
                    break;
            }
        }

        return begin is null ? null : new JournalState(path, begin, intents, done, terminal);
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
        File.Move(path, Path.Combine(CompletedDirectory, Path.GetFileName(path)), overwrite: true);
    }
}
