using System.Numerics;

namespace FruitsAtelier.App.Rendering;

public readonly record struct Rect(float X, float Y, float Width, float Height)
{
    public float Right => X + Width;
    public float Bottom => Y + Height;
    public bool Contains(float x, float y) => x >= X && y >= Y && x < Right && y < Bottom;
}

public interface ICanvas
{
    void Fill(Rect r, uint color, float radius = 0, float opacity = 1);
    void Stroke(Rect r, uint color, float width = 1, float radius = 0);
    void StrokeOpacity(Rect r, uint color, float width, float radius, float opacity)
    {
        if (opacity > 0) Stroke(r, color, width, radius);
    }
    void Line(float x1, float y1, float x2, float y2, uint color, float width = 1, float opacity = 1);
    void FillWaveform(ReadOnlySpan<Vector2> contour, uint color) { }
    const float GradientStart = .35f;
    void GradientLine(Vector2 start, Vector2 end, Vector2? control, uint color, float width, float opacity)
    {
        var previous = start;
        for (int i = 1; i <= 16; i++)
        {
            float t = i / 16f;
            var next = Vector2.Lerp(start, end, t);
            if (control is { } bend) next += 2 * t * (1 - t) * (bend - (start + end) / 2);
            Line(previous.X, previous.Y, next.X, next.Y, color, width, opacity * (GradientStart + (1 - GradientStart) * t));
            previous = next;
        }
    }
    void Polyline(IReadOnlyList<System.Numerics.Vector2> points, float x, float y, float scale,
        uint color, float width, float opacity)
    {
        for (int i = 1; i < points.Count; i++)
            Line(x + points[i - 1].X * scale, y + points[i - 1].Y * scale,
                x + points[i].X * scale, y + points[i].Y * scale, color, width, opacity);
    }
    void PrepareSliderBodies(int denseBodyCount, bool deferred = false) { }
    void ReleaseDifficultyResources() { }
    void ReleaseDifficultyResources(bool preserveMedia) => ReleaseDifficultyResources();
    void SliderBody(IReadOnlyList<System.Numerics.Vector2> points, float x, float y, float scale,
        float diameter, uint border, uint accent, float opacity)
    {
        Polyline(points, x, y, scale, border, diameter * scale * .921875f, opacity);
        Polyline(points, x, y, scale, accent, diameter * scale * .8125f, opacity * .7f);
    }
    void Circle(float x, float y, float radius, uint color, bool filled = true, float width = 1, float opacity = 1);
    float MeasureText(string text, float size, bool bold = false) => text.Length * size * 0.6f;
    void Text(string text, float x, float y, float size, uint color, float maxWidth = 10000, bool bold = false);
    float MeasureStyledText(string text, float size, bool bold, bool italic) => MeasureText(text, size, bold);
    void StyledText(string text, float x, float y, float size, uint color, float maxWidth, bool bold, bool italic)
        => Text(text, x, y, size, color, maxWidth, bold);
    void TextOpacity(string text, float x, float y, float size, uint color, float maxWidth, bool bold, float opacity)
    {
        if (opacity > 0) Text(text, x, y, size, color, maxWidth, bold);
    }
    bool Image(string filePath, Rect destination, uint tint = 0xFFFFFF, Rect? source = null, float opacity = 1);
    bool SpriteImage(string filePath, Rect destination, uint tint, Rect source, float opacity, float rotation, bool additive)
        => Image(filePath, destination, tint, source, opacity);
    bool AdditiveImage(string filePath, Rect destination, uint tint, float opacity)
        => Image(filePath, destination, tint, opacity: opacity);
    bool CatcherImage(string filePath, Rect destination, uint tint, float opacity, bool additive, bool flipHorizontal)
        => additive ? AdditiveImage(filePath, destination, tint, opacity) : Image(filePath, destination, tint, opacity: opacity);
    void MaskPreview(byte[] pixels, int width, int height, Rect destination) { }
    bool Thumbnail(string filePath, Rect destination) => false;
    bool BackgroundImage(string filePath, Rect destination) => Image(filePath, destination);
    void BeginStoryboard() { }
    void EndStoryboard() { }
    void PrepareStoryboardImages(IReadOnlyList<string> paths) { }
    bool StoryboardImagesReady(IReadOnlyList<string> paths) => true;
    void RetainStoryboardImages(IReadOnlyList<string> paths) { }
    void StoryboardSprite(string path, float x, float y, float scaleX, float scaleY,
        uint tint, float opacity, float rotationRadians, bool additive, bool flipX, bool flipY,
        float originX, float originY) { }
    bool VideoImage(string path, Rect destination, double positionMs, bool playing, double rate) => false;
    bool PrepareVideoImage(string path, double positionMs, bool playing, double rate) => true;
    bool RetainedVideoImage(Rect destination) => false;
    void StopVideo() { }
    void RetainVideo(string? path, bool preparing = false) => StopVideo();
    void ReleaseStoryboardResources() => StopVideo();
    string? MediaError => null;
    long MediaGeneration => 0;
    void CachedPreview(object key, Rect bounds, Action<ICanvas, Rect> draw) => draw(this, bounds);
    void DimBackground(Rect bounds, uint color, float opacity) => Fill(bounds, color, opacity: opacity);
    void Flashlight(Rect bounds, float x, float y, float radius) { }
    void Clip(Rect r);
    void Unclip();
}

internal sealed class ScaledCanvas(ICanvas canvas, Rect destination, float scale, float originX = 0, float originY = 0) : ICanvas
{
    internal float X(float x) => destination.X + (x - originX) * scale;
    private float Y(float y) => destination.Y + (y - originY) * scale;
    internal Rect Map(Rect r) => new(X(r.X), Y(r.Y), r.Width * scale, r.Height * scale);
    public void Fill(Rect r, uint color, float radius = 0, float opacity = 1) => canvas.Fill(Map(r), color, radius * scale, opacity);
    public void Stroke(Rect r, uint color, float width = 1, float radius = 0) => canvas.Stroke(Map(r), color, width * scale, radius * scale);
    public void StrokeOpacity(Rect r, uint color, float width, float radius, float opacity)
        => canvas.StrokeOpacity(Map(r), color, width * scale, radius * scale, opacity);
    public void Line(float x1, float y1, float x2, float y2, uint color, float width = 1, float opacity = 1)
        => canvas.Line(X(x1), Y(y1), X(x2), Y(y2), color, width * scale, opacity);
    public void Circle(float x, float y, float radius, uint color, bool filled = true, float width = 1, float opacity = 1)
        => canvas.Circle(X(x), Y(y), radius * scale, color, filled, width * scale, opacity);
    public float MeasureText(string text, float size, bool bold = false) => canvas.MeasureText(text, size * scale, bold) / scale;
    public void Text(string text, float x, float y, float size, uint color, float maxWidth = 10000, bool bold = false)
        => canvas.Text(text, X(x), Y(y), size * scale, color, maxWidth * scale, bold);
    public void TextOpacity(string text, float x, float y, float size, uint color, float maxWidth, bool bold, float opacity)
        => canvas.TextOpacity(text, X(x), Y(y), size * scale, color, maxWidth * scale, bold, opacity);
    public bool Image(string path, Rect destination, uint tint = 0xFFFFFF, Rect? source = null, float opacity = 1)
        => canvas.Image(path, Map(destination), tint, source, opacity);
    public bool Thumbnail(string path, Rect bounds) => canvas.Thumbnail(path, Map(bounds));
    public bool SpriteImage(string path, Rect bounds, uint tint, Rect source, float opacity, float rotation, bool additive)
        => canvas.SpriteImage(path, Map(bounds), tint, source, opacity, rotation, additive);
    public bool CatcherImage(string path, Rect bounds, uint tint, float opacity, bool additive, bool flipHorizontal)
        => canvas.CatcherImage(path, Map(bounds), tint, opacity, additive, flipHorizontal);
    public void Clip(Rect r) => canvas.Clip(Map(r));
    public void Unclip() => canvas.Unclip();
}

internal static class SliderTrackGradient
{
    internal const int Steps = 24;
    internal static uint Colour(uint accent, int step)
    {
        float amount = step / (float)(Steps - 1);
        uint Channel(int shift)
        {
            float value = (accent >> shift) & 255;
            float outer = value * .9f, inner = Math.Min(255, value * 1.125f + 63.75f);
            return (uint)Math.Clamp(MathF.Round(outer + (inner - outer) * amount), 0, 255);
        }
        return Channel(16) << 16 | Channel(8) << 8 | Channel(0);
    }
}
