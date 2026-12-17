namespace FruitsAtelier.Core;

public enum DtbKind { Row, Corridor, Grid, Shape }
public enum DtbDistribution { Even, Inner, Outer }
[Flags]
public enum DtbSides { None = 0, Left = 1, Right = 2, Both = Left | Right }

// Each authored parent carries its membership. Relative offsets keep the centre
// recoverable after moving an element or omitting one wall at a playfield edge.
public sealed record DtbElement(Guid Group, DtbKind Kind, int Gap, int Step, DtbDistribution Distribution,
    DtbSides Sides, int Divisor, double OffsetX = 0)
{
    public static void RemapGroups(MapDocument copy)
    {
        var groups = new Dictionary<Guid, Guid>();
        foreach (var fruit in copy.Fruits)
            if (fruit.Dtb is { } row) fruit.Dtb = Remap(row);
        foreach (var track in copy.Tracks)
            if (track.Dtb is { } wall) track.Dtb = Remap(wall);

        foreach (var grid in copy.DtbGrids)
        {
            foreach (var fruit in grid.Hidden)
            {
                fruit.Dtb = Remap(fruit.Dtb!);
                fruit.Id = Guid.NewGuid();
            }
            grid.Group = groups[grid.Group];
            foreach (var cut in grid.Cuts) cut.Path.Id = Guid.NewGuid();
        }

        DtbElement Remap(DtbElement element)
        {
            if (!groups.TryGetValue(element.Group, out var id)) groups[element.Group] = id = Guid.NewGuid();
            return element with { Group = id };
        }
    }

    internal bool Valid() => Group != Guid.Empty && Enum.IsDefined(Kind) && Enum.IsDefined(Distribution)
        && Enum.IsDefined(Sides) && Gap is >= 4 and <= 480 && Step is >= 8 and <= 192
        && Divisor is >= 1 and <= 48 && double.IsFinite(OffsetX) && Math.Abs(OffsetX) <= 512;
}
