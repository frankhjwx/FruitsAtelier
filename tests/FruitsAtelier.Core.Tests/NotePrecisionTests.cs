using FruitsAtelier.Core;

internal static class NotePrecisionTests
{
    public static void Run()
    {
        // NotePrecision after correction in vernonlim/osu 6fb6847115b953a28044144611dbd6898cd4d458.
        var jumps = Pattern(110, 100, 200, 350, 100, 260, 70, 255, 10, 120, 300, 410, 330, 200, 140, 10, 400, 200);
        var values = CatchNotePrecision.Calculate(jumps, 5);
        Check(values[0] is null && values[1] is null && values[^1] is null, "Missing context produced a precision value.");
        Near(values[2], 38.9188374);
        Near(values[3], 38.7333117);
        Near(values[7], 39.5333916);
        Near(values[10], 47.7000008);
        Near(values[13], 39.1598781);
        Near(values[15], 32.3675951);

        var stacks = Pattern(90, 100, 100, 100, 200, 200, 200, 180, 140, 250, 120, 100, 180, 195, 300, 175, 410, 100);
        var stacked = CatchNotePrecision.Calculate(stacks, 5);
        Near(stacked[2], 49.0100010);
        Check(stacked[6] == double.PositiveInfinity, "Continuous stack should have no finite timing constraint.");
        Near(stacked[7], 38.2312936);
        Near(stacked[8], 22.7000008);
        Near(stacked[10], 105.6879566);
        Near(stacked[12], 44.6524353);

        var mixed = jumps.Select((o, index) => index % 2 == 0 ? o : o with { Kind = CatchObjectKind.Droplet })
            .Append(jumps[0] with { Kind = CatchObjectKind.TinyDroplet, TimeMs = 1120, EventIndex = 21 })
            .Append(jumps[0] with { Kind = CatchObjectKind.Banana, TimeMs = 1230, EventIndex = 22 })
            .Reverse().ToArray();
        var reversed = CatchNotePrecision.Calculate(mixed, 5);
        Check(reversed.Take(2).All(v => v is null) && reversed.Skip(2).Reverse().SequenceEqual(values),
            "Fruit and droplet results must retain their input indices and ignore tiny droplets and bananas.");
        Check(!CatchNotePrecision.Calculate(jumps, 3).SequenceEqual(values), "Circle size should affect the catch window.");
        Check(CatchNotePrecision.Calculate(jumps[..3], 5).All(v => v is null), "Short patterns lack full movement context.");
        var calculator = new CatchNotePrecision();
        foreach (var (source, cs) in new[] { (jumps, 5), (stacks, 4), (jumps[..5], 7), (jumps, 5) })
        {
            var actual = calculator.Evaluate(source, cs, Enumerable.Range(0, source.Length).ToArray(),
                HyperDashCalculator.Calculate(source, cs));
            Check(actual.SequenceEqual(CatchNotePrecision.Calculate(source, cs)), "Placement reused stale note state.");
        }
        var simultaneous = jumps.ToList();
        simultaneous.Insert(3, jumps[2] with { EventIndex = 25, TimeMs = jumps[2].TimeMs + .25 });
        var grouped = CatchNotePrecision.Calculate(simultaneous, 5);
        Check(grouped[2].HasValue != grouped[3].HasValue && grouped.Skip(4).Any(v => v is > 0 and < double.PositiveInfinity),
            "Near-simultaneous arrivals should contribute one representative.");
    }

    private static ConvertedCatchObject[] Pattern(int gap, params int[] xs)
        => xs.Select((x, i) => new ConvertedCatchObject(Guid.Empty, i, CatchObjectKind.Fruit, 1000 + gap * i, x, x, x, 0, true)).ToArray();

    private static void Near(double? value, double expected)
        => Check(value.HasValue && Math.Abs(value.Value - expected) < 1e-6, $"Expected {expected} ms, got {value}.");

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
