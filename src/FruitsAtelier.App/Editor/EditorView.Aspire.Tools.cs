using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private enum AspireBrush { None, Dodge, Draw, Image }
    private DtbSides corridorSides = DtbSides.Both;
    private bool aspireMode, fillSnapped, invertMask;
    private bool triangular = true;
    private AspireBrush aspireBrush;
    private DtbDistribution distribution;
    private int? customGap, customPitch;
    private int fillStep = 32;
    private const int MediumGrid = 16;
    private int Gap => customGap ?? (int)Math.Ceiling(CatchSize.CatchWidth(Document.CircleSize) / (2d * MediumGrid) + 1) * (2 * MediumGrid);
    private int Pitch => customPitch ?? Math.Max(1, (int)Math.Round(CatchSize.FruitDiameter(Document.CircleSize) / (double)MediumGrid)) * MediumGrid;
    private bool AspireEnabled => LibrarySettings.ExperimentalAspireMapping;
    internal bool AspireActive => AspireEnabled && aspireMode && !IsOsuCanvas && !TimingPageVisible && !HitsoundingPageVisible;
    internal bool DodgeActive => AspireActive && aspireBrush == AspireBrush.Dodge;
    private bool FillingShape => AspireActive && aspireBrush is AspireBrush.Draw or AspireBrush.Image;
    private bool GridActive => DodgeActive && gridTool != GridTool.None;
    private bool AspirePlacement => FillingShape || GridActive || DodgeActive && tool is Tool.Fruit or Tool.Slider;
    private (Rect Box, string Text)? aspireTooltip;

    private void ResetAspireTools()
    {
        aspireMode = false;
        aspireTooltip = null;
        emptyGridSelection = Guid.Empty;
        ClearAspireBrush();
        customBpmTarget = null;
        customDefaultBpm = false;
        BpmMultiplierBounds = default;
    }

    private void ClearAspireBrush()
    {
        ClearAspireGesture();
        gridTool = GridTool.None;
        gridTarget = focusedCut = Guid.Empty;
        dtbDocument = null;
        cutSource = [];
        gridFlyoutOpen = false;
        aspireBrush = AspireBrush.None;
        aspireImage = null;
        aspireImageTask = null;
        invertMask = false;
        sliderModeFlyoutOpen = false;
    }

    private void ChooseAspireBrush(AspireBrush brush)
    {
        bool toggleOff = aspireBrush == brush;
        ClearAspireBrush();
        ChangeTool(brush == AspireBrush.Dodge && !toggleOff ? Tool.Fruit : Tool.Select);
        Select(Guid.Empty);
        if (toggleOff) return;
        aspireBrush = brush;
        StatusMessage = L.Get(brush == AspireBrush.Dodge ? "aspire.rowHint" : "aspire.drawHint");
    }

    private void DrawAspireTools(ICanvas c, float y)
    {
        aspireTooltip = null;
        float x = leftPanel.Right + 6;
        bool idle = draftTrack == Guid.Empty && draftBanana == Guid.Empty && !LegacyDropletRefreshBusy;
        var mode = new Rect(x, y, 96, 25);
        Tile(mode, "aspire.mode", "aspire.hint", AspireActive, () =>
        {
            aspireMode = !aspireMode;
            ClearAspireBrush();
            StatusMessage = "";
        }, 29);
        uint star = AspireActive ? Accent : Gold;
        Diamond(c, x + 15, y + 12, 6, star);
        c.Line(x + 15, y + 3, x + 15, y + 21, star, 1.3f);
        if (!AspireActive)
        {
            DrawSampleBankSelectors(c, y + 30);
            return;
        }

        SamplesetBounds = AdditionsBounds = default;
        y += 29;
        Tile(new(x, y, 96, 26), "aspire.dtb", "aspire.dtbHint", DodgeActive,
            () => ChooseAspireBrush(AspireBrush.Dodge), 34);
        for (int i = 0; i < 4; i++) c.Circle(x + 7 + i * 5 + (i >= 2 ? 5 : 0), y + 11, 2, DodgeActive ? Accent : Muted);
        c.Line(x + 14, y + 17, x + 20, y + 17, Gold, 2);
        y += 30;
        bool draw = aspireBrush == AspireBrush.Draw, image = aspireBrush == AspireBrush.Image;
        Tile(new(x, y, 46, 39), "", "aspire.drawHint", draw, () => ChooseAspireBrush(AspireBrush.Draw));
        Tile(new(x + 50, y, 46, 39), "", "aspire.imageHint", image, ChooseAspireImage,
            enabled: RequestMediaFile is not null && DecodePaletteImage is not null && aspireImageTask is null);
        uint pen = draw ? Accent : Foreground, frame = image ? Accent : Foreground;
        c.Circle(x + 20, y + 14, 7, pen, false, 1.3f);
        c.Line(x + 22, y + 14, x + 32, y + 4, pen, 3);
        c.Circle(x + 18, y + 12, 1.3f, pen);
        c.Circle(x + 20, y + 17, 1.3f, pen);
        c.Stroke(new(x + 63, y + 6, 20, 15), frame, 1.4f, 2);
        c.Circle(x + 78, y + 10, 2, Gold);
        c.Line(x + 64, y + 19, x + 70, y + 12, frame, 1.5f);
        c.Line(x + 70, y + 12, x + 76, y + 20, frame, 1.5f);
        Centre(L.Get("aspire.draw"), x + 23, y + 22, pen);
        Centre(aspireImageTask is null ? L.Get("aspire.image") : "…", x + 73, y + 22, frame);
        y += 44;
        if (DodgeActive)
        {
            Tile(new(x, y, 96, 25), distribution switch
            {
                DtbDistribution.Inner => "aspire.inner", DtbDistribution.Outer => "aspire.outer", _ => "aspire.even"
            }, "aspire.distribution", false, () => distribution = (DtbDistribution)(((int)distribution + 1) % 3), 24);
            for (int i = 0; i < 3; i++)
                c.Circle(x + 6 + (i == 1 ? distribution switch { DtbDistribution.Inner => 3, DtbDistribution.Outer => 7, _ => 5 } : i * 5), y + 12, 1.4f, Accent);
            Stepper(y + 29, "aspire.gap", Gap, 4, 480, v => customGap = v);
            Stepper(y + 58, "aspire.pitch", Pitch, 8, 192, v => customPitch = v);
        }
        else
        {
            Tile(new(x, y, 96, 25), triangular ? "aspire.triangles" : "aspire.grid", "aspire.pattern", false,
                () => triangular = !triangular, 28);
            for (int row = 0; row < 3; row++)
            for (int col = 0; col < 3; col++)
                c.Circle(x + 7 + col * 5 + (triangular && row == 1 ? 2.5f : 0), y + 7 + row * 5, 1.4f, Accent);
            Stepper(y + 29, "aspire.pitch", fillStep, 8, 128, v => fillStep = v);
            Tile(new(x, y + 58, image ? 46 : 96, 25), fillSnapped ? "aspire.snap" : "aspire.free", "aspire.snapHint",
                fillSnapped, () =>
                {
                    fillSnapped = !fillSnapped;
                    StatusMessage = fillSnapped ? L.Get("aspire.snapActive", divisor, gridSize) : L.Get("aspire.freeActive", fillStep);
                }, 6);
            if (image) Tile(new(x + 50, y + 58, 46, 25), "aspire.invert", "aspire.invert", invertMask, () => invertMask = !invertMask, 6);
        }

        void Centre(string text, float cx, float top, uint colour)
            => c.Text(text, cx - c.MeasureText(text, 10, true) / 2, top, 10, colour, 56, true);

        void Tile(Rect box, string key, string hint, bool active, Action click, float inset = 9, bool enabled = true)
        {
            c.Fill(box, Panel, 4);
            c.Stroke(box, Grid, radius: 4);
            Button(c, box, key.Length == 0 ? "" : L.Get(key), click, active, idle && enabled, 11, textPadding: inset);
            if (box.Contains(mouseX, mouseY)) aspireTooltip = (box, L.Get(hint));
        }

        void Stepper(float top, string key, int value, int min, int max, Action<int> set)
        {
            var box = new Rect(x, top, 96, 25);
            c.Fill(box, Panel, 4);
            c.Stroke(box, Grid, radius: 4);
            var input = new Rect(x + 20, top, 56, 25);
            int index = fields.Count;
            if (editField == index)
            {
                c.Stroke(input, fieldError.Length > 0 ? Error : Accent, radius: 3);
                DrawInputText(c, new(input.X + 4, top + 4, 48, 18), editBuffer, 12, true, "numeric:" + index);
            }
            else Centre(L.Get(key, value), x + 48, top + 5, Foreground);
            fields.Add(new(input, L.Get(key, value), value, v =>
            {
                if (v < min || v > max || v != Math.Truncate(v))
                    throw new ArgumentException(L.Get("aspire.range", min, max));
                set((int)v);
            }, false, Preference: true));
            Button(c, new(x, top, 20, 25), "−", () => set(Math.Max(min, value - (shiftHeld ? 1 : 8))),
                enabled: idle && value > min, textPadding: 5, textRightPadding: 1);
            Button(c, new(x + 76, top, 20, 25), "+", () => set(Math.Min(max, value + (shiftHeld ? 1 : 8))),
                enabled: idle && value < max, textPadding: 5, textRightPadding: 1);
            if (box.Contains(mouseX, mouseY)) aspireTooltip = (box, key == "aspire.gap"
                ? L.Get("aspire.gapHint", CatchSize.CatchWidth(Document.CircleSize)) : L.Get("aspire.pitchHint"));
        }
    }

    private void DrawAspireTooltip(ICanvas c)
    {
        if (aspireTooltip is { } hint && !WantsCapture && editField < 0 && menu < 0 && contextItems.Count == 0)
            DrawPaletteTooltip(c, hint.Text, hint.Box, false, false);
    }

    private static readonly System.Numerics.Vector2[] CorridorIconPath =
        [new(0, 0), new(3, -4), new(4, -8.5f), new(3, -13), new(0, -17)];

    private void DrawDodgeTool(ICanvas c, Rect box, bool walls, bool active)
    {
        float size = box.Width, u = size / 48;
        uint colour = active ? Accent : Muted;
        var tile = new Rect(box.X + u, box.Y + u, size - 2 * u, size - 2 * u);
        c.Fill(tile, active ? SelectedSurface : Panel, size / 8);
        c.Stroke(tile, active ? Accent : Grid, radius: size / 8);
        float y = box.Y + (walls ? 28 : 20) * u;
        for (int i = 0; i < 4; i++)
        {
            float x = box.X + (7 + 7 * i + (i >= 2 ? 13 : 0)) * u;
            if (walls && i is 1 or 2)
            {
                c.Polyline(CorridorIconPath, x, y, u, colour, 4 * u, 1);
                c.Circle(x, y - 17 * u, 3 * u, Foreground);
            }
            c.Circle(x, y, 3 * u, colour);
        }
        c.Line(box.X + 20 * u, y + 3 * u, box.X + 28 * u, y + 3 * u, Gold, 1.5f * u);
        string label = L.Get(walls ? "aspire.walls" : "aspire.row");
        float font = Math.Min(11, size * .20f);
        c.Text(label, box.X + (size - c.MeasureText(label, font, true)) / 2, box.Y + size * .72f, font, colour, size, true);
    }
}
