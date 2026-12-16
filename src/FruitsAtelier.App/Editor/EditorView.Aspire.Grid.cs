using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private enum GridTool { None, Rect, Curve, Brush }
    private GridTool gridTool;
    private bool gridFlyoutOpen;
    private Guid gridTarget;
    private Fruit[] cutSource = [];
    private readonly HashSet<Guid> cutIds = [];
    private readonly Dictionary<double, double> cutCentres = [];

    private void SetGridTool(GridTool next)
    {
        if (draftTrack != Guid.Empty || draftBanana != Guid.Empty) return;
        if (next == GridTool.Curve && FreehandPlacement) SetSliderEditingMode(SliderEditingMode.PenTool);
        ChangeTool(next == GridTool.Curve ? Tool.Slider : Tool.Select);
        Select(Guid.Empty);
        gridTool = next;
        gridFlyoutOpen = sliderModeFlyoutOpen = false;
        StatusMessage = L.Get(next == GridTool.Rect ? "dtb.rectHint" : next == GridTool.Curve ? "dtb.curveHint" : "dtb.brushHint");
    }

    private void DrawGridTool(ICanvas c, Rect box)
    {
        float u = box.Width / 48;
        uint colour = GridActive ? Accent : Muted;
        var tile = new Rect(box.X + u, box.Y + u, box.Width - 2 * u, box.Width - 2 * u);
        c.Fill(tile, GridActive ? SelectedSurface : Panel, box.Width / 8);
        c.Stroke(tile, GridActive ? Accent : Grid, radius: box.Width / 8);
        for (int row = 0; row < 4; row++)
        for (int col = 0; col < 5; col++)
        {
            bool path = col == (row is 1 or 2 ? 3 : 2);
            c.Circle(box.X + (10 + 7 * col) * u, box.Y + (9 + 7 * row) * u, (path ? 1 : 2.5f) * u, path ? Gold : colour);
        }
        string label = L.Get(gridTool switch { GridTool.Curve => "dtb.carve", GridTool.Brush => "dtb.brush", _ => "dtb.rect" });
        float font = Math.Min(11, 9 * u);
        c.Text(label, box.X + (box.Width - c.MeasureText(label, font, true)) / 2, box.Y + 34 * u, font, colour, box.Width, true);
    }

    private void DrawGridFlyout(ICanvas c, Rect button)
    {
        var area = new Rect(button.Right, Math.Min(button.Y, plot.Bottom - 104), 176, 104);
        gridFlyoutOpen = drag == DragKind.None && menu < 0 && contextItems.Count == 0
            && (button.Contains(mouseX, mouseY) || gridFlyoutOpen && area.Contains(mouseX, mouseY));
        if (!gridFlyoutOpen) return;
        c.Fill(area, Surface, 5);
        c.Stroke(area, Grid, radius: 5);
        Mode(0, GridTool.Rect, "dtb.rect");
        Mode(1, GridTool.Curve, "dtb.carve");
        Mode(2, GridTool.Brush, "dtb.brush");
        void Mode(int row, GridTool next, string key) =>
            Button(c, new(area.X + 2, area.Y + 2 + row * 34, 172, 32), L.Get(key),
                () => SetGridTool(next), gridTool == next, draftTrack == Guid.Empty && draftBanana == Guid.Empty);
    }

    private void BuildDtbGrid(MapPoint a, MapPoint b)
    {
        fillOverflow = false;
        double left = Math.Min(a.X, b.X), right = Math.Max(a.X, b.X);
        int pitch = Pitch;
        SnapTiming().FillGrid(Math.Min(a.TimeMs, b.TimeMs), Math.Max(a.TimeMs, b.TimeMs), divisor, aspireGrid);
        foreach (var line in aspireGrid)
        for (double x = Math.Ceiling(left / pitch) * pitch; x <= right; x += pitch)
        {
            if (aspireFruits.Count >= FillLimit) { fillOverflow = true; aspireFruits.Clear(); return; }
            aspireFruits.Add(new(line.TimeMs, x));
        }
    }

    private bool ResolveGridTarget(float x, float y)
    {
        if (notesLocked) { StatusMessage = L.Get("assist.locked"); return false; }
        if (gridTarget == Guid.Empty && HitCatchObject(x, y) is { } hit && DtbOf(hit.SourceId) is { Kind: DtbKind.Grid } grid)
            gridTarget = grid.Group;
        cutSource = Document.Fruits.Where(f => f.Dtb is { Kind: DtbKind.Grid } element && element.Group == gridTarget).ToArray();
        cutIds.Clear();
        if (cutSource.Length != 0) return true;
        gridTarget = Guid.Empty;
        StatusMessage = L.Get("dtb.pickGrid");
        return false;
    }

    private void PreviewCutCurve(CurveTrack curve)
    {
        cutCentres.Clear();
        cutIds.Clear();
        double first = curve.Nodes[0].TimeMs, last = curve.Nodes[^1].TimeMs;
        foreach (var fruit in cutSource)
        {
            if (fruit.TimeMs < first || fruit.TimeMs > last) continue;
            if (!cutCentres.TryGetValue(fruit.TimeMs, out double centre))
                cutCentres[fruit.TimeMs] = centre = CurveMath.PositionAtTime(curve, fruit.TimeMs);
            if (Math.Abs(fruit.X - centre) < Gap / 2d) cutIds.Add(fruit.Id);
        }
    }

    private void PreviewBrush()
    {
        var a = aspireStroke[Math.Max(0, aspireStroke.Count - 2)];
        var b = aspireStroke[^1];
        double scale = pixelsPerMs / PlayfieldScale;
        double dx = b.X - a.X, dy = (b.TimeMs - a.TimeMs) * scale;
        double length = dx * dx + dy * dy;
        double radius = Gap / 2d;
        foreach (var fruit in cutSource)
        {
            double x = fruit.X - a.X, y = (fruit.TimeMs - a.TimeMs) * scale;
            double u = length == 0 ? 0 : Math.Clamp((x * dx + y * dy) / length, 0, 1);
            x -= dx * u; y -= dy * u;
            if (x * x + y * y < radius * radius) cutIds.Add(fruit.Id);
        }
    }

    private void DrawGridCut(ICanvas c, CurveTrack? curve, float radius)
    {
        if (curve is not null)
        {
            PreviewCutCurve(curve);
            DrawStrokePath(c, curve, 0);
        }
        if (curve is not null || drag == DragKind.Aspire)
        {
            foreach (var fruit in cutSource)
            {
                if (!cutIds.Contains(fruit.Id)) continue;
                var p = Screen(new(fruit.TimeMs, fruit.X));
                c.Circle(p.X, p.Y, radius, Background, opacity: .75f);
                c.Line(p.X - 4, p.Y - 4, p.X + 4, p.Y + 4, Gold, 2);
                c.Line(p.X + 4, p.Y - 4, p.X - 4, p.Y + 4, Gold, 2);
            }
        }
        if (plot.Contains(mouseX, mouseY) && menu < 0 && contextItems.Count == 0)
            c.Circle(mouseX, mouseY, Gap * PlayfieldScale / 2, Gold, false, 1.5f);
    }

    private void CommitCut()
    {
        int count = cutIds.Count;
        if (count == 0) StatusMessage = L.Get("dtb.noCut");
        else if (Edit(L.Get("dtb.carve"), () =>
            Document.Fruits.RemoveAll(f => f.Dtb?.Group == gridTarget && cutIds.Contains(f.Id))))
        {
            StatusMessage = L.Get("dtb.cut", count);
            if (count == cutSource.Length) gridTarget = Guid.Empty;
            Select(Guid.Empty);
        }
        cutSource = [];
        cutIds.Clear();
        ClearAspireGesture();
    }
}
