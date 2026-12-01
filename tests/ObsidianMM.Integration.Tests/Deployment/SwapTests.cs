using ObsidianMM.Deployment;

namespace ObsidianMM.Integration.Tests.Deployment;

/// <summary>
/// S01 / RISK-001: a folder or file swapped between ObsidianMM's safety checks and its write, the way another program
/// could, must never make ObsidianMM write or delete anything outside the mods folder. Windows only (junctions and hard
/// links); temporary fixture folders only.
/// </summary>
public sealed class SwapTests : DeploymentFixture
{
    private const string Sub = DeployRoot + @"\Sub";
    private const string ModA = DeployRoot + @"\ModA_P.pak";
    private const string ModB = Sub + @"\ModB_P.pak";

    [Theory]
    [InlineData(FaultPoint.BeforeWrite)]
    [InlineData(FaultPoint.AfterTempWrite)]
    public void Folder_swapped_for_a_junction_during_a_write_cannot_redirect_it(FaultPoint point)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var outside = Path.Combine(Root, "Outside");
        Directory.CreateDirectory(outside);
        var swap = new SwapAt(point, () =>
        {
            Directory.Move(Full(Sub), Full(Sub) + ".aside");
            RunCmd($"mklink /J \"{Full(Sub)}\" \"{outside}\"");
        });
        var coordinator = Coordinator(swap);
        var plan = coordinator.PlanInstall(Installation, DeployRoot, [Staged(ModB, "mod B content")]);

        var error = Record.Exception(() => coordinator.Execute(plan));

        try
        {
            Assert.True(swap.Fired);
            Assert.Empty(Directory.GetFileSystemEntries(outside)); // nothing was written outside the mods folder
            Assert.NotNull(swap.Refused); // Windows refused to move the folder while ObsidianMM was writing into it
            Assert.Null(error);
            Assert.Equal("mod B content", File.ReadAllText(Full(ModB)));
        }
        finally
        {
            var sub = new DirectoryInfo(Full(Sub));
            if (sub.Exists && SafeFiles.IsLink(sub))
            {
                Directory.Delete(sub.FullName); // removes only the junction, never its target
            }
        }
    }

    [Fact]
    public void Hard_link_placed_at_the_target_before_a_write_leaves_the_other_file_alone()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var victim = Path.Combine(Root, "victim.pak");
        File.WriteAllText(victim, "not ours");
        var swap = new SwapAt(FaultPoint.BeforeWrite, () => RunCmd($"mklink /H \"{Full(ModA)}\" \"{victim}\""));
        var coordinator = Coordinator(swap);
        var plan = coordinator.PlanInstall(Installation, DeployRoot, [Staged(ModA, "mod A content")]);

        var error = Record.Exception(() => coordinator.Execute(plan));

        Assert.True(swap.Fired);
        Assert.Null(swap.Refused);
        Assert.IsType<DeploymentFailedException>(error); // the write is refused; the file that appeared is left for review
        Assert.Equal("not ours", File.ReadAllText(victim));
    }

    [Fact]
    public void Hard_link_swapped_in_before_a_delete_is_refused_and_the_other_file_kept()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var installed = Staged(ModA, "same content");
        var setup = Coordinator();
        setup.Execute(setup.PlanInstall(Installation, DeployRoot, [installed]));
        var victim = Path.Combine(Root, "victim.pak");
        File.WriteAllText(victim, "same content"); // identical bytes, so only the link count gives it away
        var swap = new SwapAt(FaultPoint.AfterIntent, () =>
        {
            File.Delete(Full(ModA));
            RunCmd($"mklink /H \"{Full(ModA)}\" \"{victim}\"");
        });
        var coordinator = Coordinator(swap);
        var plan = coordinator.PlanUninstall(Installation, DeployRoot, [installed.ModFileId]);

        var error = Record.Exception(() => coordinator.Execute(plan));

        Assert.True(swap.Fired);
        Assert.Null(swap.Refused);
        var failed = Assert.IsType<DeploymentFailedException>(error);
        Assert.True(failed.RolledBack);
        Assert.Equal("same content", File.ReadAllText(victim));
    }

    private static void RunCmd(string args)
    {
        var psi = new System.Diagnostics.ProcessStartInfo("cmd.exe", "/c " + args) { CreateNoWindow = true, UseShellExecute = false };
        using var p = System.Diagnostics.Process.Start(psi)!;
        p.WaitForExit();
        Assert.Equal(0, p.ExitCode);
    }

    /// <summary>Runs <paramref name="swap"/> once at the fault point, as another program would. Records whether Windows refused it.</summary>
    private sealed class SwapAt(FaultPoint point, Action swap) : IFaultInjector
    {
        public bool Fired { get; private set; }

        public Exception? Refused { get; private set; }

        public void Hit(FaultPoint p, int s)
        {
            if (Fired || p != point)
            {
                return;
            }

            Fired = true;
            try
            {
                swap();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Refused = ex;
            }
        }
    }
}
