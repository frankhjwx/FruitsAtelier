using FruitsAtelier.App.Rendering;
using FruitsAtelier.App.Skinning;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private const float MultiTools = 164;
    private const float MultiAxis = 68;
    private const float LaneGap = 6;

    private void DrawMultiview(ICanvas c, MultiviewState state)
    {
        PumpMultiview(state);
        var library = state.Library;
        canvas = new(0, 40, width, TransportTop - 40);
        leftPanel = new(0, 40, MultiTools, canvas.Height);
        rightPanel = default;
        overview = new(440, TransportTop + 10, Math.Max(40, width - 464), OverviewHeight);
        float top = canvas.Y + 48 + ObjectTimelineHeight;
        float header = state.Cross ? 70 : 43;
        state.Body = new(MultiTools + MultiAxis, top, width - MultiTools - MultiAxis - 10, TransportTop - 9 - top);
        plot = new(state.Body.X, top + header, state.Body.Width, Math.Max(50, state.Body.Height - header));
        pixelsPerMs = state.Scale;
        FollowPlayhead();
        c.Fill(new(0, 0, width, height), Background);
        DrawHeader(c);
        c.Text(L.Get("mappingCanvas.multiview"), 85, 10, 15, Foreground, 164, true);
        c.Text(L.Get("multiview.readonly"), 257, 11, 13, Accent, 138);
        Button(c, new(width - 184, 6, 172, 28), "← " + L.Get("multiview.exit"), () => ExitMultiview());
        c.Fill(new(0, 40, width, 38), Panel);
        DrawMultiControls(c, state);
        DrawObjectTimeline(c);
        DrawBeatmapBackground(c, plot, LibrarySettings.MappingCanvasBackgroundDim / 100f, mappingCanvas: true);
        for (int i = 0; i < state.Count; i++) DrawLane(c, state, i);
        DrawTransport(c);
        c.Fill(new(0, height - 28, width, 28), Panel);
        float statusEnd = DrawPlaybackSpeedSelector(c);
        string status = state.Error.Length > 0 ? state.Error : state.Loading is not null || state.ExternalLoad is not null ? L.Get("browser.loading")
            : DifficultyCount == 1 && state.External is null ? L.Get("multiview.single")
            : L.Get("multiview.selected", objectSelection.Count);
        c.Text(status, 12, height - 22, 12, state.Error.Length > 0 ? Error : Muted, Math.Max(20, statusEnd - 18));
        if (library.Visible) DrawMultiLibrary(c, state);
        else if (state.Menu >= 0) DrawLaneMenu(c, state);
        DrawContextMenu(c);
    }

    private void DrawMultiControls(ICanvas c, MultiviewState state)
    {
        var lane = state.Active;
        var scene = lane.Scene!;
        c.Fill(leftPanel, Panel);
        c.Line(leftPanel.Right, 40, leftPanel.Right, TransportTop, Grid);
        c.Text(L.Get("settings.mappingCanvas"), 12, 51, 12, Muted, 144, true);
        MappingCanvasSelectorBounds = new(10, 74, MultiTools - 20, 30);
        LibraryChoice(c, MappingCanvasSelectorBounds, L.Get("mappingCanvas.multiview"), () =>
        {
            contextItems.Clear();
            contextItems.Add(new(L.Get("mappingCanvas.legacy"), () => ExitMultiview(true)));
            contextItems.Add(new(L.Get("mappingCanvas.catch"), () => ExitMultiview()));
            contextItems.Add(new(L.Get("mappingCanvas.multiview"), () => { }, Active: true));
            contextBounds = new(10, 104, 200, ContextMenuHeight);
        });
        Button(c, new(10, 122, 144, 33), L.Get("multiview.same"), () => SetMultiviewMode(state, false), !state.Cross, DifficultyCount > 1);
        Button(c, new(10, 160, 144, 33), L.Get("multiview.cross"), () => SetMultiviewMode(state, true), state.Cross);
        if (!state.Cross)
        {
            c.Text(L.Get("multiview.lanes"), 14, 211, 12, Muted, 140);
            for (int i = 2; i <= 4; i++)
            {
                int count = i;
                Button(c, new(10 + (i - 2) * 50, 234, 44, 30), Number(count), () => SetLaneCount(state, count),
                    state.Count == count, DifficultyCount >= count, 13, textPadding: 18);
            }
        }
        float y = state.Cross ? 216 : 282;
        c.Line(12, y, MultiTools - 12, y, Grid);
        c.Text(L.Get("multiview.active"), 14, y + 13, 12, Accent, 135, true);
        c.Text(CurrentDifficultyName, 14, y + 36, 15, Foreground, 138, true);
        double? sr = CurrentStarRating;
        c.Text(CurrentStarRatingFailed ? "★ !" : $"★ {sr:F2}", 14, y + 62, 15, Gold, 106, true);
        if (CurrentStarRatingRefreshing) DrawRatingSpinner(c, 132, y + 72);
        if (y + 107 < TransportTop)
            c.Text($"{L.Get("ui.ar")} {Number(Document.ApproachRate)}    {L.Get("ui.cs")} {Number(Document.CircleSize)}", 14, y + 88, 12, Muted, 139);
        if (y + 128 < TransportTop)
            c.Text(L.Get("timeline.bpmValue", 60000 / scene.Timing.At(playhead).BeatLengthMs), 14, y + 110, 12, Muted, 139);
        if (y + 175 < TransportTop && selection != Guid.Empty && scene.First.TryGetValue(selection, out var selected))
        {
            c.Text(Time(selected.TimeMs), 14, y + 136, 12, Foreground, 140);
            c.Text($"{L.Get("ui.xField")}  {Number(selected.X)}", 14, y + 154, 12, Muted, 140);
        }
        float right = width - 217;
        c.Text(MultiTitle(lane) + "   [" + lane.Session.Name + "]", MultiTools + 15, 50, 14, Foreground, right - MultiTools - 20, true);
        c.Text(L.Get("ui.canvasZoom"), right, 51, 12, Muted, 72);
        Button(c, new(right + 72, 44, 30, 28), "−", () => ZoomMultiview(state, -1), fontSize: 16);
        c.Text(L.Get("ui.zoomPercent", state.Scale / state.InitialScale * 100), right + 109, 51, 12, Foreground, 52);
        Button(c, new(right + 164, 44, 32, 28), "+", () => ZoomMultiview(state, 1), fontSize: 16);
    }

    private string MultiTitle(MultiLane lane)
    {
        string Get(string key) => OsuBeatmapReader.Setting(lane.Map, "Metadata", key) ?? "";
        var title = DisplayMetadata(Get("Title"), Get("TitleUnicode"));
        var artist = DisplayMetadata(Get("Artist"), Get("ArtistUnicode"));
        return (artist.Length > 0 ? artist + " - " : "") + (title.Length > 0 ? title : lane.Map.Name);
    }

    private void DrawLane(ICanvas c, MultiviewState state, int index)
    {
        float step = (state.Body.Width + LaneGap) / state.Count;
        var bounds = new Rect(state.Body.X + index * step, state.Body.Y, step - LaneGap, state.Body.Height);
        var lane = state.Lane(index);
        bool active = lane == state.Active;
        var area = new Rect(bounds.X + 2, plot.Y, bounds.Width - 4, plot.Height - 2);
        var head = bounds with { Height = plot.Y - bounds.Y };
        c.Fill(head, active ? SelectedSurface : Panel, 4);
        if (lane is null)
        {
            c.Text("B", bounds.X + 12, bounds.Y + 10, 16, Muted, 40, true);
            float w = Math.Min(238, bounds.Width - 16);
            Button(c, new(bounds.X + (bounds.Width - w) / 2, bounds.Y + bounds.Height / 2 - 18, w, 36),
                "+ " + L.Get("multiview.choose"), () => OpenMultiLibrary(state), true, state.Loading is null);
        }
        else
        {
            lane.Area = area;
            hits.Add(new(head, () => ActivateLane(state, lane), true));
            if (state.Cross)
            {
                c.Text((index == 0 ? "A  " : "B  ") + MultiTitle(lane), bounds.X + 10, bounds.Y + 7, 12,
                    Muted, bounds.Width - (index == 0 ? 18 : 115), true);
                if (index == 1) Button(c, new(bounds.Right - 104, bounds.Y + 4, 98, 25),
                    L.Get("multiview.replace"), () => OpenMultiLibrary(state), fontSize: 11);
            }
            float badge = Math.Min(bounds.Width * .48f, c.MeasureText(L.Get("multiview.active"), 11, true) + 37);
            var choice = new Rect(bounds.X + 7, plot.Y - 36, Math.Max(42, bounds.Width - 16 - (active ? badge : 0)), 29);
            LibraryChoice(c, choice, lane.Session.Name, () =>
            {
                state.Menu = index; state.Dropdown = choice; state.Offset = 0;
            });
            if (active)
            {
                float x = choice.Right + 7, y = choice.Y + 14;
                c.Fill(new(x, y - 3, 4, 6), Accent);
                for (int j = 0; j < 4; j++) c.Line(x + 3 + j, y - j - 2, x + 3 + j, y + j + 2, Accent, 1.5f);
                c.Line(x + 9, y - 3, x + 11, y, Accent, 1.5f);
                c.Line(x + 9, y + 3, x + 11, y, Accent, 1.5f);
                c.Text(L.Get("multiview.active"), x + 17, choice.Y + 6, 11, Accent, badge - 21, true);
            }
            if (lane.Scene is { } scene) DrawMultiNotes(c, state, lane, scene, active);
            else c.Text(lane.Error.Length > 0 ? lane.Error : L.Get("browser.loading"), area.X + 10, area.Y + 18, 12,
                lane.Error.Length > 0 ? Error : Muted, area.Width - 20);
        }
        c.Stroke(bounds, active ? Accent : Grid, active ? 2 : 1, 4);
    }

    private void DrawMultiNotes(ICanvas c, MultiviewState state, MultiLane lane, MultiScene scene, bool active)
    {
        var area = lane.Area;
        float field = area.Width * .87f;
        float left = area.X + (area.Width - field) / 2;
        double start = PresentationViewStart;
        double end = start + plot.Height / pixelsPerMs;
        float Y(double time) => plot.Bottom - (float)((time - start) * pixelsPerMs);
        float X(double x) => left + (float)x * field / 512;
        float head = Y(LazerPresentationTime);
        scene.Timing.FillGrid(start, end, divisor, lane.Beats);
        if (active)
        {
            float previous = float.PositiveInfinity;
            foreach (var beat in lane.Beats)
            {
                float y = Y(beat.TimeMs);
                if (!beat.IsBeat || previous - y < 22 || Math.Abs(y - head) < 18 || y < area.Y + 8 || y > area.Bottom - 8) continue;
                c.Text(Time(beat.TimeMs), MultiTools + 4, y - 7, 10, Muted, MultiAxis - 5);
                previous = y;
            }
            c.Text(Time(LazerPresentationTime), MultiTools + 4, head - 7, 10, Gold, MultiAxis - 5, true);
        }
        c.Clip(area);
        for (int i = 0; i <= 16; i++)
        {
            float x = X(i * 32);
            c.Line(x, area.Y, x, area.Bottom, i == 8 ? LibrarySettings.CanvasCentreLineColour : LibrarySettings.CanvasGridColour,
                1, LibrarySettings.CanvasGridOpacity / 100f * (i % 4 == 0 ? 1f : .4f));
        }
        foreach (var beat in lane.Beats)
        {
            if (!beat.IsBeat && !beat.IsTimingBoundary && scene.Timing.At(beat.TimeMs).BeatLengthMs * pixelsPerMs / beat.Subdivision < 7) continue;
            float y = Y(beat.TimeMs);
            var style = GridStyle(beat);
            c.Line(area.X, y, area.Right, y, style.Color, style.Width, beat.IsMeasure ? .65f : .35f);
        }
        c.Line(area.X, head, area.Right, head, Gold, 1.5f);
        double cs = lane.Map.CircleSize;
        float radius = CatchSize.FruitRadius(cs) * field / 512;
        double margin = (radius * 2 + 10) / pixelsPerMs;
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
            if (!scene.Sliders.Contains(note.SourceId)) continue;
            float x = X(note.PathX), y = Y(note.TimeMs);
            if (lane.SliderPoints.TryGetValue(note.SourceId, out var from))
                c.Line(from.X, from.Y, x, y, lane.Selection.Contains(note.SourceId) ? Accent : Purple, 2.5f, .72f);
            lane.SliderPoints[note.SourceId] = (x, y);
        }
        for (int j = lo; j < last; j++)
        {
            var note = scene.Notes[j];
            float x = X(note.X), y = Y(note.TimeMs);
            float r = note.Kind switch
            {
                CatchObjectKind.TinyDroplet => CatchSize.DefaultTinyDropletRadius(cs) * field / 512,
                CatchObjectKind.Droplet => CatchSize.DefaultDropletRadius(cs) * field / 512,
                CatchObjectKind.Banana => CatchSize.BananaRadius(cs) * field / 512,
                _ => radius
            };
            lane.Visible.Add((x, y, Math.Max(r, 5), note));
            int skinIndex = scene.Indices.GetValueOrDefault(note.SourceId);
            uint colour = note.Kind == CatchObjectKind.Banana ? CatchObjectVisual.BananaColour(note.TimeMs)
                : colours[(skinIndex + 1) % colours.Count];
            DrawFruit(c, skin, note, x, y, field, 1, cs, new CatchObjectVisual(0, 1), colour, skinIndex,
                scene.Hyper.Contains((note.SourceId, note.EventIndex)));
            if (lane.Selection.Contains(note.SourceId)) c.Circle(x, y, r + 3, Accent, false, 2);
        }
        if (lane == state.Selecting)
            c.Stroke(MultiBox(state), Accent, 1);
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
            bool current = external ? map == lane.Source : difficulties[index] == lane.Session;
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
