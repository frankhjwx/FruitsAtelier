// Adapted from vernonlim/osu 6fb6847115b953a28044144611dbd6898cd4d458.
// Copyright (c) 2025 ppy Pty Ltd. Licensed under the MIT Licence. See LICENSE.osu.txt.
namespace FruitsAtelier.Core;

/// <summary>NM NotePrecision in milliseconds. Missing context is null and unbounded precision is positive infinity.</summary>
public sealed partial class CatchNotePrecision
{
    private const double FrameTime = 1000.0 / 60;
    private double width, half;
    private readonly List<Note> notes = [];

    public static double?[] Calculate(IReadOnlyList<ConvertedCatchObject> objects, double circleSize)
    {
        var order = Enumerable.Range(0, objects.Count).Where(i => objects[i].Kind is CatchObjectKind.Fruit or CatchObjectKind.Droplet)
            .OrderBy(i => objects[i].TimeMs).ToArray();
        return new CatchNotePrecision().Evaluate(objects, circleSize, order, HyperDashCalculator.Calculate(objects, circleSize));
    }

    // Reuse the per-note working set across pointer previews. Only the returned values belong to the snapshot.
    public double?[] Evaluate(IReadOnlyList<ConvertedCatchObject> objects, double circleSize,
        IReadOnlyList<int> movementIndices, IReadOnlyList<HyperDashState> states)
    {
        var result = new double?[objects.Count];
        if (movementIndices.Count < 4) return result;
        width = CatchSize.CatchWidth(circleSize);
        half = width / 2;
        notes.EnsureCapacity(movementIndices.Count);
        int count = 0;
        // A difficulty object describes the arrival from the preceding fruit or droplet.
        // The first playable event supplies only the origin of the first movement.
        int previous = -1;
        for (int i = 0; i < movementIndices.Count;)
        {
            int current = movementIndices[i++];
            int first = current;
            while (i < movementIndices.Count && objects[movementIndices[i]].TimeMs - objects[first].TimeMs < .5)
            {
                int candidate = movementIndices[i++];
                if (!states[current].IsHyperDash && states[candidate].IsHyperDash) current = candidate;
            }
            if (i == movementIndices.Count) current = first;
            if (previous >= 0 && (i < movementIndices.Count || objects[current].TimeMs - objects[previous].TimeMs > .5))
            {
                if (count == notes.Count) notes.Add(new Note());
                notes[count].Reset(current, objects[current], objects[previous], states[current].IsHyperDash,
                    states[previous].IsHyperDash, half, count == 0 ? null : notes[count - 1]);
                count++;
            }
            previous = current;
        }
        if (notes.Count > count) notes.RemoveRange(count, notes.Count - count);
        if (count >= 3)
        {
            ClassifyMovements();
            Measure(result);
        }
        return result;
    }

    private sealed class Note
    {
        public int Index;
        public double Time, DeltaTime, DeltaPosition, PreviousX, LeftBorder, RightBorder;
        public bool Hyper, PreviousHyper;
        public Note? Previous, Next, Belt;
        public Pattern Type;
        public bool MovingRight, DirectionChange, HyperWalk, Stack, BeltHasAction;
        public int Wiggles;
        public double Position, Left, Right, Probability, ActionTime;
        public double? StandingLeft, StandingRight;

        public void Reset(int index, ConvertedCatchObject current, ConvertedCatchObject previous, bool hyper,
            bool previousHyper, double half, Note? prior)
        {
            Next = Belt = null;
            StandingLeft = StandingRight = null;
            Type = Pattern.None;
            DirectionChange = HyperWalk = Stack = BeltHasAction = false;
            Wiggles = 0;
            Probability = 1;
            Index = index;
            Previous = prior;
            if (prior is not null) prior.Next = this;
            Time = ActionTime = current.TimeMs;
            DeltaTime = Time - previous.TimeMs;
            Hyper = hyper;
            PreviousHyper = previousHyper;
            PreviousX = Math.Clamp((float)previous.X, 0, 512);
            Position = Math.Clamp((float)current.X, 0, 512);
            LeftBorder = Position - half;
            RightBorder = Position + half;
            // Resolve a tie in the incoming direction without shifting the original catch interval.
            if (prior?.Previous is { } earlier && Position == prior.Position)
                Position += prior.Position > earlier.Position ? .01 : -.01;
            DeltaPosition = Math.Abs(Position - PreviousX);
            MovingRight = prior is null ? Position >= PreviousX : Position > prior.Position;
            Left = Position - half;
            Right = Position + half;
        }

        public double Signed(double value) => MovingRight ? value : -value;
        public double Behind(double a, double b) => MovingRight ? Math.Min(a, b) : Math.Max(a, b);
        public double Ahead(double a, double b) => MovingRight ? Math.Max(a, b) : Math.Min(a, b);
        public double BackBorder => MovingRight ? LeftBorder : RightBorder;
        public double FrontBorder => MovingRight ? RightBorder : LeftBorder;
        public double PreviousFront => MovingRight ? Previous!.Right : Previous!.Left;
        public double PreviousBack => MovingRight ? Previous!.Left : Previous!.Right;
        public double Front
        {
            get => MovingRight ? Right : Left;
            set { if (MovingRight) Right = value; else Left = value; }
        }
        public double Back { set { if (MovingRight) Left = value; else Right = value; } }
    }

    private void Measure(double?[] result)
    {
        Note? leftHyper = null, rightHyper = null, leftmost = null, rightmost = null;
        double lastAction = -1;
        for (int i = 1; i + 1 < notes.Count; i++)
        {
            var prev = notes[i - 1]; var note = notes[i]; var next = notes[i + 1];
            double? precision = Corrected(note, next, note.Type);
            if (prev.Probability > 0) lastAction = prev.ActionTime;
            if (prev.Hyper)
            {
                if (note.MovingRight) { rightHyper = prev; rightmost = null; }
                else { leftHyper = prev; leftmost = null; }
            }
            if (!note.Hyper)
            {
                if (rightmost is null || rightmost.Position < note.Position) rightmost = note;
                if (leftmost is null || leftmost.Position > note.Position) leftmost = note;
            }
            else
            {
                bool right = next.Position >= note.Position;
                var prior = right ? leftHyper : rightHyper;
                if (prior is { Stack: false } && lastAction <= prior.Time && note.Probability == 0
                    && Math.Abs(prior.Position - note.Position) > half)
                {
                    // The turn between opposite hyperdashes can be an action between two note times.
                    note.Probability = 1;
                    note.ActionTime = (prior.Time + note.Time) / 2;
                    if ((right ? leftmost : rightmost) is { Previous: not null, Next: { } after } turn)
                    {
                        var original = (turn.Type, turn.Probability);
                        Update(turn, after, DirectionPattern(turn));
                        precision = Corrected(turn, after, turn.Type);
                        Update(turn, after, Classify(turn, after));
                        (turn.Type, turn.Probability) = original;
                    }
                }
            }
            if (next.Next is { } future && (next.Type == Pattern.AcceleratingStream
                || next.Type == Pattern.ExtendedDirectionChange && !next.Hyper))
            {
                double? alternative = Corrected(note, future, Classify(note, future));
                double? weighted = precision is null && next.Probability == 0 ? alternative
                    : alternative is null && next.Probability == 1 ? precision
                    : next.Probability * precision + (1 - next.Probability) * alternative;
                if (weighted is { } value) precision = precision.HasValue ? Math.Min(precision.Value, value) : value;
            }
            result[note.Index] = precision is double.NaN ? null : precision ?? double.PositiveInfinity;
        }
    }

    private double MinimumSpeed(Note note) => Math.Abs(note.Position -
        note.Behind(note.PreviousFront, note.Previous!.Position + note.Signed(half))) / Math.Max(note.DeltaTime - FrameTime, 1);

    private double? Corrected(Note note, Note next, Pattern type)
    {
        double time = next.Time - note.Time, distance = Math.Abs(next.Position - note.Position);
        double interval = next.Time - note.Previous!.Time;
        double speed = distance / Math.Max(time - FrameTime, 1);
        double arrival = note.Signed(note.Position - note.PreviousFront);
        double raw;
        switch (type)
        {
            case Pattern.JumpAfterHyperjump:
                if (distance - time >= half) return half / MinimumSpeed(note);
                return (half - distance + interval - (arrival - half) / MinimumSpeed(note)) / 2;
            case Pattern.Hyperjumps:
                return ((half - distance) / speed - (arrival - half) / MinimumSpeed(note) + interval) / 2;
            case Pattern.HyperjumpAfterJump:
                double velocity = Math.Abs(next.Position - (note.PreviousFront + note.Signed(note.DeltaTime))) / Math.Max(time - FrameTime, 1);
                raw = arrival <= note.DeltaTime - half ? half
                    : ((note.Signed(next.Position - note.PreviousFront) + half - note.DeltaTime) / velocity
                        + (interval - arrival + half)) / 2;
                break;
            case Pattern.PotentialStandstill:
                double edgeSpeed = Math.Abs(next.Position - note.BackBorder) / Math.Max(time - FrameTime, 1);
                raw = note.DeltaPosition <= half ? ((width - 2 * distance) / (2 * speed) + (time + note.DeltaPosition + half)) / 2
                    : ((width - 2 * distance) / (2 * edgeSpeed) + (time + width)) / 2;
                break;
            case Pattern.Jumps:
            case Pattern.AcceleratingStream when distance > time / 2 + half:
                raw = (time + width - distance) / 2;
                break;
            default:
                return null;
        }

        double distanceRatio = type is Pattern.PotentialStandstill or Pattern.AcceleratingStream ? 0 : Math.Min(1, note.DeltaPosition / width);
        double timeRatio = Math.Clamp((note.DeltaTime - note.DeltaPosition) / width, 0, 1);
        double correction = .3 * Math.Pow(1 - distanceRatio, .6) + .7 * Math.Pow(timeRatio, 1.25);
        return raw * Math.Clamp(1 + correction * (1.3 - 1), 1, 1.3);
    }
}
