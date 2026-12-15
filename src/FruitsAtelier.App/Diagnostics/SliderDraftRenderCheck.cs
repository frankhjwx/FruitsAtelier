using FruitsAtelier.App.Editor;
using FruitsAtelier.App.Rendering;
using FruitsAtelier.App.Platform;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Diagnostics;

internal static class SliderDraftRenderCheck
{
    internal static void Run(D2DCanvas canvas, int width, int height)
    {
        foreach (var mode in Enum.GetValues<SliderEditingMode>())
        {
            var view = new EditorView(false);
            view.LoadDocument(new MapDocument { DurationMs = 10000 });
            view.SetSliderEditingMode(mode);
            Paint(); view.KeyDown('B', false, false); Paint();
            var bounds = view.PlayfieldBounds;
            float x = bounds.X + bounds.Width * .25f, y = bounds.Bottom - bounds.Height * .25f;
            Click(x, y);
            for (int i = 0; i < 20; i++)
            {
                view.PointerMove(x + bounds.Width * (.1f + i * .01f), y - bounds.Height * (.1f + i * .01f), false, false);
                Paint();
                if (view.MovementOverlayBounds is null || view.DistanceReadout.Previous is null)
                    throw new InvalidOperationException("Native slider preview endpoint is missing its DS or movement indicator.");
            }
            Click(x + bounds.Width * .4f, y - bounds.Height * .4f);
            view.KeyDown(13, false, false);
            if (!view.ConversionRefreshing) throw new InvalidOperationException("Native slider finish did not defer conversion.");
            var deadline = DateTime.UtcNow.AddSeconds(15);
            do { Paint(); Thread.Sleep(1); } while (view.ConversionRefreshing && DateTime.UtcNow < deadline);
            if (view.ConversionRefreshing || !view.Conversion.Success || view.Document.Tracks.Count != 1)
                throw new InvalidOperationException("Native slider draft did not complete.");
            var expected = OsuBeatmapWriter.Serialize(view.Document, view.CompensateTinyDroplets);
            if (!expected.ObjectSequenceMatches) throw new InvalidOperationException("Native slider draft did not export correctly.");
            view.KeyDown('Z', true, false); Paint();
            if (view.Document.Tracks.Count != 0) throw new InvalidOperationException("Native slider undo failed.");
            view.NewProject();
            void Paint() { canvas.Begin(); view.Render(canvas, width, height); canvas.End(); }
            void Click(float px, float py)
            {
                view.PointerDown(px, py, 0, false, true); Paint();
                view.PointerUp(px, py, 0); Paint();
            }
        }
        string previous = L.Language;
        try
        {
            foreach (string language in new[] { "en", "zh-CN" })
            {
                L.SetLanguage(language);
                var editor = new EditorView(false);
                var map = new MapDocument { DurationMs = 10000 };
                map.DistanceSnapRatios.AddRange([1.6, 2]);
                editor.LoadDocument(map);
                Paint();
                var tool = editor.ToolButtonBounds[2];
                editor.PointerMove(tool.X + 10, tool.Y + 10, false, false);
                Paint("flyout");
                var menu = editor.DrawingFlyoutBounds;
                if (menu.Bottom > editor.CanvasPlotBounds.Bottom || menu.Right > width)
                    throw new InvalidOperationException("Drawing modes extend outside the canvas.");
                editor.OpenSettings(); Paint();
                var settings = editor.SettingsBounds;
                Click(settings.X + 40, settings.Y + 78 + 5 * 48 + 16);
                editor.Wheel(settings.X + 300, settings.Y + 200, -1200, false); Paint();
                var preview = editor.DrawingPreviewBounds;
                if (preview.Width <= 0 || preview.Bottom >= settings.Bottom - 80)
                    throw new InvalidOperationException("Freehand settings unavailable.");
                editor.PointerDown(preview.X + 15, preview.Bottom - 20, 0, false, false);
                for (int i = 1; i <= 24; i++)
                    editor.PointerMove(preview.X + 15 + (preview.Width - 30) * i / 24,
                        preview.Bottom - 20 - (preview.Height - 40) * i / 24 - 6 * MathF.Sin(i * .6f), false, false);
                editor.PointerUp(preview.Right - 15, preview.Y + 20, 0); Paint("settings");
                editor.KeyDown(27, false, false); editor.KeyUp(27);
                editor.PointerMove(tool.X + 10, tool.Y + 10, false, false); Paint();
                Click(menu.X + 40, menu.Y + 83);
                if (!editor.FreehandPlacement) throw new InvalidOperationException("Freehand mode unavailable.");
                var field = editor.PlayfieldBounds;
                float x = field.X + field.Width * .44f, y = field.Bottom - field.Height * .36f;
                editor.PointerMove(x, y, false, false); Paint();
                editor.PointerDown(x, y, 0, false, false);
                for (int i = 1; i <= 32; i++)
                    editor.PointerMove(x + field.Width * .18f * MathF.Sin(MathF.PI * i / 16), y - field.Height * i / 60, false, false);
                Paint("stroke");
                float endY = y - field.Height * 32 / 60;
                double start = editor.PlayheadMs, zoom = editor.CanvasZoom;
                editor.Wheel(x, endY, -120, false); Paint();
                editor.Wheel(x, endY, -120, false, alt: true); Paint();
                if (editor.PlayheadMs <= start || editor.CanvasZoom >= zoom || !editor.WantsCapture)
                    throw new InvalidOperationException("Freehand navigation failed.");
                editor.PointerUp(x, endY, 0); Paint();
                if (editor.Document.Tracks.Count != 1 || editor.WantsCapture)
                    throw new InvalidOperationException($"Freehand release failed at {width}×{height}. {editor.PerformanceContext}");
                editor.OpenDistanceSnapDialog(); Paint();
                var flowToggle = editor.FlowSnapToggleBounds;
                Click(flowToggle.X + 10, flowToggle.Y + 12);
                editor.PointerMove(0, 0, false, false); Paint("distance");
                editor.KeyDown(27, false, false); editor.KeyUp(27);

                editor.LibrarySettings.SliderDrawing = new() { FlowSnap = true };
                CheckFlow("flow", 370, 256, 176, 145, 130);
                CheckFlow("flow-forecast", 260.64, 361.44, 421.92, 380, 442.08);
                CheckFlow("slider-turn", 355, 380, 308, 155, 139, slider: true);
                CheckFlow("flow-arc", 433.92, 408.96, 311.04, 311, 140.16);
                CheckFlow("flow-reversal", 256, 409.6, 334.72, 215, 211.6, beatsAhead: .25);
                CheckFlow("flow-outside", 384, 350.4, 226.56, 160, null, beatsAhead: .75);
                CheckFlow("circle-turn", 356, 394, 356, 202, 242);

                var fractional = new MapDocument { DurationMs = 90000, BeatLengthMs = 342.85714285714, TimingOffsetMs = 427, CircleSize = 4.2 };
                var timing = new TimingMap.Lookup(fractional);
                var arc = new CurveTrack { Kind = CurveKind.Bezier };
                arc.Nodes.Add(new Anchor { TimeMs = timing.Snap(79626, 4), X = 344, HandleOut = new(115, 100) });
                arc.Nodes.Add(new Anchor { TimeMs = timing.Snap(79969, 4), X = 448, HandleIn = new(-115, 35) });
                fractional.Tracks.Add(arc);
                fractional.Fruits.Add(new Fruit { TimeMs = timing.Snap(80141, 4), X = 387 });
                CheckFlowPlacement("flow-half-beat", fractional, timing.Snap(80312, 4), 274, 250 + 2d / 3,
                    seekTime: arc.Nodes[0].TimeMs + fractional.BeatLengthMs * (height >= 900 ? .25 : .5));
                editor.NewProject();

                void CheckFlow(string name, double first, double second, double third, double pointer, double? snapX,
                    bool slider = false, double beatsAhead = .5)
                {
                    var turn = new MapDocument { DurationMs = 5000, BeatLengthMs = height >= 900 ? 400 : 500 };
                    double start = turn.BeatLengthMs / 4, step = 2 * start;
                    double targetTime = start + 2 * step + beatsAhead * turn.BeatLengthMs;
                    if (slider)
                    {
                        var line = new CurveTrack { Kind = CurveKind.Linear };
                        line.Nodes.Add(new Anchor { TimeMs = start, X = first });
                        line.Nodes.Add(new Anchor { TimeMs = start + step, X = second });
                        turn.Tracks.Add(line);
                    }
                    else
                    {
                        turn.Fruits.Add(new Fruit { TimeMs = start, X = first });
                        turn.Fruits.Add(new Fruit { TimeMs = start + step, X = second });
                    }
                    turn.Fruits.Add(new Fruit { TimeMs = start + 2 * step, X = third });
                    CheckFlowPlacement(name, turn, targetTime, pointer, snapX);
                }

                void CheckFlowPlacement(string name, MapDocument turn, double targetTime, double pointer, double? snapX, double? seekTime = null)
                {
                    var project = BeatmapProject.FromDocuments([turn]);
                    editor.LibrarySettings.MapEditingPreferences[project.Difficulties[0].Id] = new() { MovementAnalysis = true };
                    editor.LoadProject(project);
                    editor.KeyDown('F', false, false); editor.KeyUp('F'); Paint();
                    var lane = editor.PlayfieldBounds;
                    if (seekTime is double position) editor.RestoreAudioDiagnosticPosition(position);
                    else editor.Wheel(lane.X + lane.Width / 2, lane.Bottom - 30, height >= 900 ? -240 : -480, false);
                    Paint();
                    float y = lane.Bottom - (float)((targetTime - editor.ViewStartMs) * editor.PixelsPerMs);
                    float X(double value) => lane.X + lane.Width * (float)value / 512;
                    editor.PointerMove(X(pointer), y, false, false); Paint(name);
                    if (!editor.FlowForecastNeedsRedraw) throw new InvalidOperationException($"Missing animated guide for {name}.");
                    double click = snapX + 12 ?? 4;
                    editor.PointerMove(X(click), y, false, false); Paint();
                    Click(X(click), y);
                    double expected = snapX ?? click;
                    var fruit = editor.Document.Fruits[^1];
                    if (Math.Abs(fruit.TimeMs - targetTime) > .01 || Math.Abs(fruit.X - expected) > .01)
                        throw new InvalidOperationException($"Native {name} at {width}×{height} placed ({fruit.TimeMs}, {fruit.X}), expected ({targetTime}, {expected}).");
                    if (seekTime.HasValue)
                    {
                        editor.KeyDown('1', false, false); editor.KeyUp('1');
                        editor.PointerMove(0, 0, false, false); Paint("flow-selected");
                        if (!editor.SelectedObjectIds.Contains(fruit.Id) || !editor.FlowForecastNeedsRedraw)
                            throw new InvalidOperationException("Missing incoming guide for the selected fruit.");
                        Click(X(100), y);
                        Paint("flow-select");
                        if (editor.SelectedObjectIds.Count != 0 || !editor.FlowForecastNeedsRedraw)
                            throw new InvalidOperationException("Missing guide after clearing the selection.");
                    }
                }

                void Click(float px, float py)
                {
                    editor.PointerDown(px, py, 0, false, false); editor.PointerUp(px, py, 0); Paint();
                }
                void Paint(string? name = null)
                {
                    canvas.Begin(); editor.Render(canvas, width, height);
                    canvas.End(capture: name is null ? null : () =>
                    {
                        string folder = Directory.CreateDirectory("artifacts/tests/slider-drawing").FullName;
                        var frame = canvas.CapturePixels();
                        MappingCanvasRenderCheck.WriteBitmap(Path.Combine(folder, $"{name}-{language}-{frame.Width}.bmp"),
                            frame.Width, frame.Height, frame.Pixels);
                    });
                }
            }
        }
        finally { L.SetLanguage(previous); }
        AppLog.Write($"Slider draft rendering passed: {width}x{height}, all placement modes, background completion and undo.");
    }
}
