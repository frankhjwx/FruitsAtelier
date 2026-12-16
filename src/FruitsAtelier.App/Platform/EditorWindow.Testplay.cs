using System.Runtime.InteropServices;
using FruitsAtelier.Core;

namespace FruitsAtelier.App.Platform;

internal sealed partial class EditorWindow
{
    private TestplayFramePacer? testplayPacer;
    private TestplayLatencyMode presentationMode;
    private nint testplayMonitor;
    private bool allowTestplayTearing;
    private bool refreshDisplay;

    [StructLayout(LayoutKind.Explicit, Size = 220)]
    private struct DisplayMode
    {
        [FieldOffset(68)] public ushort Size;
        [FieldOffset(184)] public uint Frequency;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplaySettings(string device, int index, ref DisplayMode mode);

    internal static int FrameLimit(TestplayLatencyMode mode, int refresh)
    {
        int hz = refresh is >= 20 and <= 1000 ? refresh : 60;
        return mode switch
        {
            TestplayLatencyMode.Optimal => Math.Min(960, 8 * hz),
            TestplayLatencyMode.PowerSaving => Math.Min(960, 2 * hz),
            _ => 0
        };
    }

    private void ConfigureTestplayPresentation()
    {
        var mode = view.ActiveTestplayLatency;
        nint monitor = mode == TestplayLatencyMode.Compatibility ? 0 : Native.MonitorFromWindow(hwnd, 2);
        if (presentationMode == mode && testplayMonitor == monitor && !refreshDisplay) return;
        refreshDisplay = false;
        testplayMonitor = monitor;
        presentationMode = mode;
        testplayPacer?.Dispose();
        testplayPacer = null;
        bool fast = mode is TestplayLatencyMode.Optimal or TestplayLatencyMode.PowerSaving or TestplayLatencyMode.Unlimited;
        allowTestplayTearing = canvas!.ConfigureTearing(hwnd, fast);
        if (mode == TestplayLatencyMode.Compatibility) return;
        try
        {
            var display = new DisplayMode { Size = (ushort)Marshal.SizeOf<DisplayMode>() };
            string device = System.Windows.Forms.Screen.FromHandle(hwnd).DeviceName;
            int hz = EnumDisplaySettings(device, -1, ref display) ? (int)display.Frequency : 0;
            int fps = FrameLimit(mode, hz);
            if (fps > 0) testplayPacer = new TestplayFramePacer(fps, mode == TestplayLatencyMode.Optimal ? .15 : 0);
            AppLog.Write($"Testplay mode={mode} refreshHz={hz} limit={fps} tearing={allowTestplayTearing}");
        }
        catch (Exception error) { FallBackPresentation(error); }
    }

    private void FallBackPresentation(Exception error)
    {
        AppLog.Write($"Testplay pacing fallback: {error.Message}");
        testplayPacer?.Dispose();
        testplayPacer = null;
        allowTestplayTearing = false;
    }
}
