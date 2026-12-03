using System.Globalization;

namespace ObsidianMM.Infrastructure.Database;

/// <summary>
/// Every key used in the Settings table, in one place so two features can never pick the same key by accident.
/// Keys are <c>area.name</c> in lower case. Renaming a key loses the stored value, so add a migration if one must change.
/// </summary>
internal static class SettingKeys
{
    /// <summary>Install mode (Safe Install, Smart Auto, Advanced Manual).</summary>
    public const string InstallMode = "install.mode";

    /// <summary>Security profile (Balanced, Maximum).</summary>
    public const string InstallSecurity = "install.security";

    /// <summary>"1" when saves are backed up before a launch from Diagnostics.</summary>
    public const string BackupSavesBeforeLaunch = "saves.backup_before_launch";

    /// <summary>Id of the installation every page works on.</summary>
    public const string ActiveInstallation = "games.active_installation";

    /// <summary>"1" when automatic daily update checks are on.</summary>
    public const string AutomaticUpdateChecks = "updates.automatic";

    /// <summary>Time of the last update check.</summary>
    public const string UpdatesLastChecked = "updates.last_checked";

    /// <summary>JSON list of mod versions to bring back when Vanilla Mode is turned off, per installation.</summary>
    public static string VanillaSet(long installationId) => string.Create(CultureInfo.InvariantCulture, $"vanilla.{installationId}");

    /// <summary>Prefix of the My Mods filter and sort per installation ("mymods.view.3" = "Enabled;Name").</summary>
    public const string ModListViewPrefix = "mymods.view.";

    /// <summary>Prefix of the theme kept for one game ("appearance.game_theme.wukong" = "crimson").</summary>
    public const string GameThemePrefix = "appearance.game_theme.";
}
