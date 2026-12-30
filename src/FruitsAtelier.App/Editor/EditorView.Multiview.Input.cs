using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private MultiviewState? MultiviewInput => ErrorVisible || DiscardConfirmationVisible || IsTestplaying
        || TimeJumpVisible || SettingsOwnsInput || VolumeDialogVisible ? null : multiview;

    private void MultiDown(MultiviewState state, float x, float y, int button, bool shift, bool ctrl)
    {
        mouseX = x; mouseY = y;
        if (button != 0) { contextItems.Clear(); state.Menu = menu = -1; return; }
        if (contextItems.Count > 0) { ActivateContextMenu(x, y); return; }
        if (state.ExternalLoad is not null)
        {
            if (state.Library.Visible && state.Library.Cancel.Contains(x, y)) CloseMultiLibrary(state);
            return;
        }
        if (state.Loading is not null) return;
        if (state.Library.Visible || state.Menu >= 0)
        {
            if (!ClickHit(0)) state.Menu = -1;
            return;
        }
        if (menu >= 0)
        {
            if (!ClickHit(menuHitStart)) menu = -1;
            return;
        }
        if (BeginVolumePopoverPointer(x, y, button) || BookmarkToolbarPointerDown(x, y, button)
            || DockTogglePointerDown(x, y, button) || BeginTimelinePanelResize(x, y, button)
            || BeginDockHorizontal(x, y, button) || BeginDockPointer(x, y, button)
            || CanvasScalePointerDown(x, y, button) || BeginCanvasBackgroundDimPointer(x, y, button)) return;
        if (leftDockResizeBounds.Contains(x, y) || rightDockResizeBounds.Contains(x, y))
        {
            dockResizeLeft = leftDockResizeBounds.Contains(x, y);
            drag = DragKind.PreviewResize;
            return;
        }
        if (difficultyCurveVisible && DifficultyCurveGraphBounds.Contains(x, y))
        {
            drag = DragKind.DifficultySeek;
            SeekDifficultyCurve(y);
            return;
        }
        if (zoomSlider.Contains(x, y)) { SetCanvasZoom(x); drag = DragKind.CanvasZoom; return; }
        if (snapSlider.Contains(x, y))
        {
            drag = DragKind.SnapDivisor;
            SetSnapDivisor(x);
            BeginPointerDrag(x, y);
            return;
        }
        if (ClickHit(0)) return;
        if (!OverviewTimelineCollapsed && !AudioLoading && (overview.Contains(x, y) || HitsTimelineHead(x, y)))
        {
            StartOverviewSeek(x, y);
            return;
        }
        if (objectTimeline.Contains(x, y))
        {
            for (int i = timelineObjects.Count - 1; i >= 0; i--)
                if (timelineObjects[i].Bounds.Contains(x, y))
                {
                    MultiPick(state.Active, timelineObjects[i].Id, ctrl || shift);
                    return;
                }
            SeekTo(ObjectTimelineStartMs + (x - objectTimeline.X) / objectTimelineScale);
            return;
        }
        for (int i = 0; i < state.Count; i++)
        {
            if (state.Lane(i) is not { Scene: not null } lane || !lane.Area.Contains(x, y)) continue;
            if (MultiNoteAt(lane, x, y) is { } note) MultiPick(lane, note.SourceId, ctrl || shift);
            else
            {
                state.Selecting = lane; state.X = x; state.Y = y;
                state.Additive = ctrl || shift ? lane.Selection.ToArray() : [];
                if (!ctrl && !shift) MultiSelection(lane, []);
            }
            return;
        }

        bool ClickHit(int first)
        {
            for (int i = hits.Count - 1; i >= first; i--)
            {
                var hit = hits[i];
                if (!hit.Bounds.Contains(x, y)) continue;
                if (hit.Enabled) { hit.Action(); hits.Clear(); }
                return true;
            }
            return false;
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

    private void MultiSelection(MultiLane lane, IEnumerable<Guid> ids, Guid primary = default)
    {
        if (lane == multiview?.Active)
        {
            SelectObjects(ids, primary);
            lane.Selection.Clear();
            lane.Selection.UnionWith(objectSelection);
            lane.Selected = selection;
        }
        else
        {
            if (!ReferenceEquals(ids, lane.Selection))
            {
                lane.Selection.Clear();
                lane.Selection.UnionWith(ids);
            }
            lane.Selected = lane.Selection.Contains(primary) ? primary : lane.Selection.FirstOrDefault();
        }
    }

    private void MultiPick(MultiLane lane, Guid id, bool toggle)
    {
        if (toggle)
        {
            if (!lane.Selection.Add(id)) lane.Selection.Remove(id);
            MultiSelection(lane, lane.Selection, id);
        }
        else MultiSelection(lane, [id], id);
    }

    private Rect MultiBox(MultiviewState state) => new(Math.Min(mouseX, state.X), Math.Min(mouseY, state.Y),
        Math.Abs(mouseX - state.X), Math.Abs(mouseY - state.Y));

    private void MultiMove(MultiviewState state, float x, float y)
    {
        mouseX = x; mouseY = y;
        if (state.Library.Visible)
        {
            if (state.Library.Scroll is { } scroll) scroll(y);
            else if (textSelecting) MoveInputSelection(x);
            return;
        }
        if (state.Selecting is { } lane)
        {
            var box = MultiBox(state);
            if (box.Width + box.Height < 4) return;
            MultiSelection(lane, state.Additive.Concat(lane.Visible.Where(n => box.Contains(n.X, n.Y)).Select(n => n.Note.SourceId)));
        }
    }

    private void MultiDoubleClick(MultiviewState state, float x, float y)
    {
        if (state.Menu >= 0 || contextItems.Count > 0 || state.ExternalLoad is not null) return;
        var picker = state.Library;
        if (picker.Visible)
        {
            if (picker.SelectedBounds.Contains(x, y) && picker.Selected is { } map)
                LoadMultiMap(state, map);
            return;
        }
        if (TogglePaneSeparator(x, y)) return;
        for (int i = 0; i < state.Count; i++)
            if (state.Lane(i) is { } lane && lane.Area.Contains(x, y) && MultiNoteAt(lane, x, y) is { } note)
            { SeekTo(note.TimeMs); return; }
        if (objectTimeline.Contains(x, y)) SeekTo(ObjectTimelineStartMs + (x - objectTimeline.X) / objectTimelineScale);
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

    private void MultiKey(MultiviewState state, int key, bool ctrl, bool shift)
    {
        if (menu >= 0) { if (key == 27) menu = -1; return; }
        if (contextItems.Count > 0) { if (key == 27) contextItems.Clear(); return; }
        if (state.Menu >= 0) { if (key == 27) { state.Menu = -1; hits.Clear(); } return; }
        var p = state.Library;
        if (p.Visible)
        {
            if (key == 27) { CloseMultiLibrary(state); return; }
            if (state.ExternalLoad is not null) return;
            if (key == 13 && p.Selected is { } map) { LoadMultiMap(state, map); return; }
            string before = p.Query;
            if (InputKey(MultiSearchKey, ref p.Query, key, ctrl, shift, 4096, RequestPasteField) && p.Query != before)
                p.Refresh(typing: true);
            if (key is 33 or 34) p.ResultOffset += (key == 33 ? -1 : 1) * p.ResultRows;
            return;
        }
        if (key == 27 && state.Captured)
        {
            state.Selecting = null;
            return;
        }
        if (key == 27 || key == 9 && !ctrl) { ExitMultiview(); return; }
        if (state.ExternalLoad is not null || state.Loading is not null || state.Captured) return;
        if (ctrl)
        {
            if (key == 'A') MultiSelection(state.Active, state.Active.Scene!.First.Keys);
            if (key == 'C') CopySelection();
            return;
        }
        if (key == 32) TogglePlayback();
        if (key is 37 or 39) SeekByWheel((key == 37 ? -1 : 1) * (shift ? 4 : 1), 0);
        if (key is 36 or 35) SeekTo(key == 36 ? 0 : TimelineDurationMs);
    }
}
