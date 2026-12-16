using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private readonly List<MapPoint> aspireStroke = [], aspireFruits = [];
    private readonly List<(MapPoint Head, MapPoint Tail)> aspireWalls = [];

    private void ClearAspireGesture()
    {
        aspireStroke.Clear();
        aspireFruits.Clear();
        aspireWalls.Clear();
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
        if (DodgeActive && tool == Tool.Fruit) FinishAspirePlacement(x, y);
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
        aspireWalls.Clear();
        if (DodgeActive) BuildDodgeRow(aspireStroke[0], point);
        else FillAspireShape();
    }

    private void BuildDodgeRow(MapPoint head, MapPoint tail)
    {
        if (head.TimeMs > tail.TimeMs) (head, tail) = (tail, head);
        if (tool == Tool.Slider && tail.TimeMs - head.TimeMs < 1)
            tail = tail with { TimeMs = Math.Min(EditableDurationMs, head.TimeMs + renderedTiming!.At(head.TimeMs).BeatLengthMs) };
        double gap = Gap / 2d;
        for (int sign = -1; sign <= 1; sign += 2)
        {
            double inner = head.X + sign * gap;
            double outer = sign < 0 ? 0 : 512;
            if (inner is < 0 or > 512) continue;
            double span = Math.Abs(outer - inner);
            int intervals = (int)Math.Round(span / Pitch, MidpointRounding.AwayFromZero);
            for (int i = 0; i <= intervals; i++)
            {
                if (i == 0 && tool == Tool.Slider)
                {
                    double end = tail.X + sign * gap;
                    if (end is >= 0 and <= 512 && tail.TimeMs - head.TimeMs >= 1)
                        aspireWalls.Add((new(head.TimeMs, inner), new(tail.TimeMs, end)));
                    continue;
                }
                double u = intervals == 0 ? 0 : (double)i / intervals;
                double bias = distribution switch { Distribution.Inner => -.55, Distribution.Outer => .55, _ => 0 };
                aspireFruits.Add(new(head.TimeMs, inner + sign * span * (u + bias * u * (1 - u))));
            }
        }
    }

    private void FinishAspirePlacement(float x, float y)
    {
        try
        {
            MoveAspirePlacement(x, y);
            if (fillOverflow) { StatusMessage = L.Get("aspire.limit"); return; }
            if (aspireFruits.Count + aspireWalls.Count == 0 || DodgeActive && tool == Tool.Slider && aspireWalls.Count == 0)
            { StatusMessage = L.Get("aspire.empty"); return; }
            drag = DragKind.None;
            var occupied = Document.Fruits.Select(f => (OsuBeatmapWriter.QuantizeTime(f.TimeMs),
                Math.Round(f.X, MidpointRounding.AwayFromZero))).ToHashSet();
            var fruits = aspireFruits.Where(p => occupied.Add((OsuBeatmapWriter.QuantizeTime(p.TimeMs),
                Math.Round(p.X, MidpointRounding.AwayFromZero)))).Select(p => new Fruit { TimeMs = p.TimeMs, X = p.X }).ToArray();
            if (fruits.Length + aspireWalls.Count == 0) return;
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
                if (aspireWalls.Count > 0) AddDodgeWalls();
            }))
            { nextFruitNewCombo = previousCombo; return; }
            Select(Guid.Empty);
            StatusMessage = L.Get("aspire.placed", fruits.Length, aspireWalls.Count);
        }
        finally { ClearAspireGesture(); }
    }

    private void AddDodgeWalls()
    {
        var walls = new List<CurveTrack>();
        foreach (var (head, tail) in aspireWalls)
        {
            var track = new CurveTrack
            {
                Kind = CurveKind.Linear, DropletMode = SliderDropletMode.Derandomize,
                BpmMultiplier = Document.EnableSliderBpmMultiplier ? Document.DefaultSliderBpmMultiplier : 1,
                Name = L.Get("editor.track.defaultName", Document.Tracks.Count + 1)
            };
            track.Nodes.Add(new() { TimeMs = head.TimeMs, X = head.X });
            track.Nodes.Add(new() { TimeMs = tail.TimeMs, X = tail.X });
            Document.DurationMs = Math.Max(Document.DurationMs, tail.TimeMs);
            Document.Tracks.Add(track);
            ApplyPlacementFlags(track.Id);
            walls.Add(track);
        }

        // Different tiny-droplet offsets can require different speeds, but a shared
        // exported head can carry only one inherited velocity.
        var result = editorWriteCache.Convert(Document, compensateTinyDroplets);
        if (!result.Success) throw new InvalidDataException(result.Diagnostics.First());
        double time = OsuBeatmapWriter.QuantizeTime(aspireWalls[0].Head.TimeMs);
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
        if (drag != DragKind.Aspire)
        {
            if (!DodgeActive || !FruitPlacementContains(mouseX, mouseY) || drag != DragKind.None || notesLocked
                || menu >= 0 || contextItems.Count > 0 || editField >= 0 || PointerOverCanvasBackgroundDim) return;
            var centre = AspirePoint(mouseX, mouseY);
            aspireFruits.Clear(); aspireWalls.Clear();
            BuildDodgeRow(centre, centre);
        }
        float radius = CatchSize.FruitRadius(Document.CircleSize) * CanvasObjectWidth / 512;
        if (DodgeActive)
        {
            var centre = drag == DragKind.Aspire
                ? aspireStroke[0].TimeMs <= aspireStroke[^1].TimeMs ? aspireStroke[0] : aspireStroke[^1]
                : AspirePoint(mouseX, mouseY);
            var p = Screen(centre);
            float half = Gap / 2f * PlayfieldScale;
            c.Line(Math.Max(Playfield.X, p.X - half), p.Y, Math.Min(Playfield.Right, p.X + half), p.Y, Gold, 2);
            c.Line(p.X, p.Y - 5, p.X, p.Y + 5, Gold, 2);
            foreach (var (head, tail) in aspireWalls)
            {
                var a = Screen(head); var b = Screen(tail);
                c.Line(a.X, a.Y, b.X, b.Y, Accent, Math.Max(2, radius * .8f), .55f);
                c.Circle(a.X, a.Y, radius, Accent, opacity: .65f);
                c.Circle(b.X, b.Y, radius, Accent, opacity: .65f);
            }
        }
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
