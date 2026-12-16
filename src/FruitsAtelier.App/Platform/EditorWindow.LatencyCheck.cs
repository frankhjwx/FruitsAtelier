using System.Diagnostics;
using FruitsAtelier.Core;

namespace FruitsAtelier.App.Platform;

internal sealed partial class EditorWindow
{
    private List<long>? checkSubmissions;

    private void CheckTestplayLatency()
    {
        view.RequestViewPreference = null;
        view.RequestHitsound = null;
        view.RequestAuditionHitsound = null;
        view.RequestTestplayMenuLoop = null;
        view.RequestRunTestplay = session => new TestplayInputThread(hwnd, session, () => audio.State, diagnostic: true);
        var map = new MapDocument { DurationMs = 30000 };
        for (int i = 0; i < 200; i++)
            map.Fruits.Add(new() { TimeMs = 500 + i * 100, X = 256 + 150 * Math.Sin(i * .4) });
        view.LoadDocument(map);
        view.CloseLibrary();
        Native.SetTimer(hwnd, 1, 16, 0);
        Native.ShowWindow(hwnd, 4);
        foreach (var mode in new[] { TestplayLatencyMode.Compatibility, TestplayLatencyMode.Optimal,
            TestplayLatencyMode.PowerSaving, TestplayLatencyMode.Unlimited, TestplayLatencyMode.VSync,
            TestplayLatencyMode.Compatibility })
        {
            view.LibrarySettings.TestplayLatency = mode;
            view.StartTestplay();
            Invalidate();
            PumpMessages(Stopwatch.GetTimestamp() + Stopwatch.Frequency / 3);
            checkSubmissions = new(4096);
            long began = Stopwatch.GetTimestamp();
            PumpMessages(began + Stopwatch.Frequency);
            double elapsed = Stopwatch.GetElapsedTime(began).TotalSeconds;
            if (!view.IsTestplaying || view.ErrorVisible || checkSubmissions.Count < 2 || presentationMode != mode)
                throw new InvalidOperationException($"Testplay mode {mode} did not render.");
            var times = checkSubmissions;
            checkSubmissions = null;
            var gaps = times.Skip(1).Select((stamp, i) => Stopwatch.GetElapsedTime(times[i], stamp).TotalMilliseconds).Order().ToArray();
            AppLog.Write($"Testplay check {mode}: {times.Count / elapsed:F1} submissions/s, tearing={allowTestplayTearing}, "
                + $"gapMs P50={gaps[gaps.Length / 2]:F2} P95={gaps[(int)(gaps.Length * .95)]:F2} P99={gaps[(int)(gaps.Length * .99)]:F2}");
            FlushPerformance(force: true);
            view.StopTestplay();
        }
    }
}
