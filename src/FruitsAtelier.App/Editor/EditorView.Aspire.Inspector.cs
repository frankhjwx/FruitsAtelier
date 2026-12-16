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
    private bool dtbInspectorCollapsed;
    private Guid emptyGridSelection;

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
            return DtbOf(selection) is { } value && dtbMembers[value.Group].Count == objectSelection.Count ? value : null;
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
            foreach (var grid in Document.DtbGrids) dtbFrames[grid.Group] = grid;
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
            if (!(expanded ??= []).Add(element.Group)) continue;
            foreach (var member in dtbMembers[element.Group]) yield return member;
        }
    }

    private IEnumerable<DtbGrid> GridsFor(IEnumerable<Guid> ids)
    {
        if (Document.DtbGrids.Count == 0) return [];
        var groups = ids.Select(id => DtbOf(id)?.Group).ToHashSet();
        return Document.DtbGrids.Where(g => groups.Contains(g.Group));
    }

    private void RemoveDtbGrids(HashSet<Guid> ids)
    {
        foreach (var grid in GridsFor(ids).ToArray()) Document.DtbGrids.Remove(grid);
    }

    private void SelectDtbGroup(Guid group)
    {
        Guid primary = Document.Tracks.FirstOrDefault(t => t.Dtb?.Group == group)?.Id
            ?? Document.Fruits.FirstOrDefault(f => f.Dtb?.Group == group)?.Id ?? Guid.Empty;
        if (primary != Guid.Empty) SelectObjects([primary]);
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
            Document.DtbGrids.RemoveAll(g => g.Group == group);
            foreach (var fruit in Document.Fruits)
                if (fruit.Dtb?.Group == group) fruit.Dtb = null;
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
        if (tool != Tool.Select || GridActive || FillingShape || SelectedDtb() is not { } element) return;
        bool corridor = element.Kind == DtbKind.Corridor;
        var grid = element.Kind == DtbKind.Grid ? dtbFrames[element.Group] : null;
        var cut = grid is null ? null : FocusedPath(grid);
        bool enabled = !notesLocked && drag == DragKind.None && !LegacyDropletRefreshBusy;
        float width = Math.Clamp(Playfield.X - plot.X - 12, 152, 204);
        int height = cut is not null ? 180 : grid is not null ? grid.Cuts.Count == 0 ? 98 : 132 : corridor ? 232 : 198;
        var bounds = new Rect(plot.X + 6, plot.Y + 8, width, dtbInspectorCollapsed ? 30 : height);
        c.Fill(bounds, Panel, 6);
        c.Stroke(bounds, Grid, radius: 6);
        hits.Add(new(bounds, () => { }, true));
        float x = bounds.X + 8, y = bounds.Y + 34, w = bounds.Width - 16;
        Button(c, new(bounds.X, bounds.Y, bounds.Width, 30), L.Get("dtb.inspector"),
            () => dtbInspectorCollapsed = !dtbInspectorCollapsed, true, fontSize: width < 180 ? 11 : 12, textRightPadding: 20);
        c.Text(dtbInspectorCollapsed ? "+" : "−", bounds.Right - 17, bounds.Y + 7, 12, Accent, 16);
        if (dtbInspectorCollapsed) return;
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
        if (grid is { Cuts.Count: > 0 })
            Choice(L.Get("dtb.selectPath"), () => SelectCut(grid, grid.Cuts[0].Path.Id));
        if (grid is null)
        {
            NumberBox("dtb.gap", element.Gap, 4, 480, v => ChangeDtb(element with { Gap = v }));
            NumberBox("dtb.step", element.Step, 8, 192, v => ChangeDtb(element with { Step = v }));
            Choice(L.Get(element.Distribution switch
            {
                DtbDistribution.Inner => "aspire.inner", DtbDistribution.Outer => "aspire.outer", _ => "aspire.even"
            }), () => ChangeDtb(element with { Distribution = (DtbDistribution)(((int)element.Distribution + 1) % 3) }));
            if (corridor) Choice(SidesLabel(element.Sides), () => ChangeDtb(element with { Sides = (DtbSides)(((int)element.Sides + 1) % 4) }));
        }
        Choice(L.Get("dtb.break"), () => BreakDtb(element.Group));

        void Choice(string label, Action click)
        {
            var button = new Rect(x, y, w, 28);
            c.Fill(button, Surface, 4);
            Button(c, button, label, click, enabled: enabled, fontSize: 11);
            y += 34;
        }

        void NumberBox(string key, double value, int min, int max, Action<int> change)
        {
            int index = fields.Count;
            Field(c, x, ref y, w, L.Get(key), value, v =>
            {
                if (v == value) return;
                if (v < min || v > max || v != Math.Truncate(v)) throw new ArgumentException(L.Get("aspire.range", min, max));
                change((int)v);
            }, 70);
            // Regenerating the whole element owns the edit transaction.
            fields[index] = fields[index] with { Preference = true };
            hits.Add(new(fields[index].Bounds, () => { FocusField(index); FocusInput("numeric:" + index, editBuffer, mouseX); }, enabled));
        }
    }
}
