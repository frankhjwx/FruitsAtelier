using System.Numerics;
using FruitsAtelier.App.Rendering;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private readonly record struct OsuLink(Vector2 A, Vector2 B, Guid From, Guid To, double Time, uint Colour, double? Ratio)
    {
        public Vector2 LabelAt { get; init; }
        public Vector2 Normal { get; init; }
        public bool Priority { get; init; }
    }

    private readonly record struct OsuHeadMarker(int Index, Vector2 Point, int Count, bool Covered);
    private readonly List<OsuLink> osuLinks = [];
    private readonly List<Rect> osuLabelObstacles = [];
    private readonly List<OsuHeadMarker> osuHeadMarkers = [];

    private void PaintOsuLinks(ICanvas c)
    {
        var bounds = CanvasRenderBounds;
        float radius = (float)OsuCanvasRadius * OsuCanvasBounds.Width / 512;
        float gap = Math.Clamp(radius * .34f, 5, 22);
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
            float bend = turn ? Math.Clamp(radius * .8f, 14, 52) : 0;
            if (!turn && normal.Y > 0) normal = -normal;
            var mid = (link.A + link.B) / 2 + normal * bend;
            osuLinks[i] = link with
            {
                LabelAt = mid, Normal = normal,
                Priority = IsObjectSelected(link.From) || IsObjectSelected(link.To)
                    || Vector2.Distance(pointer, link.A) < radius || Vector2.Distance(pointer, link.B) < radius
            };
            if (length < 10) continue;
            float trim = Math.Min(gap, length * .23f);
            var a = link.A + direction * trim;
            var b = link.B - direction * trim;
            if (turn)
            {
                a = link.A + normal * gap;
                b = link.B + normal * gap;
            }
            for (int pass = 0; pass < 2; pass++)
            {
                uint colour = pass == 0 ? 0x10131A : link.Colour;
                int steps = turn ? 12 : 1;
                var p = a;
                for (int j = 1; j <= steps; j++)
                {
                    float t = (float)j / steps;
                    var q = Vector2.Lerp(a, b, t);
                    if (turn) q += 4 * t * (1 - t) * (bend - gap) * normal;
                    c.Line(p.X, p.Y, q.X, q.Y, colour, pass == 0 ? 5 : 3, pass == 0 ? .8f : .65f);
                    p = q;
                }
                if (length < 20) continue;
                var tip = mid + direction * 4;
                for (int side = -1; side <= 1; side += 2)
                {
                    var wing = mid - direction * 3 + normal * (side * 5);
                    c.Line(wing.X, wing.Y, tip.X, tip.Y, colour, pass == 0 ? 5 : 2.5f);
                }
            }
        }

        // A stack offset is purely visual. Keep the frontmost centre and identify every covered head.
        foreach (int index in osuCanvasVisible)
        {
            var item = osuCanvasObjects[index];
            if (item.Spinner || item.Start + 700 <= osuCanvasLayerTime) continue;
            double shift = -item.Stack * OsuCanvasRadius / 10;
            var head = OsuCanvasScreen(item.X + shift, item.Y + shift);
            var point = new Vector2(head.X, head.Y);
            bool covered = false, joined = false;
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
                if (separation < radius + gap) covered = true;
            }
            if (!joined)
            {
                osuHeadMarkers.Add(new(index, point, 1, covered));
                float keep = Math.Max(10, radius * .7f);
                osuLabelObstacles.Add(new(point.X - keep, point.Y - keep, keep * 2, keep * 2));
            }
        }

        foreach (var marker in osuHeadMarkers)
        {
            var item = osuCanvasObjects[marker.Index];
            var p = marker.Point;
            if (marker.Covered || marker.Count > 1)
            {
                float size = Math.Clamp(radius * .5f, 12, 24);
                float w = c.MeasureText(item.NumberText, size, true) + 6;
                c.Fill(new(p.X - w / 2, p.Y - size * .7f, w, size * 1.4f), Panel, 4, .9f);
                c.Text(item.NumberText, p.X - w / 2 + 3, p.Y - size * .65f, size, Foreground, w, true);
            }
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
                Label(text, link.LabelAt, link.Normal, offset, link.Colour);
            }

        bool Returns(OsuLink first, OsuLink second) => first.To == second.From
            && Vector2.Distance(first.B, second.A) <= gap && Vector2.Distance(first.A, second.B) <= gap;

        bool Label(string text, Vector2 point, Vector2 normal, float offset, uint colour)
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
                    c.Line(start.X, start.Y, centre.X, centre.Y, colour, 1, .65f);
                }
                c.Fill(rect, Panel, 3, .94f);
                c.Text(text, rect.X + 5, rect.Y + 3, 11, Foreground, width - 10);
                osuLabelObstacles.Add(rect);
                return true;
            }
            return false;
        }
    }
}
