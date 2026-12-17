using FruitsAtelier.App.Editor;
using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Diagnostics;

internal static class LibraryFavouriteRenderCheck
{
    internal static void Run(D2DCanvas canvas, int width, int height)
    {
        canvas.Begin();
        bool starLoaded = canvas.Image(Path.Combine(AppContext.BaseDirectory, "assets", "icons", "library", "favourite-star.png"), new(219.6f, 174.6f, 16, 16));
        canvas.End();
        if (!starLoaded) throw new InvalidOperationException("Native favourite star image could not be drawn.");
        string language = L.Language;
        try
        {
            foreach (string locale in new[] { "en", "zh-CN" })
            {
                L.SetLanguage(locale);
                string root = Path.GetFullPath(Path.Combine("artifacts", "tests", "favourites-native", Guid.NewGuid().ToString()));
                var map = new MapDocument { Name = "Favourite card", IsDemo = false };
                SongSetup.Set(map, "Metadata", "Creator", "Local mapper");
                WorkspaceProject.Create(root, BeatmapProject.FromDocuments([map]), "");
                var view = new EditorView(false);
                view.InitializeLibrary(true, new LibrarySettings { Workspace = root, MapperUsernames = ["Local mapper"] }); Wait(0);
                Click(40, 150); Wait(1);
                view.PointerDown(320, width < 1188 ? 222 : 190, 2, false, false); Paint();
                Click(340, width < 1188 ? 242 : 210); Wait(1);
                Click(40, 196); Wait(1);
                if (view.LibrarySetTotal != 1) throw new InvalidOperationException("Native favourite category did not show its card.");
                view.PointerDown(320, width < 1188 ? 222 : 190, 2, false, false); Paint();
                Click(340, width < 1188 ? 242 : 210); Wait(0);
                if (view.LibrarySetTotal != 0 || view.IsDirty) throw new InvalidOperationException("Native favourite removal did not clear the list without content edits.");
                view.CloseLibrary();
                AppLog.Write($"Library favourites native check passed: {locale}, {width}x{height}, context action, star rendering and category removal.");

                void Paint() { canvas.Begin(); view.Render(canvas, width, height); canvas.End(); }
                void Click(float x, float y)
                {
                    view.PointerDown(x, y, 0, false, false); view.PointerUp(x, y, 0); Paint();
                }
                void Wait(int expected)
                {
                    for (int i = 0; i < 400; i++)
                    {
                        Paint();
                        if (!view.LibraryLoading && view.LibrarySetTotal == expected) return;
                        Thread.Sleep(10);
                    }
                    throw new InvalidOperationException("Native favourite library did not settle.");
                }
            }
        }
        finally { L.SetLanguage(language); }
    }
}
