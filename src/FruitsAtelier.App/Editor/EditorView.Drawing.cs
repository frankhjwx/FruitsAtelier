using L = FruitsAtelier.Localization.Strings;
using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private readonly List<BeatGridLine> canvasGrid = [];
    private (string Language, bool Compact, float Width, Type CanvasType)? canvasToggleTextKey;
    private readonly (string First, string? Second, float Size)[] canvasToggleText = new (string, string?, float)[3];
    private (double TimeMs, bool Active)[] kiaiTransitions = [];
    private TimingPoint[] overviewTiming = [];
    internal Rect WorkspaceSelectorBounds => new(8, 88, 132, 30);
    private float WorkspaceStatsWidth => ShowSliderBpm && width >= 1160 ? 398 : 208;
    internal Rect CanvasToolbarBounds => new(148, 84, Math.Max(0, width - WorkspaceStatsWidth - 148), 38);
    internal Rect WorkspaceStatsBounds => new(width - WorkspaceStatsWidth, 84, WorkspaceStatsWidth, 38);
    internal Rect CanvasRenderBounds => new(leftPanel.Right, plot.Y,
        Math.Max(0, canvas.Right - leftPanel.Right), plot.Height);

    private void RefreshKiaiTransitions()
    {
        RefreshDisplayedTiming();
        var transitions = new List<(double TimeMs, bool Active)>();
        bool active = false;
        overviewTiming = Document.TimingPoints.OrderBy(p => p.TimeMs).ThenBy(p => p.SourceOrder).ToArray();
        foreach (var group in overviewTiming.GroupBy(p => p.TimeMs))
        {
            bool next = (group.Last().Effects & 1) != 0;
            if (next == active) continue;
            transitions.Add((group.Key, next));
            active = next;
        }
        kiaiTransitions = transitions.ToArray();
    }

    public void Render(ICanvas c, float width, float height)
    {
        brushCursorVisible = false;
        FlowForecastNeedsRedraw = false;
        if (seasonalEvent.HasValue) RefreshSeasonalTheme();
        // Full-screen pages can return before laying out docks; never reuse their previous native viewport.
        browserRenderedViewport = browserToolbar = default;
        discussionMarkerHits.Clear(); discussionQuoteBounds.Clear(); discussionQuoteActions.Clear(); discussionQuoteViews.Clear();
        if (versionCancellation is not null && (!LibraryVisible || updatesPage || resourcePage || ErrorVisible)) PauseVersionChecks();
        if (ErrorVisible)
        {
            this.width = width; this.height = height;
            c.StopVideo(); DrawError(c); return;
        }
        if (storyboardResourcesReleasePending) { c.ReleaseStoryboardResources(); storyboardResourcesReleasePending = false; }
        storyboardRenderFrame++;
        PumpStoryboardGameplay();
        PumpBrowserClear();
        PumpHitsoundingResources();
        videoRequestedThisFrame = false;
        try
        {
            RenderContent(c, width, height);
            ReportMediaError(c);
            DrawOsuLinkNotice(c);
            DrawOsuLinkFallback(c);
            if (!IsTestplaying && !RecordingVisible) DrawVolumePopover(c);
        }
        finally
        {
            // Mapping and Preview share one decoder, so retirement follows all viewport requests.
            if (!videoRequestedThisFrame)
                c.RetainVideo(!LibraryVisible && LibrarySettings.EnableVideoStoryboard ? storyboardScene?.Videos.FirstOrDefault().Path : null,
                    !LibraryVisible && mediaOpening && LibrarySettings.EnableVideoStoryboard);
        }
    }

    private void RenderContent(ICanvas c, float width, float height)
    {
        PumpDifficultyPause();
        if (difficultyGraphicsReleasePending) { c.ReleaseDifficultyResources(difficultyMediaReusePending); difficultyGraphicsReleasePending = difficultyMediaReusePending = false; }
        ReclaimProjectMemory();
        if (AcknowledgementsVisible)
        {
            this.width = width; this.height = height;
            hits.Clear(); fields.Clear();
            DrawAcknowledgements(c);
            return;
        }
        historyCompressionPaused = !LibraryVisible || SyncInteractionActive || AudioPlaying || SynchronizationBusy;
        storageMaintenancePaused = historyCompressionPaused || WorkspaceSession is not null;
        PumpMediaPanel();
        PumpAspireImage();
        PumpWorkspaceSave();
        if (multiview is { } saving) PumpExternalSave(saving);
        PumpSynchronizationWait();
        PumpAudioProject();
        PumpLibraryOpen();
        PumpFaz();
        PumpPatternEditing();
        PumpPatternSource();
        PumpPatternGallery();
        PumpDiscussions();
        PumpMapsetVerifier();
        PumpAimod();
        PumpLegacyDropletRefresh();
        if (ConversionNeedsRedraw) PumpDeferredConversion();
        CompleteSliderMultiplierValidation();
        RefreshLanguage();
        if (this.width != width || this.height != height)
        {
            revealDifficultyTabs = true;
            if (drag == DragKind.Marquee) CancelBox();
            else if (drag is DragKind.Timeline or DragKind.PlaybackLine) CancelInteraction();
        }
        this.width = width;
        this.height = height;
        hits.Clear(); fields.Clear();
        LegacyConversionBounds = StreamConversionBounds = default;
        distanceLabelBounds.Clear(); PreviousDistanceFieldBounds = NextDistanceFieldBounds = XCoordinateFieldBounds = null;
        AdvanceCanvasBackgroundDim();
        if (difficultyGraphicsReleasePending) { c.ReleaseDifficultyResources(difficultyMediaReusePending); difficultyGraphicsReleasePending = difficultyMediaReusePending = false; }
        if (IsTestplaying)
        {
            AdvanceTestplay();
            if (IsTestplaying) { if (!DrawMediaOpening(c)) DrawTestplay(c); return; }
        }
        if (ErrorVisible) { DrawError(c); return; }
        PumpSliderBatch();
        PumpLibrary();
        if (!LibraryVisible)
        {
            AdvanceTimelineDragScroll();
            EnsureConversion();
            if (!RecordingVisible && DrawMediaOpening(c)) return;
        }
        if (FirstRunSetupVisible)
        {
            DrawFirstRunSetup(c); DrawContextMenu(c); DrawLanguageMenu(c); DrawDiscardConfirmation(c);
            return;
        }
        PumpSynchronizationWait();
        if (syncPage == "resolve" && syncMerges.TryGetValue(syncDifficulty, out var comparisonMerge) && comparisonMerge.Conflicts.Count > 0
            && syncComparisons.ContainsKey(syncDifficulty)) { DrawSynchronization(c); return; }
        if (updatesPage) { c.Fill(new(0, 0, width, height), Background); DrawUpdates(c); DrawDiscardConfirmation(c); return; }
        if (LibraryVisible)
        {
            var libraryPointer = (X: mouseX, Y: mouseY);
            if (librarySettingsOpen || PapayaHovered) mouseX = mouseY = -1;
            try { DrawLibrary(c); }
            finally { mouseX = libraryPointer.X; mouseY = libraryPointer.Y; }
            if (librarySettingsOpen) { DrawSettings(c); DrawContextMenu(c); DrawLanguageMenu(c); DrawDiscardConfirmation(c); }
            else { DrawUpdateNotice(c); DrawSeasonalLibrary(c); DrawLibraryCollectionDialog(c); DrawContextMenu(c); DrawLanguageMenu(c); DrawSongSetup(c); DrawDiscardConfirmation(c); }
            return;
        }
        if (multiview is { } state) PumpMultiview(state);
        LayoutDockPanels();
        plot = new(canvas.X + 70, canvas.Y + 76 + ObjectTimelineHeight + PatternEditingBannerHeight, Math.Max(50, canvas.Width - 198 - DiscussionCanvasReserve), Math.Max(80, canvas.Height - 88 - ObjectTimelineHeight - PatternEditingBannerHeight));
        overview = OverviewTimelineCollapsed ? default
            : new(484, TransportTop + 10 + (TransportRowHeight - OverviewHeight) / 2, Math.Max(100, width - 512), OverviewHeight);
        if (!IsLazerEditing)
        {
            canvasZoom = Math.Clamp(canvasZoom, MinimumCanvasZoom, MaximumCanvasZoom);
            canvasTimeZoom = UniformCanvasScale ? canvasZoom : Math.Clamp(canvasTimeZoom, MinimumCanvasZoom, 2);
        }
        ClampCanvasPan();
        pixelsPerMs = CanvasPixelsPerMs;
        ClampView();
        UpdateStrokeHold();
        AdvanceLazerPresentationGesture();
        EnsureConversion();
        if (pendingNudgeSnap is { } moved && !LegacyDropletRefreshBusy && !deferredConversion)
            ResolveNudgeSnapGuide(moved);
        PrepareDiscussionRegions();
        if (!history.HasActiveTransaction && Document.CollaborationEditableRanges is not null)
        {
            if (selectedTrack != Guid.Empty && !CanSelectCollaborationObject(selectedTrack)) Select(Guid.Empty);
            else if (objectSelection.Any(id => !CanSelectCollaborationObject(id))) SelectObjects(objectSelection, selection);
        }
        PumpRandomDock();
        SyncBeatmapRandomizer();
        RefreshBeatmapCanvas();
        AdvanceBoxScroll();
        UpdatePlacementHyperdash();
        if (drag == DragKind.Marquee && dragMoved) MoveBox(mouseX, mouseY);
        var pointer = (X: mouseX, Y: mouseY);
        bool pointerCovered = RecordingVisible || MaskEditorVisible || MediaRefinementVisible || librarySettingsOpen;
        // Covered controls render as if the pointer were outside the window.
        if (pointerCovered || difficultyTabsExpanded || ComboDialogVisible || PatternGalleryPopupContains(mouseX, mouseY) || TimingWindowContains(mouseX, mouseY)) mouseX = mouseY = -1;
        try
        {
            c.Fill(new(0, 0, width, height), Background);
            if (!TimingPageVisible && !HitsoundingPageVisible)
                DrawBeatmapBackground(c, new(leftPanel.Right, canvas.Y + 38,
                    canvas.Right - leftPanel.Right, plot.Bottom - canvas.Y - 38), LibrarySettings.MappingCanvasBackgroundDim / 100f, mappingCanvas: true);
            DrawChrome(c);
            if (HitsoundingPageVisible) DrawHitsoundingPage(c);
            else if (TimingPageVisible) DrawTimingWaveform(c);
            else
            {
                DrawCanvas(c);
                DrawStoryboardOverlay(c, new(leftPanel.Right, canvas.Y + 38,
                    canvas.Right - leftPanel.Right, plot.Bottom - canvas.Y - 38), LibrarySettings.MappingCanvasBackgroundDim / 100f);
                DrawCollaborationCanvasLock(c);
                DrawToolPalette(c);
                DrawDistanceReadout(c);
                DrawAssistPalette(c);
                DrawDiscussionMarkers(c);
                DrawSelectionBox(c);
                DrawCoordinateReadout(c);
            }
            DrawInspector(c);
            if (TimingPageVisible) DrawTimingPage(c); else DrawDockPanels(c);
            if (!TimingPageVisible && !HitsoundingPageVisible)
            {
                DrawSliderHold(c);
                DrawMovementOverlay(c);
                DrawKiaiBadge(c);
                DrawCanvasBackgroundDim(c);
                DrawToolFlyouts(c);
            }
            DrawTransport(c);
            if (!TimingPageVisible && !OverviewTimelineCollapsed) DrawDiscussionOverview(c);
            DrawTimelineResizers(c);
            DrawStatus(c);
            DrawUpdateNotice(c);
            DrawDockDrag(c);
            if (HitsoundingPageVisible && hitsoundingLibraryDragging && !hitsoundingLibraryBox && hitsoundingLibraryDragPaths.Length > 0 && !StoryboardDropTarget(mouseX, mouseY))
            {
                var ghost = new Rect(Math.Min(mouseX + 12, width - 220), Math.Min(mouseY + 16, height - 32), 210, 28);
                c.Fill(ghost, Surface, 4); c.Stroke(ghost, Accent, radius: 4);
                c.Text(L.Get(hitsoundingLibraryCopyDrag ? "hitsounding.copyCount" : "hitsounding.moveCount", hitsoundingLibraryDragPaths.Length), ghost.X + 8, ghost.Y + 7, 11, Foreground, 194);
            }
            if (HitsoundingPageVisible && hitsoundingDragFile is { } soundPath)
            {
                var ghost = new Rect(Math.Min(mouseX + 12, width - 220), Math.Min(mouseY + 16, height - 32), 210, 28);
                c.Fill(ghost, Surface, 4); c.Stroke(ghost, Accent, radius: 4);
                c.Text(Path.GetFileName(soundPath), ghost.X + 8, ghost.Y + 7, 11, Foreground, 194);
            }
            if (!difficultyTabsExpanded && !pointerCovered) { mouseX = pointer.X; mouseY = pointer.Y; }
            if (!TimingPageVisible && !HitsoundingPageVisible && DockContentInputAvailable && menu < 0 && contextItems.Count == 0
                && new Rect(MappingCanvasSelectorBounds.X, MappingCanvasSelectorBounds.Y - 17,
                    MappingCanvasSelectorBounds.Width, MappingCanvasSelectorBounds.Height + 17).Contains(mouseX, mouseY))
                DrawPaletteTooltip(c, L.Get("mappingCanvas.hint"), MappingCanvasSelectorBounds, left: false, above: false);
            if (!TimingPageVisible && DockContentInputAvailable) DrawSampleBankTooltip(c);
            if (HitsoundingPageVisible && DockContentInputAvailable) DrawHitsoundingMuteTooltip(c);
            if (HitsoundingPageVisible && DockContentInputAvailable) DrawHitsoundingLockTooltip(c);
            if (HitsoundingPageVisible && DockContentInputAvailable) DrawHitsoundingToolTooltip(c);
            if (HitsoundingPageVisible && DockContentInputAvailable && menu < 0 && contextItems.Count == 0
                && hitsoundingTimingTooltip is { } timingTip && timingTip.Bounds.Contains(mouseX, mouseY))
                DrawPaletteTooltip(c, timingTip.Text, timingTip.Bounds, left: false, above: false, centered: true);
            if (!HitsoundingPageVisible && !TimingPageVisible && DockContentInputAvailable && menu < 0 && contextItems.Count == 0
                && timelineBpmTooltip is { } bpmTip && bpmTip.Bounds.Contains(mouseX, mouseY))
                DrawPaletteTooltip(c, bpmTip.Text, bpmTip.Bounds, left: false, above: false, centered: true);
            DrawPatternGalleryOverlay(c);
            DrawPatternEditingBanner(c);
            DrawTimingSetup(c);
            DrawTimingCopyFeedback(c);
            if (difficultyTabsExpanded)
            {
                if (!pointerCovered) { mouseX = pointer.X; mouseY = pointer.Y; }
                DrawDifficultyTabs(c);
            }
            if (multiview is { } multi)
            {
                if (multi.Library.Visible) DrawMultiLibrary(c, multi);
                else if (multi.Menu >= 0) DrawLaneMenu(c, multi);
            }
            if (menu >= 0) DrawMenu(c);
            if (!librarySettingsOpen) DrawContextMenu(c);
            if (!librarySettingsOpen) DrawLanguageMenu(c);
            DrawPanelMenu(c);
            DrawSliderDialog(c);
            DrawExportOverlay(c);
            DrawTimeJump(c);
            DrawStreamDialog(c);
            DrawRotation(c);
            DrawBananaEdit(c);
            DrawVolumeDialog(c);
            DrawDistanceSnapDialog(c);
            DrawSongSetup(c);
            DrawHitsoundCopier(c);
        }
        finally { mouseX = pointer.X; mouseY = pointer.Y; }
        if (recording is { } session) { DrawRecordingPanel(c, session); return; }
        if (ComboDialogVisible) { DrawComboDialog(c); return; }
        DrawSettings(c);
        if (librarySettingsOpen)
        {
            DrawContextMenu(c); DrawLanguageMenu(c); DrawDiscardConfirmation(c);
            return;
        }
        if (maskEditor is { } mask) { DrawMaskEditor(c, mask); return; }
        if (MediaRefinementVisible) { DrawMediaRefinement(c); return; }
        DrawCollaborationReport(c);
        DrawGalleryTags(c);
        DrawPatternNameDialog(c);
        DrawDiscussionImagePreview(c);
        DrawDiscussionLinkTooltip(c);
        DrawDiscardConfirmation(c);
        if (!librarySettingsOpen && multiview?.Library.Visible != true) DrawDifficultyTooltip(c);
        if (!difficultyTabsExpanded) DrawShapeCursor(c);
    }

    private static Rect HeaderMenuBounds(int index) => index switch
    {
        0 => new(83, 6, 50, 28),
        1 => new(136, 6, 74, 28),
        2 => new(213, 6, 52, 28),
        5 => new(268, 6, 70, 28),
        4 => new(341, 6, 70, 28),
        _ => default
    };

    private void DrawChrome(ICanvas c)
    {
        DrawHeader(c);
        c.Fill(new(0, 40, width, 44), Panel);
        Button(c, HeaderMenuBounds(0), L.Get("ui.file"), () => menu = menu == 0 ? -1 : 0, menu == 0);
        Button(c, HeaderMenuBounds(1), L.Get("ui.edit"), () => menu = menu == 1 ? -1 : 1, menu == 1, textPadding: 6, textRightPadding: 4);
        Button(c, HeaderMenuBounds(2), L.Get("ui.view"), () => { gridLevelMenuOpen = false; menu = menu == 2 ? -1 : 2; }, menu == 2, textPadding: 6, textRightPadding: 4);
        Button(c, HeaderMenuBounds(5), L.Get("dock.layout"), () => menu = menu == 5 ? -1 : 5, menu == 5);
        Button(c, HeaderMenuBounds(4), L.Get("timeline.timingMenu"), () => menu = menu == 4 ? -1 : 4, menu == 4, !MultiviewVisible);
        if (!difficultyTabsExpanded) DrawDifficultyTabs(c);
        Button(c, EditorSettingsButtonBounds, L.Get("library.settings"), OpenSettings);
        DrawSkinSelector(c);
        Button(c, HeaderNavigationBounds, L.Get("library.back"), ShowLibrary);
        c.Line(0, 83, width, 83, Grid);
    }

    private void DrawCanvas(ICanvas c)
    {
        axisTooltip = null;
        float toolbarRight = CanvasToolbarBounds.Right;
        float toolbarLeft = CanvasToolbarBounds.X;
        c.Fill(new(0, canvas.Y, toolbarRight, 38), Chrome(0x1C2129, Panel));
        float snapLeft = toolbarRight - 158;
        bool compactToolbar = CanvasToolbarBounds.Width < 900;
        bool narrowZoom = compactToolbar;
        if (IsOsuCanvas || UniformCanvasScale || !narrowZoom) c.Text(L.Get("ui.canvasZoom"), toolbarLeft + (narrowZoom ? 8 : 16), canvas.Y + (narrowZoom ? 4 : 13), 11, Muted, 48);
        float breakWidth = compactToolbar ? 115 : 140;
        float breakX = snapLeft - breakWidth - 5;
        float toggleWidth = compactToolbar ? CanvasToolbarBounds.Width < 700 ? 75 : 105 : 155;
        float movementX = breakX - toggleWidth - 5;
        float selectionX = movementX - toggleWidth - 5;
        float pathX = selectionX - toggleWidth - 5;
        zoomSlider = new(toolbarLeft + (narrowZoom ? 8 : 74), canvas.Y + 4,
            Math.Max(30, pathX - (narrowZoom ? 70 : 154) - toolbarLeft), 29);
        if (!IsOsuCanvas)
        {
            DrawCanvasScaleLock(c);
            if (UniformCanvasScale)
            {
                float progress = IsLazerEditing ? (float)((lazerZoomTarget - MinimumCanvasZoom) / (MaximumCanvasZoom - MinimumCanvasZoom))
                    : (float)(MaximumCanvasZoom - MinimumCanvasZoom > 0 ? (canvasZoom - MinimumCanvasZoom) / (MaximumCanvasZoom - MinimumCanvasZoom) : 1);
                float zoomX = zoomSlider.X + progress * zoomSlider.Width;
                float zoomY = canvas.Y + (narrowZoom ? 27 : 19);
                c.Line(zoomSlider.X, zoomY, zoomSlider.Right, zoomY, Grid, 3);
                c.Line(zoomSlider.X, zoomY, zoomX, zoomY, Accent, 3);
                c.Circle(zoomX, zoomY, 6, Accent);
                c.Text(L.Get("ui.zoomPercent", (IsLazerEditing ? lazerZoomTarget : canvasZoom) * 100), zoomSlider.Right + (compactToolbar ? 4 : 8), canvas.Y + (narrowZoom ? 4 : 13), compactToolbar ? 10 : 11, Foreground, narrowZoom ? 32 : 48);
            }
            else DrawCanvasAxisZoom(c);
            PrepareCanvasToggleText(c, compactToolbar, toggleWidth);
            CanvasToggle(0, pathX, () => showTargets = !showTargets, showTargets);
            CanvasToggle(1, selectionX, () => showSelectionRect = !showSelectionRect, showSelectionRect);
            CanvasToggle(2, movementX, () => movementAnalysis = !movementAnalysis, movementAnalysis);
        }
        else
        {
            CanvasScaleLockBounds = default;
            zoomSlider = new(toolbarLeft + (narrowZoom ? 8 : 74), canvas.Y + 4,
                Math.Max(30, movementX - toolbarLeft - (narrowZoom ? 60 : 140)), 29);
            float zoomX = zoomSlider.X + (float)((osuCanvasZoom - .25) / 3.75) * zoomSlider.Width;
            float zoomY = canvas.Y + (narrowZoom ? 27 : 19);
            c.Line(zoomSlider.X, zoomY, zoomSlider.Right, zoomY, Grid, 3);
            c.Line(zoomSlider.X, zoomY, zoomX, zoomY, Accent, 3);
            c.Circle(zoomX, zoomY, 6, Accent);
            c.Text(L.Get("ui.zoomPercent", osuCanvasZoom * 100), zoomSlider.Right + 8,
                canvas.Y + (narrowZoom ? 4 : 13), compactToolbar ? 10 : 11, Foreground, narrowZoom ? 40 : 48);
            PrepareCanvasToggleText(c, compactToolbar, toggleWidth);
            CanvasToggle(2, movementX, () => movementAnalysis = !movementAnalysis, movementAnalysis);
        }
        void CanvasToggle(int index, float x, Action action, bool active)
        {
            var bounds = new Rect(x, canvas.Y + 4, toggleWidth, 29);
            if (index == 2) OsuMovementAnalysisBounds = IsOsuCanvas ? bounds : default;
            Button(c, bounds, "", action, active);
            var text = canvasToggleText[index];
            float size = text.Size;
            float lineHeight = size * 1.35f;
            float y = bounds.Y + (bounds.Height - (text.Second is null ? size + 4 : lineHeight * 2)) / 2;
            c.Text(text.First, x + 9, y, size, active ? Accent : Foreground, toggleWidth - 15, active);
            if (text.Second is { } second)
                c.Text(second, x + 9, y + lineHeight, size, active ? Accent : Foreground, toggleWidth - 15, active);
        }
        DrawObjectTimeline(c);
        var breakButton = new Rect(breakX, canvas.Y + 4, breakWidth, 29);
        bool canInsertBreak = InsertBreakCandidate() is not null;
        if (breakButton.Contains(mouseX, mouseY) && canInsertBreak) c.Fill(breakButton, Chrome(0x35455A, HoverSurface), 4);
        string breakLabel = L.Get("timeline.insertBreak");
        c.Text(breakLabel, breakButton.X + (breakButton.Width - c.MeasureText(breakLabel, 12)) / 2,
            breakButton.Y + (breakButton.Height - 16) / 2, 12, canInsertBreak ? Foreground : Muted, breakButton.Width - 6);
        hits.Add(new(breakButton, InsertBreakAtPlayhead, canInsertBreak));
        float snapCenterY = canvas.Y + 19, snapTextY = snapCenterY - 7.5f;
        c.Text(L.Get("ui.snap"), snapLeft, snapTextY, 11, Muted, 40);
        snapSlider = new(snapLeft + 40, canvas.Y + 4, 106, 29);
        float sliderStart = snapSlider.X + 7, sliderEnd = snapSlider.Right - 31;
        float snapX = sliderStart + (Array.IndexOf(SnapDivisors, divisor) / (float)(SnapDivisors.Length - 1)) * (sliderEnd - sliderStart);
        c.Line(sliderStart, snapCenterY, sliderEnd, snapCenterY, Accent, 2);
        c.Circle(snapX, snapCenterY, 6, Accent);
        c.Text(L.Get("ui.snapDivisor", divisor), snapSlider.Right - 28, snapTextY, 11, Foreground, 40);
        c.Line(0, canvas.Y + 38, toolbarRight, canvas.Y + 38, Grid);
        if (multiview is { } state) { DrawMultiview(c, state); return; }
        if (IsOsuCanvas) { DrawOsuCanvas(c); return; }
        c.Text(L.Get("ui.timeAxis"), canvas.X + 11, plot.Y - 20, 10, Muted, 43);
        var playfield = Playfield;
        c.Clip(new(plot.X - 16, plot.Y - 22, plot.Width + 32, plot.Height + 22));
        for (int x = 0; x <= 512; x += 128)
        {
            float sx = Screen(new(0, x)).X;
            c.Text(x.ToString(), sx - 9, plot.Y - 20, 10, Muted, 30);
            c.Line(sx, plot.Y, sx, plot.Bottom, x == 256 ? LibrarySettings.CanvasCentreLineColour : LibrarySettings.CanvasGridColour,
                opacity: LibrarySettings.CanvasGridOpacity / 100f);
        }
        if (EffectiveGridSnap)
            for (int x = gridSize; x < 512; x += gridSize)
            {
                // Subdivision lines must not paint over the configured base lines.
                if (x % 128 == 0) continue;
                float sx = Screen(new(0, x)).X;
                c.Line(sx, plot.Y, sx, plot.Bottom, LibrarySettings.CanvasGridColour,
                    opacity: LibrarySettings.CanvasGridOpacity / 100f);
        }
        c.Unclip();
        c.Clip(new(canvas.X, plot.Y, canvas.Width, plot.Height));
        double axisStart = PresentationViewStart, axisEnd = PresentationViewStart + plot.Height / pixelsPerMs;
        var canvasBreaks = DisplayedBreaks();
        for (int i = 0; i < canvasBreaks.Length; i++)
        {
            var period = canvasBreaks[i];
            var limits = BreakTransitionLimits(canvasBreaks, i);
            AxisBand(limits.Before, period.StartMs, 0xF1F1F1, .16f);
            AxisBand(period.EndMs, limits.After, 0xA7CFA1, .20f);
            AxisBand(period.StartMs, period.EndMs, 0x858585, .45f);
        }
        void AxisBand(double from, double to, uint color, float opacity)
        {
            double a = Math.Max(axisStart, from), b = Math.Min(axisEnd, to);
            if (b <= a) return;
            float upper = Screen(new(b, 0)).Y, lower = Screen(new(a, 0)).Y;
            var bounds = new Rect(canvas.X, upper, plot.X - canvas.X, lower - upper);
            c.Fill(bounds, color, 0, opacity);
        }
        List<float> axisLabelRows = [];
        List<(float Y, double Time)> axisLabels = [];
        renderedTiming!.FillGrid(PresentationViewStart, PresentationViewStart + plot.Height / pixelsPerMs, divisor, canvasGrid);
        foreach (var line in canvasGrid)
        {
            double time = line.TimeMs;
            var localTiming = renderedTiming.At(time);
            double step = localTiming.BeatLengthMs / line.Subdivision;
            float y = Screen(new(time, 0)).Y;
            bool beat = line.IsBeat;
            bool bar = line.IsMeasure;
            if (!beat && !line.IsTimingBoundary && step * pixelsPerMs < 7) continue;
            var style = GridStyle(line);
            c.Line(playfield.X, y, playfield.Right, y, style.Color, style.Width, bar ? .65f : .35f);
            if (!line.IsTimingBoundary && beat && (localTiming.BeatLengthMs * pixelsPerMs >= 25 || bar))
                axisLabels.Add((y, time));
        }
        DrawCanvasTimingMarkers(c, axisLabelRows);
        DrawCanvasBookmarks(c, axisLabelRows);
        DrawDiscussionHighlights(c);
        foreach (var label in axisLabels)
        {
            float labelY = Math.Clamp(label.Y - 7, plot.Y, plot.Bottom - 14);
            if (axisLabelRows.Any(row => Math.Abs(row - labelY) < 14)) continue;
            c.Text(Time(label.Time), canvas.X + 3, labelY, 10, Muted, 64);
            axisLabelRows.Add(labelY);
        }
        c.Unclip();
        c.Clip(CanvasRenderBounds);
        DrawCanvasObjects(c, playfield, axisStart, axisEnd);
        float headY = Screen(new(LazerPresentationTime, 0)).Y;
        c.Line(plot.X, headY, plot.Right, headY, MappingPlaybackLineHovered(mouseX, mouseY) || drag == DragKind.PlaybackLine ? 0xFFF0A6u : Gold, 1.5f);
        c.Fill(new(plot.X, headY - 3, 5, 6), Gold);
        DrawLazerCanvasCatcher(c);
        DrawLazerPlayfieldCorners(c);
        c.Unclip();
        DrawPendingAxisTooltip(c);
    }

    private void DrawCanvasObjects(ICanvas c, Rect playfield, double axisStart, double axisEnd)
    {
        foreach (var shower in Document.BananaShowers.Where(item => item.Id != draftBanana))
        {
            var bounds = BananaRectangle(shower);
            if (bounds.Bottom < plot.Y - 8 || bounds.Y > plot.Bottom + 8) continue;
            bool selected = objectSelection.Count == 1 && objectSelection.Contains(shower.Id);
            if (bananaSegments.TryGetValue(shower.Id, out var segments))
            {
                for (int segmentIndex = FirstVisibleBananaSegment(segments, axisStart);
                    segmentIndex < segments.Count && segments[segmentIndex].TimeMs <= axisEnd; segmentIndex++)
                {
                    var part = BananaRectangle(segments[segmentIndex]);
                    if (part.Bottom < plot.Y || part.Y > plot.Bottom) continue;
                    c.Fill(part, selected ? 0x2B291Fu : 0x211F1Bu, opacity: .6f);
                    c.Stroke(part, 0x8C7445u);
                }
            }
            else c.Fill(bounds, selected ? 0x2B291Fu : 0x211F1Bu, opacity: .6f);
            c.Stroke(bounds, selected ? Gold : 0x8C7445u, selected ? 2 : 1);
            if (selected)
            {
                float centerX = playfield.X + playfield.Width / 2;
                c.Circle(centerX, bounds.Y, 7, Background);
                c.Circle(centerX, bounds.Y, 7, Gold, false, 2);
                c.Circle(centerX, bounds.Bottom, 7, Background);
                c.Circle(centerX, bounds.Bottom, 7, Gold, false, 2);
            }
        }
        if (draftBanana != Guid.Empty && Document.BananaShowers.FirstOrDefault(item => item.Id == draftBanana) is { } draft)
        {
            float startY = Screen(new(draft.TimeMs, 256)).Y;
            double cursorTime = EditingPlot.Contains(mouseX, mouseY) ? MapAt(mouseX, mouseY, true).TimeMs : draft.TimeMs;
            float cursorY = Screen(new(Math.Max(draft.TimeMs, cursorTime), 256)).Y;
            c.Fill(new(playfield.X, Math.Min(startY, cursorY), playfield.Width, Math.Abs(startY - cursorY)), 0x29251B, opacity: .6f);
            c.Line(playfield.X, startY, playfield.Right, startY, Gold, 2);
            c.Line(playfield.X, cursorY, playfield.Right, cursorY, Gold, 1);
        }
        DrawSelectionTransform(c, background: true);
        DrawLazerDistanceGuides(c);
        DrawFlowForecast(c, axisStart, axisEnd);
        if (!movementAnalysis) DrawCanvasCatchObjects(c);
        if (showTargets)
        {
            DrawImportedCurves(c, playfield.X, playfield.Width, plot.Bottom, PresentationViewStart, pixelsPerMs,
                PresentationViewStart, PresentationViewStart + plot.Height / pixelsPerMs);
            foreach (var track in Document.Tracks)
            {
                if (ReplacingCorridor(track.Id) || gridTool == GridTool.Curve && track.Id == draftTrack) continue;
                bool selected = IsObjectSelected(track.Id);
                float opacity = selected ? 1 : 0.5f;
                for (int span = 0; span < track.SpanCount; span++)
                {
                    double spanDuration = track.Nodes[^1].TimeMs - track.Nodes[0].TimeMs;
                    double spanStart = track.Nodes[0].TimeMs + span * spanDuration;
                    if (spanStart + spanDuration < PresentationViewStart || spanStart > PresentationViewStart + plot.Height / pixelsPerMs) continue;
                    double DisplayTime(double time) => track.Nodes[0].TimeMs + span * spanDuration
                        + (span % 2 == 0 ? time - track.Nodes[0].TimeMs : track.Nodes[^1].TimeMs - time);
                    for (int s = 0; s < track.Nodes.Count - 1; s++)
                    {
                        double segmentStart = DisplayTime(track.Nodes[s].TimeMs), segmentEnd = DisplayTime(track.Nodes[s + 1].TimeMs);
                        if (Math.Max(segmentStart, segmentEnd) < PresentationViewStart || Math.Min(segmentStart, segmentEnd) > PresentationViewStart + plot.Height / pixelsPerMs) continue;
                        var first = CurveMath.Evaluate(track, s, 0);
                        var previous = Screen(new(DisplayTime(first.TimeMs), first.X));
                        uint segmentColour = CurveMath.SegmentKind(track, s) == CurveKind.Bezier ? Purple : Accent;
                        for (int n = 1; n <= 64; n++)
                        {
                            var value = CurveMath.Evaluate(track, s, n / 64.0);
                            var p = Screen(new(DisplayTime(value.TimeMs), value.X));
                            c.Line(previous.X, previous.Y, p.X, p.Y, segmentColour, selected ? 2.6f : 2, opacity);
                            previous = p;
                        }
                    }
                }
            }
        }
        if (movementAnalysis)
        {
            DrawMovementConnections(c);
            DrawCanvasCatchObjects(c);
            DrawMovementDistanceLabels(c);
        }
        if (showTargets)
        {
            bool controlsActive = SliderControlsActive;
            foreach (var track in Document.Tracks)
            {
                uint color = track.Kind == CurveKind.Bezier ? Purple : Accent;
                if (ReplacingCorridor(track.Id)) continue;
                bool selected = IsObjectSelected(track.Id);
                float opacity = selected ? 1 : 0.5f;
                if (DrawingStroke && track.Id == draftTrack) continue;
                if (selected && LegacyMode && controlsActive)
                {
                    DrawLegacyControls(c, track);
                    continue;
                }
                for (int index = 0; index < track.Nodes.Count; index++)
                {
                    var node = track.Nodes[index];
                    var p = Screen(Point(node));
                    if (selected && controlsActive)
                    {
                        if (index > 0 && CurveMath.SegmentKind(track, index - 1) == CurveKind.Bezier) DrawHandle(PenHandle(track, index, true), DragKind.HandleIn);
                        if (index < track.Nodes.Count - 1 && CurveMath.SegmentKind(track, index) == CurveKind.Bezier
                            || track.Id == draftTrack && tool == Tool.Slider) DrawHandle(PenHandle(track, index, false), DragKind.HandleOut);
                    }
                    if (p.Y < plot.Y - 9 || p.Y > plot.Bottom + 9) continue;
                    bool nodeSelected = anchorSelection.Contains(node.Id);
                    Diamond(c, p.X, p.Y, nodeSelected ? 8 : 5.5f, nodeSelected ? Error : color, opacity);
                    if (nodeSelected) c.Circle(p.X, p.Y, 3, Foreground);
                    void DrawHandle(MapPoint offset, DragKind part)
                    {
                        if (offset == default) return;
                        bool active = selection == node.Id && selectedPart == part;
                        var h = PenHandleScreen(track, index, part == DragKind.HandleIn);
                        c.Line(p.X, p.Y, h.X, h.Y, active ? Foreground : 0x625E7C);
                        c.Circle(h.X, h.Y, active ? 6 : 4.5f, active ? Foreground : Background);
                        c.Circle(h.X, h.Y, active ? 6 : 4.5f, active ? Foreground : Purple, false, 1.5f);
                    }
                }
            }
        }
        DrawSelectionTransform(c, background: false);
        DrawSelectedDistanceTick(c);
        DrawDtbPaths(c);
        DrawSelectedShape(c);
        DrawPlacementGhost(c);
        DrawDrawingGuides(c);
        if (drag == DragKind.Objects && !objectDragTimeline && objectDragSnapPoint is { } snapPoint)
            DrawObjectSnapGuide(c, snapPoint);
        else if (drag == DragKind.None && nudgeSnapGuide is { } guide)
            DrawObjectSnapGuide(c, guide.Point, guide.Target);
    }

    private void DrawCanvasCatchObjects(ICanvas c)
    {
        RefreshSliderSnapLabels();
        if (IsLazerEditing) EnsureLazerCanvasVisuals();
        var playfield = Playfield;
        string comboLabel = L.Get("tools.newComboAbbreviation");
        float comboLabelWidth = 0;
        double margin = CatchSize.FruitRadius(Document.CircleSize) * CanvasObjectWidth / 512 * 1.5 / pixelsPerMs;
        foreach (var item in PatternCanvasObjects(PresentationViewStart - margin, PresentationViewStart + plot.Height / pixelsPerMs + margin))
        {
            float opacity = IsLazerEditing ? LazerCanvasObjectOpacity(item) : 1;
            if (opacity <= 0) continue;
            if (gridResize is { } resize && resize.Removed.Contains(item.SourceId)) continue;
            if (shapeDrag is { Moved: true } edit && aspireFruits.Count > 0
                && (DtbOf(item.SourceId)?.Group == edit.Element.Group || erasePreviewHidden.Contains(item.SourceId))) continue;
            if (ReplacingCorridor(item.SourceId) || gridTool == GridTool.Curve && item.SourceId == draftTrack) continue;
            if (StreamDialogVisible && streamTargets.Contains(item.SourceId)) continue;
            var p = Screen(new(item.TimeMs, item.X));
            float radius = (float)(CatchSize.FruitRadius(Document.CircleSize) * CanvasObjectWidth / 512);
            if (p.Y < plot.Y - radius * 1.5f || p.Y > plot.Bottom + radius * 1.5f) continue;
            bool previewTail = LegacyMode && legacyPreviewValid && item.SourceId == draftTrack
                && SelectedTrack is { } draftSlider && legacyDraft is { Count: > 0 }
                && draftSlider.Nodes[^1].TimeMs > legacyDraft[^1].Point.TimeMs
                && Math.Abs(item.TimeMs - draftSlider.Nodes[^1].TimeMs) < 1;
            if (beatmapOriginals.TryGetValue((item.SourceId, item.EventIndex), out var original))
            {
                var at = Screen(new(original.TimeMs, original.X));
                beatmapOrigins.Add(new(at, p, opacity, IsObjectSelected(item.SourceId),
                    item.Kind is CatchObjectKind.TinyDroplet ? 2 : item.Kind is CatchObjectKind.Droplet ? 2.75f : 3.5f));
            }
            DrawCatchObject(c, item, p.X, p.Y, CanvasObjectWidth, opacity * (previewTail ? .6f : 1), hyperStarts: placementHyperdash,
                animated: IsLazerEditing, presentationTime: LazerPresentationTime, approachRate: Document.ApproachRate);
            if (IsObjectSelected(item.SourceId))
                c.Circle(p.X, p.Y, ObjectRadius(item.Kind) * CanvasObjectWidth / 512 + 3, SelectionHighlightColour, false, 1.5f);
            bool hasNewCombo = item.Kind == CatchObjectKind.Fruit && newComboEvents.Contains((item.SourceId, item.EventIndex));
            if (hasNewCombo)
            {
                if (comboLabelWidth == 0)
                    comboLabelWidth = c.MeasureText(comboLabel, 11);
                float right = p.X + radius + 6;
                float left = p.X - radius - 6 - comboLabelWidth;
                float x = right + comboLabelWidth <= plot.Right || left < plot.X ? right : left;
                uint colour = automaticLabels.Contains((item.SourceId, item.EventIndex))
                    ? LibrarySettings.AutoComboColour : LibrarySettings.ManualComboColour;
                c.Text(comboLabel, x, p.Y - 7, 11, colour, Math.Max(0, plot.Right - x));
            }
            if (item.Kind == CatchObjectKind.Fruit && IsObjectSelected(item.SourceId)
                && sliderSnapLabels.TryGetValue(item.SourceId, out var snapLabels))
            {
                int line = hasNewCombo ? 1 : 0;
                if (item.EventIndex == snapLabels.StartEvent)
                    DrawSliderSnapCaption(c, snapLabels.StartPosition, p.X, p.Y, radius, plot, line++);
                if (item.EventIndex == snapLabels.EndEvent)
                    DrawSliderSnapCaption(c, snapLabels.EndPosition, p.X, p.Y, radius, plot, line);
            }
        }
        DrawBeatmapOrigins(c);
    }

    private void DrawInspector(ICanvas c)
    {
        if (TimingPageVisible) c.Fill(new(rightPanel.X, 122, rightPanel.Width, Math.Max(0, rightPanel.Height - 38)), Panel);
        c.Fill(new(0, 84, CanvasToolbarBounds.X, 38), Panel);
        c.Fill(WorkspaceStatsBounds, Panel);
        c.Line(CanvasToolbarBounds.X, 84, CanvasToolbarBounds.X, 122, Grid);
        c.Line(WorkspaceStatsBounds.X, 84, WorkspaceStatsBounds.X, 122, Grid);
        c.Line(0, 122, width, 122, Grid);
        float rowY = 95;
        Button(c, WorkspaceSelectorBounds, L.Get(HitsoundingPageVisible ? "hitsounding.panel" : TimingPageVisible ? "timing.panel" : "timing.detailsPanel") + " ▾", () => panelMenuOpen = !panelMenuOpen);
        BpmMultiplierBounds = default;
        float statX = WorkspaceStatsBounds.X + 12;
        if (ShowSliderBpm)
        {
            DrawBpmControl(c, new(statX - 6, 87, 184, 30), null);
            if (WorkspaceStatsWidth < 398) return;
            statX += 190;
        }
        c.Text($"{L.Get("ui.ar")} {Number(Document.ApproachRate)}", statX, rowY, 12, Muted, 48);
        c.Text($"{L.Get("ui.cs")} {Number(Document.CircleSize)}", statX + 50, rowY, 12, Muted, 48);
        c.Text($"{L.Get("ui.dpb")} {Number(Document.DistancePerBeat)}px", statX + 100, rowY, 12, Muted,
            Math.Max(0, width - statX - 108));
    }

    private (CurveTrack Track, Anchor Node) ResolveAnchor(Guid trackId, Guid nodeId)
    {
        var track = Document.Tracks.First(t => t.Id == trackId);
        return (track, track.Nodes.First(n => n.Id == nodeId));
    }

    private void MoveAnchor(Guid trackId, Guid nodeId, double? time, double? x)
    {
        var (track, node) = ResolveAnchor(trackId, nodeId);
        if (!CurveMath.TryMoveAnchor(track, node.Id, time ?? node.TimeMs, x ?? node.X, out var error)) throw new ArgumentException(error);
    }

    private void SetHandle(Guid trackId, Guid nodeId, bool incoming, double? time, double? x)
    {
        var (track, node) = ResolveAnchor(trackId, nodeId);
        var current = PenHandle(track, track.Nodes.IndexOf(node), incoming);
        var offset = new MapPoint(time ?? current.TimeMs, x ?? current.X);
        if (offset == current) return;
        ControlCurveEditing.ConvertToPen(track, track.Nodes.IndexOf(node) - (incoming ? 1 : 0));
        if (!CurveMath.TryMoveHandle(track, node.Id, incoming, offset, out var error)) throw new ArgumentException(error);
    }

    private void DrawPreview(ICanvas c, Rect r)
    {
        string stars = L.Get("preview.stars", PreviewStarRating);
        float starWidth = c.MeasureText(stars, 10), indicatorWidth = 14;
        float starX = r.Right - starWidth - indicatorWidth;
        c.Text(L.Get("ui.previewStats", Number(PreviewApproachRate), Number(PreviewCircleSize), PreviewModName), r.X, r.Y + 23, 10, Foreground, Math.Max(0, starX - r.X - 8));
        c.Text(stars, starX, r.Y + 23, 10, Foreground, starWidth);
        if (CurrentStarRatingRefreshing) DrawRatingSpinner(c, r.Right - 5, r.Y + 30);
        else if (CurrentStarRatingFailed) c.Text("!", r.Right - 10, r.Y + 23, 10, Error, 10, true);
        DrawPreviewMods(c, r);
        DrawPreviewDisplayModes(c, r);
        float optionsHeight = 187;
        Rect stage = new(r.X, r.Y + optionsHeight, r.Width, Math.Max(12, r.Height - optionsHeight - 6));
        if (previewDisplayMode != 2)
        {
            float aspect = previewDisplayMode == 0 ? 4f / 3 : 16f / 9;
            float viewHeight = Math.Min(stage.Height, stage.Width / aspect);
            stage = new(stage.X + (stage.Width - viewHeight * aspect) / 2, stage.Y + (stage.Height - viewHeight) / 2, viewHeight * aspect, viewHeight);
        }
        PreviewViewport = stage;
        c.Fill(stage, Chrome(0x151A22, Background));
        DrawBeatmapBackground(c, stage, LibrarySettings.BackgroundDim / 100f);
        if (previewDisplayMode == 2) c.Stroke(stage, Grid);
        c.Clip(stage);
        float referenceWidth = Math.Max(1, stage.Width - 18);
        float referenceHeight = referenceWidth * .75f;
        float referenceTop = stage.Bottom - 6 - referenceHeight;
        float fieldWidth = previewDisplayMode == 2 ? referenceWidth * .8f : stage.Height * (1024f / 768) * .8f;
        float fieldLeft = stage.X + (stage.Width - fieldWidth) / 2;
        // Legacy's playable top is 15% of 768; the plate is at Y=340 in its 512-wide field.
        float catchY = previewDisplayMode == 2 ? referenceTop + referenceHeight * .15f + (float)CatchScrollTiming.CatchY * fieldWidth / 512
            : stage.Y + stage.Height * .15f + (float)CatchScrollTiming.CatchY * fieldWidth / 512;
        // Fit extends visibility above the complete legacy 4:3 reference view, including its catcher area.
        if (previewDisplayMode == 2)
            c.Stroke(new(stage.X + 9, referenceTop, referenceWidth, referenceHeight), Chrome(0x2B3442, Grid));
        double scrollSpeed = CatchScrollTiming.PixelsPerMs(PreviewApproachRate, fieldWidth);
        double visibleAhead = (catchY - stage.Y + CatchSize.FruitDiameter(PreviewCircleSize) * fieldWidth / 512 * 1.2) / scrollSpeed;
        if (!HiddenMod) DrawPreviewPlate(c, fieldLeft, fieldWidth, catchY);
        DrawPreviewCatcher(c, fieldLeft, fieldWidth, catchY);
        foreach (var item in PreviewObjectsInRange(LazerPresentationTime, LazerPresentationTime + visibleAhead))
        {
            double remaining = item.TimeMs - LazerPresentationTime;
            if (remaining < 0) continue;
            float y = catchY - (float)(remaining * scrollSpeed);
            DrawCatchObject(c, item, fieldLeft + (float)(item.X / 512) * fieldWidth, y, fieldWidth, opacity: HiddenMod ? CatchModRules.HiddenOpacity(remaining, PreviewApproachRate) : 1, circleSize: PreviewCircleSize, hyperStarts: previewHyperdash, animated: true);
        }
        c.Unclip();
        DrawStoryboardOverlay(c, stage, LibrarySettings.BackgroundDim / 100f);
        if (FlashlightMod) DrawCatchFlashlight(c, stage, fieldLeft + (float)PreviewCatcherX * fieldWidth / 512, catchY, fieldWidth, PreviewComboAt(LazerPresentationTime), LazerPresentationTime, false);
    }

    private void DrawKiaiBadge(ICanvas c)
    {
        int low = 0, high = kiaiTransitions.Length;
        while (low < high)
        {
            int middle = low + (high - low) / 2;
            if (kiaiTransitions[middle].TimeMs <= playhead) low = middle + 1; else high = middle;
        }
        int index = low - 1;
        if (index < 0 || !kiaiTransitions[index].Active) return;

        var timing = renderedTiming!.At(playhead);
        double beatLength = timing.BeatLengthMs;
        if (!double.IsFinite(beatLength) || beatLength <= 0) return;
        double beatStart = timing.OffsetMs + Math.Floor((playhead - timing.OffsetMs) / beatLength) * beatLength;
        double lastPulse = Math.Max(kiaiTransitions[index].TimeMs, beatStart);
        float phase = (float)Math.Clamp((playhead - lastPulse) / beatLength, 0, 1);
        float pulse = (1 - phase) * (1 - phase);
        var badge = MultiviewVisible ? new Rect(canvas.X + 2, plot.Y - 25, plot.X - canvas.X - 6, 28)
            : new Rect(plot.X + 10, plot.Y + 10, 88, 28);
        c.Fill(badge, Chrome(0x182430, Panel), 14, .92f);
        c.Fill(badge, 0xD89532, 14, .08f + .29f * pulse);
        c.Stroke(badge, Blend(0xF5BB62, 0x526070, .3f + .7f * pulse), 1.3f, 14);
        c.Circle(badge.X + (MultiviewVisible ? 11 : 15), badge.Y + 14, 4, 0xFFD174, true, 1, .45f + .55f * pulse);
        float inset = MultiviewVisible ? 20 : 27;
        c.Text(L.Get("timeline.kiaiIndicator"), badge.X + inset, badge.Y + 5, 13,
            Chrome(Blend(0xFFF0D4, 0xA1A9AC, .35f + .65f * pulse), Foreground), badge.Width - inset - 4);

        static uint Blend(uint bright, uint dim, float amount)
        {
            uint Channel(int shift) => (uint)(((bright >> shift) & 255) * amount + ((dim >> shift) & 255) * (1 - amount));
            return Channel(16) << 16 | Channel(8) << 8 | Channel(0);
        }
    }

    private void DrawTransport(ICanvas c)
    {
        TimeDisplayBounds = TestplayButtonBounds = default;
        if (OverviewTimelineCollapsed) return;
        float top = TransportTop;
        c.Fill(new(0, top, width, height - 28 - top), Chrome(0x20252E, Panel));
        c.Line(0, top, width, top, Grid);
        float scale = TransportScale;
        float timeY = overview.Y + (overview.Height - 20 * scale) / 2;
        TimeDisplayBounds = new(16, overview.Y + (overview.Height - 38 * scale) / 2, 252, 38 * scale);
        if (TimeDisplayBounds.Contains(mouseX, mouseY)) c.Fill(TimeDisplayBounds, Surface, 4);
        string currentTime = Time(LazerPresentationTime);
        c.Text(currentTime, 20, timeY, 17 * scale, Foreground, 83 * scale, true);
        float durationX = 20 + 85 * scale;
        c.Text("/ " + (AudioLoading ? "--:--:---" : Time(TimelineDurationMs)), durationX, timeY, 17 * scale, Muted,
            Math.Max(0, TimeDisplayBounds.Right - 72 - durationX));
        double progress = TimelineDurationMs > 0 ? Math.Clamp(LazerPresentationTime / TimelineDurationMs, 0, 1) * 100 : 0;
        c.Text(AudioLoading ? "--.-%" : progress.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + "%",
            TimeDisplayBounds.Right - 64, timeY, 17 * scale, Muted, 64);
        hits.Add(new(TimeDisplayBounds, OpenTimeJump, true));
        if (TimeDisplayBounds.Contains(mouseX, mouseY) && !TimeJumpVisible)
            c.Text(L.Get("timeJump.title"), 20, top - 20, 12, Foreground, 200);
        if (!AudioReady) c.Text(AudioNotice, 16, height - 39, 10, Gold, 192);
        DrawTransportControls(c);
        c.Fill(overview, Chrome(0x141922, Background), 4);
        if (AudioLoading) return;
        const float timelineMarkerOpacity = .8f;
        float TimelineX(double time) => overview.X + (float)(Math.Clamp(time, 0, TimelineDurationMs) / TimelineDurationMs) * overview.Width;
        var timing = displayedTiming;
        float centerY = overview.Y + overview.Height / 2;
        c.Line(overview.X, centerY, overview.Right, centerY, Chrome(0xA0A0A0, Muted), 1, timelineMarkerOpacity);
        float spanHeight = Math.Min(12, overview.Height * .6f);
        float spanY = centerY - spanHeight / 2;
        double? kiaiStart = null;
        foreach (var transition in kiaiTransitions)
        {
            if (transition.Active && kiaiStart is null) kiaiStart = transition.TimeMs;
            else if (!transition.Active && kiaiStart is double start)
            {
                DrawSpan(start, transition.TimeMs, 0xD89532);
                kiaiStart = null;
            }
        }
        if (kiaiStart is double finalStart) DrawSpan(finalStart, TimelineDurationMs, 0xD89532);
        foreach (var period in DisplayedBreaks())
            DrawSpan(period.StartMs, period.EndMs, 0xBCB1AE);
        if (drag == DragKind.Break)
        {
            float x1 = TimelineX(breakStartMs), x2 = Math.Clamp(mouseX, overview.X, overview.Right);
            c.Fill(new(Math.Min(x1, x2), spanY, Math.Abs(x2 - x1), spanHeight), 0xBCB1AE, 0, timelineMarkerOpacity);
        }
        void DrawSpan(double start, double end, uint color)
        {
            float x1 = TimelineX(start), x2 = TimelineX(end);
            if (end > start && end > 0 && start < TimelineDurationMs)
                c.Fill(new(Math.Min(x1, overview.Right - 2), spanY, Math.Max(2, x2 - x1), spanHeight), color, 0, timelineMarkerOpacity);
        }
        DrawTimelinePreviewMarker(c, overview, 0, TimelineDurationMs);
        for (int i = 0; i < timing.Length; i++)
        {
            var point = timing[i];
            if (point.TimeMs < 0 || point.TimeMs > TimelineDurationMs) continue;
            float x = TimelineX(point.TimeMs);
            DrawTimingMarker(c, point, x, overview.Y + 2, centerY, timelineMarkerOpacity);
        }
        double visibleStart = Math.Clamp(PresentationViewStart, 0, TimelineDurationMs);
        double visibleEnd = Math.Clamp(PresentationViewStart + plot.Height / pixelsPerMs, visibleStart, TimelineDurationMs);
        float viewX = overview.X + (float)(visibleStart / TimelineDurationMs) * overview.Width;
        float viewWidth = (float)((visibleEnd - visibleStart) / TimelineDurationMs) * overview.Width;
        c.Stroke(new(viewX, overview.Y + 1, viewWidth, overview.Height - 2), Chrome(0x71849A, Muted), 1, 3);
        float headX = IsLazerEditing ? TimelineX(LazerPresentationTime) : TimelineHeadX;
        c.Line(headX, overview.Y - 3, headX, overview.Bottom + 2, Chrome(0xFFFFFF, Foreground), 2);
        c.Fill(new(headX - 2, overview.Y - 5, 4, 6), Chrome(0xFFFFFF, Foreground));
        DrawBookmarkIntervals(c);
        DrawTimelineBookmarks(c, overview, 0, TimelineDurationMs);
        DrawCollaborationLocks(c, overview, 0, TimelineDurationMs);
        DrawBookmarkToolbar(c);
    }

    private void DrawStatus(ICanvas c)
    {
        c.Fill(new(0, height - 28, width, 28), Chrome(0x171C23, Background));
        c.Circle(13, height - 14, 3, IsDirty ? Gold : Accent);
        string notice = workspaceSaveTask is not null || difficultySaveTask is not null ? L.Get("files.saving") : SynchronizationBusy ? L.Get(syncCommitTask is not null ? "sync.applying" : "sync.checking")
            : deferredConversion ? L.Get("editor.status.convertingSlider") : conversion?.Diagnostics.FirstOrDefault() ?? StatusMessage;
        float speedLabelX = DrawPlaybackSpeedSelector(c);
        float noticeRight = speedLabelX;
        if (multiview is { } state) notice = MultiStatus(state, notice);
        else if (fullSyncBackup is { } backup && WorkspaceSession?.Directory == backup.Directory)
        {
            noticeRight -= 218;
            Button(c, new(noticeRight, height - 25, 210, 22), L.Get("sync.restoreFullBackup"),
                () => ShowVersionHistory(backup.Version.Path, backup.DifficultyId), enabled: !SynchronizationBusy && !DiscardConfirmationVisible);
        }
        bool operationError = statusIsError && notice == StatusMessage;
        c.Text(notice, 25, height - 21, 11, operationError || !SynchronizationBusy && conversion?.Diagnostics.Count > 0 ? Error : Muted,
            Math.Max(0, noticeRight - 33), bold: operationError);
        DrawVolumeButton(c);
    }

    private Rect MenuBounds { get; set; }
    private int menuHitStart;
    private bool gridLevelMenuOpen;
    private Rect gridLevelMenuBounds;

    private void DrawMenu(ICanvas c)
    {
        menuHitStart = hits.Count;
        var items = new List<(string Label, Action Action, bool Enabled, bool Active, bool Separator, bool Heading, bool KeepOpen)>();
        if (MultiviewVisible && menu == 0)
        {
            Item(ShortcutMenuLabel(L.Get("ui.saveMenu"), "save"), SaveMultiview);
            Item(L.Get("library.back"), ShowLibrary);
            Item(L.Get("ui.exitMenu"), () => RequestClose?.Invoke());
        }
        else if (menu == 0)
        {
            Item(L.Get("project.new"), () => RequestNewProject?.Invoke());
            Item(L.Get("difficulty.templateTab"), OpenMapTemplates);
            Item(ShortcutMenuLabel(L.Get("ui.openMenu"), "open"), () => RequestOpen?.Invoke());
            Item(ShortcutMenuLabel(L.Get("ui.saveMenu"), "save"), () => RequestSave?.Invoke());
            Item(ShortcutMenuLabel(L.Get("ui.exportMenu"), "export"), () => RequestExport?.Invoke());
            Item(L.Get("library.exportOsz"), () => RequestOszExport?.Invoke());
            Item(L.Get("faz.export"), () => ShowFazExportChoice());
            Item(L.Get("fad.export"), () => RequestFadExport?.Invoke(activeDifficulty));
            Item(L.Get("project.import"), () => RequestImportDifficulty?.Invoke());
            Item(L.Get("ui.exitMenu"), () => RequestClose?.Invoke());
        }
        else if (menu == 3)
        {
            Item(L.Get("project.add"), ShowAddDifficulty);
            Item(L.Get("project.import"), () => RequestImportDifficulty?.Invoke());
        }
        else if (menu == 1)
        {
            Item(ShortcutMenuLabel(L.Get("ui.undoMenu"), "undo"), Undo, CanUndo);
            Item(ShortcutMenuLabel(L.Get("ui.redoMenu"), "redo"), Redo, CanRedo);
            Item(L.Get("history.menu"), ShowVersionHistory, !MultiviewVisible && WorkspaceSession is not null);
            Item(ShortcutMenuLabel(L.Get("history.revertSave") + "  Ctrl+L", "rollback"), RequestPreviousSave, !MultiviewVisible && WorkspaceSession is not null && !VersionHistoryBusy);
            Item(L.Get("history.togglePointCurve"), TogglePointCurve, SelectedTrack is not null && anchorSelection.Count == 1 && draftTrack == Guid.Empty && !notesLocked);
            Item(ShortcutMenuLabel(L.Get("ui.deleteMenu"), "delete"), DeleteSelection, selection != Guid.Empty);
            Item(ShortcutMenuLabel(L.Get("editor.command.reverseSelection") + "  Ctrl+G", "reverse"), ReverseSelection, CanCopyObjects && !notesLocked);
            Item(ShortcutMenuLabel(L.Get("rotation.title") + "  Ctrl+Shift+R", "rotate"), OpenRotation, CanCopyObjects && !notesLocked);
            Item(L.Get("editor.command.reversePath"), ReverseSelectedPath, SelectedTrack is not null && ClipboardInteractionReady && !notesLocked);
            Item(L.Get("ui.splitMenu"), SplitSelected, SelectedTrack is not null && draftTrack == Guid.Empty);
            Item(ShortcutMenuLabel(L.Get("ui.cutMenu"), "cut"), () => CutSelection(), CanCopyObjects || HasMultiviewSelection);
            Item(ShortcutMenuLabel(L.Get("ui.copyMenu"), "copy"), () => CopySelection(), CanCopySelection || CanCopyTimestamp);
            Item(ShortcutMenuLabel(L.Get("ui.pasteMenu"), "paste"), RequestClipboardPaste, ClipboardInteractionReady && (CanPasteSelection || RequestPasteObjects is not null));
            if (CanEditBananas) Item(ShortcutMenuLabel(L.Get("bananaEdit.title") + "  Ctrl+F", "bananaEdit"), OpenBananaEdit, !notesLocked);
            Item(ShortcutMenuLabel(L.Get(SelectedStreamsOnly ? "conversion.editMenu" : "conversion.menu"), "pattern"), ShowPatternDock, CanConvertStream && !notesLocked);
            if (SelectedStreamsOnly) Item(L.Get("stream.convertBack"), ConvertStreamsBack, ClipboardInteractionReady && !notesLocked);
            Item(L.Get("sliderBatch.menu"), ConvertAllSliders, Document.ImportedSliders.Count > 0 && !SliderConversionBusy);
            Item(L.Get("randomize.title"), ShowRandomDock, ClipboardInteractionReady);
            if (BeatmapRandomizer.IsAvailable) Item(L.Get("beatmapRandomizer.title"), ShowBeatmapRandomizer, ClipboardInteractionReady);
            Item(L.Get("slider.clearInternalNodes"), ClearSliderNodes, CanClearSliderNodes);
            Item(L.Get("aimod.title"), ShowAimod, ClipboardInteractionReady);
            Item(L.Get("mv.title"), ShowMapsetVerifier, !EditingExternal && ClipboardInteractionReady);
        }
        else if (menu == 5)
        {
            Heading(L.Get("dock.arrangement"));
            Item("✓ " + L.Get("dock.defaultLayout"), () => { }, false, true);
            Item(L.Get("dock.resetLayout"), ResetDockLayout, !TimingPageVisible);
            Separator();
            Heading(L.Get("dock.panels"));
            foreach (var panel in AvailableDockPanels)
            {
                bool exists = DockPanelExists(panel);
                Item((exists ? "✓ " : "") + DockTitle(panel), () =>
                {
                    if (DockPanelExists(panel)) RemoveDockPanel(panel);
                    else AddDockPanel(panel, panel == DockPanel.MovementStrain);
                }, !TimingPageVisible, exists);
            }
        }
        else if (menu == 4)
        {
            Item(L.Get("timing.signature"), () => gridLevelMenuOpen = true);
            Item(L.Get("timing.metronome"), () => { metronomeEnabled = !metronomeEnabled; ResetHitsounds(); }, active: metronomeEnabled);
            Separator();
            Item(ShortcutMenuLabel(L.Get("timing.addRed"), "addRed"), () => AddTimingPoint(false));
            Item(ShortcutMenuLabel(L.Get("timing.addGreen"), "addGreen"), () => AddTimingPoint(true));
            Item(L.Get("timing.reset"), () => OpenTimingCommand("reset"));
            Item(ShortcutMenuLabel(L.Get("timing.delete"), "deleteTiming"), DeleteCurrentTiming);
            Item(L.Get("timing.resnap"), () => ResnapTimingSection(false));
            Separator();
            Item(L.Get("timing.setup"), OpenTimingSetup);
            Item(L.Get("copier.title"), OpenHitsoundCopier);
            Separator();
            Item(L.Get("timing.resnapAll"), () => ResnapTimingSection(true));
            Item(L.Get("timing.resnapAllGreens"), () => ResnapGreenLines(selectedOnly: false));
            Item(L.Get("timing.move"), () => OpenTimingCommand("move"));
            Item(L.Get("timing.recalculate"), () => Edit(L.Get("timing.recalculate"), () => TimingEditing.ResnapLengths(Document, divisor)));
            Item(L.Get("timing.deleteAll"), () => OpenTimingCommand("deleteAll"));
            Separator();
            Item(L.Get("timeline.setPreviewPoint"), () => Edit(L.Get("timeline.setPreviewPoint"), () =>
                SongSetup.Set(Document, "General", "PreviewTime",
                    ((int)Math.Clamp(Math.Round(playhead), 0, int.MaxValue)).ToString(System.Globalization.CultureInfo.InvariantCulture))));
        }
        else
        {
            Item(L.Get("ui.gridLevel", L.Get("ui.grid" + gridSize)), () => gridLevelMenuOpen = true);
            Item(L.Get("ui.gridSnap"), () => gridSnap = !gridSnap, enabled: !UsesSpeedDistanceSnap, active: !UsesSpeedDistanceSnap && gridSnap);
            Item(L.Get("ui.anchorSnap"), () => anchorSnap = !anchorSnap, active: anchorSnap);
            Separator();
            Item(L.Get("ui.resetView"), ResetView);
            Item(L.Get("ui.follow"), FollowPlayhead);
            Separator();
            Item(L.Get("ui.sliderPathCurves"), () => showTargets = !showTargets, active: showTargets);
            Item((LibrarySettings.ForceBackgroundDim ? "✓ " : "") + L.Get("settings.forceBackgroundDim"), () =>
            {
                LibrarySettings.ForceBackgroundDim = !LibrarySettings.ForceBackgroundDim;
                RequestViewPreference?.Invoke();
            }, active: LibrarySettings.ForceBackgroundDim, keepOpen: true);
            Item((LibrarySettings.EnableVideoStoryboard ? "✓ " : "") + L.Get("settings.enableVideoStoryboard"),
                ToggleVideoStoryboard, active: LibrarySettings.EnableVideoStoryboard, keepOpen: true);
            Item(L.Get("volume.title"), OpenVolumePopover);
            Separator();
            Item(L.Get("movement.analysis"), () => movementAnalysis = !movementAnalysis, active: movementAnalysis);
            Item(L.Get("movement.includeTiny"), () => movementIncludeTinyDroplets = !movementIncludeTinyDroplets, active: movementIncludeTinyDroplets);
            Separator();
            Item(L.Get(IsLazerEditing ? "timing.pageLazer" : "timing.page"), () => ShowTimingPage(true), !MultiviewVisible);
            Item(L.Get("timing.setup"), OpenTimingSetup, !MultiviewVisible);
            Separator();
            Item(L.Get("recording.title"), OpenRecording, !MultiviewVisible && !AudioLoading && !deferredConversion);
        }
        float x = menu == 3 ? Math.Min(difficultyAddButton.X, width - 288) : HeaderMenuBounds(menu).X;
        float top = menu == 3 ? difficultyAddButton.Bottom + 4 : 38;
        float rowHeight = menu is 2 or 4 or 5 ? Math.Clamp((height - top - 15 - 10 * items.Count(i => i.Separator))
            / items.Count(i => !i.Separator), 22, 34) : 34;
        MenuBounds = new(x, top, 282, 11 + items.Sum(item => item.Separator ? 10 : rowHeight));
        var rect = MenuBounds;
        var gridRow = new Rect(rect.X + 6, rect.Y + 7, rect.Width - 12, rowHeight - 3);
        gridLevelMenuBounds = new(rect.Right, gridRow.Y - 7, menu == 4 ? 240 : 160, menu == 4 ? 79 : 147);
        var gridBridge = new Rect(gridRow.X, gridRow.Y, rect.Right - gridRow.X, gridRow.Height);
        gridLevelMenuOpen = (menu == 2 || menu == 4) && (gridRow.Contains(mouseX, mouseY)
            || gridLevelMenuOpen && (gridBridge.Contains(mouseX, mouseY) || gridLevelMenuBounds.Contains(mouseX, mouseY)));
        c.Fill(new(rect.X + 3, rect.Y + 4, rect.Width, rect.Height), 0x11151B, 5);
        c.Fill(rect, Surface, 5); c.Stroke(rect, Grid, 1, 5);
        float y = rect.Y + 7;
        foreach (var item in items)
        {
            if (item.Separator)
            {
                c.Line(rect.X + 9, y + 3, rect.Right - 9, y + 3, Grid);
                y += 10;
                continue;
            }
            if (item.Heading)
            {
                c.Text(item.Label, rect.X + 15, y + (rowHeight - 18) / 2, 12, Foreground, rect.Width - 30, true);
                y += rowHeight;
                continue;
            }
            bool submenu = (menu == 2 || menu == 4) && y == rect.Y + 7;
            Button(c, new(rect.X + 6, y, rect.Width - 12, rowHeight - 3), item.Label,
                () => { if (!submenu && !item.KeepOpen) menu = -1; item.Action(); }, item.Active || submenu && gridLevelMenuOpen, item.Enabled);
            if (submenu)
            {
                c.Line(rect.Right - 19, y + 11, rect.Right - 14, y + 16, Foreground);
                c.Line(rect.Right - 14, y + 16, rect.Right - 19, y + 21, Foreground);
            }
            y += rowHeight;
        }
        if (gridLevelMenuOpen)
        {
            var child = gridLevelMenuBounds;
            c.Fill(new(child.X + 3, child.Y + 4, child.Width, child.Height), 0x11151B, 5);
            c.Fill(child, Surface, 5); c.Stroke(child, Grid, 1, 5);
            float childY = child.Y + 7;
            int currentGridLevel = menu == 4 ? SnapTiming().At(playhead).Meter : gridSize;
            foreach (int size in menu == 4 ? new[] { 4, 3 } : new[] { 4, 8, 16, 32 })
            {
                Button(c, new(child.X + 6, childY, child.Width - 12, 31), menu == 4 ? L.Get($"timing.meter{size}") : L.Get("ui.grid" + size),
                    () => { if (menu == 4) ChangeCurrentRed("meter", size); else gridSize = size; gridLevelMenuOpen = false; menu = -1; }, size == currentGridLevel);
                if (size == currentGridLevel)
                {
                    c.Line(child.Right - 27, childY + 16, child.Right - 23, childY + 20, Foreground, 2);
                    c.Line(child.Right - 23, childY + 20, child.Right - 16, childY + 11, Foreground, 2);
                }
                childY += 34;
            }
        }
        void Item(string label, Action action, bool enabled = true, bool active = false, bool keepOpen = false)
            => items.Add((label, action, enabled, active, false, false, keepOpen));
        void Heading(string label) => items.Add((label, () => { }, false, false, false, true, false));
        void Separator() => items.Add(("", () => { }, false, false, true, false, false));
    }

    private void PrepareCanvasToggleText(ICanvas c, bool compact, float buttonWidth)
    {
        var key = (L.Language, compact, buttonWidth, c.GetType());
        if (canvasToggleTextKey == key) return;
        canvasToggleTextKey = key;
        string[] keys = ["ui.sliderPathCurves", "ui.selectionRect", "movement.analysis"];
        float size = compact ? 11 : 12, available = buttonWidth - 15;
        for (int index = 0; index < keys.Length; index++)
        {
            string label = L.Get(keys[index]);
            canvasToggleText[index] = (label, null, size);
            if (c.MeasureText(label, size, true) <= available) continue;
            canvasToggleText[index] = (label, null, 10);
            if (c.MeasureText(label, 10, true) <= available) continue;
            int bestSplit = 0;
            float bestWidth = float.PositiveInfinity;
            bool bestAtSpace = false;
            foreach (int split in System.Globalization.StringInfo.ParseCombiningCharacters(label).Skip(1))
            {
                string first = label[..split].TrimEnd(' ', '\u200B'), second = label[split..].TrimStart(' ', '\u200B');
                if (first.Length == 0 || second.Length == 0) continue;
                float widest = Math.Max(c.MeasureText(first, 10, true), c.MeasureText(second, 10, true));
                bool atSpace = char.IsWhiteSpace(label[split - 1]) || char.IsWhiteSpace(label[split])
                    || label[split - 1] == '\u200B' || label[split] == '\u200B';
                if (widest > available || bestAtSpace && !atSpace || bestAtSpace == atSpace && widest >= bestWidth) continue;
                bestSplit = split; bestWidth = widest; bestAtSpace = atSpace;
            }
            if (bestSplit > 0)
                canvasToggleText[index] = (label[..bestSplit].TrimEnd(' ', '\u200B'), label[bestSplit..].TrimStart(' ', '\u200B'), 10);
        }
    }

    private void Button(ICanvas c, Rect r, string label, Action action, bool active = false, bool enabled = true, float fontSize = 12, bool? bold = null, float textPadding = 9, float textRightPadding = 6)
    {
        if (drawingDockContent) { c.Fill(r, Surface, 4); c.Stroke(r, Grid, radius: 4); }
        bool textBold = bold ?? active;
        bool hover = enabled && contextItems.Count == 0 && r.Contains(mouseX, mouseY);
        if (hover) c.Fill(r, active ? Chrome(0x3A6260, SelectedHoverSurface) : Chrome(0x3D495A, HoverSurface), 4);
        else if (active) c.Fill(r, Chrome(0x31494B, SelectedSurface), 4);
        if (hover) c.Stroke(r, Chrome(0x71849A, Muted), 1, 4);
        if (active) c.Stroke(r, Chrome(0x477E7B, Accent), 1, 4);
        uint color = !enabled ? Chrome(0x5B6777, Muted) : active ? Accent : Foreground;
        int shortcut = label.IndexOf("  ", StringComparison.Ordinal);
        if (label == "×")
        {
            float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
            c.Line(cx - 3, cy - 3, cx + 3, cy + 3, color, 1.2f);
            c.Line(cx - 3, cy + 3, cx + 3, cy - 3, color, 1.2f);
        }
        else if (shortcut >= 0)
        {
            string key = label[(shortcut + 2)..].Trim();
            float keyWidth = c.MeasureText(key, fontSize, textBold);
            c.Text(label[..shortcut], r.X + textPadding, r.Y + (r.Height - fontSize - 4) / 2, fontSize, color, Math.Max(0, r.Width - keyWidth - 36), textBold);
            c.Text(key, r.Right - textPadding - keyWidth, r.Y + (r.Height - fontSize - 4) / 2, fontSize, color, keyWidth + 1, textBold);
        }
        else c.Text(label, r.X + textPadding, r.Y + (r.Height - fontSize - 4) / 2, fontSize, color, r.Width - textPadding - textRightPadding, textBold);
        hits.Add(new(r, action, enabled));
    }

    private void ToggleSwitch(ICanvas c, Rect r, string label, bool value, Action action)
    {
        if (contextItems.Count == 0 && r.Contains(mouseX, mouseY)) c.Fill(r, Chrome(0x303A46, HoverSurface), 5);
        c.Text(label, r.X + 10, r.Y + (r.Height - 17) / 2, 13, Foreground, r.Width - 82);
        var track = new Rect(r.Right - 58, r.Y + (r.Height - 24) / 2, 46, 24);
        c.Fill(track, value ? Chrome(0x417D77, Accent) : Chrome(0x46515F, Grid), 12);
        c.Circle(track.X + (value ? 34 : 12), track.Y + 12, 9, 0xF0F3F6);
        hits.Add(new(r, action, true));
    }

    private void Badge(ICanvas c, Rect r, string label, uint color)
    {
        c.Fill(r, Chrome(0x2B323B, Surface), 4);
        c.Text(label, r.X + 8, r.Y + 5, 11, color, r.Width - 12);
    }

    private void Field(ICanvas c, float x, ref float y, float w, string label, double value, Action<double> apply, float labelWidth = 75)
    {
        if (labelWidth > 0) c.Text(label, x, y + 8, 11, Muted, labelWidth - 6);
        var r = new Rect(x + labelWidth, y, w - labelWidth, 30);
        int index = fields.Count;
        bool focused = editField == index;
        bool timestamp = label == L.Get("ui.timeField") || label == L.Get("ui.startTimeField") || label == L.Get("ui.endTimeField");
        c.Fill(r, focused ? Chrome(0x273638, SelectedSurface) : Chrome(0x151B24, Background), 3);
        c.Stroke(r, focused ? (fieldError.Length > 0 ? Error : Accent) : r.Contains(mouseX, mouseY) ? Chrome(0x67758B, Muted) : Grid, 1, 3);
        DrawInputText(c, new(r.X + 9, r.Y + 7, r.Width - 18, 18), focused ? editBuffer : timestamp ? Time(value) : Number(value), 12, focused, "numeric:" + index);
        fields.Add(new(r, label, value, apply, timestamp));
        y += 37;
    }

    private static void Diamond(ICanvas c, float x, float y, float size, uint color, float opacity = 1)
    {
        c.Line(x, y - size, x + size, y, color, 2, opacity);
        c.Line(x + size, y, x, y + size, color, 2, opacity);
        c.Line(x, y + size, x - size, y, color, 2, opacity);
        c.Line(x - size, y, x, y - size, color, 2, opacity);
    }
}
