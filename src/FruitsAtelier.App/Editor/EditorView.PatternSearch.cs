using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using FruitsAtelier.Core.Patterns;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private PatternQuery patternQuery = new();
    private PatternQuery? submittedPatternQuery;
    private MapDocument? patternSnapshot;
    private PatternSearch? patternIndex;
    private Task<(PatternSearch Index, IReadOnlyList<PatternMatch> Matches)>? patternTask;
    private CancellationTokenSource? patternCancellation;
    private IReadOnlyList<PatternMatch> patternMatches = [];
    private readonly Dictionary<int, (object Key, PatternPreviewData Data, double Width)> patternThumbnails = [];
    private const float PatternRowHeight = 68;
    private string? patternError;
    private Rect patternSearchBounds, patternGrid, patternThumb;
    private float patternScroll, patternMaxScroll;
    private float? patternScrollGrab;
    private double patternMs = 125;
    private (double Minimum, double Maximum) patternIntervalRange = (120, 130);
    private (double Low, double High) otherPatternRange = (.5, 1);
    private bool PatternSearchInput => DockContentInputAvailable && PanelVisible(DockPanel.PatternSearch)
        && menu < 0 && contextItems.Count == 0 && !panelMenuOpen;
    public bool PatternSearchNeedsRedraw => patternTask is { IsCompleted: true } && PanelVisible(DockPanel.PatternSearch)
        && !LibraryVisible && !IsTestplaying && !RatingEditInProgress;
    internal IReadOnlyList<PatternMatch> PatternMatches => patternMatches;
    internal Rect PatternGrid => patternGrid;

    private void RetirePatternSearch()
    {
        patternCancellation?.Cancel();
        patternCancellation?.Dispose();
        patternCancellation = null;
        if (patternTask is { IsCompleted: false }) retiredDifficultyWork.Add(patternTask);
        patternTask = null;
        submittedPatternQuery = null;
        patternQuery = patternQuery with { Reference = null };
        patternIndex = null; patternSnapshot = null; patternError = null;
        patternMatches = []; patternThumbnails.Clear();
        patternScrollGrab = null; patternScroll = patternMaxScroll = 0;
        patternSearchBounds = patternGrid = patternThumb = default;
    }

    private void PumpPatternSearch()
    {
        if (RatingEditInProgress || history.HasActiveTransaction || LegacyDropletRefreshBusy || contentDragPreview) return;
        var snapshot = convertedSnapshot;
        var source = conversion;
        var timing = renderedTiming;
        if (snapshot is null || source is null || timing is null) return;
        bool changed = !ReferenceEquals(patternSnapshot, snapshot);
        if (changed || submittedPatternQuery != patternQuery)
        {
            patternCancellation?.Cancel();
            patternMatches = []; patternThumbnails.Clear(); patternError = null;
            if (changed) patternIndex = null;
            else patternScroll = 0;
            if (patternTask is { IsCompleted: false }) { submittedPatternQuery = null; return; }
            patternCancellation?.Dispose();
            patternTask = null;
            patternSnapshot = snapshot;
            submittedPatternQuery = patternQuery;
            if (!source.Success) { patternError = source.Diagnostics.FirstOrDefault(); return; }

            var index = patternIndex;
            var events = playableObjects;
            var query = patternQuery;
            patternCancellation = new();
            var token = patternCancellation.Token;
            patternTask = Task.Run(() =>
            {
                index ??= new PatternSearch(snapshot, source, events, timing, token);
                return (index, index.Find(query, token));
            }, token);
        }
        if (patternTask is not { IsCompleted: true } completed) return;
        patternTask = null;
        if (completed.IsCompletedSuccessfully)
            (patternIndex, patternMatches) = completed.Result;
        else if (completed.Exception is { } error)
            patternError = L.Get("gallery.error.conversion", error.GetBaseException().Message);
    }

    private void DrawPatternSearch(ICanvas c, Rect bounds)
    {
        PumpPatternSearch();
        patternSearchBounds = bounds;
        patternGrid = default;
        patternThumb = default;
        if (bounds.Width < 32 || bounds.Height < 32) return;
        c.Clip(bounds);
        float x = bounds.X, y = bounds.Y, w = bounds.Width;
        bool narrow = w < 264;
        var query = patternQuery;
        int columns = narrow ? 2 : 4;
        float unit = (w + 4) / columns;
        Mode(0, PatternSearchMode.Difficulty, L.Get("song.difficulty"));
        Mode(1, PatternSearchMode.Spacing, L.Get("patternSearch.spacing"));
        Mode(2, PatternSearchMode.Type, L.Get("inspector.type"));
        Mode(3, PatternSearchMode.Similar, L.Get("patternSearch.similar"));
        y += (narrow ? 60 : 30) + 4;

        switch (query.Mode)
        {
            case PatternSearchMode.Type:
                Type(0, PatternType.EdgeDash, L.Get("patternSearch.edge"));
                Type(1, PatternType.HyperChain, L.Get("patternSearch.chain"));
                Type(2, PatternType.Dash, L.Get("movement.dash"));
                Type(3, PatternType.HyperDash, L.Get("movement.hyperdash"));
                y += 60;
                if (query.Type == PatternType.EdgeDash)
                {
                    c.Text(L.Get("patternSearch.margin"), x, y + 6, 11, Muted, w * .64f);
                    Numeric(x + w * .64f, w * .36f, query.EdgePixels, L.Get("patternSearch.pixels"),
                        value => patternQuery = patternQuery with { EdgePixels = value });
                    y += 30;
                }
                break;
            case PatternSearchMode.Spacing:
                float choiceWidth = narrow ? w : Math.Min(w * .46f, 174);
                float start = narrow ? x : x + choiceWidth + 10;
                float span = bounds.Right - start, half = (span - 6) / 2;
                string ds = L.Get("patternSearch.ds");
                string speed = L.Get("patternSearch.velocity");
                if (!narrow) Caption(x, choiceWidth, "patternSearch.measure");
                Choice(new(x, narrow ? y : y + 17, choiceWidth, 26), query.PixelsPerMs ? speed : ds, () =>
                {
                    Option(ds, !query.PixelsPerMs, () => SetUnits(false));
                    Option(speed, query.PixelsPerMs, () => SetUnits(true));
                });
                if (narrow) y += 31;
                RangeCaptions(start, half);
                y += 17;
                string suffix = query.PixelsPerMs ? L.Get("patternSearch.speed") : "×";
                Numeric(start, half, query.Minimum, suffix, value => patternQuery = patternQuery with { Minimum = value });
                Numeric(start + half + 6, half, query.Maximum, suffix, value => patternQuery = patternQuery with { Maximum = value });
                y += 32;
                string any = L.Get("patternSearch.any");
                string beat = L.Get("patternSearch.beat");
                string exact = L.Get("patternSearch.exact");
                string range = L.Get("patternSearch.intervalRange");
                bool useRange = !query.AnyInterval && query.IntervalRangeMs.HasValue;
                bool useExact = !query.AnyInterval && query.IntervalMs.HasValue;
                bool useSnap = !query.AnyInterval && !useRange && !useExact;
                if (!narrow || query.AnyInterval) Caption(x, choiceWidth, "patternSearch.timing");
                if (useSnap || useExact) Caption(start, span, "patternSearch.interval");
                if (!useRange) y += 17;
                Choice(new(x, !narrow && useRange ? y + 17 : y, query.AnyInterval ? w : choiceWidth, 26),
                    query.AnyInterval ? any : useRange ? range : useExact ? exact : beat, () =>
                {
                    Option(any, query.AnyInterval, () => patternQuery = patternQuery with { AnyInterval = true });
                    Option(beat, useSnap, () => patternQuery = patternQuery with { AnyInterval = false, IntervalMs = null, IntervalRangeMs = null });
                    Option(exact, useExact, () => patternQuery = patternQuery with { AnyInterval = false, IntervalMs = patternMs, IntervalRangeMs = null });
                    Option(range, useRange, () => patternQuery = patternQuery with { AnyInterval = false, IntervalMs = null, IntervalRangeMs = patternIntervalRange });
                });
                if (query.AnyInterval) { y += 34; break; }
                if (narrow) y += 30;
                if (query.IntervalRangeMs is { } interval)
                {
                    RangeCaptions(start, half);
                    y += 17;
                    Numeric(start, half, interval.Minimum, L.Get("patternSearch.ms"), value => SetIntervalRange(value, interval.Maximum));
                    Numeric(start + half + 6, half, interval.Maximum, L.Get("patternSearch.ms"), value => SetIntervalRange(interval.Minimum, value));
                }
                else if (query.IntervalMs is { } ms)
                    Numeric(start, span, ms, L.Get("patternSearch.ms"), value => patternQuery = patternQuery with { IntervalMs = patternMs = value });
                else
                {
                    int snap = Array.IndexOf(SnapDivisors, query.SnapDivisor);
                    Chip(new(start, y, 28, 26), "−", () => SetSnap(snap - 1), enabled: snap > 0);
                    string label = L.Get("patternSearch.beatFraction", query.SnapDivisor);
                    float size = Math.Clamp(12 * (span - 60) / Math.Max(1, c.MeasureText(label, 12)), 9, 12);
                    c.Text(label, (start + bounds.Right - c.MeasureText(label, size)) / 2, y + 5, size, Foreground, span - 56);
                    Chip(new(bounds.Right - 28, y, 28, 26), "+", () => SetSnap(snap + 1), enabled: snap + 1 < SnapDivisors.Length);
                }
                y += 34;
                break;
            case PatternSearchMode.Similar:
                Chip(new(x, y, w, 26), L.Get("patternSearch.copy"), Capture,
                    enabled: patternIndex is not null && !RatingEditInProgress && !history.HasActiveTransaction);
                y += 31;
                float gap = (w - 6) / 2;
                Caption(x, gap, "patternSearch.positionTolerance");
                Caption(x + gap + 6, gap, "patternSearch.timeTolerance");
                y += 17;
                Numeric(x, gap, query.ToleranceX, L.Get("patternSearch.pixels"), value => patternQuery = patternQuery with { ToleranceX = value });
                Numeric(x + gap + 6, gap, query.ToleranceMs, L.Get("patternSearch.ms"), value => patternQuery = patternQuery with { ToleranceMs = value });
                y += 32;
                if (query.Reference is { } reference)
                {
                    c.Text($"{Time(reference.StartMs)} – {Time(reference.EndMs)}", x, y + 2, 11, Muted, w);
                    y += 22;
                }
                break;
        }

        string hardest = L.Get("patternSearch.hardest"), earliest = L.Get("patternSearch.time");
        string count = L.Get("patternSearch.count", patternMatches.Count);
        float sortWidth = Math.Min(w, Math.Max(c.MeasureText(L.Get("library.sortBy", hardest), 11),
            c.MeasureText(L.Get("library.sortBy", earliest), 11)) + 36);
        bool stack = c.MeasureText(count, 11) + 8 + sortWidth > w;
        c.Text(count, x, y + (stack ? 0 : 6), 11, Muted, w);
        if (stack) { y += 18; sortWidth = w; }
        Choice(new(bounds.Right - sortWidth, y, sortWidth, 26), L.Get("library.sortBy", query.HardestFirst ? hardest : earliest), () =>
        {
            Option(hardest, query.HardestFirst, () => patternQuery = patternQuery with { HardestFirst = true });
            Option(earliest, !query.HardestFirst, () => patternQuery = patternQuery with { HardestFirst = false });
        });
        y += 32;
        if (bounds.Bottom > y) DrawPatternResults(c, new(x, y, w, bounds.Bottom - y));
        c.Unclip();

        void Mode(int i, PatternSearchMode mode, string label)
            => Chip(new(x + i % columns * unit, y + i / columns * 30, unit - 4, 26), label,
                () => patternQuery = patternQuery with { Mode = mode, HardestFirst = mode == PatternSearchMode.Difficulty || patternQuery.HardestFirst }, query.Mode == mode);

        void Type(int i, PatternType type, string label)
            => Chip(new(x + i % 2 * (w + 4) / 2, y + i / 2 * 30, (w - 4) / 2, 26), label,
                () => patternQuery = patternQuery with { Type = type }, query.Type == type);

        void Chip(Rect r, string label, Action action, bool active = false, bool enabled = true)
        {
            float size = Math.Clamp(11 * (r.Width - 8) / Math.Max(1, c.MeasureText(label, 11, active)), 9, 11);
            float padding = Math.Max(4, (r.Width - c.MeasureText(label, size, active)) / 2);
            Button(c, r, label, action, active, enabled, fontSize: size, textPadding: padding, textRightPadding: 2);
        }

        void Caption(float left, float width, string key)
        {
            string label = L.Get(key);
            float size = Math.Clamp(11 * width / Math.Max(1, c.MeasureText(label, 11)), 9, 11);
            c.Text(label, left, y, size, Muted, width);
        }

        void RangeCaptions(float left, float half)
        {
            Caption(left, half, "patternSearch.minimum");
            Caption(left + half + 6, half, "patternSearch.maximum");
        }

        void Option(string label, bool active, Action select) => contextItems.Add(new(label, select, Active: active));

        void Choice(Rect r, string label, Action populate)
        {
            float size = Math.Clamp(11 * (r.Width - 28) / Math.Max(1, c.MeasureText(label, 11)), 9, 11);
            Button(c, r, label, Open, fontSize: size, textPadding: 7, textRightPadding: 20);
            c.Text("▾", r.Right - 16, r.Y + 5, 12, Muted, 14);

            void Open()
            {
                contextItems.Clear();
                populate();
                float menuWidth = Math.Min(width, Math.Max(180, r.Width));
                contextBounds = new(Math.Clamp(r.X, 0, width - menuWidth),
                    Math.Clamp(r.Bottom + 2, 0, Math.Max(0, height - ContextMenuHeight)), menuWidth, ContextMenuHeight);
            }
        }

        void Numeric(float left, float width, double value, string suffix, Action<double> apply)
        {
            var r = new Rect(left, y, Math.Max(22, width), 26);
            int index = fields.Count;
            bool focused = editField == index;
            c.Fill(r, Background, 4);
            c.Stroke(r, focused ? fieldError.Length > 0 ? Error : Accent : Grid, radius: 4);
            string text = focused ? editBuffer : Number(value);
            float available = Math.Max(1, r.Width - 13 - c.MeasureText(suffix, 11));
            DrawInputText(c, new(r.X + 5, r.Y + 5, available, 18), text, 12, focused, "numeric:" + index);
            c.Text(suffix, r.X + 8 + Math.Min(available, c.MeasureText(text, 12)), y + 6, 11, Muted);
            fields.Add(new(r, L.Get("patternSearch.title"), value, v => apply(Math.Max(0, v)), false, Preference: true));
        }

        void SetIntervalRange(double minimum, double maximum)
        {
            patternIntervalRange = (minimum, maximum);
            patternQuery = patternQuery with { IntervalRangeMs = patternIntervalRange };
        }

        void SetSnap(int i) => patternQuery = patternQuery with { SnapDivisor = SnapDivisors[i] };

        void SetUnits(bool speed)
        {
            if (speed == patternQuery.PixelsPerMs) return;
            (patternQuery, otherPatternRange) = (patternQuery with
            {
                PixelsPerMs = speed, Minimum = otherPatternRange.Low, Maximum = otherPatternRange.High
            }, (patternQuery.Minimum, patternQuery.Maximum));
        }

        void Capture()
        {
            var reference = patternIndex?.Capture(ClipboardSelectedParentIds());
            if (reference is null) { SetNotice(L.Get("patternSearch.select")); return; }
            patternQuery = patternQuery with { Reference = reference };
        }
    }

    private void DrawPatternResults(ICanvas c, Rect bounds)
    {
        bool spacing = patternQuery.Mode == PatternSearchMode.Spacing;
        const float header = 24, bar = 10;
        float minimumWidth = spacing ? 304 : 248;
        var horizontal = PrepareDockHorizontal(DockPanel.PatternSearch,
            bounds with { Width = Math.Max(1, bounds.Width - bar) }, minimumWidth);
        var viewport = horizontal.Viewport;
        patternGrid = new(bounds.X, bounds.Y + header, bounds.Width, Math.Max(0, viewport.Height - header));
        if (patternGrid.Height <= 0) return;
        float left = viewport.X - horizontal.Offset;
        float extra = horizontal.ContentWidth - minimumWidth;
        float timeX = left + 68 + extra * .44f;
        float durationX = timeX + 74 + extra * .22f;
        float spacingX = durationX + 46 + extra * .14f;
        float strainX = spacingX + (spacing ? 56 : 0);
        float right = left + horizontal.ContentWidth;
        var grid = patternGrid with { Width = viewport.Width };
        c.Clip(viewport);
        c.Fill(viewport with { Height = header }, Surface);
        Heading(left, timeX, L.Get("gallery.defaultName"));
        Heading(timeX, durationX, L.Get("ui.timeField"), false);
        Heading(durationX, spacingX, L.Get("patternSearch.ms"));
        if (spacing) Heading(spacingX, strainX, L.Get(patternQuery.PixelsPerMs ? "patternSearch.speed" : "osu.distanceSpacing"));
        Heading(strainX, right, L.Get("patternSearch.strain"), true);
        c.Unclip();
        DrawDockHorizontal(c, horizontal);

        c.Clip(grid);
        if (patternIndex is null || patternMatches.Count == 0)
        {
            patternMaxScroll = 0;
            string label = patternError ?? L.Get(patternTask is not null ? "gallery.loading"
                : patternQuery.Mode == PatternSearchMode.Similar && patternQuery.Reference is null ? "patternSearch.select"
                : patternQuery.HasInvalidRange ? "patternSearch.range" : "patternSearch.empty");
            float y = grid.Y + 10;
            if (c.MeasureText(label, 12) <= grid.Width - 8)
                c.Text(label, grid.X + 4, y, 12, patternError is null ? Muted : Error, grid.Width - 8);
            else
                foreach (string line in WrapDiagnosticPreview(c, [label], 12, grid.Width - 8, maximumLines: 5))
                {
                    c.Text(line, grid.X + 4, y, 12, patternError is null ? Muted : Error, grid.Width - 8);
                    y += 17;
                }
            c.Unclip();
            return;
        }
        float totalHeight = patternMatches.Count * PatternRowHeight;
        patternMaxScroll = Math.Max(0, totalHeight - grid.Height);
        patternScroll = Math.Clamp(patternScroll, 0, patternMaxScroll);
        int first = (int)(patternScroll / PatternRowHeight);
        int last = Math.Min(patternMatches.Count, (int)Math.Ceiling((patternScroll + grid.Height) / PatternRowHeight));
        if (patternThumbnails.Count > Math.Max(64, 2 * (last - first))) patternThumbnails.Clear();
        var culture = System.Globalization.CultureInfo.GetCultureInfo(L.Language);
        for (int i = first; i < last; i++)
        {
            var match = patternMatches[i];
            float y = grid.Y + i * PatternRowHeight - patternScroll;
            var row = new Rect(grid.X, y, grid.Width, PatternRowHeight);
            bool hover = grid.Contains(mouseX, mouseY) && row.Contains(mouseX, mouseY);
            c.Fill(row, hover ? HoverSurface : i % 2 == 0 ? Background : Panel);
            var image = new Rect(left + 1, y + 1, timeX - left - 2, PatternRowHeight - 2);
            if (!patternThumbnails.TryGetValue(i, out var preview))
            {
                var data = patternIndex.Preview(match, out double width);
                patternThumbnails[i] = preview = (new object(), data, width);
            }
            c.CachedPreview((preview.Key, skin), image, (target, local) =>
            {
                var data = preview.Data;
                double padding = CatchSize.FruitRadius(data.CircleSize) * 2.4;
                double height = (data.EndTimeMs - data.StartTimeMs) * CatchScrollTiming.PixelsPerMs(data.ApproachRate, 512);
                double zoom = Math.Min((local.Width - 10) / (preview.Width + padding), (local.Height - 10) / (height + padding));
                zoom = Math.Clamp(zoom, .00001, .55);
                DrawPatternGeometry(target, data, local, (float)(512 * zoom), local.Y + (float)(local.Height + height * zoom) / 2);
            });
            Cell(timeX, durationX, Time(match.StartMs), hover ? Accent : Foreground);
            Cell(durationX, spacingX, (match.EndMs - match.StartMs).ToString("0.##", culture), Muted);
            if (spacing) Cell(spacingX, strainX, match.Spacing.ToString("0.###", culture), Accent);
            Cell(strainX, right, match.Strain.ToString("0.0000", culture), Foreground);
            c.Line(row.X, row.Bottom, row.Right, row.Bottom, Grid);

            void Cell(float start, float end, string value, uint colour)
            {
                c.Line(start, y, start, row.Bottom, Grid);
                float size = Math.Clamp(11 * (end - start - 8) / Math.Max(1, c.MeasureText(value, 11)), 9, 11);
                float x = Math.Max(start + 3, end - 6 - c.MeasureText(value, size));
                c.Text(value, x, y + (PatternRowHeight - size - 4) / 2, size, colour, end - x - 2);
            }
        }
        c.Unclip();
        if (patternMaxScroll > 0)
        {
            float h = Math.Min(grid.Height, Math.Max(18, grid.Height * grid.Height / totalHeight));
            patternThumb = new(patternGrid.Right - 8, grid.Y + (grid.Height - h) * patternScroll / patternMaxScroll, 7, h);
            c.Fill(patternThumb, patternScrollGrab.HasValue || patternThumb.Contains(mouseX, mouseY) ? Accent : Muted, 3);
        }

        void Heading(float start, float end, string label, bool? hardest = null)
        {
            bool active = hardest == patternQuery.HardestFirst;
            c.Line(start, bounds.Y, start, grid.Y, Grid);
            c.Text(label, start + 5, bounds.Y + 4, 11, active ? Accent : Foreground, end - start - 8, active);
            if (hardest is not { } order) return;
            float x = Math.Max(start, viewport.X), limit = Math.Min(end, viewport.Right);
            if (x < limit) hits.Add(new(new(x, bounds.Y, limit - x, header),
                () => patternQuery = patternQuery with { HardestFirst = order }, true));
        }
    }

    private bool PatternSearchPointer(float x, float y, int button, bool doubleClick = false)
    {
        if (!PatternSearchInput || !patternSearchBounds.Contains(x, y)) return false;
        if (button != 0) return true;
        if (editField >= 0 && editField < fields.Count && fields[editField].Bounds.Contains(x, y))
        { FocusInput("numeric:" + editField, editBuffer, x, selectAll: doubleClick); return true; }
        if (!CommitField()) return true;
        if (patternGrid.Contains(x, y))
        {
            if (patternThumb.Height > 0 && x >= patternThumb.X - 2)
            {
                patternScrollGrab = patternThumb.Contains(x, y) ? y - patternThumb.Y : patternThumb.Height / 2;
                MovePatternScroll(y);
            }
            else if (doubleClick)
            {
                int row = (int)((y - patternGrid.Y + patternScroll) / PatternRowHeight);
                if ((uint)row < patternMatches.Count && patternIndex is not null && ReferenceEquals(patternSnapshot, convertedSnapshot)
                    && !RatingEditInProgress && !history.HasActiveTransaction)
                {
                    var match = patternMatches[row];
                    tool = Tool.Select;
                    SelectObjects(patternIndex.SourceIds(match));
                    SeekTo(match.StartMs);
                }
            }
            return true;
        }
        if (doubleClick) return true;
        for (int i = hits.Count - 1; i >= 0; i--)
            if (hits[i].Bounds.Contains(x, y)) { if (hits[i].Enabled) hits[i].Action(); return true; }
        for (int i = 0; i < fields.Count; i++)
            if (fields[i].Bounds.Contains(x, y))
            {
                FocusField(i);
                editBuffer = fields[i].Value.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
                SelectInput("numeric:" + i, editBuffer);
                break;
            }
        return true;
    }

    private void MovePatternScroll(float y)
    {
        if (patternScrollGrab is { } grab && patternGrid.Height > patternThumb.Height)
            patternScroll = Math.Clamp((y - patternGrid.Y - grab) / (patternGrid.Height - patternThumb.Height), 0, 1) * patternMaxScroll;
    }
}
