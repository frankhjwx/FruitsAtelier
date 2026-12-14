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

    private void DrawFlowSnapConfiguration(ICanvas c, Rect row)
    {
        float labelWidth = Math.Clamp(row.Width - 500, 90, 136);
        var toggle = new Rect(row.X + labelWidth, row.Y + 2, 46, 24);
        FlowSnapToggleBounds = new(row.X, row.Y, labelWidth + 46, row.Height);
        c.Text(L.Get("pencil.flow"), row.X, row.Y + 7, 12, Foreground, labelWidth - 4, true);
        c.Fill(toggle, dsDrawing.FlowSnap ? Chrome(0x417D77, Accent) : Chrome(0x46515F, Grid), 12);
        c.Circle(toggle.X + (dsDrawing.FlowSnap ? 34 : 12), toggle.Y + 12, 9, 0xF0F3F6);
        hits.Add(new(FlowSnapToggleBounds, () => dsDrawing = dsDrawing with { FlowSnap = !dsDrawing.FlowSnap }, true));

        float start = toggle.Right + 10;
        float buttonWidth = (row.Right - 200 - start) / 3;
        void Direction(int index, string key, FlowDirection direction)
        {
            string label = L.Get(key);
            float size = Math.Clamp(12 * (buttonWidth - 14) / Math.Max(1, c.MeasureText(label, 12, true)), 10, 12);
            Button(c, new(start + index * buttonWidth, row.Y, buttonWidth - 4, row.Height), label,
                () => dsDrawing = dsDrawing with { Direction = direction },
                dsDrawing.FlowSnap && dsDrawing.Direction == direction, dsDrawing.FlowSnap, size, textPadding: 5);
        }
        Direction(0, "pencil.in", FlowDirection.Incoming);
        Direction(1, "pencil.out", FlowDirection.Outgoing);
        Direction(2, "pencil.both", FlowDirection.Both);
        c.Text(L.Get("pencil.strength"), row.Right - 190, row.Y + 8, 11, dsDrawing.FlowSnap ? Foreground : Muted, 90);
        Button(c, new(row.Right - 98, row.Y + 1, 26, 26), "−",
            () => dsDrawing = dsDrawing with { Strength = Math.Max(0, dsDrawing.Strength - 5) },
            enabled: dsDrawing.FlowSnap && dsDrawing.Strength > 0);
        c.Text(dsDrawing.Strength + "%", row.Right - 65, row.Y + 8, 11, dsDrawing.FlowSnap ? Foreground : Muted, 39);
        Button(c, new(row.Right - 26, row.Y + 1, 26, 26), "+",
            () => dsDrawing = dsDrawing with { Strength = Math.Min(100, dsDrawing.Strength + 5) },
            enabled: dsDrawing.FlowSnap && dsDrawing.Strength < 100);
    }

    private void DrawDistanceSnapDialog(ICanvas c)
    {
        if (!DistanceSnapDialogVisible) return;
        hits.Clear(); fields.Clear(); dsPointers.Clear(); dsBadges.Clear();
        var r = DistanceSnapDialogBounds;
        c.Fill(new(0, 84, width, Math.Max(0, height - 84)), Background, opacity: .65f);
        c.Fill(r, Panel, 8); c.Stroke(r, Grid, radius: 8);
        bool compact = !IsOsuCanvas && r.Height < 620;
        c.Text(L.Get("ds.title"), r.X + 20, r.Y + (compact ? 11 : 18), 16, Foreground, r.Width - 40, true);
        float split = r.X + r.Width * .62f;
        c.Line(split, r.Y + 56, split, r.Bottom - 64, Grid);
        DrawDistanceBase(c, new(r.X + 20, r.Y + (compact ? 46 : 64), split - r.X - 40, 190), compact);
        float divider = r.Y + (compact ? 228 : 258);
        c.Line(r.X + 20, divider, split - 16, divider, Grid);
        var left = new Rect(r.X, divider + 36, split - r.X - 84, r.Bottom - divider - 50);
        float dsTabWidth = c.MeasureText(L.Get("ds.dsPresets"), 12, true) + 20;
        float speedTabWidth = c.MeasureText(L.Get("ds.speedPresets"), 12, true) + 20;
        DistanceSnapDsModeBounds = new(r.X + 20, divider + 7, dsTabWidth, 24);
        DistanceSnapSpeedModeBounds = new(DistanceSnapDsModeBounds.Right + 8, divider + 7, speedTabWidth, 24);
        Button(c, DistanceSnapDsModeBounds, L.Get("ds.dsPresets"),
            () => SetDistanceSnapPresetMode(false), active: !dsSpeedMode);
        Button(c, DistanceSnapSpeedModeBounds, L.Get("ds.speedPresets"),
            () => SetDistanceSnapPresetMode(true), active: dsSpeedMode);
        DrawDistanceSnapReference(c, left);
        Button(c, new(split - 82, left.Y + 54, 72, 30), L.Get("ds.add"), () => AddDistanceSnapPreset(dsSpeedMode
                ? Enumerable.Range(1, 30).Select(index => index / 10d).First(speed => !dsDraft.Contains(speed)) : 0),
            enabled: dsDraft.Count < DistanceSnapPresetLimit);
        if (dsSpeedMode) c.Text(L.Get("ds.speedUnit"), split - 82, left.Y + 98, 10, Muted, 72);
        float textX = r.X + 20, textY = compact ? Math.Min(left.Y + 180, r.Bottom - 124) : left.Y + 186;
        c.Text(L.Get("ds.presets", dsDraft.Count, DistanceSnapPresetLimit), textX, Math.Max(left.Y + 140, textY - 32), 12, Foreground);
        float badgeHeight = compact ? 24 : 32;
        bool narrowBadges = !IsOsuCanvas && dsDraft.Count * (dsSpeedMode ? 56 : 70) > split - r.X - 36;
        float badgeFont = narrowBadges ? 11 : 14;
        float padding = narrowBadges ? 4 : dsSpeedMode ? 8 : 12;
        foreach (var entry in dsDraft.Select((value, index) => (value, index)).OrderBy(entry => entry.value))
        {
            string label = DistanceSnapPresetText(entry.value);
            float labelWidth = c.MeasureText(label, badgeFont) + 2 * padding;
            if (textX + labelWidth > split - 16) { textX = r.X + 20; textY += badgeHeight + 6; }
            uint color = DistanceSnapColor(entry.value);
            var badge = new Rect(textX, textY, labelWidth, badgeHeight);
            if (!DistanceSnapPresetFixed(entry.index)) dsBadges.Add((badge, entry.index));
            c.Fill(badge, Surface, 4);
            c.Stroke(badge, color, entry.index == dsSliderDrag ? 2 : 1, 4);
            c.Text(label, textX + padding, textY + (badgeHeight - badgeFont) / 2 - 2, badgeFont, Foreground, bold: DistanceSnapPresetFixed(entry.index));
            textX += labelWidth + (narrowBadges ? 4 : dsSpeedMode ? 6 : 8);
        }
        c.Text(L.Get("ui.snap"), split + 22, r.Y + 69, 11, Muted, 40);
        DistanceSnapSubdivisionBounds = new(split + 62, r.Y + 60, r.Right - split - 246, 29);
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
        Button(c, new(r.Right - 80, r.Y + 60, 64, 29), L.Get("ds.reset"), dsPreviewFruits.Clear);
        Button(c, new(r.Right - 176, r.Y + 60, 88, 29), L.Get("ds.showValues"),
            () => dsShowValues = !dsShowValues, dsShowValues);
        DistanceSnapPreviewBounds = new(split + 16, r.Y + 108, r.Right - split - 32, r.Height - 286);
        DrawDistanceSnapPreview(c);
        DrawObjectSnapConfiguration(c, new(split + 16, r.Bottom - 168, r.Right - split - 32, 104));
        float collinearY = dsDraft.Count == 0 ? textY : textY + badgeHeight + (compact ? 8 : 12);
        if (!IsOsuCanvas) collinearY = Math.Max(collinearY, r.Bottom - 114);
        c.Line(r.X + 20, collinearY, split - 16, collinearY, Grid);
        float toggleWidth = split - r.X - 36;
        if (dsSpeedMode) toggleWidth = (toggleWidth - 12) / 2;
        var collinearRow = new Rect(r.X + 20, collinearY + 10, toggleWidth, 32);
        c.Text(L.Get("ds.collinear"), collinearRow.X, collinearRow.Y + 8, 12, Foreground, 126);
        var collinearSwitch = new Rect(collinearRow.X + 136, collinearRow.Y + 4, 46, 24);
        c.Fill(collinearSwitch, dsCollinear ? Chrome(0x417D77, Accent) : Chrome(0x46515F, Grid), 12);
        c.Circle(collinearSwitch.X + (dsCollinear ? 34 : 12), collinearSwitch.Y + 12, 9, 0xF0F3F6);
        hits.Add(new(collinearRow, () => dsCollinear = !dsCollinear, true));
        if (dsSpeedMode)
        {
            var guidesRow = new Rect(collinearRow.Right + 12, collinearRow.Y, toggleWidth, 32);
            c.Text(L.Get("ds.showGuides"), guidesRow.X, guidesRow.Y + 8, 12, Foreground, 126);
            var guidesSwitch = new Rect(guidesRow.X + 136, guidesRow.Y + 4, 46, 24);
            c.Fill(guidesSwitch, dsShowGuides ? Chrome(0x417D77, Accent) : Chrome(0x46515F, Grid), 12);
            c.Circle(guidesSwitch.X + (dsShowGuides ? 34 : 12), guidesSwitch.Y + 12, 9, 0xF0F3F6);
            hits.Add(new(guidesRow, () => dsShowGuides = !dsShowGuides, true));
        }
        if (!IsOsuCanvas)
        {
            float flowY = Math.Max(r.Bottom - 62, collinearRow.Bottom + 6);
            DrawFlowSnapConfiguration(c, new(r.X + 20, flowY, Math.Min(772, r.Width - 232), 29));
        }
        Button(c, new(r.Right - 196, r.Bottom - 44, 80, 30), L.Get("mac.cancel"), CloseDistanceSnapDialog);
        double? editedBase = DistanceBaseValue(dsBaseText);
        bool validBase = !dsBaseEdited || editedBase is not null;
        Button(c, new(r.Right - 108, r.Bottom - 44, 88, 30), L.Get("library.apply"), ApplyDistanceSnap,
            enabled: validBase && !SliderMultiplierValidationBusy);
        if (dsPendingApply is not null || dsBaseError.Length > 0)
        {
            float messageX = r.X + 40 + c.MeasureText(L.Get("ds.title"), 16, true);
            c.Text(dsPendingApply is not null ? L.Get("timing.sliderMultiplierChecking") : dsBaseError,
                messageX, r.Y + (compact ? 14 : 21), 11, dsPendingApply is not null ? Muted : Error, r.Right - messageX - 16);
        }
        if (dsPendingApply is not null)
        {
            hits.Clear(); fields.Clear();
            hits.Add(new(new(r.Right - 196, r.Bottom - 44, 80, 30), CloseDistanceSnapDialog, true));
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

    private void DrawDistanceBase(ICanvas c, Rect r, bool compact)
    {
        c.Text(L.Get("ds.baseTitle"), r.X + 4, r.Y + 2, 12, Foreground, r.Width - 8, true);
        DistanceSnapBaseTrackBounds = new(r.X + 4, r.Y + 36, r.Width - 8, 24);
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
        if (compact) r = r with { Y = r.Y - 12 };
        DistanceSnapSvUnitBounds = new(r.X + 4, r.Y + 80, 48, 30);
        DistanceSnapDpbUnitBounds = new(r.X + 56, r.Y + 80, 48, 30);
        bool unitEnabled = !dsBaseEdited || DistanceBaseValue(dsBaseText) is not null;
        foreach (var unit in new[] { (DistanceSnapSvUnitBounds, true, "ui.sv"), (DistanceSnapDpbUnitBounds, false, "ui.dpb") })
        {
            c.Fill(unit.Item1, Surface, 4); c.Stroke(unit.Item1, Grid, radius: 4);
            Button(c, unit.Item1, L.Get(unit.Item3), () => { if (dsBaseSv != unit.Item2) ToggleDistanceBaseUnit(); },
                active: dsBaseSv == unit.Item2, enabled: unitEnabled, textPadding: 12);
        }
        DistanceSnapBaseFieldBounds = new(r.X + 112, r.Y + 80, 106, 30);
        var field = DistanceSnapBaseFieldBounds;
        c.Fill(field, Surface, 4);
        c.Stroke(field, DistanceBaseValue(dsBaseText) is null ? Error : dsBaseFocused ? Accent : Grid, radius: 4);
        DrawInputText(c, new(field.X + 9, field.Y + 5, field.Width - 18, 20), dsBaseText, 13, dsBaseFocused, "ds:base");
        hits.Add(new(field, () => { dsBaseFocused = true; FocusInput("ds:base", dsBaseText, mouseX); }, true));
        c.Text(dsBaseSv ? "" : L.Get("ui.pixelUnit"), field.Right + 8, field.Y + 8, 12, Muted, 26);
        c.Text(L.Get("ds.baseRange", Number(dsBaseSv ? SliderMultiplierEditing.Minimum : DistanceBaseMinimum),
            Number(dsBaseSv ? SliderMultiplierEditing.Maximum : DistanceBaseMaximum())), field.Right + 44, field.Y + 8,
            11, Muted, r.Right - field.Right - 48);
        var gridRow = new Rect(r.X + 4, r.Y + 116, r.Width - 8, 32);
        c.Text(L.Get("ui.gridSnap"), gridRow.X, gridRow.Y + 8, 12, Foreground, 126);
        var switchTrack = new Rect(r.X + 136, gridRow.Y + 4, 46, 24);
        c.Fill(switchTrack, dsGridSnap ? Chrome(0x417D77, Accent) : Chrome(0x46515F, Grid), 12);
        c.Circle(switchTrack.X + (dsGridSnap ? 34 : 12), switchTrack.Y + 12, 9, 0xF0F3F6);
        hits.Add(new(gridRow, () => dsGridSnap = !dsGridSnap, true));
        c.Text(L.Get("ui.gridLevel", L.Get("ui.grid" + dsGridSize)), r.X + 4, r.Y + 161, 12, dsGridSnap ? Foreground : Muted, 126);
        for (int i = 0; i < 4; i++)
        {
            int size = 4 << i;
            Button(c, new(r.X + 136 + i * 70, r.Y + 153, 64, 28), L.Get("ui.pixelCount", size), () => dsGridSize = size,
                active: dsGridSnap && size == dsGridSize, enabled: dsGridSnap);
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

    private HashSet<MapPoint> DrawDistanceSnapPreviewConnections(ICanvas c, MapPoint? candidate,
        out List<(Rect Bounds, string Text, uint Color, uint Border)> labels)
    {
        labels = [];
        var fruits = dsPreviewFruits.ToList();
        if (candidate is { } ghost && !fruits.Contains(ghost)) fruits.Add(ghost);
        var ordered = fruits.OrderBy(f => f.TimeMs).ToArray();
        var objects = ordered.Select((f, i) => new ConvertedCatchObject(Guid.Empty, i, CatchObjectKind.Fruit,
            (dsSpeedMode ? dsReferenceTime : 0) + f.TimeMs * 60000 / dsBpm, f.X, f.X, f.X, 0)).ToArray();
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
        if (!IsOsuCanvas && dsDrawing.FlowSnap)
        {
            var references = dsPreviewFruits.OrderBy(p => p.TimeMs)
                .Select(p => new DistanceSnap.Reference(Guid.Empty, p, p, 0, 0)).ToArray();
            if (SliderDrawing.FlowX(beat, references, dsDrawing.Direction) is double target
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
            label = candidates.SelectMany(x => Enumerable.Range(0, 4).Select(row => new Rect(x, r.Y + 22 - row * 14, labelWidth, 13)))
                .First(candidate => !labels.Any(other => candidate.X < other.Right + 6 && candidate.Right + 6 > other.X
                    && candidate.Y < other.Bottom && candidate.Bottom > other.Y));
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
