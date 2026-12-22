// Adapted from vernonlim/osu 6fb6847115b953a28044144611dbd6898cd4d458.
// Copyright (c) 2025 ppy Pty Ltd. Licensed under the MIT Licence. See LICENSE.osu.txt.
namespace FruitsAtelier.Core;

public sealed partial class CatchNotePrecision
{
    private enum Pattern
    {
        None, PotentialStack, StackBeginning, NarrowStack, StackContinuation, StackEnd,
        JumpAfterHyperjump, Hyperjumps, HyperjumpAfterJump, Jumps,
        HyperStream, PotentialStandstill, ExtendedDirectionChange, AcceleratingStream, FreeStream
    }

    private void ClassifyMovements()
    {
        notes[0].Probability = notes[^1].Probability = 0;
        for (int i = 0; i + 1 < notes.Count; i++)
        {
            var note = notes[i];
            var next = i == 0 ? note : notes[i + 1];
            note.DirectionChange = note.MovingRight ? next.Position < note.Position : next.Position > note.Position;
            double distance = Math.Abs(next.Position - (next.Position < note.Position ? note.RightBorder : note.LeftBorder));
            note.HyperWalk = note.Hyper && distance / Math.Max(next.DeltaTime - FrameTime, 1) * next.DeltaTime / 2 >= distance - half;
        }
        for (int i = 1; i + 1 < notes.Count; i++)
        {
            var note = notes[i]; var next = notes[i + 1];
            Update(note, next, Classify(note, next));
            CurvedStack(note, next);
            if (Classify(note, next) == Pattern.StackBeginning && note.DeltaPosition <= .6 * width && !note.Hyper)
            {
                note.Probability = 0;
                note.Type = Pattern.None;
            }
            note.Probability = Math.Clamp((note.Probability - .03) / (.85 - .03), 0, 1);
        }
    }

    private static Pattern DirectionPattern(Note note) => !note.DirectionChange ? Pattern.None
        : note.Previous!.Hyper ? note.Hyper ? Pattern.Hyperjumps : Pattern.JumpAfterHyperjump
        : note.Hyper ? Pattern.HyperjumpAfterJump : Pattern.Jumps;

    private Pattern Classify(Note note, Note next, bool skipStack = false)
    {
        var prev = note.Previous!;
        double distance = Math.Abs(next.Position - note.Position);
        if (!skipStack)
        {
            if (prev.Stack)
            {
                if (OutsideStandingRange(next, prev)
                    || Math.Max(note.Position - half, next.Position - half) > Math.Min(note.Position + half, next.Position + half))
                    return Pattern.StackEnd;
                if (prev.StandingLeft <= note.Position + half && prev.StandingRight >= note.Position - half)
                    return Pattern.StackContinuation;
            }
            if (prev.StandingLeft.HasValue && Math.Abs(next.Position - prev.Position) <= width && distance <= width)
                return distance <= .6 * width ? Pattern.NarrowStack : Pattern.PotentialStack;
            if (note.DirectionChange && distance <= width) return Pattern.StackBeginning;
        }
        if (note.DirectionChange) return DirectionPattern(note);
        if (prev.Hyper) return Pattern.HyperStream;
        double displacement = note.Signed(prev.Position - prev.PreviousX);
        if (note.Hyper && (displacement > half || displacement > 0 && prev.PreviousHyper)) return Pattern.PotentialStandstill;
        if (prev.MovingRight != note.MovingRight) return Pattern.ExtendedDirectionChange;
        if (note.Hyper) return Pattern.None;
        return note.DeltaPosition / note.DeltaTime <= next.DeltaPosition / next.DeltaTime && distance > half
            ? Pattern.AcceleratingStream : Pattern.FreeStream;
    }

    private bool OutsideStandingRange(Note next, Note prev) =>
        next.Position + half < prev.StandingLeft || next.Position - half > prev.StandingRight;

    private static double StandingWidth(Note next, int wiggles = 0) =>
        Math.Clamp(-.0045 * next.DeltaTime + 1.24, .6, 1) * (1 + Math.Max(0, wiggles) * .025);

    private void Update(Note note, Note next, Pattern type)
    {
        var prev = note.Previous!;
        double front = note.PreviousFront;
        note.Type = type;
        switch (type)
        {
            case Pattern.NarrowStack:
                SetStandingRange();
                note.Left = note.StandingLeft!.Value;
                note.Right = note.StandingRight!.Value;
                note.Stack = true;
                note.Probability = 0;
                break;
            case Pattern.StackBeginning:
                SetStandingRange();
                bool edge = note.Position < half && next.Position < half || 512 - note.Position < half && 512 - next.Position < half;
                Update(note, next, edge ? Pattern.NarrowStack : Classify(note, next, true));
                break;
            case Pattern.PotentialStack:
                if (next.DeltaPosition <= .6 * width)
                {
                    Update(note, next, Pattern.NarrowStack);
                    break;
                }
                if (OutsideStandingRange(next, prev))
                {
                    note.StandingLeft = note.StandingRight = null;
                    note.Stack = false;
                    Update(note, next, Classify(note, next, true));
                    break;
                }
                SetStandingRange();
                note.Stack = true;
                double scale = prev.Type == Pattern.JumpAfterHyperjump && prev.Previous is not null ? Math.Sqrt(MinimumSpeed(prev)) : 1;
                if (next.DeltaPosition / width * Math.Pow(scale, 2) >= StandingWidth(next) && !note.Hyper)
                {
                    note.Wiggles++;
                    Update(note, next, Classify(note, next, true));
                }
                else note.Probability = 0;
                break;
            case Pattern.StackContinuation:
                if (next.DeltaPosition / width >= StandingWidth(next)) note.Wiggles = prev.Wiggles + 1;
                if (next.DeltaPosition / width >= StandingWidth(next, prev.Wiggles) && !note.Hyper)
                    Update(note, next, Classify(note, next, true));
                else note.Probability = 0;
                note.Stack = true;
                note.StandingLeft = note.Left = prev.StandingLeft!.Value;
                note.StandingRight = note.Right = prev.StandingRight!.Value;
                break;
            case Pattern.StackEnd:
                note.Stack = false;
                note.StandingLeft = note.StandingRight = null;
                prev.Left = prev.LeftBorder;
                prev.Right = prev.RightBorder;
                note.Back = note.BackBorder;
                note.Front = prev.Position + note.Signed(half + note.DeltaTime);
                Update(note, next, Classify(note, next, true));
                break;
            case Pattern.JumpAfterHyperjump:
                note.Probability = DirectionChangeWeight(next, note, MinimumSpeed(note));
                note.Front = next.Position + note.Signed(half + next.DeltaTime);
                break;
            case Pattern.Hyperjumps:
                note.Probability = 1;
                double speed = Math.Abs(next.Position - note.Position) / Math.Max(next.Time - note.Time - FrameTime, 1);
                note.Front = next.Position + note.Signed(half + next.DeltaTime * speed);
                break;
            case Pattern.HyperjumpAfterJump:
                note.Probability = 1;
                double distance = Math.Abs(note.Behind(prev.Front + note.Signed(note.DeltaTime), note.FrontBorder) - next.Position);
                double velocity = distance / Math.Max(1, next.DeltaTime - FrameTime);
                note.Front = next.Position + note.Signed(half + velocity * next.DeltaTime);
                break;
            case Pattern.Jumps:
                note.Probability = DirectionChangeWeight(next, note, 1);
                note.Front = note.Behind(front + note.Signed(note.DeltaTime), next.Position + note.Signed(half + next.DeltaTime));
                break;
            case Pattern.HyperStream:
                note.Probability = 0;
                note.Left = note.Right = note.Position;
                break;
            case Pattern.PotentialStandstill:
                note.Back = note.Position - note.Signed(half);
                note.Front = note.Behind(front + note.Signed(note.DeltaTime), note.Position + note.Signed(half));
                note.Probability = (prev.Left + prev.Right) / 2 <= note.Position
                    ? 1 - Cdf(note.Position + half - note.DeltaTime, prev)
                    : Cdf(note.Position - half + note.DeltaTime, prev);
                break;
            case Pattern.ExtendedDirectionChange:
                note.Probability = 0;
                note.Left = note.LeftBorder;
                note.Right = note.RightBorder;
                break;
            case Pattern.AcceleratingStream:
                double average = (note.DeltaTime + next.DeltaTime) / 2;
                note.Probability = Math.Max(0, note.MovingRight
                    ? Cdf(next.Position - half - average, prev) - Cdf(note.Position + half - note.DeltaTime, prev)
                    : Cdf(note.Position - half + note.DeltaTime, prev) - Cdf(next.Position + half + average, prev));
                note.Back = note.Ahead(next.Position - note.Signed(half + next.DeltaTime), note.Position - note.Signed(half));
                note.Front = note.Behind(front + note.Signed(note.DeltaTime), next.Position + note.Signed(half));
                break;
            case Pattern.FreeStream:
                note.Probability = 0;
                note.Back = note.BackBorder;
                note.Front = note.Behind(front + note.Signed(note.DeltaTime), note.FrontBorder);
                break;
            default:
                note.Probability = 0;
                break;
        }

        void SetStandingRange()
        {
            note.StandingLeft = Math.Max(note.Position - half, next.Position - half);
            note.StandingRight = Math.Min(note.Position + half, next.Position + half);
        }
    }

    private double DirectionChangeWeight(Note next, Note note, double velocity)
    {
        double distance = Math.Abs(next.Position - note.Position);
        if (next.Next is { } future && !next.DirectionChange)
        {
            if (next.Hyper && note.DirectionChange) return 1;
            if (!next.Hyper) distance = Math.Abs(future.Position - note.Position);
        }
        return Math.Clamp(Math.Pow(Math.Min(distance, .6 * width) / (.6 * width), .6 / Math.Pow(velocity, 1.1)), 0, 1);
    }

    private void CurvedStack(Note note, Note next)
    {
        var prev = note.Previous!;
        var belt = prev.Belt;
        if (belt is not null && note.Hyper && belt.MovingRight != next.MovingRight) return;
        bool inside = belt is not null && WithinBelt(note, belt, belt.Type);
        var type = note.DirectionChange && !note.Hyper
            ? prev.Hyper ? Pattern.JumpAfterHyperjump : Pattern.Jumps : Pattern.None;
        double? probability = CurvedStackProbability(note, next, type);
        bool begins = probability.HasValue && WithinBelt(next, note, type);
        bool right = next.Position >= note.Position;
        if (belt is not null && inside && note.Hyper && right != belt.MovingRight && !prev.BeltHasAction
            && (note.MovingRight ? prev.Position > note.Position : prev.Position < note.Position))
        {
            prev.Position = note.Position + (right ? .01 : -.01);
            note.MovingRight = note.Position >= prev.Position;
            note.DirectionChange = note.MovingRight ? next.Position < note.Position : next.Position > note.Position;
            Update(note, next, Classify(note, next));
        }
        else if (!inside && begins && WithinBelt(note, note, type))
        {
            note.Belt = note;
            note.Probability = Math.Min(probability!.Value, note.Probability);
            note.Type = type;
        }
        else if (belt is not null && prev.Hyper && begins)
        {
            note.Belt = note;
            note.Probability *= belt.Probability;
            note.Type = type;
        }
        else if (inside && belt is not null && (note.Hyper && right == belt.MovingRight || WithinBelt(next, belt, belt.Type)))
        {
            note.Probability *= belt.Probability;
            note.Belt = belt;
        }
        if (note.Belt is not null) note.BeltHasAction = prev.BeltHasAction || note.Probability > 0;
    }

    // A curved stack can be caught on one continuous walk or dash through the overlapping catch intervals.
    private bool WithinBelt(Note note, Note belt, Pattern type)
    {
        var prev = belt.Previous!;
        if (type == Pattern.JumpAfterHyperjump)
            return Crosses(belt.Position + half, belt.Position - half, prev.HyperWalk);
        if (type != Pattern.Jumps) return false;
        double first = belt.Behind(belt.PreviousFront, belt.FrontBorder) + belt.Signed(half);
        double last = belt.Ahead(belt.PreviousBack + belt.Signed(belt.DeltaTime), belt.BackBorder) - belt.Signed(half);
        return Crosses(first, last, true);

        bool Crosses(double a, double b, bool walk)
        {
            double x = belt.Signed(note.Position - a), y = belt.Signed(note.Position - b);
            double min = Math.Min(x, y), max = Math.Max(x, y);
            return note.Time >= min + belt.Time && note.Time <= max + belt.Time
                || walk && note.Time >= min * 2 + belt.Time && note.Time <= max * 2 + belt.Time;
        }
    }

    private double? CurvedStackProbability(Note note, Note next, Pattern type)
    {
        if (type == Pattern.JumpAfterHyperjump)
            return note.Signed(next.Position - note.Position) < next.DeltaTime - half ? 1 : 0;
        if (type != Pattern.Jumps) return null;
        var prev = note.Previous!;
        double a = note.Position - note.Signed(half + note.DeltaTime);
        double b = next.Position + note.Signed(half - note.DeltaTime - next.DeltaTime);
        double c = note.Position - note.Signed(half + note.DeltaTime / 2);
        double d = next.Position + note.Signed(half - (note.DeltaTime + next.DeltaTime) / 2);
        double min1 = Math.Min(a, b), min2 = Math.Min(c, d), max1 = Math.Max(a, b), max2 = Math.Max(c, d);
        if (Math.Max(min1, min2) < Math.Min(max1, max2))
            return Math.Max(1 - Cdf(max1, prev) + Cdf(min1, prev) - Cdf(max2, prev) + Cdf(min2, prev), 0);
        return Math.Max(1 - Cdf(Math.Max(max1, max2), prev) + Cdf(Math.Min(min1, min2), prev), 0);
    }

    private static double Cdf(double position, Note note)
    {
        double x = ((note.Left + note.Right) / 2 - position) / (Math.Abs(note.Right - note.Left) / 6 * Math.Sqrt(2));
        if (x == 0) return .5;
        double t = 1 / (1 + .3275911 * Math.Abs(x));
        double tau = t * (.254829592 + t * (-.284496736 + t * (1.421413741 + t * (-1.453152027 + t * 1.061405429))));
        double erf = 1 - tau * Math.Exp(-x * x);
        return .5 * (1 - (x >= 0 ? erf : -erf));
    }
}
