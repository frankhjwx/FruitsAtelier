using FruitsAtelier.App.Rendering;
using FruitsAtelier.App.Skinning;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private const float LaneGap = 5;

    private void DrawMultiview(ICanvas c, MultiviewState state)
    {
        float top = plot.Y - 24;
        float x = plot.X;
        bool compact = plot.Width < 400;
        if (compact)
        {
            var mode = new Rect(x, top, plot.Width - 34, 26);
            LibraryChoice(c, mode, L.Get(state.Cross ? "multiview.cross" : "multiview.same"), () =>
            {
                contextItems.Clear();
                contextItems.Add(new(L.Get("multiview.same"), () => SetMultiviewMode(state, false), DifficultyCount > 1, Active: !state.Cross));
                contextItems.Add(new(L.Get("multiview.cross"), () => SetMultiviewMode(state, true), Active: state.Cross));
                contextBounds = new(mode.X, mode.Bottom + 1, 180, ContextMenuHeight);
            });
        }
        else
        {
            float modeWidth = Math.Min(145, (plot.Width - 170) / 2);
            Button(c, new(x, top, modeWidth, 26), L.Get("multiview.same"), () => SetMultiviewMode(state, false), !state.Cross, DifficultyCount > 1);
            Button(c, new(x + modeWidth + 4, top, modeWidth, 26), L.Get("multiview.cross"), () => SetMultiviewMode(state, true), state.Cross);
            x += modeWidth * 2 + 14;
        }
        if (!state.Cross)
        {
            if (compact) { top += 29; x = plot.X; }
            if (plot.Width >= 680 || compact && plot.Width >= 220)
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
        }
        float closeWidth = plot.Width >= 584 ? 120 : 28;
        var close = new Rect(plot.Right - closeWidth, plot.Y - 24, closeWidth, 26);
        Button(c, close, closeWidth > 28 ? "← " + L.Get("multiview.exit") : "×", () => ExitMultiview());
        if (!compact && close.X - x > 82)
            c.Text(L.Get("multiview.readonly"), x + 6, top + 5, 11, Muted, close.X - x - 10);
        float laneTop = top + 31;
        state.Body = new(plot.X, laneTop, plot.Width, plot.Bottom - laneTop);
        for (int i = 0; i < state.Count; i++) DrawLane(c, state, i);
    }

    private static Rect MultiField(Rect area)
    {
        float width = area.Width * .88f;
        return new(area.X + (area.Width - width) / 2, area.Y, width, area.Height);
    }

    private string MultiStatus(MultiviewState state)
    {
        if (state.Error.Length > 0) return state.Error;
        if (state.Loading is not null || state.ExternalLoad is not null) return L.Get("browser.loading");
        string info = DifficultyCount == 1 && state.External is null ? L.Get("multiview.single")
            : L.Get("multiview.selected", objectSelection.Count);
        return L.Get("multiview.readonly") + " · " + info;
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
        float header = state.Cross ? 63 : 36;
        bool stacked = bounds.Width < 184;
        if (stacked) header += 28;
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
            if (state.Cross)
            {
                float change = index == 0 ? 0 : Math.Min(96, bounds.Width * .6f);
                c.Text((index == 0 ? "A  " : "B  ") + MultiTitle(lane), bounds.X + 7, bounds.Y + 6, 11,
                    Muted, bounds.Width - change - 12, true);
                if (index == 1) Button(c, new(bounds.Right - change - 3, bounds.Y + 2, change, 23),
                    L.Get("multiview.replace"), () => OpenMultiLibrary(state), fontSize: 11);
            }
            float y = bounds.Y + (state.Cross ? 31 : 4);
            float actionWidth = stacked ? bounds.Width - 8 : Math.Min(bounds.Width * .46f, 108);
            var choice = new Rect(bounds.X + 4, y, bounds.Width - 8 - (stacked ? 0 : actionWidth + 4), 27);
            LibraryChoice(c, choice, lane.Session.Name, () =>
            {
                state.Menu = index; state.Dropdown = choice; state.Offset = 0;
            });
            var button = new Rect(bounds.Right - actionWidth - 4, y + (stacked ? 29 : 0), actionWidth, 26);
            lane.ActivateButton = button;
            string label = L.Get(active ? "multiview.active" : "multiview.activate");
            c.Fill(button, active ? SelectedSurface : Surface, 4);
            c.Stroke(button, active ? Accent : Grid, 1, 4);
            float labelWidth = c.MeasureText(label, 11, true);
            bool iconOnly = labelWidth > button.Width - 8;
            Button(c, button, iconOnly ? (active ? "●" : "○") : label, () => ActivateLane(state, lane),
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
        var playfield = MultiField(area);
        float field = playfield.Width, left = playfield.X;
        double start = PresentationViewStart;
        double end = start + (plot.Bottom - area.Y) / pixelsPerMs;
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
            if (!beat.IsBeat && !beat.IsTimingBoundary && scene.Timing.At(beat.TimeMs).BeatLengthMs * pixelsPerMs / beat.Subdivision < 7) continue;
            float y = Y(beat.TimeMs);
            var style = GridStyle(beat);
            c.Line(area.X, y, area.Right, y, style.Color, style.Width, beat.IsMeasure ? .65f : .35f);
        }
        c.Line(area.X, head, area.Right, head, Gold, 1.5f);
        if (active) DrawMovementConnections(c);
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
            if (!showTargets || !scene.Sliders.Contains(note.SourceId)) continue;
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
        if (showSelectionRect && lane == state.Selecting)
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
