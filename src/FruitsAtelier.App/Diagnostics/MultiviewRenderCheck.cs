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
                File.WriteAllText(Path.Combine(set, name + ".osu"), $"osu file format v14\n[General]\nMode:2\n[Metadata]\nTitle:{title}\nArtist:Luma\nCreator:Mapper\nVersion:{name}\n[HitObjects]\n220,192,400,1,0,0:0:0:0:\n");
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
                        map.Fruits.RemoveAll(f => f.TimeMs < 2400 && f.TimeMs % (1000 / (1 << Math.Min(i, 2))) != 0);
                        map.CircleSize = 2 + i;
                        SongSetup.Set(map, "Metadata", "Version", name);
                        return map;
                    }));
                    view.LoadProject(project, project.Difficulties[2].Id);
                    Wait();
                    var button = view.MappingCanvasSelectorBounds;
                    Click(button.X + 5, button.Y + 5);
                    Click(button.X + 20, button.Bottom + 80);
                    if (!view.MultiviewVisible) throw new InvalidOperationException("Multiview selector did not open.");
                    Click(126, 248);
                    Wait();
                    Paint("lanes");
                    Click(40, 175);
                    Click(w * .75f + 52, (view.CanvasPlotBounds.Y + view.CanvasPlotBounds.Bottom) / 2 - 28);
                    Wait();
                    if (!view.IsEditingText) throw new InvalidOperationException("Comparison library did not open.");
                    Paint("library");
                    view.KeyDown(27, false, false);
                    view.KeyDown(27, false, false);
                    if (view.IsDirty || view.MultiviewVisible) throw new InvalidOperationException("Exit changed the project.");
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
