using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    public bool DistanceSnapDialogVisible { get; private set; }
    private bool distanceSnapFlyout, dsSliderShift, dsSnapDragging, dsBaseDragging, dsBaseFocused;
    private Rect distanceSnapFlyoutBounds;
    private bool dsGridInitialized, dsGridSnap;
    private int dsGridSize = 4;
    internal (bool Enabled, int Size) EditorGridSettings => (gridSnap, gridSize);
    private bool dsShowValues, dsCollinear, dsShowGuides;
    private bool dsObjectSnap;
    private SliderDrawingOptions dsDrawing = DefaultDrawing;
    private int dsObjectEarlier, dsObjectLater;
    internal Rect FlowSnapToggleBounds { get; private set; }
    internal Rect ObjectSnapToggleBounds { get; private set; }
    internal Rect ObjectSnapEarlierPlusBounds { get; private set; }
    internal Rect ObjectSnapLaterPlusBounds { get; private set; }
    private List<double> dsDraft = [], dsRatioDraft = [], dsSpeedDraft = [];
    private bool dsSpeedMode;
    private int dsSliderDrag = -1, dsSnapDragStart;
    private double dsDragStart;
    private double dsBaseDraft, dsBaseDragStart;
    private double dsBaseOpeningValue;
    private bool dsBaseEdited, dsBaseDragEdited;
    private bool dsBaseSv;
    private string dsBaseError = "";
    private sealed record DistanceSnapApply(double Base, double[] Ratios, bool Collinear,
        bool ObjectSnap, int EarlierBeats, int LaterBeats, bool ShowGuides, bool SpeedMode, double[] Speeds,
        SliderDrawingOptions Drawing);
    private DistanceSnapApply? dsPendingApply;
    private string dsBaseText = "", dsBaseDragText = "", dsBaseOpeningText = "";
    private List<double> dsBaseDragPresets = [];
    private Rect dsDragBounds;
    private double[] dsDragLimits = [];
    private readonly List<Rect> dsPointers = [];
    private readonly List<(Rect Bounds, int Index)> dsBadges = [];
    internal IReadOnlyList<Rect> DistanceSnapPointerBounds => dsPointers;
    internal Rect DistanceSnapTrackBounds { get; private set; }
    internal Rect DistanceSnapDsModeBounds { get; private set; }
    internal Rect DistanceSnapSpeedModeBounds { get; private set; }
    internal Rect DistanceSnapBaseTrackBounds { get; private set; }
    internal Rect DistanceSnapBaseFieldBounds { get; private set; }
    internal Rect DistanceSnapSvUnitBounds { get; private set; }
    internal Rect DistanceSnapDpbUnitBounds { get; private set; }
    internal Rect DistanceSnapPreviewBounds { get; private set; }
    internal IReadOnlyList<MapPoint> DistanceSnapPreviewFruits => dsPreviewFruits;
    private readonly List<MapPoint> dsPreviewFruits = [];
    private double dsBpm, dsReferenceTime;
    private int dsSnap;
    private uint DsColor(int index) => MovementColour(index switch
    {
        0 => CatchMovementMode.Stand,
        1 => CatchMovementMode.Walk,
        2 => CatchMovementMode.Dash,
        _ => CatchMovementMode.HyperDash
    });
    internal Rect DistanceSnapSubdivisionBounds { get; private set; }
    private float dsDragX;
    internal Rect DistanceSnapDialogBounds => new((width - Math.Min(1040, width - 32)) / 2,
        (height - Math.Min(640, height - 32)) / 2, Math.Min(1040, width - 32), Math.Min(640, height - 32));

    private void DrawDistanceSnapFlyout(ICanvas c)
    {
        var button = assistButtons[5];
        float y = Math.Clamp(button.Y, plot.Y, Math.Max(plot.Y, assistPalette.Bottom - 34));
        var flyout = new Rect(button.X - 154, y, 154, 34);
        distanceSnapFlyoutBounds = flyout;
        var area = new Rect(flyout.X, y, flyout.Width + button.Width, Math.Max(34, button.Height));
        distanceSnapFlyout = button.Contains(mouseX, mouseY) && assistPalette.Contains(mouseX, mouseY)
            || distanceSnapFlyout && area.Contains(mouseX, mouseY);
        if (!distanceSnapFlyout) return;
        c.Fill(flyout, Surface, 4);
        Button(c, new(flyout.X, flyout.Y, 152, 32), L.Get("ds.configure"), OpenDistanceSnapDialog);
    }

    internal void OpenDistanceSnapDialog()
    {
        if (LibraryVisible || IsTestplaying || !PrepareFileOperation()) return;
        menu = -1; contextItems.Clear(); languageMenuOpen = false;
        dsRatioDraft = Document.DistanceSnapRatios.ToList();
        dsSpeedDraft = new[] { .5, 1d }.Concat(LibrarySettings.LazerDistanceCustomSpeeds).ToList();
        dsSpeedMode = UsesSpeedDistanceSnap;
        dsDraft = dsSpeedMode ? dsSpeedDraft : dsRatioDraft;
        dsCollinear = Document.DistanceSnapCollinear;
        dsDrawing = DrawingOptions;
        dsShowGuides = LibrarySettings.LazerDistanceGuidesVisible;
        (dsObjectSnap, dsObjectEarlier, dsObjectLater) = ObjectSnapSettings;
        dsBaseDraft = 100 * Document.EffectiveSliderMultiplier;
        dsBaseOpeningValue = dsBaseDraft;
        dsBaseEdited = false;
        dsBaseError = "";
        dsBaseText = dsBaseOpeningText = DistanceBaseText(dsBaseDraft);
        if (!dsGridInitialized) { dsGridSnap = gridSnap; dsGridSize = gridSize; dsGridInitialized = true; }
        dsSliderDrag = -1; dsSnapDragging = dsBaseDragging = dsBaseFocused = false;
        dsBpm = 60000 / TimingMap.At(Document, playhead).BeatLengthMs;
        dsSnap = dsSpeedMode ? 4 : divisor; dsReferenceTime = playhead; dsPreviewFruits.Clear();
        DistanceSnapDialogVisible = true;
        hits.Clear(); fields.Clear();
    }

    private void CloseDistanceSnapDialog()
    {
        if (dsPendingApply is not null)
        {
            dsPendingApply = null;
            sliderMultiplierVersion++;
            sliderMultiplierDraft = null;
            sliderMultiplierValidationSnapshot = null; sliderMultiplierValidationOwner = null;
        }
        DistanceSnapDialogVisible = false; dsSliderDrag = -1; dsSnapDragging = dsBaseDragging = dsBaseFocused = false;
        hits.Clear(); fields.Clear();
    }

    private void DistanceSnapKey(int key, bool ctrl, bool shift)
    {
        if (dsPendingApply is not null) { if (key == 27) CloseDistanceSnapDialog(); return; }
        if (dsBaseFocused)
        {
            if (key is 13 or 27) { dsBaseFocused = false; return; }
            string text = dsBaseText;
            if (InputKey("ds:base", ref text, key, ctrl, shift, 16, RequestPasteField)) SetDistanceBaseText(text);
            return;
        }
        if (key != 27) return;
        if (dsSliderDrag >= 0 || dsSnapDragging || dsBaseDragging) CancelDistanceSnapDrag();
        else CloseDistanceSnapDialog();
    }

    private void SetDistanceSnapSubdivision(float x)
    {
        var r = DistanceSnapSubdivisionBounds;
        int index = (int)MathF.Round(Math.Clamp((x - r.X - 7) / (r.Width - 38), 0, 1) * (SnapDivisors.Length - 1));
        dsSnap = SnapDivisors[index];
    }

    private static readonly (double Beats, string Text)[] FlowSliderLengths =
    [
        (0, "0"), (1d / 16, "1/16"), (1d / 12, "1/12"), (1d / 8, "1/8"), (1d / 6, "1/6"),
        (.25, "1/4"), (1d / 3, "1/3"), (.5, "1/2"), (2d / 3, "2/3"), (.75, "3/4"),
        (1, "1"), (1.5, "1.5"), (2, "2"), (3, "3"), (4, "4")
    ];

    private void DrawFlowSnapConfiguration(ICanvas c, Rect r)
    {
        bool enabled = dsDrawing.FlowSnap;
        c.Line(r.X, r.Y, r.Right, r.Y, Grid);
        FlowSnapToggleBounds = new(r.X, r.Y + 6, 182, 28);
        c.Text(L.Get("pencil.flow"), r.X, r.Y + 14, 12, Foreground, 130, true);
        var toggle = new Rect(r.X + 136, r.Y + 8, 46, 24);
        c.Fill(toggle, enabled ? Chrome(0x417D77, Accent) : Chrome(0x46515F, Grid), 12);
        c.Circle(toggle.X + (enabled ? 34 : 12), toggle.Y + 12, 9, 0xF0F3F6);
        hits.Add(new(FlowSnapToggleBounds, () => dsDrawing = dsDrawing with { FlowSnap = !enabled }, true));

        float second = r.X + (r.Width + 12) / 2;
        var hyper = new Rect(second + 136, toggle.Y, 46, 24);
        bool ignore = dsDrawing.IgnoreHyperJumps;
        c.Text(L.Get("pencil.ignoreHyper"), second, r.Y + 14, 11, enabled ? Foreground : Muted, 130);
        c.Fill(hyper, enabled && ignore ? Chrome(0x417D77, Accent) : Chrome(0x46515F, Grid), 12);
        c.Circle(hyper.X + (ignore ? 34 : 12), hyper.Y + 12, 9, enabled ? 0xF0F3F6u : Muted);
        hits.Add(new(new(second, r.Y + 6, 182, 28), () => dsDrawing = dsDrawing with { IgnoreHyperJumps = !ignore }, enabled));

        c.Text(L.Get("pencil.direction"), r.X, r.Y + 45, 11, enabled ? Foreground : Muted, 130);
        float buttonWidth = Math.Min(116, (r.Right - toggle.X - 8) / 3);
        void Direction(int index, string key, FlowDirection direction)
        {
            string label = L.Get(key);
            bool active = enabled && dsDrawing.Direction == direction;
            float padding = Math.Max(4, (buttonWidth - c.MeasureText(label, 12, active)) / 2);
            Button(c, new(toggle.X + index * (buttonWidth + 4), r.Y + 38, buttonWidth, 26), label,
                () => dsDrawing = dsDrawing with { Direction = direction }, active, enabled, textPadding: padding, textRightPadding: 4);
        }
        Direction(0, "pencil.in", FlowDirection.Incoming);
        Direction(1, "pencil.out", FlowDirection.Outgoing);
        Direction(2, "pencil.both", FlowDirection.Both);

        float stepWidth = Math.Min(buttonWidth, second - toggle.X - 8);
        Stepper(r.X, toggle.X, stepWidth, "pencil.strength", dsDrawing.Strength + "%",
            dsDrawing.Strength > 0, dsDrawing.Strength < 100,
            step => dsDrawing = dsDrawing with { Strength = Math.Clamp(dsDrawing.Strength + step * 5, 0, 100) });

        int index = Array.FindIndex(FlowSliderLengths, item => item.Beats >= dsDrawing.SkipSliderBeats);
        var length = FlowSliderLengths[index];
        string beats = length.Beats == 0 ? L.Get("inspector.off")
            : L.Get(length.Beats <= 1 ? "pencil.beat" : "ds.objectBeats", length.Text);
        float width = Math.Min(116, (r.Right - second) / 2);
        Stepper(second, Math.Min(second + 136, r.Right - width), width, "pencil.skipSlider", beats,
            index > 0, index < FlowSliderLengths.Length - 1,
            step => dsDrawing = dsDrawing with { SkipSliderBeats = FlowSliderLengths[index + step].Beats });

        void Stepper(float x, float start, float w, string key, string value, bool less, bool more, Action<int> adjust)
        {
            uint color = enabled ? Foreground : Muted;
            c.Text(L.Get(key), x, r.Y + 77, 11, color, start - x - 4);
            float size = w < 90 ? 20 : 24;
            Button(c, new(start, r.Y + 70, size, 26), "−", () => adjust(-1), enabled: enabled && less, textPadding: 6, textRightPadding: 2);
            float textWidth = c.MeasureText(value, 11);
            c.Text(value, start + (w - textWidth) / 2, r.Y + 77, 11, color, w - 2 * size + 2);
            Button(c, new(start + w - size, r.Y + 70, size, 26), "+", () => adjust(1), enabled: enabled && more, textPadding: 6, textRightPadding: 2);
        }
    }

    private void DrawDistanceSnapDialog(ICanvas c)
    {
        if (!DistanceSnapDialogVisible) return;
        hits.Clear(); fields.Clear(); dsPointers.Clear(); dsBadges.Clear();
        var r = DistanceSnapDialogBounds;
        c.Fill(new(0, 84, width, Math.Max(0, height - 84)), Background, opacity: .65f);
        c.Fill(r, Panel, 8); c.Stroke(r, Grid, radius: 8);
        bool compact = r.Height < 632;
        float split = r.X + r.Width * .62f;
        float header = r.Y + (compact ? 36 : 48);
        float footer = r.Bottom - (compact ? 48 : 56);
        float snapTop = footer - (compact ? 100 : 112);
        float collinearY = snapTop - (compact ? 36 : 44);
        float divider = r.Y + Math.Min(202, r.Height - 392);
        float leftWidth = split - r.X - 36;
        c.Text(L.Get("ds.title"), r.X + 20, r.Y + (compact ? 8 : 14), 16, Foreground, r.Width - 40, true);
        c.Line(r.X + 20, header, r.Right - 16, header, Grid);
        c.Line(split, header, split, footer, Grid);
        c.Line(r.X + 20, footer, r.Right - 16, footer, Grid);
        float baseY = header + (compact ? 8 : 12);
        DrawDistanceBase(c, new(r.X + 20, baseY, leftWidth, divider - baseY - (compact ? 6 : 12)));
        c.Line(r.X + 20, divider, split - 16, divider, Grid);
        var left = new Rect(r.X, divider + 34, split - r.X - 84, collinearY - divider - 34);
        string count = L.Get("ds.presets", dsDraft.Count, DistanceSnapPresetLimit);
        float countWidth = c.MeasureText(count, 11) + 2;
        c.Text(count, split - 16 - countWidth, divider + 12, 11, Muted, countWidth);
        float dsTabWidth = c.MeasureText(L.Get("ds.dsPresets"), 12, true) + 20;
        float speedTabWidth = c.MeasureText(L.Get("ds.speedPresets"), 12, true) + 20;
        float tabScale = Math.Min(1, (leftWidth - countWidth - 16) / (dsTabWidth + speedTabWidth));
        DistanceSnapDsModeBounds = new(r.X + 20, divider + 6, dsTabWidth * tabScale, 24);
        DistanceSnapSpeedModeBounds = new(DistanceSnapDsModeBounds.Right + 8, divider + 6, speedTabWidth * tabScale, 24);
        Button(c, DistanceSnapDsModeBounds, L.Get("ds.dsPresets"),
            () => SetDistanceSnapPresetMode(false), active: !dsSpeedMode, fontSize: Math.Max(10, 12 * tabScale));
        Button(c, DistanceSnapSpeedModeBounds, L.Get("ds.speedPresets"),
            () => SetDistanceSnapPresetMode(true), active: dsSpeedMode, fontSize: Math.Max(10, 12 * tabScale));
        DrawDistanceSnapReference(c, left);
        Button(c, new(split - 82, left.Y + 54, 72, 30), L.Get("ds.add"), () => AddDistanceSnapPreset(dsSpeedMode
                ? Enumerable.Range(1, 30).Select(index => index / 10d).First(speed => !dsDraft.Contains(speed)) : 0),
            enabled: dsDraft.Count < DistanceSnapPresetLimit);
        if (dsSpeedMode) c.Text(L.Get("ds.speedUnit"), split - 82, left.Y + 98, 10, Muted, 72);
        float badgeHeight = compact ? 24 : 28;
        float textX = r.X + 20, textY = collinearY - badgeHeight - (compact ? 6 : 10);
        bool narrowBadges = dsDraft.Count * (dsSpeedMode ? 56 : 70) > leftWidth;
        float badgeFont = narrowBadges ? 11 : 13;
        float padding = narrowBadges ? 4 : dsSpeedMode ? 8 : 10;
        foreach (var entry in dsDraft.Select((value, index) => (value, index)).OrderBy(entry => entry.value))
        {
            string label = DistanceSnapPresetText(entry.value);
            float gap = narrowBadges ? 4 : 6;
            float labelWidth = Math.Min(c.MeasureText(label, badgeFont, DistanceSnapPresetFixed(entry.index)) + 2 * padding,
                (leftWidth + gap) / dsDraft.Count - gap);
            uint color = DistanceSnapColor(entry.value);
            var badge = new Rect(textX, textY, labelWidth, badgeHeight);
            if (!DistanceSnapPresetFixed(entry.index)) dsBadges.Add((badge, entry.index));
            c.Fill(badge, Surface, 4);
            c.Stroke(badge, color, entry.index == dsSliderDrag ? 2 : 1, 4);
            c.Text(label, textX + padding, textY + (badgeHeight - badgeFont) / 2 - 2, badgeFont, Foreground, labelWidth - 2 * padding + 1, bold: DistanceSnapPresetFixed(entry.index));
            textX += labelWidth + gap;
        }
        float previewToolsY = header + (compact ? 4 : 8);
        float previewWidth = r.Right - split - 32;
        float resetWidth = Math.Min(64, previewWidth * .20f);
        float showWidth = Math.Min(88, previewWidth * .27f);
        float showX = r.Right - 20 - resetWidth - showWidth;
        c.Text(L.Get("ui.snap"), split + 16, previewToolsY + 8, 11, Muted, 36);
        DistanceSnapSubdivisionBounds = new(split + 52, previewToolsY, showX - split - 56, 29);
        var snapBounds = DistanceSnapSubdivisionBounds;
        float snapStart = snapBounds.X + 7, snapEnd = snapBounds.Right - 31;
        float snapX = snapStart + Array.IndexOf(SnapDivisors, dsSnap) / (float)(SnapDivisors.Length - 1) * (snapEnd - snapStart);
        c.Line(snapStart, snapBounds.Y + 15, snapEnd, snapBounds.Y + 15, Accent, 2);
        c.Circle(snapX, snapBounds.Y + 15, 6, Accent);
        c.Text(L.Get("ui.snapDivisor", dsSnap), snapBounds.Right - 28, snapBounds.Y + 9, 10, Foreground, 40);
        hits.Add(new(snapBounds, () =>
        {
            dsSnapDragStart = dsSnap; dsSnapDragging = true;
            SetDistanceSnapSubdivision(mouseX);
        }, true));
        Button(c, new(r.Right - 16 - resetWidth, previewToolsY, resetWidth, 29), L.Get("ds.reset"), dsPreviewFruits.Clear,
            fontSize: 11, textPadding: 6, textRightPadding: 2);
        Button(c, new(showX, previewToolsY, showWidth, 29), L.Get("ds.showValues"),
            () => dsShowValues = !dsShowValues, dsShowValues, fontSize: 11, textPadding: 6, textRightPadding: 2);
        float previewTop = previewToolsY + (compact ? 34 : 40);
        DistanceSnapPreviewBounds = new(split + 16, previewTop, previewWidth, snapTop - previewTop - 10);
        DrawDistanceSnapPreview(c);
        DrawObjectSnapConfiguration(c, new(split + 16, snapTop, previewWidth, footer - snapTop));
        c.Line(r.X + 20, collinearY, split - 16, collinearY, Grid);
        float toggleWidth = leftWidth;
        if (dsSpeedMode) toggleWidth = (toggleWidth - 12) / 2;
        var collinearRow = new Rect(r.X + 20, (collinearY + snapTop) / 2 - 16, toggleWidth, 32);
        c.Text(L.Get("ds.collinear"), collinearRow.X, collinearRow.Y + 8, 12, Foreground, 130, true);
        var collinearSwitch = new Rect(collinearRow.X + 136, collinearRow.Y + 4, 46, 24);
        c.Fill(collinearSwitch, dsCollinear ? Chrome(0x417D77, Accent) : Chrome(0x46515F, Grid), 12);
        c.Circle(collinearSwitch.X + (dsCollinear ? 34 : 12), collinearSwitch.Y + 12, 9, 0xF0F3F6);
        hits.Add(new(collinearRow, () => dsCollinear = !dsCollinear, true));
        if (dsSpeedMode)
        {
            var guidesRow = new Rect(collinearRow.Right + 12, collinearRow.Y, toggleWidth, 32);
            c.Text(L.Get("ds.showGuides"), guidesRow.X, guidesRow.Y + 8, 12, Foreground, 130, true);
            var guidesSwitch = new Rect(guidesRow.X + 136, guidesRow.Y + 4, 46, 24);
            c.Fill(guidesSwitch, dsShowGuides ? Chrome(0x417D77, Accent) : Chrome(0x46515F, Grid), 12);
            c.Circle(guidesSwitch.X + (dsShowGuides ? 34 : 12), guidesSwitch.Y + 12, 9, 0xF0F3F6);
            hits.Add(new(guidesRow, () => dsShowGuides = !dsShowGuides, true));
        }
        if (!IsOsuCanvas) DrawFlowSnapConfiguration(c, new(r.X + 20, snapTop, leftWidth, footer - snapTop));
        float actionY = (footer + r.Bottom) / 2 - 15;
        Button(c, new(r.Right - 196, actionY, 80, 30), L.Get("mac.cancel"), CloseDistanceSnapDialog);
        double? editedBase = DistanceBaseValue(dsBaseText);
        bool validBase = !dsBaseEdited || editedBase is not null;
        Button(c, new(r.Right - 108, actionY, 88, 30), L.Get("library.apply"), ApplyDistanceSnap,
            active: validBase && !SliderMultiplierValidationBusy, enabled: validBase && !SliderMultiplierValidationBusy);
        if (dsPendingApply is not null || dsBaseError.Length > 0)
        {
            float messageX = r.X + 40 + c.MeasureText(L.Get("ds.title"), 16, true);
            c.Text(dsPendingApply is not null ? L.Get("timing.sliderMultiplierChecking") : dsBaseError,
                messageX, r.Y + (compact ? 11 : 17), 11, dsPendingApply is not null ? Muted : Error, r.Right - messageX - 16);
        }
        if (dsPendingApply is not null)
        {
            hits.Clear(); fields.Clear();
            hits.Add(new(new(r.Right - 196, actionY, 80, 30), CloseDistanceSnapDialog, true));
        }
        if (collinearRow.Contains(mouseX, mouseY))
            DrawPaletteTooltip(c, L.Get("ds.collinearTip"), collinearSwitch, left: false, above: false);
        if (!IsOsuCanvas && FlowSnapToggleBounds.Contains(mouseX, mouseY))
            DrawPaletteTooltip(c, L.Get("pencil.flowTip"), FlowSnapToggleBounds, left: false, above: true);
        if (DistanceSnapDsModeBounds.Contains(mouseX, mouseY))
            DrawPaletteTooltip(c, L.Get("ds.dsPresetsTip"), DistanceSnapDsModeBounds, left: false, above: true, centered: true);
        else if (DistanceSnapSpeedModeBounds.Contains(mouseX, mouseY))
            DrawPaletteTooltip(c, L.Get("ds.speedPresetsTip"), DistanceSnapSpeedModeBounds, left: false, above: true, centered: true);
    }

    private double DistanceBaseMaximum() => SliderMultiplierEditing.Maximum * 100;
    private static double DistanceBaseMinimum => SliderMultiplierEditing.Minimum * 100;
    private string DistanceBaseText(double value)
        => (dsBaseSv ? value / 100 : value).ToString("0.##########", System.Globalization.CultureInfo.InvariantCulture);

    private void ToggleDistanceBaseUnit()
    {
        if (dsBaseEdited && DistanceBaseValue(dsBaseText) is null) return;
        dsBaseSv = !dsBaseSv;
        dsBaseText = DistanceBaseText(dsBaseDraft);
        dsBaseOpeningText = DistanceBaseText(dsBaseOpeningValue);
        dsBaseFocused = false;
    }

    private void ApplyDistanceSnap()
    {
        if (SliderMultiplierValidationBusy) return;
        double[] ratios = dsRatioDraft.SequenceEqual(Document.DistanceSnapRatios)
            ? dsRatioDraft.ToArray() : dsRatioDraft.Order().ToArray();
        var draft = new DistanceSnapApply(dsBaseDraft, ratios, dsCollinear,
            dsObjectSnap, dsObjectEarlier, dsObjectLater, dsShowGuides, dsSpeedMode,
            dsSpeedDraft.Skip(2).Where(speed => speed is not (.5 or 1)).Distinct().Order().ToArray(), dsDrawing);
        if (dsBaseEdited && DistanceBaseValue(dsBaseText) is null) return;
        if (dsBaseEdited && dsBaseDraft != Document.DistancePerBeat
            && dsBaseDraft / 100 != Document.EffectiveSliderMultiplier)
        {
            try
            {
                ChangeSliderMultiplier(dsBaseDraft / 100);
                sliderMultiplierDeadline = SliderMultiplierClock();
                dsPendingApply = draft;
                dsBaseFocused = false;
            }
            catch (ArgumentException ex) { dsBaseError = ex.Message; }
            return;
        }
        if (!dsBaseEdited && draft.Collinear == Document.DistanceSnapCollinear
            && draft.Ratios.SequenceEqual(Document.DistanceSnapRatios))
        {
            CommitObjectSnapPreferences(draft);
            CloseDistanceSnapDialog();
            return;
        }
        if (Edit(L.Get("ds.title"), () => CommitDistanceSnap(draft)))
        {
            CommitObjectSnapPreferences(draft);
            CloseDistanceSnapDialog();
        }
    }

    private void CommitObjectSnapPreferences(DistanceSnapApply draft)
    {
        if (!LibrarySettings.LazerDistanceCustomSpeeds.SequenceEqual(draft.Speeds.Distinct().Order()))
            LibrarySettings.LazerDistanceCustomSpeeds = draft.Speeds;
        LibrarySettings.LazerDistanceGuidesVisible = draft.ShowGuides;
        if (IsLazerEditing) LibrarySettings.LazerSpeedDistanceSnap = draft.SpeedMode;
        else LibrarySettings.MappingSpeedDistanceSnap = draft.SpeedMode;
        LibrarySettings.ObjectSnap = draft.ObjectSnap;
        LibrarySettings.ObjectSnapEarlierBeats = draft.EarlierBeats;
        LibrarySettings.ObjectSnapLaterBeats = draft.LaterBeats;
        objectSnapTarget = null;
        if (draft.Drawing != DrawingOptions) SetDrawingOptions(draft.Drawing);
        else RequestViewPreference?.Invoke();
    }

    private void DrawObjectSnapConfiguration(ICanvas c, Rect r)
    {
        bool available = IsOsuCanvas || !dsSpeedMode;
        c.Line(r.X, r.Y, r.Right, r.Y, Grid);
        ObjectSnapToggleBounds = new(r.X, r.Y + 6, r.Width, 28);
        c.Text(L.Get("ds.objectSnap"), r.X, r.Y + 14, 12, Foreground, r.Width - 54, true);
        var toggle = new Rect(r.Right - 46, r.Y + 8, 46, 24);
        c.Fill(toggle, available && dsObjectSnap ? Chrome(0x417D77, Accent) : Chrome(0x46515F, Grid), 12);
        c.Circle(toggle.X + (available && dsObjectSnap ? 34 : 12), toggle.Y + 12, 9, 0xF0F3F6);
        hits.Add(new(ObjectSnapToggleBounds, () => dsObjectSnap = !dsObjectSnap, available));
        if (IsOsuCanvas)
        {
            ObjectSnapEarlierPlusBounds = ObjectSnapLaterPlusBounds = default;
            if (ObjectSnapToggleBounds.Contains(mouseX, mouseY))
                DrawPaletteTooltip(c, L.Get("ds.osuObjectSnapTip"), toggle, left: true, above: true);
            return;
        }
        ObjectSnapEarlierPlusBounds = Row(r.Y + 38, "ds.objectEarlier", dsObjectEarlier,
            () => dsObjectEarlier = Math.Max(0, dsObjectEarlier - 1), () => dsObjectEarlier = Math.Min(LibrarySettings.MaximumObjectSnapBeats, dsObjectEarlier + 1));
        ObjectSnapLaterPlusBounds = Row(r.Y + 70, "ds.objectLater", dsObjectLater,
            () => dsObjectLater = Math.Max(0, dsObjectLater - 1), () => dsObjectLater = Math.Min(LibrarySettings.MaximumObjectSnapBeats, dsObjectLater + 1));
        if (available && ObjectSnapToggleBounds.Contains(mouseX, mouseY))
            DrawPaletteTooltip(c, L.Get("ds.objectSnapTip"), toggle, left: true, above: true);

        Rect Row(float y, string key, int value, Action decrease, Action increase)
        {
            c.Text(L.Get(key), r.X, y + 7, 11, available && dsObjectSnap ? Foreground : Muted, Math.Max(0, r.Width - 134));
            Button(c, new(r.Right - 130, y, 26, 26), "−", decrease, enabled: available && dsObjectSnap && value > 0);
            c.Text(L.Get("ds.objectBeats", value), r.Right - 98, y + 7, 11, Foreground, 66);
            var plus = new Rect(r.Right - 26, y, 26, 26);
            Button(c, plus, "+", increase, enabled: available && dsObjectSnap && value < LibrarySettings.MaximumObjectSnapBeats);
            return plus;
        }
    }

    private void CommitDistanceSnap(DistanceSnapApply draft)
    {
        Document.DistanceSnapCollinear = draft.Collinear;
        Document.DistanceSnapRatios.Clear();
        Document.DistanceSnapRatios.AddRange(draft.Ratios);
        if (dsBaseEdited && draft.Base != Document.DistancePerBeat)
        {
            Document.DistancePerBeatOverride = draft.Base;
            Document.OverrideSliderMultiplier = true;
            Document.SliderMultiplierOverride = draft.Base / 100 == Document.SliderMultiplier ? null : draft.Base / 100;
        }
    }

    private double? DistanceBaseValue(string text)
        => double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double value)
            && double.IsFinite(value) && value >= (dsBaseSv ? SliderMultiplierEditing.Minimum : DistanceBaseMinimum)
            && value <= (dsBaseSv ? SliderMultiplierEditing.Maximum : DistanceBaseMaximum()) ? dsBaseSv ? value * 100 : value : null;

    private void SetDistanceBaseText(string text)
    {
        dsBaseText = text;
        dsBaseError = "";
        dsBaseEdited = text != dsBaseOpeningText;
        if (!dsBaseEdited) SetDistanceBaseDraft(dsBaseOpeningValue);
        else if (DistanceBaseValue(text) is { } value) SetDistanceBaseDraft(value);
    }

    private void SetDistanceBaseDraft(double value)
    {
        if (value == dsBaseDraft) return;
        double scale = dsBaseDraft / value;
        for (int i = 0; i < dsRatioDraft.Count; i++) dsRatioDraft[i] *= scale;
        dsBaseDraft = value;
    }

    private void UpdateDistanceBase(float x)
    {
        var track = DistanceSnapBaseTrackBounds;
        double[] limits = DistanceSnapLimits(false);
        double position = Math.Clamp((x - track.X) / track.Width, 0, 1) * 4;
        int segment = Math.Min(3, (int)position);
        double ratio = limits[segment] + (limits[segment + 1] - limits[segment]) * (position - segment);
        double maximum = DistanceBaseMaximum();
        double value = Math.Clamp(ratio * dsBaseDraft, DistanceBaseMinimum, maximum);
        value = dsGridSnap ? Math.Clamp(Math.Round(value / dsGridSize, MidpointRounding.AwayFromZero) * dsGridSize,
                Math.Ceiling(DistanceBaseMinimum / dsGridSize) * dsGridSize, Math.Floor(maximum / dsGridSize) * dsGridSize)
            : Math.Round(value, MidpointRounding.AwayFromZero);
        dsBaseText = DistanceBaseText(value);
        dsBaseEdited = dsBaseText != dsBaseOpeningText;
        SetDistanceBaseDraft(dsBaseEdited ? value : dsBaseOpeningValue);
    }

    private void DrawDistanceBase(ICanvas c, Rect r)
    {
        c.Text(L.Get("ds.baseTitle"), r.X, r.Y, 12, Foreground, r.Width, true);
        float gap = (r.Height - 98) / 3;
        DistanceSnapBaseTrackBounds = new(r.X, r.Y + 16 + gap, r.Width, 24);
        var track = DistanceSnapBaseTrackBounds;
        double[] limits = DistanceSnapLimits(false);
        string[] names = ["movement.stand", "movement.walk", "movement.dash", "movement.hyperdash"];
        float segmentWidth = track.Width / 4;
        for (int i = 0; i < 4; i++)
        {
            float start = track.X + i * segmentWidth;
            c.Fill(new(start, track.Y + 3, segmentWidth - 2, 18), DsColor(i), 2);
            c.Text(L.Get(names[i]), start + 5, track.Y + 6, 10, Background, segmentWidth - 10, true);
        }
        float marker = track.X + DistanceSnapFraction(1, limits) * track.Width;
        c.Line(marker, track.Y - 4, marker, track.Bottom + 4, Foreground, 2);
        hits.Add(new(track, () =>
        {
            dsBaseFocused = false; dsBaseDragging = true;
            dsBaseDragStart = dsBaseDraft; dsBaseDragText = dsBaseText;
            dsBaseDragEdited = dsBaseEdited;
            dsBaseDragPresets = dsRatioDraft.ToList();
            UpdateDistanceBase(mouseX);
        }, true));
        float unitY = track.Bottom + gap;
        DistanceSnapSvUnitBounds = new(r.X, unitY, 48, 30);
        DistanceSnapDpbUnitBounds = new(r.X + 52, unitY, 48, 30);
        bool unitEnabled = !dsBaseEdited || DistanceBaseValue(dsBaseText) is not null;
        foreach (var unit in new[] { (DistanceSnapSvUnitBounds, true, "ui.sv"), (DistanceSnapDpbUnitBounds, false, "ui.dpb") })
        {
            c.Fill(unit.Item1, Surface, 4); c.Stroke(unit.Item1, Grid, radius: 4);
            Button(c, unit.Item1, L.Get(unit.Item3), () => { if (dsBaseSv != unit.Item2) ToggleDistanceBaseUnit(); },
                active: dsBaseSv == unit.Item2, enabled: unitEnabled, textPadding: 12);
        }
        DistanceSnapBaseFieldBounds = new(r.X + 104, unitY, 106, 30);
        var field = DistanceSnapBaseFieldBounds;
        c.Fill(field, Surface, 4);
        c.Stroke(field, DistanceBaseValue(dsBaseText) is null ? Error : dsBaseFocused ? Accent : Grid, radius: 4);
        DrawInputText(c, new(field.X + 9, field.Y + 5, field.Width - 18, 20), dsBaseText, 13, dsBaseFocused, "ds:base");
        hits.Add(new(field, () => { dsBaseFocused = true; FocusInput("ds:base", dsBaseText, mouseX); }, true));
        c.Text(dsBaseSv ? "" : L.Get("ui.pixelUnit"), field.Right + 8, field.Y + 8, 12, Muted, 26);
        c.Text(L.Get("ds.baseRange", Number(dsBaseSv ? SliderMultiplierEditing.Minimum : DistanceBaseMinimum),
            Number(dsBaseSv ? SliderMultiplierEditing.Maximum : DistanceBaseMaximum())), field.Right + 44, field.Y + 8,
            11, Muted, r.Right - field.Right - 48);
        var gridRow = new Rect(r.X, r.Bottom - 28, 182, 28);
        c.Text(L.Get("ui.gridSnap"), gridRow.X, gridRow.Y + 6, 12, Foreground, 130, true);
        var switchTrack = new Rect(r.X + 136, gridRow.Y + 2, 46, 24);
        c.Fill(switchTrack, dsGridSnap ? Chrome(0x417D77, Accent) : Chrome(0x46515F, Grid), 12);
        c.Circle(switchTrack.X + (dsGridSnap ? 34 : 12), switchTrack.Y + 12, 9, 0xF0F3F6);
        hits.Add(new(gridRow, () => dsGridSnap = !dsGridSnap, true));
        string level = L.Get("ui.gridLevel", L.Get("ui.grid" + dsGridSize));
        float levelWidth = c.MeasureText(level, 11);
        float choicesX = gridRow.Right + 16;
        if (r.Right - choicesX >= levelWidth + 200)
        {
            c.Text(level, choicesX, gridRow.Y + 7, 11, dsGridSnap ? Foreground : Muted, levelWidth + 2);
            choicesX += levelWidth + 10;
        }
        float choiceWidth = Math.Min(64, (r.Right - choicesX) / 4);
        for (int i = 0; i < 4; i++)
        {
            int size = 4 << i;
            Button(c, new(choicesX + i * choiceWidth, gridRow.Y, choiceWidth - 2, 28), L.Get("ui.pixelCount", size), () => dsGridSize = size,
                active: dsGridSnap && size == dsGridSize, enabled: dsGridSnap, fontSize: 11, textPadding: 6, textRightPadding: 3);
        }
    }

    private void AddDistanceSnapPreset(double ratio)
    {
        if (dsDraft.Count >= DistanceSnapPresetLimit) return;
        if (dsSpeedMode && (ratio <= 0 || ratio > 3 || dsDraft.Contains(ratio))) return;
        dsDraft.Add(ratio);
    }

    private void DrawDistanceSnapPreview(ICanvas c)
    {
        var r = DistanceSnapPreviewBounds;
        c.Fill(r, Background, 4);
        c.Clip(r);
        for (int i = 0; i <= 4 * dsSnap; i++)
        {
            int fraction = i % dsSnap, subdivision = dsSnap;
            if (fraction == 0) subdivision = 1;
            else
                for (int d = 2; d <= dsSnap; d++)
                    if (dsSnap % d == 0 && fraction % (dsSnap / d) == 0) { subdivision = d; break; }
            var style = GridStyle(new(0, fraction == 0, false, subdivision, i % (4 * dsSnap) == 0));
            float y = DistanceSnapPreviewY(i / (double)dsSnap);
            c.Line(r.X, y, r.Right, y, style.Color, style.Width, .5f);
        }
        MapPoint? candidate = r.Contains(mouseX, mouseY) && dsSliderDrag < 0 && !dsSnapDragging
            ? DistanceSnapPreviewCandidate(mouseX, mouseY) : null;
        float radius = Math.Clamp((float)(CatchSize.CatchWidth(Document.CircleSize) / 2 / 512 * (r.Width - 20)), 3, 12);
        var hyperdashStarts = DrawDistanceSnapPreviewConnections(c, candidate, out var labels);
        foreach (var fruit in dsPreviewFruits)
            c.Circle(DistanceSnapPreviewX(fruit.X), DistanceSnapPreviewY(fruit.TimeMs), radius, hyperdashStarts.Contains(fruit) ? HyperDashFruitColour : Accent);
        if (candidate is { } ghost)
        {
            c.Circle(DistanceSnapPreviewX(ghost.X), DistanceSnapPreviewY(ghost.TimeMs), radius,
                hyperdashStarts.Contains(ghost) ? HyperDashFruitColour : Foreground, false, 1.5f, .7f);
        }
        foreach (var label in labels)
        {
            c.Fill(label.Bounds, Chrome(0x000000, Background), 3, .7f);
            c.Stroke(label.Bounds, label.Border, 1, 3);
            c.Text(label.Text, label.Bounds.X + 6, label.Bounds.Y + 3, 11, label.Color);
        }
        c.Unclip();
    }

    private double PreviewTimeMs(double beat) => (dsSpeedMode ? dsReferenceTime : 0) + beat * 60000 / dsBpm;

    private HashSet<MapPoint> DrawDistanceSnapPreviewConnections(ICanvas c, MapPoint? candidate,
        out List<(Rect Bounds, string Text, uint Color, uint Border)> labels)
    {
        labels = [];
        var fruits = dsPreviewFruits.ToList();
        if (candidate is { } ghost && !fruits.Contains(ghost)) fruits.Add(ghost);
        var ordered = fruits.OrderBy(f => f.TimeMs).ToArray();
        var objects = ordered.Select((f, i) => new ConvertedCatchObject(Guid.Empty, i, CatchObjectKind.Fruit,
            PreviewTimeMs(f.TimeMs), f.X, f.X, f.X, 0)).ToArray();
        var states = HyperDashCalculator.Calculate(objects, Document.CircleSize);
        var hyperdashStarts = ordered.Where((_, i) => states[i].IsHyperDash).ToHashSet();
        var r = DistanceSnapPreviewBounds;
        for (int i = 0; i + 1 < ordered.Length; i++)
        {
            var from = ordered[i]; var to = ordered[i + 1];
            float x1 = DistanceSnapPreviewX(from.X), y1 = DistanceSnapPreviewY(from.TimeMs);
            float x2 = DistanceSnapPreviewX(to.X), y2 = DistanceSnapPreviewY(to.TimeMs);
            c.Line(x1, y1, x2, y2, dsSpeedMode && states[i].Movement is { } movement
                ? MovementColour(movement.Mode) : Muted, 1, .6f);
            if (!dsShowValues) continue;
            double? ratio = DistanceSnap.Ratio(from, to, DistanceSnapPreviewVelocity);
            string label = ratio is { } value ? L.Get(dsSpeedMode ? "ds.lazerSpeed" : "ds.previewRatio", value) : L.Get("ds.previewUndefined");
            float labelWidth = c.MeasureText(label, 11) + 12;
            float x = Math.Clamp((x1 + x2 - labelWidth) / 2, r.X + 2, r.Right - labelWidth - 2);
            float y = Math.Clamp((y1 + y2) / 2 - 10, r.Y + 2, r.Bottom - 22);
            var bounds = new Rect(x, y, labelWidth, 20);
            bool available = ratio is not { } actual || Math.Abs(actual) < .000001
                || dsDraft.Any(preset => Math.Abs(actual - preset) < .000001);
            labels.Add((bounds, label, available ? Foreground : 0xFF5555,
                dsSpeedMode && states[i].Movement is { } labelMovement ? MovementColour(labelMovement.Mode)
                    : ratio is { } borderRatio ? DistanceSnapColor(borderRatio) : Muted));
        }
        return hyperdashStarts;
    }

    private float DistanceSnapPreviewX(double x) => DistanceSnapPreviewBounds.X + 10 + (float)(x / 512) * (DistanceSnapPreviewBounds.Width - 20);
    private float DistanceSnapPreviewY(double beat) => DistanceSnapPreviewBounds.Bottom - 12 - (float)(beat / 4) * (DistanceSnapPreviewBounds.Height - 24);

    private MapPoint DistanceSnapPreviewCandidate(float x, float y)
    {
        var r = DistanceSnapPreviewBounds;
        double beat = Math.Clamp(Math.Floor((r.Bottom - 12 - y) / (r.Height - 24) * 4 * dsSnap + .5), 0, 4 * dsSnap) / dsSnap;
        double px = Math.Clamp((x - r.X - 10) / (r.Width - 20) * 512, 0, 512);
        var point = new MapPoint(beat, px);
        if (!IsOsuCanvas && dsDrawing.FlowSnap && !altHeld)
        {
            var references = dsPreviewFruits.OrderBy(p => p.TimeMs)
                .Select(p => new MapPoint(PreviewTimeMs(p.TimeMs), p.X))
                .Select(p => new DistanceSnap.Reference(Guid.Empty, p, p, 0, 0)).ToArray();
            double time = PreviewTimeMs(beat);
            HyperDashContext? movement = null;
            if (dsDrawing.IgnoreHyperJumps)
            {
                movement = HyperDashCalculator.CreateContext(Document.CircleSize);
                for (int i = 1; i < references.Length && references[i].Start.TimeMs < time; i++)
                {
                    var a = references[i - 1].End; var b = references[i].Start;
                    movement = HyperDashCalculator.Evaluate(a.TimeMs, a.X, b.TimeMs, b.X, movement.Value).NextContext;
                }
            }
            if (SliderDrawing.FlowX(time, references, dsDrawing.Direction, movement: movement, cursorX: px) is double target
                && target is >= 0 and <= 512 && Math.Abs(target - px) <= dsDrawing.SnapTolerance)
                return point with { X = target };
        }
        var previous = dsPreviewFruits.Where(f => f.TimeMs < beat).OrderByDescending(f => f.TimeMs).ThenBy(f => Math.Abs(f.X - px)).ToArray();
        // Preview time is measured in beats, so speed presets use milliseconds per beat as their reference velocity.
        DistanceSnap.Reference? reference = previous.Length == 0 ? null : new(Guid.Empty, previous[0], previous[0], DistanceSnapPreviewVelocity, 0);
        var next = dsCollinear ? dsPreviewFruits.Where(f => f.TimeMs > beat).OrderBy(f => f.TimeMs)
            .Cast<MapPoint?>().FirstOrDefault() : null;
        var nextReference = next is { } following ? new DistanceSnap.Reference(Guid.Empty, following, following, DistanceSnapPreviewVelocity, 0) : null;
        return DistanceSnap.SnapMultiple(point, reference, dsDraft, out _, nextReference);
    }

    private void DistanceSnapPointerDown(float x, float y, int button)
    {
        if (dsPendingApply is not null)
        {
            if (button == 0) foreach (var hit in hits)
                if (hit.Enabled && hit.Bounds.Contains(x, y)) { hit.Action(); break; }
            return;
        }
        if (dsSliderDrag >= 0 || dsSnapDragging || dsBaseDragging) return;
        if (!DistanceSnapBaseFieldBounds.Contains(x, y)) dsBaseFocused = false;
        if (button == 2)
        {
            for (int i = dsPointers.Count - 1; i >= 0; i--)
                if (!DistanceSnapPresetFixed(i) && dsPointers[i].Contains(x, y))
                {
                    dsDraft.RemoveAt(i); dsPointers.Clear(); dsBadges.Clear();
                    return;
                }
        }
        if (button == 2)
        {
            foreach (var badge in dsBadges)
                if (badge.Bounds.Contains(x, y))
                {
                    dsDraft.RemoveAt(badge.Index); dsPointers.Clear(); dsBadges.Clear();
                    return;
                }
        }
        if (DistanceSnapPreviewBounds.Contains(x, y))
        {
            if (button == 0)
            {
                var fruit = DistanceSnapPreviewCandidate(x, y);
                if (!dsPreviewFruits.Contains(fruit)) dsPreviewFruits.Add(fruit);
            }
            else if (button == 2)
            {
                int index = dsPreviewFruits.FindLastIndex(f => Math.Abs(DistanceSnapPreviewX(f.X) - x) <= 14 && Math.Abs(DistanceSnapPreviewY(f.TimeMs) - y) <= 14);
                if (index >= 0) dsPreviewFruits.RemoveAt(index);
            }
            return;
        }
        if (button == 0)
        {
            for (int i = hits.Count - 1; i >= 0; i--)
                if (hits[i].Bounds.Contains(x, y)) { if (hits[i].Enabled) hits[i].Action(); return; }
        }
    }

    private double[] DistanceSnapLimits(bool speedPresets = true)
    {
        if (dsSpeedMode && speedPresets) return LazerDistanceSnapLimits();
        double duration = 60000 / dsBpm / dsSnap;
        double unit = dsBaseDraft / dsSnap;
        double stand = CatchSize.CatchWidth(Document.CircleSize) / 2;
        // A fresh departure has the full catcher allowance; preceding movement is deliberately excluded.
        double dash = Math.Max(stand, (int)(dsReferenceTime + duration) - (int)dsReferenceTime - 1000f / 60f / 4
            + CatchSize.CatcherWidth(Document.CircleSize) / 2);
        double walk = Math.Min(dash, stand + duration * .5);
        // HDash has no finite threshold; extend the final band past Dash even when Dash exceeds the playfield width.
        double maximum = Math.Ceiling(Math.Max(512, dash + Math.Max(stand, dash - walk)));
        return [0, stand / unit, walk / unit, dash / unit, maximum / unit];
    }

    private void BeginDistanceSnapDrag(int row, Rect bounds)
    {
        dsSliderDrag = row; dsDragStart = dsDraft[row];
        dsDragBounds = bounds; dsDragLimits = DistanceSnapLimits();
        UpdateDistanceSnapSlider(mouseX, dsSliderShift);
    }

    private void UpdateDistanceSnapSlider(float x, bool shift)
    {
        dsDragX = x; dsSliderShift = shift;
        dsDraft[dsSliderDrag] = dsSpeedMode
            ? Math.Clamp(DistanceSnapRatioAt(x, dsDragBounds, dsDragLimits, shift), shift ? .01 : .1, 3)
            : DistanceSnapRatioAt(x, dsDragBounds, dsDragLimits, shift);
    }

    private static double DistanceSnapRatioAt(float x, Rect bounds, double[] limits, bool shift)
    {
        double position = Math.Clamp((x - bounds.X) / bounds.Width, 0, 1) * 4;
        int segment = Math.Min(3, (int)position);
        double ratio = limits[segment] + (limits[segment + 1] - limits[segment]) * (position - segment);
        return Math.Max(0, Math.Round(ratio, shift ? 2 : 1, MidpointRounding.AwayFromZero));
    }

    private void CancelDistanceSnapDrag()
    {
        if (dsSnapDragging) { dsSnap = dsSnapDragStart; dsSnapDragging = false; }
        if (dsBaseDragging)
        {
            dsBaseDraft = dsBaseDragStart; dsBaseText = dsBaseDragText;
            dsBaseEdited = dsBaseDragEdited;
            dsRatioDraft = dsBaseDragPresets;
            if (!dsSpeedMode) dsDraft = dsRatioDraft;
            dsBaseDragging = false;
        }
        if (dsSliderDrag < 0) return;
        dsDraft[dsSliderDrag] = dsDragStart;
        dsSliderDrag = -1;
    }

    private uint DistanceSnapColor(double ratio)
    {
        var limits = dsSliderDrag >= 0 ? dsDragLimits : DistanceSnapLimits();
        for (int i = 0; i < 3; i++)
            if (ratio <= limits[i + 1]) return DsColor(i);
        return DsColor(3);
    }

    private static float DistanceSnapFraction(double ratio, double[] limits)
    {
        for (int i = 0; i < 4; i++)
            if (ratio <= limits[i + 1] && limits[i + 1] > limits[i])
                return (float)((i + Math.Clamp((ratio - limits[i]) / (limits[i + 1] - limits[i]), 0, 1)) / 4);
        return 1;
    }

    private void DrawDistanceSnapReference(ICanvas c, Rect r)
    {
        double[] limits = dsSliderDrag >= 0 ? dsDragLimits : DistanceSnapLimits();
        string[] names = ["movement.stand", "movement.walk", "movement.dash", "movement.hyperdash"];
        float segment = (r.Width - 40) / 4;
        DistanceSnapTrackBounds = new(r.X + 20, r.Y + 37, r.Width - 40, 20);
        hits.Add(new(DistanceSnapTrackBounds,
            () => AddDistanceSnapPreset(DistanceSnapRatioAt(mouseX, DistanceSnapTrackBounds, DistanceSnapLimits(), dsSliderShift)),
            dsDraft.Count < DistanceSnapPresetLimit));
        var labels = new List<Rect>();
        for (int i = 0; i < dsDraft.Count; i++)
        {
            float pointer = r.X + 20 + DistanceSnapFraction(dsDraft[i], limits) * (r.Width - 40);
            uint color = i == dsSliderDrag ? Accent : Foreground;
            string value = DistanceSnapPresetText(dsDraft[i]);
            float labelWidth = c.MeasureText(value, 11, DistanceSnapPresetFixed(i));
            var label = new Rect(Math.Clamp(pointer - labelWidth / 2, r.X + 20, r.Right - 20 - labelWidth), r.Y + 22, labelWidth, 13);
            var candidates = new[] { label.X }.Concat(Enumerable.Range(0, (int)((r.Width - 40) / (labelWidth + 6)))
                .Select(column => r.X + 20 + column * (labelWidth + 6)));
            label = candidates.SelectMany(x => Enumerable.Range(0, 2).Select(row => new Rect(x, r.Y + 22 - row * 14, labelWidth, 13)))
                .FirstOrDefault(candidate => !labels.Any(other => candidate.X < other.Right + 6 && candidate.Right + 6 > other.X
                    && candidate.Y < other.Bottom && candidate.Bottom > other.Y), label);
            labels.Add(label);
            c.Text(value, label.X, label.Y, 11, color, bold: DistanceSnapPresetFixed(i));
            c.Line(pointer, r.Y + 41, pointer, r.Y + 51, color, 2);
            c.Line(pointer - 4, r.Y + 48, pointer, r.Y + 53, color, 2);
            c.Line(pointer + 4, r.Y + 48, pointer, r.Y + 53, color, 2);
            int row = i;
            var bounds = new Rect(pointer - 8, r.Y + 37, 16, 20);
            dsPointers.Add(bounds);
            hits.Add(new(bounds, () => BeginDistanceSnapDrag(row, DistanceSnapTrackBounds), !DistanceSnapPresetFixed(row)));
        }

        for (int i = 0; i < 4; i++)
        {
            float x = r.X + 20 + i * segment;
            c.Fill(new(x, r.Y + 56, segment - 2, 25), DsColor(i), 3);
            c.Text(L.Get(names[i]), x + 6, r.Y + 62, 11, Background, segment - 12, true);
            if (i < 3)
            {
                double maximum = 512 / (DistanceSnapPreviewVelocity / dsSnap);
                string mid = limits[i] >= maximum ? "—" : L.Get(dsSpeedMode ? "ds.lazerValue" : "assist.ratio", (limits[i] + Math.Min(maximum, limits[i + 1])) / 2);
                float center = x + segment / 2;
                c.Line(center, r.Y + 81, center, r.Y + 93, DsColor(i));
                c.Text(mid, center - c.MeasureText(mid, 11) / 2, r.Y + 98, 11, Foreground, segment);
            }
            if (i < 3)
            {
                string boundary = L.Get(dsSpeedMode ? "ds.lazerValue" : "assist.ratio", limits[i + 1]);
                float edge = x + segment - 1;
                c.Line(edge, r.Y + 81, edge, r.Y + 119, DsColor(i));
                c.Text(boundary, edge - c.MeasureText(boundary, 11) / 2, r.Y + 124, 11, Foreground, segment);
            }
        }
    }
}
