namespace FruitsAtelier.Core;

// Brush strokes may reverse time. Their distance metric belongs to the original
// gesture so a later zoom cannot change which cells the stroke covers.
public sealed record DtbCut(CurveTrack Path, double Gap, double BrushScale = 0);

public sealed class DtbGrid
{
    public Guid Group { get; set; }
    public MapPoint Start { get; set; }
    public MapPoint End { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public AspireFill? Fill { get; set; }
    public List<DtbCut> Cuts { get; } = [];
    public List<Fruit> Hidden { get; } = [];

    public DtbGrid DeepClone()
    {
        var grid = new DtbGrid { Group = Group, Start = Start, End = End, Fill = Fill?.DeepClone() };
        grid.Hidden.AddRange(Hidden.Select(f => f.DeepClone()));
        grid.Cuts.AddRange(Cuts.Select(c => c with { Path = c.Path.DeepClone() }));
        return grid;
    }

    internal bool ContentEquals(DtbGrid other)
    {
        if (Group != other.Group || Start != other.Start || End != other.End
            || (Fill is null ? other.Fill is not null : other.Fill is null || !Fill.ContentEquals(other.Fill))
            || Cuts.Count != other.Cuts.Count || Hidden.Count != other.Hidden.Count) return false;
        for (int i = 0; i < Cuts.Count; i++)
        {
            var a = Cuts[i]; var b = other.Cuts[i];
            if (a.Gap != b.Gap || a.BrushScale != b.BrushScale || !a.Path.ContentEquals(b.Path)) return false;
        }
        for (int i = 0; i < Hidden.Count; i++)
            if (!Hidden[i].ContentEquals(other.Hidden[i])) return false;
        return true;
    }

    public void TransformFrom(DtbGrid source, Func<double, double> time, Func<double, double> x, double widthScale = 1)
    {
        MapPoint Map(MapPoint p) => new(time(p.TimeMs), x(p.X));
        Start = Map(source.Start);
        End = Map(source.End);
        Fill?.TransformFrom(source.Fill!, Map);
        for (int i = 0; i < Hidden.Count; i++)
        {
            Hidden[i].TimeMs = time(source.Hidden[i].TimeMs);
            Hidden[i].X = x(source.Hidden[i].X);
        }
        for (int i = 0; i < Cuts.Count; i++)
        {
            var original = source.Cuts[i];
            Cuts[i] = Cuts[i] with { Gap = original.Gap * widthScale, BrushScale = original.BrushScale * widthScale };
            for (int j = 0; j < original.Path.Nodes.Count; j++)
            {
                var a = original.Path.Nodes[j]; var b = Cuts[i].Path.Nodes[j];
                var point = new MapPoint(a.TimeMs, a.X);
                var mapped = Map(point);
                b.HandleIn = Map(point + a.HandleIn) - mapped;
                b.HandleOut = Map(point + a.HandleOut) - mapped;
                if (a.OutgoingCurve is { } curve)
                    for (int k = 0; k < curve.Controls.Count; k++)
                        b.OutgoingCurve!.Controls[k].Offset = Map(point + curve.Controls[k].Offset) - mapped;
                b.TimeMs = mapped.TimeMs;
                b.X = mapped.X;
            }
        }
    }

    internal static bool Valid(MapDocument document)
    {
        if (document.DtbGrids.Count == 0) return true;
        var ids = document.Fruits.Select(f => f.Id).ToHashSet();
        var groups = new HashSet<Guid>();
        var paths = new HashSet<Guid>();
        foreach (var grid in document.DtbGrids)
        {
            if (grid is null || grid.Group == Guid.Empty || !groups.Add(grid.Group)
                || !Finite(grid.Start) || !Finite(grid.End)) return false;
            if (grid.Fill is { } fill && (!fill.Valid() || grid.Cuts.Count > 0)) return false;
            foreach (var f in grid.Hidden)
                if (f?.Dtb is not { } element || element.Kind != (grid.Fill is null ? DtbKind.Grid : DtbKind.Shape)
                    || !element.Valid() || element.Group != grid.Group
                    || !ids.Add(f.Id) || !Finite(new(f.TimeMs, f.X)) || !double.IsFinite(f.Y)) return false;
            foreach (var cut in grid.Cuts)
            {
                if (cut?.Path is not { Nodes.Count: > 0 } path || !paths.Add(path.Id)
                    || !(cut.Gap > 0 && double.IsFinite(cut.Gap)) || !(cut.BrushScale >= 0 && double.IsFinite(cut.BrushScale))
                    || path.Nodes.Any(n => n is null || !Finite(new(n.TimeMs, n.X)))) return false;
                if (cut.BrushScale == 0 && CurveMath.ValidateTrack(path, requireComplete: true).Count != 0) return false;
            }
        }
        return true;
        static bool Finite(MapPoint p) => double.IsFinite(p.TimeMs) && double.IsFinite(p.X);
    }
}
