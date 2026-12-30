using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private int firstDifficultyTab;
    private float tabRemainder, tabDragX, tabDragY, tabAvailable;
    private float[] tabWidths = [];
    private bool tabPointer, tabMoved, tabOverflow;
    private int tabPressed;
    private readonly HashSet<int> truncatedTabs = [];
    private int[] difficultyTabOrder = [];
    private bool difficultySortPending = true;
    private bool difficultyTabsManuallyOrdered;
    private readonly HashSet<Guid> pinnedDifficulties = [];
    private int[]? tabOrderBeforeDrag;
    private int tabFirstBeforeDrag;
    private float tabRemainderBeforeDrag;
    private const int DifficultyRowHeight = 44;
    private int DifficultyRowLimit => (int)(height * .6f / DifficultyRowHeight);
    private bool difficultyTabsExpanded;
    private readonly List<int> difficultyRowStarts = [];
    private int firstDifficultyRow, visibleDifficultyRows, tabRowBeforeDrag;
    private int tabControlsStart, tabControlsEnd;
    internal Rect DifficultyRowsButton { get; private set; }
    private bool DifficultyRowsInput => difficultyTabsExpanded && DockContentInputAvailable
        && !AcknowledgementsVisible && !updatesPage && (!mediaOpening || mediaPreparationInEditor) && !OsuLinkPickerVisible;

    private void ToggleDifficultyRows()
    {
        difficultyTabsExpanded = !difficultyTabsExpanded;
        firstDifficultyRow = 0;
        tabRemainder = 0;
        RevealDifficultyTab();
    }

    private void ScrollDifficultyRows(int delta) =>
        firstDifficultyRow = Math.Clamp(firstDifficultyRow + delta, 0, Math.Max(0, difficultyRowStarts.Count - visibleDifficultyRows));

    private void DifficultyRowsPointerDown(float x, float y, int button)
    {
        if (contextItems.Count > 0)
        {
            if (button == 0) ActivateContextMenu(x, y);
            else contextItems.Clear();
            return;
        }
        if (!difficultyTabStrip.Contains(x, y))
        {
            ToggleDifficultyRows();
            return;
        }
        if (button == 2) { DifficultyTabContext(x, y); return; }
        if (button != 0 || BeginTabPointer(x, y)) return;
        for (int i = tabControlsStart; i < tabControlsEnd && i < hits.Count; i++)
            if (hits[i].Bounds.Contains(x, y)) { if (hits[i].Enabled) hits[i].Action(); return; }
    }

    private bool IsDifficultyPinned(int index) => pinnedDifficulties.Contains(difficulties[index].Id);
    private int[] DifficultyTabOrder
    {
        get
        {
            if (difficultyTabOrder.Length != difficulties.Count)
            {
                difficultyTabOrder = difficultyTabOrder.Where(i => i < difficulties.Count)
                    .Concat(Enumerable.Range(0, difficulties.Count).Except(difficultyTabOrder))
                    .OrderByDescending(IsDifficultyPinned).ToArray();
                difficultySortPending = true;
            }
            return difficultyTabOrder;
        }
    }

    private void CompleteDifficultySort()
    {
        var order = DifficultyTabOrder;
        if (!difficultySortPending || RatingEditInProgress || tabPointer) return;
        for (int i = 0; i < difficulties.Count; i++) _ = DifficultyRating(i);
        if (difficulties.Any(d => d.RatingTask is not null)) return;
        var sorted = difficultyTabsManuallyOrdered ? order : order.OrderByDescending(IsDifficultyPinned)
            .ThenBy(i => difficulties[i].RatingFailed
                ? double.PositiveInfinity : difficulties[i].Stars ?? double.PositiveInfinity).ToArray();
        difficultySortPending = false;
        if (sorted.SequenceEqual(order)) return;
        difficultyTabOrder = sorted;
        firstDifficultyTab = 0; tabRemainder = 0; revealDifficultyTabs = true;
    }

    private int AdjacentDifficulty(bool previous)
    {
        var order = DifficultyTabOrder;
        int position = Array.IndexOf(order, activeDifficulty);
        return order[(position + (previous ? order.Length - 1 : 1)) % order.Length];
    }

    private void ToggleDifficultyPin(int index)
    {
        if (!pinnedDifficulties.Remove(difficulties[index].Id)) pinnedDifficulties.Add(difficulties[index].Id);
        difficultyTabOrder = DifficultyTabOrder.OrderByDescending(IsDifficultyPinned).ToArray();
        difficultySortPending = true;
        firstDifficultyTab = firstDifficultyRow = 0; tabRemainder = 0; revealDifficultyTabs = false;
    }

    private bool BeginTabPointer(float x, float y)
    {
        if (menu >= 0 || contextItems.Count > 0) return false;
        int hit = difficultyTabTargets.FindIndex(t => t.Bounds.Contains(x, y));
        if (hit < 0 || !CommitField()) return false;
        tabPointer = true; tabMoved = false; tabPressed = difficultyTabTargets[hit].Index;
        tabDragX = x; tabDragY = y; tabOrderBeforeDrag = (int[])DifficultyTabOrder.Clone();
        tabRowBeforeDrag = firstDifficultyRow;
        tabFirstBeforeDrag = firstDifficultyTab; tabRemainderBeforeDrag = tabRemainder;
        return true;
    }

    private void MoveTabPointer(float x, float y)
    {
        if (Math.Abs(x - tabDragX) > 4 || difficultyTabsExpanded && Math.Abs(y - tabDragY) > 4) tabMoved = true;
        if (!tabMoved) return;
        if (difficultyTabsExpanded)
        {
            if (y < difficultyTabStrip.Y + 10) ScrollDifficultyRows(-1);
            if (y >= difficultyTabStrip.Bottom - 10) ScrollDifficultyRows(1);
        }
        else if (tabOverflow && difficultyTabTargets.Count > 0)
        {
            float left = difficultyTabStrip.X + 32, right = left + tabAvailable;
            float offset = tabWidths.Take(firstDifficultyTab).Sum(w => w + 6) + tabRemainder;
            offset = Math.Clamp(offset + (x < left + 20 ? -24 : x > right - 20 ? 24 : 0),
                0, Math.Max(0, tabWidths.Sum(w => w + 6) - 6 - tabAvailable));
            firstDifficultyTab = 0;
            while (firstDifficultyTab < tabWidths.Length - 1 && offset >= tabWidths[firstDifficultyTab] + 6)
                offset -= tabWidths[firstDifficultyTab++] + 6;
            tabRemainder = offset;
        }
        var order = DifficultyTabOrder.ToList();
        int from = order.IndexOf(tabPressed), to = from;
        foreach (var target in difficultyTabTargets)
        {
            if (target.Index == tabPressed || IsDifficultyPinned(target.Index) != IsDifficultyPinned(tabPressed)) continue;
            int position = order.IndexOf(target.Index);
            float centre = target.Bounds.X + target.Bounds.Width / 2;
            bool above = difficultyTabsExpanded && y < target.Bounds.Y - 3;
            bool below = difficultyTabsExpanded && y >= target.Bounds.Bottom + 3;
            if (position < from && (above || !below && x <= centre)) { to = position; break; }
            if (position > from && (below || !above && x >= centre)) to = position;
        }
        if (to != from)
        {
            order.RemoveAt(from); order.Insert(to, tabPressed);
            difficultyTabOrder = order.ToArray();
        }
        revealDifficultyTabs = false;
    }

    private void FinishTabPointer(bool cancel)
    {
        if (!tabPointer) return;
        if (cancel && tabOrderBeforeDrag is not null)
        {
            difficultyTabOrder = tabOrderBeforeDrag;
            firstDifficultyRow = tabRowBeforeDrag;
            firstDifficultyTab = tabFirstBeforeDrag; tabRemainder = tabRemainderBeforeDrag;
        }
        else if (tabMoved && tabOrderBeforeDrag is not null && !DifficultyTabOrder.SequenceEqual(tabOrderBeforeDrag))
            difficultyTabsManuallyOrdered = true;
        tabPointer = false; tabOrderBeforeDrag = null;
    }

    public Action<string>? RequestOpenExternalPath { get; set; }
    private readonly List<(Rect Bounds, int Index)> difficultyTabTargets = [];

    internal Rect DifficultyTabBounds(int index) => difficultyTabTargets.FirstOrDefault(t => t.Index == index).Bounds;

    private bool DifficultyTabContext(float x, float y)
    {
        var target = difficultyTabTargets.FindIndex(t => t.Bounds.Contains(x, y));
        if (target < 0) return false;
        var difficulty = difficulties[difficultyTabTargets[target].Index];
        var entry = WorkspaceSession?.Manifest.Difficulties.FirstOrDefault(d => d.Id == difficulty.Id);
        string? osu = entry?.ExportTarget ?? entry?.Source ?? difficulty.History.Document.SourcePath;
        if (osu is not null && !Path.GetExtension(osu).Equals(".osu", StringComparison.OrdinalIgnoreCase)) osu = null;
        string? catchdiff = entry is null || WorkspaceSession is null ? null : Path.Combine(WorkspaceSession.Directory, entry.File);
        string? folder = catchdiff is not null ? Path.GetDirectoryName(catchdiff) : osu is not null ? Path.GetDirectoryName(osu) : null;
        string? songsFolder = (osu ?? entry?.ExportTarget) is { } source ? Path.GetDirectoryName(source) : null;
        contextItems.Clear(); menu = -1;
        int index = difficultyTabTargets[target].Index;
        contextItems.Add(new(L.Get(IsDifficultyPinned(index) ? "project.unpinDifficulty" : "project.pinDifficulty"), () => ToggleDifficultyPin(index)));
        AddContextSeparator();
        contextItems.Add(new(L.Get("project.openCatchdiff"), () => RequestOpenExternalPath?.Invoke(catchdiff!), File.Exists(catchdiff)));
        contextItems.Add(new(L.Get("fad.export"), () => RequestFadExport?.Invoke(index)));
        contextItems.Add(new(L.Get("project.openFolder"), () => RequestOpenExternalPath?.Invoke(folder!), Directory.Exists(folder)));
        contextItems.Add(new(L.Get("sync.deleteLocal"), () => ShowDeleteDifficulty(index, localOnly: true), File.Exists(osu)));
        AddContextSeparator();
        contextItems.Add(new(L.Get("project.openOsu"), () => RequestOpenExternalPath?.Invoke(osu!), File.Exists(osu)));
        contextItems.Add(new(L.Get("project.openSongsFolder"), () => RequestOpenExternalPath?.Invoke(songsFolder!), Directory.Exists(songsFolder)));
        contextItems.Add(new(L.Get("sync.refresh"), () => { syncDifficulty = difficulty.Id; RefreshSynchronization(reviewResolved: true); }));
        if (!SearchingReference(index) && DifficultySyncState(index) == WorkspaceSyncState.Missing)
            contextItems.Add(new(L.Get("sync.markFaOnly"), () => MarkMissingDifficultyFaOnly(difficulty.Id)));
        contextItems.Add(new(L.Get("sync.delete"), () => ShowDeleteDifficulty(index)));
        float menuHeight = ContextMenuHeight;
        contextBounds = new(Math.Clamp(x, 0, Math.Max(0, width - 240)), Math.Clamp(y, 0, Math.Max(0, height - menuHeight)), 240, menuHeight);
        return true;
    }
    private bool revealDifficultyTabs = true;
    private void DrawDifficultyTooltip(ICanvas c)
    {
        if (LibraryVisible || ExportVisible || ErrorVisible || DiscardConfirmationVisible || SliderDialogVisible
            || TimeJumpVisible || languageMenuOpen || menu >= 0 || contextItems.Count > 0 || drag != DragKind.None) return;
        if (!tabPointer && DockContentInputAvailable && DifficultyRowsButton.Contains(mouseX, mouseY))
        {
            DrawPaletteTooltip(c, L.Get(difficultyTabsExpanded ? "project.collapseDifficultyTabs" : "project.expandDifficultyTabs"),
                DifficultyRowsButton, left: true, above: false, centered: true);
            return;
        }
        int hovered = difficultyTabTargets.FindIndex(t => t.Bounds.Contains(mouseX, mouseY));
        if (hovered < 0) return;
        string name = difficulties[difficultyTabTargets[hovered].Index].Name;
        if (!truncatedTabs.Contains(difficultyTabTargets[hovered].Index) || tabPointer) return;
        float maxWidth = Math.Min(640, width - 32);
        var lines = new List<string>();
        string line = "";
        var elements = System.Globalization.StringInfo.GetTextElementEnumerator(name);
        while (elements.MoveNext())
        {
            string element = elements.GetTextElement();
            if (line.Length > 0 && c.MeasureText(line + element, 12) > maxWidth - 20)
            { lines.Add(line); line = ""; }
            line += element;
        }
        lines.Add(line);
        float boxWidth = Math.Min(maxWidth, lines.Max(s => c.MeasureText(s, 12)) + 20), boxHeight = lines.Count * 18 + 14;
        float x = Math.Clamp(mouseX + 14, 8, Math.Max(8, width - boxWidth - 8));
        float y = Math.Clamp(mouseY + 20, 8, Math.Max(8, height - boxHeight - 8));
        c.Fill(new(x, y, boxWidth, boxHeight), Surface, 5);
        c.Stroke(new(x, y, boxWidth, boxHeight), Muted, 1, 5);
        for (int i = 0; i < lines.Count; i++) c.Text(lines[i], x + 10, y + 7 + i * 18, 12, Foreground, boxWidth - 20);
    }
    private Rect difficultyTabStrip, difficultyAddButton;

    private void OpenDifficultyChooser()
    {
        contextItems.Clear(); menu = -1;
        foreach (int i in DifficultyTabOrder)
        {
            int target = i;
            contextItems.Add(new(difficulties[i].Name, () => SwitchDifficulty(target), true,
                Color: i == activeDifficulty ? Accent : null));
        }
        contextBounds = new(12, 88, 280, ContextMenuHeight);
    }
    private int visibleDifficultyTabs = 1;
    private static readonly string catchIconPath = Path.Combine(AppContext.BaseDirectory, "assets", "icons", "osu", "RulesetCatch.png");

    private bool RatingEditInProgress => EditingTimingSamples || RotationVisible || SliderConversionBusy || deferredConversion || draftTrack != Guid.Empty || draftBanana != Guid.Empty
        || drag is DragKind.Objects or DragKind.SliderObject or DragKind.Anchor or DragKind.HandleIn or DragKind.HandleOut or DragKind.DraftHandle or DragKind.BananaStart or DragKind.BananaEnd;
    private static readonly SemaphoreSlim ratingWorkers = new(1);
    public double? CurrentStarRating => DifficultyRating(CurrentSession);
    public bool CurrentStarRatingFailed => CurrentSession.RatingFailed;
    public bool CurrentStarRatingRefreshing => CurrentSession.RatingTask is not null || RatingEditInProgress;
    public bool StarRatingsRefreshing
    {
        get
        {
            // Hidden tabs must also retire completed tasks, otherwise the host redraws forever.
            for (int i = 0; i < difficulties.Count; i++)
                if (difficulties[i].RatingTask is { IsCompleted: true }) _ = DifficultyRating(i);
            if (multiview is { } state)
                return difficulties.Any(d => d.RatingTask is not null) || state.Cross && state.External?.Session.RatingTask is not null;
            return difficultySortPending && HasEditorProject && !LibraryVisible
                || difficulties.Any(d => d.RatingTask is not null) || RatingEditInProgress;
        }
    }

    private bool RatingRefreshing(int index) => difficulties[index].RatingTask is not null
        || index == activeDifficulty && RatingEditInProgress;

    private double? DifficultyRating(int index) => DifficultyRating(difficulties[index]);

    private double? DifficultyRating(DifficultySession session)
    {
        var document = session.History.Document;
        bool matches = session.RatingSnapshot is not null && session.RatingCompensation == compensateTinyDroplets
            && session.RatingSnapshot.ContentEquals(document);
        if (session.RatingTask is { IsCompleted: true } completed)
        {
            difficultySortPending = true;
            session.RatingTask = null;
            if (!matches) session.RatingSnapshot = null;
            if (matches)
            {
                var result = completed.IsCompletedSuccessfully ? completed.Result : null;
                session.RatingFailed = result is null;
                if (result is { } rating)
                {
                    session.Stars = rating.Normal.Difficulty.StarRating;
                    session.EasyStars = rating.Easy;
                    session.HardRockStars = rating.HardRock;
                    session.StrainSamples = rating.Normal.Samples;
                }
                else SetNotice(L.Get("project.starCalculationFailed", session.Name));
            }
        }
        // Keep the previous complete result while a curve or banana shower is unfinished.
        if (session == CurrentSession && RatingEditInProgress) return session.Stars ?? 0;
        if (session.RatingTask is null && !matches)
        {
            difficultySortPending = true;
            var snapshot = document.DeepClone();
            bool compensation = compensateTinyDroplets;
            // Reuse the active editor's exported snapshot for background difficulty preprocessing.
            var ratingReadBack = session == CurrentSession && conversion is { Success: true }
                && !contentDragPreview && convertedWithCompensation == compensation
                && convertedSnapshot?.ContentEquals(snapshot) == true ? playableExport?.ReadBack : null;
            session.RatingSnapshot = snapshot; session.RatingCompensation = compensation; session.RatingFailed = false;
            var cancellation = session.RatingCancellation.Token;
            session.RatingTask = Task.Run(async () =>
            {
                try
                {
                    await ratingWorkers.WaitAsync(cancellation);
                    try
                    {
                        cancellation.ThrowIfCancellationRequested();
                        var readBack = ratingReadBack;
                        if (readBack is null)
                        {
                            var writeCache = new OsuWriteCache();
                            var converted = writeCache.Convert(snapshot, compensation);
                            if (!converted.Success) return ((CatchDifficultyCurveResult Normal, double Easy, double HardRock)?)null;
                            readBack = OsuBeatmapWriter.Serialize(snapshot, compensation, writeCache).ReadBack;
                        }
                        var objects = CatchDifficultyObjects.Create(readBack);
                        var hardRockObjects = CatchDifficultyObjects.Create(readBack, hardRock: true);
                        return (CatchDifficultyCalculator.CalculateWithCurve(objects, snapshot.CircleSize),
                            CatchDifficultyCalculator.Calculate(objects, snapshot.CircleSize * .5).StarRating,
                            CatchDifficultyCalculator.Calculate(hardRockObjects, Math.Min(10, snapshot.CircleSize * 1.3)).StarRating);
                    }
                    finally { ratingWorkers.Release(); }
                }
                catch (OperationCanceledException) { return null; }
                catch (Exception) { return null; }
            });
        }
        return session.Stars ?? 0;
    }

    private void DrawRatingSpinner(ICanvas c, float x, float y)
    {
        double angle = Environment.TickCount64 / 140.0;
        for (int i = 0; i < 8; i++)
        {
            double a = angle + i * Math.PI / 4;
            c.Line(x + (float)Math.Cos(a) * 3, y + (float)Math.Sin(a) * 3,
                x + (float)Math.Cos(a) * 5, y + (float)Math.Sin(a) * 5, Accent, 1.5f, (i + 1) / 8f);
        }
    }

    // osu!web's published star-rating colour stops; gamma-correct RGB interpolation.
    internal static uint DifficultyColour(double? stars)
    {
        if (stars is null || stars < 0.1) return 0xAAAAAA;
        double[] stops = [0.1, 1.25, 2, 2.5, 3.3, 4.2, 4.9, 5.8, 6.7, 7.7, 9];
        uint[] colours = [0x4290FB, 0x4FC0FF, 0x4FFFD5, 0x7CFF4F, 0xF6F05C, 0xFF8068, 0xFF4E6F, 0xC645B8, 0x6563DE, 0x18158E, 0x000000];
        if (stars >= 9) return 0;
        int right = Array.FindIndex(stops, s => s >= stars);
        if (right <= 0) return colours[0];
        double t = (stars.Value - stops[right - 1]) / (stops[right] - stops[right - 1]);
        uint result = 0;
        foreach (int shift in new[] { 16, 8, 0 })
        {
            double a = (colours[right - 1] >> shift) & 255, b = (colours[right] >> shift) & 255;
            result |= (uint)Math.Round(Math.Pow(Math.Pow(a, 2.2) * (1 - t) + Math.Pow(b, 2.2) * t, 1 / 2.2), MidpointRounding.AwayFromZero) << shift;
        }
        return result;
    }

    private void RevealDifficultyTab() => revealDifficultyTabs = true;

    private static string TabName(string name)
    {
        int[] characters = System.Globalization.StringInfo.ParseCombiningCharacters(name);
        return characters.Length > 16 ? name[..characters[16]] + "…" : name;
    }

    private static string FitTabName(ICanvas c, string name, float available)
    {
        if (c.MeasureText(name, 12, true) <= available) return name;
        int[] elements = System.Globalization.StringInfo.ParseCombiningCharacters(name);
        for (int length = elements.Length - 1; length > 0; length--)
            if (c.MeasureText(name[..elements[length]] + "…", 12, true) <= available) return name[..elements[length]] + "…";
        return "…";
    }

    private void DrawChromeTab(ICanvas c, Rect rect, uint colour)
    {
        const float radius = 8;
        c.Fill(rect, colour, radius);
        c.Fill(new(rect.X, rect.Y + radius, rect.Width, rect.Height - radius), colour);
        // Chrome-style concave shoulders join the tab to the content below.
        foreach (bool left in new[] { true, false })
        {
            var shoulder = new Rect(left ? rect.X - radius : rect.Right, rect.Bottom - radius, radius, radius);
            c.Clip(shoulder);
            c.Fill(shoulder, colour);
            c.Circle(left ? shoulder.X : shoulder.Right, shoulder.Y, radius, Chrome(0x191E26, Panel));
            c.Unclip();
        }
    }

    private static void DrawDifficultyPin(ICanvas c, float x, float y, uint colour)
    {
        const float stroke = 1.4f;
        c.Line(x + 3, y + 1, x + 11, y + 1, colour, stroke);
        c.Line(x + 4, y + 1, x + 5, y + 7, colour, stroke);
        c.Line(x + 10, y + 1, x + 9, y + 7, colour, stroke);
        c.Line(x + 5, y + 7, x + 2, y + 10, colour, stroke);
        c.Line(x + 9, y + 7, x + 12, y + 10, colour, stroke);
        c.Line(x + 2, y + 10, x + 2, y + 12, colour, stroke);
        c.Line(x + 12, y + 10, x + 12, y + 12, colour, stroke);
        c.Line(x + 2, y + 12, x + 12, y + 12, colour, stroke);
        c.Line(x + 7, y + 12, x + 7, y + 17, colour, stroke);
    }

    private void DrawDifficultyTabs(ICanvas c)
    {
        CompleteDifficultySort();
        var order = DifficultyTabOrder;
        difficultyTabTargets.Clear();
        truncatedTabs.Clear();
        float TabWidth(int target, string name) =>
            MathF.Ceiling(c.MeasureText(name, 12, true)) + 102 + (IsDifficultyPinned(target) ? 20 : 0);
        if (tabWidths.Length != order.Length) tabWidths = new float[order.Length];
        var widths = tabWidths;
        for (int i = 0; i < order.Length; i++) widths[i] = TabWidth(order[i], difficulties[order[i]].Name);
        float stripWidth = Math.Max(220, width - 24);
        float fullWidth = widths.Sum() + (widths.Length - 1) * 6;
        bool canExpand = widths.Length > 1 && fullWidth > stripWidth - 38 && DifficultyRowLimit >= 2;
        if (!canExpand && difficultyTabsExpanded) ToggleDifficultyRows();
        DifficultyRowsButton = canExpand ? new(width - 42, 48, 30, 28) : default;
        var external = multiview is { Cross: true } state ? state.External : null;
        float externalWidth = external is null ? 0 : Math.Min(width * .32f, c.MeasureText("B · " + external.Session.Name, 12, true) + 114);
        float available = stripWidth - (canExpand ? 70 : 38) - externalWidth;
        if (difficultyTabsExpanded)
        {
            DrawDifficultyRows(c, order, widths, available);
            return;
        }
        difficultyTabStrip = new(12, 40, stripWidth, DifficultyRowHeight);
        c.Fill(new(0, 40, width, DifficultyRowHeight), Chrome(0x191E26, Panel));
        float budget = available - (widths.Length - 1) * 6;
        if (fullWidth > available)
        {
            if (difficulties.Count > 8)
                for (int i = 0; i < order.Length; i++)
                    widths[i] = Math.Min(widths[i], TabWidth(order[i], TabName(difficulties[order[i]].Name)));
            else
            {
                float low = 132, high = widths.Max();
                for (int n = 0; n < 24; n++)
                {
                    float cap = (low + high) / 2;
                    if (widths.Sum(w => Math.Min(w, cap)) > budget) high = cap; else low = cap;
                }
                for (int i = 0; i < widths.Length; i++) widths[i] = Math.Min(widths[i], low);
            }
        }
        bool overflow = widths.Sum() > budget;
        if (overflow) available -= 64;
        for (int i = 0; i < widths.Length; i++) widths[i] = Math.Min(widths[i], available);
        tabAvailable = available; tabOverflow = overflow;
        if (!overflow) { firstDifficultyTab = 0; tabRemainder = 0; }
        firstDifficultyTab = Math.Clamp(firstDifficultyTab, 0, difficulties.Count - 1);
        int CountVisible(int first)
        {
            float used = -tabRemainder;
            int count = 0;
            for (int i = first; i < widths.Length; i++)
            {
                if (count > 0 && used + widths[i] > available) break;
                used += widths[i] + 6; count++;
            }
            return Math.Max(1, count);
        }
        if (revealDifficultyTabs)
        {
            tabRemainder = 0;
            int activePosition = Array.IndexOf(order, activeDifficulty);
            if (activePosition < firstDifficultyTab) firstDifficultyTab = activePosition;
            while (activePosition >= firstDifficultyTab + CountVisible(firstDifficultyTab)) firstDifficultyTab++;
            revealDifficultyTabs = false;
        }
        visibleDifficultyTabs = CountVisible(firstDifficultyTab);
        float x = difficultyTabStrip.X;
        if (external is not null)
        {
            var tab = new Rect(x, 46, externalWidth - 6, 38);
            DrawDifficultyTab(c, -1, tab, tab, true, external.Session);
            x += externalWidth;
        }
        if (overflow)
        {
            Button(c, new(x, 48, 30, 28), "‹", () => { firstDifficultyTab = Math.Max(0, firstDifficultyTab - 1); tabRemainder = 0; }, enabled: firstDifficultyTab > 0 || tabRemainder > 0);
            x += 32;
        }
        float tabLeft = x;
        if (overflow) c.Clip(new(tabLeft, 40, available, 44));
        x -= tabRemainder;
        for (int index = firstDifficultyTab; index < difficulties.Count && x < tabLeft + available; index++)
        {
            var rect = new Rect(x, 46, widths[index], 38);
            var hitRect = new Rect(Math.Max(tabLeft, rect.X), rect.Y, Math.Max(0, Math.Min(tabLeft + available, rect.Right) - Math.Max(tabLeft, rect.X)), rect.Height);
            DrawDifficultyTab(c, order[index], rect, hitRect, index + 1 >= order.Length || order[index + 1] != activeDifficulty);
            x = rect.Right + 6;
        }
        if (overflow)
        {
            c.Unclip(); x = tabLeft + available + 6;
            Button(c, new(x, 48, 30, 28), "›", () => { firstDifficultyTab = Math.Min(difficulties.Count - 1, firstDifficultyTab + 1); tabRemainder = 0; },
                enabled: firstDifficultyTab + visibleDifficultyTabs < difficulties.Count);
            x += 32;
        }
        DrawDifficultyTabButtons(c, canExpand ? DifficultyRowsButton.X - 32 : x);
    }

    private void DrawDifficultyRows(ICanvas c, int[] order, float[] widths, float available)
    {
        difficultyRowStarts.Clear();
        float used = 0;
        int activeRow = 0;
        for (int i = 0; i < order.Length; i++)
        {
            widths[i] = Math.Min(widths[i], available);
            if (i == 0 || used + widths[i] > available)
            {
                difficultyRowStarts.Add(i);
                used = 0;
            }
            if (order[i] == activeDifficulty) activeRow = difficultyRowStarts.Count - 1;
            used += widths[i] + 6;
        }
        visibleDifficultyRows = Math.Min(DifficultyRowLimit, difficultyRowStarts.Count);
        if (revealDifficultyTabs)
        {
            firstDifficultyRow = Math.Clamp(firstDifficultyRow, activeRow - visibleDifficultyRows + 1, activeRow);
            revealDifficultyTabs = false;
        }
        ScrollDifficultyRows(0);
        difficultyTabStrip = new(0, 40, width, visibleDifficultyRows * DifficultyRowHeight);
        c.Fill(difficultyTabStrip, Chrome(0x191E26, Panel));
        for (int row = firstDifficultyRow; row < firstDifficultyRow + visibleDifficultyRows; row++)
        {
            float x = 12, y = difficultyTabStrip.Y + (row - firstDifficultyRow) * DifficultyRowHeight;
            int end = row + 1 < difficultyRowStarts.Count ? difficultyRowStarts[row + 1] : order.Length;
            for (int i = difficultyRowStarts[row]; i < end; i++)
            {
                var rect = new Rect(x, y + 6, widths[i], 38);
                DrawDifficultyTab(c, order[i], rect, rect, i + 1 < end && order[i + 1] != activeDifficulty);
                x = rect.Right + 6;
            }
            c.Line(0, y + DifficultyRowHeight - 1, width, y + DifficultyRowHeight - 1, Grid);
        }
        DrawDifficultyTabButtons(c, DifficultyRowsButton.X - 32);
    }

    private void DrawDifficultyTabButtons(ICanvas c, float x)
    {
        tabControlsStart = hits.Count;
        difficultyAddButton = new(x, 48, 30, 28);
        Button(c, difficultyAddButton, "+", () =>
        {
            if (difficultyTabsExpanded) ToggleDifficultyRows();
            menu = menu == 3 ? -1 : 3;
        }, menu == 3, !MultiviewVisible);
        if (DifficultyRowsButton.Width > 0)
        {
            Button(c, DifficultyRowsButton, "", ToggleDifficultyRows, difficultyTabsExpanded, !MultiviewVisible);
            float cx = DifficultyRowsButton.X + 15, direction = difficultyTabsExpanded ? -1 : 1;
            uint colour = difficultyTabsExpanded ? Accent : Foreground;
            for (int y = 59; y <= 65; y += 6)
            {
                c.Line(cx - 5, y - 2 * direction, cx, y + 2 * direction, colour, 1.6f);
                c.Line(cx, y + 2 * direction, cx + 5, y - 2 * direction, colour, 1.6f);
            }
            if (difficultyTabsExpanded && difficultyRowStarts.Count > visibleDifficultyRows)
            {
                float bottom = difficultyTabStrip.Bottom - 36;
                Button(c, new(x, bottom, 30, 28), "▲", () => ScrollDifficultyRows(-1), enabled: firstDifficultyRow > 0);
                Button(c, new(x + 32, bottom, 30, 28), "▼", () => ScrollDifficultyRows(1),
                    enabled: firstDifficultyRow + visibleDifficultyRows < difficultyRowStarts.Count);
            }
        }
        tabControlsEnd = hits.Count;
    }

    private void DrawDifficultyTab(ICanvas c, int target, Rect rect, Rect hitRect, bool separator, DifficultySession? external = null)
    {
        var session = external ?? difficulties[target];
        if (external is null) difficultyTabTargets.Add((hitRect, target));
        bool active = session == CurrentSession;
        float x = rect.X, y = rect.Y, pin = external is null && IsDifficultyPinned(target) ? 20 : 0;
        string name = FitTabName(c, external is null ? session.Name : "B · " + session.Name, rect.Width - 102 - pin);
        if (external is null && name != session.Name) truncatedTabs.Add(target);
        double? stars = DifficultyRating(session);
        uint colour = DifficultyColour(stars);
        bool searching = external is null && SearchingReference(target);
        bool missing = searching || external is null && DifficultySyncState(target) == WorkspaceSyncState.Missing;
        if (missing) colour = 0xC4CAD2;
        bool hover = hitRect.Contains(mouseX, mouseY);
        if (tabPointer && tabMoved && target == tabPressed) c.Fill(rect, Chrome(0x2B3542, HoverSurface));
        if (active || hover) DrawChromeTab(c, rect, active ? Panel : Chrome(0x2B3542, HoverSurface));
        else if (separator) c.Line(rect.Right + 3, y + 10, rect.Right + 3, y + 27, Grid);
        if (active && difficultyTabsExpanded) c.Line(x + 5, rect.Bottom - 2, rect.Right - 5, rect.Bottom - 2, Accent, 2);
        float iconX = x + 9 + pin;
        if (pin > 0) DrawDifficultyPin(c, x + 8, y + 7, active ? Foreground : Muted);
        // A light backing keeps even the official black (9★+) icon readable on dark chrome.
        if (stars >= 6.7) c.Circle(iconX + 10, y + 16, 10, 0xE7EBF2);
        c.Image(catchIconPath, new(iconX, y + 6, 20, 20), colour);
        c.Text(name, x + 36 + pin, y + 8, 12, missing ? Chrome(0x718092, Muted) : active ? Foreground : Muted,
            rect.Width - 101 - pin, active);
        if (session.FaOnly) c.Text(L.Get("song.faOnly"),
            x + 36 + pin, y + 23, 9, Muted, rect.Width - 45 - pin);
        else if (missing) c.Text(L.Get(searching ? "sync.searchingReference" : "sync.missingBadge"),
            x + 36 + pin, y + 23, 9, Chrome(0x718092, Muted), rect.Width - 45 - pin);
        c.Text(stars is null ? L.Get("project.starsUnavailable") : L.Get("project.stars", stars.Value),
            rect.Right - 59, y + 9, 10, active ? Foreground : Muted, 47);
        if (session.RatingTask is not null || active && RatingEditInProgress) DrawRatingSpinner(c, rect.Right - 9, y + 29);
        if (external is null && DifficultyIsDirty(session)) c.Circle(rect.Right - 9, y + 16, 2.5f, Gold);
        else if (session.RatingFailed) c.Text("!", rect.Right - 12, y + 8, 12, Error, 10, true);
        if (!MultiviewVisible && !difficultyTabsExpanded) hits.Add(new(hitRect, () => SwitchDifficulty(target), true));
    }
}
