using System.Globalization;
using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private const string BeatmapSeedInput = "beatmapRandomizer.seed";
    private const float BeatmapContentHeight = 470;
    private const float BeatmapFooterHeight = 62;
    private float BeatmapViewportHeight => Math.Max(1, Math.Min(BeatmapContentHeight, beatmapBounds.Height - BeatmapFooterHeight));
    private Rect beatmapBounds, beatmapStrengthBounds;
    private float beatmapScroll;
    private bool beatmapDragging, beatmapSeedFocused;
    private string beatmapSeed = "";
    private MapDocument? beatmapOwner;
    private BeatmapRandomizerSettings? beatmapSaved;
    private BeatmapRandomizerSettings beatmapDraft = new();
    private sealed record BeatmapPreview(MapDocument? Source, BeatmapRandomizerSettings Settings, OsuWriteResult? Output);
    private Task<BeatmapPreview>? beatmapJob;
    private BeatmapPreview? beatmapPreview;
    private bool BeatmapPanelVisible => PanelVisible(DockPanel.BeatmapRandomizer);
    private bool BeatmapDockEditing => DockContentInputAvailable && BeatmapPanelVisible && ReferenceEquals(beatmapOwner, Document);
    private bool BeatmapSeedFocused => beatmapSeedFocused && BeatmapDockEditing && !notesLocked;
    private bool BeatmapChanged => beatmapDraft != (beatmapSaved ?? DefaultRandomizer);
    private static readonly BeatmapRandomizerSettings DefaultRandomizer = new();
    private bool ValidBeatmapSeed => int.TryParse(beatmapSeed, NumberStyles.Integer, CultureInfo.InvariantCulture, out _);
    private bool BeatmapPreviewCurrent => beatmapPreview is { } preview && ReferenceEquals(preview.Source, convertedSnapshot)
        && preview.Settings == beatmapDraft && !contentDragPreview && draftBaseConversion is null && !deferredConversion;
    private OsuWriteResult? CanvasOutput => BeatmapPreviewCurrent ? beatmapPreview!.Output ?? playableExport : playableExport;
    private IReadOnlyList<ConvertedCatchObject> CanvasObjects => BeatmapPreviewCurrent && beatmapPreview!.Output is { } output
        ? output.PlayableObjects : playableObjects;

    private BeatmapRandomizerSettings? CanvasRandomizer => BeatmapPreviewCurrent ? beatmapDraft : Document.BeatmapRandomizer;
    private OsuWriteResult? AuthoredExport => playableExport?.BeforeRandomization ?? playableExport;
    private IReadOnlyList<ConvertedCatchObject> AuthoredObjects => contentDragPreview && Document.BeatmapRandomizer is { Active: true }
        ? conversion!.Objects : playableExport?.BeforeRandomization?.PlayableObjects ?? playableObjects;
    private IReadOnlyList<ConvertedCatchObject>? beatmapCanvasSource;
    private readonly Dictionary<(Guid, int), ConvertedCatchObject> beatmapOriginals = [];
    private HashSet<(Guid SourceId, int EventIndex)> beatmapHypers = [], beatmapOriginalHypers = [];

    private void RefreshBeatmapCanvas()
    {
        var objects = CanvasObjects;
        if (ReferenceEquals(beatmapCanvasSource, objects)) return;
        beatmapCanvasSource = objects;
        beatmapOriginals.Clear();
        beatmapOriginalHypers = [];
        placementSource = null;
        previewSource = null;
        beatmapHypers = ReferenceEquals(objects, playableObjects) ? hyperdashObjects
            : HyperDashCalculator.GetHyperDashStarts(objects, Document.CircleSize);
        if (CanvasRandomizer is not { Active: true }) return;
        var original = contentDragPreview || draftBaseConversion is not null
            ? conversion!.Objects : CanvasOutput?.BeforeRandomization?.PlayableObjects;
        if (original is null || original.Count != objects.Count) return;
        beatmapOriginalHypers = HyperDashCalculator.GetHyperDashStarts(original, Document.CircleSize);
        for (int i = 0; i < objects.Count; i++)
        {
            var item = objects[i];
            var before = original[i];
            if (before.SourceId == item.SourceId && before.EventIndex == item.EventIndex && Math.Abs(before.X - item.X) > .001)
                beatmapOriginals[(item.SourceId, item.EventIndex)] = before;
        }
    }

    internal void ShowBeatmapRandomizer()
    {
        AddDockPanel(DockPanel.BeatmapRandomizer, false);
        var group = PanelGroup(DockPanel.BeatmapRandomizer);
        group.Active = DockPanel.BeatmapRandomizer;
        group.Collapsed = false;
        menu = -1;
        contextItems.Clear();
    }

    private void ResetBeatmapDraft()
    {
        beatmapOwner = Document;
        beatmapSaved = Document.BeatmapRandomizer;
        beatmapDraft = beatmapSaved ?? DefaultRandomizer;
        beatmapSeed = beatmapDraft.Seed.ToString(CultureInfo.InvariantCulture);
        beatmapSeedFocused = beatmapDragging = false;
        beatmapPreview = null;
    }

    private void RetireBeatmapRandomizer()
    {
        if (beatmapJob is { } job)
        {
            retiredDifficultyWork.Add(job);
            _ = job.ContinueWith(t => { _ = t.Exception; }, TaskScheduler.Default);
        }
        beatmapJob = null;
        beatmapOwner = null;
        beatmapSaved = null;
        beatmapDraft = DefaultRandomizer;
        beatmapPreview = null;
        beatmapSeedFocused = beatmapDragging = false;
        beatmapScroll = 0;
    }

    private void PumpBeatmapRandomizer()
    {
        if (!BeatmapPanelVisible)
        {
            if (beatmapOwner is not null || beatmapJob is not null) RetireBeatmapRandomizer();
            return;
        }
        if (!ReferenceEquals(beatmapOwner, Document) || beatmapSaved != Document.BeatmapRandomizer)
            ResetBeatmapDraft();
        if (int.TryParse(beatmapSeed, NumberStyles.Integer, CultureInfo.InvariantCulture, out var seed) && seed != beatmapDraft.Seed)
            beatmapDraft = beatmapDraft with { Seed = seed };
        if (beatmapJob is { IsCompleted: true } job)
        {
            beatmapJob = null;
            var done = job.GetAwaiter().GetResult();
            if (ReferenceEquals(done.Source, convertedSnapshot) && done.Settings == beatmapDraft)
                beatmapPreview = done;
        }
        if (!ValidBeatmapSeed || !BeatmapChanged || notesLocked)
        {
            beatmapPreview = null;
            return;
        }
        if (BeatmapPreviewCurrent || contentDragPreview || history.HasActiveTransaction || deferredConversion || convertedSnapshot is null) return;
        if (!beatmapDraft.Active)
        {
            beatmapPreview = new(convertedSnapshot, beatmapDraft, playableExport?.BeforeRandomization ?? playableExport);
            return;
        }
        // Only one detached conversion runs at a time. Coalesce slider moves and discard obsolete results.
        if (beatmapJob is not null) return;
        var source = convertedSnapshot;
        var settings = beatmapDraft;
        bool compensate = compensateTinyDroplets;
        beatmapJob = Task.Run(() =>
        {
            var copy = source.DeepClone();
            copy.BeatmapRandomizer = settings;
            try
            {
                var result = OsuBeatmapWriter.Serialize(copy, compensate);
                return new BeatmapPreview(source, settings, result.ObjectSequenceMatches ? result : null);
            }
            catch (InvalidDataException) { return new BeatmapPreview(source, settings, null); }
        });
    }

    private void ApplyBeatmapRandomizer()
    {
        PumpBeatmapRandomizer();
        if (!BeatmapDockEditing || notesLocked || history.HasActiveTransaction || !ValidBeatmapSeed || !BeatmapChanged) return;
        if (beatmapDraft.Active && (!BeatmapPreviewCurrent || beatmapPreview!.Output is null)) return;
        if (Edit(L.Get("beatmapRandomizer.title"), () => Document.BeatmapRandomizer = beatmapDraft)) ResetBeatmapDraft();
    }

    private void CaptureBeatmapSelection()
    {
        var ids = ClipboardSelectedParentIds();
        ids.ExceptWith(Document.BananaShowers.Select(s => s.Id));
        if (ids.Count > 0) beatmapDraft = beatmapDraft with { Targets = ids.Order().ToArray() };
    }

    private void DrawBeatmapRandomizer(ICanvas c, Rect bounds)
    {
        beatmapBounds = bounds;
        if (bounds.Width < 10 || bounds.Height < 10) return;
        var viewport = bounds with { Height = BeatmapViewportHeight };
        beatmapScroll = Math.Clamp(beatmapScroll, 0, BeatmapContentHeight - viewport.Height);
        float x = bounds.X, y = bounds.Y - beatmapScroll, w = bounds.Width, half = (w - 6) / 2;
        bool editable = !notesLocked && !history.HasActiveTransaction;
        int firstHit = hits.Count;
        c.Clip(viewport);
        var settings = beatmapDraft;
        void Caption(string key, float at) => c.Text(L.Get(key), x, y + at, 12, Muted, w, true);
        Rect Row(float at) => new(x, y + at, w, 30);
        Rect Cell(float at, int col) => new(x + col * (half + 6), y + at, half, 30);
        ToggleSwitch(c, Row(2), L.Get("beatmapRandomizer.enabled"), settings.Enabled,
            () => beatmapDraft = settings with { Enabled = !settings.Enabled });
        c.Line(x, y + 40, bounds.Right, y + 40, Grid);
        Caption("nc.scope", 50);
        bool hasSelection = objectSelection.Count > 0 && objectSelection.Count > Document.BananaShowers.Count(s => objectSelection.Contains(s.Id))
            || selectedTrack != Guid.Empty;
        Button(c, Cell(72, 0), L.Get("beatmapRandomizer.all"), () => beatmapDraft = settings with { Targets = null },
            settings.Targets is null, editable);
        Button(c, Cell(72, 1), settings.Targets is null ? L.Get("beatmapRandomizer.useSelection")
            : L.Get("beatmapRandomizer.selected", settings.Targets.Length), CaptureBeatmapSelection,
            settings.Targets is not null, editable && hasSelection);
        Caption("beatmapRandomizer.distribution", 116);
        foreach (var distribution in Enum.GetValues<RandomizerDistribution>())
        {
            int i = (int)distribution;
            Button(c, Cell(138 + i / 2 * 36, i % 2), L.Get("beatmapRandomizer." + distribution),
                () => beatmapDraft = settings with { Distribution = distribution }, settings.Distribution == distribution, editable);
        }
        Caption("song.RandomizeDropletStrength", 218);
        string value = Number(settings.Strength);
        c.Text(value, bounds.Right - c.MeasureText(value, 12, true) - 2, y + 218, 12, Accent, w, true);
        beatmapStrengthBounds = new(x + 8, y + 238, Math.Max(1, w - 16), 22);
        float position = beatmapStrengthBounds.X + (float)(settings.Strength / 100) * beatmapStrengthBounds.Width;
        c.Line(beatmapStrengthBounds.X, y + 249, beatmapStrengthBounds.Right, y + 249, Grid, 4);
        c.Line(beatmapStrengthBounds.X, y + 249, position, y + 249, Accent, 4);
        c.Circle(position, y + 249, 7, Accent);
        Caption("song.RandomizeDropletSeed", 273);
        float reroll = Math.Min(w * .42f, 104);
        var box = new Rect(x, y + 294, w - reroll - 6, 30);
        c.Fill(box, Surface, 4);
        c.Stroke(box, !ValidBeatmapSeed ? Error : BeatmapSeedFocused ? Accent : Grid, radius: 4);
        DrawInputText(c, new(box.X + 8, box.Y + 6, box.Width - 16, 20), beatmapSeed, 13, BeatmapSeedFocused, BeatmapSeedInput);
        hits.Add(new(box, () => { beatmapSeedFocused = true; FocusInput(BeatmapSeedInput, beatmapSeed, mouseX); }, editable));
        Button(c, new(bounds.Right - reroll, box.Y, reroll, 30), L.Get("beatmapRandomizer.reroll"), () =>
        {
            int seed;
            do seed = Random.Shared.Next(); while (seed == settings.Seed);
            beatmapSeed = seed.ToString(CultureInfo.InvariantCulture);
        }, enabled: editable);
        Caption("collab.slider", 338);
        Button(c, Cell(360, 0), L.Get("beatmapRandomizer.Ignore"), () => beatmapDraft = settings with { Sliders = RandomizerSliders.Ignore },
            settings.Sliders == RandomizerSliders.Ignore, editable);
        Button(c, Cell(360, 1), L.Get("beatmapRandomizer.Translate"), () => beatmapDraft = settings with { Sliders = RandomizerSliders.Translate },
            settings.Sliders == RandomizerSliders.Translate, editable);
        Button(c, Row(396), L.Get("beatmapRandomizer.Individual"), () => beatmapDraft = settings with { Sliders = RandomizerSliders.Individual },
            settings.Sliders == RandomizerSliders.Individual, editable);
        ToggleSwitch(c, Row(434), L.Get("beatmapRandomizer.preserve"), settings.PreserveHyperdashes,
            () => beatmapDraft = settings with { PreserveHyperdashes = !settings.PreserveHyperdashes });
        c.Unclip();
        for (int i = hits.Count - 1; i >= firstHit; i--)
        {
            if (hits[i].Bounds.Y < viewport.Y || hits[i].Bounds.Bottom > viewport.Bottom) hits.RemoveAt(i);
            else if (!editable) hits[i] = hits[i] with { Enabled = false };
        }
        if (BeatmapContentHeight > viewport.Height)
        {
            float thumb = Math.Max(20, viewport.Height * viewport.Height / BeatmapContentHeight);
            c.Fill(new(viewport.Right + 5, viewport.Y + beatmapScroll / (BeatmapContentHeight - viewport.Height) * (viewport.Height - thumb), 3, thumb), Muted, 1);
        }
        bool pending = BeatmapChanged && settings.Active && !BeatmapPreviewCurrent;
        bool failed = BeatmapPreviewCurrent && settings.Active && beatmapPreview!.Output is null;
        string status = notesLocked ? L.Get("assist.locked") : !ValidBeatmapSeed ? L.Get("randomize.invalid")
            : pending ? L.Get("browser.loading") : failed ? L.Get("core.conversion.incomplete")
            : settings.Active && CanvasOutput is { } output ? L.Get("beatmapRandomizer.constrained", output.RandomizerConstrained) : "";
        c.Line(x, viewport.Bottom, bounds.Right, viewport.Bottom, Grid);
        c.Text(status, x, viewport.Bottom + 6, 11, failed || !ValidBeatmapSeed ? Error : Muted, w);
        float buttons = viewport.Bottom - y + 26;
        Button(c, Cell(buttons, 0), L.Get("library.apply"), ApplyBeatmapRandomizer, true,
            editable && ValidBeatmapSeed && BeatmapChanged && !pending && !failed);
        Button(c, Cell(buttons, 1), L.Get("browser.cancel"), ResetBeatmapDraft, enabled: BeatmapChanged || !ValidBeatmapSeed);
    }

    private bool BeatmapDockPointer(float x, float y, int button)
    {
        if (!BeatmapDockEditing || menu >= 0 || contextItems.Count > 0) return false;
        beatmapSeedFocused = false;
        if (!beatmapBounds.Contains(x, y)) return false;
        if (button != 0 || notesLocked || history.HasActiveTransaction) return true;
        if (y < beatmapBounds.Y + BeatmapViewportHeight && beatmapStrengthBounds.Contains(x, y))
        {
            beatmapDragging = true;
            MoveBeatmapStrength(x);
            return true;
        }
        for (int i = hits.Count - 1; i >= 0; i--)
            if (hits[i].Bounds.Contains(x, y)) { if (hits[i].Enabled) hits[i].Action(); return true; }
        return true;
    }

    private void MoveBeatmapStrength(float x)
        => beatmapDraft = beatmapDraft with { Strength = Math.Round(Math.Clamp((x - beatmapStrengthBounds.X) / beatmapStrengthBounds.Width, 0, 1) * 100, 1) };

    private void BeatmapSeedText(string text)
        => beatmapSeed = InsertInput(BeatmapSeedInput, beatmapSeed, new string(text.Where(c => char.IsAsciiDigit(c) || c is '-' or '+').ToArray()), 16);
}
