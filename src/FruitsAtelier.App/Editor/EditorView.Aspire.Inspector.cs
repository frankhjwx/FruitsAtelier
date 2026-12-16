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
    private bool dtbInspectorCollapsed;

    private DtbElement? DtbOf(Guid id)
    {
        if (id == Guid.Empty) return null;
        if (!ReferenceEquals(dtbDocument, Document) || dtbRevision != history.ContentRevision)
        {
            dtbDocument = Document;
            dtbRevision = history.ContentRevision;
            dtbParents.Clear(); dtbMembers.Clear();
            foreach (var fruit in Document.Fruits)
                if (fruit.Dtb is { } row) Index(fruit.Id, row);
            foreach (var track in Document.Tracks)
                if (track.Dtb is { } wall) Index(track.Id, wall);
        }
        return dtbParents.GetValueOrDefault(id);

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

    private void SelectDtbGroup(Guid group)
    {
        Guid primary = Document.Tracks.FirstOrDefault(t => t.Dtb?.Group == group)?.Id
            ?? Document.Fruits.FirstOrDefault(f => f.Dtb?.Group == group)?.Id ?? Guid.Empty;
        if (primary != Guid.Empty) SelectObjects([primary]);
        else Select(Guid.Empty);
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
            var centre = wall.DeepClone();
            foreach (var node in centre.Nodes) node.X -= wall.Dtb!.OffsetX;
            centre.Dtb = null;
            centre.SliderVelocityMultiplier = null;
            CommitAspirePlacement(centre, value);
        }
    }

    private void BreakDtb(Guid group)
    {
        if (notesLocked || LegacyDropletRefreshBusy || history.HasActiveTransaction) return;
        if (Edit(L.Get("dtb.break"), () =>
        {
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
        if (tool != Tool.Select || GridActive || FillingShape || objectSelection.Count == 0
            || DtbOf(selection) is not { } element || dtbMembers[element.Group].Count != objectSelection.Count
            || !dtbMembers[element.Group].All(objectSelection.Contains)) return;
        bool corridor = element.Kind == DtbKind.Corridor;
        bool grid = element.Kind == DtbKind.Grid;
        bool enabled = !notesLocked && drag == DragKind.None && !LegacyDropletRefreshBusy;
        float width = Math.Clamp(Playfield.X - plot.X - 12, 152, 204);
        var bounds = new Rect(plot.X + 6, plot.Y + 8, width, dtbInspectorCollapsed ? 30 : grid ? 98 : corridor ? 232 : 198);
        c.Fill(bounds, Panel, 6);
        c.Stroke(bounds, Grid, radius: 6);
        hits.Add(new(bounds, () => { }, true));
        float x = bounds.X + 8, y = bounds.Y + 34, w = bounds.Width - 16;
        Button(c, new(bounds.X, bounds.Y, bounds.Width, 30), L.Get("dtb.inspector"),
            () => dtbInspectorCollapsed = !dtbInspectorCollapsed, true, fontSize: width < 180 ? 11 : 12, textRightPadding: 20);
        c.Text(dtbInspectorCollapsed ? "+" : "−", bounds.Right - 17, bounds.Y + 7, 12, Accent, 16);
        if (dtbInspectorCollapsed) return;
        c.Text(L.Get(grid ? "dtb.rect" : corridor ? "aspire.walls" : "aspire.row"), x, y, 12, Accent, w - 70, true);
        c.Text(L.Get("dtb.count", objectSelection.Count), x + w - 70, y, 11, Muted, 70);
        y += 22;
        if (!grid)
        {
            NumberBox("dtb.gap", element.Gap, 4, 480, v => element with { Gap = v });
            NumberBox("dtb.step", element.Step, 8, 192, v => element with { Step = v });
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

        void NumberBox(string key, int value, int min, int max, Func<int, DtbElement> change)
        {
            int index = fields.Count;
            Field(c, x, ref y, w, L.Get(key), value, v =>
            {
                if (v < min || v > max || v != Math.Truncate(v)) throw new ArgumentException(L.Get("aspire.range", min, max));
                ChangeDtb(change((int)v));
            }, 70);
            // Regenerating the whole element owns the edit transaction.
            fields[index] = fields[index] with { Preference = true };
            hits.Add(new(fields[index].Bounds, () => { FocusField(index); FocusInput("numeric:" + index, editBuffer, mouseX); }, enabled));
        }
    }
}
