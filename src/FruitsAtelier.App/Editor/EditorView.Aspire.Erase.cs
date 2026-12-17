using FruitsAtelier.Core;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private static long NextFillLayer(MapDocument map)
    {
        long layer = 0;
        foreach (var grid in map.DtbGrids)
        {
            if (grid.Fill is not { } fill) continue;
            layer = Math.Max(layer, fill.Layer);
            foreach (var contour in fill.Contours) layer = Math.Max(layer, contour.Layer);
        }
        return layer + 1;
    }

    private static void AppendFillLayers(MapDocument target, MapDocument inserted)
    {
        if (inserted.DtbGrids.Count == 0) return;
        var fills = inserted.DtbGrids.Select(g => g.Fill).OfType<AspireFill>().ToArray();
        if (fills.Length > 0)
        {
            long next = NextFillLayer(target);
            var order = fills.SelectMany(f => f.Contours.Select(c => c.Layer).Append(f.Layer))
                .Distinct().Order().ToDictionary(id => id, _ => next++);
            foreach (var fill in fills)
            {
                fill.Layer = order[fill.Layer];
                foreach (var contour in fill.Contours) contour.Layer = order[contour.Layer];
            }
        }
        target.DtbGrids.AddRange(inserted.DtbGrids);
    }

    private sealed class FillCoverage
    {
        private sealed class Region(Guid group, FillContour contour)
        {
            public readonly Guid Group = group;
            public readonly FillContour Contour = contour;
            private readonly List<MapPoint> polygon = [];
            private double minX, maxX, start, end;

            public void Refresh()
            {
                Flatten(Contour, polygon);
                minX = start = double.PositiveInfinity;
                maxX = end = double.NegativeInfinity;
                foreach (var p in polygon)
                {
                    minX = Math.Min(minX, p.X); maxX = Math.Max(maxX, p.X);
                    start = Math.Min(start, p.TimeMs); end = Math.Max(end, p.TimeMs);
                }
            }

            public bool Contains(MapPoint p)
            {
                if (p.X < minX || p.X > maxX || p.TimeMs < start || p.TimeMs > end) return false;
                bool inside = false;
                var a = polygon[^1];
                foreach (var b in polygon)
                {
                    if ((a.TimeMs > p.TimeMs) != (b.TimeMs > p.TimeMs)
                        && p.X < a.X + (p.TimeMs - a.TimeMs) * (b.X - a.X) / (b.TimeMs - a.TimeMs)) inside = !inside;
                    a = b;
                }
                return inside;
            }
        }

        private readonly List<Region> regions = [];
        private Region? moving;

        public void Clear() { regions.Clear(); moving = null; }

        public void Build(MapDocument map, DtbGrid? draft = null, int index = -1)
        {
            Clear();
            if (draft?.Fill?.Contours.Any(c => c.Subtract) != true
                && !map.DtbGrids.Any(g => g.Fill?.Contours.Any(c => c.Subtract) == true)) return;
            foreach (var grid in map.DtbGrids)
            {
                var shape = draft?.Group == grid.Group ? draft : grid;
                if (shape.Fill is not { } fill) continue;
                for (int i = 0; i < fill.Contours.Count; i++)
                {
                    var contour = fill.Contours[i];
                    if (contour.Layer == fill.Layer) continue;
                    var region = new Region(shape.Group, contour);
                    region.Refresh();
                    if (shape == draft && i == index) moving = region;
                    regions.Add(region);
                }
            }
            regions.Sort((a, b) => b.Contour.Layer.CompareTo(a.Contour.Layer));
        }

        public void Update() => moving?.Refresh();

        public bool Hidden(DtbGrid shape, MapPoint point)
        {
            // Erase affects every existing fill. A later positive stroke only restores its own layer.
            foreach (var region in regions)
            {
                if (region.Contour.Layer <= shape.Fill!.Layer) break;
                if ((region.Contour.Subtract || region.Group == shape.Group) && region.Contains(point))
                    return region.Contour.Subtract;
            }
            return false;
        }
    }

    private readonly FillCoverage erasePreview = new();
    private readonly List<(DtbGrid Grid, Fruit Cell, bool Hidden)> erasePreviewCells = [];
    private readonly List<MapPoint> erasePreviewRestored = [];
    private readonly HashSet<Guid> erasePreviewHidden = [];

    private void ClearErasePreview()
    {
        erasePreview.Clear();
        erasePreviewCells.Clear();
        erasePreviewRestored.Clear();
        erasePreviewHidden.Clear();
    }

    private void BeginErasePreview(DtbGrid draft, int index)
    {
        erasePreview.Build(Document, draft, index);
        if (index < 0 || !draft.Fill!.Contours[index].Subtract) return;
        foreach (var fruit in Document.Fruits)
            if (fruit.Dtb is { Kind: DtbKind.Shape } cell && cell.Group != draft.Group
                && dtbFrames.TryGetValue(cell.Group, out var shape) && shape.Fill is not null)
                erasePreviewCells.Add((shape, fruit, false));
        foreach (var shape in Document.DtbGrids)
            if (shape.Fill is not null && shape.Group != draft.Group)
                foreach (var fruit in shape.Hidden) erasePreviewCells.Add((shape, fruit, true));
    }

    private void UpdateErasePreview()
    {
        erasePreview.Update();
        erasePreviewRestored.Clear();
        erasePreviewHidden.Clear();
        foreach (var (grid, cell, hidden) in erasePreviewCells)
        {
            var p = new MapPoint(cell.TimeMs, cell.X);
            if (erasePreview.Hidden(grid, p) == hidden) continue;
            if (hidden) erasePreviewRestored.Add(p);
            else erasePreviewHidden.Add(cell.Id);
        }
    }

    private static void ReconcileShapeErases(MapDocument map)
    {
        if (!map.DtbGrids.Any(g => g.Fill is { } fill && (g.Hidden.Count != 0 || fill.Contours.Any(c => c.Subtract)))) return;
        var coverage = new FillCoverage();
        coverage.Build(map);
        var shapes = map.DtbGrids.Where(g => g.Fill is not null).ToDictionary(g => g.Group);
        var occupied = new HashSet<(double, double)>();
        map.Fruits.RemoveAll(fruit =>
        {
            var point = new MapPoint(fruit.TimeMs, fruit.X);
            if (fruit.Dtb is { Kind: DtbKind.Shape } cell && shapes.TryGetValue(cell.Group, out var shape)
                && coverage.Hidden(shape, point))
            {
                shape.Hidden.Add(fruit);
                return true;
            }
            occupied.Add(GridCell(point));
            return false;
        });
        foreach (var shape in shapes.Values)
            shape.Hidden.RemoveAll(fruit =>
            {
                var point = new MapPoint(fruit.TimeMs, fruit.X);
                if (coverage.Hidden(shape, point) || !occupied.Add(GridCell(point))) return false;
                map.Fruits.Add(fruit);
                return true;
            });
    }
}
