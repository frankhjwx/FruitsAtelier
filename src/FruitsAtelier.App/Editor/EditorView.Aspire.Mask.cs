using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private enum MaskDrag { None, Brush, Threshold, Size, Opacity }
    private enum MaskView { Overlay, Silhouette, Original }
    private const uint MaskExcluded = 0xEF3F55, MaskAdded = 0x39DDB0, MaskErased = 0xFFAF43;

    private sealed class MaskEditor(AspireMask original, DtbElement? element)
    {
        public readonly DtbElement? Element = element;
        private readonly AspireMask initial = original;
        public AspireMask Value = original;
        public readonly List<AspireMask> Past = [], Future = [];
        public readonly byte[] Pixels = new byte[4 * original.Width * original.Height];
        public object? RasterKey;
        public int Count;
        public string? Warning;
        public bool Subtract;
        public int Diameter = Math.Max(1, Math.Max(original.Width, original.Height) / 12);
        public int MaxDiameter => Math.Max(1, Math.Max(initial.Width, initial.Height) / 2);
        public Rect Preview, Threshold, Size, Opacity;
        public int OverlayOpacity = 48;
        public MaskView View;
        public MaskDrag Drag;
        public int Button;
        public float? PreviousX;
        public float PreviousY;
        public byte[] Stroke = [];

        public void Change(AspireMask value)
        {
            if (value == Value) return;
            if (Past.Count == 24) Past.RemoveAt(0);
            Past.Add(Value);
            Future.Clear();
            Value = value;
            RasterKey = null;
        }

        public void Undo(bool redo)
        {
            var from = redo ? Future : Past;
            if (from.Count == 0) return;
            Warning = null;
            (redo ? Past : Future).Add(Value);
            Value = from[^1];
            from.RemoveAt(from.Count - 1);
            RasterKey = null;
        }

        public void Reset() => Change(initial);

        public void Render()
        {
            if (RasterKey is not null) return;
            Count = 0;
            var data = Value.Bgra.Span;
            for (int i = 0; i < Value.Paint.Length; i++)
            {
                bool selected = Value.Contains(i);
                if (selected) Count++;
                int p = i * 4, x = i % Value.Width, y = i / Value.Width;
                Pixels[p + 3] = 255;
                if (View == MaskView.Silhouette)
                {
                    Pixels[p] = Pixels[p + 1] = Pixels[p + 2] = selected ? (byte)255 : (byte)0;
                    continue;
                }
                int bg = (((x / 10 + y / 10) & 1) == 0 ? 100 : 130) * (255 - data[p + 3]) / 255;
                bool painted = Value.Paint.Span[i] != 0;
                uint color = !painted ? MaskExcluded : selected ? MaskAdded : MaskErased;
                int opacity = View == MaskView.Original || selected && !painted ? 0 : OverlayOpacity;
                if (painted && !selected && (x + y) % 8 < 2) opacity /= 3;
                for (int j = 0; j < 3; j++)
                {
                    int source = Math.Min(255, data[p + j] + bg);
                    int tint = (byte)(color >> (j * 8));
                    Pixels[p + j] = (byte)((source * (100 - opacity) + tint * opacity) / 100);
                }
                if (View == MaskView.Overlay && (x > 0 && selected != Value.Contains(i - 1)
                    || y > 0 && selected != Value.Contains(i - Value.Width)))
                    Pixels[p] = Pixels[p + 1] = Pixels[p + 2] = (x + y) % 8 < 4 ? (byte)255 : (byte)0;
            }
            RasterKey = new object();
        }
    }

    private MaskEditor? maskEditor;
    internal bool MaskEditorVisible => maskEditor is not null;
    internal Rect MaskPreviewBounds => maskEditor?.Preview ?? default;

    private void OpenMask(AspireMask mask, DtbElement? element = null)
    {
        maskEditor = new(mask, element);
        hits.Clear();
        aspireTooltip = null;
    }

    private void CloseMask(bool apply)
    {
        if (maskEditor is not { } editor) return;
        if (apply)
        {
            editor.Render();
            if (editor.Count == 0) return;
            if (editor.Element is { } element)
            {
                if (SelectedShape() is not { } shape || shape.Group != element.Group) return;
                if (!shape.Fill!.Mask!.ContentEquals(editor.Value))
                {
                    ChangeShape(shape, element, mask: editor.Value);
                    if (SelectedShape()?.Fill?.Mask != editor.Value) { editor.Warning = StatusMessage; return; }
                }
            }
            else
            {
                aspireImage = editor.Value;
                StatusMessage = L.Get("aspire.imageReady");
            }
        }
        else if (editor.Element is null) { ClearAspireBrush(); StatusMessage = ""; }
        maskEditor = null;
        hits.Clear();
    }

    private void MaskDown(MaskEditor editor, float x, float y, int button)
    {
        mouseX = x; mouseY = y;
        if (editor.Drag != MaskDrag.None || button is not (0 or 2)) return;
        editor.Warning = null;
        editor.Button = button;
        if (editor.Preview.Contains(x, y))
        {
            if (editor.View == MaskView.Original) editor.View = MaskView.Overlay;
            editor.Drag = MaskDrag.Brush;
            editor.PreviousX = null;
            editor.Stroke = editor.Value.Paint.ToArray();
            editor.Change(editor.Value with { Paint = editor.Stroke });
        }
        else if (button != 0) return;
        else if (editor.Threshold.Contains(x, y))
        {
            editor.Drag = MaskDrag.Threshold;
            editor.PreviousX = null;
        }
        else if (editor.View == MaskView.Overlay && editor.Opacity.Contains(x, y)) editor.Drag = MaskDrag.Opacity;
        else if (editor.Size.Contains(x, y)) editor.Drag = MaskDrag.Size;
        else
        {
            for (int i = hits.Count - 1; i >= 0; i--)
                if (hits[i].Bounds.Contains(x, y)) { if (hits[i].Enabled) hits[i].Action(); break; }
            return;
        }
        MaskMove(editor, x, y);
    }

    private static int MaskSlider(Rect box, float x, int max) =>
        1 + (int)Math.Round(Math.Clamp((x - box.X - 6) / (box.Width - 12), 0, 1) * (max - 1));

    private void MaskMove(MaskEditor editor, float x, float y)
    {
        mouseX = x; mouseY = y;
        if (editor.Drag == MaskDrag.None) return;
        if (editor.Drag == MaskDrag.Size) { editor.Diameter = MaskSlider(editor.Size, x, editor.MaxDiameter); return; }
        if (editor.Drag == MaskDrag.Opacity)
        {
            editor.OverlayOpacity = MaskSlider(editor.Opacity, x, 101) - 1;
            editor.RasterKey = null;
            return;
        }
        var mask = editor.Value;
        if (editor.Drag == MaskDrag.Threshold)
        {
            byte threshold = (byte)MaskSlider(editor.Threshold, x, 255);
            if (threshold != mask.Threshold)
            {
                var next = mask with { Threshold = threshold };
                if (editor.PreviousX is null) editor.Change(next);
                else editor.Value = next;
                editor.PreviousX = x;
                editor.RasterKey = null;
            }
            return;
        }
        var r = editor.Preview;
        if (!r.Contains(x, y)) { editor.PreviousX = null; return; }
        float px = (x - r.X) * mask.Width / r.Width, py = (y - r.Y) * mask.Height / r.Height;
        float ax = editor.PreviousX ?? px, ay = editor.PreviousX is null ? py : editor.PreviousY;
        editor.PreviousX = px; editor.PreviousY = py;
        float dx = px - ax, dy = py - ay, length = Math.Max(.001f, dx * dx + dy * dy);
        float radius = editor.Diameter / 2f;
        byte paint = ((editor.Subtract || editor.Button == 2) != mask.Inverted) ? (byte)2 : (byte)1;
        for (int j = Math.Max(0, (int)(Math.Min(ay, py) - radius)); j < Math.Min(mask.Height, Math.Max(ay, py) + radius); j++)
        for (int i = Math.Max(0, (int)(Math.Min(ax, px) - radius)); i < Math.Min(mask.Width, Math.Max(ax, px) + radius); i++)
        {
            float u = Math.Clamp(((i + .5f - ax) * dx + (j + .5f - ay) * dy) / length, 0, 1);
            float sx = i + .5f - ax - u * dx, sy = j + .5f - ay - u * dy;
            if (sx * sx + sy * sy <= radius * radius) editor.Stroke[j * mask.Width + i] = paint;
        }
        editor.Stroke[Math.Min(mask.Height - 1, (int)py) * mask.Width + Math.Min(mask.Width - 1, (int)px)] = paint;
        editor.RasterKey = null;
    }

    private void DrawMaskEditor(ICanvas c, MaskEditor editor)
    {
        hits.Clear(); fields.Clear();
        var mask = editor.Value;
        editor.Render();
        float w = Math.Min(904, width - 32), h = Math.Min(640, height - 32);
        float x = (width - w) / 2, y = (height - h) / 2;
        var panel = new Rect(x, y, w, h);
        c.Fill(new(0, 0, width, height), 0x05090E, opacity: .72f);
        c.Fill(panel, Panel, 10); c.Stroke(panel, Grid, radius: 10);
        c.Text(L.Get("aspire.mask"), x + 22, y + 17, 18, Foreground, w - 220, true);
        string percent = $"{100d * editor.Count / mask.Paint.Length:0.#}%";
        c.Text($"{mask.Width} × {mask.Height}    ·    {percent}", panel.Right - 192, y + 20, 13, Accent, 176, true);
        var stage = new Rect(x + 20, y + 90, w - 290, h - 160);
        float tab = (stage.Width - 12) / 3;
        foreach (var mode in Enum.GetValues<MaskView>())
        {
            string key = mode switch { MaskView.Silhouette => "aspire.silhouette", MaskView.Original => "aspire.original", _ => "aspire.overlay" };
            Option(stage.X + (tab + 6) * (int)mode, y + 54, tab, key,
                () => { editor.View = mode; editor.RasterKey = null; }, mode == editor.View);
        }
        c.Fill(stage, Background, 6);
        float scale = Math.Min((stage.Width - 24) / mask.Width, (stage.Height - 24) / mask.Height);
        var image = editor.Preview = new(stage.X + (stage.Width - mask.Width * scale) / 2,
            stage.Y + (stage.Height - mask.Height * scale) / 2, mask.Width * scale, mask.Height * scale);
        c.CachedPreview(editor.RasterKey!, image, (canvas, box) => canvas.MaskPreview(editor.Pixels, mask.Width, mask.Height, box));
        c.Stroke(image, Grid);
        if (image.Contains(mouseX, mouseY))
        {
            float size = Math.Max(2, editor.Diameter * scale / 2);
            c.Clip(stage);
            c.Circle(mouseX, mouseY, size, Background, false, 3);
            c.Circle(mouseX, mouseY, size, editor.Subtract || editor.Drag == MaskDrag.Brush && editor.Button == 2 ? Gold : Foreground, false, 1.5f);
            c.Unclip();
            DrawBrushIcon(c, mouseX + 3, mouseY - 3, editor.Subtract || editor.Drag == MaskDrag.Brush && editor.Button == 2, 1);
            brushCursorVisible = true;
        }
        float left = stage.Right + 20, top = y + 54, column = 230, half = (column - 6) / 2;
        float gap = Math.Clamp((stage.Height + 36 - 342) / 4, 4, 18);
        foreach (var channel in Enum.GetValues<MaskChannel>())
        {
            string key = channel switch { MaskChannel.Alpha => "aspire.alpha", MaskChannel.Light => "aspire.light", _ => "aspire.dark" };
            Option(left, top, column, key, () => editor.Change(mask with { Channel = channel }), mask.Channel == channel);
            top += 33;
        }
        editor.Threshold = Slider("aspire.threshold", mask.Threshold, 255);
        Option(left, top, half, "aspire.invert", () => editor.Change(mask with { Inverted = !mask.Inverted }), mask.Inverted);
        Option(left + half + 6, top, half, "ds.reset", editor.Reset);
        top += 30 + gap;
        c.Line(left, top, left + column, top, Grid);
        top += gap;
        Option(left, top, half, "aspire.fill", () => editor.Subtract = false, !editor.Subtract);
        Option(left + half + 6, top, half, "aspire.erase", () => editor.Subtract = true, editor.Subtract);
        top += 36;
        editor.Size = Slider("aspire.brush", editor.Diameter, editor.MaxDiameter);
        Option(left, top, half, "ui.undo", () => editor.Undo(false), enabled: editor.Past.Count > 0);
        Option(left + half + 6, top, half, "ui.redo", () => editor.Undo(true), enabled: editor.Future.Count > 0);
        if (editor.View == MaskView.Overlay)
        {
            top += 30 + gap;
            c.Line(left, top, left + column, top, Grid);
            top += gap;
            editor.Opacity = Slider("aspire.overlayOpacity", editor.OverlayOpacity, 100, true);
        }
        float bottom = panel.Bottom - 51;
        if (editor.Warning is not null || editor.Count == 0)
            c.Text(editor.Warning ?? L.Get("aspire.empty"), stage.X, bottom + 6, 12, Gold, stage.Width);
        else if (editor.View == MaskView.Overlay)
        {
            Legend(0, MaskExcluded, "aspire.excluded");
            Legend(1, MaskAdded, "aspire.added");
            Legend(2, MaskErased, "aspire.erased");
        }
        else c.Text(L.Get(editor.View == MaskView.Silhouette ? "aspire.maskHint" : "aspire.originalHint"),
            stage.X, bottom + 6, 12, Foreground, stage.Width);
        Option(left, bottom, half, "browser.cancel", () => CloseMask(false));
        Option(left + half + 6, bottom, half, "library.apply", () => CloseMask(true), true, editor.Count > 0);

        void Legend(int index, uint color, string key)
        {
            float bx = stage.X + index * (tab + 6);
            c.Fill(new(bx, bottom + 7, 14, 14), color, 2);
            if (index == 1)
            {
                c.Line(bx + 7, bottom + 10, bx + 7, bottom + 18, Background, 2);
                c.Line(bx + 3, bottom + 14, bx + 11, bottom + 14, Background, 2);
            }
            if (index == 2)
                for (int i = 0; i < 3; i++)
                    c.Line(bx + 1 + i * 4, bottom + 20, bx + 5 + i * 4, bottom + 8, Background, 1);
            c.Text(L.Get(key), bx + 21, bottom + 6, 12, Foreground, tab - 20);
        }

        void Option(float bx, float by, float bw, string key, Action click, bool active = false, bool enabled = true)
        {
            var r = new Rect(bx, by, bw, 28);
            c.Fill(r, Surface, 4);
            bool brush = key is "aspire.fill" or "aspire.erase";
            Button(c, r, L.Get(key), click, active, enabled, textPadding: brush ? 27 : 9);
            if (brush) DrawBrushIcon(c, bx + 6, by + 19, key == "aspire.erase", .7f);
        }
        Rect Slider(string key, int value, int max, bool percent = false)
        {
            c.Text(L.Get(key), left + 2, top + 4, 12, Foreground, column - 42, true);
            c.Text(percent ? $"{value}%" : value.ToString(), left + column - 38, top + 4, 12, Accent, 38, true);
            var r = new Rect(left, top + 19, column, 24);
            float px = left + 6 + (column - 12) * (percent ? value / 100f : (value - 1f) / Math.Max(1, max - 1));
            c.Line(left + 6, top + 31, left + column - 6, top + 31, Grid, 3);
            c.Line(left + 6, top + 31, px, top + 31, Accent, 3);
            c.Circle(px, top + 31, 5, Accent);
            top += 49;
            return r;
        }
    }
}
