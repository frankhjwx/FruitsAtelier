using FruitsAtelier.App.Rendering;
using FruitsAtelier.App.Skinning;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private bool nextFruitNewCombo;
    private bool sliderModeFlyoutOpen;
    private bool draftStraight;
    public bool NextFruitNewCombo => nextFruitNewCombo;
    private readonly List<Rect> toolButtons = [];
    public IReadOnlyList<Rect> ToolButtonBounds => toolButtons;
    internal Rect MappingCanvasSelectorBounds { get; private set; }

    private void DrawToolPalette(ICanvas c)
    {
        toolButtons.Clear();
        float paletteHeight = plot.Height + PatternEditingBannerHeight;
        bool showAspire = AspireEnabled && !IsOsuCanvas;
        float reserved = showAspire ? 178 : 164;
        float size = Math.Min(96, Math.Max(0, paletteHeight - reserved) / 4);
        float top = plot.Y - PatternEditingBannerHeight + (paletteHeight - size * 4 + reserved) / 2;
        float selectorsHeight = showAspire ? 171 : 157;
        float toolbarBottom = canvas.Y + 38;
        float selectorsTop = toolbarBottom + (top - toolbarBottom - selectorsHeight) / 2 + 20;
        bool paired = false;
        if (AspireActive)
        {
            float start = objectTimeline.Bottom + 7;
            float controlsHeight = DodgeActive ? 240 : 154;
            // Keep the Aspire and DTB toggles stationary when their options change.
            float fullHeight = plot.Bottom - start - 240;
            selectorsTop = start + Math.Max(0, fullHeight - (fullHeight < 208 ? 96 : 360)) / 2;
            float available = plot.Bottom - selectorsTop - controlsHeight;
            paired = available < 208;
            size = Math.Clamp(available / (paired ? 2 : 4), 0, paired ? 48 : 90);
            top = selectorsTop + controlsHeight;
        }
        DrawMappingCanvasSelector(c, selectorsTop);
        if (showAspire) DrawAspireTools(c, selectorsTop + 48);
        else DrawSampleBankSelectors(c, selectorsTop + 64);
        for (int i = 0; i < 4; i++)
        {
            var mode = (Tool)i;
            string name = IsOsuCanvas && i > 0 ? i switch { 1 => "osu-circle", 2 => "osu-slider", _ => "osu-spinner" }
                : i == 2 ? "fslider" : mode.ToString().ToLowerInvariant();
            var bounds = paired
                ? new Rect(leftPanel.Right + 6 + i % 2 * 48, top + i / 2 * size, size, size)
                : new Rect(leftPanel.Right + (108 - size) / 2, top + i * size, size, size);
            toolButtons.Add(bounds);
            bool active = mode == tool && !FillingShape && !GridActive && shapeOperation == default;
            if (DodgeActive && mode == Tool.Banana)
            {
                DrawGridTool(c, bounds);
                hits.Add(new(bounds, () => SetGridTool(GridTool.Rect), draftTrack == Guid.Empty));
                continue;
            }
            if (DodgeActive && mode is Tool.Fruit or Tool.Slider)
            {
                DrawDodgeTool(c, bounds, mode == Tool.Slider, active);
                hits.Add(new(bounds, () => ChangeTool(mode), true));
                continue;
            }
            if (IsOsuCanvas && i > 0)
            {
                float inset = size / 32;
                var frame = new Rect(bounds.X + inset, bounds.Y + inset, size - 2 * inset, size - 2 * inset);
                c.Fill(frame, Panel, size / 8);
                c.StrokeOpacity(frame, Accent, Math.Max(1, size / 64), size / 8, active ? 1 : .45f);
                var icon = new Rect(bounds.X + size * .19f, bounds.Y + size * .08f, size * .62f, size * .62f);
                c.Image(Path.Combine(AppContext.BaseDirectory, "assets", "icons", "tools", name + ".png"), icon, opacity: active ? 1 : .45f);
            }
            else c.Image(Path.Combine(AppContext.BaseDirectory, "assets", "icons", "tools", name + ".png"), bounds, opacity: active ? 1 : .45f);
            string label = L.Get(IsOsuCanvas ? i switch { 0 => "tools.select", 1 => "osu.circle", 2 => "osu.slider", _ => "osu.spinner" }
                : i switch { 0 => "tools.select", 1 => "tools.fruit", 2 => "tools.fslider", _ => "tools.banana" });
            float fontSize = size * 52 / 512;
            c.Text(label, bounds.X + (size - c.MeasureText(label, fontSize, true)) / 2, bounds.Y + size * .76f,
                fontSize, active ? Foreground : Chrome(0x747B85, Muted), size, true);
            hits.Add(new(bounds, () =>
            {
                if (mode == Tool.Slider && draftTrack == Guid.Empty) Select(Guid.Empty);
                ChangeTool(mode);
            }, true));
        }
    }

    private void DrawToolFlyouts(ICanvas c)
    {
        if (!IsOsuCanvas)
        {
            DrawDtbInspector(c);
            DrawAspireTooltip(c);
            DrawDrawingFlyout(c, toolButtons[2]);
            if (DodgeActive) DrawGridFlyout(c, toolButtons[3]);
        }
        for (int i = 0; i < toolButtons.Count; i++)
            if (toolButtons[i].Contains(mouseX, mouseY) && !(DodgeActive && i == 3))
                DrawPaletteTooltip(c, ShortcutHint(L.Get(IsOsuCanvas ? i switch
                {
                    0 => "osu.hint.select", 1 => "osu.hint.circle", 2 => "osu.sliderDraft", _ => "osu.hint.spinner"
                } : DodgeActive && i is 1 or 2 ? i == 1 ? "aspire.rowHint" : "aspire.wallsHint"
                    : FreehandPlacement && i == 2 ? "pencil.hint" : IsLazerEditing && i < 3 ? i switch
                {
                    0 => "tools.hint.lazerSelect", 1 => "tools.hint.lazerFruit",
                    _ => LegacyMode ? "tools.hint.lazerSliderLegacy" : "tools.hint.lazerSliderPen"
                } : i switch
                {
                    0 => "tools.hint.select", 1 => "tools.hint.fruit",
                    2 => LegacyMode ? "tools.hint.sliderLegacy" : "tools.hint.sliderPen",
                    _ => "tools.hint.banana"
                }), i switch { 0 => "select", 1 => "fruit", 2 => "slider", _ => "banana" }, ShortcutScope.Compose),
                    i == 2 && !IsOsuCanvas ? toolButtons[i] with { Y = DrawingFlyoutBounds.Y } : toolButtons[i], left: false, above: i == 2);
    }

    private void DrawMappingCanvasSelector(ICanvas c, float top)
    {
        var bounds = new Rect(leftPanel.Right + 6, top + 17, 96, 28);
        MappingCanvasSelectorBounds = bounds;
        c.Text(L.Get("settings.mappingCanvas"), bounds.X, top, 11, Foreground, bounds.Width, true);
        c.Fill(bounds, Panel, 4);
        c.Stroke(bounds, Grid, 1, 4);
        string name = L.Get(MultiviewVisible ? "mappingCanvas.multiview" : IsOsuCanvas ? "mappingCanvas.legacy" : "mappingCanvas.catch");
        Button(c, bounds, name + " ▾", OpenMappingCanvasMenu, fontSize: MultiviewVisible ? 9 : 12, textPadding: MultiviewVisible ? 3 : 9);
    }

    private void OpenMappingCanvasMenu()
    {
        contextItems.Clear();
        foreach (bool osu in new[] { true, false })
            contextItems.Add(new((!MultiviewVisible && IsOsuCanvas == osu ? "✓ " : "") + L.Get(osu ? "mappingCanvas.legacy" : "mappingCanvas.catch"),
                () =>
                {
                    if (MultiviewVisible) ExitMultiview(osu);
                    else if (IsOsuCanvas != osu) ToggleOsuCanvas();
                }));
        contextItems.Add(new(L.Get("mappingCanvas.multiview"), EnterMultiview, CanEnterMultiview, Active: MultiviewVisible));
        var bounds = MappingCanvasSelectorBounds;
        contextBounds = new(bounds.X, Math.Min(bounds.Bottom, height - ContextMenuHeight - 8), 186, ContextMenuHeight);
    }

    private void DrawPaletteTooltip(ICanvas c, string text, Rect button, bool left, bool above, bool centered = false)
    {
        float maxWidth = Math.Max(80, Math.Min(620, centered ? width - 48 : left ? button.X - 24 : width - button.Right - 24));
        var lines = new List<string>();
        foreach (string paragraph in text.Split('\n'))
        {
            string remaining = paragraph;
            while (c.MeasureText(remaining, 11) > maxWidth)
            {
                int count = remaining.Length - 1;
                while (count > 1 && c.MeasureText(remaining[..count], 11) > maxWidth) count--;
                int space = remaining.LastIndexOf(' ', count - 1, count);
                if (space > 0) count = space;
                lines.Add(remaining[..count]);
                remaining = remaining[count..].TrimStart();
            }
            lines.Add(remaining);
        }
        float w = lines.Max(line => c.MeasureText(line, 11)) + 16;
        float h = lines.Count * 16 + 12;
        float x = centered ? Math.Clamp(button.X + (button.Width - w) / 2, 8, width - w - 8)
            : left ? button.X - w - 6 : button.Right + 6;
        float y = Math.Clamp(above ? button.Y - h - 4 : button.Y, 84, height - h - 8);
        c.Fill(new(x, y, w, h), Surface, 4);
        for (int i = 0; i < lines.Count; i++) c.Text(lines[i], x + 8, y + 6 + i * 16, 11, Foreground, w - 16);
    }

    private bool gridSnap { get => EditingPreferences.GridSnap; set { EditingPreferences.GridSnap = value; SaveMapEditingPreferences(); } }
    private int gridSize { get => EditingPreferences.GridLevel; set { EditingPreferences.GridLevel = value; SaveMapEditingPreferences(); } }
    private double SnapX(double x) => EffectiveGridSnap ? Math.Round(x / gridSize, MidpointRounding.AwayFromZero) * gridSize : x;

    private Guid placementId = Guid.NewGuid();
    private OsuWriteCache placementWriteCache = new();
    private CatchConversionResult? placementSource;
    private MapPoint? cachedPlacementPoint;
    private Tool cachedPlacementTool;
    private bool placementCtrl, cachedPlacementStraight;
    private bool cachedPreserveSameTimeObjects;
    private ConvertedCatchObject? placementGhost;
    private CurveTrack? placementDraftTrack;
    private IReadOnlyList<ConvertedCatchObject> placementDraftEvents = [];
    private (double? Previous, double? Next) placementDistances;
    private bool DraftIncludesEndpoint => !IsOsuCanvas && tool == Tool.Slider
        && draftTrack != Guid.Empty && (DrawingStroke || LegacyMode && legacyPreviewValid);
    private IReadOnlyList<ConvertedCatchObject>? placementMovementObjects;
    private HashSet<(Guid SourceId, int EventIndex)> placementHyperdash = [];
    private OsuWriteResult? placementOrderSource;
    private (ConvertedCatchObject Object, double ParentTime)[] placementOrder = [];

    private void UpdatePlacementHyperdash()
    {
        var point = PlacementGhostPoint();
        if (point is null || deferredConversion && draftTrack == Guid.Empty)
        {
            cachedPlacementPoint = null; placementGhost = null; placementMovementObjects = null; placementDistances = (null, null);
            placementDraftTrack = null; placementDraftEvents = [];
            placementHyperdash = hyperdashObjects;
            return;
        }
        if (ReferenceEquals(placementSource, conversion) && point == cachedPlacementPoint
            && cachedPlacementTool == tool && cachedPlacementStraight == StraightPointPlacement
            && cachedPreserveSameTimeObjects == LibrarySettings.PreserveSameTimeObjects) return;
        placementSource = conversion; cachedPlacementPoint = point;
        cachedPlacementTool = tool; cachedPlacementStraight = StraightPointPlacement;
        cachedPreserveSameTimeObjects = LibrarySettings.PreserveSameTimeObjects;
        placementGhost = null; placementMovementObjects = null; placementHyperdash = hyperdashObjects;
        placementDraftTrack = null; placementDraftEvents = [];
        placementDistances = (null, null);
        if (DraftIncludesEndpoint)
        {
            placementMovementObjects = playableObjects;
            placementGhost = playableObjects.LastOrDefault(o => o.SourceId == draftTrack && o.Kind == CatchObjectKind.Fruit);
            if (placementGhost is { } endpoint) UpdatePlacementDistances(endpoint, playableObjects);
            return;
        }
        if ((tool == Tool.Fruit || draftTrack == Guid.Empty) && TryPreviewFruitPlacement(point.Value)) return;
        // Conversion reads its inputs; clone only the track whose uncommitted endpoint needs editing.
        var candidate = new MapDocument
        {
            DurationMs = Math.Max(Document.DurationMs, point.Value.TimeMs), BeatLengthMs = Document.BeatLengthMs,
            TimingOffsetMs = Document.TimingOffsetMs, ApproachRate = Document.ApproachRate,
            CircleSize = Document.CircleSize, SliderMultiplier = Document.SliderMultiplier, LegacySliderTicks = Document.LegacySliderTicks, SliderTickRate = Document.SliderTickRate,
            EnableSliderBpmMultiplier = Document.EnableSliderBpmMultiplier,
            SliderMultiplierOverride = Document.SliderMultiplierOverride,
            RandomizeDropletStrength = Document.RandomizeDropletStrength, RandomizeDropletSeed = Document.RandomizeDropletSeed
        };
        bool localDraft = tool == Tool.Slider && draftTrack != Guid.Empty;
        candidate.BeatmapRandomizer = CanvasRandomizer;
        if (!localDraft)
        {
            candidate.Fruits.AddRange(Document.Fruits);
            candidate.ImportedSliders.AddRange(Document.ImportedSliders);
            candidate.BananaShowers.AddRange(Document.BananaShowers);
        }
        candidate.TimingPoints.AddRange(Document.TimingPoints);
        var draftDocument = new MapDocument();
        draftDocument.Tracks.AddRange(Document.Tracks.Where(t => t.Id == draftTrack));
        var draftCopy = draftDocument.DeepClone().Tracks.SingleOrDefault();
        candidate.Tracks.AddRange(Document.Tracks.Where(t => !localDraft || t.Id == draftTrack)
            .Select(t => t.Id == draftTrack ? draftCopy! : t));
        Guid source = placementId;
        if (tool == Tool.Slider && draftTrack != Guid.Empty && !LegacyMode)
        {
            var track = candidate.Tracks.Single(t => t.Id == draftTrack);
            if (AppendDraftAnchor(track, point.Value, StraightPointPlacement) is null) return;
            AssistPen(track, StraightPointPlacement);
            source = track.Id;
        }
        else
        {
            if (tool == Tool.Fruit && !IsOsuCanvas) RemovePlacementConflicts(candidate, point.Value.TimeMs);
            candidate.Fruits.Add(new Fruit { Id = placementId, TimeMs = point.Value.TimeMs, X = point.Value.X });
        }
        candidate.Tracks.RemoveAll(t => t.Nodes.Count < 2);
        var preview = placementWriteCache.Convert(candidate, compensateTinyDroplets);
        if (!preview.Success) return;
        if (localDraft)
        {
            if (!LegacyMode)
            {
                placementDraftTrack = candidate.Tracks.Single(t => t.Id == draftTrack);
                double committedEnd = Document.Tracks.Single(t => t.Id == draftTrack).Nodes[^1].TimeMs;
                placementDraftEvents = preview.Objects.Where(o => o.SourceId == draftTrack && o.TimeMs > committedEnd).ToArray();
            }
            var merged = MergeDraftObjects(draftBaseObjects, preview.Objects);
            if (CanvasRandomizer is { Active: true } settings)
                merged = BeatmapRandomizer.Preview(Document, settings, MergeDraftObjects(draftBaseConversion!.Objects, preview.Objects));
            placementGhost = merged.LastOrDefault(o => o.SourceId == source && o.Kind == CatchObjectKind.Fruit);
            if (placementGhost is { } target) UpdatePlacementDistances(target, merged);
            placementMovementObjects = merged;
            UpdatePlacementMovement(merged);
            return;
        }
        if (preview.Objects.LastOrDefault(o => o.SourceId == source && o.Kind == CatchObjectKind.Fruit) is { } distanceTarget)
            UpdatePlacementDistances(distanceTarget, preview.Objects);
        IReadOnlyList<ConvertedCatchObject> objects = preview.Objects;
        try
        {
            var exported = OsuBeatmapWriter.Serialize(candidate, compensateTinyDroplets, placementWriteCache);
            if (exported.ObjectSequenceMatches) objects = exported.PlayableObjects;
        }
        catch (InvalidDataException) { }
        placementMovementObjects = objects;
        placementGhost = objects.LastOrDefault(o => o.SourceId == source && o.Kind == CatchObjectKind.Fruit);
        UpdatePlacementMovement(objects);
    }

    private void UpdatePlacementMovement(IReadOnlyList<ConvertedCatchObject> objects)
    {
        EnsureMovementStates(objects);
        placementHyperdash = [];
        for (int i = 0; i < movementStates.Length; i++)
            if (movementStates[i].IsHyperDash) placementHyperdash.Add((objects[i].SourceId, objects[i].EventIndex));
    }

    private MapPoint? PlacementGhostPoint(bool corridor = false)
    {
        if (AspirePlacement && !corridor || PointerOverCanvasBackgroundDim) return null;
        if (!IsOsuCanvas && tool == Tool.Fruit && !FruitPlacementContains(mouseX, mouseY)) return null;
        if (tool is not (Tool.Fruit or Tool.Slider) || !EditingPlot.Contains(mouseX, mouseY) || drag != DragKind.None && !DrawingStroke
            || menu >= 0 || contextItems.Count > 0 || editField >= 0 || !IsOsuCanvas && tool == Tool.Slider && draftTrack == Guid.Empty && SelectedTrack is not null) return null;
        if (IsOsuCanvas)
        {
            if (osuDraftSlider is { } slider) return new(slider.TimeMs, slider.X);
            var position = OsuInputPoint(mouseX, mouseY, useDistance: tool is Tool.Fruit or Tool.Slider && osuDraftSlider is null, useObjects: true);
            if (tool == Tool.Fruit)
            {
                EnsureOsuCanvasObjects();
                double time = OsuBeatmapWriter.QuantizeTime(OsuPlacementTime);
                int low = 0, high = osuAuthoredObjects.Length;
                while (low < high) { int middle = low + (high - low) / 2; if (osuAuthoredObjects[middle].Start < time) low = middle + 1; else high = middle; }
                for (int i = low; i < osuAuthoredObjects.Length && osuAuthoredObjects[i].Start == time; i++)
                    if (!osuAuthoredObjects[i].Spinner && osuAuthoredObjects[i].Path.Count == 0
                        && osuAuthoredObjects[i].X == position.X && osuAuthoredObjects[i].Y == position.Y) return null;
            }
            return new(OsuPlacementTime, position.X);
        }
        if (tool == Tool.Slider && SelectedTrack is { } draft && draft.Id == draftTrack)
        {
            if (DraftIncludesEndpoint) return Point(draft.Nodes[^1]);
            if (draft.Nodes.Any(n => Near(Point(n), mouseX, mouseY, 8))) return null;
        }
        var point = tool == Tool.Slider && !LegacyMode
            ? draftTrack == Guid.Empty ? PenStartPoint(mouseX, mouseY) : MapAt(mouseX, mouseY, true, clampX: false)
            : PlacementPoint(mouseX, mouseY);
        if (tool == Tool.Fruit && ObjectsInTimeRange(point.TimeMs - 1, point.TimeMs + 1, authored: true)
            .Any(item => item.Kind == CatchObjectKind.Fruit && Math.Abs(item.X - point.X) < .01)) return null;
        return point;
    }

    private void DrawPlacementGhost(ICanvas c)
    {
        if (AspirePlacement) { DrawAspirePlacement(c); return; }
        if (PointerOverCanvasBackgroundDim) return;
        if (tool == Tool.Banana && EditingPlot.Contains(mouseX, mouseY) && drag == DragKind.None
            && menu < 0 && contextItems.Count == 0 && editField < 0)
        {
            float y = Screen(MapAt(mouseX, mouseY, true)).Y;
            c.Line(Playfield.X, y, Playfield.Right, y, Gold, opacity: .7f);
            return;
        }
        if (PlacementGhostPoint() is not { } point) return;
        if (DraftIncludesEndpoint) return;
        DrawObjectSnapGuide(c, point);
        if (placementDraftTrack is { Nodes.Count: >= 2 } previewTrack && draftTrack != Guid.Empty)
        {
            DrawStrokePath(c, previewTrack, Math.Max(0, (SelectedTrack?.Nodes.Count ?? 1) - 1));
            foreach (var item in placementDraftEvents)
            {
                var position = Screen(new(item.TimeMs, item.X));
                if (position.Y >= plot.Y - 20 && position.Y <= plot.Bottom + 20)
                    DrawCatchObject(c, item, position.X, position.Y, CanvasObjectWidth, .6f, hyperStarts: placementHyperdash);
            }
        }
        var p = Screen(point);
        float diameter = CatchSize.FruitDiameter(Document.CircleSize) * CanvasObjectWidth / 512;
        bool hyper = placementGhost is { } ghost && placementHyperdash.Contains((ghost.SourceId, ghost.EventIndex));
        uint? glow = hyper ? HyperDashFruitColour : null;
        var origin = p;
        if (CanvasRandomizer is { Active: true } && placementGhost is { } randomized && Math.Abs(randomized.X - point.X) > .5)
            p = Screen(new(point.TimeMs, randomized.X));
        if (skin is null || !skin.Draw(c, CatchSkinObject.Fruit, 0, p.X, p.Y, diameter, opacity: .6f, hyperColour: glow))
        {
            if (glow is uint colour) c.Circle(p.X, p.Y, diameter * .6f, colour, opacity: .42f);
            c.Circle(p.X, p.Y, diameter / 2, Foreground, opacity: .6f);
        }
        c.Line(Playfield.X, p.Y, Playfield.Right, p.Y, Gold, opacity: .4f);
        if (origin != p) DrawBeatmapOrigin(c, new(origin, p, 1, true));
        if (tool == Tool.Fruit && !IsOsuCanvas && fruitFlowTarget is { } target)
        {
            var guide = Screen(target);
            bool snapped = point == target;
            c.Circle(guide.X, guide.Y, snapped ? diameter / 2 + 3 : 5, Gold, false, 1.5f, snapped ? .95f : .7f);
        }
        var draft = draftTrack == Guid.Empty ? null : placementDraftTrack ?? SelectedTrack;
        double head = draft?.Nodes[0].TimeMs ?? point.TimeMs;
        bool manual = draft is null ? nextFruitNewCombo : SliderFruitStream.IsNewCombo(draft, 0, head);
        if (manual || comboPreview?.Preview(head, draft is { Nodes.Count: >= 2 } ? CurveMath.EndTimeMs(draft) : point.TimeMs,
            !LibrarySettings.PreserveSameTimeObjects) == true)
        {
            var at = draft is null ? p : Screen(Point(draft.Nodes[0]));
            c.Text(L.Get("tools.newComboAbbreviation"), at.X + diameter / 2 + 6, at.Y - 8, 11,
                manual ? LibrarySettings.ManualComboColour : LibrarySettings.AutoComboColour, 120);
        }
    }

    private bool FruitPlacementContains(float x, float y)
        => EditingPlot.Contains(x, y) && x >= Playfield.X && x <= Playfield.Right;

    private void PlaceFruit(float x, float y)
    {
        if (!FruitPlacementContains(x, y)) return;
        var point = PlacementPoint(x, y);
        var fruit = new Fruit { Id = placementId, TimeMs = point.TimeMs, X = point.X };
        if (Edit(L.Get("editor.command.addFruit"), () =>
        {
            RemovePlacementConflicts(Document, fruit.TimeMs);
            Document.Fruits.Add(fruit);
            ApplyPlacementFlags(fruit.Id);
            Document.DurationMs = Math.Max(Document.DurationMs, fruit.TimeMs);
        })) { placementId = Guid.NewGuid(); Select(fruit.Id); nextFruitNewCombo = false; }
    }

    private bool TryPreviewFruitPlacement(MapPoint point)
    {
        bool replace = tool == Tool.Fruit && !IsOsuCanvas && !LibrarySettings.PreserveSameTimeObjects;
        if (AuthoredExport is not { } baseline
            || Document.Tracks.Any(t => t.StreamSnapDivisor is null && t.RandomizesDroplets(Document)
                && t.Nodes.Count > 0 && t.Nodes[0].TimeMs >= point.TimeMs - 2)
            || Document.Tracks.Any(t => t.Nodes.Count > 0 && Math.Abs(t.Nodes[0].TimeMs - point.TimeMs) <= 2)
            || Document.ImportedSliders.Any(s => Math.Abs(s.TimeMs - point.TimeMs) <= 2)
            || Document.BananaShowers.Any(s => Math.Abs(s.TimeMs - point.TimeMs) <= 2)) return false;
        // Standalone fruits consume no NM random state; unchanged parents keep their exported events.
        var removed = Document.Fruits.Where(f => replace && Math.Abs(f.TimeMs - point.TimeMs) <= 2).Select(f => f.Id).ToHashSet();
        UpdatePlacementDistances(new(placementId, 0, CatchObjectKind.Fruit, point.TimeMs, point.X, point.X, point.X, 0, true),
            conversion!.Objects, removed);
        double time = OsuBeatmapWriter.QuantizeTime(point.TimeMs);
        double x = Math.Round(point.X, MidpointRounding.AwayFromZero);
        placementGhost = new(placementId, 0, CatchObjectKind.Fruit, time, x, x, x, 0, true);
        if (!ReferenceEquals(placementOrderSource, baseline))
        {
            // Grouped banana events retain the authoring parent ID while read-back contains separate segments.
            var starts = baseline.ReadBack.ImportedSliders.Select(s => (s.SourceOrder, s.TimeMs))
                .Concat(baseline.ReadBack.BananaShowers.Select(s => (s.SourceOrder, s.TimeMs)))
                .GroupBy(s => baseline.ObjectSources[s.SourceOrder])
                .ToDictionary(g => g.Key, g => g.Select(s => s.TimeMs).Order().ToArray());
            double ParentTime(ConvertedCatchObject item)
            {
                if (item.IsStandalone) return item.TimeMs;
                var times = starts[item.SourceId];
                int index = Array.BinarySearch(times, item.TimeMs);
                return times[index >= 0 ? index : Math.Max(0, ~index - 1)];
            }
            placementOrder = baseline.PlayableObjects.Select(o => (Object: o, ParentTime: ParentTime(o)))
                .OrderBy(o => o.Object.TimeMs).ThenBy(o => o.ParentTime).ToArray();
            placementOrderSource = baseline;
        }
        var merged = new List<ConvertedCatchObject>(placementOrder.Length + 1);
        bool inserted = false;
        foreach (var (item, parentTime) in placementOrder)
        {
            if (removed.Contains(item.SourceId)) continue;
            // A split banana head can tie the candidate without tying its authored group head.
            if (!item.IsStandalone && item.TimeMs == time && parentTime == time) return false;
            if (!inserted && (item.TimeMs > time || item.TimeMs == time && parentTime > time))
            { merged.Add(placementGhost); inserted = true; }
            merged.Add(item);
        }
        if (!inserted) merged.Add(placementGhost);
        placementMovementObjects = CanvasRandomizer is { Active: true } settings
            ? BeatmapRandomizer.Preview(Document, settings, merged) : merged;
        placementGhost = placementMovementObjects.First(o => o.SourceId == placementId);
        UpdatePlacementMovement(placementMovementObjects);
        return true;
    }

    private void UpdatePlacementDistances(ConvertedCatchObject target, IReadOnlyList<ConvertedCatchObject> objects,
        ISet<Guid>? excluded = null)
    {
        // DS describes authored spacing; playable rounding is reserved for movement and hyperdash previews.
        int targetIndex = objects.Count;
        for (int i = 0; i < objects.Count; i++)
            if (objects[i].SourceId == target.SourceId && objects[i].EventIndex == target.EventIndex)
            { targetIndex = i; break; }
        ConvertedCatchObject? previous = null, next = null;
        for (int i = 0; i < objects.Count; i++)
        {
            var item = objects[i];
            if (i == targetIndex || item.Kind is not (CatchObjectKind.Fruit or CatchObjectKind.Droplet)
                || excluded?.Contains(item.SourceId) == true) continue;
            if (item.TimeMs < target.TimeMs || item.TimeMs == target.TimeMs && i < targetIndex)
            {
                if (previous is null || item.TimeMs >= previous.TimeMs) previous = item;
            }
            else if (next is null || item.TimeMs < next.TimeMs) next = item;
        }
        placementDistances = (previous is null ? null : BaseDistanceRatio(previous, target),
            next is null ? null : BaseDistanceRatio(target, next));
    }

    private void RemovePlacementConflicts(MapDocument document, double timeMs)
    {
        if (LibrarySettings.PreserveSameTimeObjects) return;
        // Match osu! placement leniency for rounding errors and slightly unsnapped starts.
        bool Replaces(double startTimeMs) => Math.Abs(startTimeMs - timeMs) <= 2;
        document.Fruits.RemoveAll(f => Replaces(f.TimeMs));
        if (IsOsuCanvas) document.ImportedSliders.RemoveAll(s => Replaces(s.TimeMs));
        else document.Tracks.RemoveAll(t => t.Nodes.Count > 0 && Replaces(t.Nodes[0].TimeMs));
        document.BananaShowers.RemoveAll(s => Replaces(s.TimeMs));
    }

    private void RightClickCanvas(float x, float y)
    {
        if (!EditingPlot.Contains(x, y)) return;
        if (TryEditCorridorPoint(x, y, CorridorPointAction.RestoreOrRemove)) return;
        if (draftBanana != Guid.Empty) { FinishBanana(x, y); return; }
        if (draftTrack != Guid.Empty)
        {
            var track = SelectedTrack!;
            if (LegacyMode && legacyDraft is { } vertices)
            {
                int index = vertices.FindLastIndex(v => Near(v.Point, x, y, 8));
                if (index >= 0)
                {
                    vertices.RemoveAt(index);
                    if (vertices.Count == 0) { CancelInteraction(); return; }
                    legacyPreviewVertices = null;
                    vertices[0] = vertices[0] with { Type = vertices[0].Type ?? SliderCurveType.Bezier };
                    if (vertices.Count > 1) { SliderControlEditing.Apply(track, vertices, allowArcFallback: true); legacyPreviewValid = true; }
                    else { track.Nodes.Clear(); track.Nodes.Add(new Anchor { Id = vertices[0].Id, TimeMs = vertices[0].Point.TimeMs, X = vertices[0].Point.X }); legacyPreviewValid = false; }
                    return;
                }
                if (!UpdateLegacyPreview(x, y)) return;
            }
            else
            {
                var hit = track.Nodes.LastOrDefault(n => Near(Point(n), x, y, 8));
                if (hit is not null)
                {
                    if (track.Nodes.Count > 2) CurvePointEditing.RemoveMany(track, [hit.Id]);
                    else
                    {
                        track.Nodes.Remove(hit);
                        if (track.Nodes.Count == 0) { CancelInteraction(); return; }
                        track.Nodes[0].HandleIn = track.Nodes[0].HandleOut = default;
                    }
                    Select(track.Nodes[^1].Id, track.Id);
                    return;
                }
                var point = MapAt(x, y, true);
                if (point.TimeMs >= track.Nodes[^1].TimeMs + CurveMath.MinimumAnchorSpacingMs)
                { AddCurveAnchor(x, y, StraightPointPlacement); drag = DragKind.None; }
            }
            FinishCurve();
            return;
        }
        if (showTargets && tool is Tool.Select or Tool.Slider && SelectedTrack is { } selected && objectSelection.Count <= 1)
        {
            var vertices = LegacyMode ? SliderControlEditing.Vertices(selected) : selected.Nodes.Select(n => new SliderVertex(n.Id, Point(n), null)).ToList();
            var hit = vertices.OrderBy(v => PointerDistance(v.Point, x, y)).ThenBy(v => v.Type is null ? 1 : 0).FirstOrDefault(v => Near(v.Point, x, y, 8));
            if (hit is not null)
            {
                SelectAnchors(selected, [hit.Id]);
                if (IsStraightPoint(selected, hit.Id)) SetPointStraight(selected, hit.Id, false);
                else if (LegacyMode) DeleteLegacyPoints(); else DeleteSelectedAnchors();
                return;
            }
        }
        var source = HitCatchObject(x, y)?.SourceId ?? HitSliderLocation(x, y)?.Id ?? HitBananaRectangle(x, y)?.Id;
        if (source is { } id && (tool != Tool.Fruit || !AudioPlaying))
        {
            if (!objectSelection.Contains(id)) SelectObjects([id]);
            DeleteSelectedObjects();
            return;
        }
        if (tool is Tool.Fruit or Tool.Slider) { nextFruitNewCombo = !nextFruitNewCombo; StatusMessage = L.Get(nextFruitNewCombo ? "tools.newComboOn" : "tools.newComboOff"); }
    }

    private bool IsStraightPoint(CurveTrack track, Guid id)
    {
        if (!LegacyMode) return !CurvePointEditing.IsCurved(track, id);
        var vertices = SliderControlEditing.Vertices(track);
        int index = vertices.FindIndex(v => v.Id == id);
        if (index > 0 && index < vertices.Count - 1) return vertices[index].Type is not null;
        return !CurvePointEditing.IsCurved(track, id);
    }

    private void SetPointStraight(CurveTrack track, Guid id, bool straight)
    {
        if (IsStraightPoint(track, id) == straight) return;
        if (Edit(L.Get("editor.command.convertPoint"), () =>
        {
            var vertices = LegacyMode ? SliderControlEditing.Vertices(track) : [];
            int index = vertices.FindIndex(v => v.Id == id);
            if (LegacyMode && index > 0 && index < vertices.Count - 1)
                SliderControlEditing.ToggleBoundary(track, id);
            else CurvePointEditing.SetCurved(track, id, !straight);
        })) SelectAnchors(track, [id]);
    }

    private bool StraightenHitPoint(float x, float y)
    {
        if (!showTargets || tool is not (Tool.Select or Tool.Slider) || draftTrack != Guid.Empty
            || objectSelection.Count > 1 || SelectedTrack is not { } track) return false;
        var vertices = LegacyMode ? SliderControlEditing.Vertices(track) : track.Nodes.Select(n => new SliderVertex(n.Id, Point(n), null)).ToList();
        var hit = vertices.OrderBy(v => PointerDistance(v.Point, x, y)).ThenBy(v => v.Type is null ? 1 : 0).FirstOrDefault(v => Near(v.Point, x, y, 8));
        if (hit is null) return false;
        SelectAnchors(track, [hit.Id]);
        SetPointStraight(track, hit.Id, true);
        return true;
    }

    private void TogglePointCurve()
    {
        if (SelectedTrack is not { } track || anchorSelection.Count != 1 || draftTrack != Guid.Empty) return;
        SetPointStraight(track, selection, !IsStraightPoint(track, selection));
    }
}
