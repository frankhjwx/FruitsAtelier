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

    internal Rect MultiviewActivationBounds(int index) => multiview?.Lane(index)?.ActivateButton ?? default;

    private sealed class MultiviewState(MultiLane current)
    {
        public readonly List<MultiLane> Local = [current];
        public MultiLane Active = current;
        public MultiLane Primary = current;
        public MultiLane? External;
        public MultiLane? Loading;
        public Task<MultiLane>? ExternalLoad;
        public bool Cross;
        public int Count => Cross ? 2 : Local.Count;
        public MultiLane? Lane(int index) => Cross ? index == 0 ? Primary : External : Local[index];
        public readonly MultiLibrary Library = new();
        public string Error = "";
        public Rect Body, Dropdown;
        public int Menu = -1, Offset;
        public MultiLane? Selecting;
        public float X, Y;
        public Guid[] Additive = [];
        public bool Captured => Selecting is not null || Library.Scroll is not null;
        public bool Busy => ExternalLoad is not null || Loading is not null || Local.Any(l => l.Preparing is not null) || Library.Busy;
    }

    private sealed class MultiLane(DifficultySession session)
    {
        public readonly DifficultySession Session = session;
        public MapDocument Map => Session.History.Document;
        public MultiScene? Scene;
        public Task<MultiScene>? Preparing;
        public Rect Area, ActivateButton;
        public readonly List<BeatGridLine> Beats = [];
        public readonly Dictionary<Guid, (float X, float Y)> SliderPoints = [];
        public readonly List<(float X, float Y, float Radius, ConvertedCatchObject Note)> Visible = [];
        public readonly HashSet<Guid> Selection = [];
        public Guid Selected;
        public string Error = "";
        public LibraryMap? Source;
        public LibraryMap[] Alternatives = [];
    }

    private sealed class MultiScene(MapDocument snapshot, CatchConversionResult conversion, OsuWriteResult? export)
    {
        public readonly MapDocument Snapshot = snapshot;
        public readonly CatchConversionResult Conversion = conversion;
        public readonly OsuWriteResult? Export = export;
        public readonly TimingMap.Lookup Timing = new(snapshot);
        public readonly ConvertedCatchObject[] Notes = (export?.PlayableObjects ?? conversion.Objects).OrderBy(o => o.TimeMs).ToArray();
        public readonly Dictionary<Guid, int> Indices = BuildSkinIndices(snapshot);
        public readonly HashSet<(Guid SourceId, int EventIndex)> Hyper =
            HyperDashCalculator.GetHyperDashStarts(export?.PlayableObjects ?? conversion.Objects, snapshot.CircleSize);
        public readonly uint[] Colours = ReadBeatmapColours(snapshot);
        public readonly HashSet<Guid> Sliders = conversion.Sliders.Select(s => s.SourceId).ToHashSet();
        public readonly Dictionary<Guid, ConvertedCatchObject> First = conversion.Objects.DistinctBy(o => o.SourceId).ToDictionary(o => o.SourceId);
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
        var lane = new MultiLane(difficulties[index]);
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
        var lane = new MultiLane(difficulties[activeDifficulty]) { Scene = new(Document.DeepClone(), conversion!, playableExport) };
        lane.Selection.UnionWith(objectSelection);
        lane.Selected = selection;
        var state = multiview = new(lane) { Cross = DifficultyCount == 1 };
        menu = -1;
        tool = Tool.Select;
        contextItems.Clear();
        hits.Clear();
        if (!state.Cross) SetLaneCount(state, Math.Min(3, DifficultyCount));
        ResetLazerPresentation();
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

    private void SetMultiviewMode(MultiviewState state, bool cross)
    {
        if (state.Cross == cross || !cross && DifficultyCount < 2) return;
        ActivateLane(state, state.Primary);
        state.Cross = cross;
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
            state.Local[state.Local.IndexOf(lane)] = NewLocalLane(index);
        }
    }

    private void PumpMultiview(MultiviewState state)
    {
        foreach (var lane in state.Local) Complete(lane);
        if (state.ExternalLoad is { IsCompleted: true } loaded)
        {
            state.ExternalLoad = null;
            try
            {
                var next = loaded.GetAwaiter().GetResult();
                var previous = state.External;
                state.External = next;
                if (state.Active == previous) ActivateLane(state, next);
                RetireLane(previous);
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

    private void ActivateLane(MultiviewState state, MultiLane lane)
    {
        if (lane == state.Active || lane.Scene is not { } scene) return;
        double position = playhead;
        bool reuse = AudioReady && !AudioLoading && MediaFileVersion.SamePath(Document.AudioPath, lane.Map.AudioPath)
            && CanReuseDifficultyAudio?.Invoke(lane.Map.AudioPath) != false;
        if (!reuse) Pause(false);
        ResetHitsounds();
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
        MultiSelection(lane, lane.Selection, lane.Selected);
        RestoreSnapPreferences();
        pauseSnapDivisor = null;
        if (!reuse)
        {
            ResetDifficultyAudioState();
            playhead = AudioLoading ? position : Math.Min(position, TimelineDurationMs);
            RequestDifficultyChanged?.Invoke();
        }
        else if (AudioPlaying) PrimeScheduledHitsounds(playhead);
        FollowPlayhead();
        RevealDifficultyTab();
    }

    private void ExitMultiview(bool legacy = false)
    {
        if (multiview is not { } state) return;
        ActivateLane(state, state.Primary);
        multiview = null;
        if (objectSelection.Any(id => !CanSelectSlider(id))) SelectObjects(objectSelection, selection);
        foreach (var lane in state.Local) RetireLane(lane);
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
