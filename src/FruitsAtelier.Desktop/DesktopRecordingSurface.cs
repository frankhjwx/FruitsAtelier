using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using FruitsAtelier.App.Media;
using FruitsAtelier.App.Rendering;

namespace FruitsAtelier.Desktop;

internal sealed class DesktopRecordingSurface(int width, int height) : IRecordingSurface
{
    private readonly ImageCache cache = new();
    private readonly RenderTargetBitmap target = new(new PixelSize(width, height), new Vector(96, 96));

    public unsafe bool Render(Func<ICanvas, bool> draw, byte[] pixels)
    {
        using (var context = target.CreateDrawingContext())
        using (var canvas = new DesktopCanvas(context, cache))
            if (!draw(canvas)) return false;
        fixed (byte* ptr = pixels)
        {
            using var buffer = new LockedFramebuffer((nint)ptr, target.PixelSize, width * 4,
                target.Dpi, PixelFormat.Bgra8888, null);
            target.CopyPixels(buffer, AlphaFormat.Opaque);
        }
        return true;
    }

    public void Dispose() { target.Dispose(); cache.Dispose(); }
}
