using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using FruitsAtelier.App.Skinning;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private void DrawCatcherTrail(ICanvas c, CatchTrail trail, float fieldLeft, float fieldWidth, float catchY,
        double? presentationTime = null, double? circleSize = null)
        => DrawTrail(c, skin, trail, fieldLeft, fieldWidth, catchY, presentationTime ?? LazerPresentationTime, circleSize ?? PreviewCircleSize);

    private static void DrawTrail(ICanvas c, CatchSkin? skin, CatchTrail trail, float fieldLeft,
        float fieldWidth, float catchY, double time, double circleSize)
    {
        float age = (float)(time - trail.TimeMs);
        float progress = Math.Clamp(age / (trail.AfterImage ? 1200 : 800), 0, 1);
        float eased = progress * progress;
        uint hyper = skin?.HyperDashColour ?? 0xFF0000;
        uint colour = trail.AfterImage ? skin?.HyperDashAfterImageColour ?? hyper : trail.Hyper ? hyper : 0xFFFFFF;
        DrawBody(c, skin, fieldLeft + (float)trail.X * fieldWidth / 512,
            catchY - (trail.AfterImage ? 10 * eased * fieldWidth / 512 : 0),
            fieldWidth * (trail.AfterImage ? .95f + .25f * eased : 1), colour,
            trail.AfterImage ? 1 - progress : .4f * MathF.Pow(1 - progress, 5), true, trail.FacingLeft,
            circleSize);
    }

    private void DrawCatcherBody(ICanvas c, float bodyX, float plateY, float drawWidth, uint color,
        float opacity, bool additive, bool facingLeft, bool brighten = false, double? circleSize = null)
        => DrawBody(c, skin, bodyX, plateY, drawWidth, color, opacity, additive, facingLeft, circleSize ?? PreviewCircleSize, brighten);

    private static void DrawBody(ICanvas c, CatchSkin? skin, float bodyX, float plateY, float drawWidth, uint color,
        float opacity, bool additive, bool facingLeft, double cs, bool brighten = false)
    {
        if (opacity <= 0) return;
        if (skin?.DrawCatcher(c, bodyX, plateY, drawWidth, cs, color, opacity, additive, facingLeft) == true) return;
        float size = CatchSize.CatcherWidth(cs) * drawWidth / 512;
        if (color == 0xFFFFFF && !brighten) color = 0xB5C9D0;
        float plateHeight = Math.Max(2, size * .055f);
        if (opacity == 1) c.Fill(new(bodyX - size / 2, plateY, size, plateHeight), color, 2);
        else c.Line(bodyX - size / 2, plateY + plateHeight / 2, bodyX + size / 2, plateY + plateHeight / 2, color, plateHeight, opacity);
        c.Circle(bodyX, plateY + size * .25f, size * .12f, color, opacity: opacity);
        Segment(-.35f, .08f, .35f, .08f, .05f);
        Segment(0, .37f, 0, .63f, .08f);
        Segment(0, .43f, -.3f, .12f, .06f);
        Segment(0, .43f, .3f, .12f, .06f);
        Segment(0, .62f, -.15f, .88f, .07f);
        Segment(0, .62f, .15f, .88f, .07f);
        void Segment(float x1, float y1, float x2, float y2, float weight)
            => c.Line(bodyX + size * x1, plateY + size * y1, bodyX + size * x2, plateY + size * y2, color, Math.Max(2, size * weight), opacity);
    }
}
