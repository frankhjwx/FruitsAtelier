using System.Numerics;
using FruitsAtelier.App.Rendering;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private readonly record struct OsuLink(Vector2 A, Vector2 B, Guid From, Guid To, double Time, uint Colour, double? Ratio, float Opacity)
    {
        public Vector2 LabelAt { get; init; }
    }

    private readonly List<OsuLink> osuLinks = [];

    private void PaintOsuLinks(ICanvas c)
    {
        float radius = (float)OsuCanvasRadius * OsuCanvasBounds.Width / 512;
        float gap = Math.Max(radius * .52f, 6);
        // Canvas layers follow the playhead, but a return bend depends on chronological neighbours.
        osuLinks.Sort(static (a, b) => a.Time.CompareTo(b.Time));
        for (int i = 0; i < osuLinks.Count; i++)
        {
            var link = osuLinks[i];
            float length = Vector2.Distance(link.A, link.B);
            var direction = length > 0 ? (link.B - link.A) / length : Vector2.UnitX;
            var normal = new Vector2(direction.Y, -direction.X);
            bool turn = i > 0 && Returns(osuLinks[i - 1], link) || i + 1 < osuLinks.Count && Returns(link, osuLinks[i + 1]);
            bool curved = turn || length < 2 * gap + 24;
            float bend = curved ? Math.Max(radius * .9f, 14) : 0;
            if (!turn && normal.Y > 0) normal = -normal;
            var mid = (link.A + link.B) / 2 + normal * bend;
            osuLinks[i] = link with { LabelAt = mid + normal * 19 };
            if (length < 10) continue;
            var a = link.A + (curved ? normal : direction) * gap;
            var b = link.B + (curved ? normal : -direction) * gap;
            Vector2? control = curved ? mid * 2 - (a + b) / 2 : null;
            for (int pass = 0; pass < 2; pass++)
            {
                uint colour = pass == 0 ? 0x10131A : link.Colour;
                c.GradientLine(a, b, control, colour, pass == 0 ? 5 : 3, .85f * link.Opacity);
                if (length < 20) continue;
                var tip = mid + direction * 4;
                for (int side = -1; side <= 1; side += 2)
                {
                    var wing = mid - direction * 3 + normal * (side * 5);
                    c.Line(wing.X, wing.Y, tip.X, tip.Y, colour, pass == 0 ? 5 : 2.5f, link.Opacity);
                }
            }
        }

        foreach (var link in osuLinks)
        {
            if (link.Ratio is not { } ratio) continue;
            string text = L.Get(UsesSpeedDistanceSnap ? "ds.lazerSpeed" : "assist.ratio", ratio);
            float width = c.MeasureText(text, 11) + 10;
            var rect = new Rect(link.LabelAt.X - width / 2, link.LabelAt.Y - 10, width, 20);
            c.Fill(rect, Panel, 3, .94f * link.Opacity);
            c.TextOpacity(text, rect.X + 5, rect.Y + 3, 11, Foreground, width - 10, false, link.Opacity);
        }

        bool Returns(OsuLink first, OsuLink second) => first.To == second.From
            && Vector2.Distance(first.B, second.A) <= gap && Vector2.Distance(first.A, second.B) <= gap;
    }
}
