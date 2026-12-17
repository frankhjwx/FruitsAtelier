namespace FruitsAtelier.Core;

public enum MaskChannel { Dark, Light, Alpha }

public sealed record AspireMask(int Width, int Height, ReadOnlyMemory<byte> Bgra,
    ReadOnlyMemory<byte> Paint, MaskChannel Channel, byte Threshold = 128, bool Inverted = false)
{
    public const int MaxSide = 512;

    internal bool Valid() => Width is > 0 and <= MaxSide && Height is > 0 and <= MaxSide
        && Bgra.Length == Width * Height * 4 && Paint.Length == Width * Height
        && Enum.IsDefined(Channel) && !Paint.Span.ContainsAnyExcept((byte)0, (byte)1, (byte)2);

    public bool ContentEquals(AspireMask other) => ReferenceEquals(this, other)
        || Width == other.Width && Height == other.Height && Threshold == other.Threshold
        && Inverted == other.Inverted && Channel == other.Channel && Bgra.Span.SequenceEqual(other.Bgra.Span)
        && Paint.Span.SequenceEqual(other.Paint.Span);

    public bool Contains(int i)
    {
        if (Paint.Span[i] is var brush && brush != 0) return (brush == 1) != Inverted;
        int p = i * 4;
        var data = Bgra.Span;
        int alpha = data[p + 3];
        if (Channel == MaskChannel.Alpha) return (alpha >= Threshold) != Inverted;
        int luma = 29 * data[p] + 150 * data[p + 1] + 77 * data[p + 2];
        bool dark = luma * 255 < Threshold * 256 * alpha;
        return (alpha > 0 && dark == (Channel == MaskChannel.Dark)) != Inverted;
    }

    public bool Contains(double u, double v) => Contains(Math.Clamp((int)(v * Height), 0, Height - 1) * Width
        + Math.Clamp((int)(u * Width), 0, Width - 1));
}

public readonly record struct FillVertex(MapPoint Point, MapPoint? Control = null);

public sealed class FillContour
{
    public long Layer { get; set; }
    public bool Subtract { get; set; }
    public List<FillVertex> Vertices { get; } = [];
}

public sealed class AspireFill
{
    public long Layer { get; set; }
    public MapPoint Origin { get; set; }
    public double PitchMs { get; set; }
    public double PitchX { get; set; }
    public int SnapX { get; set; }
    public bool Triangles { get; set; }
    public AspireMask? Mask { get; set; }
    public List<FillContour> Contours { get; } = [];

    internal AspireFill DeepClone()
    {
        // Mask channels are immutable. Only a brush stroke needs a private paint buffer.
        var copy = new AspireFill { Layer = Layer, Origin = Origin, PitchMs = PitchMs, PitchX = PitchX,
            SnapX = SnapX, Triangles = Triangles, Mask = Mask };
        foreach (var contour in Contours)
        {
            var clone = new FillContour { Layer = contour.Layer, Subtract = contour.Subtract };
            clone.Vertices.AddRange(contour.Vertices);
            copy.Contours.Add(clone);
        }
        return copy;
    }

    internal bool ContentEquals(AspireFill other)
    {
        if (Layer != other.Layer || Origin != other.Origin || PitchMs != other.PitchMs || PitchX != other.PitchX
            || SnapX != other.SnapX || Triangles != other.Triangles || Contours.Count != other.Contours.Count
            || (Mask is null ? other.Mask is not null : other.Mask is null || !Mask.ContentEquals(other.Mask))) return false;
        for (int i = 0; i < Contours.Count; i++)
            if (Contours[i].Layer != other.Contours[i].Layer || Contours[i].Subtract != other.Contours[i].Subtract
                || !Contours[i].Vertices.SequenceEqual(other.Contours[i].Vertices)) return false;
        return true;
    }

    internal void TransformFrom(AspireFill source, Func<MapPoint, MapPoint> map)
    {
        var origin = source.Origin;
        Origin = map(origin);
        PitchMs = Math.Max(.001, Math.Abs(map(origin + new MapPoint(source.PitchMs, 0)).TimeMs - Origin.TimeMs));
        PitchX = Math.Max(.001, Math.Abs(map(origin + new MapPoint(0, source.PitchX)).X - Origin.X));
        for (int i = 0; i < Contours.Count; i++)
        for (int j = 0; j < Contours[i].Vertices.Count; j++)
        {
            var v = source.Contours[i].Vertices[j];
            Contours[i].Vertices[j] = new(map(v.Point), v.Control is { } h ? map(h) : null);
        }
    }

    internal bool Valid()
    {
        if (Layer is < 0 or long.MaxValue || !Finite(Origin) || !double.IsFinite(PitchMs) || !double.IsFinite(PitchX)
            || PitchMs <= 0 || PitchX <= 0 || SnapX is < 0 or > 512) return false;
        if (Mask is not null) return Contours.Count == 0 && Mask.Valid();
        return Contours.Count > 0 && Contours.All(c => c is not null && c.Layer is >= 0 and < long.MaxValue && c.Vertices.Count >= 3
            && c.Vertices.All(v => Finite(v.Point) && (v.Control is not { } h || Finite(h)))) && !Contours[0].Subtract;
        static bool Finite(MapPoint p) => double.IsFinite(p.TimeMs) && double.IsFinite(p.X);
    }
}
