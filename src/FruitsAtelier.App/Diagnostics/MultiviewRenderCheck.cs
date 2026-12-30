using FruitsAtelier.App.Editor;
using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Diagnostics;

internal static class MultiviewRenderCheck
{
    internal static void Run(D2DCanvas canvas)
    {
        string language = L.Language;
        string folder = Path.GetFullPath("artifacts/tests/multiview/native");
        string songs = Path.Combine(folder, "osu", "Songs");
        string workspace = Path.Combine(folder, "Workspace");
        Directory.CreateDirectory(workspace);
        foreach (string title in new[] { "Citrus Bloom", "Night Parade", "Paper Planes" })
        {
            string set = Directory.CreateDirectory(Path.Combine(songs, title)).FullName;
            foreach (string name in new[] { "Platter", "Rain" })
                File.WriteAllText(Path.Combine(set, name + ".osu"), $"osu file format v14\n[General]\nMode:2\n[Metadata]\nTitle:{title}\nArtist:Luma\nCreator:Mapper\nVersion:{name}\n[Difficulty]\nCircleSize:4\n[TimingPoints]\n0,500,4,1,0,100,1,0\n[HitObjects]\n220,192,400,1,0,0:0:0:0:\n");
        }
        try
        {
            foreach (string locale in new[] { "en", "zh-CN" })
            foreach (var (w, h, dpi) in new[] { (980, 620, 96), (1440, 900, 144), (1040, 695, 192) })
            {
                L.SetLanguage(locale);
                canvas.Resize(w * dpi / 96, h * dpi / 96, dpi);
                var view = new EditorView(false);
                try
                {
                    view.InitializeLibrary(false, new() { Workspace = workspace, Songs = songs });
                    var project = BeatmapProject.FromDocuments(new[] { "Salad", "Platter", "Rain", "Overdose" }.Select((name, i) =>
                    {
                        var map = DemoMap.Create();
                        map.TimingPoints.Add(new() { TimeMs = 0, BeatLengthMs = 500, Effects = 1 });
                        map.Fruits.RemoveAll(f => f.TimeMs < 2400 && f.TimeMs % (1000 / (1 << Math.Min(i, 2))) != 0);
                        map.CircleSize = 2 + i;
                        SongSetup.Set(map, "Metadata", "Version", name);
                        return map;
                    }));
                    var initial = project.Difficulties[2].Id;
                    view.LibrarySettings.MapEditingPreferences[initial] = new() { MovementAnalysis = true };
                    view.LoadProject(project, initial);
                    Wait();
                    if (dpi != 192 && !view.CatchPreviewVisible)
                    {
                        var dock = view.DockToggleBounds(false);
                        Click(dock.X + 8, dock.Y + 8);
                    }
                    var plot = view.CanvasPlotBounds;
                    var timeline = view.ObjectTimelineBounds;
                    var button = view.MappingCanvasSelectorBounds;
                    Click(button.X + 5, button.Y + 5);
                    Click(button.X + 20, button.Bottom + 80);
                    if (!view.MultiviewVisible) throw new InvalidOperationException("Multiview selector did not open.");
                    if (plot != view.CanvasPlotBounds || timeline != view.ObjectTimelineBounds || button != view.MappingCanvasSelectorBounds)
                        throw new InvalidOperationException("The editor layout moved when entering multiview.");
                    bool compact = plot.Width < 400;
                    float modeWidth = Math.Min(145, (plot.Width - 170) / 2);
                    float labelWidth = plot.Width >= 680 || compact && plot.Width >= 220 ? 68 : 0;
                    var zoom = view.ZoomSliderBounds;
                    double initialZoom = view.CanvasZoom;
                    Click(zoom.X + zoom.Width * .02f / .9f, zoom.Y + 10);
                    Wait();
                    Paint("zoom-two");
                    Click(plot.X + (compact ? 0 : modeWidth * 2 + 14) + labelWidth + 86, plot.Y - 11 + (compact ? 29 : 0));
                    Wait();
                    Paint("zoom-four");
                    Click(zoom.X + zoom.Width * (float)((initialZoom - .1) / .9), zoom.Y + 10);
                    var activate = view.MultiviewActivationBounds(3);
                    Click(activate.X + 8, activate.Y + 8);
                    Wait();
                    if (!view.MovementAnalysisEnabled) throw new InvalidOperationException("Movement indicators were disabled by activation.");
                    Paint("lanes");
                    Click(plot.X + (compact ? 20 : modeWidth + 24), plot.Y - 11);
                    if (compact) Click(plot.X + 30, plot.Y + 52);
                    Paint("compare");
                    var field = view.PlayfieldBounds;
                    Click(plot.X + plot.Right - field.X - field.Width / 2, plot.Y + plot.Height / 2 + 3);
                    Wait();
                    if (!view.IsEditingText) throw new InvalidOperationException("Comparison library did not open.");
                    Paint("library");
                    view.KeyDown(13, false, false);
                    Wait();
                    var external = view.MultiviewActivationBounds(1);
                    Click(external.X + 8, external.Y + 8);
                    Wait();
                    Paint("external");
                    if (view.Document.Fruits.Count != 1 || view.DifficultyCount != 4)
                        throw new InvalidOperationException($"Expected a single external note, got {view.Document.Fruits.Count} on {view.CurrentDifficultyName} at {external}.");
                    view.KeyDown('A', true, false);
                    view.KeyDown(46, false, false);
                    var local = view.MultiviewActivationBounds(0);
                    Click(local.X + 8, local.Y + 8);
                    if (!view.DiscardConfirmationVisible) throw new InvalidOperationException("Missing difficulty save prompt.");
                    Paint("unsaved");
                    view.KeyDown(27, false, false);
                    view.KeyDown('Z', true, false);
                    view.KeyDown(27, false, false);
                    if (view.IsDirty || view.MultiviewVisible || view.CurrentDifficultyName != "Overdose")
                        throw new InvalidOperationException("Exit did not restore the local difficulty.");
                }
                finally { view.StopFileMonitoring(); }

                void Click(float x, float y)
                {
                    view.PointerDown(x, y, 0, false, false); view.PointerUp(x, y, 0); Paint();
                }
                void Wait()
                {
                    var deadline = DateTime.UtcNow.AddSeconds(20);
                    do
                    {
                        Paint();
                        if (!view.MediaNeedsRedraw && !view.LibraryOpening && !view.LibraryLoading && !view.StarRatingsRefreshing) return;
                        Thread.Sleep(10);
                    } while (DateTime.UtcNow < deadline);
                    throw new TimeoutException("Preparing multiview.");
                }
                void Paint(string? name = null)
                {
                    canvas.Begin(); view.Render(canvas, w, h);
                    canvas.End(capture: name is null ? null : () =>
                    {
                        var frame = canvas.CapturePixels();
                        MappingCanvasRenderCheck.WriteBitmap(Path.Combine(folder, $"{name}-{locale}-{dpi}.bmp"),
                            frame.Width, frame.Height, frame.Pixels);
                    });
                }
            }
        }
        finally { L.SetLanguage(language); }
    }
}
