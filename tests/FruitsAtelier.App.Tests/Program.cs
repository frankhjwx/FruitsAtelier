using FruitsAtelier.App.Editor;
using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
try
{
if (args.Contains("--playback-preferences-check")) { PlaybackPreferenceTests.Run(); TestplayStartupDelayTests.IndependentSpeed(); TestplayModTests.Run(); return 0; }
if (args.Contains("--romanised-metadata-check")) { AudioProjectTests.Run(); SongSetupTests.Run(); return 0; }
if (args.Contains("--library-exit-check")) { LibraryExitTests.ExitConfirmation(); LibraryNavigationTests.Run(); Console.WriteLine("PASS Library exit confirmation and navigation"); return 0; }
if (args.Contains("--recording-check")) { RecordingPanelTests.Run(); return 0; }
if (args.Contains("--media-panel-check")) { MediaPanelTests.Run(); return 0; }
if (args.Contains("--media-panel-performance")) { MediaPanelTests.Performance(); return 0; }
if (args.Contains("--testplay-latency-check"))
{
    TestplayTests.Latency(); TestplayTests.OutputBufferLead(); TestplayTests.InputBetweenFrames();
    TestplayTests.OpeningPreparation(); TestplayTests.EditorLifecycle(); TestplayStartupDelayTests.IndependentSpeed();
    TestplayPresentationTests.ControlsAndBackground(); TestplayTests.LivePlate();
    Console.WriteLine("PASS Testplay latency, compatibility and session regressions");
    return 0;
}
if (args.Contains("--testplay-mods-check")) { TestplayModTests.Run(); PreviewSidebarTests.Sidebar(); TestplayStartupDelayTests.IndependentSpeed(); DockPersistenceTests.Run(); InspectorPanelsTests.Run(); TestplayTests.LivePlate(); DockingTests.Run(); PreviewSidebarTests.DisplayModesAndOverscan(); return 0; }
if (args.Contains("--selection-gap-performance")) { SelectionGapTests.Performance(); return 0; }
if (args.Contains("--selection-gap-check")) { SelectionGapTests.Run(); FruitStackSettingsTests.Run(); TestplayTests.LivePlate(); Console.WriteLine("PASS selection gaps and fruit stack preferences"); return 0; }
if (args.Contains("--settings-modal-check")) { SettingsTests.ModalInput(); SettingsTests.Navigation(); SettingsTests.ApplyState(); SettingsTests.Layout(); KeybindingTests.Run(); return 0; }
if (args.Contains("--keybindings-check")) { KeybindingTests.Run(); SettingsTests.Navigation(); SettingsTests.ApplyState(); TestplayTests.Bindings(); TestplayTests.ExtendedBindings(); return 0; }
if (args.Contains("--timing-presentation-check")) { TimingPresentationTests.Run(); return 0; }
if (args.Contains("--placement-bounds-check")) { FeedbackBugTests.PlacementBounds(); return 0; }
if (args.Contains("--hidden-path-double-click-check")) { FeedbackBugTests.HiddenPathDoubleClick(); return 0; }
if (args.Contains("--timeline-edge-drag-check")) { FeedbackBugTests.TimelineEdges(); return 0; }
if (args.Contains("--auto-nc-check"))
{
    AutoComboTests.Run(); ComboGroupingTests.Run(); ToolPaletteTests.ComboLabels(); ToolPaletteTests.FruitCombo();
    ToolPaletteTests.SliderCombo(); ObjectTimelineTests.PatternNewCombo();
    Console.WriteLine("PASS Auto NC, manual overrides, labels and project export");
    return 0;
}
if (args.Contains("--bookmark-panel-check")) { BookmarkPanelTests.Run(); return 0; }
if (args.Contains("--hitsounding-mute-check")) { HitsoundingMuteTests.Run(); Console.WriteLine("PASS Hitsounding track mutes, transport, Mapping and Testplay isolation"); return 0; }
if (args.Contains("--hitsound-library-files-check")) { HitsoundLibraryFileTests.Run(); Console.WriteLine("PASS hitsound library selection, file operations, context menus and hover navigation"); return 0; }
if (args.Contains("--timing-precision-check")) { TimingEditorTests.Run(); SynchronizationUiTests.ReadOnlyTimingChecks(); return 0; }
if (args.Contains("--clipboard-hitsound-check")) { ClipboardTests.EventHitsoundsSurvivePaste(); Console.WriteLine("PASS clipboard event hitsounds, inheritance and history on both canvases"); return 0; }
if (args.Contains("--hitsounding-navigation-check")) { HitsoundingNavigationTests.Run(); return 0; }
if (args.Contains("--hitsounding-performance")) { HitsoundingPanelTests.Performance(); return 0; }
if (args.Contains("--hitsounding-notes-check")) { HitsoundingNotesTests.Run(); return 0; }
if (args.Contains("--library-cold-existing-check")) { LibraryDifficultyOrderTests.ColdExisting(); return 0; }
if (args.Contains("--library-rating-order-check")) { LibraryDifficultyOrderTests.Run(); return 0; }
if (args.Contains("--hitsounding-feedback-check")) { HitsoundingFeedbackTests.Run(); return 0; }
if (args.Contains("--storyboard-drop-check")) { StoryboardDropTests.Run(); return 0; }
if (args.Contains("--hitsounding-panel-check")) { HitsoundingNavigationTests.Run(); HitsoundingFeedbackTests.Run(); HitsoundingPanelTests.Run(); HitsoundingPanelTests.Editing(); HitsoundingPanelTests.DrawModes(); HitsoundingPanelTests.SampleSetCycling(); HitsoundingPanelTests.PlacementBanksAndHeadPriority(); HitsoundingPanelTests.PlacementBankIsolation(); HitsoundingPanelTests.SelectedBankSelectors(); HitsoundingPanelTests.KiaiStrip(); HitsoundingPanelTests.SpinnerEndSamples(); HitsoundingPanelTests.CrossDifficultyClipboard(); HitsoundingPanelTests.SelectionAndTiming(); HitsoundingPanelTests.LengthAndMove(); HitsoundingPanelTests.TransferTimingIndex(); HitsoundingPanelTests.TransferIndexInheritance(); HitsoundingPanelTests.StoryboardEditing(); HitsoundingPanelTests.PlayingSelectionAndSettings(); HitsoundingPanelTests.NearbyTiming(); HitsoundingPanelTests.CtrlSelection(); HitsoundingTimingDragTests.Run(); return 0; }
if (args.Contains("--difficulty-import-check")) { DifficultyImportTests.Run(); Console.WriteLine("PASS difficulty imports use project resources and preserve metadata"); return 0; }
if (args.Contains("--slider-bpm-performance")) { SliderBpmTests.Performance(); return 0; }
if (args.Contains("--aspire-performance")) { AspireTests.Performance(); return 0; }
if (args.Contains("--aspire-check")) { AspireTests.Run(); Console.WriteLine("PASS Aspire mapping"); return 0; }
if (args.Contains("--slider-bpm-check")) { SliderBpmTests.Run(); Console.WriteLine("PASS slider BPM controls"); return 0; }
if (args.Contains("--imported-curve-range-check")) { ImportedCurveRangeTests.Run(false); return 0; }
if (args.Contains("--imported-curve-range-performance")) { ImportedCurveRangeTests.Run(true); return 0; }
if (args.Contains("--background-task-recovery-check")) { BackgroundTaskRecoveryTests.Run(); return 0; }
if (args.Contains("--resource-error-layout-check")) { ResourceErrorLayoutTests.Run(); return 0; }
if (args.Contains("--recovery-state-matrix-check")) { RecoveryStateMatrixTests.Run(); return 0; }
if (args.Contains("--render-recovery-check")) { OperationErrorTests.Recovery(); return 0; }
if (args.Contains("--discussion-navigation-check")) { DiscussionTests.RetainedReferences(); return 0; }
if (args.Contains("--verifier-navigation-check")) { MapsetVerifierTests.RetainedNavigation(); return 0; }
if (args.Contains("--aimod-navigation-check")) { AimodTests.StaleNavigation(); OperationErrorTests.StaleSelection(); return 0; }
if (args.Contains("--discussion-bounds-check")) { DiscussionTests.FractionalAnnotationBounds(); return 0; }
if (args.Contains("--storyboard-image-cache-check")) return StoryboardImageCacheTests.Run();
if (args.Contains("--storyboard-texture-pressure-check")) return StoryboardTexturePressureTests.Run();
if (args.Length == 2 && args[0] == "--difficulty-media-reuse-native-check") return DifficultyMediaReuseNativeTests.Run(args[1]);
if (args.Length == 2 && args[0] == "--difficulty-media-continuity-native-check") return DifficultyMediaReuseNativeTests.RunMap(args[1]);
if (args.Length == 4 && args[0] == "--storyboard-first-playback") return StoryboardFirstPlaybackTests.Run(args[1], args[2], int.Parse(args[3]));
if (args.Contains("--media-toggle-check")) return MediaToggleTests.Run();
if (args.Length == 2 && args[0] == "--media-toggle-native-check") return MediaToggleNativeTests.Run(args[1]);
if (args.Contains("--media-toggle-audio-check")) { StoryboardAudioTests.Run(s => s.EnableVideoStoryboard = false); return StoryboardAudioTests.Run(toggleDuringPlayback: true); }
if (args.Length == 2 && args[0] == "--media-toggle-trigger-check") return StoryboardEditorTests.Run(args[1], toggleMedia: true);
if (args.Contains("--media-integration-check")) return MediaIntegrationTests.Run();
if (args.Contains("--media-loading-regression-check")) return MediaIntegrationTests.Run(finalFour: true);
if (args.Contains("--storyboard-presentation-check")) return StoryboardPresentationTests.Run();
if (args.Contains("--storyboard-source-cache-check")) { StoryboardSourceCacheTests.Run(); return 0; }
if (args.Length == 2 && args[0] == "--storyboard-editor-check") return StoryboardEditorTests.Run(args[1]);
if (args.Length == 3 && args[0] == "--storyboard-native-pixels") return StoryboardNativePixels.Run(args[1], args[2]);
if (args.Contains("--storyboard-audio-check")) return StoryboardAudioTests.Run();
if (args.Length == 3 && args[0] == "--media-video-corpus") return MediaVideoTests.Corpus(args[1], args[2]);
if (args.Length is 3 or 4 or 5 && args[0] == "--media-native-profile") return MediaNativePerformance.Run(args[1], args[2], args.Length >= 4 ? double.Parse(args[3], System.Globalization.CultureInfo.InvariantCulture) : null, args.Length == 5 ? double.Parse(args[4], System.Globalization.CultureInfo.InvariantCulture) : 0);
if (args.Length == 4 && args[0] == "--media-native-seek") return MediaNativePerformance.Run(args[1], args[2], 10000, seekDurationMs: double.Parse(args[3], System.Globalization.CultureInfo.InvariantCulture));
if (args.Contains("--mapset-verifier-engine-check")) { MapsetVerifierTests.Engine(); return 0; }
if (args.Contains("--mapset-verifier-check")) { MapsetVerifierTests.Run(); return 0; }
if (args.Contains("--timing-alignment-check")) { TimingAlignmentUiTests.Run(); return 0; }
if (args.Contains("--timing-extent-check")) { TimingExtentUiTests.Run(); return 0; }
if (args.Contains("--selected-pen-nodes-check")) { SelectedPenNodeTests.Run(); return 0; }
if (args.Contains("--selected-pen-nodes-performance")) { SelectedPenNodeTests.RunPerformance(); return 0; }
if (args.Contains("--project-deletion-check")) { ProjectDeletionTests.Run(); return 0; }
if (args.Length == 2 && args[0] == "--history-save-performance") { HistorySavePerformance.Run(args[1]); return 0; }
if (args.Contains("--discussions-check")) { DiscussionTests.Run(); return 0; }
if (args.Contains("--storage-check")) { StorageSettingsTests.Run(); return 0; }
if (args.Contains("--history-maintenance-check")) { DeferredHistoryUiTests.Run(); return 0; }
if (args.Length == 3 && args[0] == "--library-search-profile") { LibrarySearchTests.Profile(args[1], args[2]); return 0; }
if (args.Contains("--library-search-check")) { LibrarySearchTests.Run(); return 0; }
if (args.Contains("--pattern-clipboard-check")) { PatternClipboardTests.Run(); Console.WriteLine("PASS pattern text clipboard and import"); return 0; }
if (args.Contains("--pattern-search-check")) { PatternSearchUiTests.Run(); Console.WriteLine("PASS Pattern Searcher dock"); return 0; }
if (args.Contains("--pattern-gallery-check")) { PatternGalleryUiTests.Run(); PatternEditingTests.Run(); PatternSourceTests.Run(); Console.WriteLine("PASS Pattern Gallery, editing sessions and source navigation"); return 0; }
if (args.Contains("--cross-difficulty-clipboard-check")) { CrossDifficultyClipboardTests.Run(); Console.WriteLine("PASS mapset clipboard, target settings, independent SV, undo and rejection"); return 0; }
if (args.Length == 3 && args[0] == "--new-difficulty-profile") return NewDifficultyPerformance.Run(args[1], args[2]);
if (args.Contains("--new-difficulty-check")) { NewDifficultyTests.Run(); Console.WriteLine("PASS difficulty copies, templates, persistence and cancellation"); return 0; }
if (args.Contains("--my-maps-check")) { MyMapsTests.Run(); return 0; }
if (args.Contains("--map-import-settings-check")) { MapImportSettingsTests.Run(); Console.WriteLine("PASS global map import settings, remembered choices and FA confidence thresholds"); return 0; }
if (args.Contains("--slider-batch-check")) { SliderBatchTests.Run(); NativeImportedPathTests.Run(); WorkspaceSaveTests.Run(); CrossCanvasEditingTests.Run(); SliderInteractionTests.LegacyContextConversion(); Console.WriteLine("PASS import defaults, fitted batch conversion, scope, paths, saves and undo"); return 0; }
if (args.Contains("--osu-link-check")) { OsuLinkTests.Run(); TimeJumpTests.Run(); SettingsTests.Layout(); Console.WriteLine("PASS osu! editor links, routing, activation and settings"); return 0; }
if (args.Contains("--collaboration-check")) { CollaborationMappingUiTests.Run(); return 0; }
if (args.Contains("--cache-lifetime-check")) { CacheLifetimeTests.Run(); Console.WriteLine("PASS closed difficulty data is collectible after both canvases and clipboard use"); return 0; }
if (args.Contains("--dirty-exit-check")) { DirtyExitTests.Run(); DiscardConfirmationTests.Run(); Console.WriteLine("PASS dirty exit choices and nonblocking background checks"); return 0; }
if (args.Contains("--fa-only-check")) { FaOnlyUiTests.Run(); SongDockTests.Run(); Console.WriteLine("PASS FA-only creation, per-difficulty settings and Songs file policy"); return 0; }
if (args.Contains("--full-sync-check")) { FullSynchronizationTests.Run(); SynchronizationUiTests.Run(); VersionHistoryUiTests.Run(); Console.WriteLine("PASS full synchronization confirmation, connections, backups and restoration"); return 0; }
if (args.Contains("--simplified-sync-check")) { SimplifiedSynchronizationTests.Run(); return 0; }
if (args.Contains("--sync-details-check")) { SyncTabsTests.Run(); Console.WriteLine("PASS playable object details and synchronization tabs"); return 0; }
if (args.Contains("--faz-check")) { FazTests.Run(); return 0; }
if (args.Contains("--native-difficulty-import-check")) { NativeDifficultyImportTests.Run(); return 0; }
if (args.Contains("--fad-check")) { FadTests.Run(); return 0; }
if (args.Length == 2 && args[0] == "--legacy-edit-map") { LegacyDropletWorkerTests.FirstEdits(ProjectSerializer.ReadFile(args[1])); Console.WriteLine("PASS first note placement and deletion without conversion dialogs"); return 0; }
if (args.Contains("--synchronization-wait-check")) { SynchronizationWaitTests.Run(); Console.WriteLine("PASS background input and explicit synchronization waits"); return 0; }
if (args.Contains("--project-save-check")) { ProjectSaveTests.Run(); DifficultySaveTests.Run(); WorkspaceSaveTests.Run(); PerformanceSchedulingTests.Save(); return 0; }
if (args.Contains("--difficulty-save-check")) { DifficultySaveTests.Run(); Console.WriteLine("PASS project background saves and recovery"); return 0; }
if (args.Contains("--difficulty-save-performance")) { DifficultySavePerformance.Run(); return 0; }

if (args.Contains("--note-precision-check")) { PrecisionIndicatorTests.Run(); Console.WriteLine("PASS Precision indicator selection, placement and workspace state"); return 0; }
if (args.Contains("--movement-overlay-check")) { AssistToolsTests.MovementOverlay(); Console.WriteLine("PASS Movement overlay fractional bounds and input"); return 0; }
if (args.Contains("--beatmap-randomizer-check")) { BeatmapRandomizerTests.Run(); Console.WriteLine("PASS Beatmap Randomizer availability and canvas placement"); return 0; }
if (args.Contains("--canvas-feedback-check")) { CanvasFeedbackTests.Run(); Console.WriteLine("PASS Canvas rotation, metadata, native streams, placement and timing feedback"); return 0; }
if (args.Contains("--curve-edit-check")) { SliderModeInteractionTests.SwitchArAndLocalPenEdit(); SliderModeInteractionTests.InsertDeleteAndBoundary(); SliderModeInteractionTests.GlobalModeMenu(); Console.WriteLine("PASS Local curve editing, mode switching and undo"); return 0; }
if (args.Contains("--canvas-feedback-performance")) { CanvasFeedbackPerformance.Run(); return 0; }
if (args.Contains("--rotation-preview-performance")) { CanvasFeedbackPerformance.RunRotation(); return 0; }
if (args.Contains("--timing-sv-performance")) { TimingVelocityTests.Benchmark(); return 0; }
if (args.Contains("--timing-sv-check")) { TimingVelocityTests.Run(); Console.WriteLine("PASS Timing SV display, locking, editing and persistence"); return 0; }
if (args.Contains("--timing-feedback-check")) { TimingEditorTests.Run(); TimingEditorTests.Waveform(); TimingFeedbackTests.Run(); TimingClipboardTests.Run(); Console.WriteLine("PASS Timing setup, waveform, shortcuts, precision and range selection"); return 0; }

if (args.Contains("--note-snap-check")) { NoteSnapTests.InspectBeatPosition(); Console.WriteLine("PASS nearest note beat snap recognition"); return 0; }

if (args.Contains("--slider-endpoint-snap-check")) { SliderEndpointSnapTests.Run(); Console.WriteLine("PASS independent slider endpoint snapping"); return 0; }
if (args.Contains("--slider-endpoint-snap-performance")) { SliderEndpointSnapTests.Performance(); return 0; }

if (args.Contains("--independent-sv-check")) { IndependentSliderSvTests.Run(); Console.WriteLine("PASS Independent Legacy SV, overlap and editing"); return 0; }

if (args.Contains("--legacy-droplet-modes-check")) { LegacyDropletModeTests.Run(); Console.WriteLine("PASS Legacy and FSlider droplet modes, history and persistence"); return 0; }
if (args.Contains("--droplet-defaults-check")) { DropletDefaultsTests.Run(); Console.WriteLine("PASS Global droplet defaults and restart restoration"); return 0; }

if (args.Contains("--volume-popover-check")) { VolumePopoverTests.Run(); Console.WriteLine("PASS Volume popover mouse, keyboard, wheel and fade"); return 0; }
if (args.Contains("--window-preferences-check")) { WindowPreferenceTests.Run(); Console.WriteLine("PASS Window and canvas preferences"); return 0; }

if (args.Contains("--legacy-droplet-worker-check"))
{
    LegacyDropletWorkerTests.Run(); Console.WriteLine("PASS Background Legacy droplet validation"); return 0;
}

if (args.Contains("--slider-canvas-choice-check"))
{
    CrossCanvasEditingTests.Run(); ClipboardMultiTests.MixedCutIsOneTransaction();
    ClipboardMultiTests.MixedBatchPreservesSnapshotAndOrder(); ClipboardTests.ImportedAndBananaMetadata();
    StreamShortcutTests.HoldInSelectionBox(); MixedSliderTests.Import();
    string savedLanguage = FruitsAtelier.Localization.Strings.Language;
    try { FruitsAtelier.Localization.Strings.SetLanguage("zh-CN"); MultiSelectionTests.ObjectBoxAndParentDedup(); }
    finally { FruitsAtelier.Localization.Strings.SetLanguage(savedLanguage); }
    InspectorSectionTests.Run();
    Console.WriteLine("PASS cross-canvas operations and shape choices"); return 0;
}

if (args.Contains("--osu-canvas-check"))
{
    OsuCanvasRenderTests.Run(); OsuCanvasInputTests.Run(); CanvasOverscanTests.Run();
    Console.WriteLine("PASS osu canvas rendering, native editing and mode boundaries"); return 0;
}
if (Array.IndexOf(args, "--osu-collections-read") is var osuRead && osuRead >= 0)
{
    var catalog = OsuCollectionCatalog.Read(args[osuRead + 1]);
    Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(new { catalog.Available, Collections = catalog.Collections.Select(c => new { c.Name, Members = c.Hashes.Count, Paths = c.Paths.Select(path => new { Path = path, Exists = File.Exists(path), Difficulty = File.Exists(path) ? LibraryDatabase.ReadMetadata(path)?.Difficulty : null }) }) }));
    return catalog.Available ? 0 : 1;
}
if (args.Contains("--osu-collections-check")) { OsuCollectionTests.Run(); return 0; }
if (args.Contains("--library-organization-check")) { OsuCollectionTests.Run(); LibraryOrganizationTests.Run(); LibraryFavouriteTests.Run(); LibraryTests.Run(); LibraryScaleTests.Pagination(); Console.WriteLine("PASS Library sorting, grouping, collections, visits and persistence"); return 0; }

if (args.Contains("--library-updates-check")) { LibraryBeatmapUpdateTests.Run(); return 0; }
if (args.Contains("--library-category-cache-check")) { LibraryCategoryCacheTests.Run(); return 0; }

if (args.Contains("--library-startup-profile")) { LibraryPersistentCacheTests.ProfileExisting(); return 0; }

if (args.Contains("--library-persistent-cache-check")) { LibraryPersistentCacheTests.Run(); return 0; }

if (args.Contains("--library-incremental-check"))
{
    LibrarySearchTests.Run(); LibraryCategoryCacheTests.Run(); LibraryPersistentCacheTests.Run(); LibraryIncrementalTests.Run(); LibraryScanProgressTests.Run(); LibraryResponsivenessTests.Run();
    Console.WriteLine("PASS Library incremental indexing and background interaction"); return 0;
}
if (args.Contains("--benchmark-library-loading")) return LibraryIncrementalTests.Benchmark();

if (args.Length == 2 && args[0] == "--movement-placement-performance") return EditorPerformance.RunFruitPlacement(args[1], movement: true);

if (args.Contains("--break-preview-check"))
{
    BreakRecalculationTests.MovementPreview(); BreakRecalculationTests.Placement();
    BreakRecalculationTests.DurationAndCancellation(); BreakRecalculationTests.RemovalAndNearbyPlacement();
    Console.WriteLine("PASS Break projection, movement preview, placement and undo"); return 0;
}

if (args.Contains("--break-overlap-check"))
{
    TimelineOverviewTests.OverlappingBreakEditing(); TimelineOverviewTests.BreakEdgeEditing(); TimelineOverviewTests.InsertBreakButton();
    BreakRecalculationTests.SplitEditedBreakDeletion();
    BreakRecalculationTests.CompressedEditedBreakDeletion();
    Console.WriteLine("PASS Overlapping break additions, edge previews, cancellation and undo"); return 0;
}

if (args.Contains("--timeline-layout-check"))
{
    TimelineLayoutTests.Run(); TimelineOverviewTests.TransportControls(); TimelineOverviewTests.Run(); TimelineOverviewTests.DetailMarkers();
    ObjectTimelineTests.SpeedControls(); ObjectTimelineTests.SimultaneousStacks(); ObjectTimelineTests.NavigationAndSelection(); TimeJumpTests.Run();
    MappingSessionTests.SnapAndVolume(); WheelGestureTests.Run();
    TimelineDragTests.ReturnToStart(); TimelineDragTests.ClickAndLimits();
    Console.WriteLine("PASS Resizable timelines, compact transport, speed selector and input"); return 0;
}

if (args.Contains("--editor-theme-check")) { EditorThemeTests.Run(); SettingsTests.Layout(); Console.WriteLine("PASS Editor themes, preview, persistence and settings layout"); return 0; }
if (args.Contains("--ui-scale-check")) { UiScaleTests.Run(); SettingsTests.Layout(); DisplaySettingsTests.Run(); Console.WriteLine("PASS UI scale preferences, layout and input"); return 0; }

if (args.Contains("--conversion-docks-check")) { ConversionDockShortcutTests.Run(); PatternNotesTests.Run(); Console.WriteLine("PASS Conversion dock shortcuts, action menus and live editing"); return 0; }

if (args.Contains("--aimod-check")) { AimodTests.Run(); AimodTests.TableAndDock(); ObjectStructureTests.StreamsAndAnchors(); Console.WriteLine("PASS AiMod UI, table, docking and shortcut"); return 0; }

if (args.Contains("--group-drag-boundary-check")) { GroupDragBoundaryTests.Run(); Console.WriteLine("PASS Group drag boundaries, conversion, export and undo"); return 0; }

if (args.Contains("--inspector-panels-check")) { InspectorSectionTests.Run(); InspectorPanelsTests.Run(); SongDockTests.Run(); Console.WriteLine("PASS Inspector sections, endpoint labels, metrics and Song Setup categories"); return 0; }

if (args.Contains("--song-dock-check")) { SongDockTests.Run(); SongSetupTests.Run(); SongSynchronizationTests.Run(); DropletRandomizationTests.Run(); Console.WriteLine("PASS Song Setup dock, metadata, colours and randomization"); return 0; }

if (args.Contains("--pattern-notes-check")) { PatternNotesTests.Run(); Console.WriteLine("PASS Pattern and Notes dock editing and persistence"); return 0; }

if (args.Contains("--docking-check"))
{
    DockingTests.Run(); DockPersistenceTests.Run(); DifficultyCurveSidebarTests.LayoutAndSeeking(); PreviewSidebarTests.DisplayModesAndOverscan();
    CanvasZoomTests.DefaultsAndReset(); CanvasZoomTests.SliderAndWheel(); CanvasZoomTests.PlaybackAndLanguages();
    MainCurveSelectionOpacity();
    Console.WriteLine("PASS Docking, workspace toolbar, isolation and sidebars"); return 0;
}

if (args.Contains("--distance-snap-check"))
{
    DistanceSnapPresetTests.DeletePresetBadge(); DistanceSnapPresetTests.Collinear();
    DistanceSnapPresetTests.Snapping(); DistanceSnapPresetTests.BaseDistance();
    DistanceSnapPresetTests.ExistingSliderPreservation(); DistanceSnapPresetTests.DynamicBaseRange();
    DistanceSnapPresetTests.PresetDistancePreservation(); DistanceSnapPresetTests.Dialog();
    LazerDistanceSettingsTests.Run();
    Console.WriteLine("PASS Mapping and lazer distance snap configuration, persistence and preview"); return 0;
}
if (args.Contains("--object-snap-check")) { ObjectSnapTests.Run(); Console.WriteLine("PASS Object snap ranges, placement and preferences"); return 0; }


if (args.Contains("--same-time-placement-check")) { ToolPaletteTests.SameTimePlacement(); SliderHeadReplacementTests.OnCompletion(); OsuCanvasInputTests.SameTimePlacement(); ExperimentalSnapTests.Run(); Console.WriteLine("PASS same-time placement and experimental settings"); return 0; }

if (args.Contains("--experimental-snap-check")) { ExperimentalSnapTests.Run(); Console.WriteLine("PASS Experimental snap settings, wheel and Stream/Stack"); return 0; }

if (args.Contains("--independent-scale-check")) { IndependentCanvasScaleTests.Run(); Console.WriteLine("PASS Independent canvas scales, pan, persistence and timeline limits"); return 0; }

string startupLanguage = FruitsAtelier.Localization.Strings.Language;
if (args.Contains("--acknowledgements-check"))
{
    try { AcknowledgementsTests.Run(); FirstRunSetupTests.Run(); Console.WriteLine("PASS Acknowledgements and first-run setup"); return 0; }
    catch (Exception error) { Console.Error.WriteLine(error); return 1; }
}
if (args.Contains("--legacy-v7-check"))
{
    SynchronizationUiTests.LegacyFormat(); ExternalResourceTests.Run();
    Console.WriteLine("PASS v7 format review and mixed-version OSZ import"); return 0;
}
// Existing interaction fixtures use Chinese labels explicitly.
FruitsAtelier.Localization.Strings.SetLanguage("zh-CN");

if (args.Contains("--banana-edit-check")) { BananaEditTests.Run(); StackDockTests.Run(); Console.WriteLine("PASS Banana edit dialog and grouped gestures"); return 0; }

if (args.Contains("--library-opening-check"))
{
    try { LibraryOpeningTests.Run(); LibraryDoubleClickTests.Run(); LibraryNavigationTests.Run(); Console.WriteLine("PASS Library opening responsiveness, publication and failure checks"); return 0; }
    catch (Exception error) { Console.Error.WriteLine(error); return 1; }
}

if (args.Contains("--multiview-check"))
{
    try { MultiviewTests.Run(); Console.WriteLine("PASS Catch multiview and comparison library"); return 0; }
    catch (Exception error) { Console.Error.WriteLine(error); return 1; }
}
if (args.Contains("--mapping-canvas-check"))
{
    try
    {
        MappingCanvasBackgroundTests.Run(); CanvasGridSettingsTests.Run(); MovementLabelSettingsTests.Run(); DistanceEditingTests.Labels(); CanvasBackgroundDimControlTests.Run(); SettingsTests.Layout(); SettingsTests.IndicatorColours();
        DisplaySettingsTests.Run(); TestplayPresentationTests.ControlsAndBackground();
        Console.WriteLine("PASS Mapping canvas backgrounds, preferences, replacement and presentation checks"); return 0;
    }
    catch (Exception error) { Console.Error.WriteLine(error); return 1; }
}
if (args.Contains("--hitsound-copier")) { HitsoundCopierUiTests.Run(); Console.WriteLine("PASS Hitsound Copier UI"); return 0; }
if (args.Contains("--sample-banks")) { SampleBankTests.Run(); Console.WriteLine("PASS sample bank editing"); return 0; }
if (args.Contains("--hitsound-check"))
{
    try { HitsoundTests.Run(); Console.WriteLine("PASS Catch hitsound playback checks"); return 0; }
    catch (Exception error) { Console.Error.WriteLine(error); return 1; }
}
#if WINDOWS
if (args.Length == 2 && args[0] == "--audio-settings-restart-native-check")
{
    try { AudioSettingsRestartNativeTests.Run(args[1]); return 0; }
    catch (Exception error) { Console.Error.WriteLine(error); return 1; }
}
#endif
if (args.Contains("--audio-diagnostics-settings-check"))
{
    try { AudioDiagnosticSettingsTests.Run(); SettingsPreferencesTests.Run(); SettingsTests.Layout(); Console.WriteLine("PASS Audio diagnostics and settings checks"); return 0; }
    catch (Exception error) { Console.Error.WriteLine(error); return 1; }
}
if (args.Contains("--benchmark-editing")) return EditorPerformance.Run();
if (args.Contains("--timeline-range-check"))
{
    TimelineRangeTests.Run(); BananaEditTests.Run();
    ObjectTimelineTests.PatternNewCombo(); ObjectTimelineTests.SimultaneousStacks();
    ObjectTimelineTests.SkinColours(); ObjectTimelineTests.Stacking();
    ObjectTimelineTests.TimingCacheInvalidation(); ObjectTimelineTests.CachedDurationsFollowEdits();
    ObjectTimelineTests.ReverseMarkers(); ObjectTimelineTests.TailReverses();
    ObjectTimelineTests.NavigationAndSelection(); ObjectTimelineTests.BoxAndDelete();
    ObjectTimelineTests.PlaybackMarquee(); ObjectTimelineTests.MoveAndNavigate();
    Console.WriteLine("PASS Indexed timeline visibility, banana segments, selection, tails and undo"); return 0;
}
if (args.Contains("--object-timeline-check"))
{
    try
    {
        ObjectTimelineTests.ConvertedPatterns(); ObjectTimelineTests.PatternNewCombo(); ObjectTimelineTests.SkinColours();
        ObjectTimelineTests.SimultaneousStacks(); ObjectTimelineTests.Stacking();
        ObjectTimelineTests.TimingCacheInvalidation();
        ComboGroupingTests.Run();
        Console.WriteLine("PASS Object timeline patterns, skins, stacking and undo"); return 0;
    }
    catch (Exception error) { Console.Error.WriteLine(error); return 1; }
}
if (args.Contains("--slider-draft-check"))
{
    try
    {
        DraftConversionTests.Run(); ToolPaletteTests.NoDuplicateDraftGhost();
        SliderDrawingTests.Run(); SliderModeInteractionTests.GlobalModeMenu();
        ToolPaletteTests.DraftRemovalAndStraight(); ToolPaletteTests.SliderCombo();
        Console.WriteLine("PASS Slider draft heads, previews, completion, cancellation, undo and export"); return 0;
    }
    catch (Exception error) { Console.Error.WriteLine(error); return 1; }
}
if (args.Contains("--catch-stars-check")) { DifficultyTabTests.Editing(); DifficultyTabTests.PreviewRatings(); DifficultyTabTests.AsyncRatings(); Console.WriteLine("PASS Catch stars editing, undo, CS, preview mods and async cache"); return 0; }
if (args.Contains("--difficulty-tabs-check")) { DifficultyTabTests.SortAscending(); DifficultyTabTests.ReorderAndPin(); DifficultyTabTests.Layout(); DifficultyTabTests.Overflow(); DifficultyTabTests.MultipleRows(); ProjectTests.Run(); Console.WriteLine("PASS Difficulty tab sorting, dragging, pins, overflow and multiple rows"); return 0; }

if (args.Contains("--difficulty-sort-check")) { DifficultyTabTests.SortAscending(); Console.WriteLine("PASS Ascending difficulty sorting"); return 0; }
if (args.Length == 2 && args[0] == "--project-memory-performance") return ProjectMemoryPerformance.Run(args[1]);
if (args.Length == 2 && args[0] == "--difficulty-switch-performance") return DifficultySwitchPerformance.Run(args[1]);
if (args.Contains("--first-run-setup-check"))
{
    try { FirstRunSetupTests.Run(); SettingsTests.Layout(); TestplayStartupDelayTests.LeadIn(); Console.WriteLine("PASS First-run setup and settings layout"); return 0; }
    catch (Exception error) { Console.Error.WriteLine(error); return 1; }
}
if (args.Contains("--sv-performance")) return SliderMultiplierTests.Performance();
if (args.Contains("--sv-check")) { SliderMultiplierTests.Run(); Console.WriteLine("PASS Base SV compensation, playback, persistence and undo"); return 0; }
if (args.Contains("--performance-scheduling")) return PerformanceSchedulingTests.Benchmark();
if (args.Length == 2 && args[0] == "--fruit-placement-performance") return EditorPerformance.RunFruitPlacement(args[1]);
if (args.Length == 2 && args[0] == "--testplay-edit-performance") return EditorPerformance.RunTestplayEditing(args[1]);
if (args.Length > 0 && args[0] == "--benchmark-library") return LibraryScaleTests.Benchmark(args.Length > 1 ? args[1] : null);
if (args.Length is 2 or 3 && args[0] == "--map-performance") return EditorPerformance.RunMap(args[1], startMs: args.Length == 3 ? double.Parse(args[2], System.Globalization.CultureInfo.InvariantCulture) : 89038);
if (args.Length == 2 && args[0] == "--lazer-map-performance") return EditorPerformance.RunMap(args[1], lazer: true);
if (args.Length == 2 && args[0] == "--slider-drag-performance") return EditorPerformance.RunSliderDrag(args[1]);
if (args.Length == 2 && args[0] == "--slider-draft-performance")
{
    try { return EditorPerformance.RunSliderDraft(args[1]); }
    catch (Exception error) { Console.Error.WriteLine(error); return 1; }
}
if (args.Length == 2 && args[0] == "--anchor-drag-performance")
{
    try { return EditorPerformance.RunAnchorDrag(args[1]); }
    catch (Exception error) { Console.Error.WriteLine(error); return 1; }
}

if (args.Length == 2 && args[0] == "--legacy-map") return LegacyAlignmentTests.InspectMap(args[1]);

if (args.Contains("--coordinate-readout-check"))
{
    CoordinateReadoutTests.Run();
    Console.WriteLine("PASS Catch X and osu XY coordinate readouts");
    return 0;
}

if (args.Contains("--lazer-editing-check"))
{
    LazerSettingsTests.Run();
    LazerDistanceSettingsTests.Run();
    LazerInputTests.NavigationAndBindings();
    LazerInputTests.SeekAndDivisorFamilies();
    LazerInputTests.MouseDeletionAndContext();
    LazerInputTests.DragSnappingAndHiddenHits();
    LazerPresentationTests.Run();
    LazerCanvasTests.Run();
    Console.WriteLine("PASS Lazer editing settings, input, presentation, catcher and guides");
    return 0;
}

var tests = new (string Name, Action Run)[]
{
    ("Library difficulty rows use descending star order", LibraryDifficultyOrderTests.Run),
    ("Hitsounding navigation and held edits", HitsoundingNavigationTests.Run),
    ("Hitsounding feedback preserves drafts, ramps, selection and clipboard", HitsoundingFeedbackTests.Run),
    ("Mapping BPM flags and Hitsounding timing tracks preserve content and red positions", TimingPresentationTests.Run),
    ("Fruit placement ignores canvas padding", FeedbackBugTests.PlacementBounds),
    ("Draft double-click creates boundaries with hidden slider paths", FeedbackBugTests.HiddenPathDoubleClick),
    ("Timeline object drags scroll at edges and retain one undo", FeedbackBugTests.TimelineEdges),
    ("Timing clipboard menus preserve selection and copy feedback fades", TimingClipboardTests.Run),
    ("Aspire mapping tools and dodge preview", AspireTests.Run),
    ("Slider BPM presets, custom input, placement, history and red visibility", SliderBpmTests.Run),
    ("Storyboard sources retain scenes across unrelated General edits", StoryboardSourceCacheTests.Run),
    ("Opening a map offers undoable object and timing alignment", TimingAlignmentUiTests.Run),
    ("Stored Beatmap Randomizer settings preserve layout and authored coordinates", BeatmapRandomizerTests.Run),
    ("Pattern Searcher dock filters, seeks and refreshes after edits", PatternSearchUiTests.Run),
    ("Pattern Gallery preserves previews, placement and editing sessions", () => { PatternGalleryUiTests.Run(); PatternEditingTests.Run(); PatternSourceTests.Run(); }),
    ("Discussions, replies, annotations and timestamp navigation", DiscussionTests.Run),
    ("Collab Mapping panel edits per-difficulty references and synchronizes sources", CollaborationMappingUiTests.Run),
    ("osu canvas renders standard objects and retains source identities", OsuCanvasRenderTests.Run),
    ("osu canvas edits native geometry and enforces slider representations", OsuCanvasInputTests.Run),
    ("Both canvases render beneath tool palettes without changing logical coordinates", CanvasOverscanTests.Run),
    ("Legacy droplet validation stays responsive and rejects stale or failed results", LegacyDropletWorkerTests.Run),
    ("Library updates affected directories while cached cards remain usable", LibraryIncrementalTests.Run),
    ("Lazer editing mode preserves settings and explicit lighting policy", LazerSettingsTests.Run),
    ("Lazer shortcuts retain independent mapping behavior", LazerInputTests.NavigationAndBindings),
    ("Lazer seeks and divisor families follow the editor clock", LazerInputTests.SeekAndDivisorFamilies),
    ("Lazer pointer actions support context menus and undoable quick deletion", LazerInputTests.MouseDeletionAndContext),
    ("Lazer placement and dragging use fixed-speed guides and visible hits", LazerInputTests.DragSnappingAndHiddenHits),
    ("Lazer presentation interpolates without extra audio seeks or content changes", LazerPresentationTests.Run),
    ("Lazer canvas draws catcher, lighting and distance guides", LazerCanvasTests.Run),
    ("Lazer DS speed preferences are global and preserve fixed guides", LazerDistanceSettingsTests.Run),
    ("Banana shower dialog previews exported RNG and edits grouped ranges", BananaEditTests.Run),
    ("F12 screenshots repeat once and preserve dialogs, playback and content", ScreenshotTests.Shortcut),
    ("Hitsound Copier modes, new Diff and undo", HitsoundCopierUiTests.Run),
    ("Testplay opening preparation and audio boundary", TestplayTests.OpeningPreparation),
    ("Held quick retry dims over 300 ms, clicks once and cancels on release while running or paused", FeedbackInteractionTests.Retry),
    ("Previous-save rollback requires history, confirmation and supports undo", FeedbackInteractionTests.PreviousSave),
    ("Timeline navigation and history reveal offscreen changes", FeedbackInteractionTests.Navigation),
    ("Z/V seek map boundaries during selection and object dragging", ShortcutRoutingTests.ObjectBoundarySeeking),
    ("Slider endpoint drags retain navigation, playback and cancellation", FeedbackInteractionTests.TailNavigation),
    ("Tags wrap with row-aware editing and droplet lock persists", FeedbackInteractionTests.TagsAndPreference),
    ("Overlapping timeline markers and unmapped section breaks remain visible", FeedbackInteractionTests.MarkersAndBreak),
    ("Independent droplet defaults persist and initialize new projects and FSliders", DropletDefaultsTests.Run),
    ("Legacy and FSlider droplet modes support mixed selection, history and persistence", LegacyDropletModeTests.Run),
    ("Selection boxes scale and move consecutive parents with anchor priority and atomic undo", SelectionTransformTests.Run),
    ("Selection drag bounds follow generated fruits and droplets while handles stay free", SelectionTransformTests.DragBoundsFollowPlayableObjects),
    ("Fractional group drag boundaries preserve fruits, export and undo", GroupDragBoundaryTests.Run),
    ("Droplet mode actions, setup drafts and manual corrections stay within one diff", DropletRandomizationTests.Run),
    ("Audio projects require metadata, copy audio and optionally link one Songs difficulty", AudioProjectTests.Run),
    ("Timing red insertion and deletion retain saving and slider export", TimingSaveFeedbackTests.Run),
    ("Slider drafts defer full-map conversion and publish only matching validated snapshots", DraftConversionTests.Run),
    ("Freehand and guided FSlider placement", SliderDrawingTests.Run),
    ("Synchronization category tabs explain object changes and preserve choices", SyncTabsTests.Run),
    ("Library checks visible map versions and confirms selected external files", LibraryBeatmapUpdateTests.Run),
    ("Simplified synchronization resolves ancillary changes and cancellation restores Library input", SimplifiedSynchronizationTests.Run),
    ("AiMod panel checks objects, scopes focused input, navigates errors and preserves undo", AimodTests.Run),
    ("AiMod table resizes, reorders, copies and docks without content edits", AimodTests.TableAndDock),
    ("Background workspace saves isolate input and acknowledge only their snapshot", PerformanceSchedulingTests.Save),
    ("Closed difficulty caches release document and exported geometry", CacheLifetimeTests.Run),
    ("Project saves retain newer edits, navigation and recoverable publication", DifficultySaveTests.Run),
    ("Blocked operations show synchronization progress only on demand", SynchronizationWaitTests.Run),
    ("Native testplay copies state at render while retaining the driver clock", PerformanceSchedulingTests.NativeTestplayCapture),
    ("Background synchronization retries retain dirty edits and explicit publication archives one recovery round", PerformanceSchedulingTests.SynchronizationRetry),
    ("Difficulty FA-only settings preserve default generation and control external file removal", FaOnlyUiTests.Run),
    ("Difficulty copies and template management preserve source content and settings", NewDifficultyTests.Run),
    ("Full synchronization confirms replacement, keeps unchanged connections and exposes its backup", FullSynchronizationTests.Run),
    ("Version history previews and restores changed and deleted difficulties with undo and modal isolation", VersionHistoryUiTests.Run),

    ("Playback note saves keep input responsive and retain edits made during publication", SynchronizationUiTests.PlaybackSave),
    ("FA metadata and notes export against resolved osu versions while retaining undo", SynchronizationUiTests.LocalBreaks),
    ("Synchronization failures wrap and scroll without editing content", SynchronizationUiTests.FailureText),
    ("Section synchronization pages large Events and applies complete text", SynchronizationUiTests.SectionText),
    ("Timing synchronization reviews one green line amongst generated SV", SynchronizationUiTests.TimingRows),
    ("Timeline converted patterns show independent fruits and combo numbers", ObjectTimelineTests.ConvertedPatterns),
    ("Timeline pattern fruits edit internal NC while move and delete retain the whole parent", ObjectTimelineTests.PatternNewCombo),
    ("Timeline skin uses combo-coloured tracks and hitcircle endpoints", ObjectTimelineTests.SkinColours),
    ("Workspace storage settings show usage and clear caches without editing maps", StorageSettingsTests.Run),
    ("Automatic sync defers retention to idle Library maintenance", DeferredHistoryUiTests.Run),
    ("Mapping right-click deletes the marquee selection in one undo", MappingSessionTests.RightClickSelection),
    ("Mapping selection reversal and contextual horizontal nudges", MappingSessionTests.ReverseAndNudge),
    ("Mapping Snap families and overview volume routing", MappingSessionTests.SnapAndVolume),
    ("Mapping boundary distances, DS equality and pointer exit", MappingSessionTests.DistanceAndHover),
    ("Mapping marquee playback and banana timeline resizing", MappingSessionTests.MarqueeAndBanana),
    ("Selected object end-to-start gaps in Catch DS Indicator", SelectionGapTests.Run),
    ("Testplay fruit stack display preferences", FruitStackSettingsTests.Run),
    ("Mapping independent zoom and Combo preferences", MappingSessionTests.Preferences),
    ("Mapping per-difficulty editing preferences survive restart", MappingSessionTests.MapPreferences),
    ("Object snap follows musical ranges and preserves time and preferences", ObjectSnapTests.Run),
    ("Mapping Combo visibility and configured dash brightness", MappingSessionTests.TestplayDisplay),
    ("Clearing internal slider nodes preserves endpoints and batch undo", ClearSliderNodesTests.Run),
    ("Display settings persist, cancel drafts and preserve beatmap content", DisplaySettingsTests.Run),
    ("Editor themes preview, cancel and persist without changing content", EditorThemeTests.Run),
    ("UI scale defaults, steps, draft cancellation and persistence preserve content", UiScaleTests.Run),
    ("Window and canvas display preferences persist without content edits", WindowPreferenceTests.Run),
    ("Fullscreen settings and Alt Enter preserve drafts, content and testplay", FullscreenSettingsTests.Run),
    ("Cross-canvas object operations and explicit shape-edit choices", CrossCanvasEditingTests.Run),
    ("Performance diagnostics aggregate slow intervals without changing editor content", PerformanceMetricsTests.Run),
    ("Release audio diagnostic settings persist, scroll and export without blocking", AudioDiagnosticSettingsTests.Run),
    ("Settings audio and skin controls share preferences with original entry points", SettingsPreferencesTests.Run),
    ("Varispeed settings and testplay exit speed", PlaybackPreferenceTests.Run),
    ("First-run setup persists preferences, isolates auditions and supports debug replay", FirstRunSetupTests.Run),
    ("Acknowledgements require explicit persisted consent before startup", AcknowledgementsTests.Run),
    ("Shortcut routing isolates Timing object nudges and preserves navigation", ShortcutRoutingTests.TimingPage),
    ("Shortcut routing rejects unsupported Compose and Timing modifiers", ShortcutRoutingTests.Modifiers),
    ("Arrow seeking uses whole beats during playback and subdivisions while paused", ShortcutRoutingTests.PlaybackSeeking),
    ("Paused arrows align off-grid positions and cross timing boundaries", ShortcutRoutingTests.PausedSeekingSnaps),
    ("Compose pauses align with Snap while Timing pauses retain exact transport time", PauseSnapTests.UserPause),
    ("Timing current-time offsets use integer milliseconds and taps apply after ten samples", TimingFeedbackTests.Run),
    ("Canvas rotation, metadata, native streams, placement and timing feedback", CanvasFeedbackTests.Run),
    ("Pause snapping waits for confirmation and isolates other transport operations", PauseSnapTests.PauseIsolation),
    ("Shortcut routing exports from Timing while preserving window focus", ShortcutRoutingTests.Export),
    ("Shortcut routing prioritizes language dropdown navigation", ShortcutRoutingTests.LanguageMenu),
    ("Timing SV display, locking, editing and persistence", TimingVelocityTests.Run),
    ("Timing setup drafts, shortcuts, clipboard, undo and narrow bilingual layout", TimingEditorTests.Run),
    ("Moved Legacy slider tails remain reachable through navigation and history", TimingExtentUiTests.Run),
    ("Selected Pen controls preserve handle rendering and hit order", SelectedPenNodeTests.Run),
    ("Timing SV entry and DS unit switching preserve gameplay, persistence and undo", SliderMultiplierTests.Run),
    ("Timing metronome schedules beat and Ctrl snap ticks without duplicate playback", TimingEditorTests.Metronome),
    ("Timing waveform zoom, cached audio and red-line selection", TimingEditorTests.Waveform),
    ("Wheel modifiers distinguish snapping zoom and navigation", WheelGestureTests.Run),
    ("Canvas axis colors only marked times and spans marker lines", CanvasBookmarkTests.AxisColorsAndLines),
    ("Dense canvas bookmarks preserve labels, history and source data", CanvasBookmarkTests.DenseAxisMarks),
    ("Draft tools and editor shortcuts respect modifiers", DraftToolShortcutsTests.Run),
    ("Volume popover buttons, bars, keyboard and fade", VolumePopoverTests.Run),
    ("Testplay Alt arrows show volume controls without moving the catcher", VolumePopoverTests.TestplayShortcuts),
    ("Testplay bound arrows control gameplay and movement preserves volume fading", VolumePopoverTests.GameplayBindingsAndFade),
    ("Testplay volume bars accept clicks and drags after keyboard and wheel shortcuts", VolumePopoverTests.TestplayPointer),
    ("Automatic NC follows beat intervals, slider crossings and manual overrides", AutoComboTests.Run),
    ("New Combo grouping refreshes on first edit and undo/redo", ComboGroupingTests.Run),
    ("Completing an FSlider replaces same-time fruits across coordinates and undoes atomically", SliderHeadReplacementTests.OnCompletion),
    ("Final stream fruit accepts lower-half hit and box movement translates the stream", StreamFruitDragTests.Run),
    ("Stream middle fruits edit isolated samples and endpoints drag with undo and cancellation", StreamFruitDragTests.EditEvents),
    ("Shared Testplay and Preview mod combinations", TestplayModTests.Run),
    ("Testplay lead-in starts early, returns to selection and persists settings", TestplayStartupDelayTests.LeadIn),
    ("Empty canvas clicks clear selection without seeking", EmptyCanvasTests.Run),
    ("Song Setup explicitly synchronizes metadata, colours and design", SongSynchronizationTests.Run),
    ("Project save publishes all dirty difficulties and synchronized metadata", ProjectSaveTests.Run),
    ("Song Setup keeps metadata local and explicitly synchronizes set settings", SongSetupTests.Run),
    ("Song Setup docks, scrolls and applies cancellable drafts", SongDockTests.Run),
    ("Dock layout settings restore across editor restarts", DockPersistenceTests.Run),
    ("Slider Inspector metrics and immediate randomization edits", InspectorPanelsTests.Run),
    ("Inspector sections collapse without edits and endpoint labels avoid NC", InspectorSectionTests.Run),
    ("Conversion dock shortcuts, object action menus and merge undo", ConversionDockShortcutTests.Run),
    ("Paused canvas play-line dragging preserves time and clamps its fixed height", PlaybackLineTests.Run),
    ("Workspace saves and linked synchronization persist before optional Songs export", WorkspaceSaveTests.Run),
    ("Metadata merge rows share a page and highlight unresolved, retained and selected text", SynchronizationUiTests.MetadataRows),
    ("Local difficulty deletion reimports osu and preserves edits on cancel or failure", SynchronizationUiTests.DeleteLocalVersion),
    ("Timing precision synchronization never publishes without a save", SynchronizationUiTests.ReadOnlyTimingChecks),
    ("Background synchronization preserves difficulty selection and limits fallback frequency", SynchronizationUiTests.BackgroundDifficultySelection),
    ("Synchronization UI permits background editing, preserves undo, repairs missing files and resolves objects", SynchronizationUiTests.Run),
    ("Synchronization canvases use AR and distinguish retained choices from renewed conflicts", SynchronizationUiTests.ArScaleAndDecisions),
    ("File notifications coalesce and recover through native create rename delete events", WorkspaceFileMonitorTests.Run),
    ("File notifications synchronize automatically and isolate ongoing conflict review", SynchronizationUiTests.FileNotifications),
    ("Refreshed synchronization review retains only unchanged choices", SynchronizationUiTests.RefreshedReviewChoices),
    ("Project library refreshes live difficulties and discovers missing references in background", SynchronizationUiTests.ProjectLibraryChanges),
    ("Project library keeps separate live source files visible after export", SynchronizationUiTests.ProjectLibraryExportSources),
    ("Deleted copied difficulties remain missing without prompting duplicate cleanup", SynchronizationUiTests.DeletedCopiesRemainMissing),
    ("Library archive drops preserve Songs and report source/export presence", LibraryImportTests.Run),
    ("Romanised metadata defaults, display, fallback and persistence", LibraryImportTests.Metadata),
    ("Map droplet defaults and compensation target preserve drafts and support history", DropletDerandomizationTests.Run),
    ("Custom shortcut settings preserve scopes, modes and conflicts", KeybindingTests.Run),
    ("Settings blocks covered hover and input", SettingsTests.ModalInput),
    ("Settings categories preserve drafts and return to their originating screen", SettingsTests.Navigation),
    ("Settings Apply stays in category and tracks unapplied changes", SettingsTests.ApplyState),
    ("Experimental snap settings, wheel and Stream/Stack", ExperimentalSnapTests.Run),
    ("Settings layout preserves labels and aligns controls in narrow windows", SettingsTests.Layout),
    ("Canvas background dim control fades, captures dragging and remains independent of zoom", CanvasBackgroundDimControlTests.Run),
    ("Mapping canvas X-axis grid colours and opacity preserve horizontal lines and content", CanvasGridSettingsTests.Run),
    ("Recording preview, trim and encoding options", RecordingPanelTests.Run),
    ("Media imports, synchronization and background palettes", MediaPanelTests.Run),
    ("Catch multiview and comparison library", MultiviewTests.Run),
    ("Mapping canvas backgrounds, image replacement and preferences", MappingCanvasBackgroundTests.Run),
    ("Mapping Canvas indicator colours persist and reset without editing the map", SettingsTests.IndicatorColours),
    ("Stack canvas edits individual fruits horizontally", StackDockTests.ManualFruits),
    ("Stack graph additions and removals use document undo", StackDockTests.DraftHistory),
    ("Stack numeric controls apply exact values and reject invalid input", StackDockTests.Numeric),
    ("Stack dock commits modes and graph gestures with undo", StackDockTests.Run),
    ("Slider stream live controls, long-press menu, undo and legacy shortcuts", StreamShortcutTests.Run),
    ("Slider long press progress, cancellation and control-point shortcut", StreamShortcutTests.HoldAndShortcut),
    ("Single-slider selection box long press opens actions throughout its bounds", StreamShortcutTests.HoldInSelectionBox),
    ("Stream breaking and batch internal anchor clearing", ObjectStructureTests.StreamsAndAnchors),
    ("Consecutive object merge controls, restrictions, errors and undo", ObjectStructureTests.MergeUi),
    ("Mixed slider merge preserves repeated and exact curve paths", ObjectStructureTests.MixedPaths),
    ("Testplay pause, resume and legacy exit shortcuts", TestplayTests.PauseAndExitShortcuts),
    ("Testplay bookmark shortcuts edit at the live position", TestplayTests.BookmarksDuringTestplay),
    ("Testplay movement, combo, hyperdash and facing", TestplayTests.MovementAndJudgement),
    ("Testplay autoplay notices, manual input and focus persistence", TestplayTests.AutoplaySwitching),
    ("Testplay temporary AR shortcuts preserve content and session boundaries", TestplayTests.TemporaryApproachRate),
    ("Testplay autoplay speed switching and localized display", TestplayTests.AutoplaySpeed),
    ("Testplay quick retry and stepped autoplay speed preserve session boundaries", TestplayTests.RetryAndSteppedSpeed),
    ("Testplay retry retains gameplay during reentrant audio and driver rendering", TestplayTests.RetryRendering),
    ("Every testplay retry freezes driver judgement for the 600 ms Continue reaction transition", TestplayTests.RetryReactionTime),
    ("Catch rotations, banana arrival transforms and combo colours", TestplayTests.VisualTransformsAndColours),
    ("Unskinned Catch objects keep dark map colours bright", FallbackSkinTests.BrightComboColour),
    ("Testplay Escape opens the pause menu without repeated navigation", TestplayTests.EscapeReturnsToEditor),
    ("Testplay drain time excludes intros, outros and breaks and includes complete object durations", TestplayPresentationTests.DrainTime),
    ("Testplay skip, pause menu, background and break dim", TestplayPresentationTests.ControlsAndBackground),
    ("Testplay caught stacks share preview effects and outlive final judgement", TestplayTests.LivePlate),
    ("Testplay input isolation and transport lifecycle", TestplayTests.EditorLifecycle),
    ("Testplay latency modes, device clock and fallback", TestplayTests.Latency),
    ("Testplay compensates output buffer lead without shifting resume", TestplayTests.OutputBufferLead),
    ("Testplay subframe input and interpolated audio clock", TestplayTests.InputBetweenFrames),
    ("Missed testplay notes continue falling after judgement", TestplayTests.MissedObjectsFall),
    ("Testplay key capture and settings persistence", TestplayTests.Bindings),
    ("Extended testplay key capture, persistence and gameplay", TestplayTests.ExtendedBindings),
    ("Update lifecycle, persistence and save-before-restart", UpdateTests.Lifecycle),
    ("Update restart during playback with a linked difficulty", UpdateTests.RestartDuringPlayback),
#if WINDOWS
    ("GitHub update discovery recovers omitted assets and preserves download metadata", GithubReleaseSourceTests.Run),
    ("Quick retry pause loop and restart click emit PCM through the real mixer", RetryAudioTests.Run),
#endif
    ("Update settings and explicit installation controls", UpdateTests.Interface),
    ("Opening maps initializes position and duration without transient jumps", AudioFeedbackTests.OpeningTransport),
    ("Audio volume settings, persistence and document isolation", AudioFeedbackTests.VolumeSettings),
    ("V jumps to the end and wheel navigation follows time order", AudioFeedbackTests.Navigation),
    ("V and End jump to the final object's end", AudioFeedbackTests.LastObjectEndNavigation),
    ("Wheel surfaces step by playback beats or paused snap across timing boundaries", ViewportFeedbackTests.WheelSnapSteps),
    ("Skin hitsound priority and live selection refresh", AudioFeedbackTests.SkinSamples),
    ("Testplay legacy combo animation and live dash trails", TestplayTests.ComboAndTrails),
    ("Stable root migration and skin selection preserve content and archive provenance", SkinSelectorTests.Run),
    ("Object timeline navigation and group movement preserve geometry and undo", ObjectTimelineTests.MoveAndNavigate),
    ("Returning to Library saves, discards or cancels before closing the editor", LibraryExitTests.Run),
    ("Pointer and selection coordinate readouts", CoordinateReadoutTests.Run),
    ("DS numeric fields use base SV, preserve direction and support undo", DistanceEditingTests.NumericFields),
    ("X coordinate input clamps, previews and supports undo", DistanceEditingTests.XCoordinate),
    ("DS shows both external neighbours of a whole slider", DistanceEditingTests.WholeSlider),
    ("DS edits selected slider heads, tails and droplets", DistanceEditingTests.SliderPoints),
    ("Movement DS labels use base SV and avoid collisions", DistanceEditingTests.Labels),
    ("Movement label cutoff persists and refreshes DS and speed labels", MovementLabelSettingsTests.Run),
    ("Movement Analysis toggles all four connection colours without editing content", AssistToolsTests.MovementAnalysis),
    ("Movement Analysis optionally includes tiny droplets without editing content", AssistToolsTests.TinyMovementDisplay),
    ("Precision indicator follows playable events without changing authored spacing", PrecisionIndicatorTests.Run),
    ("Floating movement panel follows placement, selection, dragging and language", AssistToolsTests.MovementOverlay),
    ("Distance spacing placement, persistence, Alt and undo", AssistToolsTests.SpacingAndPlacement),
    ("Distance readouts, slider tails, base SV and layout", AssistToolsTests.DistanceRules),
    ("Distance snapping moves selected groups by a shared offset", AssistToolsTests.GroupDistanceDrag),
    ("Combo, hitsound editing and note locking", AssistToolsTests.SoundsAndLocks),
    ("Droplet selection lock preserves slider editing and content", DropletSelectionLockTests.Selection),
    ("Pen tool does not add an anchor on a locked droplet", DropletSelectionLockTests.PenToolDoesNotCreateAnchorOnLockedDroplet),
    ("Tool operation hints coexist with palette flyouts in both languages", DropletSelectionLockTests.Tooltips),
    ("Slider edge and whole-slider sounds survive conversion and export", AssistToolsTests.SliderSounds),
    ("Background resource checks refresh missing files and discard stale edits and projects", ResourcePollingTests.RefreshAndStaleResults),
    ("Preview drawer, mods, resizing and aligned shortcuts preserve content", PreviewSidebarTests.Sidebar),
    ("Docking and independent Mapping/Timing workspaces", DockingTests.Run),
    ("Bookmark panel", BookmarkPanelTests.Run),
    ("Pattern editing and project Notes docks", PatternNotesTests.Run),
    ("Difficulty curve panel resizes, seeks, and preserves canvas width", DifficultyCurveSidebarTests.LayoutAndSeeking),
    ("Preview aspect modes, Fit height and edge overscan", PreviewSidebarTests.DisplayModesAndOverscan),
    ("Automatic catcher movement and seeking", PreviewSidebarTests.AutomaticCatcher),
    ("Caught stacks and combo explosions survive seeking", PreviewSidebarTests.PlateEffects),
    ("Dash and hyperdash catcher effects follow map time", PreviewSidebarTests.DashEffects),
    ("Selected legacy slider long press offers an undoable conversion", PreviewSidebarTests.LegacyConversion),
    ("Hard Rock preview applies deterministic positions without changing source", PreviewSidebarTests.HardRock),
    ("Timeline slider heads, tails and reverse points select independent sounds", ObjectTimelineTests.EdgeSounds),
    ("Timeline tails adjust reverses with undo and cancellation", ObjectTimelineTests.TailReverses),
    ("Timeline reverse circles follow spans, tail edits and undo", ObjectTimelineTests.ReverseMarkers),
    ("Timeline chronological stacking includes numbers and matches selection", ObjectTimelineTests.Stacking),
    ("Timeline simultaneous stacks fit sixteen layers and preserve selection and undo", ObjectTimelineTests.SimultaneousStacks),
    ("Testplay speed settings are independent of editor speed", TestplayStartupDelayTests.IndependentSpeed),
    ("Grid Level opens a checked View submenu", GridLevelMenuTests.Run),
    ("Playback reuses timing data and edits invalidate it", ObjectTimelineTests.TimingCacheInvalidation),
    ("Background failures retire their completed work before reporting", BackgroundTaskRecoveryTests.Run),
    ("Resource diagnostic layouts stay bounded and reuse unchanged wrapping", ResourceErrorLayoutTests.Run),
    ("Recovery state matrix preserves committed content and modal ownership", RecoveryStateMatrixTests.Run),
    ("Render recovery preserves unsaved project copies and requires explicit retry", OperationErrorTests.Recovery),
    ("Operation errors remain visible and isolate input on editor and library pages", OperationErrorTests.Run),
    ("Text inputs blink, highlight selection and menus fit their rows", TextInputFeedbackTests.Run),
    ("Legacy clipboard and horizontal grid preserve pattern scope", LegacyAlignmentTests.ClipboardAndGrid),
    ("Mapset clipboard preserves objects across difficulty settings and rejects unsupported SV", CrossDifficultyClipboardTests.Run),
    ("Legacy timestamps and read-only details preserve precision", LegacyAlignmentTests.TimestampAndReadOnly),
    ("Legacy samples use event timing and edge leniency", LegacyAlignmentTests.Samples),
    ("Timeline indexed visibility matches full scans", TimelineRangeTests.Run),
    ("Cached timeline durations follow timing, repeat and document changes", ObjectTimelineTests.CachedDurationsFollowEdits),
    ("Selected-slider body drag, point drag and two-stage right-click follow the same rules in both modes", ToolPaletteTests.SelectedSliderControls),
    ("Timeline layout, centered numbers, box selection and deletion", ObjectTimelineTests.BoxAndDelete),
    ("Slider drafts draw one endpoint fruit", ToolPaletteTests.NoDuplicateDraftGhost),
    ("Tool palette is exclusive and placement ghosts snap at 60% opacity", ToolPaletteTests.PaletteAndGhost),
    ("Fruit and both slider modes preview incoming and outgoing hyperdash without committing", ToolPaletteTests.PlacementHyperdash),
    ("Fruit New combo survives project/osu round-trips and undo", ToolPaletteTests.FruitCombo),
    ("Empty slider right-click arms New Combo in both modes with atomic undo and export", ToolPaletteTests.SliderCombo),
    ("Fruit placement preserves same-time objects optionally with undo and export", ToolPaletteTests.SameTimePlacement),
    ("Canvas labels New Combo fruits with NC in both languages", ToolPaletteTests.ComboLabels),
    ("Both slider modes support straight placement and draft point removal", ToolPaletteTests.DraftRemovalAndStraight),
    ("Repeated points, whole-slider deletion and banana completion", ToolPaletteTests.RepeatedPointAndWholeDelete),
    ("Legacy drafting and pen sliders coexist", SliderModeInteractionTests.LegacyDraftAndMixedModes),
    ("Pen slider heads use Distance Snap while draft paths stay free", SliderModeInteractionTests.PenStartUsesDistanceSnap),
    ("Pen drafts preview their next segment and allow anchors beyond the playfield", SliderModeInteractionTests.PenDraftPreviewAndOutsideAnchors),
    ("Mode switching and AR preserve curves until a real pen edit", SliderModeInteractionTests.SwitchArAndLocalPenEdit),
    ("Legacy insertion, deletion and double-click segmentation are undoable", SliderModeInteractionTests.InsertDeleteAndBoundary),
    ("Lazer placement and selected-slider controls avoid extra mode transitions", SliderModeInteractionTests.LazerPlacementAndSelection),
    ("FSlider hover offers both editing modes without changing content", SliderModeInteractionTests.GlobalModeMenu),
    ("Distance preset badges support sorted right-click deletion", DistanceSnapPresetTests.DeletePresetBadge),
    ("Placement DS readout retains authored fractional precision", DistanceSnapPresetTests.PlacementReadoutPrecision),
    ("Collinear distance snap respects grid settings, dragging and configuration", DistanceSnapPresetTests.Collinear),
    ("Multiple distance snaps include zero and persist per-map configuration", DistanceSnapPresetTests.Snapping),
    ("Slider controls cross both playfield edges in both editing modes", SliderDistanceDragTests.OutsideControls),
    ("Slider anchors cross both playfield edges and preserve export and undo", SliderDistanceDragTests.OutsidePlayfield),
    ("Slider draft paths and shape editing ignore distance snap", DistanceSnapPresetTests.SliderEvents),
    ("Segmented droplets snap without requiring matching presets on both sides", SliderDistanceDragTests.SegmentedDroplet),
    ("Droplet drag permits outgoing spacing beyond maximum DS", SliderDistanceDragTests.DropletOutgoingSpacing),
    ("Curve controls cross endpoint heights with and without DS", SliderDistanceDragTests.ControlOverhangs),
    ("Selected slider tails snap across the full DS range", SliderDistanceDragTests.SelectedTail),
    ("Curve tail edits preserve shape limits and preceding-event snap", SliderDistanceDragTests.CurvedTail),
    ("Segmented slider tails distinguish object snapping and shape editing", SliderDistanceDragTests.SegmentedTail),
    ("Selected repeat endpoints use their preceding reference", SliderDistanceDragTests.RepeatedTailAndHead),
    ("Droplet distance snap preserves other events and compensation", SliderDistanceDragTests.TinyDroplet),
    ("Slider DS modifiers and unreachable candidates preserve drag state", SliderDistanceDragTests.ModifiersAndUnreachable),
    ("Slider DS allows a first draft handle before events exist", SliderDistanceDragTests.FirstDraftHandle),
    ("Fractional folded slider tails edit their source event", SliderDistanceDragTests.FractionalFoldedTail),
    ("Note placement recalculates breaks and exports with one undo", BreakRecalculationTests.Placement),
    ("Placement movement previews use reconciled breaks without editing content", BreakRecalculationTests.MovementPreview),
    ("Break recalculation respects slider duration and cancellation", BreakRecalculationTests.DurationAndCancellation),
    ("Removing break notes merges intervals and nearby notes shorten them", BreakRecalculationTests.RemovalAndNearbyPlacement),
    ("Distance per beat uses grid drag, numeric entry, export and undo", DistanceSnapPresetTests.BaseDistance),
    ("Unified SV and DPB preserve existing slider playback", DistanceSnapPresetTests.ExistingSliderPreservation),
    ("SV limits govern DPB input independently of reference timing", DistanceSnapPresetTests.DynamicBaseRange),
    ("DPB changes preserve preset pixel distances", DistanceSnapPresetTests.PresetDistancePreservation),
    ("Distance snap configuration supports modal editing and eight presets", DistanceSnapPresetTests.Dialog),
    ("Anchor dragging defaults to free time with independent opt-in snapping", AnchorSnapTests.Dragging),
    ("Catch hitsound samples and playback boundaries", HitsoundTests.Run),
    ("Bottom timeline draws timing, break, kiai and bookmark edits", TimelineOverviewTests.Run),
    ("Upper and canvas timelines show break, timing and preview markers", TimelineOverviewTests.DetailMarkers),
    ("Upper timeline notes follow combo colours and New Combo boundaries", TimelineOverviewTests.ComboColours),
    ("Kiai indicator pulses on full beats and follows timing edits", TimelineOverviewTests.KiaiPulse),
    ("Storyboard-heavy maps reuse break intervals during repaint", TimelineOverviewTests.StoryboardBreakRendering),
    ("Upper timeline stacks preserve source order and selected rings", TimelineOverviewTests.StackAndSelection),
    ("Timing menu sets an undoable preview point", TimelineOverviewTests.PreviewPointMenu),
    ("Snap toolbar inserts an undoable break between objects", TimelineOverviewTests.InsertBreakButton),
    ("Upper timeline break edges drag, preview, cancel and remove short breaks", TimelineOverviewTests.BreakEdgeEditing),
    ("Overlapping break additions and edge edits merge with undo", TimelineOverviewTests.OverlappingBreakEditing),
    ("Split breaks merge after object deletion and manual edge drags", BreakRecalculationTests.SplitEditedBreakDeletion),
    ("Compressed breaks recover after object deletion and manual edge drags", BreakRecalculationTests.CompressedEditedBreakDeletion),
    ("Bottom transport controls play, pause, stop and test", TimelineOverviewTests.TransportControls),
    ("Import prompts and batch slider conversion preserve scope, history and cancellation", SliderBatchTests.Run),
    ("Map import preferences persist remembered choices and require uncertain FA decisions", MapImportSettingsTests.Run),
    ("Ordinary Legacy imports retain their Catch paths across droplet modes", NativeImportedPathTests.Run),
    ("Fresh process defaults to English", () => { if (startupLanguage != "en") throw new Exception("Default language must be English"); }),
    ("Language preferences persist and preview uses one AR/CS/NM line", LanguageTests.PreferencesAndPreview),
    ("Library opening keeps UI responsive while workspace maintenance holds the project gate", LibraryOpeningTests.Run),
    ("My Maps filters exact mapper names and persists library scanning preferences", MyMapsTests.Run),
    ("Library caches survive restart and retain unchanged stars during reconciliation", LibraryPersistentCacheTests.Run),
    ("Library tabs and FA/osu! Collections retain independent cached pages across restart", LibraryCategoryCacheTests.Run),
    ("Workspace library isolates input, saving and export", LibraryTests.Run),
    ("Project deletion preserves backups or uses system recycling", ProjectDeletionTests.Run),
    ("FAZ archives preserve native projects and explicit local associations", FazTests.Run),
    ("Native difficulty files import with collision choices and undo", NativeDifficultyImportTests.Run),
    ("FAD archives exchange native difficulties through merge review", FadTests.Run),
    ("Library navigation preserves position, supports dragging and returns with Escape", LibraryNavigationTests.Run),
    ("Library organization sorts, groups, manages collections and remembers visits", LibraryOrganizationTests.Run),
    ("Library favourites persist, filter songs and projects, and toggle from the first context action", LibraryFavouriteTests.Run),
    ("Library pages sets and difficulties and reaches uncached scrollbar positions", LibraryScaleTests.Pagination),
    ("Library remains responsive while SQLite is write-locked", LibraryResponsivenessTests.Run),
    ("Library progress survives oversized maps", LibraryScanProgressTests.Run),
    ("In-window save confirmation blocks editing and supports cancellation", DiscardConfirmationTests.Run),
    ("Dirty exits retain choices and background checks never publish unsaved edits", DirtyExitTests.Run),
    ("Library double-click opens only visible project cards through the host", LibraryDoubleClickTests.Run),
    ("Library double-click replaces the demo with an unassociated imported map", LibraryOpenTests.Run),
    ("External folders and full OSZ resources persist across restarts", ExternalResourceTests.Run),
    ("v7 format changes require a choice and retain tick rules through synchronization", SynchronizationUiTests.LegacyFormat),
    ("Difficulty tabs adapt names to available width and show full-name tooltips", DifficultyTabTests.Layout),
    ("Difficulty SR sorting preserves content, identity and keyboard navigation", DifficultyTabTests.SortAscending),
    ("Difficulty tab dragging and pins retain display order and content", DifficultyTabTests.ReorderAndPin),
    ("Difficulty tab stars follow edits, undo and CS", DifficultyTabTests.Editing),
    ("Preview stars use cached NM, EZ and HR calculations", DifficultyTabTests.PreviewRatings),
    ("Star ratings refresh asynchronously without losing cached or newer results", DifficultyTabTests.AsyncRatings),
    ("Overflow difficulty tabs scroll, switch and add without losing content", DifficultyTabTests.Overflow),
    ("Difficulty tabs wrap, scroll by row and collapse to the active difficulty", DifficultyTabTests.MultipleRows),
    ("Multi-difficulty projects preserve content, history and compatibility", ProjectTests.Run),
    ("Difficulty imports use project resources and preserve independent metadata", DifficultyImportTests.Run),
    ("Select blank-canvas clicks preserve time across beat divisors", CanvasSeekSnapTests.BeatGrid),
    ("Canvas and timeline navigation do not edit content", CanvasSeekSnapTests.FreeMode),
    ("Timeline grabs retain the exact original time after round trips", TimelineDragTests.ReturnToStart),
    ("Timeline background clicks seek and drag limits preserve the origin", TimelineDragTests.ClickAndLimits),
    ("Fruit tools place quarters and sixths without moving existing objects", PlaceOnBothGrids),
    ("Beat snap slider exposes every requested divisor through one drag control", RequestedInteractionTests.SnapDivisors),
    ("Slider endpoints snap independently and retain history, persistence and export", SliderEndpointSnapTests.Run),
    ("Centred controls and timestamp clipboard dialog preserve editor content", TimeJumpTests.Run),
    ("osu! editor links preserve content and forward other commands", OsuLinkTests.Run),
    ("Double-click enters one Slider and other clicks leave its edit mode", RequestedInteractionTests.DoubleClickEditing),
    ("Long press reports note beat position and temporarily uses its snap", NoteSnapTests.InspectBeatPosition),
    ("Note hold activates at 300 ms, cancels and continues directly into dragging", NoteSnapTests.HoldTimingAndDragging),
    ("Slider edges drag independently and slider objects follow Grid Snap", NoteSnapTests.SliderObjectDragging),
    ("Slider drag candidates preserve unrelated sources and restore their baseline", NoteSnapTests.SliderDragBaseline),
    ("Slider edges highlight and inspect snap while matching current grids stay unchanged", NoteSnapTests.SliderEdgesAndCurrentSnap),
    ("Repeated slider droplets sharing a path position drag together and undo atomically", DropletDragTests.RepeatedPathDrag),
    ("Slider event reshaping preserves neighbouring events and supports undo", DropletDragTests.SelectAndMove),
    ("Dragging a curved slider droplet preserves its neighbouring events", DropletDragTests.CurvedNeighbors),
    ("Droplet dragging handles fractional timing and dense anchors", DropletDragTests.ConvertedAndDenseCurves),
    ("Default slider mode drags displayed droplets continuously", DropletDragTests.DefaultModeDrag),
    ("Legacy-converted FSlider children drag in default mode", DropletDragTests.DragAfterLegacyConversion),
    ("Legacy slider child selection preserves its source until editing", DropletDragTests.LegacySelectionPreservesSource),
    ("HDash fruit, catcher and afterimage use separate skin colours", HyperDashSkinTests.ThreeColours),
    ("Legacy Slider long-press buttons convert to a strictly aligned FSlider", SliderInteractionTests.LegacyContextConversion),
    ("Selected parents snap from the earliest start and keep one time and X offset", RequestedInteractionTests.MultiObjectDrag),
    ("A single Slider uses its start as the snap reference while moving", RequestedInteractionTests.SingleSliderSnap),
    ("The main canvas reserves CS0 padding while timing grid lines stay inside X=0..512", RequestedInteractionTests.PlayfieldPadding),
    ("Banana placement uses left-start right-end and is undoable", RequestedInteractionTests.BananaPlacement),
    ("Banana showers expose an X=0..512 range with draggable body and time handles", RequestedInteractionTests.BananaRectangleEditing),
    ("A long audio track extends imported-map Fruit and Banana editing past the last source object", RequestedInteractionTests.AudioExtendsEditableDuration),
    ("Selecting an exact numeric time does not resnap or create undo", SelectOffGrid),
    ("A multi-update fruit drag is one undo and redo transaction", DragUndoRedo),
    ("Escape cancels a drag and a later mouse-up cannot commit it", EscapeDrag),
    ("Capture cancellation restores the document and releases capture intent", CaptureCancellation),
    ("Undo cancels a curve draft without undoing the preceding fruit", DraftUndo),
    ("A zero-length handle does not prevent dragging its anchor", ZeroHandleAnchor),
    ("Ctrl-click-created slider keeps corner points and commits one transaction", DraftCompletion),
    ("Painted fruit, time ruler and playhead share an upward time axis", UpwardPainting),
    ("Canvas clicks, objects and box drags preserve time", UpwardClickTime),
    ("Wheel up reveals later time and middle drag keeps content under the pointer", WheelAndPan),
    ("Overview wheel accumulates snap steps and preserves playback and content", OverviewWheel),
    ("Object timeline selects without seeking and scales independently", ObjectTimelineTests.NavigationAndSelection),
    ("Playing timeline marquee anchors time and retains offscreen selection", ObjectTimelineTests.PlaybackMarquee),
    ("Beat colors and widths agree on canvas and timeline across divisors", ObjectTimelineTests.GridColors),
    ("Playback speed selector works in both languages without editing content", ObjectTimelineTests.SpeedControls),
    ("Timeline resizing preserves layout, preferences, cancellation and content", TimelineLayoutTests.Run),
    ("Independent canvas scales, pan, persistence and timeline limits", IndependentCanvasScaleTests.Run),
    ("Canvas starts at 60% and retains remembered zoom while enforcing minimum width", CanvasZoomTests.DefaultsAndReset),
    ("Zoom slider and wheel share scale, bounds and content isolation", CanvasZoomTests.SliderAndWheel),
    ("Zoom slider fits both languages and preserves playback following", CanvasZoomTests.PlaybackAndLanguages),
    ("Alt-wheel keeps pointer time fixed while scaling object positions", ZoomPaintedAnchor),
    ("Reset view positions the playhead without editing map or history", ResetCanvasViewport),
    ("Read-only AR controls preview fall distance and visibility", ArPreviewAndInput),
    ("AR scale works with a hidden preview and follows canvas width changes", ArScaleResize),
    ("Hiding main curves preserves every converted fruit, droplet and tiny droplet", MainCurveVisibility),
    ("Map CS scales main and preview objects together", CircleSizeAcrossViews),
    ("Main curves overlay objects and selection changes only their opacity", MainCurveSelectionOpacity),
    ("Imported timing boundaries drive both quarter and sixth editing", MultiTimingEditing),
    ("Playback commands and device clock stay separate from content history", TransportIntegration),
    ("Saving records a baseline without destroying undo or redo", SavedBaseline),
    ("File keyboard commands invoke real host callbacks", FileCommands),
    ("OSZ import keeps map/audio layout and rejects unsafe archives without video or storyboard", ArchiveTests.Run),
    ("Playback and backward seeks keep a continuous viewport with a lower-quarter playhead", ContinuousFollow),
    ("Playback line stays fixed across endpoints, zoom, resize and seek", ViewportFeedbackTests.Run),
    ("Selecting generated fruit, tick or tiny droplet selects the entire owning slider", SliderSelectionTests.Run),
    ("One authoring gesture mixes straight and Bezier segments with reversible edits", MixedSliderTests.Author),
    ("Legacy Sliders convert to FSliders and preserve repeats through project and osu export", MixedSliderTests.Import),
    ("Beatmap resource export excludes output subtrees and preserves selected audio", ResourceTests.Run),
    ("Empty selection clipboard copies playhead timestamps on both canvases", ClipboardTests.EmptySelectionTimestamp),
    ("Hitsounding track mute isolation", HitsoundingMuteTests.Run),
    ("Hitsound library file operations", HitsoundLibraryFileTests.Run),
    ("Object clipboard preserves event hitsound overrides", ClipboardTests.EventHitsoundsSurvivePaste),
    ("Fruit clipboard snapshots preserve metadata and undo identities", ClipboardTests.FruitSnapshotAndHistory),
    ("Anchor clipboard actions copy and cut the entire repeated slider", ClipboardTests.AnchorCopiesAndCutsParent),
    ("Legacy Slider and banana clipboard preserve geometry and export samples", ClipboardTests.ImportedAndBananaMetadata),
    ("Clipboard rejects drafts and overflowing pastes without data loss", ClipboardTests.ClipboardBoundaries),
    ("Slider pen gestures combine corner points and curve handles", SliderInteractionTests.DrawGestures),
    ("Selected control points and handles highlight and drag", SliderInteractionTests.ControlSelectionAndDrag),
    ("Slider tool state separates existing controls from placement in both languages", SliderToolStateTests.EditingAndPlacement),
    ("Slider tool state stays Select after deleting or cutting edited sliders", SliderToolStateTests.DeleteAndCut),
    ("Slider tool state and unrelated selection survive unavailable and partial history", SliderToolStateTests.HistorySelection),
    ("A selected FSlider enters anchor editing on one point click and scopes its shortcuts", SliderInteractionTests.SelectedAnchorEntryAndContext),
    ("FSlider reverse controls and forward extension preserve existing curves", SliderInteractionTests.ReverseAndExtend),
    ("Point shortcuts inserts converts and deletes with undo", SliderInteractionTests.PointContextMenu),
    ("Fruit shortcuts copies cuts pastes and deletes", SliderInteractionTests.FruitClipboardAndDelete),
    ("Slider shortcuts operates on the entire parent", SliderInteractionTests.SliderClipboardAndDelete),
    ("Closing a shortcuts does not pass clicks to the canvas", SliderInteractionTests.ContextOutsideClick),
    ("Deleting a point never revives dormant neighbour handles", SliderInteractionTests.DeleteDoesNotActivateDormantHandles),
    ("Legacy repeat insertion uses an approximate FSlider and preserves duration", SliderInteractionTests.RepeatInsertion),
    ("Moving a draft tail preserves its handles beyond both playfield edges", SliderInteractionTests.DraftTailHandleTranslation),
    ("Mixed clipboard batches preserve relative time and independent source order", ClipboardMultiTests.MixedBatchPreservesSnapshotAndOrder),
    ("Clipboard cuts preserve mixed-type batch undo", ClipboardMultiTests.MixedCutIsOneTransaction),
    ("A later overflowing pasted object rolls back the entire batch", ClipboardMultiTests.OverflowPasteRollsBackBatch),
    ("Invalid batch members cannot partially copy or cut", ClipboardMultiTests.InvalidMemberRejectsWholeCopyAndCut),
    ("Object and anchor Ctrl selections respect the active mode", MultiSelectionTests.ModesAndCtrlSelection),
    ("Canvas object boxes contain centers across sizes, edges and drag directions", MultiSelectionTests.ObjectBoxCenters),
    ("Object boxes deduplicate generated slider children in Select mode", MultiSelectionTests.ObjectBoxAndParentDedup),
    ("Multi-selection clipboard shortcuts and deletion preserve batch transactions", MultiSelectionTests.BatchClipboardDelete),
    ("Anchor boxes delete endpoints and remove insufficient tracks atomically", MultiSelectionTests.AnchorBoxAndEndpointDelete),
    ("Canceling object and anchor boxes restores selection without history", MultiSelectionTests.SelectionCancellation),
    ("Playback marquee retains its start time while the viewport scrolls", MultiSelectionTests.PlaybackBoxTransform),
    ("Object dragging keeps wheel, Snap, zoom and playback available without slider long press", MultiSelectionTests.NavigationDuringObjectDrag),
    ("Playback follows active object and slider endpoint drags with atomic undo", PlaybackPlacementTests.DragFollowsPlayback),
    ("Playback preserves grouped movement and Banana endpoints on canvas and timeline", PlaybackPlacementTests.GroupAndTimelinePlayback),
    ("Wheel navigation starts held object and endpoint drags without mouse movement", PlaybackPlacementTests.WheelStartsHeldDrag),
    ("Timeline placement previews fruits, both slider modes and bananas without content edits", PlaybackPlacementTests.TimelinePlacement),
    ("Marquee wheel and edge scrolling preserve selection and bound speed", MarqueeScrollTests.WheelAndEdges),
    ("Language switching refreshes chrome without editing the map", LanguageTests.SwitchWithoutEditing),
    ("English batch menus and Core diagnostics use the same catalog", LanguageTests.EnglishMultiMenusAndDiagnostics)
};

int failures = 0;
var selectedTests = args.Length == 2 && args[0] == "--filter"
    ? tests.Where(test => test.Name.Contains(args[1], StringComparison.OrdinalIgnoreCase)).ToArray() : tests;
if (selectedTests.Length == 0) { Console.Error.WriteLine("No matching tests."); return 1; }
var suiteWatch = System.Diagnostics.Stopwatch.StartNew();
foreach (var test in selectedTests)
{
    var watch = System.Diagnostics.Stopwatch.StartNew();
    try { test.Run(); Console.WriteLine($"PASS {test.Name} ({watch.Elapsed.TotalSeconds:F2}s)"); }
    catch (Exception error) { failures++; Console.WriteLine($"FAIL {test.Name} ({watch.Elapsed.TotalSeconds:F2}s): {error}"); }
}
Console.WriteLine($"Editor integration duration: {suiteWatch.Elapsed.TotalSeconds:F2}s.");
Console.WriteLine($"{selectedTests.Length - failures}/{selectedTests.Length} editor integration tests passed.");
return failures == 0 ? 0 : 1;
}
catch (Exception error)
{
    Console.Error.WriteLine(error);
    return 1;
}

static void ContinuousFollow()
{
    var ui = new Ui();
    ui.View.UpdateTransport(0, 60000, true, false, false, null, "song.mp3");
    ui.View.UpdateTransport(10000, 60000, true, true, false, null, "song.mp3"); ui.Paint();
    double start = ui.View.ViewStartMs;
    double offset = ui.View.PlayheadMs - start;
    float overviewX = ui.Canvas.Outlines.Single(s => s.Color == 0x71849A).Bounds.X;
    ui.View.UpdateTransport(10016, 60000, true, true, false, null, "song.mp3"); ui.Paint();
    Near(start + 16, ui.View.ViewStartMs);
    Near(offset, ui.View.PlayheadMs - ui.View.ViewStartMs);
    float nextOverviewX = ui.Canvas.Outlines.Single(s => s.Color == 0x71849A).Bounds.X;
    True(nextOverviewX > overviewX && nextOverviewX - overviewX < 1, "Overview viewport snapped instead of moving continuously.");
    ui.View.UpdateTransport(8000, 60000, true, true, false, null, "song.mp3"); ui.Paint();
    Near(8000 - offset, ui.View.ViewStartMs);
    ui.View.UpdateTransport(8000, 60000, true, false, false, null, "song.mp3"); ui.Paint();
    float navY = ui.Canvas.Outlines.Single(s => s.Color == 0x71849A).Bounds.Y + 20;
    ui.Click(900, navY);
    double later = ui.View.ViewStartMs;
    ui.View.PointerDown(900, navY, 0, false, false);
    ui.View.PointerMove(899, navY, false, false);
    ui.View.PointerUp(899, navY, 0); ui.Paint();
    True(ui.View.ViewStartMs < later && later - ui.View.ViewStartMs < 100, "Paused backward seek did not track continuously.");
    Near(offset, ui.View.PlayheadMs - ui.View.ViewStartMs);
    ui.View.Wheel(600, 300, 120, false);
    double resumeTime = ui.View.PlayheadMs;
    ui.View.UpdateTransport(resumeTime, 60000, true, true, false, null, "song.mp3");
    Near(resumeTime - offset, ui.View.ViewStartMs);
    ui.View.UpdateTransport(resumeTime + 17, 60000, true, true, false, null, "song.mp3");
    Near(resumeTime + 17 - offset, ui.View.ViewStartMs);
    True(!ui.View.IsDirty, "Following audio changed map content.");
}

static void MultiTimingEditing()
{
    var ui = new Ui();
    var doc = new MapDocument { DurationMs = 10000, IsDemo = false };
    doc.TimingPoints.Add(new() { TimeMs = 0, BeatLengthMs = 500, Uninherited = true });
    doc.TimingPoints.Add(new() { TimeMs = 1100, BeatLengthMs = 400, Uninherited = true });
    doc.TimingPoints.Add(new() { TimeMs = 1180, BeatLengthMs = -50, Uninherited = false });
    ui.LoadDocument(doc); ui.Paint();
    var normalized = ui.View.Document.DeepClone();
    ui.SetSnapDivisor(6); ui.Key('F'); ui.ClickMap(1210, 100);
    Near(1233.333333333333, ui.View.Document.Fruits.Single().TimeMs);
    ui.SetSnapDivisor(4); ui.ClickMap(1490, 400);
    Near(1500, ui.View.Document.Fruits.Last().TimeMs);
    True(ui.Canvas.Lines.Any(l => l.Color == 0xEEEEEE && l.Width == 2.5f && Math.Abs(l.Y1 - (ui.Plot.Bottom - (1100 - ui.View.ViewStartMs) * ui.View.PixelsPerMs)) < .01), "The red timing boundary is absent from the painted grid.");
    ui.Key('Z', ctrl: true); ui.Key('Z', ctrl: true);
    True(!ui.View.IsDirty && ui.View.Document.ContentEquals(normalized), "Timing was changed by fruit editing.");
}

static void TransportIntegration()
{
    var ui = new Ui();
    int toggles = 0;
    var seeks = new List<double>();
    ui.View.RequestTogglePlayback = () => toggles++;
    ui.View.RequestSeek = seeks.Add;
    ui.View.UpdateTransport(0, 45000, true, false, false, null, "music.mp3");
    ui.Key(32); True(toggles == 1, "Space did not reach audio transport.");
    ui.View.UpdateTransport(12500, 45000, true, true, false, null, "music.mp3"); ui.Paint();
    Near(12500, ui.View.PlayheadMs); Near(45000, ui.View.TimelineDurationMs);
    ui.Key(36); Near(0, seeks.Single());
    ui.View.UpdateTransport(2000, 45000, true, false, false, null, "music.mp3");
    Near(2000, ui.View.PlayheadMs);
    True(!ui.View.IsDirty, "Playback or seek dirtied the document.");
    ui.View.UpdateTransport(0, 0, false, false, false, "decoder error", "bad.mp3");
    ui.Key(32); True(toggles == 1 && ui.View.AudioNotice == "decoder error", "Failed audio still issued Play.");
}

static void SavedBaseline()
{
    var history = new EditorHistory(new MapDocument());
    history.Begin("fruit"); history.Document.Fruits.Add(new() { TimeMs = 500, X = 256 }); history.Commit();
    history.MarkSaved(); True(!history.IsDirty && history.CanUndo, "Saving destroyed history or left dirty state.");
    history.Undo(); True(history.IsDirty && history.Document.Fruits.Count == 0, "Undo past save did not dirty the map.");
    history.Redo(); True(!history.IsDirty && history.Document.Fruits.Count == 1, "Redo to saved state did not clear dirty state.");
}

static void FileCommands()
{
    var ui = new Ui();
    var calls = new List<string>();
    ui.View.RequestOpen = () => calls.Add("open");
    ui.View.RequestSave = () => calls.Add("save");
    ui.View.RequestExport = () => calls.Add("export");
    ui.Key('O', ctrl: true);
    True(calls.Count == 0, "Ctrl+O must open the difficulty chooser.");
    ui.Key('O', ctrl: true, shift: true);
    ui.Key('S', ctrl: true); ui.Key('S', ctrl: true, shift: true);
    ui.View.SetModifiers(true, false); ui.Key('E', ctrl: true); ui.View.SetModifiers(false, false);
    True(calls.SequenceEqual(new[] { "open", "save", "export" }), "A file shortcut did not invoke its host callback.");
    True(!ui.View.IsDirty, "File commands changed content without a host action.");
}

static void PlaceOnBothGrids()
{
    var ui = new Ui();
    var original = ui.View.Document.Fruits.ToDictionary(f => f.Id, f => new MapPoint(f.TimeMs, f.X));
    ui.Key('F');
    ui.ClickMap(1130, 480);
    var quarter = ui.View.Document.Fruits.Single(f => !original.ContainsKey(f.Id));
    Near(1125, quarter.TimeMs);
    Near(480, quarter.X);
    ui.SetSnapDivisor(6);
    True(ui.View.SnapDivisor == 6, "Sixth grid was not selected.");
    foreach (var fruit in ui.View.Document.Fruits.Where(f => original.ContainsKey(f.Id)))
        PointNear(original[fruit.Id], new(fruit.TimeMs, fruit.X));
    ui.ClickMap(1190, 32);
    var sixth = ui.View.Document.Fruits.Single(f => !original.ContainsKey(f.Id) && f.Id != quarter.Id);
    Near(3500.0 / 3, sixth.TimeMs);
    Near(32, sixth.X);
    Valid(ui);
}

static void SelectOffGrid()
{
    var ui = new Ui();
    var map = new MapDocument(); map.Fruits.Add(new Fruit { TimeMs = 1001, X = 200 });
    ui.LoadDocument(map); ui.ClickFruit(map.Fruits[0].Id);
    Near(1001, ui.View.Document.Fruits[0].TimeMs);
    True(!ui.View.IsDirty, "Selecting an off-grid fruit changed the document.");
}

static void DragUndoRedo()
{
    var ui = new Ui();
    var id = ui.View.Document.Fruits[0].Id;
    ui.DownMap(250, 96);
    True(ui.View.WantsCapture, "Fruit drag did not request capture.");
    ui.MoveMap(300, 110);
    ui.MoveMap(345, 135);
    ui.MoveMap(377, 172);
    ui.UpMap(377, 172);
    PointNear(new(375, 172), new(ui.Fruit(id).TimeMs, ui.Fruit(id).X));
    True(!ui.View.WantsCapture && ui.View.IsDirty, "Completed drag did not release capture or become dirty.");
    ui.Key('Z', ctrl: true);
    PointNear(new(250, 96), new(ui.Fruit(id).TimeMs, ui.Fruit(id).X));
    True(!ui.View.IsDirty, "One undo did not revert the entire drag.");
    ui.Key('Y', ctrl: true);
    PointNear(new(375, 172), new(ui.Fruit(id).TimeMs, ui.Fruit(id).X));
    Valid(ui);
}

static void EscapeDrag()
{
    var ui = new Ui();
    var id = ui.View.Document.Fruits[0].Id;
    ui.DownMap(250, 96);
    ui.MoveMap(600, 240);
    ui.Key(27);
    ui.UpMap(600, 240);
    PointNear(new(250, 96), new(ui.Fruit(id).TimeMs, ui.Fruit(id).X));
    True(!ui.View.WantsCapture && !ui.View.IsDirty, "Escape left a drag active or committed.");
    ui.Key('Z', ctrl: true);
    True(!ui.View.IsDirty, "Cancelled drag left an undo entry.");
}

static void CaptureCancellation()
{
    var ui = new Ui();
    var plot = ui.View.CanvasPlotBounds;
    ui.View.PointerDown(plot.X + 10, plot.Y + 150, 1, false, false);
    ui.View.PointerMove(plot.X + 10, plot.Y + 30, false, false);
    ui.View.PointerUp(plot.X + 10, plot.Y + 30, 1); ui.Paint();
    var id = ui.View.Document.Fruits[0].Id;
    ui.DownMap(250, 96);
    ui.MoveMap(550, 240);
    ui.View.CancelInteraction();
    ui.Paint();
    ui.UpMap(550, 240);
    PointNear(new(250, 96), new(ui.Fruit(id).TimeMs, ui.Fruit(id).X));
    True(!ui.View.WantsCapture && !ui.View.IsDirty, "Capture cancellation retained a partial edit.");
    ui.DownMap(250, 96);
    ui.MoveMap(500, 160);
    ui.UpMap(500, 160);
    Near(500, ui.Fruit(id).TimeMs);
    ui.Key('Z', ctrl: true);
    True(!ui.View.IsDirty, "Capture cancellation corrupted the next transaction.");
}

static void DraftUndo()
{
    var ui = new Ui();
    int fruits = ui.View.Document.Fruits.Count, tracks = ui.View.Document.Tracks.Count;
    ui.Key('F');
    ui.ClickMap(3500, 500);
    ui.Key('B');
    ui.ClickMap(2000, 24);
    ui.ClickMap(3000, 40);
    True(ui.View.Document.Tracks.Count == tracks + 1, "Curve draft was not created.");
    ui.Key('Z', ctrl: true);
    True(ui.View.Document.Tracks.Count == tracks, "Undo did not cancel the draft.");
    True(ui.View.Document.Fruits.Count == fruits + 1, "Cancelling a draft also undid the preceding fruit.");
    True(!ui.View.WantsCapture, "Cancelled draft retained capture.");
    ui.Key('Z', ctrl: true);
    True(ui.View.Document.Fruits.Count == fruits && !ui.View.IsDirty, "A second undo did not revert the preceding fruit.");
}

static void ZeroHandleAnchor()
{
    var ui = new Ui();
    var id = ui.View.Document.Tracks[0].Nodes[1].Id;
    ui.EditTrack(ui.View.Document.Tracks[0].Id);
    ui.ClickMap(2500, 392);
    ui.Anchor(id).HandleIn = default; ui.Paint();
    True(ui.Anchor(id).HandleIn == new MapPoint(0, 0), "Zero-length handle setup failed.");
    ui.DownMap(2500, 392);
    ui.MoveMap(2625, 360);
    ui.UpMap(2625, 360);
    var anchor = ui.Anchor(id);
    PointNear(new(2625, 360), new(anchor.TimeMs, anchor.X));
    True(anchor.HandleIn == new MapPoint(0, 0), "Dragging an anchor changed its overlapping handle.");
    Valid(ui);
}




static void DraftCompletion()
{
    var ui = new Ui();
    int tracks = ui.View.Document.Tracks.Count;
    ui.Key('B');
    ui.ClickMap(2000, 24);
    ui.ClickMap(3000, 240, ctrl: true);
    var track = ui.View.Document.Tracks[^1];
    True(track.Nodes[1].HandleIn == default && track.Nodes[0].HandleOut == default
        && CurveMath.SegmentKind(track, 0) == CurveKind.Linear, "Click-only drawing introduced curve handles.");
    ui.Key(13);
    True(ui.View.ActiveTool == "Slider", "Completed curve did not retain the Slider tool.");
    Valid(ui);
    Guid id = track.Id, anchorId = track.Nodes[1].Id;
    ui.Key('Z', ctrl: true);
    True(ui.View.Document.Tracks.Count == tracks && !ui.View.IsDirty, "Curve completion was not one undo transaction.");
    ui.Key('Y', ctrl: true);
    var restored = ui.View.Document.Tracks.Single(t => t.Id == id);
    True(restored.Nodes[1].Id == anchorId, "Curve redo replaced anchor identity.");
    Valid(ui);
}

static void UpwardPainting()
{
    var ui = new Ui();
    var plot = ui.Plot;
    var fruits = ui.Canvas.Circles.Where(c => c.Filled && c.Color == 0xFFFFFF
        && Math.Abs(c.Radius - CatchSize.FruitRadius(ui.View.Document.CircleSize) * plot.Width / 512) < 0.001).ToArray();
    True(fruits.Length >= 2, "No main-canvas fruit were painted.");
    True(fruits[1].Y < fruits[0].Y, "The later fruit was not painted above the earlier fruit.");
    Near(plot.Bottom - 250 * ui.View.PixelsPerMs, fruits[0].Y);
    Near(plot.Bottom - 500 * ui.View.PixelsPerMs, fruits[1].Y);
    var zero = ui.Canvas.Texts.Single(t => t.Value == "00:00:000" && t.X < plot.X && t.Y > plot.Y);
    var beat = ui.Canvas.Texts.Single(t => t.Value == "00:00:500" && t.X < plot.X && t.Y > plot.Y);
    True(beat.Y < zero.Y, "The time ruler increases downward.");
    True(zero.Y >= plot.Bottom - 16 && zero.Y + 14 <= plot.Bottom,
        "The zero-time label must remain readable inside the bottom edge.");
    var canvasPlot = ui.View.CanvasPlotBounds;
    True(ui.Canvas.Lines.Any(l => l.X1 == plot.X && l.X2 == plot.Right
        && l.Y1 == plot.Bottom && l.Y2 == plot.Bottom), "The zero-time grid line is not at the bottom.");
    var head = ui.Canvas.Lines.Single(l => l.Color == 0xF2C66D && l.X1 == canvasPlot.X
        && l.X2 == canvasPlot.Right && l.Y1 == l.Y2);
    Near(plot.Bottom - ui.View.PlayheadMs * ui.View.PixelsPerMs, head.Y1);
}

static void UpwardClickTime()
{
    var ui = new Ui();
    var map = new MapDocument { DurationMs = 10000 };
    map.Fruits.Add(new() { TimeMs = 1000, X = 100 });
    ui.LoadDocument(map);
    ui.ClickMap(1128, 480); Near(0, ui.View.PlayheadMs);
    ui.ClickMap(1730, 480); Near(0, ui.View.PlayheadMs);
    ui.ClickMap(1000, 100); Near(0, ui.View.PlayheadMs);
    ui.ClickMap(2300, 480, ctrl: true); Near(0, ui.View.PlayheadMs);
    ui.DownMap(2500, 450); ui.MoveMap(3000, 490); ui.UpMap(3000, 490);
    Near(0, ui.View.PlayheadMs);
    True(!ui.View.IsDirty, "Navigation or selection mutated the map.");
}

static void WheelAndPan()
{
    var ui = new Ui();
    var plot = ui.Plot;
    float x = plot.X + plot.Width / 2, y = plot.Y + plot.Height / 2;
    ui.View.Wheel(x, y, -360, false);
    ui.Paint();
    True(ui.View.ViewStartMs > 0, "Wheel down from the start did not reveal later times.");
    var before = ui.PaintedFruitAtX(128);
    double start = ui.View.ViewStartMs;
    ui.View.PointerDown(x, y, 1, false, false);
    True(ui.View.WantsCapture, "Middle-button pan did not request capture.");
    ui.View.PointerMove(x, y + 45, false, false);
    ui.Paint();
    var moved = ui.PaintedFruitAtX(128);
    Near(before.Y + 45, moved.Y);
    True(ui.View.ViewStartMs > start, "Dragging the upward timeline down did not expose later times.");
    ui.View.PointerUp(x, y + 45, 1);
    ui.Paint();
    Near(moved.Y, ui.PaintedFruitAtX(128).Y);
    True(!ui.View.WantsCapture && !ui.View.IsDirty, "Panning retained capture or edited the map.");
}

static void OverviewWheel()
{
    foreach (var (ready, playing) in new[] { (false, false), (true, false), (true, true) })
    {
        var ui = new Ui();
        var before = ui.View.Document.DeepClone();
        var seeks = new List<double>();
        int toggles = 0;
        ui.View.RequestSeek = seeks.Add;
        ui.View.RequestTogglePlayback = () => toggles++;
        ui.View.UpdateTransport(5000, ready ? 60000 : 0, ready, playing, false, null, ready ? "song.mp3" : null);
        ui.Paint();
        float x = 700, y = ui.Canvas.Outlines.Single(s => s.Color == 0x71849A).Bounds.Y + 20;
        double start = ui.View.PlayheadMs;
        double scale = ui.View.PixelsPerMs;
        ui.View.Wheel(x, y, -30, false); ui.Paint();
        Near(start, ui.View.PlayheadMs);
        for (int i = 0; i < 3; i++) ui.View.Wheel(x, y, -30, false);
        ui.Paint();
        Near(start + (playing ? 500 : 125), ui.View.PlayheadMs);
        Near(ui.View.PlayheadMs, seeks.Single());
        Near(ui.View.PlayheadMs - ui.Plot.Height * 0.25 / scale, ui.View.ViewStartMs);
        ui.View.Wheel(x, y, 120, false); ui.Paint();
        Near(start, ui.View.PlayheadMs);
        Near(scale, ui.View.PixelsPerMs);
        ui.View.Wheel(x, y, 120000, false); ui.Paint(); Near(0, ui.View.PlayheadMs);
        ui.View.Wheel(x, y, -120000, false); ui.Paint(); Near(ui.View.TimelineDurationMs, ui.View.PlayheadMs);
        True(ui.View.AudioPlaying == playing && toggles == 0, "Overview wheel changed playback intent");
        True(before.ContentEquals(ui.View.Document) && !ui.View.IsDirty, "Overview wheel edited the map");
        ui.Key('Z', ctrl: true);
        True(before.ContentEquals(ui.View.Document) && !ui.View.IsDirty, "Navigation entered undo history");
    }
}

static void ZoomPaintedAnchor()
{
    var ui = new Ui();
    var plot = ui.Plot;
    ui.View.Wheel(plot.X + plot.Width / 2, plot.Y + plot.Height / 2, -1440, false);
    ui.Paint();
    True(ui.View.ViewStartMs > 1000 && ui.View.ViewStartMs < 20000, "Zoom setup reached a viewport clamp.");
    var anchor = ui.PaintedFruitAtX(160);
    double initialScale = ui.View.PixelsPerMs;
    foreach (float delta in new[] { 120f, 120f, -120f, -120f })
    {
        double previousScale = ui.View.PixelsPerMs;
        ui.View.Wheel(anchor.X, anchor.Y, delta, false, false, true);
        ui.Paint();
        True(delta > 0 ? ui.View.PixelsPerMs > previousScale : ui.View.PixelsPerMs < previousScale,
            "Alt-wheel did not change zoom in the requested direction.");
        var after = ui.PaintedFruitAtX(160);
        // Horizontal positions scale around the playfield centre; pointer time stays fixed.
        Near(anchor.Y, after.Y);
        True(ui.View.ViewStartMs > 1000 && ui.View.ViewStartMs < 20000, "Zoom hit a viewport clamp.");
    }
    Near(initialScale, ui.View.PixelsPerMs);
    True(!ui.View.IsDirty, "Viewport zoom edited the map.");
}

static void ResetCanvasViewport()
{
    var ui = new Ui();
    string original = Snapshot(ui);
    ui.ClickText(FruitsAtelier.Localization.Strings.Get("ui.resetView"));
    Near(440.0 / 750 * (ui.Plot.Width / 512), ui.View.PixelsPerMs);
    Near(ui.View.PlayheadMs - ui.Plot.Height * 0.25 / ui.View.PixelsPerMs, ui.View.ViewStartMs);
    double restoredScale = ui.View.PixelsPerMs;
    var plot = ui.Plot;
    ui.View.Wheel(plot.X + plot.Width / 2, plot.Y + plot.Height / 2, 120, false, false, true);
    ui.Paint();
    True(ui.View.PixelsPerMs > restoredScale, "Manual zoom could not leave AR scale.");
    restoredScale = ui.View.PixelsPerMs;
    ui.ClickText(FruitsAtelier.Localization.Strings.Get("ui.resetView"));
    Near(restoredScale, ui.View.PixelsPerMs);
    Near(ui.View.PlayheadMs - ui.Plot.Height * 0.25 / ui.View.PixelsPerMs, ui.View.ViewStartMs);
    True(Snapshot(ui) == original && !ui.View.IsDirty, "Canvas reset edited the map.");
    ui.Key('Z', ctrl: true);
    True(Snapshot(ui) == original && !ui.View.IsDirty, "Canvas reset changed undo history.");
}

static void ArPreviewAndInput()
{
    var ui = new Ui(); ui.OpenPreview();
    ui.View.Document.Tracks.Clear();
    var fixtures = new (double Remaining, double X)[]
    {
        (-1, 22), (225, 42), (451, 62), (450, 82), (0, 102),
        (900, 142), (1800, 182), (1801, 202)
    };
    foreach (var fixture in fixtures)
        ui.View.Document.Fruits.Add(new Fruit { TimeMs = ui.View.PlayheadMs + fixture.Remaining, X = fixture.X });
    ui.Paint();
    string original = Snapshot(ui);
    ui.SetAr("10");
    Near(10, ui.View.Document.ApproachRate);
    AssertArPreview(ui, 450, fixtures, 42, 82);
    ui.SetAr("0");
    Near(0, ui.View.Document.ApproachRate);
    foreach (float height in new[] { 900f, 800f, 1050f })
    {
        ui.Resize(1440, height);
        AssertArPreview(ui, 1800, fixtures, 142, 182);
    }
    ui.SetAr("10");
    AssertArPreview(ui, 450, fixtures, 42, 82);
    ui.Paint();
    True(ui.Canvas.Texts.Any(t => t.Value.Contains("AR 10")), "AR must be displayed as read-only text.");
}

static void AssertArPreview(Ui ui, double preempt, (double Remaining, double X)[] fixtures, double halfX, double topX)
{
    var field = StandardPreviewFallBounds(ui);
    var catchLine = (X1: field.X, X2: field.Right, Y1: field.Bottom);
    Near(440.0 / 512, field.Height / field.Width);
    Near(field.Bottom, catchLine.Y1);
    var fruits = ui.Canvas.Circles.Where(c => c.Filled && c.Color == 0xFFFFFF && c.X > ui.Plot.Right
        && Math.Abs(c.Radius - CatchSize.FruitRadius(ui.View.Document.CircleSize) * field.Width / 512) < 0.001).ToArray();
    double visibleAhead = (catchLine.Y1 - ui.View.PreviewViewport.Y
        + CatchSize.FruitDiameter(ui.View.Document.CircleSize) * field.Width / 512 * 1.2) / (field.Height / preempt);
    int expectedCount = ui.View.Document.Fruits.Count(f => f.TimeMs >= ui.View.PlayheadMs
        && f.TimeMs <= ui.View.PlayheadMs + visibleAhead);
    True(fruits.Length == expectedCount, "Preview must preload objects through the viewport's padded upper edge.");
    foreach (var fixture in fixtures)
    {
        float expectedX = catchLine.X1 + (float)(fixture.X / 512) * (catchLine.X2 - catchLine.X1);
        var matches = fruits.Where(f => Math.Abs(f.X - expectedX) < 0.001).ToArray();
        bool visible = fixture.Remaining >= 0 && fixture.Remaining <= visibleAhead;
        True(matches.Length == (visible ? 1 : 0), $"Incorrect preview visibility for fruit at offset {fixture.Remaining}.");
    }
    RecordingCanvas.Dot AtX(double x) => fruits.Single(f => Math.Abs(f.X
        - (catchLine.X1 + x / 512 * (catchLine.X2 - catchLine.X1))) < 0.001);
    Near(field.Y + field.Height / 2, AtX(halfX).Y);
    Near(field.Y, AtX(topX).Y);
    Near(catchLine.Y1, AtX(102).Y);
}

static void ArScaleResize()
{
    var ui = new Ui();
    ui.ClickMap(2500, 392);
    ui.ClickMap(2500, 392);
    string original = Snapshot(ui);
    ui.Resize(980, 620);
    True(ui.Canvas.Texts.All(t => t.Value != "Catch 预览"), "Resize fixture did not hide the preview.");
    ui.ClickText(FruitsAtelier.Localization.Strings.Get("ui.resetView"));
    Near(440.0 / 750 * (ui.Plot.Width / 512), ui.View.PixelsPerMs);
    Near(ui.View.PlayheadMs - ui.Plot.Height * 0.25 / ui.View.PixelsPerMs, ui.View.ViewStartMs);
    double narrowScale = ui.View.PixelsPerMs;
    ui.Resize(1440, 900);
    Near(440.0 / 750 * (ui.Plot.Width / 512), ui.View.PixelsPerMs);
    True(ui.View.PixelsPerMs > narrowScale, "AR scale did not follow a wider canvas.");
    ui.Resize(980, 620);
    Near(narrowScale, ui.View.PixelsPerMs);
    True(Snapshot(ui) == original && !ui.View.IsDirty, "AR scaling during resize edited the map.");
}

static void MainCurveVisibility()
{
    var ui = new Ui();
    string original = Snapshot(ui);
    var curves = CurveCommands(ui, preview: false).Select(c => c.Segment!.Value).ToArray();
    var objects = ObjectCircles(ui, preview: false);
    var previewObjects = ObjectCircles(ui, preview: true);
    True(curves.Length > 0, "Main target curves are not visible by default.");
    AssertObjectKinds(ui, objects, ui.Plot.Width);
    ui.ClickText(FruitsAtelier.Localization.Strings.Get("ui.sliderPathCurves"));
    True(!CurveCommands(ui, preview: false).Any(), "Main target lines remained after hiding curves.");
    True(ObjectCircles(ui, preview: false).SequenceEqual(objects), "Hiding curves changed the main converted object sequence.");
    True(ObjectCircles(ui, preview: true).SequenceEqual(previewObjects), "The main curve toggle changed preview objects.");
    ui.ClickText(FruitsAtelier.Localization.Strings.Get("ui.sliderPathCurves"));
    True(CurveCommands(ui, preview: false).Select(c => c.Segment!.Value).SequenceEqual(curves), "Showing curves did not restore the target geometry.");
    True(ObjectCircles(ui, preview: false).SequenceEqual(objects), "Restoring curves changed converted objects.");
    True(Snapshot(ui) == original && !ui.View.IsDirty, "Curve visibility mutated the document or history.");
}

static void CircleSizeAcrossViews()
{
    var ui = new Ui(); ui.OpenPreview();
    string original = Snapshot(ui);
    double originalCs = ui.View.Document.CircleSize;
    var plot = ui.Plot;
    // Compare objects safely inside the viewport, so size-dependent edge culling cannot change the fixture set.
    float margin = CatchSize.FruitRadius(originalCs) * plot.Width / 512 * 1.5f;
    RecordingCanvas.Dot[] MainInterior() => ObjectCircles(ui, preview: false)
        .Where(c => c.Y > plot.Y + margin && c.Y < plot.Bottom - margin).ToArray();
    var main = MainInterior();
    RecordingCanvas.Dot[] PreviewInterior() => ObjectCircles(ui, preview: true)
        .Where(c => c.Y > ui.View.PreviewViewport.Y + margin && c.Y < StandardPreviewFallBounds(ui).Bottom - margin).ToArray();
    var preview = PreviewInterior();
    var field = StandardPreviewFallBounds(ui);
    AssertObjectKinds(ui, main, plot.Width);
    AssertObjectKinds(ui, preview, field.Width);
    ui.SetCs("7");
    Near(7, ui.View.Document.CircleSize);
    double previewRatio = CatchSize.FruitRadius(7) / CatchSize.FruitRadius(originalCs);
    True(previewRatio < 1, "CS setup did not reduce object size.");
    AssertScaled(main, MainInterior(), previewRatio);
    AssertScaled(preview, PreviewInterior(), previewRatio);
    ui.SetCs(originalCs.ToString(System.Globalization.CultureInfo.InvariantCulture));
    True(Snapshot(ui) == original, "Restoring fixture CS changed object data.");
    True(MainInterior().SequenceEqual(main), "Restoring CS did not restore main object sizes.");
    True(PreviewInterior().SequenceEqual(preview), "Restoring CS did not restore preview sizes.");
}

static Rect StandardPreviewFallBounds(Ui ui)
{
    var viewport = ui.View.PreviewViewport;
    float width = viewport.Height * 1024 / 768 * .8f;
    float catchY = viewport.Y + viewport.Height * .15f + 340 * width / 512;
    return new(viewport.X + (viewport.Width - width) / 2, catchY - 440 * width / 512, width, 440 * width / 512);
}

static void MainCurveSelectionOpacity()
{
    var ui = new Ui(); ui.OpenPreview();
    string original = Snapshot(ui);
    var objects = ObjectCircles(ui, preview: false);
    True(CurveCommands(ui, preview: false).Any(), "The main curve fixture is empty.");
    AssertMainDrawOrder();
    foreach (var command in CurveCommands(ui, preview: false)) Near(0.5, command.Segment!.Value.Opacity);
    AssertPreviewLayer();
    // The linear fixture has a distinct colour, so selected and unselected tracks can be distinguished without private state.
    ui.SelectTrack(ui.View.Document.Tracks.Single(t => t.Kind == CurveKind.Linear).Id);
    var selected = CurveCommands(ui, preview: false).Where(c => c.Segment!.Value.Color == 0x59D3C3).ToArray();
    var unselected = CurveCommands(ui, preview: false).Where(c => c.Segment!.Value.Color == 0xAB9DF2).ToArray();
    True(selected.Length > 0 && unselected.Length > 0, "The test must contain both selected and unselected curve layers.");
    foreach (var command in selected) Near(1, command.Segment!.Value.Opacity);
    foreach (var command in unselected) Near(0.5, command.Segment!.Value.Opacity);
    True(ObjectCircles(ui, preview: false).SequenceEqual(objects), "Curve selection changed the converted objects.");
    AssertMainDrawOrder();
    AssertPreviewLayer();
    var blank = ui.View.CanvasPlotBounds;
    ui.View.PointerDown(blank.X + 2, blank.Y + 40, 0, false, false);
    ui.View.PointerMove(blank.X + 12, blank.Y + 50, false, false);
    ui.View.PointerUp(blank.X + 12, blank.Y + 50, 0); ui.Paint();
    foreach (var command in CurveCommands(ui, preview: false)) Near(0.5, command.Segment!.Value.Opacity);
    AssertMainDrawOrder();
    AssertPreviewLayer();
    True(Snapshot(ui) == original && !ui.View.IsDirty, "Selection or opacity changes mutated the document.");

    void AssertMainDrawOrder()
    {
        int lastObject = ViewCommands(ui, preview: false).Where(c => c.Dot is { Filled: true, Color: 0xFFFFFF }).Max(c => c.Order);
        int firstCurve = CurveCommands(ui, preview: false).Min(c => c.Order);
        True(lastObject < firstCurve, "A main slider curve was painted beneath converted objects.");
    }
    void AssertPreviewLayer()
    {
        True(!CurveCommands(ui, preview: true).Any(), "Preview contains authored debug curves.");
    }
}

static IEnumerable<RecordingCanvas.Operation> ViewCommands(Ui ui, bool preview)
{
    Rect canvasPlot = ui.View.CanvasRenderBounds;
    return ui.Canvas.Operations.Where(c => c.Clip is { } clip && (preview ? clip == ui.View.PreviewViewport : clip == canvasPlot));
}

static IEnumerable<RecordingCanvas.Operation> CurveCommands(Ui ui, bool preview)
    => ViewCommands(ui, preview).Where(c => c.Segment is { Color: 0xAB9DF2 or 0x59D3C3 });

static RecordingCanvas.Dot[] ObjectCircles(Ui ui, bool preview)
    => ViewCommands(ui, preview).Where(c => c.Dot is { Filled: true, Color: 0xFFFFFF })
        .Select(c => c.Dot!.Value).ToArray();

static void AssertObjectKinds(Ui ui, RecordingCanvas.Dot[] circles, float fieldWidth)
{
    double cs = ui.View.Document.CircleSize;
    var radii = new[] { CatchSize.FruitRadius(cs), CatchSize.DefaultDropletRadius(cs), CatchSize.DefaultTinyDropletRadius(cs) };
    foreach (float radius in radii)
        True(circles.Any(c => Math.Abs(c.Radius - radius * fieldWidth / 512) < 0.001),
            "The fixture is missing a painted Fruit, Droplet or TinyDroplet type.");
}

static void AssertScaled(RecordingCanvas.Dot[] before, RecordingCanvas.Dot[] after, double ratio, bool comparePosition = true)
{
    True(before.Length > 0 && before.Length == after.Length, "CS changed the compared object sequence.");
    for (int i = 0; i < before.Length; i++)
    {
        if (comparePosition)
        {
            Near(before[i].X, after[i].X);
            Near(before[i].Y, after[i].Y);
        }
        Near(before[i].Radius * ratio, after[i].Radius);
    }
}

static string Snapshot(Ui ui) => System.Text.Json.JsonSerializer.Serialize(ui.View.Document);

static void Valid(Ui ui)
{
    var errors = CurveMath.Validate(ui.View.Document);
    True(errors.Count == 0, string.Join("; ", errors));
}

static void PointNear(MapPoint expected, MapPoint actual)
{
    Near(expected.TimeMs, actual.TimeMs);
    Near(expected.X, actual.X);
}

static void Near(double expected, double actual)
{
    if (!double.IsFinite(actual) || Math.Abs(expected - actual) > 0.001)
        throw new Exception($"Expected {expected:R}, got {actual:R}.");
}

static void True(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

sealed class Ui
{
    private float width = 1440, height = 900;
    public float Height => height;
    public float Width => width;
    public EditorView View { get; }
    public RecordingCanvas Canvas { get; } = new();
    public Ui(bool overview = true, TimeProvider? timeProvider = null, bool lockDropletSelection = false)
    {
        View = new(timeProvider: timeProvider);
        View.LibrarySettings.TestplayStartupDelaySeconds = 0;
        View.SetSliderEditingMode(SliderEditingMode.PenTool);
        PaintUntilReady();
        if (!lockDropletSelection)
        {
            var button = View.AssistButtonBounds[6];
            View.PointerMove(button.X + 10, button.Y + 10, false, false); Paint();
            ClickText(FruitsAtelier.Localization.Strings.Get("assist.lockDropletSelection"));
            View.PointerMove(0, 0, false, false); Paint();
        }
        if (overview) ShowFixtureOverview();
    }
    public void LoadDocument(MapDocument document)
    {
        View.LoadDocument(document);
        PaintUntilReady();
        ShowFixtureOverview();
    }
    public void PaintUntilReady()
    {
        var timer = System.Diagnostics.Stopwatch.StartNew();
        do { Paint(); if (!View.LibraryOpening) return; Thread.Sleep(5); } while (timer.Elapsed.TotalSeconds < 10);
        throw new TimeoutException("The editor did not finish preparing its opening media.");
    }
    private void ShowFixtureOverview()
    {
        // Keep fine pointer gestures above the drag threshold while showing multi-second fixtures.
        View.Wheel(Plot.X, Plot.Bottom, (float)(120 * Math.Log(0.09 / View.PixelsPerMs) / Math.Log(1.16)), false, false, true);
        if (Plot.Width < 256)
            View.Wheel(Plot.X, Plot.Bottom, (float)(120 * Math.Log(256 / Plot.Width) / Math.Log(1.16)), false, false, true);
        height = Math.Max(height, (float)(400 + 8000 * View.PixelsPerMs));
        Paint();
        float panY = Plot.Bottom - 1;
        float targetY = panY - (float)(View.ViewStartMs * View.PixelsPerMs);
        View.PointerDown(Plot.X, panY, 1, false, false);
        View.PointerMove(Plot.X, targetY, false, false);
        View.PointerUp(Plot.X, targetY, 1);
        Paint();
    }
    public Fruit Fruit(Guid id) => View.Document.Fruits.Single(f => f.Id == id);
    public Anchor Anchor(Guid id) => View.Document.Tracks.SelectMany(t => t.Nodes).Single(n => n.Id == id);
    public void OpenPreview() { if (!View.CatchPreviewVisible) { var r = View.PreviewToggleBounds; Click(r.X + 10, r.Y + 10); } }
    public void Paint()
    {
        var deadline = System.Diagnostics.Stopwatch.StartNew();
        do
        {
            Canvas.Clear(); View.Render(Canvas, width, height);
            if (!View.LegacyDropletRefreshBusy) return;
            if (deadline.Elapsed.TotalSeconds > 15) throw new Exception("Legacy droplet validation did not settle.");
            Thread.Sleep(1);
        } while (true);
    }
    public void Resize(float width, float height) { this.width = width; this.height = height; Paint(); }
    public void SetAr(string value) { View.Document.ApproachRate = double.Parse(value, System.Globalization.CultureInfo.InvariantCulture); Paint(); }
    public void SetCs(string value) { View.Document.CircleSize = double.Parse(value, System.Globalization.CultureInfo.InvariantCulture); Paint(); }
    public void Key(int key, bool ctrl = false, bool shift = false) { View.KeyDown(key, ctrl, shift); Paint(); }
    public void SetSnapDivisor(int divisor)
    {
        int[] values = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 16];
        int index = Array.IndexOf(values, divisor);
        if (index < 0) throw new ArgumentOutOfRangeException(nameof(divisor));
        var slider = View.SnapSliderBounds;
        float left = slider.X + 7, right = slider.Right - 31;
        float x = left + index / (float)(values.Length - 1) * (right - left);
        View.PointerDown(x, slider.Y + slider.Height / 2, 0, false, false);
        View.PointerUp(x, slider.Y + slider.Height / 2, 0);
        Paint();
    }
    public void Type(string value) { foreach (char c in value) View.TextInput(c); }
    public void TogglePointCurve()
    {
        ClickText(FruitsAtelier.Localization.Strings.Get("ui.edit"));
        ClickText(FruitsAtelier.Localization.Strings.Get("history.togglePointCurve"));
    }
    public void SelectTrack(Guid id)
    {
        Key('1');
        var track = View.Document.Tracks.Single(t => t.Id == id);
        ClickMap(track.Nodes[0].TimeMs, track.Nodes[0].X);
        Key('1');
    }
    public void EditTrack(Guid id)
    {
        Key('B'); Key('1');
        var track = View.Document.Tracks.Single(t => t.Id == id);
        var point = Screen(track.Nodes[0].TimeMs, track.Nodes[0].X);
        View.PointerDoubleClick(point.X, point.Y, false, false);
        Paint();
    }
    public void ClickFruit(Guid id) { var fruit = Fruit(id); ClickMap(fruit.TimeMs, fruit.X); }
    public void ClickText(string text)
    {
        if ((text == FruitsAtelier.Localization.Strings.Get("ui.resetView") || text == FruitsAtelier.Localization.Strings.Get("ui.anchorSnap")
            || text == FruitsAtelier.Localization.Strings.Get("ui.sliderPathCurves")) && !Canvas.Texts.Any(t => t.Value == text))
            ClickText(FruitsAtelier.Localization.Strings.Get("ui.view"));
        string visible = text.Split("  ", 2)[0];
        var label = Canvas.Texts.Single(t => t.Value == (Canvas.Texts.Any(t => t.Value == text) ? text : visible));
        Click(label.X + 4, label.Y + 5);
    }
    public void ClickSettingsCategory(string key)
    {
        var bounds = View.SettingsBounds;
        // The modal is drawn after the covered editor, which can contain the same label.
        var label = Canvas.Texts.Last(t => t.Value == FruitsAtelier.Localization.Strings.Get(key)
            && t.X >= bounds.X + 16 && t.X < bounds.X + 198 && t.Y >= bounds.Y + 78 && t.Y < bounds.Bottom);
        Click(label.X + 4, label.Y + 5);
    }
    public void ClickObjectAction(string text)
    {
        var label = Canvas.Texts.Last(t => t.Value == text);
        Click(label.X + 4, label.Y + 5);
    }
    public void ConversionMode(bool stack)
    {
        var label = Canvas.Texts.Last(t => t.Value == FruitsAtelier.Localization.Strings.Get(stack ? "conversion.stackTab" : "conversion.streamTab"));
        Click(label.X + 4, label.Y + 5);
    }
    public void StreamSnap(int divisor)
    {
        int[] values = View.LibrarySettings.ExperimentalSnapDivisions ? [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 16, 24, 32, 48] : [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 16];
        var r = View.StreamSnapBounds;
        Click(r.X + 7 + Array.IndexOf(values, divisor) / (float)(values.Length - 1) * (r.Width - 62), r.Y + r.Height / 2);
    }
    public void FocusField(string text)
    {
        var label = Canvas.Texts.Single(t => t.Value == text && t.X > 1000);
        Click(label.X + 100, label.Y + 5);
    }
    public void SetField(string label, string value) { FocusField(label); Type(value); Key(13); }
    public void ClickMap(double time, double x, bool ctrl = false) { var p = Screen(time, x); View.PointerDown(p.X, p.Y, 0, false, ctrl); Paint(); View.PointerUp(p.X, p.Y, 0); Paint(); }
    public (float X, float Y) ScreenAt(double time, double x) => Screen(time, x);
    public void DownMap(double time, double x)
    {
        var p = Screen(time, x); View.PointerDown(p.X, p.Y, 0, false, false); Paint();
    }
    public void HoldMap(double time, double x, Action? advance = null)
    {
        DownMap(time, x);
        if (advance is null) Thread.Sleep(1050); else advance();
        Paint(); UpMap(time, x);
    }
    public void MoveMap(double time, double x)
    {
        var p = Screen(time, x); View.PointerMove(p.X, p.Y, false, false); Paint();
    }
    public void UpMap(double time, double x)
    {
        var p = Screen(time, x); View.PointerUp(p.X, p.Y, 0); Paint();
    }
    public void Click(float x, float y)
    {
        View.PointerDown(x, y, 0, false, false); Paint();
        View.PointerUp(x, y, 0); Paint();
    }
    public Rect Plot => View.PlayfieldBounds;
    public RecordingCanvas.Dot PaintedFruitAtX(double mapX)
    {
        float screenX = Plot.X + (float)(mapX / 512) * Plot.Width;
        return Canvas.Circles.Single(c => c.Filled && c.Color == 0xFFFFFF
            && Math.Abs(c.Radius - CatchSize.FruitRadius(View.Document.CircleSize) * Plot.Width / 512) < 0.001
            && Math.Abs(c.X - screenX) < 0.001f);
    }
    private (float X, float Y) Screen(double time, double x)
    {
        var plot = Plot;
        return (plot.X + (float)(x / 512) * plot.Width,
            plot.Bottom - (float)((time - View.ViewStartMs) * View.PixelsPerMs));
    }
}

sealed class RecordingCanvas : ICanvas
{
    public readonly record struct Label(string Value, float X, float Y, uint Color = 0, float Size = 0, float MaxWidth = 10000, bool Bold = false, float Opacity = 1);
    public readonly record struct Dot(float X, float Y, float Radius, bool Filled, uint Color, float Opacity = 1);
    public readonly record struct Segment(float X1, float Y1, float X2, float Y2, uint Color, float Opacity, float Width = 1);
    public readonly record struct Outline(Rect Bounds, uint Color);
    public readonly record struct Operation(int Order, Rect? Clip, Dot? Dot, Segment? Segment);
    public readonly record struct PaintCall(uint Color, float Opacity, Rect? FillBounds = null, Segment? Line = null);
    private readonly Stack<Rect> clipStack = new();
    public readonly record struct Texture(string Path, Rect Bounds, float Opacity);
    public List<Texture> Images { get; } = [];
    public bool AcceptBackgrounds { get; set; }
    public bool BackgroundImage(string path, Rect destination)
    { Images.Add(new(path, destination, 1)); return AcceptBackgrounds; }
    public List<(float Rotation, bool Additive, uint Tint)> Sprites { get; } = [];
    public bool SpriteImage(string path, Rect destination, uint tint, Rect source, float opacity, float rotation, bool additive)
    {
        Sprites.Add((rotation, additive, tint));
        return Image(path, destination, tint, source, opacity);
    }
    public List<Label> Texts { get; } = [];
    public List<Rect> Clips { get; } = [];
    public List<Dot> Circles { get; } = [];
    public List<Segment> Lines { get; } = [];
    public List<Outline> Outlines { get; } = [];
    public List<Outline> Fills { get; } = [];
    public List<Operation> Operations { get; } = [];
    public List<PaintCall> PaintCalls { get; } = [];
    public List<System.Numerics.Vector2[]> WaveformTiles { get; } = [];
    public void FillWaveform(ReadOnlySpan<System.Numerics.Vector2> contour, uint color) => WaveformTiles.Add(contour.ToArray());
    public void Clear() { WaveformTiles.Clear(); Fills.Clear(); Images.Clear(); Sprites.Clear(); Texts.Clear(); Clips.Clear(); Circles.Clear(); Lines.Clear(); Outlines.Clear(); Operations.Clear(); PaintCalls.Clear(); clipStack.Clear(); }
    public void Fill(Rect r, uint color, float radius = 0, float opacity = 1)
    { Fills.Add(new(r, color)); PaintCalls.Add(new(color, opacity, FillBounds: r)); }
    public void Stroke(Rect r, uint color, float width = 1, float radius = 0) => Outlines.Add(new(r, color));
    public void Line(float x1, float y1, float x2, float y2, uint color, float width = 1, float opacity = 1)
    {
        var line = new Segment(x1, y1, x2, y2, color, opacity, width);
        Lines.Add(line);
        PaintCalls.Add(new(color, opacity, Line: line));
        Operations.Add(new(Operations.Count, clipStack.TryPeek(out var clip) ? clip : null, null, line));
    }
    public void Circle(float x, float y, float radius, uint color, bool filled = true, float width = 1, float opacity = 1)
    {
        var dot = new Dot(x, y, radius, filled, color, opacity);
        Circles.Add(dot);
        Operations.Add(new(Operations.Count, clipStack.TryPeek(out var clip) ? clip : null, dot, null));
    }
    public bool Image(string filePath, Rect destination, uint tint = 0xFFFFFF, Rect? source = null, float opacity = 1) { Images.Add(new(filePath, destination, opacity)); return false; }
    public void Text(string text, float x, float y, float size, uint color, float maxWidth = 10000, bool bold = false)
        => Texts.Add(new(text, x, y, color, size, maxWidth, bold));
    public void TextOpacity(string text, float x, float y, float size, uint color, float maxWidth, bool bold, float opacity)
    {
        if (opacity > 0) Texts.Add(new(text, x, y, color, size, maxWidth, bold, opacity));
    }
    public void Clip(Rect r) { Clips.Add(r); clipStack.Push(r); }
    public void Unclip() { if (clipStack.Count > 0) clipStack.Pop(); }
}
