namespace ObsidianMM.Core.Archives;

/// <summary>
/// Classifies extracted files by extension. Extensions are a filter, not malware detection (THREAT_MODEL.md):
/// blocked types are kept out of staging entirely, and code types are flagged for separate review.
/// </summary>
public static class FileTypePolicy
{
    private static readonly HashSet<string> Blocked = new(StringComparer.OrdinalIgnoreCase)
    {
        // Installers and executables
        ".exe", ".msi", ".msix", ".msixbundle", ".msp", ".com", ".scr", ".pif", ".cpl", ".appx", ".appxbundle",
        // Scripts and script hosts
        ".bat", ".cmd", ".ps1", ".psm1", ".psd1", ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh", ".hta", ".sct",
        // Shortcuts, registry and system configuration
        ".lnk", ".url", ".reg", ".inf", ".msc", ".scf",
        // Other launchers
        ".jar", ".application", ".gadget", ".chm", ".iso", ".img", ".vhd", ".vhdx", ".appref-ms",
        ".settingcontent-ms", ".library-ms", ".search-ms", ".searchconnector-ms", ".appinstaller", ".diagcab",
    };

    private static readonly HashSet<string> GameLoadedCode = new(StringComparer.OrdinalIgnoreCase)
    {
        ".dll", ".asi", ".lua", ".luac",
    };

    public static FileRisk Classify(string relativePath)
    {
        ArgumentNullException.ThrowIfNull(relativePath);
        var name = relativePath[(relativePath.LastIndexOf('\\') + 1)..];
        var ext = Path.GetExtension(name);

        if (Blocked.Contains(ext))
        {
            return FileRisk.Blocked;
        }

        return GameLoadedCode.Contains(ext) ? FileRisk.GameLoadedCode : FileRisk.Data;
    }
}
