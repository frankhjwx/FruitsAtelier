using System.Runtime.InteropServices;
using FruitsAtelier.App.Media;
using Vortice.Direct2D1;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace FruitsAtelier.App.Rendering;

public sealed partial class D2DCanvas : IRecordingSurface
{
    private ID3D11Texture2D? recordingTexture, recordingStaging;

    private void CreateRecordingTarget(int w, int h)
    {
        width = w; height = h; dpi = 96;
        var description = new Texture2DDescription
        {
            Width = (uint)w, Height = (uint)h, MipLevels = 1, ArraySize = 1,
            Format = Format.B8G8R8A8_UNorm, SampleDescription = new(1, 0),
            BindFlags = BindFlags.RenderTarget | BindFlags.ShaderResource
        };
        recordingTexture = device!.CreateTexture2D(description);
        description.Usage = ResourceUsage.Staging;
        description.BindFlags = BindFlags.None;
        description.CPUAccessFlags = CpuAccessFlags.Read;
        recordingStaging = device.CreateTexture2D(description);
        using var surface = recordingTexture.QueryInterface<IDXGISurface>();
        target = context!.CreateBitmapFromDxgiSurface(surface,
            new BitmapProperties1(new Vortice.DCommon.PixelFormat(description.Format, Vortice.DCommon.AlphaMode.Ignore),
                96, 96, BitmapOptions.Target | BitmapOptions.CannotDraw));
        context.Target = target;
        context.TextAntialiasMode = TextAntialiasMode.Grayscale;
    }

    bool IRecordingSurface.Render(Func<ICanvas, bool> draw, byte[] pixels)
    {
        Begin();
        bool ready;
        try { ready = draw(this); }
        finally
        {
            while (clipDepth > 0) Unclip();
            drawing = false;
            context!.EndDraw().CheckError();
        }
        if (!ready) return false;
        immediateContext!.CopyResource(recordingStaging!, recordingTexture!);
        immediateContext.Map(recordingStaging!, 0, MapMode.Read, Vortice.Direct3D11.MapFlags.None, out var mapped).CheckError();
        try
        {
            for (int row = 0; row < height; row++)
                Marshal.Copy(mapped.DataPointer + row * (int)mapped.RowPitch, pixels, row * width * 4, width * 4);
        }
        finally { immediateContext.Unmap(recordingStaging!, 0); }
        return true;
    }
}
