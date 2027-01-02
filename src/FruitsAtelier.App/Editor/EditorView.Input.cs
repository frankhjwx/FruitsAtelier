using L = FruitsAtelier.Localization.Strings;
using System.Globalization;
using FruitsAtelier.Core;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private const float ContentDragThreshold = 6;

    private double timelineMsPerDip;
    private float snapWheelRemainder, toolWheelRemainder;
    private int breakStartMs;
    private int OverviewTime(float x) => (int)Math.Clamp(Math.Round((x - overview.X) / overview.Width * TimelineDurationMs), 0, int.MaxValue);
    private float TimelineHeadX => overview.X + (float)(playhead / TimelineDurationMs) * overview.Width;
    private bool HitsTimelineHead(float x, float y) => !OverviewTimelineCollapsed && Math.Abs(x - TimelineHeadX) <= 6
        && y >= overview.Y - 7 && y <= overview.Bottom + 2;

    public void PointerLeave()
    {
        if (ErrorVisible) { mouseX = mouseY = -1; return; }
        if (WantsCapture) return;
        mouseX = mouseY = -1;
        AdvanceCanvasBackgroundDim();
        _ = BookmarkToolbarVisible;
    }

    private void StartOverviewSeek(float x, float y)
    {
        bool grabbedHead = HitsTimelineHead(x, y);
        drag = DragKind.Timeline;
        dragStartX = x;
        timelineMsPerDip = TimelineDurationMs / overview.Width;
        BeginTimelineScrub();
        if (!grabbedHead) SeekTo(Math.Clamp(((double)x - overview.X) / overview.Width, 0, 1) * TimelineDurationMs);
        dragStartTime = playhead;
    }

    private void PointerDownCore(float x, float y, int button, bool shift, bool ctrl)
    {
        if (syncModePrompt && SynchronizationVisible && !ErrorVisible)
        {
            mouseX = x; mouseY = y;
            if (button == 0) for (int i = hits.Count - 1; i >= 0; i--)
                if (hits[i].Bounds.Contains(x, y)) { if (hits[i].Enabled) hits[i].Action(); break; }
            return;
        }
        if (DiscussionImageVisible && !ErrorVisible && !DiscardConfirmationVisible) { DiscussionImagePointerDown(x, y, button); return; }
        if (PatternNameVisible && !ErrorVisible) { mouseX = x; mouseY = y; PatternNamePointerDown(x, y, button); return; }
        if (GalleryTagsVisible && !ErrorVisible) { mouseX = x; mouseY = y; GalleryTagsPointerDown(x, y, button); return; }
        if (OsuLinkPickerVisible && !ErrorVisible)
        {
            OsuLinkPickerPointerDown(x, y, button);
            return;
        }
        if (AcknowledgementsVisible) { AcknowledgementsPointerDown(x, y, button); return; }
        if (SynchronizationBlocksInput || SynchronizationWaitVisible)
        {
            if (button == 0 && HeaderNavigationBounds.Contains(x, y)) ShowLibrary();
            return;
        }
        if (!ErrorVisible && !DiscardConfirmationVisible && (CapturingShortcut || shortcutResetMode))
        {
            mouseX = x; mouseY = y;
            if (button == 0) for (int i = hits.Count - 1; i >= 0; i--)
                if (hits[i].Bounds.Contains(x, y)) { if (hits[i].Enabled) hits[i].Action(); break; }
            return;
        }
        placementCtrl = ctrl;
        if (IsTestplaying) { TestplayPointerDown(x, y, button); return; }
        if (ErrorVisible || DiscardConfirmationVisible)
        {
            mouseX = x; mouseY = y;
            if (!ErrorVisible && MapTemplatesVisible && MapTemplatesPointerDown(x, y, button)) return;
            if (!ErrorVisible && addDifficultyConfirmation && !MapTemplatesVisible && NewDifficultySourcePointer(x, y)) return;
            if (button == 0) for (int i = hits.Count - 1; i >= 0; i--)
                if (hits[i].Bounds.Contains(x, y)) { if (hits[i].Enabled) hits[i].Action(); break; }
            return;
        }
        if (CollaborationReportVisible)
        {
            mouseX = x; mouseY = y; CollaborationReportPointerDown(x, y, button); return;
        }
        if (HitsoundCopierVisible)
        {
            mouseX = x; mouseY = y;
            if (copierSourcesOpen && !copierSourceBounds.Contains(x,y)
                && !HitsoundSourceSelectorBounds.Contains(x,y))
                copierSourcesOpen=false;
            if (button == 0) for (int i = hits.Count - 1; i >= 0; i--)
                if (hits[i].Bounds.Contains(x, y)) { if (hits[i].Enabled) hits[i].Action(); break; }
            return;
        }
        ResetTextCaret();
        mouseX = x; mouseY = y;
        if (HitsoundingTimingFocused)
        {
            if (button == 0 && !ctrl && hitsoundingTimingInputBounds.Contains(x, y))
            { FocusInput(textEditor.Field, editBuffer, x, shift); return; }
            EndHitsoundingTimingInput();
        }
        if (DifficultyRowsInput) { DifficultyRowsPointerDown(x, y, button); return; }
        timingPointerShift = shift;
        if (contextItems.Count == 0 && !hitsoundingLibrarySection.Contains(x, y))
        {
            hitsoundingLibraryFocused = false;
            if (hitsoundingNaming) { hitsoundingNaming = false; textEditor.Field = ""; }
        }
        if (RotationVisible)
        {
            RotationPointerDown(x, y, button);
            return;
        }
        if (BananaEditVisible)
        {
            if (button == 0) for (int i = hits.Count - 1; i >= 0; i--)
                if (hits[i].Bounds.Contains(x, y)) { if (hits[i].Enabled) hits[i].Action(); break; }
            return;
        }
        if (DistanceSnapDialogVisible)
        {
            dsSliderShift = shift;
            DistanceSnapPointerDown(x, y, button);
            return;
        }
        if (timingContextMenu && contextItems.Count > 0)
        {
            if (button == 0) ActivateContextMenu(x, y); else contextItems.Clear();
            timingContextMenu = contextItems.Count > 0;
            return;
        }
        if (TimingModal || TimingWindowContains(x, y))
        {
            timingSetupFocused = TimingSetupVisible;
            if (!TimingModal && TimingSetupVisible) { timingFields.Clear(); timingFields.AddRange(timingWindowFields); }
            TimingPointerDown(x, y, button); return;
        }
        if (TimingSetupVisible)
        {
            if (!CommitTimingField()) return;
            timingSetupFocused = false;
            timingFields.Clear(); timingFields.AddRange(timingBackgroundFields);
        }
        if (BookmarkToolbarVisible && BookmarkToolbarBounds.Contains(x, y))
        {
            if (!BeginOverlayDrag(x, y, button)) BookmarkToolbarPointerDown(x, y, button);
            return;
        }
        if (!LibraryVisible && !SongSetupVisible && panelMenuOpen) { PanelPointerDown(x, y); return; }
        if (BeginVolumePopoverPointer(x, y, button)) return;
        if (DockTogglePointerDown(x, y, button)) return;
        if (HitsoundingPointerDown(x, y, button, ctrl, shift)) return;
        if (TimingPageVisible && !SongSetupVisible && menu < 0 && y >= 122 && rightPanel.Contains(x, y)) { TimingPointerDown(x, y, button); return; }
        if (SongSetupVisible) { SongSetupPointerDown(x, y, button, shift); return; }
        if (VolumeDialogVisible)
        {
            if (BeginWorkspaceScroll(x, y, button) || BeginVolumeDrag(x, y, button)) return;
            if (button == 0) for (int i = hits.Count - 1; i >= 0; i--)
                if (hits[i].Bounds.Contains(x, y)) { if (hits[i].Enabled) hits[i].Action(); break; }
            return;
        }
        if (updatesPage)
        {
            if (button == 0) for (int i = hits.Count - 1; i >= 0; i--)
                if (hits[i].Bounds.Contains(x, y)) { if (hits[i].Enabled) hits[i].Action(); break; }
            return;
        }
        if (TimeJumpVisible || StreamDialogVisible || MergeDialogVisible)
        {
            if (StreamDialogVisible && stackMode && !StackNumericPointerDown(x, y)) return;
            if (StreamDialogVisible && stackMode && StackPointerDown(x, y, button)) return;
            if (StreamDialogVisible && button == 0 && StreamSnapBounds.Contains(x, y))
            { streamSnapDragging = true; SetStreamSnap(x); return; }
            if (button == 0) for (int i = hits.Count - 1; i >= 0; i--)
                if (hits[i].Bounds.Contains(x, y)) { if (hits[i].Enabled) hits[i].Action(); break; }
            return;
        }
        if (LanguagePointerDown(x, y, button)) return;
        if (BeginSettingsColourDrag(x, y, button)) return;
        if (SliderDialogVisible)
        {
            if (button == 0) for (int i = sliderDialogHits.Count - 1; i >= 0; i--)
                if (sliderDialogHits[i].Bounds.Contains(x, y)) { if (sliderDialogHits[i].Enabled) sliderDialogHits[i].Action(); break; }
            return;
        }
        if (LibraryVisible && LibraryPointerDown(x, y, button)) return;
        if (LibraryVisible || ExportVisible) { if (button == 0) for (int i = hits.Count - 1; i >= 0; i--) if (hits[i].Bounds.Contains(x, y)) { if (hits[i].Enabled) hits[i].Action(); break; } return; }
        if (drag != DragKind.None) return;
        if (PatternEditingPointerDown(x, y, button)) return;
        if (PatternGalleryPointerDown(x, y, button, shift, ctrl)) return;
        if (BeginOverlayDrag(x, y, button)) return;
        if (BookmarkToolbarPointerDown(x, y, button)) return;
        if (BeginTimelinePanelResize(x, y, button)) return;
        if (BeginDockHorizontal(x, y, button)) return;
        if (!IsOsuCanvas && !TimingPageVisible && !HitsoundingPageVisible && sliderModeFlyoutOpen
            && menu < 0 && contextItems.Count == 0 && DrawingFlyoutBounds.Contains(x, y))
        {
            if (button == 0) for (int i = hits.Count - 1; i >= 0; i--)
                if (hits[i].Bounds.Contains(x, y)) { if (hits[i].Enabled) hits[i].Action(); break; }
            return;
        }
        if (BeginDockPointer(x, y, button)) return;
        if (AimodPointer(x, y, button, shift, ctrl)) return;
        if (PatternSearchPointer(x, y, button)) return;
        if (BookmarkPanelPointer(x, y, button)) return;
        if (BeatmapDockPointer(x, y, button) || RandomDockPointer(x, y, button)) return;
        if (DockContentInputAvailable && PanelVisible(DockPanel.SliderInspector) && menu < 0 && contextItems.Count == 0 && inspectorBounds.Contains(x, y))
        {
            if (button == 0) for (int i = hits.Count - 1; i >= 0; i--)
                if (hits[i].Bounds.Contains(x, y)) { if (hits[i].Enabled) hits[i].Action(); return; }
            if (button == 0 && !notesLocked)
                for (int i = 0; i < fields.Count; i++)
                    if (fields[i].Bounds.Contains(x, y)) { FocusField(i); FocusInput("numeric:" + i, editBuffer, x); return; }
            return;
        }
        if (BrowserToolbarPointer(x, y, button)) return;
        if (SongDockPointer(x, y, button, shift)) return;
        if (CollaborationPointer(x, y, button)) return;
        if (DiscussionPointerDown(x, y, button)) return;
        if (VerifierPointerDown(x, y, button)) return;
        if (MediaScrollbarPointerDown(x, y, button)) return;
        if (NotesPointer(x, y, button, shift)) return;
        if (PatternDockPointer(x, y, button)) return;
        if (CanvasScalePointerDown(x, y, button)) return;
        if (TimingPageVisible && menu < 0 && contextItems.Count == 0 && WaveformBounds.Contains(x, y))
        { TimingWaveformPointer(x, y, button); return; }
        if (BeginCanvasBackgroundDimPointer(x, y, button)) return;
        if (menu < 0 && contextItems.Count == 0 && MovementPanelPointerDown(x, y, button)) return;
        if (menu < 0 && contextItems.Count == 0 && DistancePointerDown(x, y, button, shift)) return;
        if (button == 2 && DockTabContext(x, y)) return;
        if (button == 2 && DifficultyTabContext(x, y)) return;
        if (OsuPointerDown(x, y, button, shift, ctrl)) return;
        if (menu >= 0 && button != 0) { menu = -1; return; }
        if (button == 2 && contextItems.Count == 0 && editField < 0 && DeleteDrawPart(x, y)) return;
        if (IsLazerEditing && HandleLazerPointerDown(x, y, button, shift, ctrl)) return;
        if (button == 2)
        {
            if (editField >= 0 && !CommitField()) return;
            contextItems.Clear(); menu = -1;
            if (overview.Contains(x, y))
            {
                int time = OverviewTime(x);
                var period = OsuTimeline.Breaks(Document).FirstOrDefault(b => time >= b.StartMs && time <= b.EndMs);
                if (period.EndMs > period.StartMs) Edit(L.Get("timeline.removeBreak"), () => OsuTimeline.RemoveBreak(Document, period));
                return;
            }
            if (objectTimeline.Contains(x, y)) DeleteTimelineObject(x, y);
            else RightClickCanvas(x, y);
            return;
        }
        if (contextItems.Count > 0)
        {
            if (button == 0) ActivateContextMenu(x, y);
            return;
        }
        if (button == 1 && canvas.Contains(x, y))
        {
            if (!AudioPlaying) pinPlayhead = false;
            dragStartX = x; panStartX = canvasPanX;
            drag = DragKind.Pan; dragStartY = y; dragStartTime = AudioPlaying ? playhead : viewStart; return;
        }
        if (button != 0) return;
        if (BeginTabPointer(x, y)) return;
        if (editField >= 0 && !CommitField()) return;
        if (menu >= 0)
        {
            var popup = MenuBounds;
            if (popup.Contains(x, y) || (menu == 2 || menu == 4) && gridLevelMenuOpen && gridLevelMenuBounds.Contains(x, y))
            {
                for (int i = hits.Count - 1; i >= menuHitStart; i--)
                    if (hits[i].Bounds.Contains(x, y)) { if (hits[i].Enabled) hits[i].Action(); return; }
                return;
            }
            bool sameHeader = menu != 3 && HeaderMenuBounds(menu).Contains(x, y);
            menu = -1;
            if (sameHeader) return;
            if (y >= 39) return;
        }
        if (!TimingPageVisible && (leftDockResizeBounds.Contains(x, y) || rightDockResizeBounds.Contains(x, y)))
        {
            dockResizeLeft = leftDockResizeBounds.Contains(x, y);
            drag = DragKind.PreviewResize; return;
        }
        if (difficultyCurveVisible && DifficultyCurveGraphBounds.Contains(x, y))
        { drag = DragKind.DifficultySeek; SeekDifficultyCurve(y); return; }
        if (BeginPlaybackLineDrag(x, y, ctrl || shift)) return;
        if (zoomSlider.Contains(x, y))
        {
            SetCanvasZoom(x);
            drag = DragKind.CanvasZoom;
            return;
        }
        if (snapSlider.Contains(x, y))
        {
            drag = DragKind.SnapDivisor; SetSnapDivisor(x);
            BeginPointerDrag(x, y);
            return;
        }
        for (int i = hits.Count - 1; i >= 0; i--)
            if (hits[i].Bounds.Contains(x, y))
            {
                if (hits[i].Enabled) hits[i].Action();
                else StatusMessage = L.Get("editor.status.operationUnavailable");
                return;
            }
        for (int i = 0; i < fields.Count; i++)
            if (fields[i].Bounds.Contains(x, y))
            {
                if (draftTrack != Guid.Empty) { StatusMessage = L.Get("editor.status.finishBeforeNumericEdit"); return; }
                FocusField(i); FocusInput("numeric:" + i, editBuffer, x); return;
            }
        if (objectTimeline.Contains(x, y))
        {
            if (IsLazerEditing && HandleLazerTimelineRange(x, y, shift, ctrl)) return;
            if (!ctrl && !shift && BeginBreakEdge(x, y)) return;
            BeginObjectTimeline(x, y, ctrl); return;
        }
        if (!AudioLoading && (overview.Contains(x, y) || HitsTimelineHead(x, y)))
        {
            if (overview.Contains(x, y) && ctrl)
            {
                int time = OverviewTime(x);
                int nearest = OsuTimeline.Bookmarks(Document).Where(t => Math.Abs(t - time) * overview.Width / TimelineDurationMs <= 5)
                    .OrderBy(t => Math.Abs(t - time)).DefaultIfEmpty(-1).First();
                Edit(L.Get("timeline.bookmark"), () => OsuTimeline.ToggleBookmark(Document, nearest >= 0 ? nearest : time));
                return;
            }
            if (overview.Contains(x, y) && shift)
            {
                breakStartMs = OverviewTime(x);
                drag = DragKind.Break;
                return;
            }
            StartOverviewSeek(x, y);
            return;
        }
        if (!EditingPlot.Contains(x, y)) return;
        if (ctrl && !shift && InsertDrawAnchor(x, y)) return;
        if (!ctrl && !shift && TryBeginShapeEdit(x, y)) return;
        if (!ctrl && !shift && !AspirePlacement && PickDrawLayer(x, y)) return;
        if (gridTool == GridTool.Rect && GridCornerAt(x, y) is { } corner)
        { BeginGridResize(corner.Grid, corner.Corner, x, y); return; }
        if (ctrl && !shift && TryEditCorridorPoint(x, y, CorridorPointAction.InsertOrStraighten)) return;
        if (!ctrl && !shift && tool == Tool.Select && !AspirePlacement && TryBeginDtbPath(x, y)) return;
        if (GridActive && gridTool != GridTool.Rect && draftTrack == Guid.Empty && !ResolveGridTarget(x, y)) return;
        if (FillingShape || GridActive && gridTool != GridTool.Curve || DodgeActive && tool == Tool.Fruit)
        { BeginAspirePlacement(x, y); return; }
        if (DodgeActive && tool == Tool.Slider && draftTrack == Guid.Empty)
        {
            if (notesLocked) { StatusMessage = L.Get("assist.locked"); return; }
            if (!FruitPlacementContains(x, y) || LegacyDropletRefreshBusy) return;
        }
        if (!IsOsuCanvas && tool is Tool.Fruit or Tool.Slider or Tool.Banana
            && Document.CollaborationEditableRanges is { } allowedSections
            && !CollaborationSectionEditing.Contains(allowedSections, MapAt(x, y, true).TimeMs, MapAt(x, y, true).TimeMs))
        { SetNotice(L.Get("collab.locked")); return; }
        if (!IsOsuCanvas && HitCatchObject(x, y) is { } readOnlyHit && IsReadOnlySlider(readOnlyHit.SourceId))
        {
            if (showTargets && ctrl && objectSelection.Count == 1 && objectSelection.Contains(readOnlyHit.SourceId))
            { ShowSliderCanvasChoice([readOnlyHit.SourceId]); return; }
            if (tool == Tool.Select)
            {
                if (!objectSelection.Contains(readOnlyHit.SourceId) || ctrl) PickObject(readOnlyHit.SourceId, ctrl);
                clickedCoordinate = readOnlyHit;
                PickSoundEdge(readOnlyHit);
                BeginSliderHold(x, y, ctrl || shift);
                if (!ctrl) BeginObjectDrag(x, y);
                return;
            }
        }
        timelineFruit = null;
        if (!ctrl && tool == Tool.Select && objectSelection.Count == 1 && SelectedDistanceObject() is { IsStandalone: false } selectedChild
            && !SelectionTransformBounds.Contains(x, y)
            && HitCatchObject(x, y)?.SourceId != selectedChild.SourceId && HitTrackPath(x, y) != selectedChild.SourceId
            && HitSliderLocation(x, y)?.Id != selectedChild.SourceId)
        {
            SelectObjects([selectedChild.SourceId], selectedChild.SourceId);
            return;
        }
        BeginSliderHold(x, y, ctrl || shift);
        if (notesLocked && tool != Tool.Fruit && draftTrack == Guid.Empty && draftBanana == Guid.Empty)
        {
            if (HitCatchObject(x, y) is { } lockedHit) { PickObject(lockedHit.SourceId, ctrl); PickSoundEdge(lockedHit); return; }
            else if (HitSliderLocation(x, y) is { } lockedSlider) { PickObject(lockedSlider.Id, ctrl); return; }
            else if (HitBananaRectangle(x, y) is { } lockedBanana) { PickObject(lockedBanana.Id, ctrl); return; }
            else if (tool == Tool.Select || SelectedTrack is not null) { BeginBox(x, y, ctrl, false); return; }
        }
        if (tool == Tool.Fruit) { PlaceFruit(x, y); return; }
        if (tool == Tool.Slider && draftTrack != Guid.Empty && LegacyMode)
        {
            PlaceLegacyPoint(x, y, StraightPointPlacement);
            return;
        }
        if (ctrl && StraightenHitPoint(x, y)) return;
        if (ctrl && tool == Tool.Select && SelectedTrack is { } parent && HitCatchObject(x, y) is { } other && other.SourceId != parent.Id)
        { PickObject(other.SourceId, true); return; }
        if (ctrl && tool == Tool.Select && SelectedImportedSlider is { } importedParent
            && HitCatchObject(x, y) is { } otherObject && otherObject.SourceId != importedParent.Id)
        { PickObject(otherObject.SourceId, true); return; }
        if (!ctrl && TryBeginSelectionTransform(x, y)) return;
        if (!ctrl && !HitSelectedSliderControl(x, y) && TryBeginSelectedSliderObjectDrag(x, y)) return;
        if (showTargets && ctrl && tool is Tool.Select or Tool.Slider && objectSelection.Count == 1
            && SelectedImportedSlider is { } imported)
        {
            var point = MapAt(x, y, anchorSnap, clampX: false);
            var generated = conversion!.Sliders.FirstOrDefault(s => s.SourceId == imported.Id);
            if (generated is not null && point.TimeMs > generated.StartTimeMs && point.TimeMs < generated.StartTimeMs + generated.DurationMs)
            {
                double duration = generated.DurationMs / generated.SpanCount;
                int span = Math.Min(generated.SpanCount - 1, (int)((point.TimeMs - generated.StartTimeMs) / duration));
                double local = point.TimeMs - generated.StartTimeMs - span * duration;
                InsertControlPoint(new(imported.Id, generated.StartTimeMs + (span % 2 == 0 ? local : duration - local)), point.X);
            }
            return;
        }
        if (LegacyMode && HandleLegacyPointerDown(x, y, button, ctrl)) return;
        if (!LegacyMode && showTargets && ctrl && tool is Tool.Select or Tool.Slider
            && draftTrack == Guid.Empty && objectSelection.Count <= 1 && SelectedTrack is { } insertTrack)
        {
            var point = MapAt(x, y, anchorSnap, clampX: false);
            if (point.TimeMs > insertTrack.Nodes[0].TimeMs && point.TimeMs < CurveMath.EndTimeMs(insertTrack))
                InsertControlPoint(new(insertTrack.Id, CurveMath.FirstSpanTime(insertTrack, point.TimeMs)), point.X);
            return;
        }
        if (!ctrl && TryBeginBananaBoundaryDrag(x, y)) return;
        if (tool != Tool.Slider && !ctrl && showTargets && objectSelection.Count == 1 && SelectedTrack is { } selectedObject)
        {
            foreach (var node in selectedObject.Nodes)
                if (Near(Point(node), x, y, 9))
                {
                    tool = Tool.Select;
                    PickAnchor(selectedObject, node, false);
                    if (LegacyMode) BeginLegacyDrag(selectedObject, Point(node), x, y);
                    else BeginNodeDrag(selectedObject, node, DragKind.Anchor, x, y);
                    return;
                }
        }
        if (SliderControlsActive && !LegacyMode && showTargets && SelectedTrack is { } selected)
        {
            foreach (var node in selected.Nodes)
                if (Near(Point(node), x, y, 7))
                {
                    PickAnchor(selected, node, ctrl);
                    if (!ctrl && anchorSelection.Count == 1) BeginNodeDrag(selected, node, DragKind.Anchor, x, y);
                    return;
                }
            for (int index = 0; index < selected.Nodes.Count; index++)
            {
                var node = selected.Nodes[index];
                if (index > 0 && PenHandle(selected, index, true) != default && CurveMath.SegmentKind(selected, index - 1) == CurveKind.Bezier && HitPenHandle(selected, index, true, x, y))
                { BeginNodeDrag(selected, node, DragKind.HandleIn, x, y); return; }
                if (PenHandle(selected, index, false) != default && (index < selected.Nodes.Count - 1 && CurveMath.SegmentKind(selected, index) == CurveKind.Bezier || selected.Id == draftTrack) && HitPenHandle(selected, index, false, x, y))
                { BeginNodeDrag(selected, node, DragKind.HandleOut, x, y); return; }
            }
        }
        if (tool == Tool.Select && draftTrack == Guid.Empty && objectSelection.Count == 0 && SelectedTrack is { } editedTrack)
        {
            if (HitCatchObject(x, y) is null && HitTrackPath(x, y) == Guid.Empty && HitBananaRectangle(x, y) is null)
            {
                BeginBox(x, y, ctrl, true);
                return;
            }
            tool = Tool.Select;
            SelectObjects([editedTrack.Id], editedTrack.Id);
        }
        if (tool == Tool.Slider)
        {
            if (draftTrack == Guid.Empty && dropletSelectionLocked
                && HitCatchObject(x, y, includeLockedDroplets: true) is { Kind: CatchObjectKind.Droplet or CatchObjectKind.TinyDroplet } lockedDroplet)
            { PickObject(lockedDroplet.SourceId, false); return; }
            if (FreehandPlacement) StartStroke(x, y);
            else if (LegacyMode) PlaceLegacyPoint(x, y, ctrl);
            else AddCurveAnchor(x, y, StraightPointPlacement);
            return;
        }
        var hitObject = HitCatchObject(x, y);
        bool sliderPathOverBanana = hitObject?.Kind == CatchObjectKind.Banana && showTargets && HitSliderLocation(x, y) is not null;
        if (!sliderPathOverBanana && hitObject is not null)
        {
            bool parentSelected = objectSelection.Count == 1 && objectSelection.Contains(hitObject.SourceId);
            bool editableChild = Document.Tracks.Any(t => t.Id == hitObject.SourceId);
            bool streamChild = hitObject.Kind == CatchObjectKind.Fruit
                && Document.Tracks.Any(t => t.Id == hitObject.SourceId && t.StreamSnapDivisor is not null);
            bool childSelected = distanceObject == (hitObject.SourceId, hitObject.EventIndex);
            bool sliderChild = !hitObject.IsStandalone || editableChild && hitObject.Kind == CatchObjectKind.Fruit;
            PickObject(hitObject.SourceId, ctrl);
            clickedCoordinate = hitObject.Kind is CatchObjectKind.Fruit or CatchObjectKind.Droplet or CatchObjectKind.TinyDroplet ? hitObject : null;
            if (sliderChild && (!parentSelected || streamChild && !childSelected
                || !editableChild && hitObject.Kind != CatchObjectKind.Fruit))
                distanceObject = null;
            else PickSoundEdge(hitObject);
            if (ctrl) return;
            if (sliderChild)
            {
                if (parentSelected && (!streamChild || childSelected)
                    && (hitObject.Kind == CatchObjectKind.Fruit
                        || editableChild && hitObject.Kind is (CatchObjectKind.Droplet or CatchObjectKind.TinyDroplet)))
                {
                    BeginSliderObjectDrag(hitObject, x, y);
                    return;
                }
                StatusMessage = L.Get("editor.status.parentSelected", hitObject.Kind == CatchObjectKind.Banana ? L.Get("editor.object.bananaShower") : L.Get("editor.object.sliderWithSpace"), Time(hitObject.TimeMs));
                BeginObjectDrag(x, y);
                if (parentSelected && streamChild) pendingStreamChildSelection = hitObject;
                return;
            }
            if (Document.Fruits.FirstOrDefault(f => f.Id == hitObject.SourceId) is { } fruit)
            {
                BeginObjectDrag(x, y);
                return;
            }
        }
        if (showTargets)
        {
            foreach (var track in Document.Tracks.AsEnumerable().Reverse().Where(t => CanSelectCollaborationObject(t.Id)))
                foreach (var node in track.Nodes)
                    if (Near(Point(node), x, y, 9))
                    { PickObject(track.Id, ctrl); return; }
            foreach (var track in Document.Tracks.Where(t => CanSelectCollaborationObject(t.Id)))
                for (int s = 0; s < track.Nodes.Count - 1; s++)
                {
                    if (!SegmentNearPointer(track, s, y)) continue;
                    var last = Screen(CurveMath.Evaluate(track, s, 0));
                    for (int n = 1; n <= 64; n++)
                    {
                        var p = Screen(CurveMath.Evaluate(track, s, n / 64.0));
                        if (SegmentDistance(x, y, last.X, last.Y, p.X, p.Y) < 6)
                        {
                            PickObject(track.Id, ctrl);
                            if (!ctrl) BeginObjectDrag(x, y);
                            return;
                        }
                        last = p;
                    }
                }
            if (HitSliderLocation(x, y) is { } sliderLocation)
            {
                PickObject(sliderLocation.Id, ctrl);
                if (!ctrl) BeginObjectDrag(x, y);
                return;
            }
        }
        if (HitBananaRectangle(x, y) is { } shower)
        {
            PickObject(shower.Id, ctrl);
            if (!ctrl) BeginObjectDrag(x, y);
            return;
        }
        if (tool == Tool.Banana)
        {
            StartBanana(x, y);
            return;
        }
        BeginBox(x, y, ctrl, false);
    }

    private void PointerMoveCore(float x, float y, bool shift, bool ctrl)
    {
        if (syncModePrompt && SynchronizationVisible && !ErrorVisible) { mouseX = x; mouseY = y; return; }
        if (tabPointer || DifficultyRowsInput)
        {
            mouseX = x; mouseY = y;
            if (tabPointer) MoveTabPointer(x, y);
            return;
        }
        if (MoveHitsoundingSetScroll(y)) return;
        if (volumePopoverDrag >= 0) { MoveVolumePopoverPointer(x, y); return; }
        if (HitsoundingPointerMove(x, y)) return;
        if (MoveOverlayDrag(x, y)) return;
        UpdateBookmarkHover(x, y);
        if (DiscussionImageVisible) { DiscussionImagePointerMove(x, y); return; }
        if (discussionTextPressed is not null) { mouseX = x; mouseY = y; MoveDiscussionTextSelection(x, y); return; }
        if (discussionQuoteDrag is not null) { MoveDiscussionQuoteScrollbar(y); return; }
        if (discussionScrollbarDragging) { MoveDiscussionScrollbar(y); return; }
        if (patternScrollGrab.HasValue) { MovePatternScroll(y); return; }
        if (verifierScrollbarDragging) { mouseX = x; mouseY = y; MoveVerifierScrollbar(y); return; }
        if (mediaScrollbarDragging) { mouseX = x; mouseY = y; MoveMediaScrollbar(y); return; }
        if (GalleryTagsVisible) { mouseX = x; mouseY = y; if (!PatternNameVisible) { if (MoveGalleryTagOrder(x, y)) return; if (textSelecting && GalleryTagTextFocused) MoveInputSelection(x); else MoveGalleryTagColour(x, y); } return; }
        if (PatternGalleryPointerMove(x, y)) return;
        if (templatePointer) { mouseX = x; mouseY = y; MoveMapTemplate(x, y); return; }
        if (CollaborationReportVisible) { mouseX = x; mouseY = y; if (collaborationReportDragging) MoveCollaborationReport(x, y); return; }
        if (RotationVisible) { mouseX = x; mouseY = y; RotationPointerMove(x, y); return; }
        if (aimodGesture != AimodGesture.None) { MoveAimodPointer(x, y); return; }
        if (notesSelecting) { PositionNotesCaret(x, y, true); return; }
        if (dockPressed is not null) { MoveDockPointer(x, y); return; }
        if (AcknowledgementsVisible)
        {
            mouseX = x; mouseY = y;
            if (acknowledgementsScrollDragging) MoveAcknowledgementsScroll(y);
            return;
        }
        if (movementPanelPointer) { MoveMovementPanel(x, y); return; }
        if (SynchronizationBlocksInput) return;
        MoveVolumePopoverPointer(x, y);
        if (MoveCanvasBackgroundDimPointer(x, y)) return;
        if (backgroundDimDragging) { mouseX = x; mouseY = y; UpdateBackgroundDimDrag(x); return; }
        if (timingSnapDragging) { SetTimingSnap(x); return; }
        if (timingWindowDragging) { MoveTimingWindow(x, y); return; }
        if (timingScrollDragging) { UpdateTimingScroll(y); return; }
        if (timingVolumeStart is not null) { UpdateTimingVolume(x); return; }
        if (TimingModal || TimingWindowContains(x, y) && drag == DragKind.None) { mouseX = x; mouseY = y; return; }
        if (volumePopoverDrag >= 0) return;
        if (textSelecting) { mouseY = y; MoveInputSelection(x); return; }
        if (dsSnapDragging) { SetDistanceSnapSubdivision(x); return; }
        if (dsBaseDragging) { UpdateDistanceBase(x); return; }
        if (HitsoundCopierVisible) { mouseX = x; mouseY = y; return; }
        if (dockHorizontalDrag is not null) { MoveDockHorizontal(x); return; }
        if (beatmapDragging) { MoveBeatmapStrength(x); return; }
        if (randomDragging) { MoveRandomStrength(x); return; }
        if (SongSetupVisible || SongDockEditing && songDrag >= 0) { mouseX = x; mouseY = y; MoveSongSetup(x, y, shift); return; }
        if (dsSliderDrag >= 0) { UpdateDistanceSnapSlider(x, shift); return; }
        if (distanceDragging) { UpdateDistanceSlider(x, shift); return; }
        bool modifierChanged = placementCtrl != ctrl;
        placementCtrl = ctrl;
        if (volumeDrag >= 0) { UpdateVolumeDrag(x); return; }
        mouseX = x; mouseY = y;
        if (IsTestplaying) { TestplayPointerMove(x, y); return; }
        if (workspaceScrollDragging) { MoveWorkspaceScroll(y); return; }
        if (settingsColourDrag != 0) { UpdateSettingsColourDrag(x, y); return; }
        if (updatesPage) return;
        if (sliderHoldConsumed) return;
        if (HasSliderHold && (Math.Abs(x - sliderHoldX) >= 2 || Math.Abs(y - sliderHoldY) >= 2)) { sliderHoldId = Guid.Empty; noteHoldTarget = null; }
        if ((StreamDialogVisible || PatternDockEditing) && stackFruitDragging >= 0) { MoveStackFruit(x, y); return; }
        if ((StreamDialogVisible || PatternDockEditing) && stackPointDragging >= 0) { MoveStackPoint(x, y); return; }
        if ((StreamDialogVisible || PatternDockEditing) && streamSnapDragging) { SetStreamSnap(x); return; }
        if (TimeJumpVisible || BananaEditVisible || StreamDialogVisible || MergeDialogVisible || VolumeDialogVisible || DistanceSnapDialogVisible) return;
        if (ErrorVisible || DiscardConfirmationVisible) return;
        if (SliderDialogVisible) return;
        if (librarySettingsOpen || ExportVisible || languageMenuOpen) return;
        if (LibraryVisible)
        {
            if (papaya is { Pressed: true }) papaya.Move(x, y);
            else MoveLibraryPointer(y);
            return;
        }
        if (DrawingStroke) { MoveStroke(x, y, false, modifierChanged); return; }
        if (OsuPointerMove(x, y, shift)) return;
        if (drag == DragKind.TimelinePanelResize) { MoveTimelinePanelResize(y); return; }
        if (drag == DragKind.PreviewResize)
        {
            ResizePreviewDock(x);
            return;
        }
        if (drag == DragKind.DifficultySeek) { SeekDifficultyCurve(y); return; }
        if (drag == DragKind.None)
        {
            if (LegacyMode && draftTrack != Guid.Empty) UpdateLegacyPreview(x, y);
            return;
        }
        if (drag == DragKind.PlaybackLine) { MovePlaybackLine(y); return; }
        if (drag == DragKind.CanvasZoom) { if (canvasScaleAxis >= 0) SetCanvasAxisZoom(x); else SetCanvasZoom(x); return; }
        if (drag == DragKind.SnapDivisor) { SetSnapDivisor(x); return; }
        if (drag == DragKind.Marquee) { MoveBox(x, y); return; }
        if (drag == DragKind.Pan)
        {
            if (IsLazerEditing)
            {
                lazerPanX = panStartX + x - dragStartX;
                ClampCanvasPan();
                return;
            }
            canvasPanX = panStartX + x - dragStartX; ClampCanvasPan();
            double panTime = dragStartTime + (y - dragStartY) / pixelsPerMs;
            if (AudioPlaying) SeekTo(panTime);
            else { viewStart = panTime; ClampView(); }
            return;
        }
        if (drag == DragKind.Timeline) { NavigateTime(x); return; }
        if (drag == DragKind.BreakEdge) { MoveBreakEdge(x); return; }
        if (!dragMoved)
        {
            if (MathF.Abs(x - dragStartX) < ContentDragThreshold && MathF.Abs(y - dragStartY) < ContentDragThreshold) return;
            dragMoved = true;
        }
        if (drag == DragKind.TimelineTail) { MoveTimelineTail(x, shift); return; }
        if (drag == DragKind.Objects) { if (selectionScaleSide != 0) ScaleSelectedObjects(x); else MoveSelectedObjects(x, y, shift); return; }
        if (drag == DragKind.SliderObject)
        {
            if (MoveStreamEndpoint(x, y)) return;
            if (!TryBeginSliderEndpointTimeDrag(y)) { MoveSliderObject(x); return; }
        }
        if (drag == DragKind.LegacyControl) { MoveLegacyPoints(x, y); return; }
        if (drag is DragKind.BananaStart or DragKind.BananaEnd) { MoveBananaBoundary(x, y, shift); return; }
        var raw = Transform.ToMap(x, y) - dragOffset;
        var p = new MapPoint(Math.Clamp(raw.TimeMs, 0, EditableDurationMs), SnapX(raw.X));
        if (SelectedTrack is { } track && SelectedAnchor is { } node)
        {
            if (drag == DragKind.Anchor)
            {
                bool endpoint = node == track.Nodes[0] || node == track.Nodes[^1];
                bool snapTime = endpoint ? snap || track.EndpointSnap is not null : anchorSnap;
                if (snapTime)
                {
                    double time = endpoint ? SnapTrackEndpoint(track, raw.TimeMs, node == track.Nodes[^1])
                        : SnapTiming().Snap(raw.TimeMs, divisor);
                    p = new(Math.Clamp(time, 0, EditableDurationMs), p.X);
                }
                var start = Point(node);
                if (!CurveMath.TryMoveAnchor(track, node.Id, p.TimeMs, p.X, out var error))
                {
                    if (endpoint && snapTime)
                        CurveMath.TryMoveAnchor(track, node.Id, start.TimeMs, p.X, out _);
                    else
                        ClampMove(start, p, value => CurveMath.TryMoveAnchor(track, node.Id, value.TimeMs, value.X, out _));
                    StatusMessage = error;
                }
                else
                {
                    Document.DurationMs = Math.Max(Document.DurationMs, CurveMath.EndTimeMs(track));
                    StatusMessage = L.Get("editor.status.anchorPosition", Time(node.TimeMs), Number(node.X));
                }
            }
            else if (drag == DragKind.DraftHandle)
            {
                var cursor = MapAt(x, y, false, clampX: false);
                double dt = cursor.TimeMs - node.TimeMs;
                double dx = cursor.X - node.X;
                node.HandleOut = new(dt, dx);
                if (track.Nodes.Count > 1)
                {
                    var previous = track.Nodes[^2];
                    node.HandleIn = new(-dt, -dx);
                    previous.OutgoingKind = previous.HandleOut != default || node.HandleIn != default ? CurveKind.Bezier : CurveKind.Linear;
                }
                selectedPart = DragKind.HandleOut;
                StatusMessage = L.Get("editor.status.definingHandle");
            }
            else
            {
                bool incoming = drag == DragKind.HandleIn;
                int segment = track.Nodes.IndexOf(node) - (incoming ? 1 : 0);
                try
                {
                    ControlCurveEditing.ConvertToPen(track, segment);
                }
                catch (ArgumentException ex) { StatusMessage = ex.Message; return; }
                var start = incoming ? node.HandleIn : node.HandleOut;
                var cursor = Transform.ToMap(x, y) - dragOffset;
                var desired = cursor - Point(node);
                if (!CurveMath.TryMoveHandle(track, node.Id, incoming, desired, out var error))
                {
                    ClampMove(start, desired, value => CurveMath.TryMoveHandle(track, node.Id, incoming, value, out _));
                    StatusMessage = error;
                }
                else StatusMessage = L.Get("editor.status.handleAdjusted");
            }
        }
    }

    private void PointerUpCore(float x, float y, int button, bool shift = false)
    {
        if (syncModePrompt && SynchronizationVisible && !ErrorVisible) return;
        if (tabPointer && button == 0)
        {
            MoveTabPointer(x, y); FinishTabPointer(cancel: false);
            if (!tabMoved) SwitchDifficulty(tabPressed);
            return;
        }
        if (DifficultyRowsInput) return;
        if (hitsoundingSetDragging && button == 0) { MoveHitsoundingSetScroll(y); hitsoundingSetDragging = false; return; }
        if (EndVolumePopoverPointer(x, y, button)) return;
        if (HitsoundingPointerUp(x, y, button)) return;
        if (overlayDragging != 0 && button == 0) { MoveOverlayDrag(x, y); FinishOverlayDrag(); return; }
        if (DiscussionImageVisible) { DiscussionImagePointerUp(x, y, button); return; }
        if (discussionTextPressed is not null) { EndDiscussionTextSelection(x, y); return; }
        if (discussionQuoteDrag is not null) { MoveDiscussionQuoteScrollbar(y); discussionQuoteDrag = null; return; }
        if (discussionScrollbarDragging) { MoveDiscussionScrollbar(y); discussionScrollbarDragging = false; return; }
        if (patternScrollGrab.HasValue && button == 0) { MovePatternScroll(y); patternScrollGrab = null; return; }
        if (verifierScrollbarDragging && button == 0) { MoveVerifierScrollbar(y); verifierScrollbarDragging = false; return; }
        if (mediaScrollbarDragging && button == 0) { MoveMediaScrollbar(y); mediaScrollbarDragging = false; return; }
        if (GalleryTagsVisible) { if (button == 0) { if (EndGalleryTagOrder(x, y)) return; if (!PatternNameVisible) MoveGalleryTagColour(x, y); galleryTagDrag = 0; textSelecting = false; } return; }
        if (PatternGalleryPointerUp(x, y, button)) return;
        if (templatePointer && button == 0)
        {
            MoveMapTemplate(x, y);
            FinishMapTemplateDrag(cancel: ErrorVisible || !templateListBounds.Contains(x, y));
            return;
        }
        if (collaborationReportDragging) { MoveCollaborationReport(x, y); collaborationReportDragging = false; return; }
        if (CollaborationReportVisible) return;
        if (RotationVisible) { EndRotationPointer(x, y); return; }
        if (aimodGesture != AimodGesture.None && button == 0) { EndAimodPointer(x, y); return; }
        if (notesSelecting && button == 0) { FinishNotesSelection(x, y); return; }
        if (dockPressed is not null && button == 0) { EndDockPointer(x, y); return; }
        if (AcknowledgementsVisible) { acknowledgementsScrollDragging = false; return; }
        if (movementPanelPointer && button == 0)
        {
            MoveMovementPanel(x, y); movementPanelPointer = false;
            // Wait for release to distinguish a numeric-field click from a panel drag.
            if (!movementPanelMoved && movementPanelCorner == 0)
            {
                if (MovementModeBounds is { } mode && mode.Contains(movementPanelPointerX, movementPanelPointerY))
                    DockWorkspaceState.ShowPrecision = !DockWorkspaceState.ShowPrecision;
                else DistancePointerDown(movementPanelPointerX, movementPanelPointerY, button, shift);
            }
            textSelecting = false;
            return;
        }
        testplayCursorPressed = false;
        if (SynchronizationBlocksInput) return;
        if (EndCanvasBackgroundDimPointer(x, y, button)) return;
        if (backgroundDimDragging && button == 0) { UpdateBackgroundDimDrag(x); FinishBackgroundDimDrag(); return; }
        if (timingSnapDragging) { SetTimingSnap(x); timingSnapDragging = false; return; }
        if (timingWindowDragging && button == 0) { MoveTimingWindow(x, y); timingWindowDragging = false; return; }
        if (timingScrollDragging && button == 0) { UpdateTimingScroll(y); timingScrollDragging = false; return; }
        if (timingVolumeStart is not null) { UpdateTimingVolume(x); EndTimingVolume(false); return; }
        if (TimingModal) return;
        if (workspaceScrollDragging && button == 0) { MoveWorkspaceScroll(y); workspaceScrollDragging = false; return; }
        if (settingsColourDrag != 0 && button == 0) { UpdateSettingsColourDrag(x, y); settingsColourDrag = 0; return; }
        if (textSelecting && button == 0) { mouseY = y; MoveInputSelection(x); textSelecting = false; return; }
        if (HitsoundCopierVisible) return;
        if (dockHorizontalDrag is not null && button == 0) { MoveDockHorizontal(x); dockHorizontalDrag = null; return; }
        if (beatmapDragging && button == 0) { MoveBeatmapStrength(x); FinishBeatmapStrength(cancel: false); return; }
        if (randomDragging && button == 0) { MoveRandomStrength(x); randomDragging = false; return; }
        if (SongSetupVisible || songDrag >= 0) { if (button == 0) { MoveSongSetup(x, y, shiftHeld); songDrag = -1; } return; }
        if (distanceDragging && button == 0) { UpdateDistanceSlider(x, shiftHeld); distanceDragging = false; return; }
        if (updatesPage) return;
        if (dsSnapDragging && button == 0) { SetDistanceSnapSubdivision(x); dsSnapDragging = false; return; }
        if (dsBaseDragging && button == 0) { UpdateDistanceBase(x); dsBaseDragging = false; return; }
        if (dsSliderDrag >= 0 && button == 0) { UpdateDistanceSnapSlider(x, dsSliderShift); dsSliderDrag = -1; return; }
        if (volumeDrag >= 0 && button == 0) { UpdateVolumeDrag(x); FinishVolumeDrag(); return; }
        if (button == 0)
        {
            sliderHoldId = Guid.Empty; noteHoldTarget = null;
            if (sliderHoldConsumed) { sliderHoldConsumed = false; return; }
        }
        if (IsTestplaying) return;
        if ((StreamDialogVisible || PatternDockEditing) && stackFruitDragging >= 0 && button == 0)
        { MoveStackFruit(x, y); stackFruitDragging = -1; RecordStackDraft(); return; }
        if ((StreamDialogVisible || PatternDockEditing) && stackPointDragging >= 0 && button == 0)
        { MoveStackPoint(x, y); stackPointDragging = -1; RecordStackDraft(); return; }
        if ((StreamDialogVisible || PatternDockEditing) && streamSnapDragging && button == 0)
        { SetStreamSnap(x); streamSnapDragging = false; if (stackMode) RecordStackDraft(); return; }
        if (TimeJumpVisible || BananaEditVisible || StreamDialogVisible || MergeDialogVisible || VolumeDialogVisible || DistanceSnapDialogVisible) return;
        if (ErrorVisible || DiscardConfirmationVisible) return;
        if (SliderDialogVisible) return;
        if (LibraryVisible)
        {
            if (button == 0 && papaya is { Pressed: true }) papaya.Release(x, y, width, height);
            else if (button == 0) EndLibraryPointer(x, y);
            return;
        }
        if (librarySettingsOpen || ExportVisible) return;
        if (DrawingStroke && button == 0)
        {
            MoveStroke(x, y, true);
            if (SelectedTrack is { Nodes.Count: >= 2 }) FinishCurve(); else CancelInteraction();
            return;
        }
        if (OsuPointerUp(x, y, button, shift)) return;
        if (IsLazerEditing && lazerMiddleMarquee && button == 1 && drag == DragKind.Marquee)
        { lazerMiddleMarquee = false; PointerMove(x, y, shiftHeld, false); FinishBox(x, y); return; }
        if (drag == DragKind.None || button != (drag == DragKind.Pan ? 1 : 0)) return;
        if (drag == DragKind.TimelinePanelResize) { MoveTimelinePanelResize(y); FinishTimelinePanelResize(cancel: false); return; }
        if (drag == DragKind.Break)
        {
            int end = OverviewTime(x);
            if (Math.Abs(end - breakStartMs) >= 1)
                Edit(L.Get("timeline.addBreak"), () => OsuTimeline.AddBreak(Document, Math.Min(end, breakStartMs), Math.Max(end, breakStartMs)));
            drag = DragKind.None;
            return;
        }
        if (drag == DragKind.BreakEdge)
        {
            MoveBreakEdge(x);
            FinishBreakEdge();
            return;
        }
        PointerMove(x, y, shift, false);
        if (drag == DragKind.Timeline) { drag = DragKind.None; EndTimelineScrub(); return; }
        if (drag == DragKind.DifficultySeek) { drag = DragKind.None; return; }
        if (drag == DragKind.PlaybackLine) { FinishPlaybackLineDrag(); return; }
        if (drag == DragKind.Marquee) { FinishBox(x, y); return; }
        if (drag == DragKind.CanvasZoom) { canvasScaleAxis = -1; SaveCanvasScale(); }
        if (drag == DragKind.SnapDivisor) SaveMapEditingPreferences();
        if (draftTrack == Guid.Empty && drag is DragKind.Objects or DragKind.SliderObject or DragKind.Anchor or DragKind.HandleIn or DragKind.HandleOut or DragKind.BananaStart or DragKind.BananaEnd or DragKind.LegacyControl or DragKind.TimelineTail)
        {
            var readOnlyIds = IsOsuCanvas ? Document.Tracks.Select(t => t.Id) : Document.ImportedSliders.Select(s => s.Id);
            if (drag is not (DragKind.Objects or DragKind.TimelineTail) && history.TransactionChangesSliderGeometry(readOnlyIds))
            { var ids = readOnlyIds.Where(id => history.TransactionChangesSliderGeometry([id])).ToArray(); history.Cancel(); drag = DragKind.None; ShowSliderCanvasChoice(ids); return; }
            try
            {
                if (drag == DragKind.TimelineTail && tailImportedBefore is { } beforeTail
                    && Document.ImportedSliders.FirstOrDefault(s => s.Id == beforeTail.Id) is { } afterTail)
                    RemapOsuRepeatOverrides(beforeTail, afterTail);
            }
            catch (InvalidOperationException error)
            { history.Cancel(); drag = DragKind.None; StatusMessage = error.Message; return; }
            if (Document.DerandomizeDroplets is null && Document.Tracks.Any(track => pendingImplicitSliderConversions.Contains(track.Id)))
                Document.DerandomizeDroplets = Document.DerandomizeFSliderDroplets;
            CommitContentHistory();
        }
        pendingImplicitSliderConversions.Clear();
        if (drag == DragKind.SliderObject)
        {
            sliderObjectDragTarget = null;
            sliderObjectDragSource = sliderObjectDragShape = null;
            sliderObjectDragPrevious = null;
        }
        if (draftTrack != Guid.Empty && drag == DragKind.Anchor && !dragMoved
            && SelectedTrack is { } draft && SelectedAnchor == draft.Nodes[^1])
        {
            draft.Nodes[^1].HandleOut = default;
            draftStraight = true;
        }
        if (drag is DragKind.Objects or DragKind.BananaStart or DragKind.BananaEnd)
        {
            selectionScaleSide = 0;
            objectDragStart = null;
            EndObjectDragSnap();
            dragGrids = []; dragFruits.Clear(); dragTracks.Clear(); dragBananas.Clear();
            objectDragPrepared = false;
            if (AudioPlaying || pinPlayhead) FollowPlayhead();
        }
        if (pendingStreamChildSelection is { } streamChildSelection && !dragMoved && objectSelection.Contains(streamChildSelection.SourceId))
        {
            PickSoundEdge(streamChildSelection);
            distanceObject = (streamChildSelection.SourceId, streamChildSelection.EventIndex);
            StatusMessage = L.Get("editor.status.sliderObjectReady", Time(streamChildSelection.TimeMs));
        }
        pendingStreamChildSelection = null;
        drag = DragKind.None;
    }

    public void PointerDoubleClick(float x, float y, bool shift, bool ctrl)
    {
        if (MultiviewInput is { } state && MultiDoubleClick(state, x, y, shift, ctrl)) return;
        if (RecordingVisible) return;
        if (DifficultyRowsInput) return;
        if (ComboDialogVisible) return;
        if (DrawingStroke || drag is DragKind.Aspire or DragKind.DtbPath) return;
        if (syncModePrompt && SynchronizationVisible) return;
        if (libraryExitConfirmation) return;
        if (MaskEditorVisible || MediaRefinementVisible) return;
        if (librarySettingsOpen) { PointerDown(x, y, 0, shift, ctrl); return; }
        if (ErrorVisible) return;
        if (BrowserToolbarContains(x, y)) return;
        if (PatternNameVisible || GalleryTagsVisible || PatternEditingBusy) return;
        if (PatternGalleryPopupContains(x, y) || PatternGalleryInputAvailable
            && (galleryGridBounds.Contains(x, y) || galleryCategoryBounds.Contains(x, y))) return;
        if (CollaborationReportVisible) return;
        if (AcknowledgementsVisible) return;
        if (TogglePaneSeparator(x, y)) return;
        if (PatternSearchPointer(x, y, 0, doubleClick: true)) return;
        if (HitsoundingLibraryDoubleClick(x, y)) return;
        if (HitsoundingPageVisible && DockContentInputAvailable && y >= 122 && y < TransportTop)
        {
            if (HitsoundingTimingFocused && hitsoundingTimingInputBounds.Contains(x, y)) SelectInput(textEditor.Field, editBuffer);
            else if (!ctrl && !shift && menu < 0 && contextItems.Count == 0 && hitsoundingTimingBoxes.Any(t => t.Bounds.Contains(x, y)))
                PointerDown(x, y, 0, shift, ctrl);
            return;
        }
        if (AimodDocked && DockContentInputAvailable && aimodPanelBounds.Contains(x, y))
        {
            var row = aimodRowBounds.FirstOrDefault(r => r.Bounds.Contains(x, y));
            if (row.Bounds.Height > 0) LocateAimodIssue(aimodRows[row.Index]);
            return;
        }
        if (CanUseCanvasBackgroundDim && CanvasBackgroundDimBounds.Contains(x, y)) return;
        if (HitsoundCopierVisible) { PointerDown(x, y, 0, shift, ctrl); return; }

        if (SynchronizationBlocksInput || SynchronizationWaitVisible)
        {
            return;
        }
        if (librarySettingsOpen)
        {
            PointerDown(x, y, 0, shift, ctrl);
            return;
        }
        if (TimingModal || TimingWindowContains(x, y) || TimingPageVisible && rightPanel.Contains(x, y))
        {
            if (!TimingModal && TimingWindowContains(x, y) && timingListBounds.Contains(x, y))
            {
                var entries = VisibleTimingEntries();
                int row = (int)Math.Floor((y - timingListBounds.Y - 32 * TimingRowScale) / (28 * TimingRowScale));
                int capacity = Math.Max(1, (int)((timingListBounds.Height / TimingRowScale - 34) / 28));
                int index = timingScroll + row;
                if (x >= timingListBounds.X + 3 * TimingRowScale && x < timingListBounds.Right - 9 * TimingRowScale
                    && row >= 0 && row < capacity && index < entries.Length && CommitTimingField())
                    SeekTo(entries[index].Point.TimeMs);
                return;
            }
            var field = timingFields.FirstOrDefault(f => f.Bounds.Contains(x, y));
            if (field.Key is not null && CommitTimingField())
            { timingField = field.Key; timingText = field.Value; timingFieldApply = field.Apply; SelectInput("timing:" + field.Key, timingText); }
            return;
        }
        if (SongSetupVisible || SongDockEditing && songDockBounds.Contains(x, y))
        {
            foreach (var pair in songFieldBounds)
                if (pair.Value.Contains(x, y) && SongFieldEnabled(pair.Key))
                { songField = pair.Key; SelectInput("song:" + pair.Key, songValues[pair.Key]); return; }
            return;
        }
        if (DistanceEditing)
        {
            if (textLayouts.TryGetValue("distance", out var layout) && layout.Content.Contains(x, y))
                SelectInput("distance", editBuffer);
            else PointerDown(x, y, 0, shift, ctrl);
            return;
        }
        if (updatesPage) return;
        if (IsTestplaying) return;
        if (notesLocked && EditingPlot.Contains(x, y) && (IsOsuCanvas || tool != Tool.Select)) { PointerDown(x, y, 0, shift, ctrl); return; }
        if (BananaEditVisible || StreamDialogVisible || MergeDialogVisible || VolumeDialogVisible || DistanceSnapDialogVisible) return;
        if (RotationVisible) return;
        if (TimeJumpVisible) { if (TimeJumpInputBounds.Contains(x, y)) SelectInput("time", timeJumpText); return; }
        if (ErrorVisible || DiscardConfirmationVisible) return;
        if (SliderDialogVisible) return;
        if (PapayaHit(x, y)) return;
        if ((librarySettingsOpen || ExportVisible || LibraryVisible) && SelectLibraryInputAt(x, y)) return;
        if (librarySettingsOpen || ExportVisible) return;
        if (LibraryVisible) { if (!libraryPointerMoved && contextItems.Count == 0 && !languageMenuOpen) OpenLibraryCard(x, y); return; }
        for (int i = 0; i < fields.Count; i++)
            if (fields[i].Bounds.Contains(x, y))
            { FocusField(i); SelectInput("numeric:" + i, editBuffer); return; }
        if (objectTimeline.Contains(x, y) && menu < 0 && contextItems.Count == 0 && editField < 0
            && draftTrack == Guid.Empty && draftBanana == Guid.Empty)
        {
            for (int i = timelineObjects.Count - 1; i >= 0; i--)
            {
                var item = timelineObjects[i];
                if (!item.Bounds.Contains(x, y)) continue;
                CancelInteraction();
                SelectObjects([item.Id], item.Id);
                SeekTo(item.Time);
                return;
            }
            return;
        }
        if (IsOsuCanvas && EditingPlot.Contains(x, y))
        {
            OsuDoubleClick(x, y, shift);
            return;
        }
        if (FillingShape || GridActive && gridTool != GridTool.Curve || ctrl || tool == Tool.Fruit) { PointerDown(x, y, 0, shift, ctrl); return; }
        if (notesLocked && EditingPlot.Contains(x, y))
        {
            if (!shift && !buttonTargetIsUnavailable() && HitCatchObject(x, y) is { } locked) SeekCanvasObject(locked);
            else PointerDown(x, y, 0, shift, ctrl);
            return;
        }
        if (!LegacyMode && draftTrack != Guid.Empty && SelectedTrack is { } draft && Near(Point(draft.Nodes[^1]), x, y, 8))
        { draft.Nodes[^1].HandleOut = default; draftStraight = true; return; }
        if (!shift && EditingPlot.Contains(x, y) && !buttonTargetIsUnavailable()
            && TryEditCorridorPoint(x, y, CorridorPointAction.ToggleBoundary)) return;
        if (menu < 0 && contextItems.Count == 0 && editField < 0 && LegacyDoubleClick(x, y)) return;
        if (drag != DragKind.None || buttonTargetIsUnavailable()) return;
        if (!EditingPlot.Contains(x, y)) return;
        var hit = HitCatchObject(x, y);
        if (!shift && tool == Tool.Select && hit is not null)
        {
            SeekCanvasObject(hit);
            if (hit.IsStandalone || hit.Kind == CatchObjectKind.Banana || IsReadOnlySlider(hit.SourceId)) return;
        }
        Guid sourceId = hit is { IsStandalone: false } ? hit.SourceId : HitTrackPath(x, y);
        if (sourceId == Guid.Empty) return;
        if (Document.ImportedSliders.Any(slider => slider.Id == sourceId))
        {
            SelectObjects([sourceId], sourceId);
            ShowSliderCanvasChoice([sourceId]);
            return;
        }
        if (Document.Tracks.FirstOrDefault(track => track.Id == sourceId) is not { } track) return;
        tool = Tool.Select;
        SelectAnchors(track, []);
        StatusMessage = "";

        bool buttonTargetIsUnavailable() => editField >= 0 || draftTrack != Guid.Empty || draftBanana != Guid.Empty || menu >= 0 || contextItems.Count > 0;
    }

    private void SeekCanvasObject(ConvertedCatchObject hit)
    {
        // Exported hit positions can be rounded while the authored event retains fractional timing.
        var target = conversion!.Objects.FirstOrDefault(o => o.SourceId == hit.SourceId
            && o.EventIndex == hit.EventIndex && o.Kind == hit.Kind) ?? hit;
        SelectObjects([hit.SourceId], hit.SourceId);
        SeekTo(target.TimeMs);
    }

    public void Wheel(float x, float y, float delta, bool ctrl, bool shift = false, bool alt = false)
    {
        if (MultiviewInput is { } state)
        {
            if (state.Library.Visible || state.Menu >= 0) { MultiWheel(state, x, y, delta); return; }
            if (state.PendingChange || state.Captured) return;
            if (OutsideActiveLane(state, x, y))
            {
                if (delta == 0 || menu >= 0 || panelMenuOpen || contextItems.Count > 0
                    || LaneAt(state, x, y) is not { } lane || !PrepareLaneInput()) return;
                RequestLaneActivation(state, lane);
            }
        }
        if (recording is { } r)
        {
            if (r.Export is null) r.Scroll = Math.Clamp(r.Scroll - delta * .4f, 0, r.MaxScroll);
            return;
        }
        if (DifficultyRowsInput)
        {
            if (contextItems.Count > 0) contextItems.Clear();
            else if (difficultyTabStrip.Contains(x, y)) ScrollDifficultyRows(-Math.Sign(delta));
            return;
        }
        if (ComboDialogVisible) return;
        if (libraryExitConfirmation) return;
        if (MaskEditorVisible) return;
        if (DraggingRect)
        {
            if (ctrl || alt || altHeld || ErrorVisible || AudioLoading) return;
            if (IsLazerEditing) HandleLazerWheel(x, y, delta, false, shift || shiftHeld, false, false, true, false);
            else SeekByWheel(-delta / 120 * (shift || shiftHeld ? 4 : 1) * (LibrarySettings.ReverseCanvasScroll ? -1 : 1), 0);
            return;
        }
        if (drag is DragKind.Aspire or DragKind.DtbPath) return;
        if (DrawingStroke)
        {
            if (!ctrl && !ErrorVisible && EditingPlot.Contains(x, y))
                WheelStroke(x, y, delta, shift || shiftHeld, alt || altHeld);
            return;
        }
        if ((alt || altHeld) && !ctrl && !shift && !shiftHeld && CanUseVolumeWheel
            && (VolumePopoverVisible && VolumePopoverBounds.Contains(x, y) || !UsesAltWheelZoom(x, y)))
        {
            AdjustVolumeWheel(delta);
            return;
        }
        if (MediaRefinementVisible) return;
        if (SettingsOwnsInput) { SettingsWheel(x, y, delta); return; }
        if (!ErrorVisible && !DiscardConfirmationVisible && (CapturingShortcut || shortcutResetMode))
        {
            if (shortcutConfirming) shortcutConflictScroll = Math.Max(0, shortcutConflictScroll - delta / 120 * 44);
            return;
        }
        timingContextRequest++;
        if (ErrorVisible)
        {
            errorScroll = Math.Clamp(errorScroll - (int)(delta / 120) * 3, 0, Math.Max(0, errorLineCount - errorVisibleLines));
            return;
        }
        if (OsuLinkPickerVisible && !ErrorVisible)
        {
            if (osuLinkApplicationList.Contains(x, y))
                osuLinkFirstApplication = Math.Clamp(osuLinkFirstApplication - (int)(delta / 120), 0, Math.Max(0, osuLinkApplications.Count - osuLinkVisibleRows));
            return;
        }
        if (AcknowledgementsVisible)
        {
            if (acknowledgementsTextBounds.Contains(x, y)) { acknowledgementsScroll -= delta / 120 * 66; ClampAcknowledgementsScroll(); }
            return;
        }
        if (HitsoundCopierVisible)
        {
            if(copierSourcesOpen) copierSourceScroll = Math.Max(0,copierSourceScroll-(int)(delta/120)*3);
            else copierFileScroll = Math.Max(0,copierFileScroll-(int)(delta/120)*3);
            return;
        }
        bool navigationDrag = NavigationDuringDrag;
        double previousViewStart = viewStart, previousPlayhead = playhead;
        // Wheel navigation moves the slider beneath a stationary pointer, so it ends the hold gesture.
        if (navigationDrag && SliderHoldNeedsRedraw)
        { sliderHoldId = Guid.Empty; noteHoldTarget = null; }
        WheelCore(x, y, delta, ctrl, shift, alt);
        if (IsLazerEditing) return;
        if (navigationDrag && NavigationDuringDrag)
        {
            if (ctrl || alt || altHeld || !ContinueDragAfterNavigation(previousViewStart, previousPlayhead, shift || shiftHeld, ctrl))
                PointerMove(mouseX, mouseY, shift || shiftHeld, ctrl);
        }
    }

    private bool ContinueDragAfterNavigation(double previousViewStart, double previousPlayhead, bool shift, bool ctrl, bool requireStarted = false)
    {
        if (requireStarted && !dragMoved) return false;
        if (!NavigationDuringDrag || drag == DragKind.Objects && selectionScaleSide != 0) return false;
        double scroll = viewStart - previousViewStart;
        double time = drag == DragKind.TimelineTail || drag == DragKind.Objects && objectDragTimeline
            ? playhead - previousPlayhead : scroll;
        if (time == 0) return false;
        sliderHoldId = Guid.Empty; noteHoldTarget = null;
        if (drag == DragKind.SliderObject && TryBeginSliderEndpointTimeDrag(mouseY, navigation: true))
            dragOffset -= new MapPoint(scroll, 0);
        // Both screen positions use the current transform, so object movement needs the scroll delta separately.
        if (drag == DragKind.Objects) objectDragFollowTime += time;
        dragMoved = true;
        PointerMove(mouseX, mouseY, shift, ctrl);
        return true;
    }

    private bool NavigationDuringDrag => draftTrack == Guid.Empty && draftBanana == Guid.Empty
        && (DraggingRect || drag is DragKind.Objects or DragKind.SliderObject or DragKind.TimelineTail or DragKind.BananaStart or DragKind.BananaEnd
            || drag is DragKind.Anchor or DragKind.LegacyControl && SelectedTrack is { Nodes.Count: > 1 } track
                && (anchorSelection.Contains(track.Nodes[0].Id) || anchorSelection.Contains(track.Nodes[^1].Id)));

    private bool UsesAltWheelZoom(float x, float y)
    {
        if (BananaEditVisible) return BananaPreviewBounds.Contains(x, y);
        if (StreamDialogVisible) return StackPreviewBounds.Contains(x, y);
        if (!DockContentInputAvailable || AcknowledgementsVisible || updatesPage || FirstRunSetupVisible
            || MapTemplatesVisible || addDifficultyConfirmation || OsuLinkPickerVisible || panelMenuOpen
            || TimingWindowContains(x, y) || menu >= 0 || contextItems.Count > 0) return false;
        if (PatternGalleryPopupContains(x, y))
            return galleryLargePreviewBounds.Contains(x, y) && !galleryPreviewTagsBounds.Contains(x, y);
        if (HitsoundingPageVisible) return hitsoundingBounds.Contains(x, y);
        if (TimingPageVisible) return WaveformBounds.Contains(x, y);
        if (drag != DragKind.None && drag != DragKind.Marquee && !NavigationDuringDrag) return false;
        if (discussionQuoteViews.Count > 0 && DiscussionAnnotationsVisible)
            foreach (var quote in discussionQuoteViews)
                if (quote.Maximum > 0 && quote.Bounds.Contains(x, y)) return false;
        return !rightPanel.Contains(x, y) && !assistPalette.Contains(x, y) && !difficultyTabStrip.Contains(x, y)
            && (objectTimeline.Contains(x, y) || y >= canvas.Y + 38 && canvas.Contains(x, y));
    }

    private void WheelCore(float x, float y, float delta, bool ctrl, bool shift, bool alt)
    {
        if (syncModePrompt && SynchronizationVisible && !ErrorVisible) return;
        if (HandleVolumePopoverWheel(x, y, delta)) return;
        if (HitsoundingWheel(x, y, delta, ctrl, shift || shiftHeld, alt || altHeld)) return;
        if (BrowserToolbarContains(x, y)) return;
        if (DiscussionImageVisible) { DiscussionImageWheel(x, y, delta, ctrl); return; }
        if (PatternNameVisible || GalleryTagsVisible) return;
        if (PatternGalleryWheel(x, y, delta, ctrl, alt || altHeld)) return;
        if (!ErrorVisible && MapTemplatesVisible)
        {
            if (templateListBounds.Contains(x, y))
            {
                templatePage = Math.Clamp(templatePage - Math.Sign(delta), 0, Math.Max(0, (templateDraft.Count - 1) / 8));
                if (templatePointer) MoveMapTemplate(x, y);
            }
            return;
        }
        if (!ErrorVisible && addDifficultyConfirmation && !MapTemplatesVisible && newDifficultySourcesOpen)
        {
            if (newDifficultySourceList.Contains(x, y)) newDifficultySourceScroll = Math.Clamp(newDifficultySourceScroll
                - (int)(delta / 120), 0, Math.Max(0, NewDifficultySourceCount - 6));
            return;
        }
        if (CollaborationReportVisible)
        {
            if (CollaborationReportList.Contains(x, y)) collaborationReportScroll = Math.Clamp(collaborationReportScroll - delta / 120 * 58,
                0, Math.Max(0, collaborationExcluded.Count * 58 - CollaborationReportList.Height));
            return;
        }
        if (RotationVisible) return;
        if (pendingLanguage is not null) return;
        if (languageMenuOpen)
        {
            if (languageMenuBounds.Contains(x, y)) languageFirstRow = Math.Clamp(languageFirstRow - (int)(delta / 120),
                0, Math.Max(0, L.AvailableLanguages.Count - languageVisibleRows));
            return;
        }
        if (WheelDockTabs(x, y, delta)) return;
        if (WheelTestplayTab(x, y, delta)) return;
        if (DockContentInputAvailable && PanelVisible(DockPanel.Media) && mediaPanelBounds.Contains(x, y))
        { mediaPanelScroll = Math.Clamp(mediaPanelScroll - delta / 120 * 36, 0, Math.Max(0, mediaPanelContentHeight - mediaPanelBounds.Height)); return; }
        if (WheelBookmarkPanel(x, y, delta)) return;
        if (WheelDiscussions(x, y, delta)) return;
        if (MapsetVerifierVisible && DockContentInputAvailable && verifierBounds.Contains(x, y))
        {
            verifierScroll = Math.Clamp(verifierScroll - delta / 120 * 60, 0, Math.Max(0, verifierContentHeight - verifierBody.Height));
            return;
        }
        if (AimodDocked && DockContentInputAvailable && aimodPanelBounds.Contains(x, y))
        {
            if (aimodScrollTrack.Contains(x, y) || shiftHeld)
                aimodScrollX = Math.Clamp(aimodScrollX - delta / 120 * 48, 0, Math.Max(0, aimodColumns.Sum(col => aimodColumnWidths[col]) - aimodListBounds.Width));
            else if (aimodListBounds.Contains(x, y)) ScrollAimod(-delta / 120 * 60);
            return;
        }
        if (VersionHistoryVisible) { ScrollVersionHistory(x, y, delta, ctrl); return; }
        if (SynchronizationBlocksInput || SynchronizationWaitVisible)
        {
            return;
        }
        if (SynchronizationVisible) { ScrollSyncComparison(x, y, delta, ctrl); return; }
        if (librarySettingsOpen) { ScrollStorage(x, y, delta); return; }
        if (timingContextMenu && contextItems.Count > 0)
        { contextItems.Clear(); timingContextMenu = false; return; }
        if (TimingModal || TimingWindowContains(x, y))
        { if (TimingSetupVisible && timingListBounds.Contains(x, y)) timingScroll = Math.Max(0, timingScroll - (int)(delta / 120) * 3); return; }
        if (WheelDockHorizontal(x, y, delta, shift)) return;
        if (PatternSearchInput && patternSearchBounds.Contains(x, y))
        { patternScroll = Math.Clamp(patternScroll - delta / 120 * PatternRowHeight, 0, patternMaxScroll); return; }
        if (DockContentInputAvailable && CollaborationPanelVisible && collaborationBounds.Contains(x, y))
        { collaborationPanelScroll = Math.Clamp(collaborationPanelScroll - delta / 120 * 48, 0, Math.Max(0, collaborationContentHeight - collaborationBounds.Height)); return; }
        if (BeatmapDockEditing && beatmapBounds.Contains(x, y))
        { beatmapScroll = Math.Clamp(beatmapScroll - delta / 120 * 48, 0, Math.Max(0, BeatmapContentHeight - BeatmapViewportHeight)); return; }
        if (RandomDockEditing && randomBounds.Contains(x, y))
        { randomScroll = Math.Clamp(randomScroll - delta / 120 * 48, 0, Math.Max(0, RandomContentHeight - randomBounds.Height)); return; }
        if (DockContentInputAvailable && PanelVisible(DockPanel.SliderInspector) && inspectorBounds.Contains(x, y))
        { inspectorScroll = Math.Clamp(inspectorScroll - delta / 120 * 48, 0, Math.Max(0, inspectorContentHeight - (dockHorizontal.TryGetValue(DockPanel.SliderInspector, out var horizontal) ? horizontal.Viewport.Height : inspectorBounds.Height))); return; }
        if (SongDockEditing && songDockBounds.Contains(x, y))
        { songDockScroll = Math.Clamp(songDockScroll - delta / 120 * 48, 0, Math.Max(0, songDockContentHeight - songDockBounds.Height)); return; }
        if (DockContentInputAvailable && PanelVisible(DockPanel.Notes) && NotesBounds.Contains(x, y))
        { notesScroll = Math.Max(0, notesScroll - delta / 120 * 60); return; }
        if (DockContentInputAvailable && PanelVisible(DockPanel.PatternEditor) && patternDockBounds.Contains(x, y))
        {
            patternDockScroll = Math.Clamp(patternDockScroll - delta / 120 * 36, 0,
                Math.Max(0, PatternDockContentHeight - patternDockBounds.Height)); return;
        }
        if (BananaEditVisible)
        {
            if (BananaPreviewBounds.Contains(x, y))
            {
                if (alt || altHeld) ZoomBananaPreview(delta, y);
                else bananaEditScroll = Math.Clamp(bananaEditScroll + delta / 120 * 64 / BananaPreviewScale, 0, BananaPreviewScrollMaximum);
            }
            return;
        }
        if (StreamDialogVisible)
        {
            if (StackPreviewBounds.Contains(x, y))
            {
                if (alt || altHeld) ZoomConversionPreview(delta, y); else ScrollConversionPreview(delta);
            }
            return;
        }
        if (TimingPageVisible && WaveformBounds.Contains(x, y) && !SongSetupVisible && !LibraryVisible)
        {
            if ((alt || altHeld) && !ctrl && !shift && !shiftHeld)
            {
                waveformSpanMs = Math.Clamp(waveformSpanMs / Math.Pow(1.25, delta / 120), 100, Math.Max(10000, TimelineDurationMs * 2));
                LibrarySettings.WaveformSpanMs = waveformSpanMs;
                RequestViewPreference?.Invoke();
            }
            else if (ctrl && !alt && !altHeld && !shift && !shiftHeld)
            { if (IsLazerEditing) AdjustLazerSnapWheel(delta); else AdjustSnapWheel(delta); }
            else if (!alt && !altHeld && !ctrl)
            { if (IsLazerEditing) HandleLazerWheel(x, y, delta, false, shift || shiftHeld, false, false, true, false); else SeekByWheel(-delta / 120 * (shift ? 4 : 1), 0); }
            return;
        }
        shift |= shiftHeld;
        alt |= altHeld;
        if (HitsoundCopierVisible) return;
        if (SongSetupVisible) return;
        if (DistanceSnapDialogVisible)
        {
            return;
        }
        if (updatesPage) return;
        if (IsTestplaying) return;
        if (TimeJumpVisible || MergeDialogVisible || VolumeDialogVisible || DistanceSnapDialogVisible) return;
        if (languageMenuOpen) return;
        if (DiscardConfirmationVisible) return;
        if (SliderDialogVisible) return;
        if (librarySettingsOpen || ExportVisible) return;
        if (LibraryVisible)
        {
            if (collectionDialogOpen) { collectionDialogScroll = Math.Max(0, collectionDialogScroll - delta / 120 * 68); return; }
            if (collectionsBounds.Contains(x, y)) { collectionsScroll = Math.Max(0, collectionsScroll - delta / 120 * 72); return; }
            if (languageMenuOpen || contextItems.Count > 0 || librarySettingsOpen || libraryTransition is not null) return;
            if (x >= width - 330) libraryDiffScroll = Math.Max(0, libraryDiffScroll - (int)(delta / 120));
            else libraryScroll = Math.Clamp(libraryScroll - delta / 120 * 3, 0, LibraryMaxScroll);
            RememberLibraryPosition(); return;
        }
        if (drag == DragKind.Marquee)
        {
            if (IsLazerEditing && HandleLazerWheel(x, y, delta, ctrl, shift, alt, objectTimeline.Contains(x, y), canvas.Contains(x, y), false))
            { MoveBox(x, y); return; }
            if (!ctrl && !alt && (canvas.Contains(x, y) || objectTimeline.Contains(x, y)))
            {
                mouseX = x; mouseY = y;
                SeekByWheel(-delta / 120 * (canvas.Contains(x, y) && LibrarySettings.ReverseCanvasScroll ? -1 : 1), boxTimeline ? 1 : 0);
                MoveBox(x, y);
            }
            if (!alt || ctrl || shift) return;
        }
        if (drag != DragKind.None && drag != DragKind.Marquee && !NavigationDuringDrag) return;
        if (contextItems.Count > 0) { if (!ScrollHitsoundingSets(x, y, delta) && !ScrollContextSubmenu(x, y, delta)) contextItems.Clear(); return; }
        if (assistPalette.Contains(x, y)) { assistScroll = Math.Clamp(assistScroll - delta / 120 * 64, 0, assistScrollLimit); return; }
        if (difficultyTabStrip.Contains(x, y))
        {
            tabRemainder = 0;
            firstDifficultyTab = Math.Clamp(firstDifficultyTab + (delta < 0 ? 1 : delta > 0 ? -1 : 0), 0,
                Math.Max(0, difficulties.Count - visibleDifficultyTabs));
            return;
        }
        if (DifficultyCurveGraphBounds.Contains(x, y))
        {
            if (!ctrl && !alt)
            {
                if (IsLazerEditing) HandleLazerWheel(x, y, delta, false, shift, false, false, true, false);
                else SeekByWheel(-delta / 120 * (shift ? 4 : 1) * (LibrarySettings.ReverseCanvasScroll ? -1 : 1), 0);
                ClampView();
            }
            return;
        }
        if (rightPanel.Contains(x, y))
        {
            return;
        }
        bool onTimeline = objectTimeline.Contains(x, y);
        bool onCanvas = canvas.Contains(x, y);
        bool onOverview = overview.Contains(x, y);
        if (IsOsuCanvas && onCanvas && !onTimeline && alt && !ctrl && !shift)
        { ZoomOsuCanvasAt(x, y, Math.Pow(1.16, delta / 120)); return; }
        if (IsLazerEditing && HandleLazerWheel(x, y, delta, ctrl, shift, alt, onTimeline, onCanvas, onOverview)) return;
        if ((onTimeline || onCanvas) && ctrl && alt && !shift)
        {
            if (drag != DragKind.None) return;
            toolWheelRemainder += delta;
            int steps = (int)Math.Truncate(toolWheelRemainder / 120);
            toolWheelRemainder -= steps * 120;
            if (steps != 0) ChangeTool((Tool)(((int)tool + ((-steps % 4) + 4) % 4) % 4));
            return;
        }
        if ((onTimeline || onCanvas || onOverview) && ctrl && !alt && !shift)
        {
            AdjustSnapWheel(delta);
            return;
        }
        if (objectTimeline.Contains(x, y))
        {
            if (alt && !ctrl && !shift) ZoomObjectTimeline(Math.Pow(1.25, delta / 120));
            else if (!ctrl && !alt) SeekByWheel(-delta / 120 * (shift ? 4 : 1), 1);
            return;
        }
        if (onOverview)
        {
            if (!AudioLoading && !ctrl && !alt) SeekByWheel(-delta / 120 * (shift ? 4 : 1), 2);
            return;
        }
        if (onCanvas && !ctrl && !(alt && shift)) NavigateCanvas(y, delta, shift, alt);
    }

    private void NavigateCanvas(float y, float delta, bool shift, bool alt)
    {
        if (!AudioPlaying) pinPlayhead = false;
        if (alt)
        {
            ZoomCanvasAt(y, Math.Pow(1.16, delta / 120));
            StatusMessage = L.Get("editor.status.canvasZoom", canvasZoom * 100);
        }
        else SeekByWheel(-delta / 120 * (shift ? 4 : 1) * (LibrarySettings.ReverseCanvasScroll ? -1 : 1), 0);
        ClampView();
    }

    private double wheelRemainder, wheelPlayhead = double.NaN;
    private int wheelDivisor, wheelSurface = -1;

    private void AdjustSnapWheel(float delta)
    {
        snapWheelRemainder += delta;
        int steps = (int)Math.Truncate(snapWheelRemainder / 120);
        snapWheelRemainder -= steps * 120;
        if (steps == 0) return;
        ForgetTemporarySnap();
        for (int i = 0; i < Math.Abs(steps); i++)
        {
            int next = steps > 0 ? divisor * 2 : divisor % 2 == 0 ? divisor / 2 : divisor;
            if (!SnapDivisors.Contains(next) || next == divisor) break;
            divisor = next;
        }
        if (TimingPageVisible) ResetHitsounds();
    }

    private void SeekByWheel(double delta, int surface)
    {
        int stepDivisor = AudioPlaying ? 1 : divisor;
        if (double.IsNaN(wheelPlayhead) || (!AudioPlaying && wheelPlayhead != playhead)
            || wheelDivisor != stepDivisor || wheelSurface != surface) wheelRemainder = 0;
        double ticks = delta + wheelRemainder;
        double steps = Math.Truncate(ticks);
        wheelRemainder = ticks - steps;
        wheelPlayhead = playhead; wheelDivisor = stepDivisor; wheelSurface = surface;
        if (steps == 0) return;
        if (ScrollDiscussionPreroll(steps, surface)) return;
        double target = StepAlongBeatGrid(playhead, steps, stepDivisor);
        if (target == 0 || target == TimelineDurationMs) wheelRemainder = 0;
        double nextView = viewStart + target - playhead;
        if (drag == DragKind.Marquee || DraggingRect) ScrollBoxTo(target);
        else SeekTo(target);
        wheelPlayhead = playhead; wheelDivisor = stepDivisor; wheelSurface = surface;
        if (surface == 0 && drag != DragKind.Marquee && !DraggingRect) { viewStart = nextView; pinPlayhead = false; }
    }

    private double StepAlongBeatGrid(double target, double steps, int stepDivisor)
    {
        var timing = new TimingMap.Lookup(Document);
        var boundaries = Document.TimingPoints.Where(t => t.Uninherited).Select(t => t.TimeMs).Distinct().Order().ToArray();
        int direction = Math.Sign(steps);
        for (double i = 0; i < Math.Abs(steps); i++)
        {
            var state = timing.At(direction < 0 ? Math.BitDecrement(target) : target);
            double step = state.BeatLengthMs / stepDivisor;
            double index = (target - state.OffsetMs) / step;
            double nearest = Math.Round(index);
            if (Math.Abs(state.OffsetMs + nearest * step - target) < 1e-7) index = nearest;
            double next = state.OffsetMs + (direction > 0 ? Math.Floor(index) + 1 : Math.Ceiling(index) - 1) * step;
            // Red timing boundaries are grid lines even when the preceding beat is incomplete.
            next = direction > 0
                ? Math.Min(next, boundaries.FirstOrDefault(t => t > target + 1e-7, double.PositiveInfinity))
                : Math.Max(next, boundaries.LastOrDefault(t => t < target - 1e-7, double.NegativeInfinity));
            target = Math.Clamp(next, 0, TimelineDurationMs);
            if (target == 0 || target == TimelineDurationMs) break;
        }
        return target;
    }

    private void KeyDownCore(int virtualKey, bool ctrl, bool shift)
    {
        if (DifficultyRowsInput && virtualKey == 27)
        {
            if (tabPointer) FinishTabPointer(cancel: true);
            else if (contextItems.Count > 0) contextItems.Clear();
            else ToggleDifficultyRows();
            return;
        }
        if (syncModePrompt && SynchronizationVisible && !ErrorVisible)
        { if (virtualKey == 27) CancelSynchronization(); return; }
        if (HitsoundingLibraryKey(virtualKey, ctrl, shift)) return;
        if (HitsoundingTimingFocused)
        {
            if (virtualKey is 27 or 13 or 9) EndHitsoundingTimingInput(cancel: virtualKey == 27);
            else if (ctrl && !shift && !altHeld && virtualKey is 'Z' or 'S')
            {
                long revision = history.ContentRevision;
                EndHitsoundingTimingInput();
                if (virtualKey == 'S') RequestSave?.Invoke();
                else if (history.ContentRevision != revision) Undo();
            }
            else if (InputKey(textEditor.Field, ref editBuffer, virtualKey, ctrl, shift, 30, RequestPasteField))
                UpdateHitsoundingTimingInput();
            return;
        }
        if (HitsoundingSearchFocused)
        {
            if (virtualKey is 27 or 13) textEditor.Field = "";
            else if (InputKey("hitsounding:search", ref hitsoundingQuery, virtualKey, ctrl, shift, 256, RequestPasteField)) FilterHitsoundingLibrary();
            return;
        }
        if (DiscussionImageVisible && !ErrorVisible && !DiscardConfirmationVisible) { if (virtualKey == 27) CloseDiscussionImage(); return; }
        if (!ErrorVisible && !DiscardConfirmationVisible && DiscussionTextKey(virtualKey, ctrl)) return;
        if (PatternNameVisible && !ErrorVisible) { PatternNameKey(virtualKey, ctrl, shift); return; }
        if (GalleryTagsVisible && !ErrorVisible) { GalleryTagsKey(virtualKey, ctrl, shift); return; }
        if (PatternEditingKeyDown(virtualKey, ctrl)) return;
        if (PatternGalleryKeyDown(virtualKey, ctrl, shift)) return;
        if (CollaborationReportVisible && !ErrorVisible && !DiscardConfirmationVisible)
        {
            if (virtualKey == 27) CloseCollaborationReport();
            return;
        }
        if (OsuLinkPickerVisible && !ErrorVisible)
        {
            OsuLinkPickerKey(virtualKey);
            return;
        }
        if (dockPressed is not null)
        {
            if (virtualKey == 27) { dockPressed = null; dockDragging = false; }
            return;
        }
        if (tabPointer)
        {
            if (virtualKey == 27) FinishTabPointer(cancel: true);
            return;
        }
        if (AcknowledgementsVisible) { AcknowledgementsKey(virtualKey, ctrl, shift); return; }
        if (ScreenshotKeyDown(virtualKey, ctrl, shift)) return;
        if (AudioDiagnosticMarkerKeyDown(virtualKey, ctrl, shift)) return;
        if (FullscreenKeyDown(virtualKey, ctrl, shift)) return;
        if (VersionHistoryVisible) { VersionHistoryKey(virtualKey); return; }
        if (virtualKey == 27 && mediaOpening && LibraryOpening && !ContentConfirmationVisible
            && !ErrorVisible && libraryOpenTask is null)
        { ShowLibrary(); return; }
        if (SynchronizationBlocksInput || SynchronizationWaitVisible)
        {
            return;
        }
        if (DistanceKeyDown(virtualKey, ctrl, shift)) return;
        if (HitsoundCopierVisible && !ErrorVisible && !DiscardConfirmationVisible) { HitsoundCopierKey(virtualKey, ctrl, shift); return; }
        placementCtrl = ctrl;
        sliderHoldId = Guid.Empty; noteHoldTarget = null;
        if (virtualKey == 27 && testplayEscapeConsumed) return;
        if (IsTestplaying)
        {
            if (AdjustVolumeShortcut(virtualKey, altHeld && !ctrl && !shift)) return;
            if (ctrl && !altHeld && virtualKey is 107 or 109 or 187 or 189)
            {
                testplayApproachRates[difficulties[activeDifficulty].Id] = Math.Clamp(Math.Round(TestplayApproachRate
                    + (virtualKey is 107 or 187 ? .1 : -.1), 10), 0, 10);
                return;
            }
            if (virtualKey == 27) { testplayEscapeConsumed = true; ToggleTestplayPause(); }
            else if (virtualKey == 112) StopTestplay();
            else if (virtualKey == 113) { AdvanceTestplay(); StopTestplay(atCurrentPosition: true); }
            else if (ctrl && virtualKey == 80)
            {
                if (!testplayPauseHeld) { testplayPauseHeld = true; ToggleTestplayPause(quick: true); }
            }
            else if (ctrl && !shift && !altHeld && virtualKey == 82)
            {
                if (!testplayRetryHeld) { testplayRetryHeld = true; RestartTestplay(); }
            }
            else if (virtualKey == 192 && !ctrl && !altHeld)
            {
                if (!testplayQuickRetryHeld)
                {
                    testplayQuickRetryHeld = true;
                    testplayQuickRetryAt = TestplayRealtime + TestplayQuickRetryHoldMs;
                    if (!TestplayPauseMenuVisible) SetTestplayPauseLoop(true);
                }
            }
            else if (ctrl && !altHeld && virtualKey is 38 or 40)
            {
                if (TestplayAutoplay) AdjustPlaybackSpeed(virtualKey == 38 ? 1 : -1, shift);
                else
                {
                    testplayAutoNotice = L.Get("testplay.speedRequiresAutoplay");
                    testplayAutoNoticeAt = TestplayRealtime;
                }
                AdvanceTestplay();
            }
            else if (TestplayMenuKey(virtualKey)) return;
            else if (virtualKey is 38 or 40 && !ctrl && !shift && !altHeld
                && !testplay!.UsesKey(virtualKey)
                && AdjustVolumeShortcut(virtualKey, true)) return;
            else if (virtualKey == 32 && !ctrl && !shift && !altHeld && TestplaySkipVisible) SkipTestplayIntro();
            else if (ctrl && virtualKey == 66)
            {
                if (!testplayBookmarkHeld)
                {
                    testplayBookmarkHeld = true;
                    AdvanceTestplay();
                    if (IsTestplaying)
                    {
                        int time = (int)Math.Clamp(Math.Round(playhead), 0, int.MaxValue);
                        Edit(L.Get("timeline.bookmark"), () =>
                        {
                            if (shift) OsuTimeline.RemoveNearestBookmark(Document, time);
                            else OsuTimeline.AddBookmark(Document, time);
                        });
                    }
                }
            }
            else if (virtualKey == 114)
            {
                bool showSpeedNotice = !testplaySpeedHeld && !TestplayAutoplay;
                if (!testplaySpeedHeld)
                {
                    testplaySpeedHeld = true;
                    if (TestplayAutoplay) SetPlaybackSpeed(PlaybackSpeed == 1 ? 1.5 : 1);
                }
                AdvanceTestplay();
                if (showSpeedNotice && IsTestplaying)
                {
                    testplayAutoNotice = L.Get("testplay.speedRequiresAutoplay");
                    testplayAutoNoticeAt = TestplayRealtime;
                }
            }
            else if (virtualKey == 9)
            {
                if (!testplayTabHeld) { testplayTabHeld = true; testplay!.ToggleAutoplay(); }
                AdvanceTestplay();
            }
            else
            {
                if (testplayDriver is null && !testplay!.HasChordBindings) testplay.SetKey(virtualKey, true);
                AdvanceTestplay();
            }
            return;
        }
        if (CapturingTestplayKey && librarySettingsOpen && !ErrorVisible && !DiscardConfirmationVisible)
        { CaptureTestplayKey(virtualKey); return; }
        ResetTextCaret();
        if (ErrorVisible)
        {
            if (RecoveryActive && ctrl && virtualKey == 'S') SaveRecovery();
            else if (RecoveryActive && virtualKey == 13) RetryRender();
            else if (!RecoveryActive && virtualKey is (27 or 13)) DismissError();
            return;
        }
        if (DiscardConfirmationVisible)
        {
            if (MapTemplatesVisible) { MapTemplatesKey(virtualKey, ctrl, shift); return; }
            if (addDifficultyConfirmation) { NewDifficultyKey(virtualKey, ctrl, shift); return; }
            if (virtualKey is 27 or 13) AnswerDiscard(virtualKey == 13 ? previousSaveConfirmation ? 7 : pendingLanguage is not null ? 6 : 2 : 2);
            return;
        }
        if (updatesPage) { if (virtualKey == 27) updatesPage = false; return; }
        if (SongSetupVisible) { SongSetupKey(virtualKey, ctrl, shift); return; }
        if (DistanceSnapDialogVisible) { DistanceSnapKey(virtualKey, ctrl, shift); return; }
        if (VolumeDialogVisible) { if (virtualKey == 27) CloseVolumeDialog(); return; }
        if (CollaborationFocused)
        { CollaborationKey(virtualKey, ctrl, shift); return; }
        if (AimodKey(virtualKey, ctrl, shift)) return;
        if (BananaEditVisible) { BananaEditKey(virtualKey, ctrl, shift); return; }
        if (StreamDialogVisible) { StreamKey(virtualKey, ctrl, shift); return; }
        if (PatternDockKey(virtualKey, ctrl, shift)) return;
        if (MediaOffsetFocused && !(ctrl && virtualKey == 'S'))
        { MediaOffsetKey(virtualKey, ctrl, shift); return; }
        if (BookmarkPanelFocused && !(ctrl && virtualKey == 'S'))
        { BookmarkKey(virtualKey, ctrl, shift); return; }
        if (BookmarkPanelAvailable && bookmarkColourTime is not null && virtualKey == 27)
        { bookmarkColourTime = null; bookmarkError = ""; return; }
        if (BeatmapSeedFocused && !(ctrl && virtualKey == 'S'))
        {
            if (virtualKey is 27 or 13) { beatmapSeedFocused = false; return; }
            InputKey(BeatmapSeedInput, ref beatmapSeed, virtualKey, ctrl, shift, 16, RequestPasteField);
            UpdateBeatmapSeed(); return;
        }
        if (RandomDockFocused && !(ctrl && virtualKey == 'S'))
        {
            if (virtualKey == 27) { randomField = -1; return; }
            if (virtualKey == 13) { CommitRandomDock(); return; }
            InputKey("random:" + randomField, ref randomNumbers[randomField], virtualKey, ctrl, shift, 16, RequestPasteField); return;
        }
        if (SongDockFocused && !(ctrl && virtualKey == 'S'))
        {
            if (virtualKey is 13 or 27) { songField = ""; return; }
            SongSetupKey(virtualKey, ctrl, shift); return;
        }
        if (NotesKey(virtualKey, ctrl, shift)) return;
        if (MergeDialogVisible)
        {
            if (virtualKey == 27) MergeDialogVisible = false;
            else if (virtualKey == 13) ApplyMerge();
            else if (virtualKey is 37 or 38 && mergeAllowsLinear) mergeCurved = false;
            else if (virtualKey is 39 or 40) mergeCurved = true;
            return;
        }
        if (TimeJumpVisible) { TimeJumpKey(virtualKey, ctrl, shift); return; }
        if (RotationVisible) { RotationKey(virtualKey, ctrl, shift); return; }
        if (SliderDialogVisible)
        {
            if (VerifierFixPromptVisible)
            {
                if (virtualKey == 27) CancelVerifierFixPrompt();
                else if (virtualKey == 13) AnswerVerifierFix(true);
                return;
            }
            if (TimingAlignmentPromptVisible)
            {
                if (virtualKey is 13 or 27) AnswerTimingAlignment(virtualKey == 13);
                return;
            }
            if (virtualKey == 27)
            { if (SliderImportPromptVisible) AnswerSliderImport(false); else if (SliderConversionBusy) CancelSliderConversion(); else sliderBatchErrors = []; }
            return;
        }
        if (ExportVisible) { ExportKey(virtualKey, ctrl, shift); return; }
        if (languageMenuOpen)
        {
            if (!ctrl && !shift && !altHeld)
            {
                if (virtualKey == 27) languageMenuOpen = false;
                else if (virtualKey is 38 or 40)
                {
                    languageSelection = (languageSelection + (virtualKey == 38 ? L.AvailableLanguages.Count - 1 : 1)) % L.AvailableLanguages.Count;
                    KeepLanguageSelectionVisible();
                }
                else if (virtualKey == 13) SelectLanguage(L.AvailableLanguages[languageSelection]);
            }
            return;
        }
        if (LibraryVisible && !librarySettingsOpen && !resourcePage && libraryField < 0 && UiScaleKey(virtualKey, ctrl)) return;
        if (librarySettingsOpen || LibraryVisible) { LibraryKey(virtualKey, ctrl, shift); return; }
        if (!MultiviewVisible && editField < 0 && OsuToggleKey(virtualKey, ctrl, shift)) return;
        if (AdjustVolumeShortcut(virtualKey, altHeld && !ctrl && !shift && !(IsLazerEditing && virtualKey is 37 or 39))) return;
        if (virtualKey == 27 && VolumePopoverVisible) { CloseVolumePopover(); return; }
        if (TimingKey(virtualKey, ctrl, shift)) return;
        if (virtualKey == 117 && !ctrl && !shift && !altHeld) { OpenTimingSetup(); return; }
        if (virtualKey == 114 && !ctrl && !shift && !altHeld) { ShowTimingPage(true); return; }
        if (virtualKey == 115 && !ctrl && !shift && !altHeld && drag == DragKind.None)
        { if (IsLazerEditing && TimingPageVisible) ShowTimingPage(false); ShowSongDock(); return; }
        if (virtualKey == 116 && !ctrl && !shift && !altHeld) { StartTestplay(); return; }
        if (ctrl && !shift && !altHeld && virtualKey == 83 && drag == DragKind.None)
        {
            if (PatternEditingActive) SavePatternEditing(); else RequestSave?.Invoke();
            return;
        }
        if (ctrl && altHeld && !shift && virtualKey == 69 && drag == DragKind.None)
        { RequestExport?.Invoke(); return; }
        if (ctrl && !shift && !altHeld && virtualKey == 70 && CanEditBananas)
        { OpenBananaEdit(); return; }
        if (ctrl && shift && !altHeld && virtualKey is 70 or 77)
        {
            if (!dragMoved && draftTrack == Guid.Empty && draftBanana == Guid.Empty
                && drag is DragKind.Objects or DragKind.SliderObject or DragKind.Anchor or DragKind.HandleIn or DragKind.HandleOut or DragKind.LegacyControl)
            { CommitContentHistory(); drag = DragKind.None; sliderHoldConsumed = false; }
            if (editField >= 0 && !CommitField()) return;
            if (virtualKey == 77) ShowMergeInspector();
            else ShowPatternDock();
            return;
        }
        if (editField >= 0)
        {
            if (virtualKey == 27) { editField = -1; fieldError = ""; return; }
            if (ctrl && virtualKey == 65) { SelectInput("numeric:" + editField, editBuffer); return; }
            if (virtualKey is 13 or 9)
            {
                int current = editField;
                if (CommitField() && virtualKey == 9 && fields.Count > 0)
                    FocusField((current + (shift ? fields.Count - 1 : 1)) % fields.Count);
                return;
            }
            InputKey("numeric:" + editField, ref editBuffer, virtualKey, ctrl, shift, 30, RequestPasteField);
            replaceText = false;
            return;
        }
        if (HitsoundingPageVisible && DockContentInputAvailable && !IsEditingText)
        {
            if (virtualKey == 27)
            {
                if (hitsoundingPanning || timingHelperScrolling || hitsoundingNoteGesture != HitsoundingNoteGesture.None || timingHelperVolumeDrag is not null || hitsoundingTimingDrag is not null || hitsoundingTimingBox || hitsoundingHeadDrag || hitsoundingPainting || hitsoundingMarquee || hitsoundingMoveSource is not null || hitsoundingStoryboardMove is not null || hitsoundingDragFile is not null || hitsoundingSplitDrag is not null) CancelInteraction();
                else if (panelMenuOpen || menu >= 0 || contextItems.Count > 0) { panelMenuOpen = false; menu = -1; contextItems.Clear(); }
                else ShowLibrary();
            }
            else if (HitsoundingNavigationKey(virtualKey, ctrl, shift)) { }
            else if (HitsoundingTimingClipboardKey(virtualKey, ctrl, shift)) { }
            else if (HitsoundingNotesKey(virtualKey, ctrl, shift)) { }
            else if (!ctrl && !altHeld && !shift && virtualKey is 49 or 50) SetHitsoundingTool(virtualKey == 50);
            else if (!ctrl && !altHeld && !shift && virtualKey == 53) AddHitsoundingInheritedPoint(playhead);
            else if (!ctrl && !altHeld && !shift && virtualKey == 'F') ToggleHitsoundingSoundNoteHighlights();
            else if (!ctrl && !altHeld && !shift && virtualKey is 65 or 83 or 68) SetHitsoundingBrush(virtualKey == 65 ? 2 : virtualKey == 83 ? 1 : 3);
            else if (!altHeld && ctrl != shift && virtualKey is 81 or 87 or 69 or 82)
                SetSampleBank(ctrl, virtualKey switch { 81 => 0, 87 => 1, 69 => 2, _ => 3 });
            else if (ctrl && virtualKey == 90) { if (shift) Redo(); else Undo(); }
            else if (ctrl && virtualKey == 89) Redo();
            else if (ctrl && virtualKey == 9) SwitchDifficulty(AdjacentDifficulty(shift));
            else if (ctrl && virtualKey == 88) { CopyHitsoundingSelection(); DeleteHitsoundingSelection(); }
            else if (ctrl && virtualKey == 67) CopyHitsoundingSelection();
            else if (ctrl && virtualKey == 86) PasteHitsoundingSelection();
            else if (!ctrl && virtualKey == 46 && hitsoundingTimingSelection.Count > 0) DeleteHitsoundingTimingSelection();
            else if (!ctrl && virtualKey == 46) DeleteHitsoundingSelection();
            else if (!ctrl && !altHeld && virtualKey == 81) CycleHitsoundingSampleSet();
            else if (!ctrl && !shift && !altHeld && virtualKey is 87 or 69 or 82) ToggleHitsoundingAddition(virtualKey == 87 ? 2 : virtualKey == 69 ? 4 : 8);
            return;
        }
        if (UiScaleKey(virtualKey, ctrl)) return;
        if (ctrl && !altHeld && !TimingPageVisible && drag == DragKind.None)
        {
            if (shift && virtualKey == 'R') { OpenRotation(); return; }
            if (!shift && virtualKey is 188 or 190)
            { RotateSelection((virtualKey == 188 ? -1 : 1) * (IsOsuCanvas ? 90 : 5), true); return; }
        }
        if (OsuEditingKey(virtualKey, ctrl, shift)) return;
        if (virtualKey == 27)
        {
            if (VolumePopoverVisible) { CloseVolumePopover(); return; }
            if (contextItems.Count > 0) { contextItems.Clear(); return; }
            if (drag != DragKind.None || draftTrack != Guid.Empty || draftBanana != Guid.Empty) CancelInteraction();
            else if (menu >= 0) menu = -1;
            else if (SelectedCutGrid() is { } grid) SelectDtbGroup(grid.Group);
            else ShowLibrary();
            return;
        }
        if (ctrl && shift && !altHeld && virtualKey == 65) { ShowAimod(); return; }
        if (!TimingPageVisible && !ctrl && !shift && !altHeld && virtualKey is 189 or 187)
        {
            if (drag == DragKind.None && menu < 0 && contextItems.Count == 0)
                AdjustCanvasScrollSpeed(virtualKey == 187);
            return;
        }
        if (!altHeld && ctrl != shift && virtualKey is 81 or 87 or 69 or 82)
        {
            if (drag == DragKind.None && !TimingPageVisible)
                SetSampleBank(ctrl, virtualKey switch { 81 => 0, 87 => 1, 69 => 2, _ => 3 });
            return;
        }
        if (IsLazerEditing && HandleLazerKey(virtualKey, ctrl, shift)) return;
        if (virtualKey == 70 && shift && !ctrl && !altHeld)
        {
            if (drag == DragKind.None && draftTrack == Guid.Empty && draftBanana == Guid.Empty && menu < 0)
                OpenSliderActionsAtPointer();
            return;
        }
        if (ctrl && !altHeld)
        {
            if (drag != DragKind.None) return;
            contextItems.Clear();
            if (virtualKey == 66)
            {
                int time = (int)Math.Clamp(Math.Round(playhead), 0, int.MaxValue);
                Edit(L.Get("timeline.bookmark"), () =>
                {
                    if (shift) OsuTimeline.RemoveNearestBookmark(Document, time);
                    else OsuTimeline.AddBookmark(Document, time);
                });
                return;
            }
            if (virtualKey is 37 or 39)
            {
                if (ClipboardSelectedParentIds().Count > 0)
                    NudgeSelection(0, (virtualKey == 37 ? -1 : 1) * (shift ? gridSize : 1));
                else if (!shift) SeekBookmark(virtualKey == 39);
                return;
            }
            if (ClipboardInteractionReady && HandleLegacyShortcut(virtualKey, shift)) return;
            if (virtualKey == 90) { if (shift) Redo(); else Undo(); }
            else if (virtualKey == 89) Redo();
            else if (virtualKey == 9) SwitchDifficulty(AdjacentDifficulty(shift));
            else if (virtualKey == 79) { if (shift) RequestOpen?.Invoke(); else OpenDifficultyChooser(); }
            else if (virtualKey == 83 && !shift) RequestSave?.Invoke();
            else if (virtualKey == 67 && !shift) CopySelection();
            else if (virtualKey == 88 && !shift) CutSelection();
            else if (virtualKey == 86 && !shift) RequestClipboardPaste();
            else if (draftTrack != Guid.Empty || draftBanana != Guid.Empty) return;
            else if (virtualKey == 71 && !shift) ReverseSelection();
            else if (virtualKey == 76 && !shift) RequestPreviousSave();
            else if (virtualKey == 73 && !shift) DeleteCurrentTiming();
            else if (virtualKey == 73 && shift && EditingPlot.Contains(mouseX, mouseY) && HitSliderLocation(mouseX, mouseY) is { } location) InsertControlPoint(location);
            else if (virtualKey == 80) AddTimingPoint(shift);
            else if (virtualKey == 74 && !shift && EditingPlot.Contains(mouseX, mouseY) && SelectedTrack is { } extend) ExtendSlider(extend.Id, MapAt(mouseX, mouseY, true, clampX: false));
            return;
        }
        if (ctrl || altHeld) return;
        if ((drag == DragKind.Marquee || NavigationDuringDrag) && !shift && virtualKey is 32 or 67)
        { TogglePlayback(); return; }
        if ((drag == DragKind.Marquee || NavigationDuringDrag) && !shift && virtualKey is 90 or 86)
        { HandleLegacyKey(virtualKey, false); return; }
        if (drag != DragKind.None) return;
        contextItems.Clear();
        if (draftTrack != Guid.Empty && !shift && virtualKey is >= 49 and <= 52)
        {
            ChangeTool(virtualKey switch { 49 => Tool.Select, 50 => Tool.Fruit, 51 => Tool.Slider, _ => Tool.Banana });
            return;
        }
        if ((draftTrack == Guid.Empty && draftBanana == Guid.Empty ||
             draftTrack != Guid.Empty && shift && virtualKey is >= 49 and <= 57)
            && HandleLegacyKey(virtualKey, shift)) return;
        if (shift) return;
        switch (virtualKey)
        {
            case 71: gridSize = gridSize == 32 ? 4 : gridSize * 2; break;
            case 84: gridSnap = !gridSnap; break;
            case 81: ToggleCombo(); break;
            case 87: ToggleSound(2); break;
            case 69: ToggleSound(4); break;
            case 82: ToggleSound(8); break;
            case 89: distanceSnap = !distanceSnap; break;
            case 76: ToggleNotesLock(); break;
            case 13: FinishCurve(); break;
            case 46: DeleteSelection(); break;
            case 70: ChangeTool(Tool.Fruit); break;
            case 66: ChangeTool(Tool.Slider); break;
            case 78: ChangeTool(Tool.Banana); break;
            case 32: TogglePlayback(); break;
            case 36: viewStart = 0; SeekTo(0); break;
        }
    }

    private void TextInputCore(char value)
    {
        if (syncModePrompt && SynchronizationVisible && !ErrorVisible) return;
        if (HitsoundingNameFocused) { HitsoundingNameText(value.ToString()); return; }
        if (HitsoundingTimingFocused)
        {
            if (!char.IsControl(value)) InsertHitsoundingTimingText(value.ToString());
            return;
        }
        if (HitsoundingSearchFocused) { HitsoundingSearchText(value.ToString()); return; }
        if (PatternNameVisible && !ErrorVisible) { PatternNameText(value.ToString()); return; }
        if (GalleryTagsVisible) { GalleryTagsText(value.ToString()); return; }
        if (GallerySearchFocused) { GallerySearchText(value.ToString()); return; }
        if (AcknowledgementsVisible) return;
        if (MapTemplatesVisible && !ErrorVisible) { MapTemplatesText(value.ToString()); return; }
        if (addDifficultyConfirmation && !ErrorVisible) { NewDifficultyText(value.ToString()); return; }
        if (CollaborationFocused)
        {
            if (!CollaborationBusy && collaborationField.Length > 0 && !char.IsControl(value))
                collaborationText = InsertInput(collaborationField, collaborationText, value.ToString(), 128);
            return;
        }
        if (RotationVisible) { if (!char.IsControl(value)) RotationText(value.ToString()); return; }
        if (HitsoundCopierVisible) { if (!ErrorVisible && !DiscardConfirmationVisible && !char.IsControl(value)) PasteHitsoundName(value.ToString()); return; }

        if (SynchronizationBlocksInput || SynchronizationWaitVisible)
        {
            return;
        }
        if (TimingModal || (TimingSetupVisible && timingSetupFocused || TimingPageVisible) && timingField.Length > 0)
        { if (!char.IsControl(value)) PasteTimingText(value.ToString(), TimingInputSession); return; }
        if (SongSetupVisible) { if (!char.IsControl(value)) PasteSongSetupText(value.ToString(), SongSetupInputSession); return; }
        if (DistanceSnapDialogVisible)
        {
            if (dsBaseFocused && (char.IsAsciiDigit(value) || value == '.'))
                SetDistanceBaseText(InsertInput("ds:base", dsBaseText, value.ToString(), 16));
            return;
        }
        if (NotesFocused && !char.IsControl(value)) { InsertNotes(value.ToString()); return; }
        if (MediaOffsetFocused && !char.IsControl(value)) { MediaOffsetText(value.ToString()); return; }
        if (BookmarkPanelFocused && !char.IsControl(value)) { BookmarkText(value.ToString()); return; }
        if (BeatmapSeedFocused && !char.IsControl(value)) { BeatmapSeedText(value.ToString()); return; }
        if (RandomDockFocused && !char.IsControl(value)) { RandomDockText(value.ToString()); return; }
        if (SongDockFocused && !char.IsControl(value)) { PasteSongSetupText(value.ToString(), SongSetupInputSession); return; }
        if (PatternDockEditing && patternDockKind == 2 && bananaEditField >= 0) { BananaEditText(value.ToString()); return; }
        if (PatternDockEditing && patternDockKind == 1 && stackNumericField >= 0) { StackNumericText(value.ToString()); return; }
        if (BananaEditVisible) { BananaEditText(value.ToString()); return; }
        if (StreamDialogVisible && stackMode) { StackNumericText(value.ToString()); return; }
        if (DistanceEditing) { DistanceTextInput(value); return; }
        if (updatesPage) return;
        if (BananaEditVisible || StreamDialogVisible || MergeDialogVisible || VolumeDialogVisible || DistanceSnapDialogVisible) return;
        if (IsTestplaying || CapturingTestplayKey || CapturingShortcut || shortcutResetMode) return;
        if (languageMenuOpen) return;
        ResetTextCaret();
        if (ErrorVisible || DiscardConfirmationVisible) return;
        if (TimeJumpVisible)
        {
            if (!char.IsControl(value)) { timeJumpText = InsertInput("time", timeJumpText, value.ToString(), 128); timeJumpError = ""; }
            return;
        }
        if (SliderDialogVisible) return;
        if (librarySettingsOpen || LibraryVisible || ExportVisible) { if (libraryField >= 0 && !char.IsControl(value)) LibraryFieldValue = InsertInput("library:" + libraryField, LibraryFieldValue, value.ToString(), 4096); return; }
        if (editField < 0 || char.IsControl(value)) return;
        if (!(char.IsAsciiDigit(value) || value is '.' or '-' or '+' or 'e' or 'E' || value == ':' && fields[editField].Timestamp)) return;
        editBuffer = InsertInput("numeric:" + editField, editBuffer, value.ToString(), 30);
        replaceText = false;
        fieldError = "";
    }

    public void CancelInteraction(bool preserveTestplay = false)
    {
        if (multiview is { } state)
        {
            state.Transfer = null;
            state.Library.Scroll = null;
        }
        if (recording is not null) recording.Dragging = false;
        if (maskEditor is { } mask) mask.Drag = MaskDrag.None;
        ClearAspireGesture();
        cutSource = [];
        cutIds.Clear();
        gridFlyoutOpen = false;
        sliderModeFlyoutOpen = false;
        drawingControl = -1;
        EndHitsoundingTimingInput();
        CancelHitsoundingTimingPointer();
        FinishTimingHelperVolume(cancel: true);
        timingHelperScrolling = false;
        hitsoundingDragFile = null; hitsoundingSplitDrag = null; hitsoundingSetDragging = false; timingHelperVolumeDrag = null;
        hitsoundingLibraryPressed = hitsoundingLibraryDragging = hitsoundingLibraryBox = false;
        hitsoundingLibraryFocused = hitsoundingNaming = hitsoundingLibraryScrollbarDragging = false;
        discussionPreviewDragging = false;
        ClearDiscussionTextSelection();
        discussionScrollbarDragging = false; discussionQuoteDrag = null;
        patternScrollGrab = null;
        verifierScrollbarDragging = false;
        mediaScrollbarDragging = false; mediaPickDragging = false;
        CancelPatternGalleryInteraction();
        CancelGalleryTagOrder();
        FinishMapTemplateDrag(cancel: true);
        CancelRotation();
        rotationDragging = false;
        heldEditorKeys.Clear(); shortcutPhysicalKeys.Clear(); shortcutReleases.Clear();
        if (drag == DragKind.SnapDivisor) SaveMapEditingPreferences();
        CancelLegacyDropletRefresh();
        CancelOsuInteraction();
        tailImportedBefore = null;
        FinishTimelinePanelResize(cancel: true);
        EndTimelineScrub();
        notesSelecting = false; CancelAimodGesture(); aimodFocused = false;
        dockPressed = null; dockDragging = false;
        canvasScaleAxis = -1;
        acknowledgementsScrollDragging = false;
        audioDiagnosticMarkerHeld = false;
        fullscreenShortcutHeld = false;
        screenshotHeld = false;
        deferredTestplay = false;
        placementCtrl = false; timingTapHeld = false; hitsoundingHighlightHeld = false; timingSnapDragging = false; panelMenuOpen = false;
        lazerMiddleMarquee = false;
        EndTimingVolume(true);
        timingScrollDragging = timingWindowDragging = false;
        pendingStreamChildSelection = null;
        pendingImplicitSliderConversions.Clear();
        textSelecting = false;
        movementPanelPointer = false;
        songDrag = -1;
        FinishBeatmapStrength(cancel: true);
        randomDragging = false; dockHorizontalDrag = null;
        if (hitsoundingHeadDrag) hitsoundingHeadRatio = hitsoundingHeadBefore;
        hitsoundingPanning = false;
        hitsoundingNoteGesture = HitsoundingNoteGesture.None;
        hitsoundingNoteMoveMarkers = [];
        hitsoundingHeadDrag = hitsoundingPainting = hitsoundingMarquee = false; hitsoundingPaint.Clear();
        hitsoundingStoryboardMove = null; hitsoundingStoryboardMoved = false;
        hitsoundingStoryboardMoveSources = []; hitsoundingStoryboardMoveTags = []; ClearFileDropPreview();
        hitsoundingMoveSource = null; hitsoundingMoveTarget = null; hitsoundingMoveActive = false;
        hitsoundingMoveSources = []; hitsoundingMoveCopies = []; hitsoundingMoveTags = [];
        CancelPlaybackLineDrag();
        CancelDistanceSnapDrag();
        FinishDistanceEdit(true);
        workspaceScrollDragging = false;
        FinishVolumeDrag();
        FinishBackgroundDimDrag();
        FinishOverlayDrag();
        bookmarkHoverAt = null; bookmarkToolbarVisible = false;
        HideCanvasBackgroundDim();
        testplayEscapeConsumed = false;
        testplaySpeedHeld = false;
        testplayRetryHeld = false;
        CancelTestplayQuickRetry();
        streamSnapDragging = false; CancelStackDrag();
        CloseVolumePopover();
        sliderHoldId = Guid.Empty; noteHoldTarget = null;
        sliderHoldConsumed = false;
        if (preserveTestplay) testplay?.ReleaseKeys();
        else StopTestplay();
        bindingCapture = -1;
        SetModifiers(false, false);
        FinishTabPointer(cancel: true);
        papaya?.Cancel();
        if (libraryPointerActive) { libraryPointerActive = false; libraryPressedMap = null; RememberLibraryPosition(); }
        if (drag == DragKind.Marquee) { CancelBox(); contextItems.Clear(); return; }
        if (draftTrack != Guid.Empty || draftBanana != Guid.Empty || drag is DragKind.Objects or DragKind.SliderObject or DragKind.Anchor or DragKind.HandleIn or DragKind.HandleOut or DragKind.BananaStart or DragKind.BananaEnd or DragKind.LegacyControl or DragKind.TimelineTail)
        {
            history.Cancel();
            if (draftTrack != Guid.Empty) EndDraftConversion(cancelled: true);
            if (draftTrack != Guid.Empty || draftBanana != Guid.Empty) Select(Guid.Empty);
            StatusMessage = L.Get("editor.status.editCancelled");
        }
        drag = DragKind.None;
        sliderObjectDragTarget = null;
        sliderObjectDragSource = sliderObjectDragShape = null;
        sliderObjectDragPrevious = null;
        selectionScaleSide = 0;
        objectDragStart = null;
        EndObjectDragSnap();
        dragGrids = []; dragFruits.Clear(); dragTracks.Clear(); dragBananas.Clear();
        objectDragPrepared = false;
        draftTrack = Guid.Empty;
        legacyDraft = null; legacyPreviewVertices = null; legacyDragStart = null;
        penPreview.Clear();
        draftBanana = Guid.Empty;
        editField = -1;
        fieldError = "";
        menu = -1;
        contextItems.Clear();
    }

    private void AddCurveAnchor(float x, float y, bool straight = false)
    {
        var p = draftTrack == Guid.Empty ? PenStartPoint(x, y) : MapAt(x, y, true, clampX: false);
        CurveTrack track;
        if (draftTrack == Guid.Empty)
        {
            BeginDraftConversion(p.TimeMs);
            history.Begin(L.Get("editor.command.drawTrack"));
            track = new CurveTrack
            {
                Name = L.Get("editor.track.defaultName", Document.Tracks.Count + 1),
                Kind = CurveKind.Linear,
                CompensateTinyDroplets = true,
                BpmMultiplier = PlacementBpmMultiplier,
                DropletMode = NewSliderDropletMode
            };
            Document.Tracks.Add(track);
            draftTrack = track.Id;
        }
        else track = Document.Tracks.First(t => t.Id == draftTrack);
        if (track.Nodes.Count > 0 && Near(Point(track.Nodes[^1]), x, y, 8))
        { track.Nodes[^1].HandleOut = default; return; }
        var node = AppendDraftAnchor(track, p, straight);
        if (node is null)
        {
            StatusMessage = L.Get("editor.error.anchorMustBeLater");
            return;
        }
        if (track.Nodes.Count == 1 && !DodgeActive) ApplyPlacementFlags(track.Id);
        Document.DurationMs = Math.Max(Document.DurationMs, node.TimeMs);
        Select(node.Id, track.Id);
        draftStraight = straight;
        drag = straight ? DragKind.None : DragKind.DraftHandle;
        BeginPointerDrag(x, y);
        dragOffset = new(0, 0);
        StatusMessage = "";
    }

    private Anchor? AppendDraftAnchor(CurveTrack track, MapPoint p, bool straight)
    {
        var node = new Anchor { TimeMs = p.TimeMs, X = p.X };
        if (track.Nodes.Count > 0)
        {
            var previous = track.Nodes[^1];
            double dt = p.TimeMs - previous.TimeMs;
            if (dt < 0.001)
                return null;
            if (straight) { previous.HandleOut = default; node.HandleIn = default; }
            previous.OutgoingKind = straight || previous.HandleOut == default ? CurveKind.Linear : CurveKind.Bezier;
        }
        track.Nodes.Add(node);
        if (!straight && track.Nodes.Count > 1)
        {
            var previous = track.Nodes[^2];
            if (draftStraight)
            {
                previous.HandleOut = (Point(node) - Point(previous)) * (1.0 / 3);
                previous.OutgoingKind = CurveKind.Bezier;
            }
            else CurvePointEditing.SetCurved(track, previous.Id, true);
        }
        return node;
    }

    private void StartBanana(float x, float y)
    {
        if (draftBanana != Guid.Empty)
        {
            StatusMessage = L.Get("editor.status.bananaNeedsEnd");
            return;
        }
        double time = MapAt(x, y, true).TimeMs;
        history.Begin(L.Get("editor.command.drawBanana"));
        var shower = new BananaShower { TimeMs = time, EndTimeMs = time };
        Document.BananaShowers.Add(shower);
        if (nextFruitNewCombo) ObjectFlags.SetNewCombo(Document, shower.Id, true);
        nextFruitNewCombo = false;
        Document.DurationMs = Math.Max(Document.DurationMs, time);
        draftBanana = shower.Id;
        SelectObjects([shower.Id], shower.Id);
        StatusMessage = L.Get("editor.status.bananaStarted", Time(time));
    }

    private void FinishBanana(float x, float y)
    {
        if (draftBanana == Guid.Empty)
        {
            StatusMessage = "";
            return;
        }
        var shower = Document.BananaShowers.First(item => item.Id == draftBanana);
        double end = MapAt(x, y, true).TimeMs;
        if (end <= shower.TimeMs)
        {
            StatusMessage = L.Get("editor.error.bananaEndAfterStart");
            return;
        }
        shower.EndTimeMs = end;
        Document.DurationMs = Math.Max(Document.DurationMs, end);
        CommitContentHistory();
        draftBanana = Guid.Empty;
        SelectObjects([shower.Id], shower.Id);
        StatusMessage = L.Get("editor.status.bananaFinished", Time(shower.TimeMs), Time(end));
    }

    private void BeginNodeDrag(CurveTrack track, Anchor node, DragKind kind, float x, float y)
    {
        if (draftTrack == Guid.Empty) history.Begin(kind == DragKind.Anchor ? L.Get("editor.command.moveAnchor") : L.Get("editor.command.adjustHandle"));
        ContinueNodeDrag(track, node, kind, x, y);
    }

    private void ContinueNodeDrag(CurveTrack track, Anchor node, DragKind kind, float x, float y)
    {
        Select(node.Id, track.Id);
        if (HitCatchObject(x, y) is { } item) PickSoundEdge(item);
        selectedPart = kind;
        drag = kind;
        BeginPointerDrag(x, y);
        var original = Point(node);
        if (kind == DragKind.HandleIn) original += PenHandle(track, track.Nodes.IndexOf(node), true);
        else if (kind == DragKind.HandleOut) original += PenHandle(track, track.Nodes.IndexOf(node), false);
        dragOffset = Transform.ToMap(x, y) - original;
    }

    private void BeginPointerDrag(float x, float y)
    {
        dragStartX = x;
        dragStartY = y;
        dragMoved = false;
    }

    private void SetSnapDivisor(float x)
    {
        ForgetTemporarySnap();
        float left = snapSlider.X + 7, right = snapSlider.Right - 31;
        int index = (int)MathF.Round(Math.Clamp((x - left) / (right - left), 0, 1) * (SnapDivisors.Length - 1));
        divisor = SnapDivisors[index];
        snap = true;
    }

    private void NavigateTime(float x)
    {
        // Keep the original time authoritative; never reconstruct it from the rounded painted head.
        double time = Math.Clamp(dragStartTime + ((double)x - dragStartX) * timelineMsPerDip, 0, TimelineDurationMs);
        if (time != playhead) SeekTo(time);
    }

    private void FocusField(int index)
    {
        editField = index;
        editBuffer = fields[index].Timestamp ? Time(fields[index].Value) : fields[index].Value.ToString("G17", CultureInfo.InvariantCulture);
        fieldError = "";
        replaceText = true;
        SelectInput("numeric:" + index, editBuffer);
    }

    private bool CommitField()
    {
        if (!CommitMediaOffset() || !CommitBookmarkText()) return false;
        if (editField < 0 || editField >= fields.Count) { editField = -1; return true; }
        var field = fields[editField];
        if (field.Timestamp && replaceText && editBuffer == Time(field.Value)) { editField = -1; fieldError = ""; return true; }
        string input = editBuffer;
        if (field.Timestamp && input.Contains(':'))
        {
            var parts = input.Split(':');
            if (parts.Length != 3 || !long.TryParse(parts[0], out long minutes) || minutes < 0
                || !int.TryParse(parts[1], out int seconds) || seconds is < 0 or >= 60
                || !int.TryParse(parts[2], out int milliseconds) || milliseconds is < 0 or >= 1000)
            { fieldError = L.Get("editor.error.timestampRequired"); return false; }
            input = (minutes * 60000d + seconds * 1000 + milliseconds).ToString("R", CultureInfo.InvariantCulture);
        }
        if (!double.TryParse(input, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || !double.IsFinite(value))
        { fieldError = L.Get("editor.error.finiteNumberRequired"); return false; }
        if (field.TimingOffset is { } point && value != point.TimeMs && HitsoundingPointAt(value, point.Uninherited, point) is not null)
        { SetNotice(fieldError = L.Get("aimod.duplicateTiming")); return false; }
        if (field.Preference)
        {
            try { field.Apply(value); }
            catch (ArgumentException error) { fieldError = error.Message; return false; }
            editField = -1; fieldError = "";
            return true;
        }
        history.Begin(L.Get("editor.command.changeField", field.Label));
        try
        {
            var readOnlyIds = field.Label == L.Get("legacySv.label") ? Array.Empty<Guid>()
                : (IsOsuCanvas ? Document.Tracks.Select(t => t.Id) : Document.ImportedSliders.Select(s => s.Id)).ToArray();
            field.Apply(value);
            if (history.TransactionChangesSliderGeometry(readOnlyIds))
            { var ids = readOnlyIds.Where(id => history.TransactionChangesSliderGeometry([id])).ToArray(); history.Cancel(); editField = -1; ShowSliderCanvasChoice(ids); return false; }
            CommitContentHistory();
            editField = -1;
            fieldError = "";
            StatusMessage = L.Get("editor.status.fieldChanged", field.Label);
            return true;
        }
        catch (ArgumentException ex)
        {
            history.Cancel(); fieldError = ex.Message; return false;
        }
    }

    private bool Near(MapPoint p, float x, float y, float distance)
    {
        var s = Screen(p);
        return (s.X - x) * (s.X - x) + (s.Y - y) * (s.Y - y) <= distance * distance;
    }

    private float PointerDistance(MapPoint point, float x, float y)
    {
        var p = Screen(point);
        return (p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y);
    }

    private static float SegmentDistance(float x, float y, float ax, float ay, float bx, float by)
    {
        float dx = bx - ax, dy = by - ay, length = dx * dx + dy * dy;
        float t = length > 0 ? Math.Clamp(((x - ax) * dx + (y - ay) * dy) / length, 0, 1) : 0;
        dx = x - ax - t * dx; dy = y - ay - t * dy;
        return MathF.Sqrt(dx * dx + dy * dy);
    }

    private static void ClampMove(MapPoint start, MapPoint desired, Func<MapPoint, bool> apply)
    {
        double low = 0, high = 1;
        for (int i = 0; i < 20; i++)
        {
            double middle = (low + high) / 2;
            if (apply(start + (desired - start) * middle)) low = middle;
            else high = middle;
        }
        apply(start + (desired - start) * low);
    }
    public void PointerDown(float x, float y, int button, bool shift, bool ctrl)
    {
        if (MultiviewInput is { } state && MultiDown(state, x, y, button, shift, ctrl)) return;
        if (recording is { } panel && !ErrorVisible) { RecordingDown(panel, x, y, button); return; }
        ClearNudgeSnap();
        if (DrawingStroke || beatmapDragging || drag is DragKind.Aspire or DragKind.DtbPath) { if (button == 2) CancelInteraction(); return; }
        if (maskEditor is { } mask && !ErrorVisible) { MaskDown(mask, x, y, button); return; }
        if (MediaRefinementVisible && !ErrorVisible) { MediaRefinementPointerDown(x, y, button); return; }
        timingContextRequest++;
        if (preparingError) return;
        if (ErrorVisible)
        {
            mouseX = x; mouseY = y;
            if (button == 0) for (int i = hits.Count - 1; i >= 0; i--)
                if (hits[i].Bounds.Contains(x, y)) { if (hits[i].Enabled) hits[i].Action(); break; }
            return;
        }
        if (ComboDialogVisible) { ComboPointerDown(x, y, button); return; }
        if (SettingsOwnsInput) { SettingsPointerDown(x, y, button); return; }
        if (OsuLinkPickerVisible && !ErrorVisible) { PointerDownCore(x, y, button, shift, ctrl); return; }
        var document = Document;
        try { PointerDownCore(x, y, button, shift, ctrl); }
        finally { if (ReferenceEquals(document, Document)) CommitLiveDockEdits(); else InvalidateLiveDocks(); SaveDockLayoutIfChanged(); }
    }
    public void PointerMove(float x, float y, bool shift, bool ctrl)
    {
        if (MultiviewInput is { } state)
        {
            if (state.Library.Visible) { MoveMultiLibrary(state, x, y); return; }
            if (MoveMultiTransfer(state, x, y, release: false)) return;
        }
        if (recording is { } panel && !ErrorVisible) { mouseX = x; mouseY = y; ScrubRecording(panel, x); return; }
        if (libraryExitConfirmation) { mouseX = x; mouseY = y; return; }
        if (maskEditor is { } mask && !ErrorVisible) { MaskMove(mask, x, y); return; }
        if (MediaRefinementVisible && !ErrorVisible) { mouseX = x; mouseY = y; if (mediaPickDragging) PickMediaColour(x, y); return; }
        if (ErrorVisible) { mouseX = x; mouseY = y; return; }
        if (ComboDialogVisible) { mouseX = x; mouseY = y; return; }
        if (SettingsOwnsInput) { SettingsPointerMove(x, y); return; }
        if (OsuLinkPickerVisible && !ErrorVisible) { mouseX = x; mouseY = y; return; }
        var document = Document;
        if (DraggingRect && Math.Abs(x - dragStartX) + Math.Abs(y - dragStartY) >= 2) dragMoved = true;
        if (drag == DragKind.DtbPath) { MoveDtbPath(x, y); return; }
        if (drag == DragKind.Aspire) { MoveAspirePlacement(x, y); return; }
        try { PointerMoveCore(x, y, shift, ctrl); }
        finally { if (ReferenceEquals(document, Document)) CommitLiveDockEdits(); else InvalidateLiveDocks(); }
    }
    public void PointerUp(float x, float y, int button, bool shift = false)
    {
        if (button == 0 && MultiviewInput is { } multi && MoveMultiTransfer(multi, x, y, release: true)) return;
        if (MultiviewInput is { Library.Visible: true } state)
        {
            MoveMultiLibrary(state, x, y);
            state.Library.Scroll = null;
            textSelecting = false;
            return;
        }
        if (recording is { } panel)
        {
            if (button == 0) { ScrubRecording(panel, x); panel.Dragging = false; }
            return;
        }
        if (libraryExitConfirmation) return;
        if (maskEditor is { } mask && !ErrorVisible)
        {
            if (mask.Drag != MaskDrag.None && mask.Button == button) { MaskMove(mask, x, y); mask.Drag = MaskDrag.None; }
            return;
        }
        if (MediaRefinementVisible) { if (button == 0) mediaPickDragging = false; return; }
        if (ErrorVisible) return;
        if (ComboDialogVisible) return;
        if (SettingsOwnsInput) { SettingsPointerUp(x, y, button); return; }
        if (OsuLinkPickerVisible && !ErrorVisible) return;
        var document = Document;
        if (drag == DragKind.DtbPath) { if (button == 0) FinishDtbPath(x, y); return; }
        if (drag == DragKind.Aspire) { if (button == 0) FinishAspirePlacement(x, y); return; }
        try { PointerUpCore(x, y, button, shift); }
        finally { if (ReferenceEquals(document, Document)) CommitLiveDockEdits(); else InvalidateLiveDocks(); SaveDockLayoutIfChanged(); }
    }
    public void KeyDown(int virtualKey, bool ctrl, bool shift)
    {
        if (MultiviewInput is { } state && MultiKey(state, virtualKey, ctrl, shift)) return;
        if (recording is { } panel && !ErrorVisible) { RecordingKey(panel, virtualKey, ctrl, shift); return; }
        ClearNudgeSnap();
        if (beatmapDragging)
        {
            if (virtualKey == 27) FinishBeatmapStrength(cancel: true);
            return;
        }
        if (virtualKey is 17 or 162 or 163 && draftTrack != Guid.Empty && !ErrorVisible && !SettingsOwnsInput)
            SetDrawingControlKey(true);
        if (drag is DragKind.Aspire or DragKind.DtbPath)
        {
            if (virtualKey == 27) CancelInteraction();
            else if (DraggingRect && !ErrorVisible) NavigateRect(virtualKey, ctrl, shift);
            return;
        }
        if (DrawingStroke && virtualKey != 27)
        {
            if (!ctrl && !shift && !altHeld && virtualKey is 189 or 187)
                AdjustCanvasScrollSpeed(virtualKey == 187);
            return;
        }
        if (libraryExitConfirmation && !ErrorVisible)
        {
            if (virtualKey is 27 or 13) AnswerDiscard(2);
            return;
        }
        if (maskEditor is { } mask && !ErrorVisible)
        {
            if (virtualKey == 27) CloseMask(false);
            else if (mask.Drag == MaskDrag.None)
            {
                if (virtualKey == 13) CloseMask(true);
                if (ctrl && virtualKey is 90 or 89) mask.Undo(virtualKey == 89 || shift);
            }
            return;
        }
        if (MediaRefinementVisible && !ErrorVisible)
        {
            if (virtualKey == 27)
            {
                if (MediaPaletteConfirmationVisible)
                { MediaPaletteConfirmationVisible = false; mediaRefinementHits.Clear(); hits.Clear(); }
                else CloseMediaRefinement(false);
            }
            return;
        }
        timingContextRequest++;
        if (preparingError) return;
        if (ErrorVisible)
        {
            if (ScreenshotKeyDown(virtualKey, ctrl, shift)) return;
            if (RecoveryActive && ctrl && virtualKey == 'S') SaveRecovery();
            else if (RecoveryActive && virtualKey == 13) RetryRender();
            else if (!RecoveryActive && virtualKey is (27 or 13)) DismissError();
            return;
        }
        if (CapturingShortcut) { CaptureShortcut(virtualKey, ctrl, shift); return; }
        if (shortcutResetMode) return;
        if (ComboDialogVisible) { ComboKey(virtualKey, ctrl, shift); return; }
        if (SettingsOwnsInput) { SettingsKeyDown(virtualKey, ctrl, shift); return; }
        if (OsuLinkPickerVisible && !ErrorVisible) { KeyDownCore(virtualKey, ctrl, shift); return; }
        if (IsTestplaying && testplayDriver is null && testplay!.HasChordBindings)
            testplay.SetKey(ShortcutBinding.Normalize(virtualKey), true);
        bool physicalAlt = altHeld, physicalShift = shiftHeld;
        if (RouteShortcut(ref virtualKey, ref ctrl, ref shift, out bool routedAlt)) return;
        if (MultiviewInput is not null && !IsEditingText)
        {
            if (ctrl && virtualKey is 9 or 'L' or 'O' || ctrl && routedAlt && virtualKey == 'E'
                || virtualKey is 114 or 117) return;
            if (ctrl && !shift && !routedAlt && virtualKey == 'S') { SaveMultiview(); return; }
        }
        if (OperatingSystem.IsMacOS() && virtualKey == 8 && !IsEditingText && !LibraryVisible && !IsTestplaying
            && ActiveShortcutScope is ShortcutScope.Compose or ShortcutScope.Hitsounding or ShortcutScope.TimingPoints) virtualKey = 46;
        altHeld = routedAlt; shiftHeld = shift;
        bool shortcut = ctrl && !altHeld && (virtualKey is 38 or 40 || virtualKey == 82 && !shift)
            || altHeld && virtualKey is 13 or 37 or 38 or 39 or 40;
        if (!shortcut) heldEditorKeys.Add(virtualKey);
        else heldEditorKeys.Remove(virtualKey);
        if (!shortcut && testplayDriver is null && testplay?.HasChordBindings != true && TestplayPaused) testplay?.SetKey(virtualKey, true);
        var document = Document;
        try { KeyDownCore(virtualKey, ctrl, shift); }
        finally { altHeld = physicalAlt; shiftHeld = physicalShift; if (ReferenceEquals(document, Document)) CommitLiveDockEdits(); else InvalidateLiveDocks(); SaveDockLayoutIfChanged(); }
    }
    public void TextInput(char value)
    {
        if (MultiviewInput is { Library.Visible: true } state) { if (!char.IsControl(value)) MultiText(state, value.ToString()); return; }
        if (recording is { } r) { if (!char.IsControl(value)) RecordingText(r, value.ToString()); return; }
        if (libraryExitConfirmation) return;
        if (MaskEditorVisible || MediaRefinementVisible) return;
        if (ComboDialogVisible) { if (!char.IsControl(value)) InsertComboText(value.ToString()); return; }
        if (SettingsOwnsInput)
        {
            if (!CapturingShortcut && !shortcutResetMode && !CapturingTestplayKey && !languageMenuOpen && libraryField >= 0 && !char.IsControl(value))
            { ResetTextCaret(); LibraryFieldValue = InsertInput("library:" + libraryField, LibraryFieldValue, value.ToString(), 4096); }
            return;
        }
        if (ErrorVisible) return;
        if (DiscussionImageVisible) return;
        if (discussionSelectedLayout is not null) return;
        if (OsuLinkPickerVisible) return;
        var document = Document;
        try { TextInputCore(value); }
        finally { if (ReferenceEquals(document, Document)) CommitLiveDockEdits(); else InvalidateLiveDocks(); }
    }
}
