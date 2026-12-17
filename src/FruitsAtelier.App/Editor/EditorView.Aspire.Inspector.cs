using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private MapDocument? dtbDocument;
    private long dtbRevision;
    private readonly Dictionary<Guid, DtbElement> dtbParents = [];
    private readonly Dictionary<Guid, List<Guid>> dtbMembers = [];
    private readonly Dictionary<Guid, DtbGrid> dtbFrames = [];
    private readonly Dictionary<Guid, CurveTrack> dtbWalls = [];
    private readonly List<DtbGrid> drawFrames = [];
    private readonly List<Guid> drawMembers = [];
    private bool dtbInspectorCollapsed;
    private Guid emptyGridSelection;

    private bool IsDrawGroup(Guid group) => dtbFrames.TryGetValue(group, out var frame) && frame.Fill is { Mask: null };

    private void ContinueDrawing()
    {
        EnsureDtbIndex();
        if (drawFrames.Count == 0) return;
        var group = drawFrames[0].Group;
        SelectDtbGroup(group);
        if (SelectedDtb() is { Kind: DtbKind.Shape } selected) shapeOperation = (selected.Group, 1);
    }

    private DtbGrid? SelectedCutGrid()
    {
        if (!AspireEnabled || focusedCut == Guid.Empty || tool != Tool.Select || IsOsuCanvas || GridActive || FillingShape) return null;
        EnsureDtbIndex();
        return dtbFrames.TryGetValue(gridTarget, out var grid) && FocusedPath(grid) is not null ? grid : null;
    }

    private void SelectCut(DtbGrid grid, Guid path)
    {
        Select(Guid.Empty);
        gridTarget = grid.Group;
        focusedCut = path;
    }

    private DtbElement? GridElement(DtbGrid grid) =>
        dtbMembers.TryGetValue(grid.Group, out var members) ? dtbParents[members[0]] : grid.Hidden.FirstOrDefault()?.Dtb;

    private DtbElement? SelectedDtb()
    {
        if (!AspireEnabled) return null;
        if (SelectedCutGrid() is { } cutGrid) return GridElement(cutGrid);
        if (objectSelection.Count > 0)
            return DtbOf(selection) is { } value && objectSelection.Count ==
                (IsDrawGroup(value.Group) ? drawMembers.Count : dtbMembers[value.Group].Count) ? value : null;
        if (emptyGridSelection == Guid.Empty) return null;
        EnsureDtbIndex();
        return !dtbMembers.ContainsKey(emptyGridSelection) && dtbFrames.TryGetValue(emptyGridSelection, out var grid)
            ? grid.Hidden.FirstOrDefault()?.Dtb : null;
    }

    private DtbElement? DtbOf(Guid id)
    {
        if (id == Guid.Empty) return null;
        EnsureDtbIndex();
        return dtbParents.GetValueOrDefault(id);
    }

    private void EnsureDtbIndex()
    {
        if (!ReferenceEquals(dtbDocument, Document) || dtbRevision != history.ContentRevision)
        {
            dtbDocument = Document;
            dtbRevision = history.ContentRevision;
            dtbParents.Clear(); dtbMembers.Clear();
            dtbFrames.Clear(); dtbWalls.Clear();
            drawFrames.Clear(); drawMembers.Clear();
            foreach (var grid in Document.DtbGrids)
            {
                dtbFrames[grid.Group] = grid;
                if (grid.Fill is { Mask: null }) drawFrames.Add(grid);
            }
            var persisted = dtbFrames.Keys.ToHashSet();
            foreach (var fruit in Document.Fruits)
            {
                if (fruit.Dtb is not { } row) continue;
                Index(fruit.Id, row);
                if (row.Kind != DtbKind.Grid) continue;
                // Older projects only retain the surviving cells. Derive a frame
                // without adding project content until the next cut.
                if (!dtbFrames.TryGetValue(row.Group, out var grid))
                    dtbFrames[row.Group] = new() { Group = row.Group, Start = new(fruit.TimeMs, fruit.X), End = new(fruit.TimeMs, fruit.X) };
                else if (!persisted.Contains(row.Group))
                {
                    grid.Start = new(Math.Min(grid.Start.TimeMs, fruit.TimeMs), Math.Min(grid.Start.X, fruit.X));
                    grid.End = new(Math.Max(grid.End.TimeMs, fruit.TimeMs), Math.Max(grid.End.X, fruit.X));
                }
            }
            foreach (var track in Document.Tracks)
                if (track.Dtb is { } wall)
                {
                    Index(track.Id, wall);
                    dtbWalls.TryAdd(wall.Group, track);
                }
        }

        void Index(Guid parent, DtbElement element)
        {
            dtbParents[parent] = element;
            if (element.Kind == DtbKind.Shape && IsDrawGroup(element.Group)) drawMembers.Add(parent);
            if (!dtbMembers.TryGetValue(element.Group, out var members)) dtbMembers[element.Group] = members = [];
            members.Add(parent);
        }
    }

    private IEnumerable<Guid> ExpandDtbSelection(IEnumerable<Guid> ids)
    {
        HashSet<Guid>? expanded = null;
        foreach (var id in ids)
        {
            if (DtbOf(id) is not { } element) { yield return id; continue; }
            // Earlier difficulties and pasted selections can carry several hand-drawn groups.
            bool draw = IsDrawGroup(element.Group);
            if (!(expanded ??= []).Add(draw ? drawFrames[0].Group : element.Group)) continue;
            foreach (var member in draw ? drawMembers : dtbMembers[element.Group]) yield return member;
        }
    }

    private IEnumerable<DtbGrid> GridsFor(IEnumerable<Guid> ids)
    {
        if (Document.DtbGrids.Count == 0) return [];
        var groups = ids.Select(id => DtbOf(id)?.Group).ToHashSet();
        bool includeDraw = drawFrames.Any(g => groups.Contains(g.Group));
        return Document.DtbGrids.Where(g => groups.Contains(g.Group) || includeDraw && g.Fill is { Mask: null });
    }

    private void RemoveDtbGrids(HashSet<Guid> ids)
    {
        foreach (var grid in GridsFor(ids).ToArray()) Document.DtbGrids.Remove(grid);
    }

    private void SelectDtbGroup(Guid group)
    {
        EnsureDtbIndex();
        Guid primary = Document.Tracks.FirstOrDefault(t => t.Dtb?.Group == group)?.Id
            ?? Document.Fruits.FirstOrDefault(f => f.Dtb?.Group == group)?.Id ?? Guid.Empty;
        if (primary == Guid.Empty && IsDrawGroup(group)) primary = drawMembers.FirstOrDefault();
        if (primary != Guid.Empty) SelectObjects([primary], primary);
        else
        {
            Select(Guid.Empty);
            if (Document.DtbGrids.Any(g => g.Group == group)) emptyGridSelection = group;
        }
    }

    private static string SidesLabel(DtbSides side) => L.Get(side switch
    {
        DtbSides.Left => "dtb.left", DtbSides.Right => "dtb.right", DtbSides.Both => "dtb.both", _ => "dtb.neither"
    });

    private void ChangeDtb(DtbElement value)
    {
        if (notesLocked || LegacyDropletRefreshBusy || history.HasActiveTransaction || DtbOf(selection) is not { } original
            || original.Group != value.Group || original == value) return;
        if (value.Kind == DtbKind.Row)
        {
            var fruit = Document.Fruits.First(f => f.Dtb?.Group == value.Group);
            CommitAspirePlacement(replacement: value, row: new(fruit.TimeMs, fruit.X - fruit.Dtb!.OffsetX));
        }
        else if (value.Kind == DtbKind.Corridor && Document.Tracks.FirstOrDefault(t => t.Dtb?.Group == value.Group) is { } wall)
        {
            CommitAspirePlacement(CorridorCentre(wall), value);
        }
    }

    private void BreakDtb(Guid group)
    {
        if (notesLocked || LegacyDropletRefreshBusy || history.HasActiveTransaction) return;
        if (Edit(L.Get("dtb.break"), () =>
        {
            bool draw = IsDrawGroup(group);
            Document.DtbGrids.RemoveAll(g => g.Group == group || draw && g.Fill is { Mask: null });
            foreach (var fruit in Document.Fruits)
                if (fruit.Dtb is { } parent && (parent.Group == group || draw && IsDrawGroup(parent.Group))) fruit.Dtb = null;
            foreach (var track in Document.Tracks)
                if (track.Dtb?.Group == group) track.Dtb = null;
        }))
        {
            if (gridTarget == group) gridTarget = Guid.Empty;
            Select(Guid.Empty);
        }
    }

    private void DrawDtbInspector(ICanvas c)
    {
        if (tool != Tool.Select || GridActive && gridTool != GridTool.Rect) return;
        var element = FillingShape ? null : SelectedDtb();
        if (element is null && !FillingShape || GridActive && element?.Kind != DtbKind.Grid) return;
        var shape = element?.Kind == DtbKind.Shape ? dtbFrames.GetValueOrDefault(element.Group) : null;
        bool corridor = element?.Kind == DtbKind.Corridor;
        var grid = element?.Kind == DtbKind.Grid ? dtbFrames[element.Group] : null;
        var cut = grid is null ? null : FocusedPath(grid);
        bool enabled = !notesLocked && drag == DragKind.None && !LegacyDropletRefreshBusy;
        float width = Math.Clamp(Playfield.X - plot.X - 12, 152, 204);
        int height = FillingShape ? 174 : shape is not null ? 206 : cut is not null ? 180 : grid is not null ? grid.Cuts.Count == 0 ? 172 : 206 : corridor ? 232 : 198;
        var bounds = new Rect(plot.X + 6, plot.Y + 8, width, dtbInspectorCollapsed ? 30 : height);
        c.Fill(bounds, Panel, 6);
        c.Stroke(bounds, Grid, radius: 6);
        hits.Add(new(bounds, () => { }, true));
        float x = bounds.X + 8, y = bounds.Y + 34, w = bounds.Width - 16;
        Button(c, new(bounds.X, bounds.Y, bounds.Width, 30), L.Get(FillingShape || shape is not null ? "aspire.fillInspector" : "dtb.inspector"),
            () => dtbInspectorCollapsed = !dtbInspectorCollapsed, true, fontSize: width < 180 ? 11 : 12, textRightPadding: 20);
        c.Text(dtbInspectorCollapsed ? "+" : "−", bounds.Right - 17, bounds.Y + 7, 12, Accent, 16);
        if (dtbInspectorCollapsed) return;
        if (element is null)
        {
            if (aspireBrush == AspireBrush.Draw)
                Brushes(null);
            NumberBox("dtb.step", fillStep, 8, 128, value => fillStep = value);
            Choice(L.Get(triangular ? "aspire.triangles" : "aspire.grid"), () => triangular = !triangular, "aspire.pattern");
            Choice(L.Get(fillSnapped ? "aspire.snap" : "aspire.free"), () =>
            {
                fillSnapped = !fillSnapped;
                StatusMessage = fillSnapped ? L.Get("aspire.snapActive", divisor, gridSize) : L.Get("aspire.freeActive", fillStep);
            }, "aspire.snapHint");
            if (aspireImage is not null) Choice(L.Get("aspire.invert"), () => invertMask = !invertMask, active: invertMask);
            return;
        }
        if (shape?.Fill is { } fill)
        {
            if (fill.Mask is { } mask) Choice(L.Get("aspire.editMask"), () => OpenMask(mask, element));
            else Brushes(shape.Group);
            NumberBox("dtb.step", element.Step, 8, 128, v => ChangeShape(shape, element with { Step = v }));
            Choice(L.Get(fill.Triangles ? "aspire.triangles" : "aspire.grid"), () => ChangeShape(shape, element, pattern: true), "aspire.pattern");
            Choice(L.Get(fill.SnapX > 0 ? "aspire.snap" : "aspire.free"), () => ChangeShape(shape, element, toggleSnap: true));
            Choice(L.Get("dtb.break"), () => BreakDtb(element.Group));
            return;
        }
        if (grid is not null && cut is not null)
        {
            int index = grid.Cuts.IndexOf(cut), count = grid.Cuts.Count;
            Button(c, new(x, y, 24, 28), "‹", () => Cycle(-1), enabled: enabled && count > 1);
            Button(c, new(x + w - 24, y, 24, 28), "›", () => Cycle(1), enabled: enabled && count > 1);
            string title = L.Get(cut.BrushScale > 0 ? "dtb.brush" : "dtb.carve");
            c.Text(title, x + 29, y + 1, 11, Accent, w - 58, true);
            c.Text($"{index + 1} / {count}", x + 29, y + 14, 10, Muted, w - 58);
            y += 34;
            NumberBox("dtb.gap", cut.Gap, 4, 480, v => ChangeCut(grid, v));
            Choice(L.Get("dtb.deletePath"), () => ChangeCut(grid, null));
            Choice(L.Get("dtb.selectGrid"), () => SelectDtbGroup(grid.Group));
            return;

            void Cycle(int delta) => SelectCut(grid, grid.Cuts[(index + delta + count) % count].Path.Id);
        }
        c.Text(L.Get(grid is not null ? "dtb.rect" : corridor ? "aspire.walls" : "aspire.row"), x, y, 12, Accent, w - 70, true);
        c.Text(L.Get("dtb.count", objectSelection.Count), x + w - 70, y, 11, Muted, 70);
        y += 22;
        NumberBox("dtb.gap", element.Gap, 4, 480, v => Update(element with { Gap = v }));
        NumberBox("dtb.step", element.Step, 8, 192, v => Update(element with { Step = v }));
        if (grid is { Cuts.Count: > 0 })
            Choice(L.Get("dtb.selectPath"), () =>
            {
                if (GridActive) ChangeTool(Tool.Select);
                SelectCut(grid, grid.Cuts[0].Path.Id);
            });
        if (grid is null)
        {
            Choice(L.Get(element.Distribution switch
            {
                DtbDistribution.Inner => "aspire.inner", DtbDistribution.Outer => "aspire.outer", _ => "aspire.even"
            }), () => ChangeDtb(element with { Distribution = (DtbDistribution)(((int)element.Distribution + 1) % 3) }));
            if (corridor) Choice(SidesLabel(element.Sides), () => ChangeDtb(element with { Sides = (DtbSides)(((int)element.Sides + 1) % 4) }));
        }
        Choice(L.Get("dtb.break"), () => BreakDtb(element.Group));

        void Update(DtbElement next)
        {
            if (grid is null) ChangeDtb(next);
            else ChangeGrid(grid, element, next);
        }

        void Brushes(Guid? group)
        {
            float half = (w - 4) / 2;
            ToolButton(x, "aspire.fill", 1);
            ToolButton(x + half + 4, "aspire.erase", -1);
            y += 34;

            void ToolButton(float left, string key, int sign)
            {
                bool active = group.HasValue && shapeOperation == (group.Value, sign);
                var r = new Rect(left, y, half, 28);
                c.Fill(r, Surface, 4);
                Button(c, r, L.Get(key), () =>
                {
                    if (group is not { } id) return;
                    if (FillingShape) { ChangeTool(Tool.Select); SelectDtbGroup(id); }
                    shapeOperation = (id, sign);
                    StatusMessage = L.Get("aspire.regionHint");
                }, active || !group.HasValue && sign > 0, enabled && (group.HasValue || sign > 0), fontSize: 11, textPadding: 21);
                DrawBrushIcon(c, left + 5, y + 19, sign < 0, .62f);
                if (r.Contains(mouseX, mouseY)) aspireTooltip = (r, L.Get(group.HasValue ? "aspire.regionHint" : "aspire.drawHint"));
            }
        }

        void Choice(string label, Action click, string? hint = null, bool active = false)
        {
            var button = new Rect(x, y, w, 28);
            c.Fill(button, Surface, 4);
            Button(c, button, label, click, active, enabled, fontSize: 11);
            if (hint is not null && button.Contains(mouseX, mouseY)) aspireTooltip = (button, L.Get(hint));
            y += 34;
        }

        void NumberBox(string key, double value, int min, int max, Action<int> change)
        {
            bool stepper = grid is not null || key == "dtb.step" && (FillingShape || shape is not null);
            float labelWidth = 70, fieldWidth = w;
            if (stepper)
            {
                labelWidth = Math.Min(74, w - 76) + 10;
                fieldWidth -= 20;
                Button(c, new(x + labelWidth - 20, y, 20, 30), "−",
                    () => change(Math.Max(min, (int)value - (shiftHeld ? 1 : 8))),
                    enabled: enabled && value > min, textPadding: 5, textRightPadding: 1);
                Button(c, new(x + fieldWidth, y, 20, 30), "+",
                    () => change(Math.Min(max, (int)value + (shiftHeld ? 1 : 8))),
                    enabled: enabled && value < max, textPadding: 5, textRightPadding: 1);
                c.Text(L.Get(key), x, y + 8, 11, Muted, labelWidth - 21);
                var row = new Rect(x, y, w, 30);
                if (grid is not null && cut is null && key == "dtb.gap" && row.Contains(mouseX, mouseY))
                    aspireTooltip = (row, L.Get("dtb.gridGapHint"));
            }
            int index = fields.Count;
            Field(c, x, ref y, fieldWidth, stepper ? "" : L.Get(key), value, v =>
            {
                if (v == value) return;
                if (v < min || v > max || v != Math.Truncate(v)) throw new ArgumentException(L.Get("aspire.range", min, max));
                change((int)v);
            }, labelWidth);
            // Regenerating the whole element owns the edit transaction.
            fields[index] = fields[index] with { Preference = true };
            hits.Add(new(fields[index].Bounds, () => { FocusField(index); FocusInput("numeric:" + index, editBuffer, mouseX); }, enabled));
        }
    }
}
