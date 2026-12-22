using L = FruitsAtelier.Localization.Strings;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace FruitsAtelier.Core;

public static partial class ProjectSerializer
{
    public const int MaximumFileBytes = 256 * 1024 * 1024;

    private sealed class ProjectFile
    {
        public int SchemaVersion { get; set; }
        public MapDocument? Document { get; set; }
    }

    private static readonly JsonSerializerOptions options = new()
    {
        WriteIndented = true,
        PreferredObjectCreationHandling = JsonObjectCreationHandling.Populate,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 64,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { info =>
        {
            foreach (var property in info.Properties.Where(p => p.Name is "BpmMultiplier" or "DefaultSliderBpmMultiplier"))
                property.ShouldSerialize = (_, value) => (double)value! != 1;
            if (info.Type == typeof(Fruit))
                info.Properties.First(p => p.Name == nameof(Fruit.Y)).ShouldSerialize = (owner, _) => HasFruitY((Fruit)owner);
            if (info.Type == typeof(BeatmapProject))
                info.Properties.First(p => p.Name == nameof(BeatmapProject.Notes)).ShouldSerialize = (_, value) => ((string)value!).Length > 0;
            if (info.Type == typeof(AutoComboState))
                info.Properties.First(p => p.Name == nameof(AutoComboState.Measures)).ShouldSerialize = (_, value) => (int)value! != 1;
            if (info.Type == typeof(CurveTrack))
                info.Properties.First(p => p.Name == nameof(CurveTrack.StreamNewComboOffsets)).ShouldSerialize = (_, value) => ((List<double>)value!).Count > 0;
            if (info.Type != typeof(MapDocument)) return;
            foreach (var property in info.Properties)
            {
                if (property.Name == nameof(MapDocument.BookmarkAppearances)) property.ShouldSerialize = (_, value) => ((Dictionary<int, BookmarkAppearance>)value!).Count > 0;
                if (property.Name == nameof(MapDocument.DtbGrids)) property.ShouldSerialize = (_, value) => value is List<DtbGrid> { Count: > 0 };
                if (property.Name == nameof(MapDocument.StoryboardAudio)) property.ShouldSerialize = (_, value) => ((Dictionary<string, StoryboardAudio>)value!).Count > 0;
                if (property.Name == nameof(MapDocument.HitsoundOverrides)) property.ShouldSerialize = (_, value) => ((List<EventHitsound>)value!).Count > 0;
                if (property.Name == nameof(MapDocument.CollaborationReferences)) property.ShouldSerialize = (_, value) => value is List<CollaborationReference> { Count: > 0 };
                if (property.Name == nameof(MapDocument.RandomizeDropletStrength)) property.ShouldSerialize = (_, value) => (double)value! != 20;
                if (property.Name == nameof(MapDocument.RandomizeDropletSeed)) property.ShouldSerialize = (_, value) => (int)value! != 1337;
                if (property.Name == nameof(MapDocument.OsuDistanceSpacing)) property.ShouldSerialize = (_, value) => (double)value! != 1;
            }
        } } }
    };

    private static readonly JsonSerializerOptions compactOptions = new(options) { WriteIndented = false };

    private static JsonSerializerOptions WriteOptions(IEnumerable<MapDocument> documents)
        => documents.Sum(d => d.ImportedSliders.Sum(s => (long)s.ControlPoints.Count
            + (s.RandomizationSource?.ControlPoints.Count ?? 0))) > 65536 ? compactOptions : options;

    public static string Serialize(MapDocument document, string? projectPath = null)
    {
        OsuBeatmapReader.Validate(document);
        RejectNetworkPath(document.AudioPath);
        RejectNetworkPath(document.SourcePath);
        var copy = document.DeepClone();
        if (projectPath is not null)
        {
            string directory = Path.GetDirectoryName(Path.GetFullPath(projectPath))!;
            if (copy.AudioPath is not null && Path.IsPathFullyQualified(copy.AudioPath)) copy.AudioPath = Path.GetRelativePath(directory, copy.AudioPath);
            if (copy.SourcePath is not null && Path.IsPathFullyQualified(copy.SourcePath)) copy.SourcePath = Path.GetRelativePath(directory, copy.SourcePath);
            foreach (var pair in copy.StoryboardAudio.ToArray())
                if (Path.IsPathFullyQualified(pair.Value.SourcePath)) copy.StoryboardAudio[pair.Key] = pair.Value with { SourcePath = Path.GetRelativePath(directory, pair.Value.SourcePath) };
        }
        string text = JsonSerializer.Serialize(new ProjectFile { SchemaVersion = copy.BeatmapRandomizer is not null ? 61 : copy.DtbGrids.Any(g => g.Fill is not null) ? 59 : copy.DtbGrids.Count > 0 ? 57 : HasDtb(copy) ? 55 : copy.AutoCombo is not null ? 53 : copy.StoryboardAudio.Count > 0 ? 51 : copy.BookmarkAppearances.Count > 0 ? 49 : HasSliderBpm(copy) ? 47 : HasMinimumSliderSv(copy) ? 45 : HasLegacyDropletModes(copy) ? 43 : HasFSliderSv(copy) ? 41 : copy.CollaborationEditableRanges is not null ? 39 : copy.SliderImportState != SliderImportState.None ? 37 : HasUnassignedSections(copy) ? 35 : copy.CollaborationReferences is { Count: > 0 } ? 33 : HasEndpointSnap(copy) ? 31 : HasIndependentSv(copy) ? 29 : HasOsuCanvasData(copy) ? 27 : HasDropletModes(copy) ? 25 : HasBananaPatterns(copy) ? 21 : copy.LegacySliderTicks ? 19 : HasStreamCombos(copy) ? 17 : copy.HitsoundOverrides.Count > 0 ? 15 : HasDerandomization(copy) ? 11 : HasRandomization(copy) ? 9 : HasStacks(copy) ? 7 : HasStreams(copy) ? 5 : HasControlCurves(copy) ? 3 : 1, Document = copy }, WriteOptions([copy]));
        if (System.Text.Encoding.UTF8.GetByteCount(text) > MaximumFileBytes)
            throw new InvalidDataException(L.Get("core.project.writeLimit"));
        return text;
    }

    public static MapDocument Read(string text, string? projectPath = null)
    {
        if (System.Text.Encoding.UTF8.GetByteCount(text) > MaximumFileBytes) throw new InvalidDataException(L.Get("core.project.readLimit"));
        ProjectFile? file;
        try { file = JsonSerializer.Deserialize<ProjectFile>(text, options); }
        catch (JsonException error) { throw new InvalidDataException(L.Get("core.project.invalidJson"), error); }
        if (file?.SchemaVersion is not (1 or 3 or 5 or 7 or 9 or 11 or 13 or 15 or 17 or 19 or 21 or 25 or 27 or 29 or 31 or 33 or 35 or 37 or 39 or 41 or 43 or 45 or 47 or 49 or 51 or 53 or 55 or 57 or 59 or 61) || file.Document is null) throw new InvalidDataException(L.Get("core.project.schema"));
        var document = file.Document;
        NormalizeRandomizationStrength(document);
        NormalizeBaseDistance(document);
        RejectNetworkPath(document.AudioPath);
        RejectNetworkPath(document.SourcePath);
        if (projectPath is not null)
        {
            if (document.AudioPath is not null) document.AudioPath = OsuBeatmapReader.ResolveResource(projectPath, document.AudioPath);
            if (document.SourcePath is not null) document.SourcePath = OsuBeatmapReader.ResolveResource(projectPath, document.SourcePath);
            foreach (var pair in document.StoryboardAudio.ToArray())
                document.StoryboardAudio[pair.Key] = pair.Value with { SourcePath = OsuBeatmapReader.ResolveResource(projectPath, pair.Value.SourcePath) };
        }
        OsuBeatmapReader.Validate(document);
        // Older imports could display the source while exporting a fitted copy. A recovered track alone is still valid.
        foreach (var slider in document.ImportedSliders)
            if (slider.KeepsImportedGeometry(document) && slider.ProcessedSliderVelocityMultiplier is not null
                && slider.RandomizationTrack is { DropletMode: SliderDropletMode.FollowMap, DropletRandomization.Adjustments.Count: 0 }
                && slider.RandomizationSource is { DropletMode: null, PreserveNativeGeometry: false } source)
                slider.RestoreSourceGeometry(source);
        return document;
    }

    private static bool HasDtb(MapDocument document) =>
        document.Fruits.Any(f => f.Dtb is not null) || document.Tracks.Any(t => t.Dtb is not null);

    private static void NormalizeRandomizationStrength(MapDocument document)
    {
        // Earlier droplet FX projects allowed strengths up to 512.
        if (document.RandomizeDropletStrength is > 100 and <= 512) document.RandomizeDropletStrength = 100;
    }

    private static void NormalizeBaseDistance(MapDocument document)
    {
        // SV owns the base distance; older projects could store an independent DPB.
        if (document.DistancePerBeat != 100 * document.EffectiveSliderMultiplier)
            document.DistancePerBeatOverride = document.SliderMultiplierOverride is null
                ? null : 100 * document.EffectiveSliderMultiplier;
    }

    public static MapDocument ReadFile(string path)
    {
        if (new FileInfo(path).Length > MaximumFileBytes) throw new InvalidDataException(L.Get("core.project.readLimit"));
        return Read(File.ReadAllText(path), path);
    }

    public static void WriteFile(MapDocument document, string path)
    {
        if (document.SourcePath is not null && string.Equals(Path.GetFullPath(path), Path.GetFullPath(document.SourcePath), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(L.Get("core.project.sourceOverwrite"));
        AtomicFile.Write(path, Serialize(document, path));
    }

    private static bool HasFruitY(Fruit fruit) => fruit.Y != 192
        || fruit.OriginalLine?.Split(',') is { Length: >= 2 } fields && OsuBeatmapReader.LegacyCoordinate(fields[1]) != fruit.Y;
    private static bool HasUnassignedSections(MapDocument document) => document.CollaborationReferences?.Any(r => r.DifficultyId == Guid.Empty) == true;
    private static bool HasEndpointSnap(MapDocument document) => document.Tracks.Any(t => t.EndpointSnap is not null)
        || document.ImportedSliders.Any(s => s.EndpointSnap is not null);
    private static bool HasSliderBpm(MapDocument document) => document.EnableSliderBpmMultiplier || document.DefaultSliderBpmMultiplier != 1
        || document.Tracks.Any(t => t.BpmMultiplier != 1) || document.ImportedSliders.Any(s => s.BpmMultiplier != 1);
    private static bool HasMinimumSliderSv(MapDocument document) => document.Tracks.Any(t => t.MinimumSliderVelocityMultiplier is not null)
        || document.ImportedSliders.Any(s => s.RandomizationTrack?.MinimumSliderVelocityMultiplier is not null);
    private static bool HasFSliderSv(MapDocument document) => document.Tracks.Any(t => t.SliderVelocityMultiplier is not null);

    private static bool HasIndependentSv(MapDocument document) => document.ImportedSliders.Any(s => s.SliderVelocityMultiplier is not null || s.ProcessedSliderVelocityMultiplier is not null);
    private static bool HasLegacyDropletModes(MapDocument document) => document.ImportedSliders.Any(s => s.DropletMode is not null);

    private static bool HasOsuCanvasData(MapDocument document) => document.OsuDistanceSpacing != 1 || document.Fruits.Any(HasFruitY)
        || document.ImportedSliders.Any(s => s.PreserveNativeGeometry || s.RandomizationSource is not null || s.RandomizationTrack is not null || s.RandomizationBaseVelocity is not null);
    private static bool HasDropletModes(MapDocument document) => document.Tracks.Any(t => t.DropletMode is not null);
    private static bool HasControlCurves(MapDocument document) => document.Tracks.Any(t => t.Nodes.Any(n => n.OutgoingCurve is not null));
    private static bool HasStacks(MapDocument document) => document.Tracks.Any(t => t.Stack is not null);
    private static bool HasDerandomization(MapDocument document) => document.DerandomizeFSliderDroplets || document.DerandomizeDropletsForHardRock;
    private static bool HasRandomization(MapDocument document) => document.RandomizeDropletStrength != 20
        || document.RandomizeDropletSeed != 1337 || document.RandomizeNewSliders || document.Tracks.Any(t => t.DropletRandomization is not null);
    private static bool HasBananaPatterns(MapDocument document) => document.BananaShowers.Any(s => s.Pattern is not null);
    private static bool HasStreams(MapDocument document) => document.Tracks.Any(t => t.StreamSnapDivisor is not null);
    private static bool HasStreamCombos(MapDocument document) => document.Tracks.Any(t => t.StreamNewComboOffsets.Count > 0);

    private static void RejectNetworkPath(string? path)
    {
        if (path?.Replace('\\', '/').StartsWith("//", StringComparison.Ordinal) == true)
            throw new InvalidDataException(L.Get("core.project.networkPath"));
    }
}

internal static class AtomicFile
{
    internal static void Write(string path, string text)
    {
        string fullPath = Path.GetFullPath(path);
        string directory = Path.GetDirectoryName(fullPath)!;
        if (!Directory.Exists(directory)) throw new DirectoryNotFoundException(directory);
        string temporary = Path.Combine(directory, "." + Path.GetFileName(path) + "." + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            File.WriteAllText(temporary, text, new System.Text.UTF8Encoding(false));
            File.Move(temporary, fullPath, overwrite: true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
