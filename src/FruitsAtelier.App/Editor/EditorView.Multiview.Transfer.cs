using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private sealed record MultiTransfer(MultiLane Source, ConvertedCatchObject[] Notes, double FirstTime,
        double Left, double Right);

    private bool MoveMultiTransfer(MultiviewState state, float x, float y, bool release)
    {
        if (state.Transfer is null)
        {
            var source = state.Pressed ?? state.Active;
            bool moving = drag == DragKind.Objects && state.DragNotes is not null && selectionScaleSide == 0;
            if (!moving && state.Pressed is null) return false;
            if (x >= source.Area.X && x <= source.Area.Right)
            {
                if (release) state.Pressed = null;
                return !moving;
            }

            // Leaving the column turns the in-place move into a copy of the original selection.
            var notes = moving ? state.DragNotes! : source.Scene!.Notes;
            if (moving)
            {
                CancelInteraction();
                StatusMessage = "";
            }
            state.Pressed = null;
            var ids = source == state.Active ? objectSelection : source.Selection;
            var selected = notes.Where(n => ids.Contains(n.SourceId)).ToArray();
            if (selected.Length == 0) return true;
            double first = ClipboardParents(source.Map).Where(p => ids.Contains(p.Id)).Min(p => p.TimeMs);
            var positions = selected.Where(n => n.Kind != CatchObjectKind.Banana).Select(n => n.X)
                .Concat(source.Map.Fruits.Where(f => ids.Contains(f.Id)).Select(f => f.X))
                .Concat(source.Map.Tracks.Where(t => ids.Contains(t.Id)).SelectMany(t => t.Nodes).Select(n => n.X))
                .Concat(source.Map.ImportedSliders.Where(s => ids.Contains(s.Id)).Select(s => s.X)).ToArray();
            state.Transfer = new(source, selected, first, positions.Length == 0 ? 0 : positions.Min(),
                positions.Length == 0 ? 512 : positions.Max());
        }
        mouseX = x; mouseY = y;
        if (!release) return true;
        var transfer = state.Transfer;
        state.Transfer = null;
        for (int i = 0; i < state.Count; i++)
        {
            if (state.Lane(i) is not { } target || MultiDrop(state, transfer, target) is not { } drop) continue;
            if (transfer.Source != state.Active) RequestLaneActivation(state, transfer.Source);
            if (!TryCopySnapshot(out var snapshot)) return true;
            RequestLaneActivation(state, target);
            PasteObjects(snapshot!, transfer.Source.Session.Id, drop.TimeMs, drop.X);
            break;
        }
        return true;
    }

    private MapPoint? MultiDrop(MultiviewState state, MultiTransfer transfer, MultiLane target)
    {
        if (target == transfer.Source || target.Scene is null || !target.Area.Contains(mouseX, mouseY)) return null;
        var point = target.Transform.ToMap(mouseX, mouseY);
        double time = transfer.FirstTime + point.TimeMs - state.Grab.TimeMs;
        if (snap)
        {
            var timing = target == state.Active ? SnapTiming() : target.Scene.Timing;
            time = timing.Snap(time, target.Session.EditingPreferences.BeatSnapDivisor);
        }
        double dx = SnapX(transfer.Left + point.X - state.Grab.X) - transfer.Left;
        dx = transfer.Right - transfer.Left > 512 ? 0 : Math.Clamp(dx, -transfer.Left, 512 - transfer.Right);
        return new(Math.Max(0, time), dx);
    }

    private void DrawMultiTransfer(ICanvas c, MultiviewState state, MultiLane lane, double start, double end)
    {
        if (state.Transfer is not { } transfer || MultiDrop(state, transfer, lane) is not { } drop) return;
        float field = (float)lane.Transform.Width;
        float size = IsLazerEditing ? field : Math.Min(field, lane.Area.Width * .88f);
        double shift = drop.TimeMs - transfer.FirstTime;
        double margin = (2 * CatchSize.FruitRadius(lane.Map.CircleSize) * size / 512 + 10) / lane.Transform.PixelsPerMs;
        int first = FirstAfter(transfer.Notes, start - shift - margin);
        lane.SliderPoints.Clear();
        for (int i = first; i < transfer.Notes.Length && transfer.Notes[i].TimeMs <= end - shift + margin; i++)
        {
            var note = transfer.Notes[i];
            if (showTargets && transfer.Source.Scene!.Sliders.Contains(note.SourceId))
            {
                var path = lane.Transform.ToScreen(new(note.TimeMs + shift, note.PathX + drop.X));
                if (lane.SliderPoints.TryGetValue(note.SourceId, out var previous))
                    c.Line(previous.X, previous.Y, (float)path.X, (float)path.Y, Accent, 2.5f, .4f);
                lane.SliderPoints[note.SourceId] = ((float)path.X, (float)path.Y);
            }
            double x = note.Kind == CatchObjectKind.Banana ? note.X : note.X + drop.X;
            var pixel = lane.Transform.ToScreen(new(note.TimeMs + shift, x));
            DrawFruit(c, skin, note, (float)pixel.X, (float)pixel.Y, size, .5f, lane.Map.CircleSize,
                new CatchObjectVisual(0, 1), Accent, 0, false);
        }
    }
}
