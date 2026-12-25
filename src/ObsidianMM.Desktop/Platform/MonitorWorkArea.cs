using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace ObsidianMM.Desktop.Platform;

/// <summary>Reads (does not change) the work area of the monitor containing a per-monitor-DPI-aware window.</summary>
internal static partial class MonitorWorkArea
{
    public static Size? ForWindow(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == 0)
        {
            return null;
        }

        var monitor = MonitorFromWindow(handle, 2); // MONITOR_DEFAULTTONEAREST
        var info = new MonitorInfo { Size = (uint)Marshal.SizeOf<MonitorInfo>() };
        var dpi = GetDpiForWindow(handle);
        if (monitor == 0 || GetMonitorInfo(monitor, ref info) == 0)
        {
            return null;
        }

        return FromPixels(info.Work.Right - info.Work.Left, info.Work.Bottom - info.Work.Top, dpi);
    }

    internal static Size? FromPixels(int width, int height, uint dpi)
    {
        if (width <= 0 || height <= 0 || dpi == 0)
        {
            return null;
        }

        // Use whole DIPs rounded down: rounding up can make the minimum exceed the
        // actual monitor work area by a physical pixel at 125%, 175%, etc.
        return new Size(Math.Floor(width * 96d / dpi), Math.Floor(height * 96d / dpi));
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RectPixels
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public uint Size;
        public RectPixels Monitor, Work;
        public uint Flags;
    }

    [LibraryImport("user32.dll")]
    private static partial nint MonitorFromWindow(nint hwnd, uint flags);

    [LibraryImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    private static partial int GetMonitorInfo(nint monitor, ref MonitorInfo info);

    [LibraryImport("user32.dll")]
    private static partial uint GetDpiForWindow(nint hwnd);
}
