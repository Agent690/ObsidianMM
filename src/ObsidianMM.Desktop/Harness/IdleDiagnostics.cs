using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace ObsidianMM.Desktop.Harness;

/// <summary>
/// BUG-028 evidence for <c>--measure</c>: where CPU goes while the window is idle. It records which threads used the CPU
/// (the UI thread is named), how much work the dispatcher and layout did, the render tier, the focused element, and
/// the same idle period with the window minimised, so a render-driven cause can be told apart from background work.
/// It only observes: no handler it attaches makes WPF render on its own.
/// </summary>
internal static partial class IdleDiagnostics
{
    public static Dictionary<string, object> Observe(Window window, string page, Action<TimeSpan> pump, TimeSpan idle)
    {
        var process = Process.GetCurrentProcess();
        var uiThread = GetCurrentThreadId();
        var operations = new Dictionary<string, int>();
        var layoutPasses = 0;

        void Completed(object? sender, DispatcherHookEventArgs e)
        {
            var key = e.Operation.Priority.ToString();
            operations[key] = operations.GetValueOrDefault(key) + 1;
        }

        void Layout(object? sender, EventArgs e) => layoutPasses++;

        var hooks = window.Dispatcher.Hooks;
        hooks.OperationCompleted += Completed;
        window.LayoutUpdated += Layout;
        var threadsBefore = ThreadTimes(process);
        var cpuBefore = CpuTime(process);
        var clock = Stopwatch.StartNew();
        pump(idle);
        var elapsed = clock.Elapsed;
        var cpuShown = CpuTime(process) - cpuBefore;
        var threadsAfter = ThreadTimes(process);
        hooks.OperationCompleted -= Completed;
        window.LayoutUpdated -= Layout;

        var threads = threadsAfter
            .Select(t => (Id: t.Key, Ms: (t.Value - threadsBefore.GetValueOrDefault(t.Key)).TotalMilliseconds))
            .Where(t => t.Ms > 0)
            .OrderByDescending(t => t.Ms)
            .ToList();

        // The same idle period with nothing on screen: if the CPU use goes away, rendering or layout causes it.
        window.WindowState = WindowState.Minimized;
        pump(TimeSpan.FromSeconds(1));
        var minimisedBefore = CpuTime(process);
        clock.Restart();
        pump(idle);
        var minimisedElapsed = clock.Elapsed;
        var cpuMinimised = CpuTime(process) - minimisedBefore;
        window.WindowState = WindowState.Normal;
        pump(TimeSpan.FromSeconds(1));

        return new Dictionary<string, object>
        {
            ["page"] = page,
            ["renderTier"] = RenderCapability.Tier >> 16,
            ["focusedElement"] = Keyboard.FocusedElement?.GetType().Name ?? "none",
            ["shownCpuPercentOfOneCore"] = Percent(cpuShown, elapsed),
            ["minimisedCpuPercentOfOneCore"] = Percent(cpuMinimised, minimisedElapsed),
            ["uiThreadMs"] = Math.Round(threads.Where(t => t.Id == uiThread).Sum(t => t.Ms), 1),
            ["otherThreadsMs"] = Math.Round(threads.Where(t => t.Id != uiThread).Sum(t => t.Ms), 1),
            ["busiestThreads"] = threads.Take(6)
                .Select(t => new Dictionary<string, object> { ["ui"] = t.Id == uiThread, ["ms"] = Math.Round(t.Ms, 1) })
                .ToList(),
            ["layoutPasses"] = layoutPasses,
            ["dispatcherOperations"] = operations,
        };
    }

    private static double Percent(TimeSpan cpu, TimeSpan elapsed) =>
        Math.Round(cpu.TotalMilliseconds / elapsed.TotalMilliseconds * 100, 2);

    private static TimeSpan CpuTime(Process process)
    {
        process.Refresh();
        return process.TotalProcessorTime;
    }

    private static Dictionary<int, TimeSpan> ThreadTimes(Process process)
    {
        process.Refresh();
        var times = new Dictionary<int, TimeSpan>();
        foreach (ProcessThread thread in process.Threads)
        {
            try
            {
                times[thread.Id] = thread.TotalProcessorTime;
            }
            catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or NotSupportedException)
            {
                // The thread ended between the listing and the read.
            }
        }

        return times;
    }

    [LibraryImport("kernel32.dll")]
    private static partial int GetCurrentThreadId();
}
