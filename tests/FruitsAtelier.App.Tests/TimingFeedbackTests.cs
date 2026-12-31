using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

internal static class TimingFeedbackTests
{
    private sealed class Clock : TimeProvider
    {
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => 0;
    }

    public static void Run()
    {
        WaveformClock();
        string language = L.Language;
        try
        {
            foreach (string locale in new[] { "en", "zh-CN" })
            {
                L.SetLanguage(locale);
                var navigation = new Ui(false, new Clock()); var navigationMap = Map(); navigation.LoadDocument(navigationMap);
                var navigationSeeks = new List<double>(); navigation.View.RequestSeek = navigationSeeks.Add;
                navigation.Key(117);
                var list = navigation.View.TimingListViewport;
                for (int row = 1; row >= 0; row--)
                {
                    float x = list.X + 30, y = list.Y + 46 + row * 28;
                    navigation.Click(x, y);
                    Check(navigationSeeks.Count == 1 - row, "Single-clicking a timing row must only select it.");
                    navigation.View.PointerDoubleClick(x, y, false, false); navigation.Paint();
                    Check(navigationSeeks[^1] == row * 500 && navigation.View.PlayheadMs == row * 500
                        && navigation.View.TimingSetupVisible && navigation.View.Document.ContentEquals(navigationMap)
                        && !navigation.View.IsDirty, "Double-clicking a timing row must seek without applying the draft.");
                }
                navigation.View.PointerDoubleClick(list.X + 30, list.Y + 10, false, false);
                navigation.View.PointerDoubleClick(list.X + 30, list.Bottom - 10, false, false);
                Check(navigationSeeks.Count == 2, "Timing headers and empty list space must not seek.");
                foreach (bool red in new[] { true, false })
                {
                    var map = Map(); var ui = new Ui(false, new Clock()); ui.LoadDocument(map);
                    ui.View.UpdateTransport(750.9, 20000, true, false, false, null, null); ui.Paint();
                    ui.Key(117); if (red) ui.Key(36);
                    ui.ClickText(L.Get("timing.useCurrent"));
                    Check(ui.View.TimingFields.Single(f => f.Key == "offset").Value == "750"
                        && ui.View.Document.ContentEquals(map) && ui.View.PlayheadMs == 750.9,
                        "Use Current Time must show an integer offset in the draft without moving playback.");
                    ui.Key(13);
                    Check(ui.View.Document.TimingPoints.Single(p => p.Uninherited == red).TimeMs == 750,
                        "Use Current Time did not commit integer milliseconds.");
                    ui.Key('Z', ctrl: true);
                    Check(ui.View.Document.ContentEquals(map), "Use Current Time did not undo atomically.");
                }

                var precise = new Ui(false, new Clock()); var original = Map(); precise.LoadDocument(original);
                precise.Key(117);
                Set("bpm", "137.696"); Set("offset", "7822.261429");
                Check(precise.View.TimingFields.Single(f => f.Key == "bpm").Value == "137.7"
                    && precise.View.TimingFields.Single(f => f.Key == "offset").Value == "7822"
                    && precise.View.Document.ContentEquals(original), "F6 drafts must use two-decimal BPM and integer offsets.");
                precise.Key(13); CheckTiming(precise, 7822, 137.7);
                precise.Key('Z', ctrl: true); Check(precise.View.Document.ContentEquals(original), "Precision-limited F6 edits did not undo together.");

                void Set(string key, string value)
                {
                    var bounds = precise.View.TimingFields.Single(f => f.Key == key).Bounds;
                    precise.Click(bounds.X + 8, bounds.Y + 8); precise.Key('A', ctrl: true); precise.Type(value); precise.Key(13);
                }

                var tappedMap = Map(); var tap = new Ui(false, new Clock());
                tap.View.LoadProject(BeatmapProject.FromDocuments([tappedMap, tappedMap.DeepClone()]));
                tap.Paint(); tap.Key(114); tap.ClickText(L.Get("timing.applyAll"));
                for (int i = 0; i < 10; i++)
                {
                    tap.View.UpdateTransport(1000.6 + i * 500.4, 20000, true, true, false, null, null);
                    tap.Key('T'); tap.Key('T'); tap.View.KeyUp('T');
                    if (i < 9) Check(tap.View.Document.ContentEquals(tappedMap), "Taps applied before ten distinct presses.");
                }
                CheckTiming(tap, 1001, 119.90);
                Check(tap.View.CaptureProject().Difficulties[1].Document.ContentEquals(tap.View.Document), "Tap timing did not reach a matching difficulty.");
                var firstResult = tap.View.Document.DeepClone();
                tap.View.UpdateTransport(6014.6, 20000, true, true, false, null, null); tap.Key('T'); tap.View.KeyUp('T');
                CheckTiming(tap, 999, 119.80);
                var refined = tap.View.Document.DeepClone();
                tap.Key('Z', ctrl: true); Check(tap.View.Document.ContentEquals(firstResult), "A refined tap result did not undo to the previous result.");
                tap.Key('Z', ctrl: true); Check(tap.View.Document.ContentEquals(tappedMap), "Automatic timing did not undo to the original section.");
                tap.Key('Y', ctrl: true); tap.Key('Y', ctrl: true);
                Check(tap.View.Document.ContentEquals(refined), "Automatic timing did not redo.");
                tap.View.UpdateTransport(10000, 20000, true, true, false, null, null); tap.Key('T'); tap.View.KeyUp('T');
                Check(tap.View.Document.ContentEquals(refined), "A long gap did not restart tap collection before applying.");
                tap.View.UpdateTransport(10200, 20000, true, false, false, null, null); tap.Key('T'); tap.View.KeyUp('T');
                Check(tap.View.Document.ContentEquals(refined), "Paused taps changed timing.");

                var rolling = new Ui(false, new Clock()); rolling.LoadDocument(Map()); rolling.Key(114);
                for (int i = 0; i < 40; i++)
                {
                    rolling.View.UpdateTransport(1000.6 + i * 500.4, 30000, true, true, false, null, null);
                    rolling.Key('T'); rolling.View.KeyUp('T');
                }
                CheckTiming(rolling, 1001, 119.90);
                rolling.ClickText(L.Get("timing.tapReset"));
                for (int i = 0; i < 10; i++)
                {
                    rolling.View.UpdateTransport(23000.6 + i * 500.4, 30000, true, true, false, null, null);
                    rolling.Key('T'); rolling.View.KeyUp('T');
                }
                CheckTiming(rolling, 23001, 119.90);

                var paused = new Ui(false, new Clock()); paused.LoadDocument(Map());
                var seeks = new List<double>(); paused.View.RequestSeek = seeks.Add;
                paused.View.RequestTogglePlayback = () => { };
                paused.View.UpdateTransport(550, 20000, true, true, false, null, null); paused.Key(32);
                paused.Key(114);
                paused.View.UpdateTransport(571.25, 20000, true, false, false, null, null);
                Check(seeks.Count == 0 && paused.View.PlayheadMs == 571.25,
                    "Entering Timing before a delayed pause confirmation must retain the confirmed time.");
            }
        }
        finally { L.SetLanguage(language); }
    }

    private static void WaveformClock()
    {
        var ui = new Ui(false, new Clock());
        var map = Map();
        map.AudioPath = "pulse.wav";
        var samples = new float[16000];
        samples[8000] = 1;
        samples[8001] = -.25f;
        int offset = 0;
        var waveform = AudioWaveform.Read(8000, 1, buffer =>
        {
            int count = Math.Min(buffer.Length, samples.Length - offset);
            samples.AsSpan(offset, count).CopyTo(buffer);
            offset += count;
            return count;
        }, default);
        ui.View.RequestWaveform = (_, _) => Task.FromResult(waveform);
        ui.LoadDocument(map);
        ui.View.UpdateTransport(0, 20000, true, false, false, null, map.AudioPath);
        ui.Key(114);
        void Sample(double time, double age, double lead, bool playing = true)
        {
            ui.View.UpdateTransport(time, 20000, true, playing, false, null, map.AudioPath, -age, lead);
            ui.Paint();
        }
        Sample(950, 50, 80);
        var r = ui.View.WaveformBounds;
        float center = r.X + r.Width / 2;
        var contour = ui.Canvas.WaveformTiles.SelectMany(t => t);
        void CheckPulse(bool zoomedIn)
        {
            var pulse = contour.MinBy(p => p.Y);
            double expectedX = center - 20 * r.Width / ui.View.LibrarySettings.WaveformSpanMs;
            float mid = r.Y + r.Height / 2;
            float positive = mid - pulse.Y - .4f, negative = contour.Max(p => p.Y) - mid - .4f;
            Check(ui.View.PlayheadMs == 1000 && Math.Abs(pulse.X - expectedX) < 1
                && ui.Canvas.Lines.Any(l => Math.Abs(l.X1 - center) < .01 && l.Y2 == ui.View.WaveformRulerY)
                && positive > 0 && Math.Abs(negative - positive * .25) < .001,
                "Only the waveform should lead the 1000 ms beat and cursor by 20 ms.");
            if (zoomedIn)
                Check(Math.Abs(pulse.Y - ui.View.WaveformGridTop) < .001, "Close zoom preserves full sample peaks.");
            else
            {
                var left = contour.Where(p => p.X < pulse.X).MinBy(p => p.Y);
                var right = contour.Where(p => p.X > pulse.X).MinBy(p => p.Y);
                Check(left.Y > pulse.Y && left.Y < mid - 1 && Math.Abs(left.Y - right.Y) < .001,
                    "A narrow pulse should taper symmetrically at overview zoom.");
            }
        }
        CheckPulse(false);
        ui.View.Wheel(center, r.Y + 80, 16 * 120, false, alt: true);
        ui.View.SetPlaybackSpeed(.1);
        Sample(995, 50, 80);
        CheckPulse(true);
        Sample(1000, 50, 80, playing: false);
        CheckPulse(true);
        ui.View.SetPlaybackSpeed(.5);
        Sample(950, 50, 80);
        Check(ui.View.PlayheadMs == 975, "Timing interpolation should follow playback speed.");
        Sample(950, 50, 12);
        Check(ui.View.PlayheadMs == 962, "The cursor cannot pass the last submitted frame.");
        Sample(728, 50, 0);
        Check(ui.View.PlayheadMs == 728, "A pending seek has no submitted audio to interpolate.");
        Sample(728, 50, 80, playing: false);
        Check(ui.View.PlayheadMs == 728 && ui.View.Document.ContentEquals(map),
            "A paused waveform must retain the exact seek position and the original timing.");
        ui.View.SetPlaybackSpeed(1);
        for (int i = 0; i < 10; i++)
        {
            Sample(950 + 500 * i, 50, 80);
            ui.Key('T'); ui.View.KeyUp('T');
        }
        CheckTiming(ui, 1000, 120);
    }

    private static MapDocument Map()
    {
        var map = new MapDocument { DurationMs = 20000, IsDemo = false };
        map.TimingPoints.AddRange([new() { TimeMs = 0, BeatLengthMs = 500, Uninherited = true },
            new() { TimeMs = 500, BeatLengthMs = -100, Uninherited = false, Volume = 80 }]);
        map.Fruits.Add(new() { TimeMs = 6000, X = 200 });
        return map;
    }

    private static void CheckTiming(Ui ui, double offset, double bpm)
    {
        var point = ui.View.Document.TimingPoints.Single(p => p.Uninherited);
        Check(point.TimeMs == offset && Math.Abs(60000 / point.BeatLengthMs - bpm) < 1e-8,
            "Automatic taps did not jointly fit BPM and integer offset.");
        Check(ui.View.Document.Fruits.Single().TimeMs == 6000,
            "Automatic taps moved notes while movement was disabled.");
    }

    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
}
