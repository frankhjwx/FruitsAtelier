using FruitsAtelier.App.Editor;
using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Diagnostics;

internal static class HitsoundingRenderCheck
{
    private sealed class AuditionClock : TimeProvider
    {
        public long Now;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => Now;
    }
    internal static void Run(D2DCanvas canvas)
    {
        string language = L.Language;
        string folder = Path.GetFullPath("artifacts/tests/hitsounding-native"); Directory.CreateDirectory(folder);
        try
        {
            foreach (string locale in new[] { "en", "zh-CN" })
            foreach (var size in new[] { (980, 620), (1440, 900) })
            foreach (bool precise in new[] { false, true })
            foreach (string scenario in new[] { "-storyboard-drop", "", "-mapping", "-timing", "-timing-input", "-flash", "-sets", "-muted", "-dense", "-green-drag", "-green-menu", "-green-hover", "-red-selected", "-spinner", "-draw", "-notes", "-notes-drag", "-edge-drag", "-pan-zoom", "-sound-drag", "-sound-group-drag", "-sound-group-draw", "-notes-preview", "-locked", "-tool-select", "-tool-draw", "-tool-soft", "-tool-normal", "-tool-drum", "-audition", "-audition-failed", "-auto-banks", "-sampleset-hint", "-additions-hint", "-volume-ramp", "-volume-ramp-menu", "-volume-ramp-generated" })
            {
                if (scenario.StartsWith("-audition", StringComparison.Ordinal) && (!precise || size.Item2 < 900)) continue;
                L.SetLanguage(locale);
                var map = new MapDocument { DurationMs = 10000, BeatLengthMs = 500 };
                map.TimingPoints.Add(new() { TimeMs = 0, BeatLengthMs = 500, Uninherited = true, SampleSet = 2, SampleIndex = 1, Volume = 80, Effects = 1 });
                map.TimingPoints.Add(new() { TimeMs = 2000, BeatLengthMs = -100, Uninherited = false, SampleSet = 3, SampleIndex = 2, Volume = 65 });
                foreach (int time in new[] { 2100, 2150, 2200, 2250 })
                    map.TimingPoints.Add(new() { TimeMs = time, BeatLengthMs = -100, Uninherited = false, SampleSet = 2, SampleIndex = 0, Volume = time % 100 == 0 ? 60 : 5 });
                foreach (int index in new[] { 12, 123 })
                    map.TimingPoints.Add(new() { TimeMs = index == 12 ? 3000 : 3500, BeatLengthMs = -100, Uninherited = false, SampleSet = 2, SampleIndex = index, Volume = 80 });
                if (scenario.StartsWith("-volume-ramp", StringComparison.Ordinal)) map.TimingPoints.Single(p => p.TimeMs == 3000).SampleIndex = 0;
                map.Fruits.AddRange(Enumerable.Range(0, 20).Select(i => new Fruit { TimeMs = i * 250, X = 256,
                    OriginalLine = $"256,192,{i * 250},1,{(i % 4 == 0 ? 4 : i % 3 == 0 ? 8 : i % 2 == 0 ? 2 : 0)},0:0:0:0:" }));
                if (scenario == "-notes-preview") map.Fruits.RemoveAll(f => f.TimeMs == 750);
                var track = new CurveTrack { Kind = CurveKind.Linear };
                track.Nodes.AddRange([new Anchor { TimeMs = 1000, X = 100 }, new Anchor { TimeMs = 2500, X = 400 }]); map.Tracks.Add(track);
                if (scenario == "-timing") map.TimingPoints.Add(new() { TimeMs = 0, BeatLengthMs = -100, Uninherited = false, SampleSet = 2, SampleIndex = 1, Volume = 60 });
                if (scenario == "-sets")
                    for (int index = 3; index <= 12; index++) map.TimingPoints.Add(new() { TimeMs = index * 300, BeatLengthMs = -100, Uninherited = false, SampleIndex = index });
                if (scenario == "-dense")
                {
                    map.Fruits.Clear(); map.Tracks.Clear(); map.TimingPoints.Clear();
                    map.TimingPoints.Add(new() { TimeMs = 0, BeatLengthMs = 500, SampleSet = 2, SampleIndex = 79 });
                    foreach (int time in Enumerable.Range(0, 100).Select(i => i * 75).Concat(new[] { 1499, 3001 }))
                        map.Fruits.Add(new() { TimeMs = time, X = 256, OriginalLine = $"256,192,{time},1,2,0:0:0:0:" });
                }
                if (scenario == "-spinner")
                {
                    map.Fruits.Clear(); map.Tracks.Clear();
                    map.BananaShowers.Add(new() { TimeMs = 500, EndTimeMs = 1800,
                        OriginalLine = "256,192,500,8,6,1800,3:2:0:0:" });
                }
                if (scenario == "-storyboard-drop")
                {
                    string mapset = Path.Combine(folder, "drop-mapset"); Directory.CreateDirectory(mapset);
                    map.SourcePath = Path.Combine(mapset, "map.osu");
                    File.WriteAllText(map.SourcePath, OsuBeatmapWriter.Serialize(map).Text);
                }
                var clock = new AuditionClock();
                var editor = new EditorView(false, timeProvider: clock); editor.LoadDocument(map);
                editor.RequestWaveform = (path, token) => Task.FromResult(FruitsAtelier.App.Audio.WaveformDecoder.Load(path, token).GetAwaiter().GetResult());
                if (scenario.StartsWith("-audition", StringComparison.Ordinal))
                {
                    editor.RequestWaveform = (_, _) => Task.FromResult(new AudioWaveform(Enumerable.Repeat(.5f, 1000).ToArray(), 1));
                    editor.RequestStartLibraryAudition = (_, _) => scenario == "-audition-failed" ? Task.FromException<double>(new IOException(L.Get("copier.missingFile", "custom.wav"))) : Task.FromResult(1000d);
                }
                editor.LibrarySettings.Workspace = Path.Combine(folder, "workspace");
                string library = Path.Combine(editor.LibrarySettings.Workspace, "HitsoundLibrary");
                Directory.CreateDirectory(Path.Combine(library, "Drums", "Percussion"));
                if (HitsoundDefaults.Find(2, "hitnormal") is { } sample && File.Exists(sample))
                    File.Copy(sample, Path.Combine(library, "soft-tap" + Path.GetExtension(sample)), true);
                if (scenario != "-mapping") editor.ShowHitsoundingPage();
                editor.UpdateTransport(scenario == "-timing" ? 0 : scenario == "-flash" ? 1000 : 1200, 10000, true, scenario == "-flash", false, null, null);
                var layout = editor.CaptureDockLayouts(); layout.Hitsounding!.PreciseHitsounds = precise;
                editor.LibrarySettings.DockLayouts = layout; editor.RestoreDockLayouts();
                canvas.Resize(size.Item1, size.Item2, 96);
                canvas.Begin(); editor.Render(canvas, size.Item1, size.Item2);
                if (scenario == "-storyboard-drop")
                {
                    string input = Path.Combine(folder, "drop-source.wav");
                    File.WriteAllBytes(input, HitsoundSamples.CreateWave(CatchObjectKind.Fruit));
                    var deadline = DateTime.UtcNow.AddSeconds(10);
                    while (!editor.CanDropAudio && DateTime.UtcNow < deadline) { Thread.Sleep(5); editor.Render(canvas, size.Item1, size.Item2); }
                    var lane = editor.StoryboardDropBounds;
                    editor.DropLibraryFiles([input], lane.X + lane.Width / 2, lane.Y + lane.Height / 2);
                    File.Delete(input);
                    if (editor.Document.StoryboardAudio.Count != 1) throw new InvalidOperationException($"Native drop failed: allowed={editor.CanDropAudio}; {editor.StatusMessage}");
                    editor.RequestMemoryWaveform = (path, bytes, token) => FruitsAtelier.App.Audio.WaveformDecoder.LoadMemory(path, bytes, token);
                    for (int i = 0; i < 30; i++) { Thread.Sleep(5); editor.Render(canvas, size.Item1, size.Item2); }
                    if (Directory.EnumerateFiles(Path.GetDirectoryName(map.SourcePath)!, "*", SearchOption.AllDirectories).Any(p => p != map.SourcePath))
                        throw new InvalidOperationException("Native drop wrote to the mapset before save.");
                }
                if (scenario.StartsWith("-tool-", StringComparison.Ordinal))
                {
                    int index = Array.IndexOf(new[] { "select", "draw", "soft", "normal", "drum" }, scenario[6..]);
                    var button = editor.HitsoundingToolBounds(index);
                    editor.PointerMove(button.X + button.Width / 2, button.Y + button.Height / 2, false, false);
                    editor.Render(canvas, size.Item1, size.Item2);
                }
                if (scenario is "-sampleset-hint" or "-additions-hint")
                {
                    var button = scenario == "-sampleset-hint" ? editor.SamplesetBounds : editor.AdditionsBounds;
                    editor.PointerMove(button.X + button.Width / 2, button.Y + button.Height / 2, false, false);
                    editor.Render(canvas, size.Item1, size.Item2);
                }
                if (scenario == "-locked")
                {
                    for (int lane = 1; lane < 7; lane++)
                    {
                        var button = editor.HitsoundingLockBounds(lane);
                        editor.PointerDown(button.X + 12, button.Y + 12, 0, false, false);
                        editor.PointerUp(button.X + 12, button.Y + 12, 0);
                    }
                    editor.Render(canvas, size.Item1, size.Item2);
                    var notes = editor.HitsoundingNotesLaneBounds;
                    var normalLock = editor.HitsoundingLockBounds(1);
                    editor.PointerDown(normalLock.X + 12, normalLock.Y + 12, 0, false, false);
                    editor.PointerUp(normalLock.X + 12, normalLock.Y + 12, 0);
                    editor.Render(canvas, size.Item1, size.Item2);
                    float fromX = notes.X + notes.Width * .1f, toX = notes.X + notes.Width * .4f;
                    float fromY = notes.Y + notes.Height / 2, toY = notes.Y + notes.Height * 2.8f;
                    editor.PointerDown(fromX, fromY, 0, false, false);
                    editor.PointerMove(toX, toY, false, false);
                    editor.Render(canvas, size.Item1, size.Item2);
                }
                if (scenario is "-notes" or "-notes-drag" or "-notes-preview")
                {
                    var toggle = editor.HitsoundingLockBounds(0);
                    editor.PointerDown(toggle.X + toggle.Width / 2, toggle.Y + 12, 0, false, false);
                    editor.PointerUp(toggle.X + toggle.Width / 2, toggle.Y + 12, 0);
                    editor.KeyDown(50, false, false); editor.KeyDown(68, false, false);
                    editor.Render(canvas, size.Item1, size.Item2);
                    if (scenario == "-notes-preview")
                    {
                        var lane = editor.HitsoundingNotesLaneBounds;
                        editor.PointerMove(lane.X + lane.Width * 750 / 4000, lane.Y + lane.Height / 2, false, false);
                        editor.Render(canvas, size.Item1, size.Item2);
                    }
                    if (scenario == "-notes-drag")
                    {
                        var lane = editor.HitsoundingNotesLaneBounds;
                        float x = lane.X + lane.Width * 750 / 4000, y = lane.Y + lane.Height / 2;
                        editor.PointerDown(x, y, 0, false, false);
                        editor.PointerMove(x + lane.Width * 125 / 4000, y, false, false);
                        editor.Render(canvas, size.Item1, size.Item2);
                    }
                }
                if (scenario is "-sound-drag" or "-sound-group-drag" or "-sound-group-draw")
                {
                    var lane = editor.HitsoundingNotesLaneBounds;
                    float X(double time) => lane.X + (float)(lane.Width * time / 4000);
                    float y = editor.HitsoundingMuteBounds(2).Y + 12;
                    if (scenario is "-sound-group-drag" or "-sound-group-draw")
                        foreach (double time in new[] { 500d, 2500d })
                        {
                            editor.PointerDown(X(time) + 2, y, 0, false, true);
                            editor.PointerUp(X(time) + 2, y, 0);
                            editor.Render(canvas, size.Item1, size.Item2);
                        }
                    if (scenario == "-sound-group-draw") editor.KeyDown(50, false, false);
                    editor.PointerDown(X(500) + 2, y, 0, false, false);
                    editor.PointerMove(X(625), y, false, false);
                    editor.Render(canvas, size.Item1, size.Item2);
                }
                if (scenario is "-edge-drag" or "-pan-zoom")
                {
                    var lane = editor.HitsoundingNotesLaneBounds;
                    float x = lane.X + lane.Width * .25f, y = lane.Y + lane.Height * 2.5f;
                    if (scenario == "-pan-zoom")
                    {
                        editor.Wheel(x, y, -2400, false, false, true);
                        editor.PointerDown(x, y, 1, false, false);
                        editor.PointerMove(x - lane.Width * .1f, y, false, false);
                        editor.PointerUp(x - lane.Width * .1f, y, 1);
                    }
                    else
                    {
                        x = lane.X + lane.Width * .125f;
                        editor.PointerDown(x, y, 0, false, false);
                        editor.PointerMove(lane.Right, y, false, false);
                        for (int frame = 0; frame < 10; frame++)
                        { clock.Now += 50; editor.Render(canvas, size.Item1, size.Item2); }
                    }
                    editor.Render(canvas, size.Item1, size.Item2);
                }
                if (scenario == "-draw")
                {
                    editor.KeyDown(50, false, false);
                    float zero = editor.HitsoundingTimingHandleBounds(editor.Document.TimingPoints.First(p => p.TimeMs == 0)).X + 4;
                    float twoSeconds = editor.HitsoundingTimingHandleBounds(editor.Document.TimingPoints.First(p => p.TimeMs == 2000)).X + 4;
                    editor.PointerMove(zero + (twoSeconds - zero) * .375f, editor.HitsoundingMuteBounds(2).Y + 12, false, false);
                    editor.Render(canvas, size.Item1, size.Item2);
                }
                if (scenario.StartsWith("-audition", StringComparison.Ordinal))
                {
                    float zero = editor.HitsoundingTimingHandleBounds(editor.Document.TimingPoints.First(p => p.TimeMs == 0)).X + 4;
                    float twoSeconds = editor.HitsoundingTimingHandleBounds(editor.Document.TimingPoints.First(p => p.TimeMs == 2000)).X + 4;
                    var lane = editor.HitsoundingMuteBounds(3);
                    float x = (zero + twoSeconds) / 2 + 4, y = lane.Y + 12;
                    editor.PointerDown(x, y, 0, false, false); editor.PointerUp(x, y, 0);
                    editor.Render(canvas, size.Item1, size.Item2);
                    var play = editor.HitsoundingPreciseAuditionBounds;
                    if (play.Width <= 0) throw new InvalidOperationException("Selected sound has no audition control.");
                    editor.PointerDown(play.X + 14, play.Y + 12, 0, false, false); editor.PointerUp(play.X + 14, play.Y + 12, 0);
                    clock.Now += 500;
                    editor.Render(canvas, size.Item1, size.Item2);
                    if (editor.ErrorVisible || !editor.PrepareFileOperation()) throw new InvalidOperationException("Audition failure blocked the editor.");
                    if (scenario == "-audition-failed" && !editor.StatusMessage.Contains("custom.wav")) throw new InvalidOperationException("Failed audition did not report its nonblocking feedback.");
                }
                if (scenario == "-auto-banks")
                {
                    float zero = editor.HitsoundingTimingHandleBounds(editor.Document.TimingPoints.First(p => p.TimeMs == 0)).X + 4;
                    float twoSeconds = editor.HitsoundingTimingHandleBounds(editor.Document.TimingPoints.First(p => p.TimeMs == 2000)).X + 4;
                    var lane = editor.HitsoundingMuteBounds(3);
                    float x = (zero + twoSeconds) / 2 + 4, y = lane.Y + 12;
                    editor.PointerDown(x, y, 0, false, false); editor.PointerUp(x, y, 0);
                    editor.Render(canvas, size.Item1, size.Item2);
                    foreach (bool additions in new[] { false, true })
                    {
                        var bounds = additions ? editor.AdditionsBounds : editor.SamplesetBounds;
                        editor.PointerDown(bounds.X + 10, bounds.Y + 10, 0, false, false); editor.PointerUp(bounds.X + 10, bounds.Y + 10, 0);
                        editor.Render(canvas, size.Item1, size.Item2);
                        editor.PointerDown(bounds.X + 10, bounds.Bottom + 20, 0, false, false); editor.PointerUp(bounds.X + 10, bounds.Bottom + 20, 0);
                        editor.Render(canvas, size.Item1, size.Item2);
                    }
                    var saved = ProjectSerializer.Read(ProjectSerializer.Serialize(editor.Document));
                    if (saved.HitsoundOverrides.Count == 0 || saved.HitsoundOverrides.Any(s => !s.InheritedFields.HasFlag(InheritedSampleFields.NormalSet | InheritedSampleFields.AdditionSet)))
                        throw new InvalidOperationException("Auto bank selection did not retain saveable inheritance.");
                }
                if (scenario == "-timing-input")
                {
                    var point = editor.Document.TimingPoints.First(p => p.TimeMs == 3000);
                    var handle = editor.HitsoundingTimingHandleBounds(point);
                    float x = handle.X + 10, y = handle.Y - (precise ? 42 : 66);
                    editor.PointerDown(x, y, 0, false, false); editor.PointerUp(x, y, 0);
                    editor.PointerDoubleClick(x, y, false, false); editor.PointerUp(x, y, 0);
                    editor.Render(canvas, size.Item1, size.Item2);
                    if (!editor.IsEditingText || editor.IsDirty) throw new InvalidOperationException("Timing input must open without editing the map.");
                    foreach (char value in precise ? "55" : "D:5") editor.TextInput(value);
                    editor.Render(canvas, size.Item1, size.Item2);
                    if (!editor.IsEditingText || (precise ? point.Volume != 55 : point.SampleSet != 3 || point.SampleIndex != 5))
                        throw new InvalidOperationException("The selected timing point must update while typing.");
                }
                if (scenario == "-green-hover")
                {
                    var point = editor.Document.TimingPoints.First(p => !p.Uninherited && p.TimeMs == 3000);
                    var handle = editor.HitsoundingTimingHandleBounds(point);
                    editor.PointerMove(handle.X + 4, handle.Y + 10, false, false);
                    editor.Render(canvas, size.Item1, size.Item2);
                }
                if (scenario == "-red-selected")
                {
                    var point = editor.Document.TimingPoints.First(p => p.Uninherited);
                    var handle = editor.HitsoundingTimingHandleBounds(point);
                    editor.PointerDown(handle.X + 4, handle.Y + 10, 0, false, false);
                    editor.PointerUp(handle.X + 4, handle.Y + 10, 0);
                    editor.Render(canvas, size.Item1, size.Item2);
                }
                if (scenario.StartsWith("-volume-ramp", StringComparison.Ordinal))
                {
                    foreach (double time in new[] { 2250d, 3000d })
                    {
                        var point = editor.Document.TimingPoints.First(p => p.TimeMs == time);
                        var handle = editor.HitsoundingTimingHandleBounds(point);
                        editor.PointerDown(handle.X + 4, handle.Y + 10, 0, false, true);
                        editor.PointerUp(handle.X + 4, handle.Y + 10, 0);
                        editor.Render(canvas, size.Item1, size.Item2);
                    }
                }
                if (scenario.StartsWith("-volume-ramp", StringComparison.Ordinal) && size.Item2 < 700)
                {
                    var scroll = editor.TimingHelperScrollbar.Track;
                    editor.Wheel(scroll.X - 12, scroll.Y + 10, -360, false, false, false);
                    editor.Render(canvas, size.Item1, size.Item2);
                }
                if (scenario is "-volume-ramp-menu" or "-volume-ramp-generated")
                {
                    var controls = editor.TimingHelperRampControls;
                    var button = scenario == "-volume-ramp-menu" ? controls.Interval : controls.Generate;
                    editor.PointerDown(button.X + button.Width / 2, button.Y + 10, 0, false, false);
                    editor.PointerUp(button.X + button.Width / 2, button.Y + 10, 0);
                    editor.Render(canvas, size.Item1, size.Item2);
                }
                if (scenario is "-green-drag" or "-green-menu")
                {
                    var point = editor.Document.TimingPoints.First(p => !p.Uninherited && p.TimeMs == 2000);
                    var handle = editor.HitsoundingTimingHandleBounds(point);
                    editor.PointerDown(handle.X + 4, handle.Y + 10, scenario == "-green-menu" ? 2 : 0, false, false);
                    if (scenario == "-green-drag") editor.PointerMove(handle.X + 44, handle.Y + 10, false, false);
                    editor.Render(canvas, size.Item1, size.Item2);
                }
                if (scenario == "-muted")
                {
                    foreach (int lane in new[] { 1, 3, 6 })
                    {
                        var button = editor.HitsoundingMuteBounds(lane);
                        editor.PointerDown(button.X + 12, button.Y + 12, 0, false, false);
                        editor.PointerUp(button.X + 12, button.Y + 12, 0);
                    }
                    editor.Render(canvas, size.Item1, size.Item2);
                }
                if (scenario == "-sets")
                {
                    editor.PointerDown(125, 210, 0, false, false); editor.PointerUp(125, 210, 0);
                    editor.Render(canvas, size.Item1, size.Item2);
                }
                canvas.End(capture: () =>
                {
                    var frame = canvas.CapturePixels();
                    using var output = new BinaryWriter(File.Create(Path.Combine(folder, $"{locale}-{size.Item1}{(precise ? "-precise" : "")}{scenario}.bmp")));
                    output.Write((ushort)0x4D42); output.Write(54 + frame.Pixels.Length); output.Write(0); output.Write(54);
                    output.Write(40); output.Write(frame.Width); output.Write(-frame.Height);
                    output.Write((ushort)1); output.Write((ushort)32); output.Write(0); output.Write(frame.Pixels.Length);
                    output.Write(0); output.Write(0); output.Write(0); output.Write(0); output.Write(frame.Pixels);
                });
            }
        }
        finally { L.SetLanguage(language); }
        AppLog.Write("Hitsounding panel native render checks passed.");
    }
}
