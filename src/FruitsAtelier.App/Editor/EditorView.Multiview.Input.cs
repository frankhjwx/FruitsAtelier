using FruitsAtelier.Core;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private MultiviewState? MultiviewInput => MultiviewVisible && DockContentInputAvailable && !SettingsOwnsInput ? multiview : null;

    private bool MultiControlsAvailable => drag == DragKind.None && !RatingEditInProgress && !history.HasActiveTransaction
        && !LegacyDropletRefreshBusy && workspaceSaveTask is null && difficultySaveTask is null && galleryDropTask is null;

    private bool OutsideActiveLane(MultiviewState state, float x, float y) =>
        x >= plot.X && x <= plot.Right && y >= plot.Y - 24 && y <= plot.Bottom && !state.Active.Area.Contains(x, y);

    private static MultiLane? LaneAt(MultiviewState state, float x, float y)
    {
        for (int i = 0; i < state.Count; i++)
            if (state.Lane(i) is { Scene: not null } lane && lane.Area.Contains(x, y)) return lane;
        return null;
    }

    private bool PrepareLaneInput()
    {
        if (!MultiControlsAvailable || WantsCapture || editField >= 0 && !CommitField() || !CommitCollaborationField()) return false;
        notesFocused = false;
        songField = "";
        return true;
    }

    private bool MultiDown(MultiviewState state, float x, float y, int button, bool shift, bool ctrl)
    {
        mouseX = x; mouseY = y;
        if (state.Transfer is not null)
        {
            if (button == 2) CancelInteraction();
            return true;
        }
        if (state.Saving is not null || state.Loading is not null || galleryDropTask is not null) return true;
        if (state.ExternalLoad is not null)
        {
            if (state.Library.Visible && state.Library.Cancel.Contains(x, y)) CloseMultiLibrary(state);
            return true;
        }
        if (contextItems.Count > 0)
        {
            if (button == 0) ActivateContextMenu(x, y);
            else contextItems.Clear();
            return true;
        }
        if (menu >= 0 || panelMenuOpen) return false;
        if (state.Library.Visible || state.Menu >= 0)
        {
            ClickControl();
            return true;
        }
        if (difficultyTabStrip.Contains(x, y)) return true;
        if (EditingExternal && y > canvas.Y + 78 && !leftDockResizeBounds.Contains(x, y) && !rightDockResizeBounds.Contains(x, y)
            && (ExternalProjectPanel(DockWorkspaceState.Left) && DockBounds(true).Contains(x, y)
                || ExternalProjectPanel(DockWorkspaceState.Right) && DockBounds(false).Contains(x, y))) return true;
        if (!OutsideActiveLane(state, x, y)) return false;
        if (!PrepareLaneInput()) return true;
        if (LaneAt(state, x, y) is { } lane)
        {
            // Switching difficulty can change the scale. Pick the note the user actually saw.
            var note = button == 0 ? MultiNoteAt(lane, x, y) : null;
            RequestLaneActivation(state, lane);
            if (button == 1) return false;
            if (button != 0) return true;
            if (note is null && !ctrl && !shift && MultiLineHovered(lane, x, y))
                StartPlaybackLineDrag(y, lane.PlaybackY);
            else if (note is null) BeginBox(x, y, ctrl || shift, false);
            else
            {
                PickObject(note.SourceId, ctrl || shift);
                if (!ctrl && !shift && objectSelection.Contains(note.SourceId)) BeginObjectDrag(x, y);
            }
            return true;
        }
        ClickControl();
        return true;

        void ClickControl()
        {
            if (button == 0)
                for (int i = hits.Count - 1; i >= 0; i--)
                {
                    var hit = hits[i];
                    if (!hit.Bounds.Contains(x, y)) continue;
                    if (hit.Enabled) { hit.Action(); hits.Clear(); }
                    return;
                }
            state.Menu = -1;
        }
    }

    private static ConvertedCatchObject? MultiNoteAt(MultiLane lane, float x, float y)
    {
        ConvertedCatchObject? best = null;
        float distance = float.MaxValue;
        foreach (var item in lane.Visible)
        {
            float dx = item.X - x, dy = item.Y - y, d = dx * dx + dy * dy;
            if (d <= item.Radius * item.Radius && d <= distance) { distance = d; best = item.Note; }
        }
        return best;
    }

    private void MoveMultiLibrary(MultiviewState state, float x, float y)
    {
        mouseX = x; mouseY = y;
        if (state.Library.Scroll is { } scroll) scroll(y);
        else if (textSelecting) MoveInputSelection(x);
    }

    private bool MultiDoubleClick(MultiviewState state, float x, float y, bool shift, bool ctrl)
    {
        if (state.Menu >= 0 || contextItems.Count > 0 || state.PendingChange || difficultyTabStrip.Contains(x, y)) return true;
        var picker = state.Library;
        if (!picker.Visible)
        {
            if (!OutsideActiveLane(state, x, y)) return false;
            if (menu < 0 && !panelMenuOpen && LaneAt(state, x, y) is { } lane && PrepareLaneInput())
            {
                var hit = MultiNoteAt(lane, x, y);
                RequestLaneActivation(state, lane);
                if (!shift && !ctrl && tool == Tool.Select && hit is not null && CanSelectCatchObject(hit))
                    SeekCanvasObject(hit);
            }
            return true;
        }
        if (picker.SelectedBounds.Contains(x, y) && picker.Selected is { } map)
            LoadMultiMap(state, map);
        return true;
    }

    private void MultiWheel(MultiviewState state, float x, float y, float delta)
    {
        if (contextItems.Count > 0 || state.ExternalLoad is not null) return;
        var p = state.Library;
        int steps = -Math.Sign(delta) * Math.Max(1, (int)Math.Abs(delta / 120));
        if (p.Visible)
        {
            if (p.Categories.Contains(x, y)) p.CategoryOffset += steps * 2;
            else if (p.Details.Contains(x, y)) p.DetailOffset += steps;
            else if (p.Results.Contains(x, y)) p.ResultOffset += steps * 2;
            return;
        }
        if (state.Menu >= 0) state.Offset += steps * 2;
    }

    private bool MultiKey(MultiviewState state, int key, bool ctrl, bool shift)
    {
        if (galleryDropTask is not null)
        {
            if (key == 27) CancelPatternGalleryInteraction();
            return true;
        }
        if (state.Saving is not null) return true;
        if (menu >= 0 || contextItems.Count > 0)
        {
            if (key == 27) { menu = -1; contextItems.Clear(); }
            return true;
        }
        if (state.Menu >= 0) { if (key == 27) { state.Menu = -1; hits.Clear(); } return true; }
        var p = state.Library;
        if (p.Visible)
        {
            if (key == 27) { CloseMultiLibrary(state); return true; }
            if (state.ExternalLoad is not null) return true;
            if (key == 13 && p.Selected is { } map) { LoadMultiMap(state, map); return true; }
            string before = p.Query;
            if (InputKey(MultiSearchKey, ref p.Query, key, ctrl, shift, 4096, RequestPasteField) && p.Query != before)
                p.Refresh(typing: true);
            if (key is 33 or 34) p.ResultOffset += (key == 33 ? -1 : 1) * p.ResultRows;
            return true;
        }
        if (key == 27 && state.Captured)
        {
            CancelInteraction();
            return true;
        }
        if (state.PendingChange || state.Captured) return true;
        if (IsEditingText || panelMenuOpen) return false;
        if (key == 9 || key == 27 && MultiControlsAvailable && !VolumePopoverVisible)
        {
            if (!ctrl && MultiControlsAvailable) ExitMultiview();
            return true;
        }
        return false;
    }
}
