namespace FruitsAtelier.Core;

public readonly record struct CatchPlateSprite(ConvertedCatchObject Object, double X, double Y, float Opacity);

public sealed class CatchPlatePreview
{
    private readonly CatchPlate plate;
    public CatchPlatePreview(IReadOnlyList<ConvertedCatchObject> objects, CatchAutoPreview autoplay,
        double circleSize, HashSet<(Guid SourceId, int EventIndex)> comboEnds, bool judgePosition = false)
    {
        plate = new(circleSize);
        double radius = CatchSize.CatchWidth(circleSize) / 2;
        foreach (var item in objects)
        {
            double x = autoplay.At(item.TimeMs).X;
            plate.Judge(item, x, !judgePosition || Math.Abs(x - item.X) <= radius, comboEnds.Contains((item.SourceId, item.EventIndex)));
        }
    }
    public IEnumerable<CatchPlateSprite> At(double time, double catcherX) => plate.At(time, catcherX);
}
