using FruitsAtelier.App.Media;
using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private MultiviewState? multiview;
    internal bool MultiviewVisible => multiview is not null;
    private DifficultySession CurrentSession => multiview?.Active.Session ?? difficulties[activeDifficulty];

    private Rect EditingPlot => multiview?.Active.Area ?? plot;
    private bool EditingExternal => multiview?.Active.Source is not null;

    private readonly record struct LanePosition(double Time, double Start, double Scale, double Zoom, double TimeZoom,
        double TimelineScale, double Scroll, double PlaybackLine, double Pan, int Divisor, bool Pinned);

    private LanePosition CurrentPosition => new(playhead, viewStart, pixelsPerMs,
        IsLazerEditing ? lazerZoomTarget : canvasZoom, IsLazerEditing ? lazerTimeZoomTarget : canvasTimeZoom,
        IsLazerEditing ? lazerTimelineTarget : mappingObjectTimelineScale, canvasScrollTarget, PlaybackLineRatio,
        IsLazerEditing ? lazerPanX : canvasPanX, divisor, pinPlayhead);

    private LanePosition StartPosition => CurrentPosition with
    {
        Time = 0, Start = -plot.Height * EffectivePlaybackLineFromBottom / pixelsPerMs, Pinned = true
    };

    private void RestoreLaneScale(LanePosition position)
    {
        if (IsLazerEditing)
        {
            lazerPanX = position.Pan;
            lazerZoomTarget = position.Zoom;
            lazerTimeZoomTarget = position.TimeZoom;
            lazerTimelineTarget = position.TimelineScale;
            ResetLazerPresentation();
        }
        else
        {
            canvasPanX = position.Pan;
            canvasZoom = position.Zoom;
            canvasTimeZoom = position.TimeZoom;
            mappingObjectTimelineScale = position.TimelineScale;
        }
        canvasScrollFrom = canvasScrollTarget = position.Scroll;
        canvasScrollStarted = double.NegativeInfinity;
        PlaybackLineRatio = position.PlaybackLine;
    }

    internal Rect MultiviewSyncBounds { get; private set; }
    internal Rect MultiviewActivationBounds(int index) => multiview?.Lane(index)?.ActivateButton ?? default;

    private enum MultiviewMode { Mapset, Maps, Sections }

    private sealed class MultiviewState(MultiLane current)
    {
        public readonly List<MultiLane> Local = [current];
        public MultiLane Active = current;
        public MultiLane Primary = current;
        public MultiLane? External;
        public readonly List<MultiLane> Retained = [];
        public MultiLane? Loading;
        public Task<MultiLane>? ExternalLoad;
        public Task<ExternalSave>? Saving;
        public Action? Saved, Cancelled;
        public SaveChoice[]? Choices;
        public int ChoiceOffset;
        public bool Movement;
        public MultiviewMode Mode;
        public bool Cross => Mode == MultiviewMode.Maps;
        public bool Mapset => Mode == MultiviewMode.Mapset;
        public bool SyncTimelines = true;
        public bool Independent => !Mapset || !SyncTimelines;
        public bool IndependentMapset => Mapset && !SyncTimelines;
        public double LazerLine = .1;
        public MultiLane? Section;
        public LanePosition OtherSection;
        public LanePosition? Left, Right;
        public LanePosition? InactivePosition => Mode switch
        {
            MultiviewMode.Maps => Active == External ? Left : Right,
            MultiviewMode.Sections => OtherSection,
            _ => null
        };
        public int Count => Mapset ? Local.Count : 2;
        public MultiLane? Lane(int index) => Mapset ? Local[index] : index == 0 ? Primary : Section ?? External;
        public readonly MultiLibrary Library = new();
        public string Error = "";
        public Rect Dropdown;
        public int Menu = -1, Offset;
        public MultiTransfer? Transfer;
        public IReadOnlyList<ConvertedCatchObject>? DragNotes;
        public MapPoint Grab;
        public bool Captured => Library.Scroll is not null || Transfer is not null;
        public bool PendingChange => ExternalLoad is not null || Loading is not null || Saving is not null;
        public bool Busy => PendingChange || Local.Any(l => l.Preparing is not null) || Library.Busy;
    }

    private sealed class MultiLane(DifficultySession session)
    {
        public readonly DifficultySession Session = session;
        public MapDocument Map => Session.History.Document;
        public MultiScene? Scene;
        public Task<MultiScene>? Preparing;
        public Rect Area, ActivateButton;
        public float PlaybackY;
        public LanePosition Position;
        public readonly TimelineTransform Transform = new(0, 0, 1, 0, 1);
        public readonly List<BeatGridLine> Beats = [];
        public readonly Dictionary<Guid, (float X, float Y)> SliderPoints = [];
        public readonly List<(float X, float Y, float Radius, ConvertedCatchObject Note)> Visible = [];
        public readonly HashSet<Guid> Selection = [];
        public Guid Selected;
        public string Error = "";
        public LibraryMap? Source;
        public string SourceHash = "";
        public LibraryMap[] Alternatives = [];
    }

    private MultiScene CaptureMultiScene() => new(convertedSnapshot!, conversion!, playableExport, skinIndices, hyperdashObjects);

    private sealed class MultiScene(MapDocument snapshot, CatchConversionResult conversion, OsuWriteResult? export,
        Dictionary<Guid, int>? indices = null, HashSet<(Guid SourceId, int EventIndex)>? hyper = null)
    {
        public readonly MapDocument Snapshot = snapshot;
        public readonly CatchConversionResult Conversion = conversion;
        public readonly OsuWriteResult? Export = export;
        public readonly TimingMap.Lookup Timing = new(snapshot);
        public readonly ConvertedCatchObject[] Notes = (export?.PlayableObjects ?? conversion.Objects).OrderBy(o => o.TimeMs).ToArray();
        public readonly Dictionary<Guid, int> Indices = indices ?? BuildSkinIndices(snapshot);
        public readonly HashSet<(Guid SourceId, int EventIndex)> Hyper =
            hyper ?? HyperDashCalculator.GetHyperDashStarts(export?.PlayableObjects ?? conversion.Objects, snapshot.CircleSize);
        public readonly IReadOnlyList<BreakPeriod> Breaks = OsuTimeline.Breaks(snapshot);
        public MovementSnapshot? Movement;
        public Dictionary<(Guid, int), ConvertedCatchObject>? Events;
        public readonly List<DistanceLabel> Labels = [];
        public (float Width, double Scale, double Threshold, bool Speed, string Language)? LabelKey;
        public readonly uint[] Colours = ReadBeatmapColours(snapshot);
        public readonly HashSet<Guid> Sliders = conversion.Sliders.Select(s => s.SourceId).ToHashSet();
    }

    private static MultiScene PrepareMultiScene(MapDocument snapshot, bool compensation)
    {
        var cache = new OsuWriteCache();
        var result = cache.Convert(snapshot, compensation);
        OsuWriteResult? export = null;
        if (result.Success)
        {
            try
            {
                var written = OsuBeatmapWriter.Serialize(snapshot, compensation, cache);
                if (written.ObjectSequenceMatches) export = written;
            }
            catch (InvalidDataException) { /* The authoring view can still show an incomplete export. */ }
        }
        return new(snapshot, result, export);
    }

    private MultiLane NewLocalLane(int index)
    {
        var lane = new MultiLane(difficulties[index]) { Position = CurrentPosition };
        var snapshot = lane.Map.DeepClone();
        bool compensation = compensateTinyDroplets;
        lane.Preparing = Task.Run(() => PrepareMultiScene(snapshot, compensation));
        return lane;
    }

    private bool CanEnterMultiview => !PatternEditingActive && !SynchronizationBusy && !RatingEditInProgress
        && !history.HasActiveTransaction && !LegacyDropletRefreshBusy;

    private void EnterMultiview()
    {
        if (multiview is not null || !CanEnterMultiview || !PrepareFileOperation()) return;
        if (IsOsuCanvas) ToggleOsuCanvas();
        EnsureConversion();
        var lane = new MultiLane(difficulties[activeDifficulty]) { Scene = CaptureMultiScene() };
        RememberLaneSelection(lane);
        StopDiscussions();
        var state = multiview = new(lane)
        {
            Mode = DifficultyCount == 1 ? MultiviewMode.Maps : MultiviewMode.Mapset,
            Movement = movementAnalysis
        };
        menu = -1;
        StatusMessage = "";
        tool = Tool.Select;
        contextItems.Clear();
        hits.Clear();
        if (!state.Cross) SetLaneCount(state, 2);
        ResetLazerPresentation();
    }

    private void ToggleMapsetSync(MultiviewState state)
    {
        state.SyncTimelines = !state.SyncTimelines;
        if (!state.SyncTimelines)
            foreach (var lane in state.Local) lane.Position = CurrentPosition;
    }

    private void SetLaneCount(MultiviewState state, int count)
    {
        int[] order = DifficultyTabOrder;
        var lanes = state.Local;
        while (lanes.Count > count)
        {
            int i = lanes.IndexOf(state.Primary) < lanes.Count / 2 ? lanes.Count - 1 : 0;
            RetireLane(lanes[i]);
            lanes.RemoveAt(i);
        }
        int active = Array.IndexOf(order, activeDifficulty);
        while (lanes.Count < count)
        {
            int added = Enumerable.Range(0, order.Length).Where(i => lanes.All(l => l.Session != difficulties[order[i]]))
                .MinBy(i => Math.Abs(i - active));
            int slot = lanes.FindIndex(l => Array.IndexOf(order, difficulties.IndexOf(l.Session)) > added);
            lanes.Insert(slot < 0 ? lanes.Count : slot, NewLocalLane(order[added]));
        }
    }

    private static void RetireLane(MultiLane? lane)
    {
        if (lane?.Preparing is { } task) _ = task.ContinueWith(t => { _ = t.Exception; }, TaskScheduler.Default);
        if (lane?.Source is not null) lane.Session.RatingCancellation.Cancel();
    }

    private void SetMultiviewMode(MultiviewState state, MultiviewMode mode)
    {
        if (state.Mode == mode || mode == MultiviewMode.Mapset && DifficultyCount < 2) return;
        if (state.IndependentMapset) state.Active.Position = CurrentPosition;
        if (EditingExternal) ActivateLane(state, state.Primary);
        state.Active = state.Primary;
        state.Mode = mode;
        state.Section = null;
        if (mode == MultiviewMode.Sections)
        {
            state.Section = new(state.Primary.Session) { Scene = state.Primary.Scene };
            state.OtherSection = StartPosition;
        }
        state.Menu = -1;
        state.Error = "";
    }

    private void ReplaceLocal(MultiviewState state, MultiLane lane, int index)
    {
        if (difficulties[index] == lane.Session || state.Loading is not null) return;
        var existing = state.Local.FirstOrDefault(l => l.Session == difficulties[index]);
        if (existing is not null)
        {
            if (state.Active != state.External) ActivateLane(state, existing);
            else if (existing.Scene is not null)
            {
                state.Primary = existing;
                activeDifficulty = index;
            }
            return;
        }
        if (lane == state.Primary) state.Loading = NewLocalLane(index);
        else
        {
            RetireLane(lane);
            var replacement = NewLocalLane(index);
            replacement.Position = lane.Position;
            state.Local[state.Local.IndexOf(lane)] = replacement;
        }
    }

    private void PumpMultiview(MultiviewState state)
    {
        // Share each committed conversion. Drag and draft previews belong to the editing lane.
        if (state.Section is { } section && !RatingEditInProgress && !history.HasActiveTransaction
            && (section.Scene?.Conversion != conversion || section.Scene?.Snapshot != convertedSnapshot))
        {
            var scene = state.Primary.Scene = section.Scene = CaptureMultiScene();
            var inactive = state.Active == section ? state.Primary : section;
            inactive.Selection.RemoveWhere(id => !scene.Indices.ContainsKey(id));
        }
        foreach (var lane in state.Local) Complete(lane);
        if (state.ExternalLoad is { IsCompleted: true } loaded)
        {
            state.ExternalLoad = null;
            try
            {
                var next = loaded.GetAwaiter().GetResult();
                var previous = state.External;
                if (previous is null || !WorkspaceSynchronization.Paths.Equals(previous.Source!.Directory, next.Source!.Directory)
                    && (previous.Source.ProjectPath is null || !WorkspaceSynchronization.Paths.Equals(previous.Source.ProjectPath, next.Source.ProjectPath)))
                    state.Right = StartPosition with { Divisor = next.Session.EditingPreferences.BeatSnapDivisor };
                else if (state.Active == previous) state.Right = CurrentPosition;
                state.External = next;
                if (state.Active == previous) ActivateLane(state, next);
                state.Retained.RemoveAll(l => l.Session == next.Session);
                if (previous is not null && previous.Session.History.HasDocumentChanges)
                {
                    previous.Scene = null;
                    previous.Visible.Clear();
                    previous.Alternatives = [];
                    state.Retained.Add(previous);
                }
                else RetireLane(previous);
                state.Library.Visible = false;
                textSelecting = false;
                hits.Clear();
            }
            catch (Exception e) { state.Error = e.Message; }
        }
        if (state.Loading is { } pending && Complete(pending))
        {
            state.Loading = null;
            if (pending.Scene is null) state.Error = pending.Error;
            else
            {
                var old = state.Primary;
                state.Local[state.Local.IndexOf(old)] = pending;
                state.Primary = pending;
                if (old == state.Active) ActivateLane(state, pending);
                else activeDifficulty = difficulties.IndexOf(pending.Session);
            }
        }
        static bool Complete(MultiLane lane)
        {
            if (lane.Preparing is not { IsCompleted: true } job) return false;
            lane.Preparing = null;
            try { lane.Scene = job.GetAwaiter().GetResult(); }
            catch (Exception e) { lane.Error = e.Message; }
            return true;
        }
    }

    private void RememberLaneSelection(MultiLane lane)
    {
        lane.Selection.Clear();
        lane.Selection.UnionWith(objectSelection);
        lane.Selected = selection;
    }

    private void RequestLaneActivation(MultiviewState state, MultiLane lane)
    {
        if (lane == state.Active || lane.Scene is null) return;
        lazerWheelRemainder = snapWheelRemainder = toolWheelRemainder = 0;
        if (state.Mode == MultiviewMode.Sections)
        {
            var target = state.OtherSection;
            state.OtherSection = CurrentPosition;
            RememberLaneSelection(state.Active);
            Pause(false);
            AudioPlaying = false;
            RestoreTemporarySnap();
            state.Active = lane;
            SelectObjects(lane.Selection, lane.Selected);
            RestoreLaneScale(target);
            pixelsPerMs = CanvasPixelsPerMs;
            SeekTo(target.Time);
            RestoreLanePan(target);
            StatusMessage = "";
        }
        else ActivateLane(state, lane);
    }

    private void ActivateLane(MultiviewState state, MultiLane lane)
    {
        if (lane == state.Active || lane.Scene is not { } scene) return;
        var outgoing = state.Active;
        EnsureConversion();
        if (outgoing.Scene?.Conversion != conversion || outgoing.Scene?.Snapshot != convertedSnapshot)
            outgoing.Scene = CaptureMultiScene();
        RememberLaneSelection(outgoing);

        bool separate = state.IndependentMapset;
        if (separate) outgoing.Position = CurrentPosition;
        bool changeSide = (lane.Source is null) != (outgoing.Source is null);
        if (changeSide)
        {
            if (outgoing.Source is null) state.Left = CurrentPosition;
            else state.Right = CurrentPosition;
        }
        bool restore = separate || changeSide || lane.Source is not null;
        LanePosition? target = separate ? lane.Position : restore ? (lane.Source is null ? state.Left : state.Right) : null;
        double position = restore ? target?.Time ?? 0 : playhead;
        bool reuse = AudioReady && !AudioLoading && MediaFileVersion.SamePath(Document.AudioPath, lane.Map.AudioPath)
            && CanReuseDifficultyAudio?.Invoke(lane.Map.AudioPath) != false;
        if (!reuse || restore)
        {
            Pause(false);
            AudioPlaying = false;
        }
        ResetHitsounds();
        RestoreTemporarySnap();
        wheelPlayhead = double.NaN;
        lazerSeekStarted = double.NegativeInfinity;
        soundEdge = null;
        timelineFruit = null;
        notesFocused = false;
        collaborationField = songField = "";
        CloseAimod();
        ReleaseDifficultyCaches(preserveClipboard: true);
        mediaPreparationInEditor = true;
        state.Active = lane;
        if (lane.Source is null)
        {
            state.Primary = lane;
            activeDifficulty = difficulties.IndexOf(lane.Session);
        }
        // Publish a single prepared lane to the existing transport, storyboard and timing consumers.
        convertedSnapshot = scene.Snapshot;
        convertedWithCompensation = compensateTinyDroplets;
        renderedTiming = SnapTiming();
        conversion = scene.Conversion;
        playableExport = scene.Export;
        playableObjects = scene.Notes;
        contentDragPreview = false;
        RefreshConversionPresentation(scene);
        InvalidateLiveDocks();
        SelectObjects(lane.Selection, lane.Selected);
        RestoreSnapPreferences();
        if (target is { } saved)
        {
            if (separate) PlaybackLineRatio = saved.PlaybackLine;
            else RestoreLaneScale(saved);
        }
        pixelsPerMs = CanvasPixelsPerMs;
        pauseSnapDivisor = null;
        if (!reuse)
        {
            ResetDifficultyAudioState();
            playhead = AudioLoading ? position : Math.Min(position, TimelineDurationMs);
            RequestDifficultyChanged?.Invoke();
        }
        else if (restore) SeekTo(position);
        else if (AudioPlaying) PrimeScheduledHitsounds(playhead);
        RestoreLanePan(target);
        StatusMessage = "";
        RevealDifficultyTab();
    }

    // A shared zoom or a different AR can change the scale while a lane is parked.
    private double LaneStart(LanePosition position, double scale) => position.Time -
        (position.Pinned ? plot.Height * position.PlaybackLine : (position.Time - position.Start) * position.Scale) / scale;

    private void RestoreLanePan(LanePosition? target)
    {
        if (target is { Pinned: false } pan)
        {
            pinPlayhead = false;
            viewStart = LaneStart(pan, pixelsPerMs);
            ClampView();
        }
        else FollowPlayhead();
    }

    private void ExitMultiview(bool legacy = false)
    {
        if (multiview is not { } state || !MultiControlsAvailable || state.Saving is not null || DiscardConfirmationVisible) return;
        if (ConfirmMultiviewExit(state, () => FinishMultiview(state, legacy))) return;
        FinishMultiview(state, legacy);
    }

    private void FinishMultiview(MultiviewState state, bool legacy)
    {
        if (EditingExternal) ActivateLane(state, state.Primary);
        multiview = null;
        if (objectSelection.Any(id => !CanSelectSlider(id))) SelectObjects(objectSelection, selection);
        foreach (var lane in state.Local) RetireLane(lane);
        foreach (var lane in state.Retained) RetireLane(lane);
        RetireLane(state.External);
        RetireLane(state.Loading);
        CancelExternalLoad(state);
        state.Library.Retire();
        hits.Clear();
        contextItems.Clear();
        textSelecting = false;
        pixelsPerMs = CanvasPixelsPerMs;
        FollowPlayhead();
        ResetLazerPresentation();
        RestoreSnapPreferences();
        RefreshLoadedAimod();
        EnsureMapsetVerifierReport();
        if (legacy) ToggleOsuCanvas();
    }
}
