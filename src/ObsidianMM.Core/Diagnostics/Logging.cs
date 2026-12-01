using System.Text.RegularExpressions;

namespace ObsidianMM.Core.Diagnostics;

public enum LogLevel
{
    Info,
    Warning,
    Error,
}

/// <summary>
/// The local log (Phase 17). Everything written is redacted first (<see cref="LogRedactor"/>) and stays on this PC: it is
/// never uploaded. Writing never throws; a log that cannot be written is skipped.
/// </summary>
public interface IAppLog
{
    void Write(LogLevel level, string area, string message);

    /// <summary>The newest lines (already redacted), oldest first.</summary>
    IReadOnlyList<string> ReadRecent(int maxLines);

    /// <summary>The folder the log files are in, to show the user.</summary>
    string Folder { get; }
}

public static class AppLogExtensions
{
    public static void Log(this IAppLog? log, LogLevel level, string area, string message) => log?.Write(level, area, message);

    public static void Info(this IAppLog? log, string area, string message) => log?.Write(LogLevel.Info, area, message);

    public static void Warn(this IAppLog? log, string area, string message) => log?.Write(LogLevel.Warning, area, message);

    public static void Error(this IAppLog? log, string area, string message, Exception? exception = null) =>
        log?.Write(LogLevel.Error, area, exception is null ? message : $"{message} ({exception.GetType().Name}: {exception.Message})");
}

/// <summary>What the redactor knows about this PC, so it can remove it.</summary>
public sealed record RedactionContext(string? UserName, string? UserProfile, string? MachineName)
{
    public static RedactionContext Current() => new(Environment.UserName, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.MachineName);
}

/// <summary>
/// Removes personal and secret data from text before it is logged or exported: the user's name, profile folder and PC
/// name; Steam IDs; e-mail addresses; API keys, tokens and signed-URL parameters; and the query part of every URL (Nexus
/// download links are signed there). Archive hashes, mod names and relative game paths are kept because they are needed to
/// diagnose problems and identify nothing personal.
/// </summary>
public static partial class LogRedactor
{
    public const string User = "<user>";
    public const string Secret = "<redacted>";

    public static string Redact(string? text, RedactionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var result = new string(text.Select(c => char.IsControl(c) && c is not '\t' ? ' ' : c).ToArray());

        // Secrets first, so a later rule cannot leave part of one behind.
        result = UrlQuery().Replace(result, m => m.Groups[1].Value + "?" + Secret);
        result = Bearer().Replace(result, "Bearer " + Secret);
        result = SecretParameter().Replace(result, m => m.Groups[1].Value + m.Groups[2].Value + Secret);
        result = Email().Replace(result, "<email>");
        result = SteamId().Replace(result, "<steam-id>");
        result = LongToken().Replace(result, m => LooksLikeToken(m.Value) ? Secret : m.Value);

        // This PC: profile folder, then any other C:\Users\<name>, then the bare user and machine names.
        if (!string.IsNullOrWhiteSpace(context.UserProfile))
        {
            result = Regex.Replace(result, Regex.Escape(context.UserProfile.TrimEnd('\\', '/')), "%USERPROFILE%", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
        }

        result = UsersFolder().Replace(result, m => m.Groups[1].Value + User);
        foreach (var (name, replacement) in new[] { (context.UserName, User), (context.MachineName, "<pc>") })
        {
            if (name is { Length: >= 3 })
            {
                result = Regex.Replace(result, $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(name)}(?![\p{{L}}\p{{N}}])", replacement, RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
            }
        }

        return result;
    }

    /// <summary>API keys and tokens mix upper case, lower case and digits; hashes are hex and names rarely mix all three.</summary>
    private static bool LooksLikeToken(string value) =>
        !value.All(Uri.IsHexDigit) && value.Any(char.IsUpper) && value.Any(char.IsLower) && value.Any(char.IsDigit);

    [GeneratedRegex(@"(?i)bearer\s+[^\s""']+", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex Bearer();

    [GeneratedRegex(@"(?i)\b(api[_-]?key|apikey|access[_-]?token|token|key|expires|signature|sig|secret|password|md5)(\s*[=:]\s*""?)[^&\s""',;]+", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex SecretParameter();

    [GeneratedRegex(@"(?i)\b((?:https?|nxm)://[^\s?""'<>]+)\?[^\s""'<>]*", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex UrlQuery();

    [GeneratedRegex(@"(?i)\b[a-z0-9._%+-]+@[a-z0-9.-]+\.[a-z]{2,}\b", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex Email();

    [GeneratedRegex(@"\b7656119\d{10}\b", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex SteamId();

    /// <summary>Long runs of token characters (API keys); <see cref="LooksLikeToken"/> decides.</summary>
    [GeneratedRegex(@"[A-Za-z0-9_\-+=]{32,}", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex LongToken();

    [GeneratedRegex(@"(?i)([a-z]:[\\/]+users[\\/]+)(?!<user>)[^\\/\s""']+", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex UsersFolder();
}
