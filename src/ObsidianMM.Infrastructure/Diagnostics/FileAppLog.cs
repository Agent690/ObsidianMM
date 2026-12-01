using System.Globalization;
using System.Text;
using ObsidianMM.Core.Diagnostics;

namespace ObsidianMM.Infrastructure.Diagnostics;

/// <summary>
/// Local, redacted, rotating text log in the private state folder (Phase 17): one file per day, at most
/// <see cref="MaxFileBytes"/> per file and <see cref="KeepFiles"/> files. Every line is redacted before it is written.
/// Nothing is ever sent anywhere. Writing failures are swallowed: logging must never break the app.
/// </summary>
public sealed class FileAppLog : IAppLog
{
    public const long MaxFileBytes = 5 * 1024 * 1024;
    public const int KeepFiles = 14;
    private const int MaxMessageLength = 4000;

    private readonly object _gate = new();
    private readonly RedactionContext _context;
    private readonly TimeProvider _time;

    public FileAppLog(string folder, RedactionContext? context = null, TimeProvider? time = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        Folder = folder;
        _context = context ?? RedactionContext.Current();
        _time = time ?? TimeProvider.System;
    }

    public string Folder { get; }

    public void Write(LogLevel level, string area, string message)
    {
        var now = _time.GetUtcNow();
        var text = LogRedactor.Redact(message, _context);
        if (text.Length > MaxMessageLength)
        {
            text = text[..MaxMessageLength] + " …";
        }

        var line = string.Create(CultureInfo.InvariantCulture,
            $"{now:yyyy-MM-ddTHH:mm:ss.fffZ} {Level(level),-5} [{LogRedactor.Redact(area, _context)}] {text}{Environment.NewLine}");
        lock (_gate)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                var path = Path.Combine(Folder, string.Create(CultureInfo.InvariantCulture, $"obsidianmm-{now:yyyyMMdd}.log"));
                if (File.Exists(path) && new FileInfo(path).Length >= MaxFileBytes)
                {
                    return; // Full for today: keep the beginning (the start of a problem) rather than rewrite it.
                }

                var isNew = !File.Exists(path);
                File.AppendAllText(path, line, new UTF8Encoding(false));
                if (isNew)
                {
                    Prune();
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A log that cannot be written is skipped.
            }
        }
    }

    public IReadOnlyList<string> ReadRecent(int maxLines)
    {
        if (maxLines <= 0)
        {
            return [];
        }

        lock (_gate)
        {
            try
            {
                var lines = new List<string>();
                foreach (var file in LogFiles().OrderByDescending(f => f.Name, StringComparer.Ordinal))
                {
                    using var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                    using var reader = new StreamReader(stream, Encoding.UTF8);
                    var fileLines = new List<string>();
                    while (reader.ReadLine() is { } line)
                    {
                        fileLines.Add(line);
                    }

                    lines.InsertRange(0, fileLines);
                    if (lines.Count >= maxLines)
                    {
                        break;
                    }
                }

                return lines.Count > maxLines ? lines[^maxLines..] : lines;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return [];
            }
        }
    }

    private IEnumerable<FileInfo> LogFiles() =>
        Directory.Exists(Folder)
            ? new DirectoryInfo(Folder).EnumerateFiles("obsidianmm-*.log").Where(f => (f.Attributes & FileAttributes.ReparsePoint) == 0)
            : [];

    private void Prune()
    {
        foreach (var old in LogFiles().OrderByDescending(f => f.Name, StringComparer.Ordinal).Skip(KeepFiles))
        {
            old.Delete();
        }
    }

    private static string Level(LogLevel level) => level switch
    {
        LogLevel.Warning => "WARN",
        LogLevel.Error => "ERROR",
        _ => "INFO",
    };
}

/// <summary>A log that keeps nothing (tests and tools).</summary>
public sealed class NullAppLog : IAppLog
{
    public static NullAppLog Instance { get; } = new();

    public string Folder => string.Empty;

    public void Write(LogLevel level, string area, string message)
    {
    }

    public IReadOnlyList<string> ReadRecent(int maxLines) => [];
}
