using System.Text;
using FruitsAtelier.Core;
using Microsoft.VisualBasic.FileIO;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    internal Action<string, string?, Action<string?>>? RequestCollaborationCsv { get; set; }

    private void ChooseCollaborationCsv(bool export)
    {
        if (!PrepareFileOperation()) return;
        var owner = history;
        string title = L.Get(export ? "collab.exportCsv" : "collab.importCsv");
        string? filename = export ? WorkspaceProject.SafeName(CurrentDifficultyName) + ".csv" : null;
        RequestCollaborationCsv?.Invoke(title, filename, path =>
        {
            if (path is null || !ReferenceEquals(owner, history) || CollaborationBusy) return;
            try
            {
                if (export)
                {
                    WriteCollaborationCsv(path);
                    collaborationError = "";
                    SetNotice(L.Get("library.exported", path));
                    return;
                }
                var sections = ReadCollaborationCsv(path);
                SetCollaborationReferences(sections);
                if (collaborationError.Length > 0) return;
                collaborationPanelScroll = 0;
                SetNotice(L.Get("collab.csvImported", sections.Count));
            }
            catch (InvalidDataException error) { collaborationError = error.Message; SetNotice(error.Message); }
        });
    }

    private void WriteCollaborationCsv(string path)
    {
        var names = difficulties.ToDictionary(d => d.Id, d => d.Name);
        var rows = new List<string>();
        foreach (var section in Document.CollaborationReferences ?? [])
        {
            string? name = "";
            if (section.DifficultyId != Guid.Empty)
            {
                if (!names.TryGetValue(section.DifficultyId, out name) || string.IsNullOrWhiteSpace(name))
                    throw new InvalidDataException(L.Get("collab.missing"));
                if (name.Contains('\n') || name.Contains('\r'))
                    throw new InvalidDataException(L.Get("collab.csvRow", rows.Count + 1));
                if (name.Contains(',') || name.Contains('"')) name = "\"" + name.Replace("\"", "\"\"") + "\"";
            }
            rows.Add($"{name},{Time(section.StartMs)},{Time(section.EndMs)}");
        }
        File.WriteAllLines(path, rows, Encoding.UTF8);
    }

    private List<CollaborationReference> ReadCollaborationCsv(string path)
    {
        var sources = difficulties.Where(d => d != difficulties[activeDifficulty])
            .ToLookup(d => d.Name, d => d.Id, StringComparer.OrdinalIgnoreCase);
        // Sync derives object identities from the section ID, which the CSV does not store.
        var existing = (Document.CollaborationReferences ?? []).ToDictionary(r => (r.StartMs, r.EndMs), r => r.Id);
        var sections = new List<CollaborationReference>();
        int row = 0;
        bool first = true;
        foreach (string line in File.ReadLines(path, new UTF8Encoding(false, true)))
        {
            row++;
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (sections.Count >= CollaborationMapping.MaxReferences)
                throw new InvalidDataException(L.Get("collab.csvCount", CollaborationMapping.MaxReferences));
            var fields = ParseCollaborationCsvRow(line, row);
            bool header = first && fields.SequenceEqual(["diffname", "startTime", "endTime"], StringComparer.OrdinalIgnoreCase);
            first = false;
            if (header) continue;
            if (fields.Length != 3 || !TryParseCollaborationTime(fields[1], out double start)
                || !TryParseCollaborationTime(fields[2], out double end) || start >= end)
                throw new InvalidDataException(L.Get("collab.csvRow", row));
            Guid source = Guid.Empty;
            if (fields[0].Length > 0)
            {
                var matches = sources[fields[0]];
                if (matches.Count() != 1) throw new InvalidDataException(L.Get("collab.csvSource", row, fields[0]));
                source = matches.Single();
            }
            if (!existing.TryGetValue((start, end), out var id)) id = Guid.NewGuid();
            sections.Add(new(id, source, start, end));
        }
        if (sections.Count == 0) throw new InvalidDataException(L.Get("collab.csvCount", CollaborationMapping.MaxReferences));
        return sections;
    }

    private static string[] ParseCollaborationCsvRow(string line, int row)
    {
        if (!line.Contains('"')) return line.Split(',', 4, StringSplitOptions.TrimEntries);
        using var csv = new TextFieldParser(new StringReader(line));
        csv.SetDelimiters(",");
        try { return csv.ReadFields() ?? []; }
        catch (MalformedLineException error) { throw new InvalidDataException(L.Get("collab.csvRow", row), error); }
    }
}
