using Microsoft.Win32;
using ObsidianMM.Desktop.Platform;

namespace ObsidianMM.Desktop.Tests;

public sealed class NxmRegistrationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Registration_preserves_previous_values_and_leaves_a_new_owner_alone(bool changedOwner)
    {
        var fixture = $@"Software\ObsidianMM.NxmTests-{Guid.NewGuid():N}";
        var protocolPath = fixture + @"\nxm";
        var commandPath = protocolPath + @"\shell\open\command";
        try
        {
            const string previous = "\"%LOCALAPPDATA%\\Other.exe\" \"%1\"";
            using (var protocol = Registry.CurrentUser.CreateSubKey(protocolPath))
            using (var command = Registry.CurrentUser.CreateSubKey(commandPath))
            {
                protocol.SetValue("", "Other Manager");
                protocol.SetValue("Unrelated", "preserved");
                command.SetValue("", previous, RegistryValueKind.ExpandString);
            }

            var registration = new WindowsNxmProtocolRegistration(@"C:\App\ObsidianMM.exe", protocolPath, fixture + @"\backup");
            registration.Register();
            Assert.True(registration.IsOurs());

            const string newOwner = "\"New manager.exe\" \"%1\"";
            if (changedOwner)
            {
                using var newer = Registry.CurrentUser.OpenSubKey(commandPath, writable: true)!;
                newer.SetValue("", newOwner);
            }

            registration.Unregister();

            using var restored = Registry.CurrentUser.OpenSubKey(commandPath)!;
            using var root = Registry.CurrentUser.OpenSubKey(protocolPath)!;
            Assert.Equal("preserved", root.GetValue("Unrelated"));
            Assert.Equal(changedOwner ? newOwner : previous, registration.CurrentCommand());
            if (!changedOwner)
            {
                Assert.Equal(RegistryValueKind.ExpandString, restored.GetValueKind(""));
                Assert.Equal("Other Manager", root.GetValue(""));
                Assert.Null(root.GetValue("URL Protocol"));
            }
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(fixture, throwOnMissingSubKey: false);
        }
    }
}
