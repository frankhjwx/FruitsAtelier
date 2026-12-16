namespace FruitsAtelier.Core;

public sealed partial class CatchAutoPreview
{
    private CatchAutoPreview(CatchAutoFrame[] route)
    {
        frames = route;
        facingLeft = Facing(route);
        hyperIntervals = [];
        tintChanges = [];
    }

    // Playable events are chronological. Score all simultaneous notes together, then
    // backtrack so a later narrow opening can influence an earlier movement.
    public static CatchAutoPreview Dodge(IReadOnlyList<ConvertedCatchObject> objects, double circleSize)
    {
        const int step = 2, lanes = 512 / step + 1;
        const long catchCost = 1L << 40;
        double radius = CatchSize.CatchWidth(circleSize) / 2;
        int rows = 0;
        for (int i = 0; i < objects.Count; i++)
            if (objects[i].TimeMs >= 0 && (i == 0 || objects[i].TimeMs != objects[i - 1].TimeMs)) rows++;
        var route = new CatchAutoFrame[rows + 1];
        route[0] = new(0, 256, false);
        var parents = new ushort[checked(rows * lanes)];
        var costs = new long[lanes];
        var next = new long[lanes];
        var queue = new int[lanes];
        var penalties = new long[lanes + 1];
        Array.Fill(costs, long.MaxValue / 2);
        costs[256 / step] = 0;
        int row = 0;
        for (int i = 0; i < objects.Count;)
        {
            double time = objects[i].TimeMs;
            if (time < 0) { i++; continue; }
            int reach = (int)Math.Min(lanes - 1, (time - route[row].TimeMs) / step);
            Array.Clear(penalties);
            do
            {
                double x = objects[i++].X;
                Penalize(x, radius, catchCost);
                Penalize(x, radius + 8, lanes);
            } while (i < objects.Count && objects[i].TimeMs == time);

            // Two sliding minima find the cheapest reachable predecessor including
            // linear travel distance, without comparing every pair of positions.
            Sweep(1, 0);
            Sweep(-1, lanes - 1);
            long penalty = 0;
            for (int j = 0; j < lanes; j++)
            {
                penalty += penalties[j];
                next[j] = Math.Min(long.MaxValue / 2, next[j] + penalty);
            }
            (costs, next) = (next, costs);
            route[++row] = new(time, 0, false);

            void Sweep(int direction, int start)
            {
                int head = 0, tail = 0;
                for (int j = start; j >= 0 && j < lanes; j += direction)
                {
                    if (head < tail && (j - queue[head]) * direction > reach) head++;
                    while (tail > head && costs[queue[tail - 1]] - direction * queue[tail - 1] >= costs[j] - direction * j) tail--;
                    queue[tail++] = j;
                    int from = queue[head];
                    long cost = costs[from] + Math.Abs(j - from);
                    if (direction < 0 && cost >= next[j]) continue;
                    next[j] = cost;
                    parents[row * lanes + j] = (ushort)from;
                }
            }
        }
        int best = Array.IndexOf(costs, costs.Min());
        for (int r = rows; r > 0; r--)
        {
            route[r] = route[r] with { X = best * step };
            best = parents[(r - 1) * lanes + best];
            route[r - 1] = route[r - 1] with
            {
                Dashing = Math.Abs(route[r].X - best * step) > .5 * (route[r].TimeMs - route[r - 1].TimeMs)
            };
        }
        return new(route);

        void Penalize(double x, double range, long amount)
        {
            int first = Math.Max(0, (int)Math.Ceiling((x - range) / step));
            int last = Math.Min(lanes - 1, (int)Math.Floor((x + range) / step));
            if (first > last) return;
            penalties[first] += amount;
            penalties[last + 1] -= amount;
        }
    }
}
