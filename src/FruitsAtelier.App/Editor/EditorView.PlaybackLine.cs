using FruitsAtelier.App.Rendering;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    public Action? RequestViewPreference { get; set; }
    private double PlaybackLineRatio
    {
        get => IsLazerEditing && multiview is { } state ? state.LazerLine : playbackLineFromBottom;
        set
        {
            if (IsLazerEditing && multiview is { } state) state.LazerLine = value;
            else playbackLineFromBottom = value;
        }
    }

    private double playbackLineDragRatio, playbackLineDragViewStart;
    private bool playbackLineDragPinned;
    private float playbackLineGrabOffset;
    internal Rect PlaybackLineHandleBounds => new(plot.X - 5, Screen(new(playhead, 0)).Y - 8, 15, 16);
    private bool MappingPlaybackLineHovered(float x, float y) => !HitsoundingPageVisible && !TimingPageVisible && !IsLazerEditing
        && EditingPlot.Contains(x, y) && Math.Abs(y - Screen(new(playhead, 0)).Y) <= 6
        && (PlaybackLineHandleBounds.Contains(x, y) || Transform.ToMap(x, y).X is < 0 or > 512);

    private bool MultiLineHovered(MultiLane lane, float x, float y) =>
        lane.Area.Contains(x, y) && Math.Abs(y - lane.PlaybackY) <= 6
        && draftTrack == Guid.Empty && draftBanana == Guid.Empty;

    private bool BeginPlaybackLineDrag(float x, float y, bool modified)
    {
        if (multiview is { } state)
        {
            if (modified || !MultiLineHovered(state.Active, x, y) || !MultiControlsAvailable) return false;
        }
        else if (!MappingPlaybackLineHovered(x, y)) return false;
        if (draftTrack != Guid.Empty || draftBanana != Guid.Empty) return true;
        if (HitCatchObject(x, y) is not null || HitSelectedSliderControl(x, y)) return false;
        StartPlaybackLineDrag(y, multiview?.Active.PlaybackY ?? Screen(new(playhead, 0)).Y);
        return true;
    }

    private void StartPlaybackLineDrag(float y, float lineY)
    {
        playbackLineDragRatio = PlaybackLineRatio;
        playbackLineDragViewStart = viewStart;
        playbackLineDragPinned = pinPlayhead;
        playbackLineGrabOffset = y - lineY;
        drag = DragKind.PlaybackLine;
    }

    private void MovePlaybackLine(float y)
    {
        double maximum = multiview is { } state ? Math.Clamp((plot.Bottom - state.Active.Area.Y - 6) / plot.Height, .05, .95) : .95;
        PlaybackLineRatio = Math.Clamp((plot.Bottom - y + playbackLineGrabOffset) / plot.Height, .05, maximum);
        FollowPlayhead();
    }

    private void FinishPlaybackLineDrag()
    {
        drag = DragKind.None;
        if (IsLazerEditing || LibrarySettings.PlaybackLineFromBottom == playbackLineFromBottom) return;
        LibrarySettings.PlaybackLineFromBottom = playbackLineFromBottom;
        RequestViewPreference?.Invoke();
    }

    private void CancelPlaybackLineDrag()
    {
        if (drag != DragKind.PlaybackLine) return;
        PlaybackLineRatio = playbackLineDragRatio;
        viewStart = playbackLineDragViewStart;
        pinPlayhead = playbackLineDragPinned;
        drag = DragKind.None;
    }
}
