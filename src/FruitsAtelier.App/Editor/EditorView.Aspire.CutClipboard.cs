using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private sealed record CutClipboard(DtbCut Cut, Guid Group, MapPoint Origin);
    private CutClipboard? copiedCut;

    private static MapPoint GridOrigin(DtbGrid grid) =>
        new(Math.Min(grid.Start.TimeMs, grid.End.TimeMs), Math.Min(grid.Start.X, grid.End.X));

    private bool PasteCut(CutClipboard copy)
    {
        if (notesLocked) { StatusMessage = L.Get("assist.locked"); return false; }
        if (LegacyDropletRefreshBusy || history.HasActiveTransaction) return false;
        if (IsOsuCanvas || tool != Tool.Select || AspirePlacement || SelectedDtb() is not { Kind: DtbKind.Grid } element
            || !dtbFrames.TryGetValue(element.Group, out var target))
        {
            StatusMessage = L.Get("dtb.pickGrid");
            return false;
        }

        var origin = GridOrigin(target);
        var end = new MapPoint(Math.Max(target.Start.TimeMs, target.End.TimeMs), Math.Max(target.Start.X, target.End.X));
        var path = copy.Cut.Path.DeepClone();
        var delta = origin - copy.Origin;
        var centre = new MapPoint((path.Nodes.Min(n => n.TimeMs) + path.Nodes.Max(n => n.TimeMs)) / 2,
            (path.Nodes.Min(n => n.X) + path.Nodes.Max(n => n.X)) / 2);
        var middle = (origin + end) * .5;
        if (target.Group == copy.Group)
            delta = new(0, centre.X <= middle.X ? element.Step : -element.Step);
        if (centre.X + delta.X < origin.X || centre.X + delta.X > end.X)
            delta = delta with { X = middle.X - centre.X };
        if (centre.TimeMs + delta.TimeMs < origin.TimeMs || centre.TimeMs + delta.TimeMs > end.TimeMs)
            delta = delta with { TimeMs = middle.TimeMs - centre.TimeMs };
        TranslateCut(copy.Cut.Path, path, delta);
        path.Id = Guid.NewGuid();
        foreach (var node in path.Nodes)
        {
            node.Id = Guid.NewGuid();
            if (node.OutgoingCurve is { } curve)
                foreach (var point in curve.Controls) point.Id = Guid.NewGuid();
        }

        var pasted = copy.Cut with { Path = path };
        PrepareCut(target);
        AddCut(pasted, cutIds);
        return ApplyCut(null, pasted, paste: true);
    }

    private bool TranslateCut(CurveTrack original, CurveTrack preview, MapPoint delta)
    {
        // Brush samples can reverse direction. Limit the displacement once so
        // every segment keeps its shape and the handles stay relative.
        double time = delta.TimeMs, x = delta.X;
        double duration = EditableDurationMs;
        foreach (var node in original.Nodes)
        {
            time = Math.Clamp(time, Math.Min(0, -node.TimeMs), Math.Max(0, duration - node.TimeMs));
            x = Math.Clamp(x, Math.Min(0, -node.X), Math.Max(0, 512 - node.X));
        }
        if (time == 0 && x == 0) return false;
        for (int i = 0; i < original.Nodes.Count; i++)
        {
            preview.Nodes[i].TimeMs = original.Nodes[i].TimeMs + time;
            preview.Nodes[i].X = original.Nodes[i].X + x;
        }
        return true;
    }
}
