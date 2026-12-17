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
        cutGapOverride = null;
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

    private void BuildDtbGrid(MapPoint a, MapPoint b, DtbElement? settings = null, double origin = 0)
    {
        fillOverflow = false;
        double left = Math.Min(a.X, b.X), right = Math.Max(a.X, b.X);
        int pitch = settings?.Step ?? Pitch;
        SnapTiming().FillGrid(Math.Min(a.TimeMs, b.TimeMs), Math.Max(a.TimeMs, b.TimeMs), settings?.Divisor ?? divisor, aspireGrid);
        double first = origin + Math.Ceiling((left - origin) / pitch) * pitch;
        foreach (var line in aspireGrid)
        for (double x = first; x <= right; x += pitch)
        {
            if (aspireFruits.Count >= FillLimit) { fillOverflow = true; aspireFruits.Clear(); return; }
            aspireFruits.Add(new(line.TimeMs, x));
        }
    }

    private readonly HashSet<Guid> previouslyHidden = [];
    private readonly HashSet<Guid> otherCuts = [];

    private bool ResolveGridTarget(float x, float y)
    {
        if (notesLocked) { StatusMessage = L.Get("assist.locked"); return false; }
        EnsureDtbIndex();
        if (!dtbFrames.TryGetValue(gridTarget, out var prior) || prior.Fill is not null) gridTarget = Guid.Empty;
        if (gridTarget == Guid.Empty && HitCatchObject(x, y) is { } hit && DtbOf(hit.SourceId) is { Kind: DtbKind.Grid } grid)
            gridTarget = grid.Group;
        if (gridTarget == Guid.Empty)
            foreach (var candidate in dtbFrames.Values)
                if (candidate.Fill is null && GridFrame(candidate).Contains(x, y)) gridTarget = candidate.Group;
        if (dtbFrames.TryGetValue(gridTarget, out var target))
        {
            PrepareCut(target);
            return true;
        }
        StatusMessage = L.Get("dtb.pickGrid");
        return false;
    }

    private void SetCutSource(Fruit[] cells)
    {
        // Visible and hidden cells are stored separately. Merge them in time
        // order once so each brush segment only visits nearby rows.
        Array.Sort(cells, static (a, b) => a.TimeMs.CompareTo(b.TimeMs));
        cutSource = cells;
    }

    private void PrepareCut(DtbGrid grid, DtbCut? moving = null, int movingIndex = -1)
    {
        gridTarget = grid.Group;
        SetCutSource(Document.Fruits.Where(f => f.Dtb?.Group == grid.Group).Concat(grid.Hidden).ToArray());
        previouslyHidden.Clear();
        foreach (var f in grid.Hidden) previouslyHidden.Add(f.Id);
        otherCuts.Clear();
        // A cell stays hidden until the last path covering it moves or is removed.
        if (moving is null) otherCuts.UnionWith(previouslyHidden);
        else
        {
            foreach (var other in grid.Cuts)
            {
                if (other != moving) AddCut(other, otherCuts);
                else if (other.BrushScale > 0 && movingIndex >= 0) AddCut(other, otherCuts, movingIndex);
            }
            var occupied = Document.Fruits.Where(f => f.Dtb?.Group != grid.Group).Select(f => GridCell(new(f.TimeMs, f.X))).ToHashSet();
            foreach (var f in grid.Hidden)
                if (occupied.Contains(GridCell(new(f.TimeMs, f.X)))) otherCuts.Add(f.Id);
        }
        cutIds.Clear();
    }

    private static (double, double) GridCell(MapPoint point) =>
        (OsuBeatmapWriter.QuantizeTime(point.TimeMs), Math.Round(point.X, MidpointRounding.AwayFromZero));

    private void AddCut(DtbCut cut, HashSet<Guid> mask, int? exclude = null)
    {
        if (cut.BrushScale == 0) AddCurve(cut.Path, cut.Gap, mask);
        else
        {
            var nodes = cut.Path.Nodes;
            for (int i = 0; i < nodes.Count; i++)
                if (i != exclude && i != exclude + 1)
                    AddBrushSegment(Point(nodes[Math.Max(0, i - 1)]), Point(nodes[i]), cut.BrushScale, cut.Gap, mask);
        }
    }

    private void PreviewCutCurve(CurveTrack curve, double gap)
    {
        cutIds.Clear();
        AddCurve(curve, gap, cutIds);
    }

    private void AddCurve(CurveTrack curve, double gap, HashSet<Guid> mask)
    {
        cutCentres.Clear();
        double first = curve.Nodes[0].TimeMs, last = curve.Nodes[^1].TimeMs;
        foreach (var fruit in cutSource)
        {
            if (fruit.TimeMs < first || fruit.TimeMs > last) continue;
            if (!cutCentres.TryGetValue(fruit.TimeMs, out double centre))
                cutCentres[fruit.TimeMs] = centre = CurveMath.PositionAtTime(curve, fruit.TimeMs);
            if (Math.Abs(fruit.X - centre) < gap / 2) mask.Add(fruit.Id);
        }
    }

    private void PreviewBrush() => AddBrushSegment(aspireStroke[Math.Max(0, aspireStroke.Count - 2)], aspireStroke[^1],
        pixelsPerMs / PlayfieldScale, Gap, cutIds);

    private void AddBrushSegment(MapPoint a, MapPoint b, double scale, double gap, HashSet<Guid> mask)
    {
        double dx = b.X - a.X, dy = (b.TimeMs - a.TimeMs) * scale;
        double length = dx * dx + dy * dy, radius = gap / 2;
        double min = Math.Min(a.TimeMs, b.TimeMs) - radius / scale, max = Math.Max(a.TimeMs, b.TimeMs) + radius / scale;
        int first = 0, end = cutSource.Length;
        while (first < end)
        {
            int middle = (first + end) / 2;
            if (cutSource[middle].TimeMs < min) first = middle + 1;
            else end = middle;
        }
        for (int i = first; i < cutSource.Length && cutSource[i].TimeMs <= max; i++)
        {
            var fruit = cutSource[i];
            double x = fruit.X - a.X, y = (fruit.TimeMs - a.TimeMs) * scale;
            double u = length == 0 ? 0 : Math.Clamp((x * dx + y * dy) / length, 0, 1);
            x -= dx * u; y -= dy * u;
            if (x * x + y * y < radius * radius) mask.Add(fruit.Id);
        }
    }

    private void DrawGridCut(ICanvas c, CurveTrack? curve, float radius)
    {
        if (curve is not null)
        {
            PreviewCutCurve(curve, Gap);
            if (dtbFrames.TryGetValue(gridTarget, out var grid)) DrawCutLine(c, curve, false, GridFrame(grid), true);
        }
        if (curve is not null || drag == DragKind.Aspire) DrawCutChanges(c, radius);
        if (plot.Contains(mouseX, mouseY) && menu < 0 && contextItems.Count == 0)
            c.Circle(mouseX, mouseY, Gap * PlayfieldScale / 2, Gold, false, 1.5f);
    }

    private void DrawCutChanges(ICanvas c, float radius)
    {
        foreach (var f in cutSource)
        {
            bool hidden = cutIds.Contains(f.Id) || otherCuts.Contains(f.Id);
            if (hidden == previouslyHidden.Contains(f.Id)) continue;
            var p = Screen(new(f.TimeMs, f.X));
            if (p.Y < plot.Y - radius || p.Y > plot.Bottom + radius) continue;
            c.Circle(p.X, p.Y, radius, hidden ? Background : Accent, opacity: .75f);
            if (!hidden) { c.Circle(p.X, p.Y, 3, Foreground); continue; }
            c.Line(p.X - 4, p.Y - 4, p.X + 4, p.Y + 4, Gold, 2);
            c.Line(p.X + 4, p.Y - 4, p.X - 4, p.Y + 4, Gold, 2);
        }
    }

    private void ChangeGrid(DtbGrid grid, DtbElement original, DtbElement next)
    {
        if (notesLocked || LegacyDropletRefreshBusy || history.HasActiveTransaction || original == next) return;
        var cells = Document.Fruits.Where(f => f.Dtb?.Group == grid.Group).Concat(grid.Hidden).ToArray();
        if (cells.Length == 0) return;
        var occupied = Document.Fruits.Where(f => f.Dtb?.Group != grid.Group)
            .Select(f => GridCell(new(f.TimeMs, f.X))).ToHashSet();
        if (original.Step != next.Step)
        {
            // Only rebuild columns. Moved grids can have off-beat rows and a translated X origin.
            double left = Math.Max(0, Math.Min(grid.Start.X, grid.End.X)), right = Math.Min(512, Math.Max(grid.Start.X, grid.End.X));
            double origin = cells.Min(f => f.X) % original.Step;
            double first = origin + Math.Ceiling((left - origin) / next.Step) * next.Step;
            var existing = cells.ToLookup(f => GridCell(new(f.TimeMs, f.X)));
            var updated = new List<Fruit>();
            foreach (var time in cells.Select(f => f.TimeMs).Distinct().Order())
            for (double x = first; x <= right; x += next.Step)
            {
                if (updated.Count >= FillLimit) { StatusMessage = L.Get("aspire.limit"); return; }
                var key = GridCell(new(time, x));
                if (existing[key].FirstOrDefault() is { } retained) updated.Add(retained);
                else if (!occupied.Contains(key)) updated.Add(new() { TimeMs = time, X = x });
            }
            if (updated.Count == 0) { StatusMessage = L.Get("aspire.empty"); return; }
            cells = updated.ToArray();
        }
        var cuts = grid.Cuts.Select(c => next.Gap == original.Gap ? c : c with { Gap = next.Gap }).ToArray();
        SetCutSource(cells);
        cutIds.Clear();
        foreach (var cut in cuts) AddCut(cut, cutIds);
        if (Edit(L.Get("dtb.rect"), () =>
        {
            if (!Document.DtbGrids.Contains(grid)) Document.DtbGrids.Add(grid);
            grid.Cuts.Clear();
            grid.Cuts.AddRange(cuts);
            Document.Fruits.RemoveAll(f => f.Dtb?.Group == grid.Group);
            grid.Hidden.Clear();
            foreach (var cell in cells)
            {
                cell.Dtb = next;
                if (cutIds.Contains(cell.Id) || !occupied.Add(GridCell(new(cell.TimeMs, cell.X)))) grid.Hidden.Add(cell);
                else Document.Fruits.Add(cell);
            }
        })) SelectDtbGroup(grid.Group);
        cutSource = [];
        cutIds.Clear();
    }

    private void ChangeCut(DtbGrid grid, int? gap)
    {
        if (notesLocked || LegacyDropletRefreshBusy || history.HasActiveTransaction
            || FocusedPath(grid) is not { } cut || cut.Gap == gap) return;
        PrepareCut(grid, cut);
        var replacement = gap is { } width ? cut with { Gap = width } : null;
        if (replacement is not null) AddCut(replacement, cutIds);
        ApplyCut(cut, replacement);
    }

    private void CommitCut(CurveTrack? curve = null, DtbCut? moving = null)
    {
        var path = curve ?? new CurveTrack();
        if (curve is null)
            foreach (var p in aspireStroke) path.Nodes.Add(new() { TimeMs = p.TimeMs, X = p.X });
        var cut = moving is null ? new DtbCut(path, Gap, curve is null ? pixelsPerMs / PlayfieldScale : 0)
            : moving with { Path = path };
        if (moving is null && cut.BrushScale > 0)
        {
            cutIds.Clear();
            AddCut(cut, cutIds);
        }
        ApplyCut(moving, cut);
    }

    private bool ApplyCut(DtbCut? moving, DtbCut? cut, bool paste = false)
    {
        bool applied = false;
        int count = cutIds.Count(id => !previouslyHidden.Contains(id));
        if (!paste && moving is null && cutIds.Count == 0) StatusMessage = L.Get("dtb.noCut");
        else if (Edit(L.Get(cut is null ? "dtb.deletePath" : "dtb.carve"), () =>
        {
            var grid = Document.DtbGrids.Find(g => g.Group == gridTarget);
            if (grid is null)
            {
                grid = dtbFrames[gridTarget].DeepClone();
                Document.DtbGrids.Add(grid);
            }
            if (moving is null) grid.Cuts.Add(cut!);
            else
            {
                int index = grid.Cuts.FindIndex(c => c.Path.Id == moving.Path.Id);
                if (cut is null) grid.Cuts.RemoveAt(index);
                else grid.Cuts[index] = cut;
            }
            cutIds.UnionWith(otherCuts);
            var restored = grid.Hidden.Where(f => !cutIds.Contains(f.Id)).ToArray();
            grid.Hidden.RemoveAll(f => !cutIds.Contains(f.Id));
            grid.Hidden.AddRange(Document.Fruits.Where(f => f.Dtb?.Group == gridTarget && cutIds.Contains(f.Id)));
            Document.Fruits.RemoveAll(f => f.Dtb?.Group == gridTarget && cutIds.Contains(f.Id));
            Document.Fruits.AddRange(restored);
        }))
        {
            applied = true;
            if (paste) { SelectCut(dtbFrames[gridTarget], cut!.Path.Id); StatusMessage = L.Get("dtb.pathPasted"); }
            else if (moving is null) { StatusMessage = L.Get("dtb.cut", count); Select(Guid.Empty); }
            else if (cut is null) { Select(Guid.Empty); StatusMessage = L.Get("dtb.deletePath"); }
        }
        cutSource = [];
        cutIds.Clear();
        ClearAspireGesture();
        return applied;
    }
}
