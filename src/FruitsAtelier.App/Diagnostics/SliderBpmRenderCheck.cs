using FruitsAtelier.App.Editor;
using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Diagnostics;

internal static class SliderBpmRenderCheck
{
    internal static void Run(D2DCanvas canvas)
    {
        string folder = Path.GetFullPath("artifacts/tests/slider-bpm/native");
        Directory.CreateDirectory(folder);
        string language = L.Language;
        const System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        try
        {
            foreach (string locale in new[] { "en", "zh-CN" })
            foreach (var size in new[] { (980, 620), (1440, 900) })
            {
                L.SetLanguage(locale);
                var map = new MapDocument { EnableSliderBpmMultiplier = true, DurationMs = 10000 };
                var track = new CurveTrack { BpmMultiplier = 4, CompensateTinyDroplets = false };
                track.Nodes.AddRange([new() { TimeMs = 1000, X = 100 }, new() { TimeMs = 2000, X = 200 }]);
                map.Tracks.Add(track);
                var editor = new EditorView(false);
                editor.DecodePaletteImage = D2DCanvas.DecodeStoryboardImage;
                editor.RequestMediaFile = (_, answer) => answer(Path.Combine(AppContext.BaseDirectory, "assets", "branding", "mark.png"));
                editor.LoadDocument(map.DeepClone());
                canvas.Resize(size.Item1, size.Item2, 96); Paint();
                for (int i = 0; editor.LibraryOpening && i < 1000; i++) { Thread.Sleep(5); Paint(); }
                Paint("aspire-off");
                if (editor.BpmMultiplierBounds.Width > 0 || editor.DisplayedTiming.Any(p => p.Uninherited && p.TimeMs == 1000))
                    throw new InvalidOperationException("Disabled Aspire controls on a multiplier map");
                editor.OpenSettings(); Paint();
                var experimental = editor.ExperimentalSettingsBounds;
                Click(experimental.X + 8, experimental.Y + 8);
                var aspire = editor.AspireMappingToggleBounds;
                Click(aspire.X + 10, aspire.Y + 10); Paint("experimental");
                editor.ApplySettings(persist: false); editor.KeyDown(27, false, false); Paint();
                if (editor.BpmMultiplierBounds.Width <= 0 || !editor.DisplayedTiming.Any(p => p.Uninherited && p.TimeMs == 1000)
                    || editor.IsDirty || !editor.Document.ContentEquals(map))
                    throw new InvalidOperationException("Opt-in must reveal existing multipliers without editing the difficulty");
                var selector = editor.MappingCanvasSelectorBounds;
                float tabY = selector.Bottom + 15;
                Click(selector.X + 40, tabY);
                if (!editor.AspireActive) throw new InvalidOperationException("Aspire entry");
                selector = editor.MappingCanvasSelectorBounds;
                tabY = selector.Bottom + 15;
                Click(selector.X + 40, tabY + 29);
                if (!editor.DodgeActive) throw new InvalidOperationException("Dodge entry");
                var field = editor.PlayfieldBounds;
                float midX = field.X + field.Width / 2, midY = field.Y + field.Height / 2;
                editor.PointerMove(midX + field.Width * .11f, midY, false, false);
                Paint("dodge");
                var corridor = editor.ToolButtonBounds[2];
                editor.PointerMove(corridor.X + 8, corridor.Y + 8, false, false);
                Paint("corridor-tools");
                Click(corridor.X + 8, corridor.Y + 8);
                editor.SetSliderEditingMode(SliderEditingMode.OsuLegacy);
                Click(midX, midY + field.Height * .16f);
                Click(midX + field.Width * .10f, midY - field.Height * .05f);
                editor.PointerMove(midX, midY - field.Height * .26f, false, false);
                Paint("corridor");
                editor.KeyDown(27, false, false); Paint();
                if (!editor.Document.ContentEquals(map)) throw new InvalidOperationException("Corridor cancellation");
                Click(midX, midY + field.Height * .16f);
                Click(midX + field.Width * .10f, midY - field.Height * .05f);
                editor.PointerDown(midX, midY - field.Height * .26f, 2, false, false);
                editor.PointerUp(midX, midY - field.Height * .26f, 2); Paint();
                if (editor.Document.Tracks.Count != 3) throw new InvalidOperationException("Corridor placement " + editor.StatusMessage);
                editor.KeyDown('1', false, false); Paint();
                var member = editor.Document.Fruits.First(f => f.Dtb is not null);
                Click(field.X + field.Width * (float)member.X / 512, field.Bottom - (float)((member.TimeMs - editor.ViewStartMs) * editor.PixelsPerMs));
                if (editor.SelectedObjectIds.Count != editor.Document.Fruits.Count + 2) throw new InvalidOperationException("Corridor group");
                Paint("element");
                var wall = editor.Document.Tracks.First(t => t.Dtb is not null);
                var control = SliderControlEditing.Vertices(wall).Single(v => v.Type is null).Point;
                float cx = field.X + field.Width * (float)(control.X - wall.Dtb!.OffsetX) / 512;
                float cy = field.Bottom - (float)((control.TimeMs - editor.ViewStartMs) * editor.PixelsPerMs);
                editor.PointerDown(cx, cy, 0, false, true);
                editor.PointerUp(cx, cy, 0); Paint("corridor-boundary");
                if (editor.Document.Tracks.Count(t => t.Dtb is not null && t.Nodes.Count == 3) != 2)
                    throw new InvalidOperationException("Corridor boundary " + editor.StatusMessage);
                editor.KeyDown('Z', true, false); Paint();
                editor.KeyDown('Z', true, false); Paint();
                var grid = editor.ToolButtonBounds[3];
                editor.PointerMove(grid.X + 8, grid.Y + 8, false, false); Paint("grid-tools");
                Click(grid.X + 8, grid.Y + 8);
                editor.PointerDown(field.X + 1, midY + field.Height * .16f, 0, false, false);
                editor.PointerMove(field.Right - 1, midY - field.Height * .35f, false, false);
                editor.PointerUp(field.Right - 1, midY - field.Height * .35f, 0); Paint();
                if (editor.Document.Fruits.Count == 0) throw new InvalidOperationException("Fill rect");
                Click(midX, midY); Paint("rect-inspector");
                editor.PointerMove(grid.X + 8, grid.Y + 8, false, false); Paint();
                Click(grid.Right + 20, Math.Min(grid.Y, field.Bottom - 104) + 85);
                editor.PointerDown(midX, midY + field.Height * .16f, 0, false, false);
                editor.PointerMove(midX + field.Width * .16f, midY - field.Height * .25f, false, false); Paint("brush");
                editor.KeyDown(27, false, false); Paint();
                editor.SetSliderEditingMode(SliderEditingMode.PenTool);
                editor.PointerMove(grid.X + 8, grid.Y + 8, false, false); Paint();
                Click(grid.Right + 20, Math.Min(grid.Y, field.Bottom - 104) + 52);
                Click(midX - field.Width * .1f, midY + field.Height * .32f);
                Click(midX + field.Width * .1f, midY - field.Height * .05f);
                Click(midX, midY - field.Height * .42f);
                editor.KeyDown(13, false, false); Paint();
                var cut = editor.Document.DtbGrids.Single().Cuts.Single();
                editor.KeyDown('1', false, false); Paint();
                var anchor = cut.Path.Nodes[1];
                float ax = field.X + field.Width * (float)anchor.X / 512;
                float ay = field.Bottom - (float)((anchor.TimeMs - editor.ViewStartMs) * editor.PixelsPerMs);
                editor.PointerDown(ax, ay, 0, false, false); Paint("cut-controls");
                editor.PointerMove(midX - field.Width * .2f, ay, false, false); Paint("cut-move");
                editor.KeyDown(27, false, false); Paint();
                Click(ax, ay); Paint("path-inspector");
                editor.KeyDown('C', true, false); editor.KeyDown('V', true, false); Paint("cut-paste");
                var duplicate = editor.Document.DtbGrids.Single().Cuts[1].Path;
                double time = (duplicate.Nodes[0].TimeMs * 3 + duplicate.Nodes[1].TimeMs) / 4;
                float bodyX = field.X + field.Width * (float)CurveMath.PositionAtTime(duplicate, time) / 512;
                float bodyY = field.Bottom - (float)((time - editor.ViewStartMs) * editor.PixelsPerMs);
                editor.PointerDown(bodyX, bodyY, 0, false, false);
                editor.PointerMove(bodyX - field.Width * .14f, bodyY, false, false); Paint("cut-translate");
                editor.PointerUp(bodyX - field.Width * .14f, bodyY, 0); Paint();
                if (editor.Document.DtbGrids.Single().Cuts[1].Path.Nodes[0].X == duplicate.Nodes[0].X)
                    throw new InvalidOperationException("DTB whole path drag");
                editor.KeyDown('Z', true, false); editor.KeyDown('Z', true, false); Paint();
                var frame = editor.Document.DtbGrids.Single();
                float cornerX = field.X + field.Width * (float)frame.End.X / 512;
                float cornerY = field.Bottom - (float)((frame.End.TimeMs - editor.ViewStartMs) * editor.PixelsPerMs);
                editor.PointerMove(cornerX, cornerY, false, false); Paint();
                editor.PointerDown(cornerX, cornerY, 0, false, false);
                editor.PointerMove(cornerX - field.Width * .15f, cornerY + 25, false, false); Paint("grid-resize");
                editor.KeyDown(27, false, false);
                editor.KeyDown('Z', true, false); editor.KeyDown('Z', true, false); Paint();
                if (!editor.Document.ContentEquals(map)) throw new InvalidOperationException("Cancel grid cut");
                Click(selector.X + 23, tabY + 62);
                Paint("draw-inspector");
                editor.PointerDown(midX - field.Width / 4, midY + 30, 0, false, false);
                editor.PointerMove(midX, midY - 45, false, false);
                editor.PointerMove(midX + field.Width / 4, midY + 30, false, false);
                Paint("fill");
                editor.PointerUp(midX + field.Width / 4, midY + 30, 0);
                Paint();
                editor.PointerDown(midX + field.Width * .2f, midY - 15, 0, false, false);
                editor.PointerMove(midX + field.Width * .35f, midY - 46, false, false);
                editor.PointerMove(midX + field.Width * .44f, midY - 15, false, false);
                editor.PointerUp(midX + field.Width * .42f, midY + 23, 0);
                editor.KeyDown('1', false, false); Paint("shape-edit");
                if (editor.Document.DtbGrids.Single().Fill!.Contours.Count != 2
                    || editor.SelectedObjectIds.Count != editor.Document.Fruits.Count)
                    throw new InvalidOperationException("Shared Draw selection");
                float inspectorX = editor.CanvasPlotBounds.X + 6;
                float inspectorWidth = Math.Clamp(field.X - editor.CanvasPlotBounds.X - 12, 152, 204);
                Click(inspectorX + inspectorWidth * .75f, editor.CanvasPlotBounds.Y + 55);
                editor.PointerMove(midX, midY, false, false); Paint("erase-brush");
                if (!editor.UsesCanvasCursor) throw new InvalidOperationException("Erase brush cursor");
                editor.KeyDown('1', false, false); Paint();
                editor.KeyDown('Z', true, false); editor.KeyDown('Z', true, false); Paint();
                Click(selector.X + 73, tabY + 62);
                for (int i = 0; i < 500 && !editor.MaskEditorVisible; i++) { Thread.Sleep(4); Paint(); }
                Paint("mask-editor");
                var preview = editor.MaskPreviewBounds;
                foreach (int button in new[] { 0, 2 })
                {
                    float px = preview.X + preview.Width * (.25f + button * .25f);
                    editor.PointerDown(px, preview.Y + preview.Height * .3f, button, false, false);
                    editor.PointerMove(px - preview.Width * .1f, preview.Y + preview.Height * .65f, false, false);
                    editor.PointerUp(px - preview.Width * .1f, preview.Y + preview.Height * .65f, button);
                }
                Paint("mask-edits");
                float viewsX = (size.Item1 - 904) / 2f + 20, viewsY = Math.Max(16, (size.Item2 - 640) / 2f) + 67;
                Click(viewsX + 300, viewsY); Paint("mask-silhouette");
                Click(viewsX + 510, viewsY); Paint("mask-original");
                Click(viewsX + 98, viewsY);
                editor.KeyDown('Z', true, false); editor.KeyDown('Z', true, false); Paint();
                editor.KeyDown(13, false, false); Paint();
                if (editor.StatusMessage != L.Get("aspire.imageReady")) throw new InvalidOperationException("Aspire image decode");
                float half = Math.Min(field.Width * .42f, field.Height * .32f);
                float imageTop = field.Y + field.Height * .06f;
                editor.PointerDown(midX - half, imageTop, 0, false, false);
                editor.PointerMove(midX + half, imageTop + 2 * half, false, false);
                Paint("image");
                editor.PointerUp(midX + half, imageTop + 2 * half, 0);
                Paint();
                if (editor.Document.Fruits.Count == 0) throw new InvalidOperationException("Aspire image fill");
                if (editor.ActiveTool != "Select" || editor.SelectedObjectIds.Count != editor.Document.Fruits.Count)
                    throw new InvalidOperationException("Image placement selection");
                Paint("image-edit");
                editor.KeyDown('Z', true, false);
                Paint();
                Click(selector.X + 40, tabY);
                if (editor.AspireActive || !editor.Document.ContentEquals(map)) throw new InvalidOperationException("Cancel Aspire gesture");
                var box = editor.BpmMultiplierBounds; Click(box.X + 10, box.Y + 10); Paint("presets");
                var menu = (Rect)typeof(EditorView).GetField("contextBounds", hidden)!.GetValue(editor)!;
                Click(menu.X + 20, menu.Y + 6 + 7 * 32 + 12);
                Paint("custom");
                box = editor.BpmMultiplierBounds; Click(box.Right - 20, box.Y + 12);
                editor.KeyDown(65, true, false);
                foreach (char c in "3.5") editor.TextInput(c);
                editor.KeyDown(13, false, false); Paint();
                if (editor.Document.DefaultSliderBpmMultiplier != 3.5)
                    throw new InvalidOperationException("Native custom BPM input failed.");
                if (!editor.DisplayedTiming.Any(p => p.Uninherited && p.TimeMs == 1000) || editor.ShowTimingSv)
                    throw new InvalidOperationException("Aspire red lines are hidden.");
                editor.ShowSongDock(); Paint();
                typeof(EditorView).GetField("songTab", hidden)!.SetValue(editor, 4); Paint("settings");
                var dock = editor.SongDockViewport;
                var scroll = typeof(EditorView).GetField("songDockScroll", hidden)!;
                scroll.SetValue(editor, 20f); Paint();
                float position = (float)scroll.GetValue(editor)!;
                float toggleY = dock.Y + 44 + 90 + 22 + 47 - position;
                foreach (bool expected in new[] { false, true })
                {
                    Click(dock.Right - 20, toggleY);
                    if (editor.Document.EnableSliderBpmMultiplier != expected
                        || (int)typeof(EditorView).GetField("songTab", hidden)!.GetValue(editor)! != 4
                        || (float)scroll.GetValue(editor)! != position)
                        throw new InvalidOperationException("Aspire toggle must retain the FA Settings tab and scroll position.");
                }
                Paint("settings-toggled");
                editor.ShowSliderInspector();
                typeof(EditorView).GetMethod("SelectObjects", hidden)!.Invoke(editor, [new[] { track.Id }, track.Id]);
                Paint("inspector");
                Console.WriteLine($"PASS native BPM {locale} {size.Item1}x{size.Item2}");

                void Click(float x, float y) { editor.PointerDown(x, y, 0, false, false); editor.PointerUp(x, y, 0); Paint(); }
                void Paint(string? state = null)
                {
                    canvas.Begin(); editor.Render(canvas, size.Item1, size.Item2);
                    canvas.End(capture: state is null ? null : () =>
                    {
                        var frame = canvas.CapturePixels();
                        using var output = new BinaryWriter(File.Create(Path.Combine(folder, $"{state}-{locale}-{size.Item1}.bmp")));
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
