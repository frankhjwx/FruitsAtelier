using System.Numerics;
using System.Runtime.InteropServices;
using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private readonly List<MapPoint> aspireStroke = [], aspireFruits = [];
    private readonly List<Vector2> corridorPath = [];
    private Vector2[] corridorScreen = [];
    private readonly List<double> wallOffsets = [];

    private void ClearAspireGesture()
    {
        aspireStroke.Clear();
        aspireFruits.Clear();
        corridorPath.Clear();
        corridorScreen = [];
        wallOffsets.Clear();
        fillOverflow = false;
        if (drag == DragKind.Aspire) drag = DragKind.None;
    }

    private MapPoint AspirePoint(float x, float y)
    {
        if (DodgeActive) return MapAt(x, y, true);
        var point = Transform.ToMap(x, y);
        return new(Math.Clamp(point.TimeMs, 0, EditableDurationMs), Math.Clamp(point.X, 0, 512));
    }

    private void BeginAspirePlacement(float x, float y)
    {
        if (!FruitPlacementContains(x, y) || aspireImageTask is not null || LegacyDropletRefreshBusy) return;
        if (notesLocked) { StatusMessage = L.Get("assist.locked"); return; }
        ClearAspireGesture();
        drag = DragKind.Aspire;
        aspireStroke.Add(AspirePoint(x, y));
        if (DodgeActive)
        {
            BuildDodgeRow(aspireStroke[0]);
            CommitAspirePlacement();
        }
        else MoveAspirePlacement(x, y);
    }

    private void MoveAspirePlacement(float x, float y)
    {
        mouseX = x; mouseY = y;
        var point = AspirePoint(x, y);
        if (aspireBrush == AspireBrush.Draw)
        {
            var last = Screen(aspireStroke[^1]);
            if (Math.Abs(last.X - x) + Math.Abs(last.Y - y) < 2) return;
            if (aspireStroke.Count >= 2048)
            {
                for (int i = 1; i < 1024; i++) aspireStroke[i] = aspireStroke[i * 2];
                aspireStroke.RemoveRange(1024, 1024);
            }
            aspireStroke.Add(point);
        }
        else if (aspireStroke.Count == 1) aspireStroke.Add(point);
        else aspireStroke[1] = point;
        aspireFruits.Clear();
        FillAspireShape();
    }

    private void BuildDodgeRow(MapPoint head, CurveTrack? corridor = null)
    {
        aspireFruits.Clear();
        wallOffsets.Clear();
        corridorPath.Clear();
        double left = head.X, right = head.X;
        if (corridor is not null)
        {
            var start = Screen(head);
            corridorPath.Add(new(start.X, start.Y));
            for (int segment = 0; segment < corridor.Nodes.Count - 1; segment++)
            {
                int steps = CurveMath.SegmentKind(corridor, segment) == CurveKind.Linear ? 1 : 64;
                for (int i = 1; i <= steps; i++)
                {
                    var point = CurveMath.Evaluate(corridor, segment, (double)i / steps);
                    left = Math.Min(left, point.X);
                    right = Math.Max(right, point.X);
                    var screen = Screen(point);
                    corridorPath.Add(new(screen.X, screen.Y));
                }
            }
        }

        int first = tool == Tool.Slider ? 1 : 0;
        int pitch = Pitch;
        for (int sign = -1; sign <= 1; sign += 2)
        {
            double offset = sign * Gap / 2d;
            double inner = head.X + offset;
            double outer = sign < 0 ? 0 : 512;
            if (inner is < 0 or > 512) continue;
            if (tool == Tool.Slider && left + offset >= 0 && right + offset <= 512)
                wallOffsets.Add(offset);
            double span = Math.Abs(outer - inner);
            if (distribution == Distribution.Even)
            {
                int steps = (int)(span / pitch);
                for (int i = first; i <= steps; i++)
                    aspireFruits.Add(new(head.TimeMs, inner + sign * i * pitch));
                if (Math.Round(inner + sign * steps * pitch, MidpointRounding.AwayFromZero) != outer)
                    aspireFruits.Add(new(head.TimeMs, outer));
                continue;
            }
            int intervals = (int)Math.Round(span / pitch, MidpointRounding.AwayFromZero);
            double bias = distribution == Distribution.Inner ? -.55 : .55;
            for (int i = first; i <= intervals; i++)
            {
                double u = intervals == 0 ? 0 : (double)i / intervals;
                aspireFruits.Add(new(head.TimeMs, inner + sign * span * (u + bias * u * (1 - u))));
            }
        }
        if (corridor is not null && wallOffsets.Count == 0) aspireFruits.Clear();
    }

    private void FinishAspirePlacement(float x, float y)
    {
        MoveAspirePlacement(x, y);
        CommitAspirePlacement();
    }

    private void CommitAspirePlacement(CurveTrack? corridor = null)
    {
        try
        {
            if (corridor is not null) BuildDodgeRow(Point(corridor.Nodes[0]), corridor);
            if (fillOverflow) { StatusMessage = L.Get("aspire.limit"); return; }
            if (corridor is null ? aspireFruits.Count == 0 : wallOffsets.Count == 0)
            { StatusMessage = L.Get("aspire.empty"); return; }
            drag = DragKind.None;
            var occupied = Document.Fruits.Select(f => (OsuBeatmapWriter.QuantizeTime(f.TimeMs),
                Math.Round(f.X, MidpointRounding.AwayFromZero))).ToHashSet();
            var fruits = aspireFruits.Where(p => occupied.Add((OsuBeatmapWriter.QuantizeTime(p.TimeMs),
                Math.Round(p.X, MidpointRounding.AwayFromZero)))).Select(p => new Fruit { TimeMs = p.TimeMs, X = p.X }).ToArray();
            if (fruits.Length == 0 && corridor is null) return;
            bool previousCombo = nextFruitNewCombo;
            string label = L.Get(DodgeActive ? "aspire.dtb" : aspireBrush == AspireBrush.Draw ? "aspire.draw" : "aspire.image");
            if (!Edit(label, () =>
            {
                if (fruits.Length > 0)
                {
                    // ObjectFlags resolves IDs by scanning its document. Keep each
                    // lookup local even for a dense fill on an imported difficulty.
                    if (nextNormalBank != 0 || nextAdditionBank != 0 || nextSounds != 0 || nextFruitNewCombo)
                    {
                        var local = new MapDocument();
                        foreach (var fruit in fruits)
                        {
                            local.Fruits.Add(fruit);
                            ApplyPlacementFlags(fruit.Id, local);
                            local.Fruits.Clear();
                        }
                    }
                    Document.Fruits.AddRange(fruits);
                    Document.DurationMs = Math.Max(Document.DurationMs, fruits[^1].TimeMs);
                }
                if (corridor is not null) AddDodgeWalls(corridor);
            }))
            { nextFruitNewCombo = previousCombo; return; }
            Select(Guid.Empty);
            StatusMessage = L.Get("aspire.placed", fruits.Length, wallOffsets.Count);
        }
        finally { ClearAspireGesture(); }
    }

    private void AddDodgeWalls(CurveTrack corridor)
    {
        Document.DurationMs = Math.Max(Document.DurationMs, CurveMath.EndTimeMs(corridor));
        var walls = new List<CurveTrack>();
        foreach (double offset in wallOffsets)
        {
            var track = corridor.DeepClone();
            track.Id = Guid.NewGuid();
            track.DropletMode = SliderDropletMode.Derandomize;
            track.Name = L.Get("editor.track.defaultName", Document.Tracks.Count + 1);
            foreach (var node in track.Nodes)
            {
                node.Id = Guid.NewGuid();
                node.X += offset;
                if (node.OutgoingCurve is { } curve)
                    foreach (var control in curve.Controls) control.Id = Guid.NewGuid();
            }
            Document.Tracks.Add(track);
            ApplyPlacementFlags(track.Id);
            walls.Add(track);
        }

        // Different tiny-droplet offsets can require different speeds, but a shared
        // exported head can carry only one inherited velocity.
        var result = editorWriteCache.Convert(Document, compensateTinyDroplets);
        if (!result.Success) throw new InvalidDataException(result.Diagnostics.First());
        double time = OsuBeatmapWriter.QuantizeTime(corridor.Nodes[0].TimeMs);
        var simultaneous = result.Sliders.Where(s => OsuBeatmapWriter.QuantizeTime(s.StartTimeMs) == time).ToArray();
        double sv = simultaneous.Max(s => s.SliderVelocityMultiplier);
        if (simultaneous.Length > 1)
            foreach (var wall in walls)
                wall.SliderVelocityMultiplier = sv * Document.EffectiveSliderMultiplier / Document.SliderMultiplier;
        var output = OsuBeatmapWriter.Serialize(Document, compensateTinyDroplets, editorWriteCache);
        if (!output.ObjectSequenceMatches) throw new InvalidDataException(output.Diagnostics.FirstOrDefault() ?? L.Get("core.conversion.incomplete"));
        editorWriteCache.RememberMultiplier(Document, output, compensateTinyDroplets);
    }

    private void DrawAspirePlacement(ICanvas c)
    {
        float radius = CatchSize.FruitRadius(Document.CircleSize) * CanvasObjectWidth / 512;
        if (DodgeActive)
        {
            MapPoint centre;
            if (draftTrack != Guid.Empty && SelectedTrack is { } draft)
            {
                centre = Point(draft.Nodes[0]);
                if (!LegacyMode && !DrawingStroke && PlacementGhostPoint(corridor: true) is { } next)
                {
                    draft = draft.DeepClone();
                    if (AppendDraftAnchor(draft, next, StraightPointPlacement) is not null)
                        AssistPen(draft, StraightPointPlacement);
                }
                BuildDodgeRow(centre, draft);
            }
            else
            {
                if (!FruitPlacementContains(mouseX, mouseY) || drag != DragKind.None || notesLocked
                    || menu >= 0 || contextItems.Count > 0 || editField >= 0 || PointerOverCanvasBackgroundDim) return;
                centre = tool == Tool.Slider && PlacementGhostPoint(corridor: true) is { } start
                    ? start : AspirePoint(mouseX, mouseY);
                BuildDodgeRow(centre);
            }
            var p = Screen(centre);
            float half = Gap / 2f * PlayfieldScale;
            c.Line(Math.Max(Playfield.X, p.X - half), p.Y, Math.Min(Playfield.Right, p.X + half), p.Y, Gold, 2);
            c.Line(p.X, p.Y - 5, p.X, p.Y + 5, Gold, 2);
            // Native canvases cache geometry by path identity. Share one immutable path between the walls.
            if (!CollectionsMarshal.AsSpan(corridorPath).SequenceEqual(corridorScreen))
                corridorScreen = corridorPath.ToArray();
            if (corridorScreen.Length > 1 && (!showTargets || !LegacyMode && !DrawingStroke))
                c.Polyline(corridorScreen, 0, 0, 1, Gold, 1.5f, .8f);
            foreach (double offset in wallOffsets)
            {
                float dx = (float)offset * PlayfieldScale;
                if (corridorScreen.Length > 1)
                {
                    c.Polyline(corridorScreen, dx, 0, 1, Accent, Math.Max(2, radius * .8f), .55f);
                    var end = corridorScreen[^1];
                    c.Circle(end.X + dx, end.Y, radius, Accent, opacity: .65f);
                }
                c.Circle(p.X + dx, p.Y, radius, Accent, opacity: .65f);
            }
        }
        else if (drag != DragKind.Aspire) return;
        else if (aspireStroke.Count > 1)
        {
            var last = Screen(aspireStroke[^1]);
            if (aspireImage is not null)
            {
                var a = Screen(aspireStroke[0]);
                c.Stroke(new(Math.Min(a.X, last.X), Math.Min(a.Y, last.Y), Math.Abs(a.X - last.X), Math.Abs(a.Y - last.Y)), Gold);
            }
            else foreach (var p in aspireStroke)
            {
                var current = Screen(p);
                c.Line(last.X, last.Y, current.X, current.Y, Gold, 1.5f);
                last = current;
            }
        }
        foreach (var fruit in aspireFruits)
        {
            var p = Screen(fruit);
            c.Circle(p.X, p.Y, radius, Accent, opacity: DodgeActive ? .55f : .22f);
            c.Circle(p.X, p.Y, Math.Clamp(radius * .22f, 1.5f, 4), Foreground);
        }
    }
}
