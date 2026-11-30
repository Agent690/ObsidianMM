using ObsidianMM.Core.Deployment;
using ObsidianMM.Deployment;

namespace ObsidianMM.Integration.Tests.Deployment;

public sealed class DeploymentTests : DeploymentFixture
{
    private const string ModA = @"b1\Content\Paks\~mods\ModA_P.pak";
    private const string ModB = @"b1\Content\Paks\~mods\Sub\ModB_P.pak";
    private const string ModC = @"b1\Content\Paks\~mods\ModC_P.utoc";

    private DeploymentFile[] ThreeFiles() =>
    [
        Staged(ModA, "mod A content"),
        Staged(ModB, "mod B content"),
        Staged(ModC, "mod C content"),
    ];

    [Fact]
    public void Install_writes_verified_files_records_owners_and_closes_the_journal()
    {
        var files = ThreeFiles();
        var coordinator = Coordinator();

        var plan = coordinator.PlanInstall(Installation, DeployRoot, files);
        var result = coordinator.Execute(plan);

        Assert.Equal(3, result.FilesWritten);
        foreach (var f in files)
        {
            Assert.Equal(File.ReadAllText(f.SourcePath), File.ReadAllText(Full(f.RelativePath)));
        }

        Assert.Equal(3, OwnerRows());
        Assert.Equal(TransactionState.Committed, Store.GetState(result.TransactionId));
        Assert.Empty(Journal.ReadPending());
        Assert.Equal("installed by hand, not by ObsidianMM", File.ReadAllText(Full(@"b1\Content\Paks\~mods\UserOwn_P.pak")));
        Assert.DoesNotContain(Snapshot().Keys, k => k.EndsWith(".tmp", StringComparison.Ordinal));
    }

    [Fact]
    public void Uninstall_removes_only_managed_files_and_keeps_a_verified_backup()
    {
        var files = ThreeFiles();
        var coordinator = Coordinator();
        coordinator.Execute(coordinator.PlanInstall(Installation, DeployRoot, files));

        var plan = coordinator.PlanUninstall(Installation, DeployRoot, files.Select(f => f.ModFileId).ToList());
        var result = coordinator.Execute(plan);

        Assert.Equal(3, result.FilesRemoved);
        Assert.All(files, f => Assert.False(File.Exists(Full(f.RelativePath))));
        Assert.True(File.Exists(Full(@"b1\Content\Paks\~mods\UserOwn_P.pak")));
        Assert.Equal(0, OwnerRows());
        Assert.Equal(3, Directory.GetFiles(Paths.BackupsDirectory, "*.bak", SearchOption.AllDirectories).Length);
    }

    [Fact]
    public void Preview_lists_exact_changes_without_touching_the_disk()
    {
        var before = Snapshot();

        var plan = Coordinator().PlanInstall(Installation, DeployRoot, ThreeFiles());

        Assert.Equal(3, plan.Steps.Count);
        Assert.All(plan.Steps, s => Assert.Equal(StepAction.Add, s.Action));
        Assert.Equal(64, plan.PlanHash.Length);
        AssertSameFolder(before, Snapshot());
    }

    [Fact]
    public void Unmanaged_file_is_never_overwritten()
    {
        var file = Staged(@"b1\Content\Paks\~mods\UserOwn_P.pak", "different");

        var ex = Assert.Throws<DeploymentRefusedException>(() => Coordinator().PlanInstall(Installation, DeployRoot, [file]));
        Assert.Equal(RefusalReason.UnmanagedCollision, ex.Reason);
    }

    [Theory]
    [InlineData(@"b1\Binaries\Win64\dwmapi.dll")]
    [InlineData(@"b1\Content\Paks\pakchunk0-Windows.pak")]
    [InlineData(@"b1\Saved\SaveGames\slot0.sav")]
    public void Targets_outside_the_mods_folder_are_refused(string target)
    {
        var ex = Assert.Throws<DeploymentRefusedException>(() =>
            Coordinator().PlanInstall(Installation, DeployRoot, [Staged(target, "x")]));
        Assert.Equal(RefusalReason.OutsideDeployRoot, ex.Reason);
    }

    [Theory]
    [InlineData(@"b1\Content\Paks\~mods\..\..\..\Binaries\evil.dll")]
    [InlineData(@"b1\Content\Paks\~mods\con.pak")]
    [InlineData(@"C:\Windows\evil.dll")]
    public void Unsafe_targets_are_refused(string target)
    {
        var ex = Assert.Throws<DeploymentRefusedException>(() =>
            Coordinator().PlanInstall(Installation, DeployRoot, [Staged(target, "x")]));
        Assert.Equal(RefusalReason.UnsafeTarget, ex.Reason);
    }

    [Fact]
    public void Identical_shared_file_gains_an_owner_and_stays_until_the_last_owner_leaves()
    {
        var coordinator = Coordinator();
        var a = Staged(ModA, "shared bytes");
        var b = Staged(ModA, "shared bytes");
        coordinator.Execute(coordinator.PlanInstall(Installation, DeployRoot, [a]));

        var planB = coordinator.PlanInstall(Installation, DeployRoot, [b]);
        Assert.Equal(StepAction.AddOwner, Assert.Single(planB.Steps).Action);
        coordinator.Execute(planB);
        Assert.Equal(2, OwnerRows());

        var removeA = coordinator.PlanUninstall(Installation, DeployRoot, [a.ModFileId]);
        Assert.Equal(StepAction.RemoveOwner, Assert.Single(removeA.Steps).Action);
        coordinator.Execute(removeA);
        Assert.True(File.Exists(Full(ModA)));

        coordinator.Execute(coordinator.PlanUninstall(Installation, DeployRoot, [b.ModFileId]));
        Assert.False(File.Exists(Full(ModA)));
        Assert.Equal(0, OwnerRows());
    }

    [Fact]
    public void Different_content_for_an_owned_path_is_refused()
    {
        var coordinator = Coordinator();
        coordinator.Execute(coordinator.PlanInstall(Installation, DeployRoot, [Staged(ModA, "first")]));

        var ex = Assert.Throws<DeploymentRefusedException>(() =>
            coordinator.PlanInstall(Installation, DeployRoot, [Staged(ModA, "second")]));
        Assert.Equal(RefusalReason.ConflictingOwner, ex.Reason);
    }

    [Fact]
    public void Drifted_managed_file_is_not_deleted_or_overwritten()
    {
        var coordinator = Coordinator();
        var a = Staged(ModA, "original");
        coordinator.Execute(coordinator.PlanInstall(Installation, DeployRoot, [a]));
        File.WriteAllText(Full(ModA), "edited by the user");

        var ex = Assert.Throws<DeploymentRefusedException>(() => coordinator.PlanUninstall(Installation, DeployRoot, [a.ModFileId]));
        Assert.Equal(RefusalReason.ManagedDrift, ex.Reason);
        Assert.Equal("edited by the user", File.ReadAllText(Full(ModA)));
    }

    [Fact]
    public void Plan_goes_stale_if_the_disk_changes_after_preview()
    {
        var coordinator = Coordinator();
        var plan = coordinator.PlanInstall(Installation, DeployRoot, [Staged(ModA, "x")]);
        File.WriteAllText(Full(ModA), "appeared after preview");

        var ex = Assert.Throws<DeploymentRefusedException>(() => coordinator.Execute(plan));

        Assert.Equal(RefusalReason.StalePlan, ex.Reason);
        Assert.Equal("appeared after preview", File.ReadAllText(Full(ModA)));
    }

    [Fact]
    public void Tampered_plan_is_refused()
    {
        var coordinator = Coordinator();
        var plan = coordinator.PlanInstall(Installation, DeployRoot, [Staged(ModA, "x")]);
        var tampered = plan with { Steps = [plan.Steps[0] with { RelativePath = @"b1\Content\Paks\~mods\Other_P.pak" }] };

        var ex = Assert.Throws<DeploymentRefusedException>(() => coordinator.Execute(tampered));
        Assert.Equal(RefusalReason.StalePlan, ex.Reason);
    }

    [Fact]
    public void Changed_source_after_preview_is_refused()
    {
        var coordinator = Coordinator();
        var file = Staged(ModA, "x");
        var plan = coordinator.PlanInstall(Installation, DeployRoot, [file]);
        File.WriteAllText(file.SourcePath, "swapped");

        var ex = Assert.Throws<DeploymentRefusedException>(() => coordinator.Execute(plan));
        Assert.Equal(RefusalReason.StalePlan, ex.Reason);
        Assert.False(File.Exists(Full(ModA)));
    }

    [Fact]
    public void Nothing_changes_while_the_game_is_running()
    {
        var coordinator = Coordinator();
        var plan = coordinator.PlanInstall(Installation, DeployRoot, [Staged(ModA, "x")]);
        Probe.Running = true;

        var ex = Assert.Throws<DeploymentRefusedException>(() => coordinator.Execute(plan));
        Assert.Equal(RefusalReason.GameRunning, ex.Reason);
        Assert.False(File.Exists(Full(ModA)));
    }

    [Fact]
    public void Concurrent_change_to_the_same_installation_is_refused()
    {
        var coordinator = Coordinator();
        var plan = coordinator.PlanInstall(Installation, DeployRoot, [Staged(ModA, "x")]);
        Directory.CreateDirectory(LocksDirectory);
        using var held = new FileStream(Path.Combine(LocksDirectory, $"{Installation.Id}.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);

        var ex = Assert.Throws<DeploymentRefusedException>(() => coordinator.Execute(plan));
        Assert.Equal(RefusalReason.Busy, ex.Reason);
    }

    [Fact]
    public void Real_error_mid_install_is_undone_in_process()
    {
        var before = Snapshot();
        var coordinator = Coordinator(new FailAt(FaultPoint.AfterMove, 1, new IOException("disk error")));
        var plan = coordinator.PlanInstall(Installation, DeployRoot, ThreeFiles());

        var ex = Assert.Throws<DeploymentFailedException>(() => coordinator.Execute(plan));

        Assert.True(ex.RolledBack);
        AssertSameFolder(before, Snapshot());
        Assert.Equal(0, OwnerRows());
        Assert.Empty(Journal.ReadPending());
    }

    [Fact]
    public void Cancellation_mid_install_is_undone()
    {
        var before = Snapshot();
        using var cts = new CancellationTokenSource();
        var coordinator = Coordinator(new CancelAt(FaultPoint.AfterDone, 0, cts));
        var plan = coordinator.PlanInstall(Installation, DeployRoot, ThreeFiles());

        var ex = Assert.Throws<DeploymentFailedException>(() => coordinator.Execute(plan, cts.Token));

        Assert.True(ex.RolledBack);
        Assert.IsAssignableFrom<OperationCanceledException>(ex.InnerException);
        AssertSameFolder(before, Snapshot());
    }

    [Fact]
    public void Orphan_running_transaction_without_a_journal_is_closed_at_startup()
    {
        var tx = Store.BeginTransaction(Installation.Id, PlanKind.Install, new string('0', 64));

        var report = Coordinator().Recover();

        Assert.Equal(1, report.RolledBack);
        Assert.Equal(TransactionState.RolledBack, Store.GetState(tx));
    }

    [Fact]
    public void Torn_final_journal_line_is_ignored()
    {
        var coordinator = Coordinator(new CrashAt(FaultPoint.AfterMove, 0));
        var before = Snapshot();
        var plan = coordinator.PlanInstall(Installation, DeployRoot, ThreeFiles());
        Assert.Throws<SimulatedCrashException>(() => coordinator.Execute(plan));

        var journalFile = Assert.Single(Directory.GetFiles(Paths.JournalDirectory, "*.journal"));
        File.AppendAllText(journalFile, "{\"t\":\"done\",\"se"); // power cut mid-write

        var report = Coordinator().Recover();

        Assert.Equal(1, report.RolledBack);
        AssertSameFolder(before, Snapshot());
    }

    [Fact]
    public void Hard_linked_target_is_refused()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var coordinator = Coordinator();
        var a = Staged(ModA, "x");
        coordinator.Execute(coordinator.PlanInstall(Installation, DeployRoot, [a]));
        var link = Path.Combine(Root, "elsewhere.pak");
        RunCmd($"mklink /H \"{link}\" \"{Full(ModA)}\"");

        var ex = Assert.Throws<DeploymentRefusedException>(() => coordinator.PlanUninstall(Installation, DeployRoot, [a.ModFileId]));
        Assert.Equal(RefusalReason.UnsafeTarget, ex.Reason);
        Assert.True(File.Exists(link));
    }

    [Fact]
    public void Junction_inside_the_mods_folder_is_refused()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var outside = Path.Combine(Root, "Outside");
        Directory.CreateDirectory(outside);
        RunCmd($"mklink /J \"{Full(@"b1\Content\Paks\~mods\Sub")}\" \"{outside}\"");

        var ex = Assert.Throws<DeploymentRefusedException>(() =>
            Coordinator().PlanInstall(Installation, DeployRoot, [Staged(ModB, "x")]));

        Assert.Equal(RefusalReason.UnsafeTarget, ex.Reason);
        Assert.Empty(Directory.GetFiles(outside));
        Directory.Delete(Full(@"b1\Content\Paks\~mods\Sub"));
    }

    private static void RunCmd(string args)
    {
        var psi = new System.Diagnostics.ProcessStartInfo("cmd.exe", "/c " + args) { CreateNoWindow = true, UseShellExecute = false };
        using var p = System.Diagnostics.Process.Start(psi)!;
        p.WaitForExit();
        Assert.Equal(0, p.ExitCode);
    }
}
