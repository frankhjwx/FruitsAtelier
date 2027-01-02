using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using FruitsAtelier.Core.Patterns;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private sealed record MultiTransfer(MultiLane Source, ConvertedCatchObject[] Notes, double[] Beats,
        double GrabBeats, double BeatLength, double Left, double Width);

    private readonly record struct MultiPlacement(TimingMap.Lookup Timing, double TimeMs, double Scale, double OffsetX)
    {
        public double X(double x) => x * Scale + OffsetX;
    }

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
            var timing = source == state.Active ? SnapTiming() : source.Scene!.Timing;
            var beats = new double[selected.Length];
            beats[0] = PatternPlacement.BeatsBetween(timing, first, selected[0].TimeMs);
            for (int i = 1; i < beats.Length; i++)
                beats[i] = beats[i - 1] + PatternPlacement.BeatsBetween(timing, selected[i - 1].TimeMs, selected[i].TimeMs);
            double left = positions.Length == 0 ? 0 : positions.Min();
            state.Transfer = new(source, selected, beats, PatternPlacement.BeatsBetween(timing, first, state.Grab.TimeMs),
                timing.At(first).BeatLengthMs, left, positions.Length == 0 ? 0 : positions.Max() - left);
        }
        mouseX = x; mouseY = y;
        if (!release) return true;
        var transfer = state.Transfer;
        state.Transfer = null;
        for (int i = 0; i < state.Count; i++)
        {
            if (state.Lane(i) is not { } target || MultiDrop(state, transfer, target) is not { } drop) continue;
            if (transfer.Source != state.Active) RequestLaneActivation(state, transfer.Source);
            if (!TryCopySnapshot(out var snapshot, forTransfer: true)) return true;
            int count = ClipboardParents(snapshot!).Count();
            RequestLaneActivation(state, target);
            InsertPattern(count, (before, order) => PatternPlacement.PrepareTransfer(snapshot!, before, drop.TimeMs, drop.Scale)
                .CreateDocument(drop.OffsetX, order));
            break;
        }
        return true;
    }

    private MultiPlacement? MultiDrop(MultiviewState state, MultiTransfer transfer, MultiLane target)
    {
        if (target == transfer.Source || target.Scene is null || !target.Area.Contains(mouseX, mouseY)) return null;
        var point = target.Transform.ToMap(mouseX, mouseY);
        var timing = target == state.Active ? SnapTiming() : target.Scene.Timing;
        double time = timing.OffsetBeats(point.TimeMs, -transfer.GrabBeats);
        if (snap) time = timing.Snap(time, target.Session.EditingPreferences.BeatSnapDivisor);
        time = Math.Max(0, time);
        double scale = timing.At(time).BeatLengthMs / transfer.BeatLength;
        if (transfer.Width * scale > 512) scale = 512 / transfer.Width;
        double left = SnapX(point.X + (transfer.Left - state.Grab.X) * scale);
        left = Math.Clamp(left, 0, Math.Max(0, 512 - transfer.Width * scale));
        return new(timing, time, scale, left - transfer.Left * scale);
    }

    private void DrawMultiTransfer(ICanvas c, MultiviewState state, MultiLane lane, double start, double end)
    {
        if (state.Transfer is not { } transfer || MultiDrop(state, transfer, lane) is not { } drop) return;
        float field = (float)lane.Transform.Width;
        float size = IsLazerEditing ? field : Math.Min(field, lane.Area.Width * .88f);
        double margin = (2 * CatchSize.FruitRadius(lane.Map.CircleSize) * size / 512 + 10) / lane.Transform.PixelsPerMs;
        double minBeat = PatternPlacement.BeatsBetween(drop.Timing, drop.TimeMs, start - margin);
        var lastTiming = drop.Timing.At(end + margin);
        bool singleTempo = lastTiming.OffsetMs <= start - margin;
        int first = Array.BinarySearch(transfer.Beats, minBeat);
        if (first < 0) first = ~first;
        while (first > 0 && transfer.Beats[first - 1] >= minBeat) first--;
        lane.SliderPoints.Clear();
        for (int i = first; i < transfer.Notes.Length; i++)
        {
            var note = transfer.Notes[i];
            double time = singleTempo ? start - margin + (transfer.Beats[i] - minBeat) * lastTiming.BeatLengthMs
                : drop.Timing.OffsetBeats(drop.TimeMs, transfer.Beats[i]);
            if (time > end + margin) break;
            if (showTargets && transfer.Source.Scene!.Sliders.Contains(note.SourceId))
            {
                var path = lane.Transform.ToScreen(new(time, drop.X(note.PathX)));
                if (lane.SliderPoints.TryGetValue(note.SourceId, out var previous))
                    c.Line(previous.X, previous.Y, (float)path.X, (float)path.Y, Accent, 2.5f, .4f);
                lane.SliderPoints[note.SourceId] = ((float)path.X, (float)path.Y);
            }
            double x = note.Kind == CatchObjectKind.Banana ? note.X : drop.X(note.X);
            var pixel = lane.Transform.ToScreen(new(time, x));
            DrawFruit(c, skin, note, (float)pixel.X, (float)pixel.Y, size, .5f, lane.Map.CircleSize,
                new CatchObjectVisual(0, 1), Accent, 0, false);
        }
    }
}
