using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private FreehandOptions draftFreehand = new();
    private int drawingControl = -1;
    private readonly Rect[] drawingRanges = new Rect[2];
    private readonly List<MapPoint> trialPoints = [];
    private bool trialSimplified;
    private double trialLastMove;
    private bool WaitingForTrialHold => drawingControl == 2 && draftFreehand.Hold && !trialSimplified;
    internal Rect DrawingPreviewBounds { get; private set; }
    internal Rect DrawingFlyoutBounds { get; private set; }

    private void DrawDrawingFlyout(ICanvas c, Rect slider)
    {
        float height = DodgeActive ? 136 : 102;
        var area = new Rect(slider.Right, Math.Min(slider.Y, plot.Bottom - height), DodgeActive ? 346 : 172, height);
        if (DodgeActive && toolButtons[3].Y == slider.Y)
            area = area with { X = slider.X, Y = slider.Y - height };
        DrawingFlyoutBounds = area;
        sliderModeFlyoutOpen = drag == DragKind.None && menu < 0 && contextItems.Count == 0
            && (slider.Contains(mouseX, mouseY) || sliderModeFlyoutOpen && area.Contains(mouseX, mouseY));
        if (!sliderModeFlyoutOpen) return;
        c.Fill(area, Surface, 5);
        c.Stroke(area, Grid, radius: 5);
        float x = area.X + 1, y = area.Y + 1;
        bool idle = draftTrack == Guid.Empty && draftBanana == Guid.Empty;
        void Mode(int row, string label, bool active, Action change)
        {
            Button(c, new(x, y + row * 34, 170, 32), L.Get(label), () =>
            {
                change();
                if (FreehandPlacement || DodgeActive) { Select(Guid.Empty); ChangeTool(Tool.Slider); }
                sliderModeFlyoutOpen = false;
            }, active, idle);
        }
        Mode(0, "ui.osuLegacyMode", LegacyMode, () => SetSliderEditingMode(SliderEditingMode.OsuLegacy));
        Mode(1, "ui.penToolMode", !LegacyMode && !FreehandPlacement, () => SetSliderEditingMode(SliderEditingMode.PenTool));
        Mode(2, "pencil.free", FreehandPlacement, SetFreehandPlacement);
        if (!DodgeActive) return;
        c.Line(x + 171, y + 5, x + 171, area.Bottom - 5, Grid);
        c.Text(L.Get("aspire.walls"), x + 9, y + 110, 12, Accent, 148, true);
        for (int i = 0; i < 4; i++)
        {
            var side = (DtbSides)i;
            Button(c, new(x + 174, y + i * 34, 170, 32), SidesLabel(side), () =>
            {
                corridorSides = side;
                ChangeTool(Tool.Slider);
                sliderModeFlyoutOpen = false;
            }, corridorSides == side, idle, 11);
        }
    }

    private void DrawFreehandSettings(ICanvas c, Rect r)
    {
        float column = Math.Min(400, r.Width * .55f);
        c.Text(L.Get("pencil.free"), r.X, r.Y, SettingsSectionSize, Foreground, column, true);
        Range(0, "pencil.steady", draftFreehand.Stabilization);
        Range(1, "pencil.smooth", draftFreehand.Smoothing);
        SettingsButton(c, new(r.X, r.Y + 130, column, SettingsControlHeight), L.Get("pencil.hold"),
            () => draftFreehand = draftFreehand with { Hold = !draftFreehand.Hold }, draftFreehand.Hold);

        float right = r.X + column + 24;
        c.Text(L.Get("pencil.try"), right, r.Y + 3, SettingsHintSize, Muted, r.Right - right);
        DrawingPreviewBounds = new(right, r.Y + 32, r.Right - right, r.Height - 32);
        if (DrawingPreviewBounds.Y < workspaceScrollBounds.Bottom)
        {
            DrawDrawingTrial(c, draftFreehand);
            hits.Add(new(DrawingPreviewBounds, () =>
            {
                trialPoints.Clear();
                drawingControl = 2;
                DrawingPointerMove(mouseX, mouseY);
            }, true));
        }

        void Range(int index, string key, int value)
        {
            float cy = r.Y + 50 + index * 44;
            c.Text(L.Get(key), r.X, cy - 8, SettingsTextSize, Foreground, column * .4f);
            var range = new Rect(r.X + column * .42f, cy - 16, column * .58f - 52, 32);
            drawingRanges[index] = range;
            float knob = range.X + range.Width * value / 100;
            c.Line(range.X, cy, range.Right, cy, Grid, 4);
            c.Line(range.X, cy, knob, cy, Accent, 4);
            c.Circle(knob, cy, 5, Accent);
            c.Text(value + "%", range.Right + 10, cy - 8, SettingsTextSize, Foreground);
            hits.Add(new(range, () => { drawingControl = index; DrawingPointerMove(mouseX, mouseY); }, true));
        }
    }

    private void DrawDrawingTrial(ICanvas c, FreehandOptions o)
    {
        var r = DrawingPreviewBounds;
        c.Fill(r, Background, 5);
        c.Clip(r);
        for (int i = 1; i < 12; i++)
            c.Line(r.X, r.Y + i * r.Height / 12, r.Right, r.Y + i * r.Height / 12, Grid, opacity: .65f);
        (float X, float Y) At(MapPoint p) => (r.X + (float)p.X / 512 * r.Width, r.Bottom - (float)p.TimeMs / 1000 * r.Height);
        void Segment(MapPoint a, MapPoint b, uint colour, float weight)
        {
            var p = At(a); var q = At(b);
            c.Line(p.X, p.Y, q.X, q.Y, colour, weight);
        }
        bool custom = trialPoints.Count > 1;
        MapPoint start = custom ? trialPoints[0] : new(250, 168), end = custom ? trialPoints[^1] : new(750, 310);
        var trial = new CurveTrack();
        trial.Nodes.Add(new() { X = start.X, TimeMs = start.TimeMs });
        trial.Nodes.Add(new() { X = end.X, TimeMs = end.TimeMs });
        for (int i = 1; i < trialPoints.Count; i++) Segment(trialPoints[i - 1], trialPoints[i], Muted, 1);
        if (WaitingForTrialHold && TestplayRealtime - trialLastMove >= 300) trialSimplified = true;
        var offsets = custom ? SliderDrawing.Stroke(trialPoints, o, o.Hold && trialSimplified) : null;
        SliderDrawing.Apply(trial, DefaultDrawing, offsets, default, smoothing: o.Smoothing);
        var last = start;
        for (int i = 1; i <= 64; i++)
        {
            double t = start.TimeMs + (end.TimeMs - start.TimeMs) * i / 64;
            var p = new MapPoint(t, CurveMath.PositionAtTime(trial, t));
            Segment(last, p, Accent, 2.5f);
            last = p;
            if (i % 16 == 0) c.Circle(At(p).X, At(p).Y, i == 64 ? 6 : 3, Foreground);
        }
        c.Circle(At(start).X, At(start).Y, 6, Foreground);
        c.Unclip();
    }

    private void DrawingPointerMove(float x, float y)
    {
        var o = draftFreehand;
        if (drawingControl == 2)
        {
            var r = DrawingPreviewBounds;
            var point = new MapPoint(Math.Clamp((r.Bottom - y) / r.Height, .01f, .99f) * 1000,
                Math.Clamp((x - r.X) / r.Width, 0, 1) * 512);
            if (trialPoints.Count == 0 || point.TimeMs - trialPoints[^1].TimeMs > .2 + o.Stabilization * .07)
            {
                trialSimplified = false;
                trialLastMove = TestplayRealtime;
                trialPoints.Add(point);
            }
            else if (o.Hold && TestplayRealtime - trialLastMove >= 300) trialSimplified = true;
            return;
        }
        var range = drawingRanges[drawingControl];
        int value = (int)Math.Round(100 * Math.Clamp((x - range.X) / range.Width, 0, 1));
        draftFreehand = drawingControl switch
        {
            0 => o with { Stabilization = value },
            _ => o with { Smoothing = value }
        };
    }
}
