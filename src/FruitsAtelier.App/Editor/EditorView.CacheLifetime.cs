namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private bool projectMemoryReclaimPending;
    private bool difficultyGraphicsReleasePending;
    private bool difficultyMediaReusePending;
    private readonly List<Task> retiredDifficultyWork = [];

    private void ReclaimProjectMemory()
    {
        retiredDifficultyWork.RemoveAll(task => task.IsCompleted);
        if (!projectMemoryReclaimPending || AudioPlaying || IsTestplaying || WantsCapture || RatingEditInProgress
            || retiredDifficultyWork.Count != 0
            || LibraryOpening || SynchronizationBusy || resourceCheckTask is { IsCompleted: false }
            || difficulties.Any(d => d.RatingTask is not null) || !LibraryVisible && difficultySortPending) return;
        projectMemoryReclaimPending = false;
        // Large import/read-back arrays leave LOH holes even after ordinary collections.
        // Compact once after project preparation or retirement, never on an edit or playback frame.
        if (GC.GetGCMemoryInfo().TotalCommittedBytes < 256L * 1024 * 1024) return;
        System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
    }

    private void ReleaseDifficultyCaches(bool preserveMedia = false, bool preserveClipboard = false)
    {
        hitsoundingPanning = false;
        hitsoundingNotesSelection = false;
        hitsoundingHighlightedNotes.Clear();
        hitsoundingStoryboardMove = null; hitsoundingStoryboardMoved = false;
        hitsoundingStoryboardMoveSources = []; hitsoundingNoteMoveMarkers = [];
        hitsoundingMoveSource = null; hitsoundingMoveTarget = null; hitsoundingMoveActive = false;
        hitsoundingMoveSources = []; hitsoundingMoveCopies = []; hitsoundingMoveTags = [];
        hitsoundingAudio.Clear();
        if (!preserveClipboard) { hitsoundingClipboard = []; hitsoundingStoryboardClipboard = []; hitsoundingStoryboardClipboardAudio.Clear(); hitsoundingClipboardSources.Clear(); }
        hitsoundingMultiSelection.Clear(); hitsoundingStoryboardSelection.Clear(); hitsoundingStoryboardHits.Clear(); hitsoundingMarquee = false; hitsoundingSelectedTiming = null; timingHelperPoints = [];
        hitsoundingSelected = null; hitsoundingPaint.Clear(); hitsoundingPainting = hitsoundingHeadDrag = false; hitsoundingStoryboardSource = null; hitsoundingStoryboardTags = [];
        ClearFileDropPreview(); hitsoundingStoryboardMoveTags = [];
        hitsoundingConversion = null; hitsoundingTagLanes = []; hitsoundingNotes = []; hitsoundingMapFiles.Clear();
        hitsoundingParentNotes.Clear();
        timingHelperScrolling = false; TimingHelperScrollbar = default;
        hitsoundingResolver = null; hitsoundPlaybackResolver = null; inspectorConversion = null; hitsoundingNoteLookup.Clear(); hitsoundingAudibleNotes.Clear();
        hitsoundingMapPaths.Clear(); hitsoundingFallbackFiles.Clear();
        hitsoundingAdditionLinks = []; hitsoundingAdditionTimes = []; hitsoundingRedPoints = []; hitsoundingGreenPoints = [];
        RetireDifficultyStoryboard(preserveMedia);
        ClearDiscussionRegions();
        difficultyMediaReusePending = preserveMedia && (!difficultyGraphicsReleasePending || difficultyMediaReusePending);
        difficultyGraphicsReleasePending = true;
        projectMemoryReclaimPending = true;
        // The library does not render a difficulty, so lazy invalidation cannot release its data.
        editorWriteCache = new(); editorConversionCache = new(); draftConversionCache = new();
        conversion = null; playableExport = null; playableObjects = [];
        displayedTiming = []; timelineBpmPoints = []; timelineBpmTooltip = null; svOnlyTiming.Clear();
        hitsoundingBpmBoxes.Clear(); hitsoundingTimingTooltip = null;
        hitsoundingTimingRuns = []; hitsoundingRunSource = null; hitsoundingRunLanguage = null;
        ResetAspireTools();
        CloseTimingSetup();
        timingEntries.Clear(); timingUndo.Clear(); timingRedo.Clear(); timingDisplayOriginals.Clear();
        renderedTiming = snapTiming = null;
        cachedAxisTimingLookup = null; cachedAxisTimingTimes = [];
        importedCurveSnapshot = null; importedCurveDistances.Clear(); importedCurveScreens.Clear();
        importedCurveSources.Clear(); importedCurvePaths.Clear();
        importedCurveSliders = []; importedCurveOrder = []; importedCurveVisible.Clear();
        importedCurveRangeReady = false;
        importedCurveRange.Rebuild([], []);
        osuCanvasSource = null; osuCanvasObjects = osuAuthoredObjects = []; osuCanvasMaximumEnds = []; osuCanvasVisible.Clear();
        osuLinks.Clear(); osuLabelObstacles.Clear(); osuHeadMarkers.Clear();
        osuDistanceSource = null; osuDistanceReferences = [];
        osuObjectSnapSource = null; osuObjectSnapTargets = []; EndOsuDragSnap();
        osuDraftPathSource = osuDraftCandidate = null; osuDraftPath = []; osuDraftStrokePath = []; osuDraftInputs = default;
        selectionGapKey = default; selectionGap = null;
        timelineConversion = null; timelineSources = []; timelineMarkers = [];
        timelineStarts = []; timelineEnds = []; timelinePrefixEnd = [];
        timelineVisibleMarkers.Clear(); timelineObjects.Clear(); timelinePatternEvents.Clear(); timelineEventNumbers.Clear();
        previewSource = null; previewObjects = []; previewComboTimes = []; previewAutoplay = null; previewPlate = null;
        previewLighting = []; previewHyperdash.Clear(); previewComboEnds.Clear();
        hitsoundConversion = null; hitsoundDocument = null; resolvedHitsounds = []; hitsoundEvents = [];
        distanceConversion = null; distanceReferences = []; distanceCurves = null; fruitFlowTarget = null;
        distanceLayoutSource = distanceLayoutAuthoredSource = null; distanceLayoutTiming = null;
        distanceLabelEvents = [];
        distanceLayoutBreaks = null; distanceLayout.Clear();
        objectSnapConversion = null; objectSnapFruits = []; objectSnapTarget = null; EndObjectDragSnap();
        lazerDistanceConversion = null; lazerDistanceReferences = []; lazerDistanceParentEnds.Clear();
        lazerGuideMovementSource = null; lazerGuideMovementObjects = []; lazerGuideMovementContexts = []; lazerGuideExcluded.Clear();
        lazerVisualSource = null; lazerAutoplay = null; lazerLighting = []; lazerCaught.Clear();
        movementSnapshots.Clear(); movementStates = []; movementIndices = []; precisionCalculator = null;
        sampleBankConversion = null; hitsoundingSampleBankConversion = null; hitsoundingSampleBankSelection.Clear();
        hitsoundingSampleBankTargetsAvailable = false; sliderSnapLabelSource = null; sliderSnapLabels.Clear();
        inspectorExport = null; inspectorSnapshot = null; inspectorRows.Clear();
        bookmarkEditingTime = bookmarkColourTime = null; bookmarkError = ""; bookmarkPanelScroll = 0;
        bookmarkColourPaste = null;
        bookmarkCommittedMove = null; bookmarkPickerHueTime = null;
        RetireBeatmapRandomizer();
        beatmapCanvasSource = null; beatmapOriginals.Clear(); beatmapOrigins.Clear();
        songDockSnapshot = randomDockSnapshot = patternDockSnapshot = null;
        liveSongSnapshot = liveRandomSnapshot = livePatternSnapshot = null;
        placementWriteCache = new(); placementSource = null; placementOrderSource = null; placementOrder = [];
        placementMovementObjects = null; placementDraftEvents = []; placementDraftTrack = null;
        placementBreakIntervalSource = null; placementBreakIntervals.Clear();
        placementBreakObjects = null; placementBreakSource = null; placementBreakPreview = [];
        rotationConversionCache = new(); rotationValidation = null; bananaEditCache = new(); bananaEditSnapshot = null;
        metronomeSnapshot = null; cachedCurveSamples = null;
        hyperdashObjects.Clear(); skinIndices.Clear(); comboEntries = [];
        CloseComboDialog(); comboPreview = null; automaticLabels.Clear();
        collaborationSelectionConversion = null; collaborationSelectionRanges = null; collaborationSelectableParents.Clear();
    }
}
