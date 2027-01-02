using FruitsAtelier.App.Rendering;
using FruitsAtelier.App.Skinning;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private const float LaneGap = 5;
    private float FullLaneWidth(MultiviewState state) => (plot.Width + LaneGap) / state.Count - LaneGap;
    private double LaneZoom => IsLazerEditing ? LazerCanvasScale / LazerBaseScale : canvasZoom;
    private static readonly (MultiviewMode Mode, string Key)[] MultiviewModes =
    [
        (MultiviewMode.Mapset, "multiview.same"),
        (MultiviewMode.Maps, "multiview.cross"),
        (MultiviewMode.Sections, "multiview.sections")
    ];

    private double ReferenceApproachRate()
    {
        // Keep the 100% vertical scale as the reference, independent of lane count and horizontal zoom.
        double distance = IsLazerEditing ? 384 * LazerBaseScale
            : CatchScrollTiming.FallDistance * FullPlayfieldWidth / CatchScrollTiming.PlayfieldWidth;
        double preempt = distance / (pixelsPerMs * PlaybackSpeed);
        return 5 + (1200 - preempt) / (preempt > 1200 ? 120 : 150);
    }

    private void DrawMultiview(ICanvas c, MultiviewState state)
    {
        float top = plot.Y - 24;
        float x = plot.X;
        bool compact = plot.Width < 520;
        if (compact)
        {
            var mode = new Rect(x, top, plot.Width - 34, 26);
            LibraryChoice(c, mode, L.Get(MultiviewModes[(int)state.Mode].Key), () =>
            {
                contextItems.Clear();
                foreach (var (value, key) in MultiviewModes)
                    contextItems.Add(new(L.Get(key), () => SetMultiviewMode(state, value),
                        value != MultiviewMode.Mapset || DifficultyCount > 1, Active: state.Mode == value));
                contextBounds = new(mode.X, mode.Bottom + 1, 210, ContextMenuHeight);
            });
        }
        else
        {
            foreach (var (value, key) in MultiviewModes)
            {
                string label = L.Get(key);
                Button(c, new(x, top, 120, 26), label, () => SetMultiviewMode(state, value),
                    state.Mode == value, value != MultiviewMode.Mapset || DifficultyCount > 1,
                    c.MeasureText(label, 12, true) <= 110 ? 12 : 10, textPadding: 5, textRightPadding: 5);
                x += 124;
            }
            x += 6;
        }
        float closeWidth = plot.Width >= 620 ? 120 : 28;
        var close = new Rect(plot.Right - closeWidth, plot.Y - 24, closeWidth, 26);
        Button(c, close, closeWidth > 28 ? "← " + L.Get("multiview.exit") : "×", () => ExitMultiview());
        float right = close.X;
        MultiviewSyncBounds = default;
        if (state.Mapset)
        {
            string sync = L.Get("multiview.syncTimelines");
            float syncWidth = c.MeasureText(sync, 11, true) + 32;
            if (compact || right - x < 108 + syncWidth)
            {
                top += 29;
                x = plot.X;
                right = plot.Right;
            }
            if (right - x >= 176 + syncWidth)
            {
                c.Text(L.Get("multiview.lanes"), x + 4, top + 5, 11, Muted, 62);
                x += 68;
            }
            for (int i = 2; i <= 4; i++)
            {
                int count = i;
                Button(c, new(x, top, 32, 26), Number(count), () => SetLaneCount(state, count),
                    state.Count == count, DifficultyCount >= count, 12, textPadding: 12);
                x += 36;
            }
            var toggle = MultiviewSyncBounds = new(x, top, Math.Min(syncWidth, right - x), 26);
            Button(c, toggle, sync, () => ToggleMapsetSync(state), state.SyncTimelines, fontSize: 11, textPadding: 24);
            c.Stroke(new(x + 6, top + 7, 12, 12), state.SyncTimelines ? Accent : Muted, 1, 2);
            if (state.SyncTimelines)
            {
                c.Line(x + 9, top + 13, x + 11, top + 16, Accent, 1.5f);
                c.Line(x + 11, top + 16, x + 16, top + 10, Accent, 1.5f);
            }
            x = toggle.Right + 4;
        }
        float space = right - x - 10;
        string ar = Number(Math.Round(ReferenceApproachRate(), 2));
        string reference = L.Get("multiview.referenceAr", ar);
        if ((!compact || state.Mapset) && c.MeasureText(reference, 11) <= space)
            c.Text(reference, x + 6, top + 5, 11, Muted, space);
        else
            c.Text(L.Get("ui.ar") + " " + ar, canvas.X + 5, plot.Y + 12, 11, Muted, plot.X - canvas.X - 9);
        float laneTop = top + 31;
        float full = FullLaneWidth(state);
        // Leave room for the dropdown and activation button as the columns move together.
        float minimum = Math.Min(state.Mapset ? 80 : 140, full * .8f);
        float FrameWidth(double zoom) => minimum + (full - minimum) * (float)Math.Min(1, zoom);
        float current = FrameWidth(LaneZoom);
        float other = state.InactivePosition is { } frozen ? FrameWidth(frozen.Zoom) : current;
        float total = current + (state.Count - 1) * (other + LaneGap);
        x = plot.X + (plot.Width - total) / 2;
        bool stacked = Math.Min(current, other) < 184;
        string? sectionName = state.Section is null ? null : LaneDifficulty(state.Primary);
        for (int i = 0; i < state.Count; i++)
        {
            float width = state.Lane(i) == state.Active ? current : other;
            DrawLane(c, state, i, new(x, laneTop, width, plot.Bottom - laneTop), stacked, sectionName);
            x += width + LaneGap;
        }
    }

    private Rect MultiField(MultiviewState state, Rect area, LanePosition? position = null)
    {
        double zoom = position?.Zoom ?? LaneZoom;
        double pan = position?.Pan ?? (IsLazerEditing ? lazerPanX : canvasPanX);
        // Measure zoom against the original column, since the frame has already been scaled.
        float width = (FullLaneWidth(state) - 4) * .88f * (float)zoom;
        double limit = Math.Max(0, area.Width * (zoom - 1) / 2);
        float x = area.X + (area.Width - width) / 2 + (float)Math.Clamp(pan, -limit, limit);
        return new(x, area.Y, width, area.Height);
    }

    private string MultiStatus(MultiviewState state, string notice)
    {
        if (state.Error.Length > 0) return state.Error;
        if (state.Saving is not null) return L.Get("files.saving");
        if (state.Loading is not null || state.ExternalLoad is not null) return L.Get("browser.loading");
        if (notice.Length > 0) return notice;
        string info = state.Cross && DifficultyCount == 1 && state.External is null ? L.Get("multiview.single")
            : L.Get("multiview.selected", objectSelection.Count);
        return L.Get("multiview.active") + " · " + state.Active.Session.Name + " · " + info;
    }

    private string MultiTitle(MultiLane lane)
    {
        string Get(string key) => OsuBeatmapReader.Setting(lane.Map, "Metadata", key) ?? "";
        var title = DisplayMetadata(Get("Title"), Get("TitleUnicode"));
        var artist = DisplayMetadata(Get("Artist"), Get("ArtistUnicode"));
        return (artist.Length > 0 ? artist + " - " : "") + (title.Length > 0 ? title : lane.Map.Name);
    }

    private static string LaneDifficulty(MultiLane lane)
        => (lane.Session.History.HasDocumentChanges ? "* " : "") + lane.Session.Name;

    private void DrawLane(ICanvas c, MultiviewState state, int index, Rect bounds, bool stacked, string? sectionName)
    {
        var lane = state.Lane(index);
        bool active = lane == state.Active;
        float titleHeight = state.Cross ? 24 : 0;
        float controlsTop = titleHeight + (state.Independent ? 31 : 4);
        float header = controlsTop + 32 + (stacked ? 28 : 0);
        var area = new Rect(bounds.X + 2, bounds.Y + header, bounds.Width - 4, Math.Max(1, bounds.Height - header - 2));
        var head = bounds with { Height = header };
        c.Fill(head, active ? SelectedSurface : Panel, 4);
        if (lane is null)
        {
            c.Text("B", bounds.X + 10, bounds.Y + 8, 13, Muted, 32, true);
            float w = Math.Min(210, bounds.Width - 10);
            Button(c, new(bounds.X + (bounds.Width - w) / 2, bounds.Y + bounds.Height / 2 - 18, w, 36),
                "+ " + L.Get("multiview.choose"), () => OpenMultiLibrary(state), true, state.Loading is null);
        }
        else
        {
            lane.Area = area;
            if (lane.Source is not null && (active || lane.Session.RatingTask is { IsCompleted: true }))
                _ = DifficultyRating(lane.Session);
            if (state.Cross)
            {
                float change = index == 0 ? 0 : Math.Min(96, bounds.Width * .6f);
                c.Text(MultiTitle(lane), bounds.X + 7, bounds.Y + 6, 11, Muted, bounds.Width - change - 12, true);
                if (index == 1) Button(c, new(bounds.Right - change - 3, bounds.Y + 2, change, 23),
                    L.Get("multiview.replace"), () => OpenMultiLibrary(state), fontSize: 11);
            }
            if (state.Independent)
            {
                string time = Time(active ? LazerPresentationTime : state.InactivePosition?.Time ?? lane.Position.Time);
                float width = bounds.Width - 12;
                if (width >= 88) time = $"{(char)('A' + index)}  {time}";
                float size = Math.Min(12, width / (time.Length * .6f));
                c.Text(time, bounds.X + 7, bounds.Y + titleHeight + 6, size, active ? Gold : Muted, width, true);
            }
            float y = bounds.Y + controlsTop;
            float actionWidth = stacked ? bounds.Width - 8 : Math.Min(bounds.Width * .46f, 108);
            var choice = new Rect(bounds.X + 4, y, bounds.Width - 8 - (stacked ? 0 : actionWidth + 4), 27);
            string difficulty = sectionName ?? LaneDifficulty(lane);
            bool compact = choice.Width < 86;
            if (state.Mode == MultiviewMode.Sections)
                c.Text(difficulty, choice.X + 3, y + 5, 12, Foreground, choice.Width - 6);
            else LibraryChoice(c, choice, difficulty, () =>
            {
                state.Menu = index; state.Dropdown = choice; state.Offset = 0;
            }, compact);
            if (choice.Contains(mouseX, mouseY) && state.Menu < 0 && !state.Library.Visible
                && c.MeasureText(difficulty, compact ? 10 : 12) > choice.Width - (compact ? 15 : 33))
                DrawPaletteTooltip(c, difficulty, choice, left: false, above: true, centered: true);
            var button = new Rect(bounds.Right - actionWidth - 4, y + (stacked ? 29 : 0), actionWidth, 26);
            lane.ActivateButton = button;
            string label = L.Get(active ? "multiview.active" : "multiview.activate");
            c.Fill(button, active ? SelectedSurface : Surface, 4);
            c.Stroke(button, active ? Accent : Grid, 1, 4);
            float labelWidth = c.MeasureText(label, 11, true);
            bool iconOnly = labelWidth > button.Width - 8;
            Button(c, button, iconOnly ? (active ? "●" : "○") : label, () => RequestLaneActivation(state, lane),
                active, lane.Scene is not null, 11, textPadding: Math.Max(2, (button.Width - (iconOnly ? 10 : labelWidth)) / 2),
                textRightPadding: 2);
            if (lane.Scene is { } scene) DrawMultiNotes(c, state, lane, scene, active);
            else c.Text(lane.Error.Length > 0 ? lane.Error : L.Get("browser.loading"), area.X + 6, area.Y + 14, 12,
                lane.Error.Length > 0 ? Error : Muted, area.Width - 12);
            if (iconOnly && button.Contains(mouseX, mouseY)) DrawPaletteTooltip(c, label, button, left: false, above: false);
        }
        c.Stroke(bounds, active ? Accent : Grid, active ? 2 : 1, 4);
    }

    private void DrawMultiNotes(ICanvas c, MultiviewState state, MultiLane lane, MultiScene scene, bool active)
    {
        var area = lane.Area;
        LanePosition? frozen = active ? null : state.InactivePosition;
        var playfield = MultiField(state, area, frozen);
        float field = playfield.Width, left = playfield.X;
        double scale = frozen?.Scale ?? pixelsPerMs;
        if (!active && state.IndependentMapset)
            frozen = lane.Position with { Divisor = lane.Session.EditingPreferences.BeatSnapDivisor };
        double start = frozen is { } saved ? LaneStart(saved, scale) : PresentationViewStart;
        var transform = lane.Transform;
        transform.Left = left;
        transform.Width = field;
        transform.Bottom = plot.Bottom;
        transform.ViewStartMs = start;
        transform.PixelsPerMs = scale;
        double end = start + (plot.Bottom - area.Y) / scale;
        float Y(double time) => plot.Bottom - (float)((time - start) * scale);
        float X(double x) => left + (float)x * field / 512;
        float head = lane.PlaybackY = Y(frozen?.Time ?? LazerPresentationTime);
        bool highlight = drag == DragKind.PlaybackLine ? active : MultiLineHovered(lane, mouseX, mouseY);
        var timing = active ? SnapTiming() : scene.Timing;
        timing.FillGrid(start, end, frozen?.Divisor ?? divisor, lane.Beats);
        if (active)
        {
            float previous = float.PositiveInfinity;
            foreach (var beat in lane.Beats)
            {
                float y = Y(beat.TimeMs);
                if (!beat.IsBeat || previous - y < 22 || Math.Abs(y - head) < 18 || y < area.Y + 8 || y > area.Bottom - 8) continue;
                c.Text(Time(beat.TimeMs), canvas.X + 3, y - 7, 10, Muted, plot.X - canvas.X - 6);
                previous = y;
            }
            c.Text(Time(LazerPresentationTime), canvas.X + 3, head - 7, 10, Gold, plot.X - canvas.X - 6, true);
        }
        c.Clip(area);
        for (int i = 0; i <= 512; i += EffectiveGridSnap ? gridSize : 128)
        {
            float x = X(i);
            c.Line(x, area.Y, x, area.Bottom, i == 256 ? LibrarySettings.CanvasCentreLineColour : LibrarySettings.CanvasGridColour,
                1, LibrarySettings.CanvasGridOpacity / 100f * (i % 128 == 0 ? 1f : .4f));
        }
        foreach (var beat in lane.Beats)
        {
            if (!beat.IsBeat && !beat.IsTimingBoundary && timing.At(beat.TimeMs).BeatLengthMs * scale / beat.Subdivision < 7) continue;
            float y = Y(beat.TimeMs);
            var style = GridStyle(beat);
            c.Line(playfield.X, y, playfield.Right, y, style.Color, style.Width, beat.IsMeasure ? .65f : .35f);
        }
        if (active)
        {
            DrawCanvasObjects(c, playfield, start, end);
            c.Line(area.X, head, area.Right, head, highlight ? 0xFFF0A6u : Gold, highlight ? 2.5f : 1.5f);
            DrawLazerCanvasCatcher(c);
            DrawMultiTransfer(c, state, lane, start, end);
            c.Unclip();
            DrawPendingAxisTooltip(c);
            return;
        }
        c.Line(area.X, head, area.Right, head, highlight ? 0xFFF0A6u : Gold, highlight ? 2.5f : 1.5f);
        double cs = lane.Map.CircleSize;
        float objectWidth = IsLazerEditing ? field : Math.Min(field, area.Width * .88f);
        float radius = CatchSize.FruitRadius(cs) * objectWidth / 512;
        double margin = (radius * 2 + 10) / scale;
        int lo = 0, hi = scene.Notes.Length;
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (scene.Notes[mid].TimeMs < start - margin) lo = mid + 1; else hi = mid;
        }
        lane.Visible.Clear();
        IReadOnlyList<uint> colours = scene.Colours.Length > 0 ? scene.Colours : skin?.ComboColours is { Count: > 0 } skinColours ? skinColours : CatchSkin.DefaultComboColours;
        int last = lo;
        lane.SliderPoints.Clear();
        while (last < scene.Notes.Length && scene.Notes[last].TimeMs <= end + margin)
        {
            var note = scene.Notes[last++];
            if (!showTargets || !scene.Sliders.Contains(note.SourceId)) continue;
            float x = X(note.PathX), y = Y(note.TimeMs);
            if (lane.SliderPoints.TryGetValue(note.SourceId, out var from))
                c.Line(from.X, from.Y, x, y, lane.Selection.Contains(note.SourceId) ? Accent : Purple, 2.5f, .72f);
            lane.SliderPoints[note.SourceId] = (x, y);
        }
        if (state.Movement)
        {
            if (scene.Movement?.IncludeTiny != movementIncludeTinyDroplets)
            {
                scene.Movement = BuildMovementSnapshot(scene.Notes, cs, movementIncludeTinyDroplets);
                scene.LabelKey = null;
            }
            DrawMovementLines(c, scene.Snapshot, scene.Movement, scene.Breaks, transform, area.Y);
        }
        for (int j = lo; j < last; j++)
        {
            var note = scene.Notes[j];
            float x = X(note.X), y = Y(note.TimeMs);
            float r = note.Kind switch
            {
                CatchObjectKind.TinyDroplet => CatchSize.DefaultTinyDropletRadius(cs) * objectWidth / 512,
                CatchObjectKind.Droplet => CatchSize.DefaultDropletRadius(cs) * objectWidth / 512,
                CatchObjectKind.Banana => CatchSize.BananaRadius(cs) * objectWidth / 512,
                _ => radius
            };
            lane.Visible.Add((x, y, Math.Max(r, 5), note));
            int skinIndex = scene.Indices.GetValueOrDefault(note.SourceId);
            uint colour = note.Kind == CatchObjectKind.Banana ? CatchObjectVisual.BananaColour(note.TimeMs)
                : colours[(skinIndex + 1) % colours.Count];
            DrawFruit(c, skin, note, x, y, objectWidth, 1, cs, new CatchObjectVisual(0, 1), colour, skinIndex,
                scene.Hyper.Contains((note.SourceId, note.EventIndex)));
            if (lane.Selection.Contains(note.SourceId)) c.Circle(x, y, r + 3, Accent, false, 2);
        }
        if (state.Movement) DrawReferenceLabels(c, scene, lane.Transform, area);
        DrawMultiTransfer(c, state, lane, start, end);
        c.Unclip();
    }

    private int MultiMenuRows(MultiviewState state) => Math.Max(3, (int)((height - state.Dropdown.Bottom - 85) / 30));
    private void DrawLaneMenu(ICanvas c, MultiviewState state)
    {
        var lane = state.Lane(state.Menu)!;
        bool external = lane.Source is not null;
        int count = external ? lane.Alternatives.Length : DifficultyCount;
        int rows = MultiMenuRows(state);
        state.Offset = Math.Clamp(state.Offset, 0, Math.Max(0, count - rows));
        var anchor = state.Dropdown;
        float w = Math.Min(370, Math.Max(anchor.Width, 235));
        var r = new Rect(Math.Min(anchor.X, width - w - 6), anchor.Bottom + 2, w, Math.Min(rows, count) * 30 + (count > rows ? 42 : 10));
        c.Fill(r, Surface, 5); c.Stroke(r, Grid, 1, 5);
        hits.Clear();
        for (int j = 0; j < Math.Min(count, rows); j++)
        {
            int i = j + state.Offset;
            var map = external ? lane.Alternatives[i] : null;
            int index = external ? -1 : DifficultyTabOrder[i];
            bool current = external ? map!.Path == lane.Source!.Path || map.Path == lane.Source.LinkedOsuPath
                : difficulties[index] == lane.Session;
            bool allowed = external || state.Cross || state.Local.All(l => l.Session != difficulties[index]);
            Button(c, new(r.X + 5, r.Y + 5 + j * 30, r.Width - 10, 29),
                map?.Difficulty ?? difficulties[index].Name, () =>
                {
                    state.Menu = -1;
                    if (map is not null) LoadMultiMap(state, map, lane.Alternatives);
                    else ReplaceLocal(state, lane, index);
                }, current, !current && allowed && state.Loading is null);
        }
        if (count > rows)
        {
            Button(c, new(r.X + 6, r.Bottom - 34, 50, 28), "◀", () => state.Offset -= rows, enabled: state.Offset > 0);
            c.Text($"{state.Offset + 1} – {state.Offset + rows} / {count}", r.X + 60, r.Bottom - 28, 12, Muted, w - 120);
            Button(c, new(r.Right - 56, r.Bottom - 34, 50, 28), "▶", () => state.Offset += rows, enabled: state.Offset + rows < count);
        }
    }
}
