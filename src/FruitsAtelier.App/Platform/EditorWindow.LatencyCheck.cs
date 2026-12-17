using System.Diagnostics;
using FruitsAtelier.Core;

namespace FruitsAtelier.App.Platform;

internal sealed partial class EditorWindow
{
    private List<long>? checkSubmissions;
    private List<(bool Released, double Ms)>? checkInputTimes;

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
        if (Environment.GetCommandLineArgs().Contains("--testplay-restore-check"))
        {
            CheckTestplayRestore();
            return;
        }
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

    private void CheckTestplayRestore()
    {
        TestplayInputThread? input = null;
        view.RequestRunTestplay = session => input = new TestplayInputThread(hwnd, session, () => audio.State, diagnostic: true);
        view.LibrarySettings.TestplayLatency = TestplayLatencyMode.Optimal;
        view.LibrarySettings.LowLatencyDisplay = true;
        view.WorkspaceSession = new(view.LibrarySettings.Workspace, new(), view.CaptureProject());
        void Pump(int ms) => PumpMessages(Stopwatch.GetTimestamp() + Stopwatch.Frequency * ms / 1000);
        Pump(300);
        foreach (string phase in new[] { "baseline", "restored", "background" })
        {
            if (phase == "background")
            {
                const uint keepBounds = 0x0001 | 0x0002 | 0x0010;
                Native.SetWindowPos(hwnd, 1, 0, 0, 0, 0, keepBounds); // HWND_BOTTOM
                int before = frames;
                Pump(1500);
                AppLog.Write($"Testplay restore idle background frames={frames - before} in 1.5s");
                Native.SetWindowPos(hwnd, 0, 0, 0, 0, 0, keepBounds);
                Pump(300);
            }
            if (phase == "restored")
            {
                Native.ShowWindow(hwnd, 7);
                Pump(1500);
                if (!Native.IsIconic(hwnd)) throw new InvalidOperationException("Test window did not minimize.");
                Native.ShowWindow(hwnd, 4);
                Pump(300);
                if (Native.IsIconic(hwnd)) throw new InvalidOperationException("Test window did not restore.");
            }
            view.StartTestplay();
            Pump(400);
            if (!view.IsTestplaying || input is null || presentationMode != TestplayLatencyMode.Optimal)
                throw new InvalidOperationException("Testplay did not start after restore.");
            checkInputTimes = new(80);
            var processed = new System.Collections.Concurrent.ConcurrentQueue<double>();
            input.CheckKeyProcessed = processed.Enqueue;
            for (int i = 0; i < 40; i++)
            {
                int key = i % 2 == 0 ? 39 : 37;
                double start = view.TestplayCatcherX;
                void Send(bool down)
                {
                    int count = checkInputTimes.Count;
                    input.PostCheckKey(key, down);
                    long deadline = Stopwatch.GetTimestamp() + Stopwatch.Frequency;
                    Pump(25);
                    while (checkInputTimes.Count == count && Stopwatch.GetTimestamp() < deadline) Pump(2);
                    if (checkInputTimes.Count != count + 1 || checkInputTimes[^1].Released == down)
                        throw new InvalidOperationException($"Missing {(down ? "press" : "release")} in {phase}, processed={processed.Count}.");
                }
                Send(true);
                Send(false);
                double stopped = view.TestplayCatcherX;
                Pump(12);
                if ((stopped - start) * (key == 39 ? 1 : -1) <= 0 || Math.Abs(view.TestplayCatcherX - stopped) > .001)
                    throw new InvalidOperationException($"Catcher did not move and stop in {phase}.");
            }
            var delays = processed.Order().ToArray();
            if (delays.Length != 80) throw new InvalidOperationException($"Processed {delays.Length}/80 events in {phase}.");
            AppLog.Write($"Testplay restore {phase} post to simulation ms: n=80 P50={delays[39]:F2} P95={delays[75]:F2} max={delays[^1]:F2}");
            foreach (bool released in new[] { false, true })
            {
                var values = checkInputTimes.Where(s => s.Released == released).Select(s => s.Ms).Order().ToArray();
                if (values.Length != 40) throw new InvalidOperationException($"Missing submitted input in {phase}: {values.Length}/40");
                AppLog.Write($"Testplay restore {phase} {(released ? "release" : "press")} to submit ms: "
                    + $"n={values.Length} P50={values[19]:F2} P95={values[37]:F2} max={values[^1]:F2}");
            }
            checkInputTimes = null;
            view.StopTestplay();
            Pump(200);
        }
    }
}
