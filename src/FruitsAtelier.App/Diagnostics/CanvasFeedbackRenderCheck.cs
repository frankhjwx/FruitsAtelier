using FruitsAtelier.App.Editor;
using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Diagnostics;

internal static class CanvasFeedbackRenderCheck
{
    internal static void Run(D2DCanvas canvas, string parent)
    {
        string folder = Path.Combine(parent, "feedback"); Directory.CreateDirectory(folder);
        string language = L.Language;
        try
        {
            foreach (string locale in new[] { "en", "zh-CN" })
            foreach (int dpi in new[] { 96, 144, 192 })
            foreach (var size in new[] { (980, 620), (1440, 900) })
            {
                L.SetLanguage(locale);
                var map = OsuBeatmapReader.Read("osu file format v14\n[General]\nMode:0\n[Difficulty]\nSliderMultiplier:1\n[TimingPoints]\n0,500,4,1,0,100,1,0\n[HitObjects]\n100,100,1000,2,0,L|200:200,1,141.421356237\n");
                map.DurationMs = 10000;
                var editor = new EditorView(false); editor.LoadDocument(map); editor.ToggleOsuCanvas();
                editor.UpdateTransport(1000, 10000, true, false, false, null, null);
                canvas.Resize(size.Item1 * dpi / 96, size.Item2 * dpi / 96, dpi); Paint();
                editor.KeyDown(65, true, false); editor.KeyDown('R', true, true); Paint("rotation");
                if (!editor.RotationVisible) throw new InvalidOperationException("Native rotation dialog did not open.");
                editor.TextInput('9'); editor.TextInput('0');
                Paint("rotation-preview");
                if (editor.Document.ImportedSliders[0].X != 100 || !editor.RotationVisible)
                    throw new InvalidOperationException("Native rotation was not previewed before confirmation.");
                var bounds = editor.RotationBounds;
                editor.PointerDown(bounds.X + 20, bounds.Y + 20, 0, false, false);
                editor.PointerMove(bounds.X + 60, bounds.Y + 40, false, false);
                editor.PointerUp(bounds.X + 60, bounds.Y + 40, 0); Paint("rotation-moved");
                if (editor.RotationBounds.X != bounds.X + 40 || editor.RotationBounds.Y != bounds.Y + 20)
                    throw new InvalidOperationException("Native rotation window did not move.");
                editor.KeyDown(27, false, false); Paint();
                if (!editor.Document.ContentEquals(map)) throw new InvalidOperationException("Native rotation preview did not cancel.");
                editor.KeyDown('R', true, true); editor.TextInput('9'); editor.TextInput('0');
                editor.KeyDown(13, false, false); Paint("rotated");
                if (editor.RotationVisible || editor.Document.ImportedSliders[0].TimeMs != 1000)
                    throw new InvalidOperationException("Native rotation dialog did not apply.");
                if (editor.Document.ImportedSliders[0].X != 100 || !OsuBeatmapWriter.Serialize(editor.Document).ObjectSequenceMatches)
                    throw new InvalidOperationException("Native rotation failed geometry publication or export.");
                editor.KeyDown('Z', true, false); editor.KeyDown(65, true, false);
                editor.KeyDown('F', true, true); Paint("stream");
                if (!editor.StreamDialogVisible) throw new InvalidOperationException("Native Stream dialog did not open.");
                editor.KeyDown(13, false, false); Paint("stream-result");
                if (editor.Document.Fruits.Select(f => f.Y).Distinct().Count() < 2)
                    throw new InvalidOperationException("Native Stream discarded geometric Y.");
                editor.KeyDown('Z', true, false); editor.KeyDown('P', true, true); Paint("timing-audio");
                if (!editor.TimingFields.Any(f => f.Key == "volume"))
                    throw new InvalidOperationException("Native inherited timing shortcut did not open Audio.");
                editor.KeyDown(27, false, false);
                if (!editor.Document.ContentEquals(map)) throw new InvalidOperationException("Native feedback checks did not restore content.");
                var catchMap = new MapDocument { DurationMs = 10000 };
                var track = new CurveTrack { Kind = CurveKind.Bezier };
                track.Nodes.AddRange([new() { TimeMs = 1000, X = 180, HandleOut = new(150, 30) },
                    new() { TimeMs = 1500, X = 260, HandleIn = new(-150, -20) }]); catchMap.Tracks.Add(track);
                editor.LoadDocument(catchMap); if (editor.IsOsuCanvas) editor.ToggleOsuCanvas(); Paint();
                editor.KeyDown(65, true, false); editor.KeyDown('R', true, true);
                editor.TextInput('5'); Paint("catch-rotation-preview");
                if (editor.Document.Tracks[0].Nodes[0].TimeMs != 1000 || editor.Document.Tracks[0].Nodes[^1].TimeMs != 1500)
                    throw new InvalidOperationException("Native catch rotation moved its time interval.");
                if (editor.Document.ContentEquals(catchMap)) throw new InvalidOperationException("Native catch rotation did not preview a new shape.");
                editor.KeyDown(65, true, false); editor.TextInput('1'); editor.TextInput('8'); editor.TextInput('0'); Paint("catch-rotation-limit");
                if (CurveMath.Validate(editor.Document).Count != 0 || editor.Document.Tracks[0].Nodes[0].TimeMs != 1000
                    || editor.Document.Tracks[0].Nodes[^1].TimeMs != 1500)
                    throw new InvalidOperationException("Native rotation control did not stop at valid Catch geometry.");
                editor.KeyDown(27, false, false); Paint();
                if (!editor.Document.ContentEquals(catchMap)) throw new InvalidOperationException("Native catch preview did not cancel.");
                var arcMap = new MapDocument { DurationMs = 10000 };
                var arcTrack = new CurveTrack { Kind = CurveKind.Bezier };
                var arcCurve = new ControlCurve { Kind = ControlCurveKind.CircularArc, ReferenceScale = .4 };
                arcCurve.Controls.Add(new() { Offset = new(250, 40) });
                arcTrack.Nodes.AddRange([new() { TimeMs = 1000, X = 180, OutgoingCurve = arcCurve }, new() { TimeMs = 1500, X = 180 }]);
                arcMap.Tracks.Add(arcTrack); editor.LoadDocument(arcMap); Paint();
                editor.RestoreAudioDiagnosticPosition(1000); editor.SetSliderEditingMode(SliderEditingMode.PenTool); editor.KeyDown('1', false, false); Paint();
                editor.KeyDown(65, true, false); editor.KeyDown('R', true, true); editor.TextInput('5'); Paint();
                bounds = editor.RotationBounds;
                editor.PointerDown(bounds.X + 20, bounds.Y + 20, 0, false, false);
                editor.PointerMove(30, 60, false, false); editor.PointerUp(30, 60, 0); Paint("compact-arc-rotation");
                if (editor.Document.Tracks[0].Nodes.Count > 9 || CurveMath.Validate(editor.Document).Count != 0)
                    throw new InvalidOperationException("Native arc rotation produced excessive or invalid pen anchors.");
                editor.KeyDown(27, false, false); Paint();
                if (!editor.Document.ContentEquals(arcMap)) throw new InvalidOperationException("Native compact arc preview did not cancel exactly.");

                var dense = new MapDocument { DurationMs = 10000, BeatLengthMs = 500 };
                foreach (var x in new[] { 144, 338, 144, 144, 174, 204, 234, 264 })
                    dense.Fruits.Add(new() { X = x, Y = 192, TimeMs = 1000 + dense.Fruits.Count * 105 });
                if (Environment.GetCommandLineArgs().Contains("--osu-configured-skin"))
                {
                    var configured = LibrarySettings.Load();
                    editor.LibrarySettings.Workspace = Path.Combine(folder, "skin-workspace");
                    editor.LibrarySettings.SelectedSkin = configured.SelectedSkin;
                    editor.LibrarySettings.DefaultSkin = configured.DefaultSkin;
                    editor.InitializeSkin();
                }
                editor.LoadDocument(dense);
                if (!editor.IsOsuCanvas) editor.ToggleOsuCanvas();
                editor.UpdateTransport(1000, 10000, true, false, false, null, null);
                editor.KeyDown('1', false, false); Paint();
                var analysis = editor.OsuMovementAnalysisBounds;
                editor.PointerDown(analysis.X + 5, analysis.Y + 5, 0, false, false);
                editor.PointerUp(analysis.X + 5, analysis.Y + 5, 0); Paint("movement-stack");
                editor.UpdateTransport(1280, 10000, true, false, false, null, null); Paint("movement-fade");
                if (!editor.MovementAnalysisEnabled || !editor.Document.ContentEquals(dense))
                    throw new InvalidOperationException("Native analysis overlay lost its state or modified the map.");

                var stored = new MapDocument
                {
                    DurationMs = 10000,
                    BeatmapRandomizer = new() { Enabled = true, Strength = 72,
                        Distribution = RandomizerDistribution.Binary, PreserveHyperdashes = false }
                };
                foreach (var x in new[] { 144, 338, 186, 298, 158, 332 })
                {
                    int i = stored.Fruits.Count;
                    stored.Fruits.Add(new() { Id = new Guid(i + 1, 0, 0, new byte[8]), X = x, Y = 100 + i * 45, TimeMs = 1000 + i * 200 });
                }
                editor.LoadDocument(stored);
                editor.UpdateTransport(925, 10000, true, false, false, null, null);
                editor.ShowRandomDock();
                if (!editor.IsOsuCanvas) editor.ToggleOsuCanvas();
                Paint("stored-settings-legacy");
                editor.ToggleOsuCanvas();
                Paint("stored-settings-catch");
                if (!editor.Document.ContentEquals(stored))
                    throw new InvalidOperationException("Viewing saved settings modified the map.");

                var precision = new MapDocument { DurationMs = 10000, CircleSize = 5 };
                foreach (int x in new[] { 100, 100, 100, 200, 200, 200, 180, 140, 250, 120, 100, 180, 195, 300, 175, 410, 100 })
                {
                    int i = precision.Fruits.Count;
                    precision.Fruits.Add(new() { X = x, Y = 80 + 44 * (i % 5), TimeMs = 1000 + 90 * i });
                }
                editor.LoadDocument(precision);
                if (!editor.IsOsuCanvas) editor.ToggleOsuCanvas();
                editor.KeyDown('1', false, false);
                SelectNote(2);
                var mode = editor.MovementModeBounds ?? throw new InvalidOperationException("Missing movement mode switch.");
                editor.PointerDown(mode.X + 8, mode.Y + 8, 0, false, false);
                editor.PointerUp(mode.X + 8, mode.Y + 8, 0);
                editor.PointerMove(0, 0, false, false); Paint("movement-precision");
                SelectNote(6); Paint("movement-precision-lenient");
                SelectNote(8); Paint("movement-precision-very-tight");
                SelectNote(1); Paint("movement-precision-missing");
                if (!editor.CaptureDockLayouts().Mapping!.ShowPrecision || !editor.Document.ContentEquals(precision))
                    throw new InvalidOperationException("Precision mode did not toggle independently of content.");

                void SelectNote(int index)
                {
                    var fruit = precision.Fruits[index];
                    editor.UpdateTransport(fruit.TimeMs, 10000, true, false, false, null, null); Paint();
                    var at = editor.OsuCanvasScreen(fruit.X, fruit.Y);
                    editor.PointerDown(at.X, at.Y, 0, false, false);
                    editor.PointerUp(at.X, at.Y, 0);
                    editor.PointerMove(0, 0, false, false); Paint();
                    if (!editor.SelectedObjectIds.Contains(fruit.Id))
                        throw new InvalidOperationException("Precision selection missed the target note.");
                }

                void Paint(string? name = null)
                {
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    do
                    {
                        canvas.Begin(); editor.Render(canvas, size.Item1, size.Item2); canvas.End();
                        if (watch.Elapsed.TotalSeconds > 15) throw new InvalidOperationException("Native feedback validation did not settle.");
                    } while (editor.LegacyDropletRefreshBusy);
                    if (name is null) return;
                    canvas.Begin(); editor.Render(canvas, size.Item1, size.Item2);
                    canvas.End(capture: () =>
                    {
                        var frame = canvas.CapturePixels();
                        using var output = new BinaryWriter(File.Create(Path.Combine(folder, $"{name}-{locale}-{size.Item1}x{size.Item2}-{dpi}.bmp")));
                        output.Write((ushort)0x4D42); output.Write(54 + frame.Pixels.Length); output.Write(0); output.Write(54);
                        output.Write(40); output.Write(frame.Width); output.Write(-frame.Height); output.Write((ushort)1); output.Write((ushort)32);
                        output.Write(0); output.Write(frame.Pixels.Length); output.Write(0); output.Write(0); output.Write(0); output.Write(0); output.Write(frame.Pixels);
                    });
                }
            }
        }
        finally { L.SetLanguage(language); }
    }
}
