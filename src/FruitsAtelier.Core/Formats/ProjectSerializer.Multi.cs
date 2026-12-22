using System.Text.Json;
using L = FruitsAtelier.Localization.Strings;
namespace FruitsAtelier.Core;

public static partial class ProjectSerializer
{
    private sealed class MultiProjectFile
    {
        public int SchemaVersion { get; set; }
        public BeatmapProject? Project { get; set; }
    }

    public static string Serialize(BeatmapProject project, string? projectPath = null)
    {
        project.Validate();
        var copy = new BeatmapProject { Name = project.Name, Notes = project.Notes };
        foreach (var diff in project.Difficulties)
        {
            // Reuse schema 1's validation and relative resource path handling.
            var document = Read(Serialize(diff.Document, projectPath));
            copy.Difficulties.Add(new ProjectDifficulty { Id = diff.Id, Name = diff.Name, Document = document, FaOnly = diff.FaOnly });
        }
        string text = JsonSerializer.Serialize(new MultiProjectFile { SchemaVersion = copy.Difficulties.Any(d => d.Document.BeatmapRandomizer is not null) ? 62 : copy.Difficulties.Any(d => d.Document.DtbGrids.Any(g => g.Fill is not null)) ? 60 : copy.Difficulties.Any(d => d.Document.DtbGrids.Count > 0) ? 58 : copy.Difficulties.Any(d => HasDtb(d.Document)) ? 56 : copy.Difficulties.Any(d => d.Document.AutoCombo is not null) ? 54 : copy.Difficulties.Any(d => d.Document.StoryboardAudio.Count > 0) ? 52 : copy.Difficulties.Any(d => d.Document.BookmarkAppearances.Count > 0) ? 50 : copy.Difficulties.Any(d => HasSliderBpm(d.Document)) ? 48 : copy.Difficulties.Any(d => HasMinimumSliderSv(d.Document)) ? 46 : copy.Difficulties.Any(d => HasLegacyDropletModes(d.Document)) ? 44 : copy.Difficulties.Any(d => HasFSliderSv(d.Document)) ? 42 : copy.Difficulties.Any(d => d.Document.CollaborationEditableRanges is not null) ? 40 : copy.Difficulties.Any(d => d.Document.SliderImportState != SliderImportState.None) ? 38 : copy.Difficulties.Any(d => HasUnassignedSections(d.Document)) ? 36 : copy.Difficulties.Any(d => d.Document.CollaborationReferences is { Count: > 0 }) ? 34 : copy.Difficulties.Any(d => HasEndpointSnap(d.Document)) ? 32 : copy.Difficulties.Any(d => HasIndependentSv(d.Document)) ? 30 : copy.Difficulties.Any(d => HasOsuCanvasData(d.Document)) ? 28 : copy.Difficulties.Any(d => HasDropletModes(d.Document)) ? 26 : copy.Notes.Length > 0 ? 24 : copy.Difficulties.Any(d => HasBananaPatterns(d.Document)) ? 22 : copy.Difficulties.Any(d => d.Document.LegacySliderTicks) ? 20 : copy.Difficulties.Any(d => HasStreamCombos(d.Document)) ? 18 : copy.Difficulties.Any(d => d.Document.HitsoundOverrides.Count > 0) ? 16 : copy.Difficulties.Any(d => HasDerandomization(d.Document)) ? 12 : copy.Difficulties.Any(d => HasRandomization(d.Document)) ? 10 : copy.Difficulties.Any(d => HasStacks(d.Document)) ? 8 : copy.Difficulties.Any(d => HasStreams(d.Document)) ? 6 : copy.Difficulties.Any(d => HasControlCurves(d.Document)) ? 4 : 2, Project = copy }, WriteOptions(copy.Difficulties.Select(d => d.Document)));
        if (System.Text.Encoding.UTF8.GetByteCount(text) > MaximumFileBytes)
            throw new InvalidDataException(L.Get("core.project.writeLimit"));
        return text;
    }

    public static BeatmapProject ReadProject(string text, string? projectPath = null)
    {
        if (System.Text.Encoding.UTF8.GetByteCount(text) > MaximumFileBytes)
            throw new InvalidDataException(L.Get("core.project.readLimit"));
        try
        {
            using var json = JsonDocument.Parse(text);
            if (json.RootElement.ValueKind != JsonValueKind.Object) throw new InvalidDataException(L.Get("core.project.schema"));
            if (json.RootElement.TryGetProperty("SchemaVersion", out var version) && version.TryGetInt32(out int schema) && schema is 1 or 3 or 5 or 7 or 9 or 11 or 13 or 15 or 17 or 19 or 21 or 25 or 27 or 29 or 31 or 33 or 35 or 37 or 39 or 41 or 43 or 45 or 47 or 49 or 51 or 53 or 55 or 57 or 59 or 61)
                return BeatmapProject.FromDocuments([Read(text, projectPath)]);
            var file = JsonSerializer.Deserialize<MultiProjectFile>(text, options);
            if (file?.SchemaVersion is not (2 or 4 or 6 or 8 or 10 or 12 or 14 or 16 or 18 or 20 or 22 or 24 or 26 or 28 or 30 or 32 or 34 or 36 or 38 or 40 or 42 or 44 or 46 or 48 or 50 or 52 or 54 or 56 or 58 or 60 or 62) || file.Project is null) throw new InvalidDataException(L.Get("core.project.schema"));
            foreach (var diff in file.Project.Difficulties ?? [])
                if (diff?.Document is { } document)
                {
                    NormalizeRandomizationStrength(document);
                    NormalizeBaseDistance(document);
                }
            file.Project.Validate();
            foreach (var diff in file.Project.Difficulties!)
                diff.Document = Read(Serialize(diff.Document), projectPath);
            return file.Project;
        }
        catch (JsonException error) { throw new InvalidDataException(L.Get("core.project.invalidJson"), error); }
    }

    public static BeatmapProject ReadProjectFile(string path)
    {
        if (new FileInfo(path).Length > MaximumFileBytes) throw new InvalidDataException(L.Get("core.project.readLimit"));
        return ReadProject(File.ReadAllText(path), path);
    }

    public static void WriteFile(BeatmapProject project, string path)
    {
        project.Validate();
        foreach (var diff in project.Difficulties)
            if (diff.Document.SourcePath is not null && string.Equals(Path.GetFullPath(path), Path.GetFullPath(diff.Document.SourcePath), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(L.Get("core.project.sourceOverwrite"));
        AtomicFile.Write(path, Serialize(project, path));
    }
}
