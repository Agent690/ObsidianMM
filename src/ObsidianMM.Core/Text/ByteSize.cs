using System.Globalization;

namespace ObsidianMM.Core.Text;

/// <summary>The one way sizes are shown to people (binary units, current culture).</summary>
public static class ByteSize
{
    /// <summary>Compact form for reports and lists: "512 B", "2 KB", "1.5 MB", "1.25 GB".</summary>
    public static string Format(long bytes) => bytes switch
    {
        < 1024 => string.Create(CultureInfo.CurrentCulture, $"{bytes} B"),
        < 1024 * 1024 => string.Create(CultureInfo.CurrentCulture, $"{bytes / 1024.0:0.#} KB"),
        < 1024L * 1024 * 1024 => string.Create(CultureInfo.CurrentCulture, $"{bytes / (1024.0 * 1024):0.#} MB"),
        _ => string.Create(CultureInfo.CurrentCulture, $"{bytes / (1024.0 * 1024 * 1024):0.##} GB"),
    };

    /// <summary>
    /// Fixed decimals for values that change while you watch (download progress), so the text does not jump in width:
    /// "20 KB", "5.0 MB", "1.25 GB".
    /// </summary>
    public static string FormatProgress(long bytes) => bytes switch
    {
        < 1024 => string.Create(CultureInfo.CurrentCulture, $"{bytes} B"),
        < 1024 * 1024 => string.Create(CultureInfo.CurrentCulture, $"{bytes / 1024.0:0} KB"),
        < 1024L * 1024 * 1024 => string.Create(CultureInfo.CurrentCulture, $"{bytes / (1024.0 * 1024):0.0} MB"),
        _ => string.Create(CultureInfo.CurrentCulture, $"{bytes / (1024.0 * 1024 * 1024):0.00} GB"),
    };
}
