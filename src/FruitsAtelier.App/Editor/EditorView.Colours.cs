using FruitsAtelier.Core;
using FruitsAtelier.App.Skinning;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private readonly record struct ColourIndices(int Skin, int Beatmap, int ObjectIndex);
    private readonly Dictionary<Guid, ColourIndices> comboIndices = [];
    private readonly Dictionary<(Guid Id, int EventIndex), ColourIndices> comboEventIndices = [];
    private readonly HashSet<(Guid Id, int EventIndex)> newComboEvents = [];
    private AutoComboResolver? comboPreview;
    private readonly HashSet<(Guid Id, int EventIndex)> automaticLabels = [];
    private uint[] beatmapColours = [];

    private void BuildComboColours()
    {
        comboIndices.Clear();
        comboEventIndices.Clear();
        newComboEvents.Clear();
        automaticLabels.Clear();
        if (draftTrack == Guid.Empty && !contentDragPreview)
            comboPreview = Document.AutoCombo is { Enabled: true } && conversion is { Success: true }
                ? new AutoComboResolver(Document, conversion) : null;
        comboEntries = BuildComboEntries().ToArray();
        int index = 0, offsets = 0;
        bool afterSpinner = false;
        for (int i = 0; i < comboEntries.Length; i++)
        {
            var parent = comboEntries[i];
            int flags = parent.Flags;
            if ((flags & 4) != 0)
            {
                newComboEvents.Add((parent.Id, parent.EventIndex));
                if (Document.AutoCombo?.Automatic(parent.Id, parent.Offset) == true)
                    automaticLabels.Add((parent.Id, parent.EventIndex));
            }
            bool spinner = parent.IsBanana;
            if (!spinner && (i == 0 || afterSpinner || (flags & 4) != 0))
            { index++; offsets += 1 + ((flags >> 4) & 7); }
            var indices = new ColourIndices(index, offsets, i);
            comboIndices.TryAdd(parent.Id, indices);
            if (parent.EventIndex > 0) comboEventIndices[(parent.Id, parent.EventIndex)] = indices;
            afterSpinner = spinner;
        }
        beatmapColours = ReadBeatmapColours(Document);
    }

    private static uint[] ReadBeatmapColours(MapDocument document)
    {
        var colours = new SortedDictionary<int, uint>();
        foreach (string line in document.OriginalSections.Where(s => s.Name.Equals("Colours", StringComparison.OrdinalIgnoreCase)).SelectMany(s => s.Lines))
        {
            var parts = line.Split(':', 2);
            string name = parts[0].Trim();
            if (parts.Length != 2 || !name.StartsWith("Combo", StringComparison.OrdinalIgnoreCase)
                || !int.TryParse(name[5..], out int number) || number < 1) continue;
            var rgb = parts[1].Split("//", 2)[0].Split(',');
            if (rgb.Length == 3 && byte.TryParse(rgb[0].Trim(), out byte r) && byte.TryParse(rgb[1].Trim(), out byte g)
                && byte.TryParse(rgb[2].Trim(), out byte b)) colours[number] = (uint)(r << 16 | g << 8 | b);
        }
        return colours.Values.ToArray();
    }

    // Stream and Stack circles have their own entries. Slider children inherit the head's indices.
    private ColourIndices GetColourIndices(Guid sourceId, int eventIndex)
        => eventIndex > 0 && comboEventIndices.TryGetValue((sourceId, eventIndex), out var indices)
            ? indices : comboIndices.GetValueOrDefault(sourceId);

    private uint ObjectColour(ConvertedCatchObject item)
    {
        if (item.Kind == CatchObjectKind.Banana) return CatchObjectVisual.BananaColour(item.TimeMs);
        int index = GetColourIndices(item.SourceId, item.EventIndex).ObjectIndex + 1;
        var colours = beatmapColours.Length > 0 ? beatmapColours : skin?.ComboColours;
        return colours is { Count: > 0 } ? colours[index % colours.Count] : 0xFFFFFF;
    }

    private uint ComboColour(Guid sourceId, bool useFallbackPalette = false, int eventIndex = 0)
    {
        var indices = GetColourIndices(sourceId, eventIndex);
        if (beatmapColours.Length > 0) return beatmapColours[indices.Beatmap % beatmapColours.Length];
        var colours = skin?.ComboColours;
        if (colours is { Count: > 0 }) return colours[indices.Skin % colours.Count];
        return useFallbackPalette ? CatchSkin.DefaultComboColours[indices.Skin % CatchSkin.DefaultComboColours.Count] : 0xFFFFFF;
    }
}
