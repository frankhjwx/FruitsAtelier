using System.Numerics;
using FruitsAtelier.App.Rendering;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private readonly record struct OsuLink(Vector2 A, Vector2 B, Guid From, Guid To, double Time, uint Colour, double? Ratio, float Opacity)
    {
        public Vector2 LabelAt { get; init; }
        public Vector2 Normal { get; init; }
        public bool Priority { get; init; }
    }

    private readonly record struct OsuHeadMarker(int Index, Vector2 Point, int Count);
    private readonly List<OsuLink> osuLinks = [];
    private readonly List<Rect> osuLabelObstacles = [];
    private readonly List<OsuHeadMarker> osuHeadMarkers = [];

    private void PaintOsuLinks(ICanvas c)
    {
        var bounds = CanvasRenderBounds;
        float radius = (float)OsuCanvasRadius * OsuCanvasBounds.Width / 512;
        float gap = Math.Max(radius * .52f, 6);
        var pointer = new Vector2(mouseX, mouseY);
        osuLabelObstacles.Clear();
        osuHeadMarkers.Clear();
        if ((placementGhost is not null || objectSelection.Count > 0) && MovementPanelBounds() is { } panel)
            osuLabelObstacles.Add(panel);

        // Picking and paint order follow the playhead. Keep bends and label priority in song order.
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
            osuLinks[i] = link with
            {
                LabelAt = mid, Normal = normal,
                Priority = IsObjectSelected(link.From) || IsObjectSelected(link.To)
                    || Vector2.Distance(pointer, link.A) < radius || Vector2.Distance(pointer, link.B) < radius
            };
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

        // Native circles own their combo digits. Only annotate the stack outside them.
        foreach (int index in osuCanvasVisible)
        {
            var item = osuCanvasObjects[index];
            if (item.Spinner || item.Start + 700 <= osuCanvasLayerTime) continue;
            double shift = -item.Stack * OsuCanvasRadius / 10;
            var head = OsuCanvasScreen(item.X + shift, item.Y + shift);
            var point = new Vector2(head.X, head.Y);
            bool joined = false;
            for (int j = 0; j < osuHeadMarkers.Count; j++)
            {
                var marker = osuHeadMarkers[j];
                var front = osuCanvasObjects[marker.Index];
                float separation = Vector2.Distance(point, marker.Point);
                if (separation < 15 || Distance(item.X, item.Y, front.X, front.Y) < 3)
                {
                    osuHeadMarkers[j] = marker with { Count = marker.Count + 1 };
                    joined = true;
                    break;
                }
            }
            if (!joined)
            {
                osuHeadMarkers.Add(new(index, point, 1));
                float keep = Math.Max(10, radius * .7f);
                osuLabelObstacles.Add(new(point.X - keep, point.Y - keep, keep * 2, keep * 2));
            }
        }

        foreach (var marker in osuHeadMarkers)
        {
            var item = osuCanvasObjects[marker.Index];
            var p = marker.Point;
            if (marker.Count <= 1) continue;
            string count = $"×{marker.Count}";
            if (Vector2.Distance(pointer, p) < radius)
            {
                var lines = new List<string>();
                foreach (int index in osuCanvasVisible)
                {
                    var o = osuCanvasObjects[index];
                    if (o.Spinner || o.Start + 700 <= osuCanvasLayerTime) continue;
                    double shift = -o.Stack * OsuCanvasRadius / 10;
                    var head = OsuCanvasScreen(o.X + shift, o.Y + shift);
                    if (Distance(item.X, item.Y, o.X, o.Y) < 3 || Distance(p.X, p.Y, head.X, head.Y) < 15)
                        lines.Add($"#{o.NumberText}  {Time(o.Start)}");
                    if (lines.Count == 6) break;
                }
                count += "  " + string.Join("  ·  ", lines);
            }
            if (!Label(count, p, -Vector2.UnitY, radius + 16, Foreground))
                Label($"×{marker.Count}", p, -Vector2.UnitY, radius + 16, Foreground);
        }

        for (int pass = 0; pass < 2; pass++)
            foreach (var link in osuLinks)
            {
                if (link.Priority != (pass == 0) || link.Ratio is not { } ratio) continue;
                string text = L.Get(UsesSpeedDistanceSnap ? "ds.lazerSpeed" : "assist.ratio", ratio);
                float separation = Vector2.Distance(link.A, link.B);
                float offset = separation < radius * 2 + 20 ? radius + 16 : 19;
                Label(text, link.LabelAt, link.Normal, offset, link.Colour, link.Opacity);
            }

        bool Returns(OsuLink first, OsuLink second) => first.To == second.From
            && Vector2.Distance(first.B, second.A) <= gap && Vector2.Distance(first.A, second.B) <= gap;

        bool Label(string text, Vector2 point, Vector2 normal, float offset, uint colour, float opacity = 1)
        {
            float width = c.MeasureText(text, 11) + 10;
            for (int k = 0; k < 8; k++)
            {
                float d = offset + k / 2 * 23;
                var centre = point + normal * ((k % 2 == 0 ? 1 : -1) * d);
                var rect = new Rect(centre.X - width / 2, centre.Y - 10, width, 20);
                if (rect.X < bounds.X || rect.Right > bounds.Right || rect.Y < bounds.Y || rect.Bottom > bounds.Bottom) continue;
                bool blocked = false;
                foreach (var obstacle in osuLabelObstacles)
                    if (Intersects(rect, obstacle)) { blocked = true; break; }
                if (blocked) continue;
                if (d > 23)
                {
                    var start = Vector2.Lerp(point, centre, Math.Min(.8f, Math.Max(9, gap) / d));
                    c.Line(start.X, start.Y, centre.X, centre.Y, colour, 1, .65f * opacity);
                }
                c.Fill(rect, Panel, 3, .94f * opacity);
                c.TextOpacity(text, rect.X + 5, rect.Y + 3, 11, Foreground, width - 10, false, opacity);
                osuLabelObstacles.Add(rect);
                return true;
            }
            return false;
        }
    }
}
