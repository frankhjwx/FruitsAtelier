using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private sealed class GridResize(DtbGrid grid, DtbElement element, int corner, MapPoint fixedPoint,
        MapPoint original, MapPoint pointer, Fruit[] cells, HashSet<(double, double)> occupied)
    {
        public readonly DtbGrid Grid = grid;
        public readonly DtbElement Element = element;
        public readonly int Corner = corner;
        public readonly MapPoint Fixed = fixedPoint, Original = original, Pointer = pointer;
        public MapPoint Moving = original;
        public readonly Fruit[] Cells = cells;
        public readonly HashSet<(double, double)> Occupied = occupied;
        public readonly HashSet<Guid> Removed = [];
        public readonly List<Fruit> Added = [];
        public readonly Dictionary<MapPoint, Fruit> Candidates = [];
        public readonly List<Fruit> Untested = [];
    }

    private GridResize? gridResize;
    private bool DraggingRect => drag == DragKind.Aspire && gridTool == GridTool.Rect
        || drag == DragKind.DtbPath && gridResize is not null;

    private void BeginRectNavigation(float x, float y)
    {
        boxTimeline = false;
        boxScrollTimestamp = timeProvider.GetTimestamp();
        dragStartX = mouseX = x;
        dragStartY = mouseY = y;
        dragMoved = false;
    }

    private void NavigateRect(int key, bool ctrl, bool shift)
    {
        if (RouteShortcut(ref key, ref ctrl, ref shift, out bool alt) || AudioLoading) return;
        if (!shift && key is 37 or 39 && (IsLazerEditing ? alt && !ctrl : ctrl && !alt))
        {
            SeekBookmark(key == 39);
            return;
        }
        if (ctrl || alt) return;
        if (key is 37 or 39)
        {
            if (IsLazerEditing) SeekLazerStep(key == 37 ? -1 : 1, shift);
            else ScrollBoxTo(StepAlongBeatGrid(playhead, (key == 37 ? -1 : 1) * (shift ? 4 : 1), AudioPlaying ? 1 : divisor));
        }
        else if (!shift && key is 90 or 86 or 35)
        {
            if (IsLazerEditing) HandleLazerKey(key, false, false);
            else HandleLegacyKey(key, false);
        }
        else if (!shift && key == 36) ScrollBoxTo(0);
        else if (!shift && key is 38 or 40)
        {
            var times = Document.TimingPoints.Select(t => t.TimeMs);
            bool forward = IsLazerEditing ? key == 40 : key == 38;
            ScrollBoxTo(forward ? times.Where(t => t > playhead).DefaultIfEmpty(TimelineDurationMs).Min()
                : times.Where(t => t < playhead).DefaultIfEmpty(0).Max());
        }
    }

    public int DiagonalResizeCursor => FloatingPanelResizeCursor is var panel && panel != 0 ? panel
        : gridResize?.Corner ?? ImageCornerAt(mouseX, mouseY) ?? GridCornerAt(mouseX, mouseY)?.Corner ?? 0;

    private (DtbGrid Grid, int Corner)? GridCornerAt(float x, float y)
    {
        if (drag != DragKind.None || tool != Tool.Select || AspirePlacement && gridTool != GridTool.Rect || notesLocked || IsOsuCanvas || MaskEditorVisible
            || LibraryVisible || ErrorVisible || TimingPageVisible || HitsoundingPageVisible || LegacyDropletRefreshBusy
            || menu >= 0 || contextItems.Count != 0 || !plot.Contains(x, y)) return null;
        var selected = SelectedDtb();
        if (!DodgeActive && selected?.Kind != DtbKind.Grid) return null;
        EnsureDtbIndex();
        (DtbGrid, int)? hit = null;
        foreach (var grid in dtbFrames.Values)
        {
            if (grid.Fill is not null) continue;
            bool active = selected?.Group == grid.Group;
            if (!DodgeActive && !active) continue;
            var r = GridFrame(grid);
            float left = Math.Abs(r.X - x), right = Math.Abs(r.Right - x);
            float top = Math.Abs(r.Y - y), bottom = Math.Abs(r.Bottom - y);
            if (Math.Min(left, right) > 8 || Math.Min(top, bottom) > 8) continue;
            hit = (grid, (left <= right ? 1 : 2) + (top <= bottom ? 0 : 2));
            if (active) break;
        }
        return hit;
    }

    private void BeginGridResize(DtbGrid grid, int corner, float x, float y)
    {
        if (GridElement(grid) is not { } element) return;
        SelectDtbGroup(grid.Group);
        if (SelectedDtb()?.Group != grid.Group) return;
        bool left = corner is 1 or 3, top = corner <= 2;
        double start = Math.Min(grid.Start.TimeMs, grid.End.TimeMs), end = Math.Max(grid.Start.TimeMs, grid.End.TimeMs);
        double min = Math.Min(grid.Start.X, grid.End.X), max = Math.Max(grid.Start.X, grid.End.X);
        var cells = Document.Fruits.Where(f => f.Dtb?.Group == grid.Group).Concat(grid.Hidden).ToArray();
        var occupied = Document.Fruits.Where(f => f.Dtb?.Group != grid.Group).Select(f => GridCell(new(f.TimeMs, f.X))).ToHashSet();
        gridResize = new(grid, element, corner, new(top ? start : end, left ? max : min),
            new(top ? end : start, left ? min : max), Transform.ToMap(x, y), cells, occupied);
        cutIds.Clear();
        BeginRectNavigation(x, y);
        drag = DragKind.DtbPath;
    }

    private void MoveGridResize(GridResize resize, float x, float y)
    {
        var delta = Transform.ToMap(x, Math.Clamp(y, plot.Y, plot.Bottom)) - resize.Pointer;
        var point = Math.Abs(delta.X * PlayfieldScale) + Math.Abs(delta.TimeMs * pixelsPerMs) < 2
            ? resize.Original : resize.Original + delta;
        double time = Math.Clamp(point.TimeMs, 0, EditableDurationMs);
        double position = Math.Clamp(point.X, 0, 512);
        var fixedPoint = resize.Fixed;
        resize.Moving = new(resize.Corner <= 2 ? Math.Max(time, fixedPoint.TimeMs) : Math.Min(time, fixedPoint.TimeMs),
            resize.Corner is 1 or 3 ? Math.Min(position, fixedPoint.X) : Math.Max(position, fixedPoint.X));
        resize.Removed.Clear();
        resize.Added.Clear();
        aspireFruits.Clear();
        fillOverflow = false;
        if (resize.Moving == resize.Original) return;

        // Keep the existing lattice and its IDs. Only newly exposed strips need
        // new cells, and only those cells need testing against the fixed paths.
        BuildDtbGrid(fixedPoint, resize.Moving, resize.Element, resize.Cells[0].X);
        if (fillOverflow) return;
        foreach (var cell in resize.Cells)
            if (!Inside(new(cell.TimeMs, cell.X), resize.Moving)) resize.Removed.Add(cell.Id);
        foreach (var p in aspireFruits)
        {
            if (Inside(p, resize.Original)) continue;
            if (!resize.Candidates.TryGetValue(p, out var cell))
            {
                if (!resize.Occupied.Add(GridCell(p))) continue;
                cell = new() { TimeMs = p.TimeMs, X = p.X, Dtb = resize.Element };
                resize.Candidates.Add(p, cell);
                resize.Untested.Add(cell);
            }
            resize.Added.Add(cell);
        }
        if (resize.Untested.Count > 0)
        {
            SetCutSource(resize.Untested.ToArray());
            foreach (var cut in resize.Grid.Cuts) AddCut(cut, cutIds);
            resize.Untested.Clear();
        }
        fillOverflow = resize.Cells.Length - resize.Removed.Count + resize.Added.Count > FillLimit;

        bool Inside(MapPoint p, MapPoint corner) =>
            p.X >= Math.Min(fixedPoint.X, corner.X) && p.X <= Math.Max(fixedPoint.X, corner.X)
            && p.TimeMs >= Math.Min(fixedPoint.TimeMs, corner.TimeMs) && p.TimeMs <= Math.Max(fixedPoint.TimeMs, corner.TimeMs);
    }

    private void CommitGridResize(GridResize resize)
    {
        if (resize.Moving == resize.Original) return;
        if (fillOverflow) { StatusMessage = L.Get("aspire.limit"); return; }
        if (resize.Cells.Length == resize.Removed.Count && resize.Added.Count == 0)
        { StatusMessage = L.Get("aspire.empty"); return; }
        var grid = resize.Grid;
        if (Edit(L.Get("dtb.resizeGrid"), () =>
        {
            if (!Document.DtbGrids.Contains(grid)) Document.DtbGrids.Add(grid);
            grid.Start = new(Math.Min(resize.Moving.TimeMs, resize.Fixed.TimeMs), Math.Min(resize.Moving.X, resize.Fixed.X));
            grid.End = new(Math.Max(resize.Moving.TimeMs, resize.Fixed.TimeMs), Math.Max(resize.Moving.X, resize.Fixed.X));
            grid.Hidden.RemoveAll(f => resize.Removed.Contains(f.Id));
            Document.Fruits.RemoveAll(f => resize.Removed.Contains(f.Id));
            foreach (var f in resize.Added)
            {
                if (cutIds.Contains(f.Id)) grid.Hidden.Add(f);
                else Document.Fruits.Add(f);
                Document.DurationMs = Math.Max(Document.DurationMs, f.TimeMs);
            }
        })) SelectDtbGroup(grid.Group);
    }
}
