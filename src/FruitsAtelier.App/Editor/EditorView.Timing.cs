using System.Globalization;
using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    public bool TimingPageVisible { get; private set; }
    public bool TimingSetupVisible { get; private set; }
    public Action? RequestPasteTiming { get; set; }
    public Action? RequestTimingSampleHelp { get; set; }
    public int TimingInputSession { get; private set; }
    private sealed record TimingEntry(int Id, TimingPoint? Original, TimingPoint Point)
    {
        public TimingPoint? Baseline { get; init; }
        public int SourceIndex { get; init; } = -1;
        public bool Derived { get; init; }
        public bool SvOnly { get; init; }
    }
    private readonly List<TimingEntry> timingEntries = [];
    private readonly HashSet<int> timingSelected = [];
    private readonly Stack<TimingEntry[]> timingUndo = [], timingRedo = [];
    private int timingTab, timingFilter, timingScroll, timingAnchor, timingCursor, timingNextId, timingSnap = 4, timingSort;
    private double timingShiftMs;
    private (int Moved, int Conflicts)? timingGreenResult;
    private bool timingScale, timingResnap, timingLengths, timingBookmarks, timingMoveNotes, timingMoveMarkers, metronomeEnabled = true;
    private string timingField = "", timingText = "", timingInitialText = "", timingError = "", timingCommand = "";
    private Action<double>? timingFieldApply;
    private readonly List<(string Key, Rect Bounds, string Value, Action<double> Apply)> timingFields = [];
    private Rect timingListBounds;
    private bool timingScrollDragging;
    private float timingScrollGrab;
    internal (Rect Track, Rect Thumb, int Maximum) TimingScrollbar
    {
        get
        {
            int count = VisibleTimingEntries().Length;
            int capacity = Math.Max(1, (int)((timingListBounds.Height - 34 * TimingRowScale) / (28 * TimingRowScale)));
            var track = new Rect(timingListBounds.Right - 9 * TimingRowScale, timingListBounds.Y + 34 * TimingRowScale, 9 * TimingRowScale, Math.Max(0, timingListBounds.Height - 34 * TimingRowScale));
            int maximum = Math.Max(0, count - capacity);
            float h = maximum == 0 ? track.Height : Math.Min(track.Height, Math.Max(12 * TimingRowScale, track.Height * capacity / count));
            return (track, new(track.X, track.Y + (track.Height - h) * Math.Clamp(timingScroll, 0, maximum) / Math.Max(1, maximum), track.Width, h), maximum);
        }
    }
    private Rect timingVolumeTrack;
    private TimingEntry[]? timingVolumeStart;
    private float timingVolumeStartX;
    private bool timingVolumeMoved;
    internal IReadOnlyList<(string Key, Rect Bounds, string Value, Action<double> Apply)> TimingFields => timingFields;
    internal Rect TimingSliderVelocityLinkBounds { get; private set; }
    private sealed record SliderMultiplierValidation(double Value, OsuWriteResult? Output, string? Error);
    private Task<SliderMultiplierValidation>? sliderMultiplierValidation;
    private MapDocument? sliderMultiplierValidationSnapshot;
    private EditorHistory? sliderMultiplierValidationOwner;
    private bool sliderMultiplierValidationText, sliderMultiplierValidationCompensation;
    private double? sliderMultiplierDraft;
    private long sliderMultiplierDeadline, sliderMultiplierVersion, sliderMultiplierWorkerVersion;
    internal Func<long> SliderMultiplierClock { get; set; } = () => Environment.TickCount64;
    private double DisplaySliderMultiplier => ReferenceEquals(history, sliderMultiplierValidationOwner)
        ? sliderMultiplierDraft ?? Document.EffectiveSliderMultiplier : Document.EffectiveSliderMultiplier;
    public bool SliderMultiplierValidationBusy => sliderMultiplierDraft is not null || sliderMultiplierValidation is not null;
    private readonly List<double> timingTaps = [];
    private int timingTapFirstIndex;
    private bool timingTapHeld;
    private TimingPoint? timingResetPoint;
    private MapDocument? timingResetDocument;
    private bool timingPointerShift;
    private bool panelMenuOpen, timingSnapDragging;
    private Rect panelMenuBounds, timingSnapDragBounds;
    private bool timingSnapSetup;
    private bool timingSetupFocused, timingWindowDragging;
    private TimingPoint[] timingSetupSource = [];
    private double timingSetupSourceSv, timingSetupSourceEffectiveSv;
    private bool timingSetupUsesExport;
    private (float X, float Y)? timingWindowPosition;
    private (float X, float Y) timingWindowGrab;
    private int timingHitStart, timingHitEnd;
    private readonly List<(string Key, Rect Bounds, string Value, Action<double> Apply)> timingWindowFields = [], timingBackgroundFields = [];
    private bool TimingModal => timingCommand.Length > 0;
    private bool TimingSetupInputAvailable => TimingSetupVisible && !SongSetupVisible && !VolumeDialogVisible
        && !StreamDialogVisible && !MergeDialogVisible && !TimeJumpVisible && !SliderDialogVisible && !ExportVisible
        && !librarySettingsOpen && !HitsoundCopierVisible && !RotationVisible && !BananaEditVisible;
    private bool TimingWindowContains(float x, float y) => TimingSetupInputAvailable && menu < 0
        && contextItems.Count == 0 && !panelMenuOpen && TimingSetupBounds.Contains(x, y);
    internal Rect TimingSetupBounds => new(
        Math.Clamp(timingWindowPosition?.X ?? (width - Math.Min(1000, width - 24)) / 2, 0, Math.Max(0, width - Math.Min(1000, width - 24) * (TimingModal ? 1 : timingWindowScale))),
        Math.Clamp(timingWindowPosition?.Y ?? (height - Math.Min(680, height - 24)) / 2, 0, Math.Max(0, height - Math.Min(680, height - 24) * (TimingModal ? 1 : timingWindowScale))),
        Math.Min(1000, width - 24) * (TimingModal ? 1 : timingWindowScale), Math.Min(680, height - 24) * (TimingModal ? 1 : timingWindowScale));

    internal void OpenTimingSetup()
    {
        if (!HasEditorProject || LibraryVisible || IsTestplaying || !PrepareFileOperation()) return;
        if (AudioPlaying) RequestPausePlayback?.Invoke();
        TimingSetupVisible = timingSetupFocused = true; timingCommand = timingField = timingError = "";
        timingSetupSource = Document.TimingPoints.Select(TimingEditing.Copy).ToArray();
        timingSetupSourceSv = Document.SliderMultiplier; timingSetupSourceEffectiveSv = Document.EffectiveSliderMultiplier;
        timingEntries.Clear(); timingSelected.Clear(); timingUndo.Clear(); timingRedo.Clear();
        timingNextId = 0; timingTab = timingFilter = timingScroll = timingSort = 0; timingShiftMs = 0;
        timingGreenResult = null;
        // The experimental preference can change while this timing draft is open.
        timingSetupUsesExport = showTimingSv || UseAspireBpm;
        RefreshDisplayedTiming();
        var sourceRows = Document.TimingPoints.Select((p, i) => (Point: p, Index: i))
            .GroupBy(item => (Time: item.Point.TimeMs, item.Point.Uninherited))
            .ToDictionary(g => g.Key, g => new Queue<int>(g.Select(item => item.Index)));
        foreach (var point in displayedTiming)
        {
            int sourceIndex = sourceRows.TryGetValue((point.TimeMs, point.Uninherited), out var rows) && rows.Count > 0 ? rows.Dequeue() : -1;
            timingEntries.Add(CreateTimingEntry(point, sourceIndex));
        }
        timingDisplayOriginals = timingEntries.Where(e => e.SourceIndex >= 0).Select(e => e.SourceIndex).ToHashSet();
        var active = TimingEditing.Current(Document, playhead);
        int index = active is null ? -1 : showTimingSv ? timingEntries.FindLastIndex(e => e.Point.TimeMs <= playhead)
            : timingEntries.FindIndex(e => e.SourceIndex == Document.TimingPoints.IndexOf(active));
        timingCursor = timingAnchor = index;
        if (index >= 0) timingSelected.Add(index);
        timingScroll = Math.Max(0, Array.FindIndex(VisibleTimingEntries(), e => e.Id == index) - 3);
        timingSnap = divisor; timingScale = timingResnap = timingLengths = timingBookmarks = false;
        TimingInputSession++; hits.Clear(); fields.Clear();
    }

    private void CloseTimingSetup()
    {
        timingCopiedAt = null; timingCopiedPainted = 0;
        if (timingContextMenu) { contextItems.Clear(); timingContextMenu = false; }
        if (TimingModal) ResetHitsounds();
        timingVolumeStart = null; timingSetupSource = [];
        timingScrollDragging = timingWindowDragging = timingSetupFocused = false;
        TimingSetupVisible = false; timingCommand = timingField = timingError = "";
        timingFieldApply = null; timingFields.Clear(); timingWindowFields.Clear(); timingBackgroundFields.Clear();
        hits.Clear(); fields.Clear(); TimingInputSession++;
    }

    private void ShowTimingPage(bool visible)
    {
        if (!CommitCollaborationField()) return;
        if (!PrepareFileOperation()) return;
        dockPressed = null; dockDragging = false;
        HitsoundingPageVisible = false;
        TimingPageVisible = visible; panelMenuOpen = false; timingField = timingError = ""; timingTaps.Clear();
        ResetHitsounds(); timingTapHeld = false; SaveMapPanel();
    }

    private TimingEntry[] TimingSnapshot() => timingEntries.Select(e => e with { Point = TimingEditing.Copy(e.Point) }).ToArray();
    private void ChangeTimingDraft(Action action)
    {
        var before = TimingSnapshot();
        try { action(); timingUndo.Push(before); timingRedo.Clear(); timingError = ""; timingGreenResult = null; }
        catch (Exception ex) when (ex is ArgumentException or InvalidDataException)
        { timingEntries.Clear(); timingEntries.AddRange(before); timingError = ex.Message; }
    }

    private TimingEntry[] VisibleTimingEntries()
    {
        var entries = timingEntries.Where(e => timingFilter == 0 || e.Point.Uninherited == (timingFilter == 1));
        return (timingSort == 0 ? entries.OrderBy(e => e.Point.TimeMs)
            : entries.OrderBy(e => timingSort == 1 ? e.Point.Volume : -e.Point.Volume).ThenBy(e => e.Point.TimeMs))
            .ThenBy(e => e.Point.SourceOrder).ThenBy(e => e.Id).ToArray();
    }

    private void ShiftSelectedTiming(double amount)
    {
        ChangeTimingDraft(() =>
        {
            if (!double.IsFinite(amount)) throw new ArgumentException(L.Get("editor.error.finiteNumberRequired"));
            var selected = timingEntries.Where(e => timingSelected.Contains(e.Id) && TimingStructureEditable(e)).ToArray();
            var values = selected.Select(e => e.Point.Uninherited ? e.Point.TimeMs + amount : Math.Truncate(e.Point.TimeMs + amount)).ToArray();
            if (values.Any(v => !double.IsFinite(v) || Math.Abs(v) > int.MaxValue)) throw new ArgumentException(L.Get("timing.range"));
            for (int i = 0; i < selected.Length; i++) selected[i].Point.TimeMs = values[i];
        });
    }

    private void ResnapGreenLines(bool selectedOnly)
    {
        var map = Document;
        HashSet<TimingPoint>? selected = null;
        if (selectedOnly)
        {
            map = new MapDocument { BeatLengthMs = Document.BeatLengthMs, TimingOffsetMs = Document.TimingOffsetMs };
            map.TimingPoints.AddRange(timingEntries.Where(e => !e.Derived).Select(e => e.Point));
            // Export-only BPM rows can hide an authored red point. Snap against the draft's authoring grid.
            if (timingSetupUsesExport)
                map.TimingPoints.AddRange(timingSetupSource.Where((_, i) => !timingDisplayOriginals.Contains(i)));
            selected = timingEntries.Where(e => timingSelected.Contains(e.Id) && TimingStructureEditable(e))
                .Select(e => e.Point).ToHashSet();
        }
        else if (showTimingSv && timingSvLocked)
        {
            var locked = svOnlyTiming.Select(p => p.TimeMs).ToHashSet();
            selected = map.TimingPoints.Where(p => !locked.Contains(p.TimeMs)).ToHashSet();
        }

        var (moves, conflicts) = TimingEditing.PlanGreenResnap(map, selectedOnly ? timingSnap : divisor, selected);
        void Move()
        {
            foreach (var (point, time) in moves) point.TimeMs = time;
        }
        if (selectedOnly)
        {
            if (moves.Count > 0) ChangeTimingDraft(Move);
            timingGreenResult = (moves.Count, conflicts);
            return;
        }
        if (moves.Count > 0 && !Edit(L.Get("timing.resnapAllGreens"), () =>
        {
            Move();
            TimingEditing.Validate(Document);
        })) return;
        StatusMessage = L.Get("timing.greenResnapResult", moves.Count, conflicts);
    }

    private void TimingDraftUndo(bool redo)
    {
        var from = redo ? timingRedo : timingUndo; var to = redo ? timingUndo : timingRedo;
        if (!from.TryPop(out var snapshot)) return;
        timingGreenResult = null;
        to.Push(TimingSnapshot()); timingEntries.Clear(); timingEntries.AddRange(snapshot);
        timingSelected.RemoveWhere(id => !timingEntries.Any(e => e.Id == id));
    }

    private void SelectTimingEntry(int id, bool ctrl, bool shift)
    {
        if (!CommitTimingField()) return;
        var visible = VisibleTimingEntries();
        if (shift)
        {
            int first = Array.FindIndex(visible, e => e.Id == timingAnchor), last = Array.FindIndex(visible, e => e.Id == id);
            if (!ctrl) timingSelected.Clear();
            if (first < 0) first = last;
            for (int i = Math.Min(first, last); i <= Math.Max(first, last); i++) timingSelected.Add(visible[i].Id);
        }
        else
        {
            if (!ctrl) timingSelected.Clear();
            if (!timingSelected.Add(id) && ctrl) timingSelected.Remove(id);
            timingAnchor = id;
        }
        TimingInputSession++;
        timingCursor = id;
    }

    private void AddTimingPoint(bool inherited)
    {
        if (!TimingSetupVisible) OpenTimingSetup();
        if (!TimingSetupVisible || !CommitTimingField()) return;
        if (inherited) timingTab = 1;
        ChangeTimingDraft(() =>
        {
            var map = Document.DeepClone(); map.TimingPoints.Clear(); map.TimingPoints.AddRange(timingEntries.Select(e => e.Point));
            var point = TimingEditing.Create(map, playhead, inherited);
            point.SourceOrder = timingEntries.Select(e => e.Point.SourceOrder).Where(v => v < int.MaxValue).DefaultIfEmpty(-1).Max() + 1;
            int id = timingNextId++;
            timingEntries.Add(new(id, null, point)); timingSelected.Clear(); timingSelected.Add(id); timingAnchor = timingCursor = id;
            timingFilter = 0;
            timingScroll = Math.Max(0, Array.FindIndex(VisibleTimingEntries(), e => e.Id == id) - 3);
        });
    }

    private void DeleteTimingPoints()
    {
        if (!CommitTimingField()) return;
        var first = timingEntries.Where(e => e.Point.Uninherited).OrderBy(e => e.Point.TimeMs).ThenBy(e => e.Point.SourceOrder).FirstOrDefault();
        ChangeTimingDraft(() => timingEntries.RemoveAll(e => timingSelected.Contains(e.Id) && e != first && TimingStructureEditable(e)));
        timingSelected.RemoveWhere(id => !timingEntries.Any(e => e.Id == id));
    }

    private void DeleteCurrentTiming()
    {
        var point = TimingEditing.Current(Document, playhead);
        var first = Document.TimingPoints.Where(p => p.Uninherited).OrderBy(p => p.TimeMs).ThenBy(p => p.SourceOrder).FirstOrDefault();
        if (point is null || point == first || timingSvLocked && svOnlyTiming.Contains(point)) { StatusMessage = L.Get("timing.keepFirst"); return; }
        Edit(L.Get("timing.delete"), () => Document.TimingPoints.Remove(point));
    }

    private static bool SameTimingSource(TimingPoint a, TimingPoint b) => a.TimeMs == b.TimeMs
        && a.BeatLengthMs.Equals(b.BeatLengthMs) && a.Meter == b.Meter && a.SampleSet == b.SampleSet
        && a.SampleIndex == b.SampleIndex && a.Volume == b.Volume && a.Effects == b.Effects
        && a.Uninherited == b.Uninherited && a.SourceOrder == b.SourceOrder && a.OriginalLine == b.OriginalLine;

    private void ApplyTimingSetup()
    {
        if (!CommitTimingField()) return;
        if (Document.SliderMultiplier != timingSetupSourceSv || Document.EffectiveSliderMultiplier != timingSetupSourceEffectiveSv
            || timingSetupSource.Length != Document.TimingPoints.Count
            || timingSetupSource.Where((p, i) => !SameTimingSource(p, Document.TimingPoints[i])).Any())
        { timingError = L.Get("timing.sourceChanged"); return; }
        var pairs = timingEntries.Where(e => e.Original is not null).Select(e => (e.Original!, e.Point)).ToArray();
        if (!Edit(L.Get("timing.edit"), () =>
        {
            if (timingSetupUsesExport) ApplyDisplayedTiming();
            else
            {
                foreach (var e in timingEntries.Where(e => !e.Point.Uninherited && e.Baseline is not null && e.Point.BeatLengthMs != e.Baseline.BeatLengthMs))
                    ApplyTimingSvToSliders(e.Baseline!.TimeMs, -100 / e.Point.BeatLengthMs * Document.SliderMultiplier / Document.EffectiveSliderMultiplier);
                TimingEditing.Apply(Document, timingEntries.Select(e => e.Point).ToArray(), pairs,
                    new(timingScale, timingResnap, timingLengths, timingBookmarks, timingSnap));
            }
        }, allowTimingSv: !timingSvLocked))
        { timingError = StatusMessage; return; }
        CloseTimingSetup(); ResetHitsounds();
    }

    private void SetTimingValues(string key, double value)
    {
        if (!double.IsFinite(value)) throw new ArgumentException(L.Get("editor.error.finiteNumberRequired"));
        if (key == "offset" && Math.Abs(value) > int.MaxValue || key == "bpm" && (value < 1 || value > 10000)
            || key == "meter" && (value < 1 || value > 64 || value != Math.Truncate(value))
            || key == "sv" && (value < .1 || value > 10)
            || key == "volume" && (value < 0 || value > 100)
            || key == "index" && (value < 0 || value > 10000 || value != Math.Truncate(value)))
            throw new ArgumentException(L.Get("timing.range"));
        ChangeTimingDraft(() =>
        {
            foreach (var entry in timingEntries.Where(e => timingSelected.Contains(e.Id)))
            {
                if (showTimingSv && timingSvLocked && entry.SvOnly) continue;
                var p = entry.Point;
                switch (key)
                {
                    case "sv" when !p.Uninherited && !timingSvLocked: p.BeatLengthMs = -100 / value; break;
                    case "offset" when TimingStructureEditable(entry): p.TimeMs = p.Uninherited ? TimingPageValue(key, value) : Math.Truncate(value); break;
                    case "bpm" when p.Uninherited: p.BeatLengthMs = 60000 / TimingPageValue(key, value); break;
                    case "meter" when p.Uninherited: p.Meter = (int)value; break;
                    case "volume": p.Volume = (int)Math.Round(value); break;
                    case "index": p.SampleIndex = (int)value; break;
                    case "bank": p.SampleSet = (int)value; break;
                    case "kiai": p.Effects = (p.Effects & ~1) | (int)value; break;
                }
            }
        });
    }

    private void ToggleTimingInheritance()
    {
        if (!CommitTimingField()) return;
        var selected = timingEntries.Where(e => timingSelected.Contains(e.Id)).ToArray();
        bool inherited = selected.Any(e => e.Point.Uninherited);
        var first = timingEntries.Where(e => e.Point.Uninherited).OrderBy(e => e.Point.TimeMs).FirstOrDefault();
        ChangeTimingDraft(() =>
        {
            var map = Document.DeepClone(); map.TimingPoints.Clear(); map.TimingPoints.AddRange(timingEntries.Select(e => TimingEditing.Copy(e.Point)));
            foreach (var entry in selected)
            {
                if (inherited && entry == first || !TimingStructureEditable(entry) || timingSvLocked && !entry.Point.Uninherited) continue;
                var replacement = TimingEditing.Create(map, entry.Point.TimeMs, inherited);
                entry.Point.Uninherited = !inherited;
                if (inherited) entry.Point.TimeMs = Math.Truncate(entry.Point.TimeMs);
                entry.Point.BeatLengthMs = replacement.BeatLengthMs;
            }
        });
    }

    private void TimingNumber(ICanvas c, string key, Rect box, string value, Action<double> apply, Func<double>? read = null, bool enabled = true)
    {
        var full = box;
        bool stepper = !key.StartsWith("page.", StringComparison.Ordinal) && key is not ("move" or "volume" or "index" or "shift");
        if (stepper) box = new(box.X + 26, box.Y, box.Width - 52, box.Height);
        if (enabled) timingFields.Add((key, box, value, apply));
        if (!key.StartsWith("page.", StringComparison.Ordinal)) c.Fill(box, Surface, 4);
        if (!key.StartsWith("page.", StringComparison.Ordinal) || timingField == key) c.Stroke(box, timingField == key ? Accent : Grid, radius: 4);
        DrawInputText(c, new(box.X + 8, box.Y + (box.Height - 20) / 2, box.Width - 16, 20), timingField == key ? timingText : value, 13, enabled && timingField == key, "timing:" + key, centered: stepper || key.StartsWith("page.", StringComparison.Ordinal));
        if (!enabled) { c.Fill(full, Background, opacity: .55f); return; }
        hits.Add(new(box, () =>
        {
            if (!CommitTimingField()) return;
            timingField = key; timingText = timingInitialText = value; timingFieldApply = apply;
            SelectInput("timing:" + key, timingText); TimingInputSession++;
        }, true));
        if (stepper)
        {
            void Step(int direction)
            {
                string current = timingField == key ? timingText : value;
                if (!CommitTimingField()) return;
                if (key == "offset")
                {
                    ShiftSelectedTiming((placementCtrl ? 1 : timingPointerShift ? 10 : 2) * direction);
                    return;
                }
                double number;
                if (read is not null) number = read();
                else if (!double.TryParse(current, NumberStyles.Float, CultureInfo.InvariantCulture, out number)) return;
                double step = key == "bpm" ? placementCtrl ? .25 : timingPointerShift ? 5 : 1 : key == "offset" ? placementCtrl ? 1 : timingPointerShift ? 10 : 2 : 1;
                try { apply(number + step * direction); } catch (ArgumentException ex) { timingError = ex.Message; }
            }
            TimingButton(c, new(full.X, full.Y, 24, full.Height), "‹", () => Step(-1), flatArrow: true);
            TimingButton(c, new(full.Right - 24, full.Y, 24, full.Height), "›", () => Step(1), flatArrow: true);
        }
    }

    private bool CommitTimingField()
    {
        if (timingField.Length == 0) return true;
        if (!double.TryParse(timingText, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || !double.IsFinite(value))
        { timingError = L.Get("editor.error.finiteNumberRequired"); return false; }
        try
        {
            if (!double.TryParse(timingInitialText, NumberStyles.Float, CultureInfo.InvariantCulture, out double initial) || value != initial)
                timingFieldApply?.Invoke(value);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidDataException) { timingError = ex.Message; return false; }
        timingField = ""; timingFieldApply = null; timingError = ""; TimingInputSession++; return true;
    }

    public void PasteTimingText(string text, int session)
    {
        if (session != TimingInputSession || !TimingModal && !TimingSetupVisible && !TimingPageVisible) return;
        if (timingField.Length > 0)
        {
            timingText = InsertInput("timing:" + timingField, timingText,
                new string(text.Where(c => char.IsAsciiDigit(c) || c is '.' or '-' or '+' or 'e' or 'E').ToArray()), 30); return;
        }
        if (!TimingSetupVisible) return;
        try
        {
            var points = TimingEditing.Parse(text);
            var clipboardTiming = new TimingMap.Lookup(showTimingSv && playableExport is not null ? playableExport.ReadBack : Document);
            foreach (var point in points.Where(p => !p.Uninherited))
            {
                point.TimeMs = Math.Truncate(point.TimeMs);
                if (timingSvLocked) point.BeatLengthMs = -100 / clipboardTiming.At(point.TimeMs).SliderVelocityMultiplier
                    * (showTimingSv ? 1 : Document.SliderMultiplier / Document.EffectiveSliderMultiplier);
            }
            ChangeTimingDraft(() =>
            {
                timingSelected.Clear();
                int order = timingEntries.Select(e => e.Point.SourceOrder).Where(v => v < int.MaxValue).DefaultIfEmpty(-1).Max() + 1;
                foreach (var point in points)
                {
                    point.SourceOrder = order++; int id = timingNextId++;
                    timingEntries.Add(new(id, null, point)); timingSelected.Add(id); timingAnchor = timingCursor = id;
                }
                timingFilter = 0;
            });
        }
        catch (ArgumentException ex) { timingError = ex.Message; }
    }

    private bool TimingKey(int key, bool ctrl, bool shift)
    {
        if (!TimingModal && !(TimingSetupInputAvailable && timingSetupFocused) && !TimingPageVisible) return false;
        if (TimingSetupVisible && !timingSetupFocused && !TimingPageVisible) return false;
        if (timingContextMenu && contextItems.Count > 0)
        {
            contextItems.Clear(); timingContextMenu = false;
            if (key == 27) return true;
        }
        if (timingField.Length > 0)
        {
            if (key == 27) { timingField = timingError = ""; TimingInputSession++; return true; }
            if (key is 13 or 9)
            {
                int index = timingFields.FindIndex(f => f.Key == timingField);
                if (CommitTimingField() && key == 9 && timingFields.Count > 0)
                {
                    var next = timingFields[(index + (shift ? timingFields.Count - 1 : 1)) % timingFields.Count];
                    timingField = next.Key; timingText = timingInitialText = next.Value; timingFieldApply = next.Apply; SelectInput("timing:" + timingField, timingText);
                }
                return true;
            }
            InputKey("timing:" + timingField, ref timingText, key, ctrl, shift, 30, RequestPasteTiming); return true;
        }
        if (!TimingModal && timingCommand.Length == 0 && ctrl && !altHeld)
        {
            if (key == 66)
            {
                int time = (int)Math.Clamp(Math.Round(playhead), 0, int.MaxValue);
                Edit(L.Get("timeline.bookmark"), () =>
                {
                    if (shift) OsuTimeline.RemoveNearestBookmark(Document, time); else OsuTimeline.AddBookmark(Document, time);
                });
                return true;
            }
            if (!shift && key is 37 or 39) { SeekBookmark(key == 39); return true; }
        }
        if (TimingSetupVisible && timingSetupFocused && !TimingModal)
        {
            if (altHeld) return true;
            if (ctrl && !shift && key == 65) { timingSelected.Clear(); foreach (var entry in VisibleTimingEntries()) timingSelected.Add(entry.Id); }
            else if (ctrl && !shift && key == 67) CopyTimingSelection();
            else if (ctrl && !shift && key == 88)
            { CopyTimingSelection(); DeleteTimingPoints(); }
            else if (ctrl && !shift && key == 86) RequestPasteTiming?.Invoke();
            else if (ctrl && key == 90) TimingDraftUndo(shift);
            else if (ctrl && !shift && key == 89) TimingDraftUndo(true);
            else if (ctrl && key == 80) AddTimingPoint(shift);
            else if (!shift && (key == 46 && !ctrl || ctrl && key == 73)) DeleteTimingPoints();
            else if (!ctrl && !shift && key == 27) CloseTimingSetup();
            else if (!ctrl && !shift && key == 13) ApplyTimingSetup();
            else if (key is 38 or 40 or 33 or 34 or 36 or 35)
            {
                var entries = VisibleTimingEntries(); if (entries.Length == 0) return true;
                int index = Array.FindIndex(entries, e => e.Id == timingCursor);
                index = key switch { 36 => 0, 35 => entries.Length - 1, _ => Math.Clamp(index + (key is 38 or 33 ? -1 : 1) * (key is 33 or 34 ? 8 : 1), 0, entries.Length - 1) };
                SelectTimingEntry(entries[index].Id, ctrl, shift); timingScroll = Math.Max(0, index - 3);
            }
            else if (!ctrl && key == 9 && timingFields.Count > 0)
            {
                var next = timingFields[0]; timingField = next.Key; timingText = timingInitialText = next.Value; timingFieldApply = next.Apply; SelectInput("timing:" + timingField, timingText);
            }
            return true;
        }
        if (timingCommand.Length > 0)
        { if (key == 27) CloseTimingSetup(); else if (key == 13) ApplyTimingCommand(); return true; }
        if (IsLazerEditing && (key is 37 or 38 or 39 or 40 || shift && key is >= 49 and <= 57)) return false;
        if (key == 84 && !ctrl && !shift) { if (!timingTapHeld) TapTiming(); timingTapHeld = true; return true; }
        if (key == 27 && panelMenuOpen) { panelMenuOpen = false; return true; }
        if (key == 27 && menu >= 0) { menu = -1; return true; }
        if (key == 27) { ShowLibrary(); return true; }
        if (key == 112) { ShowTimingPage(false); return true; }
        if (ctrl && altHeld && !shift && key == 69) return false;
        if (ctrl && shift && key is 37 or 39 or 73) return true;
        if (ctrl) return key is not (17 or 80 or 73 or 90 or 89 or 83 or 9 or 79 or 66 or 37 or 39 or 38 or 40 or 77);
        return key is not (17 or 32 or 67 or 88 or 90 or 86 or 35 or 36 or 37 or 38 or 39 or 40 or 114 or 115 or 116 or 117)
            && !(shift && key is >= 49 and <= 57);
    }

    private void TimingPointerDown(float x, float y, int button)
    {
        if (button == 2 && !TimingModal && TimingSetupVisible && timingListBounds.Contains(x, y))
        { RequestTimingContextMenu(x, y); return; }
        if (button != 0) return;
        if (!timingFields.Any(f => f.Key == timingField && f.Bounds.Contains(x, y)) && !CommitTimingField()) return;
        if (!TimingModal && TimingSetupVisible && timingSetupFocused && (TimingWindowCorner(x, y) != 0 || new Rect(TimingSetupBounds.X, TimingSetupBounds.Y, TimingSetupBounds.Width - 56 * timingWindowScale, 44 * timingWindowScale).Contains(x, y)))
        {
            timingWindowDragging = true; timingWindowCorner = TimingWindowCorner(x, y);
            timingWindowResizeStart = TimingSetupBounds; timingWindowResizePointer = (x, y);
            timingWindowGrab = (x - TimingSetupBounds.X, y - TimingSetupBounds.Y);
            return;
        }
        var scrollbar = TimingScrollbar;
        if (TimingSetupVisible && timingSetupFocused && scrollbar.Maximum > 0 && scrollbar.Track.Contains(x, y))
        {
            timingScrollDragging = true;
            timingScrollGrab = scrollbar.Thumb.Contains(x, y) ? y - scrollbar.Thumb.Y : scrollbar.Thumb.Height / 2;
            UpdateTimingScroll(y);
            return;
        }
        for (int i = !TimingModal && TimingSetupVisible && timingSetupFocused ? timingHitEnd - 1 : hits.Count - 1; i >= (!TimingModal && TimingSetupVisible && timingSetupFocused ? timingHitStart : 0); i--) if (hits[i].Bounds.Contains(x, y))
        { if (hits[i].Enabled) hits[i].Action(); return; }
    }

    private void BeginTimingVolumeDrag(Rect track)
    {
        if (!CommitTimingField()) return;
        timingVolumeTrack = track; timingVolumeStart = TimingSnapshot();
        timingVolumeStartX = mouseX; timingVolumeMoved = false;
        var selected = timingEntries.Where(e => timingSelected.Contains(e.Id) && (!showTimingSv || !timingSvLocked || !e.SvOnly)).ToArray();
        if (selected.Length == 0) return;
        float thumb = track.X + track.Width * selected[0].Point.Volume / 100;
        if (Math.Abs(mouseX - thumb) > 6)
            foreach (var entry in selected) entry.Point.Volume = Math.Clamp(entry.Point.Volume + Math.Sign(mouseX - thumb) * 5, 0, 100);
    }

    private void UpdateTimingScroll(float y)
    {
        var scrollbar = TimingScrollbar;
        float travel = scrollbar.Track.Height - scrollbar.Thumb.Height;
        timingScroll = travel <= 0 ? 0 : (int)Math.Round(Math.Clamp((y - scrollbar.Track.Y - timingScrollGrab) / travel, 0, 1) * scrollbar.Maximum);
    }

    private void UpdateTimingVolume(float x)
    {
        timingVolumeMoved |= Math.Abs(x - timingVolumeStartX) >= ContentDragThreshold;
        if (!timingVolumeMoved) return;
        int volume = (int)Math.Clamp(Math.Round((x - timingVolumeTrack.X) / timingVolumeTrack.Width * 100), 0, 100);
        foreach (var entry in timingEntries.Where(e => timingSelected.Contains(e.Id) && (!showTimingSv || !timingSvLocked || !e.SvOnly))) entry.Point.Volume = volume;
    }

    private void EndTimingVolume(bool cancel)
    {
        if (timingVolumeStart is not { } before) return;
        if (cancel) { timingEntries.Clear(); timingEntries.AddRange(before); }
        else { timingUndo.Push(before); timingRedo.Clear(); }
        timingVolumeStart = null;
    }

    private static double TimingPageValue(string key, double value) => key switch
    {
        "bpm" => Math.Round(value, 2, MidpointRounding.AwayFromZero),
        "offset" => Math.Round(value, MidpointRounding.AwayFromZero),
        _ => value
    };

    private void ChangeSliderMultiplier(double value)
    {
        if (!double.IsFinite(value) || value < SliderMultiplierEditing.Minimum || value > SliderMultiplierEditing.Maximum)
            throw new ArgumentException(L.Get("timing.sliderMultiplierRange"));
        if (value == DisplaySliderMultiplier) return;
        var currentExport = editorWriteCache.MultiplierBaseline(Document, compensateTinyDroplets);
        if (currentExport is not null)
        {
            try
            {
                SliderMultiplierEditing.CheckLimits(currentExport, value);
            }
            catch (InvalidDataException ex) { throw new ArgumentException(ex.Message, ex); }
        }
        sliderMultiplierVersion++;
        sliderMultiplierDraft = value == Document.EffectiveSliderMultiplier ? null : value;
        sliderMultiplierDeadline = SliderMultiplierClock() + 1000;
        if (!ReferenceEquals(sliderMultiplierValidationOwner, history)
            || sliderMultiplierValidationSnapshot?.ContentEquals(Document) != true)
            sliderMultiplierValidationSnapshot = Document.DeepClone();
        sliderMultiplierValidationOwner = history;
        sliderMultiplierValidationText = timingField == "page.sliderMultiplier";
        sliderMultiplierValidationCompensation = compensateTinyDroplets;
        if (sliderMultiplierDraft is null)
        { sliderMultiplierValidationSnapshot = null; sliderMultiplierValidationOwner = null; }
        timingError = "";
    }

    private void StartSliderMultiplierValidation()
    {
        if (sliderMultiplierDraft is not { } value || sliderMultiplierValidation is not null
            || SliderMultiplierClock() < sliderMultiplierDeadline) return;
        if (!ReferenceEquals(history, sliderMultiplierValidationOwner)
            || !sliderMultiplierValidationSnapshot!.ContentEquals(Document)
            || sliderMultiplierValidationCompensation != compensateTinyDroplets)
        {
            sliderMultiplierDraft = null; sliderMultiplierValidationSnapshot = null; sliderMultiplierValidationOwner = null;
            timingError = dsBaseError = L.Get("timing.sliderMultiplierChanged"); dsPendingApply = null; return;
        }
        var snapshot = sliderMultiplierValidationSnapshot;
        bool compensation = sliderMultiplierValidationCompensation;
        sliderMultiplierWorkerVersion = sliderMultiplierVersion;
        sliderMultiplierValidation = Task.Run(() =>
        {
            try
            {
                var output = SliderMultiplierEditing.ValidateChange(snapshot, value, compensation, new OsuWriteCache());
                return new SliderMultiplierValidation(value, output, null);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidDataException or InvalidOperationException)
            { return new SliderMultiplierValidation(value, null, ex.Message); }
        });
    }

    private void CompleteSliderMultiplierValidation()
    {
        if (sliderMultiplierValidation is not { IsCompleted: true } task || history.HasActiveTransaction)
        { StartSliderMultiplierValidation(); return; }
        sliderMultiplierValidation = null;
        if (sliderMultiplierWorkerVersion != sliderMultiplierVersion)
        { StartSliderMultiplierValidation(); return; }
        SliderMultiplierValidation result;
        try { result = task.GetAwaiter().GetResult(); }
        catch (Exception exception)
        { result = new(sliderMultiplierDraft ?? Document.EffectiveSliderMultiplier, null, L.Reformat(exception.Message)); }
        bool current = ReferenceEquals(history, sliderMultiplierValidationOwner)
            && sliderMultiplierValidationSnapshot!.ContentEquals(Document)
            && sliderMultiplierValidationCompensation == compensateTinyDroplets;
        sliderMultiplierDraft = null; sliderMultiplierValidationSnapshot = null; sliderMultiplierValidationOwner = null;
        if (!current)
        {
            timingError = dsBaseError = L.Get("timing.sliderMultiplierChanged");
            dsPendingApply = null;
            return;
        }
        if (result.Error is { } error)
        {
            timingError = error;
            if (dsPendingApply is not null) { dsBaseError = error; dsPendingApply = null; return; }
            if (sliderMultiplierValidationText && TimingPageVisible && !TimingModal && timingField.Length == 0)
            {
                timingField = "page.sliderMultiplier"; timingText = result.Value.ToString(CultureInfo.InvariantCulture);
                timingInitialText = "";
                timingFieldApply = ChangeSliderMultiplier; TimingInputSession++;
                SelectInput("timing:" + timingField, timingText);
            }
            return;
        }
        ApplySliderMultiplier(result.Value, result.Output!, sliderMultiplierValidationCompensation);
    }

    private void ApplySliderMultiplier(double value, OsuWriteResult output, bool compensation)
    {
        if (!Edit(L.Get(dsPendingApply is not null ? "ds.title" : "timing.overrideSv"), () =>
        {
            Document.SliderMultiplierOverride = value == Document.SliderMultiplier ? null : value;
            if (dsPendingApply is { } draft) CommitDistanceSnap(draft);
            editorWriteCache.RememberMultiplier(Document, output, compensation);
        })) { timingError = dsBaseError = StatusMessage; dsPendingApply = null; return; }
        if (dsPendingApply is { } applied)
        {
            CommitObjectSnapPreferences(applied);
            dsPendingApply = null; CloseDistanceSnapDialog();
        }
        timingError = ""; ResetHitsounds();
    }

    private void ChangeCurrentRed(string key, double value)
    {
        value = TimingPageValue(key, value);
        bool retiming = timingResetPoint is not null && ReferenceEquals(timingResetDocument, Document);
        var before = retiming ? timingResetPoint! : TimingEditing.Current(Document, playhead, true) ?? new TimingPoint { TimeMs = Document.TimingOffsetMs, BeatLengthMs = Document.BeatLengthMs };
        var after = TimingEditing.Copy(before);
        if (key == "bpm") { if (value < 1 || value > 10000) throw new ArgumentException(L.Get("timing.range")); after.BeatLengthMs = 60000 / value; }
        else if (key == "meter") after.Meter = (int)value;
        else { if (Math.Abs(value) > int.MaxValue) throw new ArgumentException(L.Get("timing.range")); after.TimeMs = value; }
        if (!ApplyPageTiming(L.Get("timing.edit"), before, after, share: key != "meter" && !retiming))
            throw new ArgumentException(StatusMessage);
        timingResetPoint = null;
        ResetHitsounds();
    }

    private double TimingPlaybackPosition()
    {
        // A pending seek reports zero submitted frames. Hosts without a buffer measurement use the time limit alone.
        double elapsed = Math.Clamp(TestplayRealtime - transportSampleAt, 0, 250) * PlaybackSpeed;
        return transportSamplePosition + Math.Min(elapsed, transportSampleLeadMs ?? double.PositiveInfinity);
    }

    private void TapTiming()
    {
        if (!AudioPlaying) { timingError = L.Get("timing.tapPlaying"); return; }
        double time = TimingPlaybackPosition();
        if (timingTaps.Count > 0 && (time <= timingTaps[^1] || time - timingTaps[^1] > 3000)) timingTaps.Clear();
        if (timingTaps.Count == 0) timingTapFirstIndex = 0;
        timingTaps.Add(time);
        if (timingTaps.Count > 32) { timingTaps.RemoveAt(0); timingTapFirstIndex++; }
        if (timingTaps.Count >= 10) ApplyTappedTiming();
    }

    private (double BeatLength, double Offset) EstimateTappedTiming()
    {
        double meanIndex = (timingTaps.Count - 1) / 2d;
        double meanTime = timingTaps.Average();
        double covariance = 0, variance = 0;
        for (int i = 0; i < timingTaps.Count; i++)
        {
            double index = i - meanIndex;
            covariance += index * (timingTaps[i] - meanTime);
            variance += index * index;
        }
        double beatLength = covariance / variance;
        return (beatLength, meanTime - beatLength * (timingTapFirstIndex + meanIndex));
    }

    private void ApplyTappedTiming()
    {
        if (timingTaps.Count < 2) return;
        var (beatLength, offset) = EstimateTappedTiming();
        bool retiming = timingResetPoint is not null && ReferenceEquals(timingResetDocument, Document);
        var before = retiming ? null : TimingEditing.Current(Document, playhead, true);
        var point = retiming ? TimingEditing.Copy(timingResetPoint!) : before is null ? TimingEditing.Create(Document, timingTaps[0], false) : TimingEditing.Copy(before);
        point.TimeMs = TimingPageValue("offset", offset);
        point.BeatLengthMs = 60000 / TimingPageValue("bpm", 60000 / beatLength);
        if (ApplyPageTiming(L.Get("timing.tap"), before, point, share: !retiming)) timingResetPoint = null;
        ResetHitsounds();
    }

    private void OpenTimingCommand(string command)
    {
        if (!PrepareFileOperation()) return;
        timingCommand = command; timingField = timingError = ""; timingText = "0"; TimingInputSession++;
    }

    private void ApplyTimingCommand()
    {
        if (!CommitTimingField()) return;
        bool success = Edit(L.Get($"timing.{timingCommand}"), () =>
        {
            if (timingCommand == "move")
            {
                if (!double.TryParse(timingText, CultureInfo.InvariantCulture, out double amount) || !double.IsFinite(amount)) throw new ArgumentException(L.Get("timing.range"));
                TimingEditing.TransformObjects(Document, t => (t + amount, 1)); TimingEditing.Validate(Document);
            }
            else if (timingCommand == "deleteAll")
            { Document.TimingPoints.Clear(); Document.BeatLengthMs = 500; Document.TimingOffsetMs = 0; }
            else if (timingCommand == "reset")
            {
                var point = TimingEditing.Current(Document, playhead, true);
                timingResetPoint = point is null ? TimingEditing.Create(Document, playhead, false) : TimingEditing.Copy(point);
                if (point is not null) Document.TimingPoints.Remove(point);
                timingResetDocument = Document;
                TimingPageVisible = true;
                timingTaps.Clear();
            }
        });
        if (success) { CloseTimingSetup(); ResetHitsounds(); } else timingError = StatusMessage;
    }

    private void ResnapTimingSection(bool all)
    {
        var red = TimingEditing.Current(Document, playhead, true);
        double start = all ? double.NegativeInfinity : red?.TimeMs ?? double.NegativeInfinity;
        double end = all ? double.PositiveInfinity : Document.TimingPoints.Where(p => p.Uninherited && p.TimeMs > start).Select(p => p.TimeMs).DefaultIfEmpty(double.PositiveInfinity).Min();
        Edit(L.Get("timing.resnap"), () => TimingEditing.Resnap(Document, divisor, start, end));
    }
}
