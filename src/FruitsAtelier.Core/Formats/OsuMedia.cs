using System.Globalization;

namespace FruitsAtelier.Core;

public readonly record struct BeatmapMedia(string? Background, string? Video, int OffsetMs)
{
    private const string Header = "//Background and Video events";

    public static BeatmapMedia Read(MapDocument document)
    {
        string? video = null; int offset = 0;
        foreach (var line in document.OriginalSections.Where(s => s.Name == "Events").SelectMany(s => s.Lines))
        {
            var parts = WorkspaceProject.Csv(line);
            if (parts.Length < 3 || parts[0] is not ("1" or "Video")) continue;
            OsuBeatmapReader.ValidateOsuResourceReference(parts[2]);
            video = parts[2];
            int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out offset);
            break;
        }
        return new(OsuTimeline.BackgroundFilename(document), video, offset);
    }

    public void Apply(MapDocument document)
    {
        if (Background is not null) OsuBeatmapReader.ValidateOsuResourceReference(Background);
        if (Video is not null) OsuBeatmapReader.ValidateOsuResourceReference(Video);
        var previous = Read(document);
        bool backgroundChanged = Background != previous.Background;
        bool videoChanged = Video != previous.Video || OffsetMs != previous.OffsetMs;
        if (!backgroundChanged && !videoChanged) return;
        string videoPosition = "";
        foreach (var section in document.OriginalSections.Where(s => s.Name == "Events"))
            for (int i = section.Lines.Count - 1; i >= 0; i--)
            {
                var parts = WorkspaceProject.Csv(section.Lines[i]);
                if (parts.Length < 3) continue;
                if (videoChanged && parts[0] is "1" or "Video")
                {
                    if (Video == previous.Video && parts.Length > 3) videoPosition = "," + string.Join(',', parts.Skip(3));
                    section.Lines.RemoveAt(i);
                }
                if (backgroundChanged && parts[0] is "0" or "Background") section.Lines.RemoveAt(i);
            }
        if (backgroundChanged && Background is not null) InsertEvent(document, $"0,0,\"{Background}\",0,0");
        if (videoChanged && Video is not null) InsertEvent(document, $"Video,{OffsetMs.ToString(CultureInfo.InvariantCulture)},\"{Video}\"{videoPosition}");
    }

    public static void InsertEvent(MapDocument document, string line)
    {
        var events = document.OriginalSections.FirstOrDefault(s => s.Name == "Events");
        if (events is null) { events = new OsuSection { Name = "Events" }; document.OriginalSections.Add(events); }
        var lines = events.Lines;
        if (lines.Count == 0) lines.Add(Header);
        int index = AlignHeader(lines);
        if (EventType(line) is "1" or "Video")
            while (index < lines.Count && EventType(lines[index]) is "0" or "Background") index++;
        lines.Insert(index, line);
    }

    internal static int AlignHeader(OsuSectionLines lines)
    {
        for (int i = 0; i < lines.Count; i++)
        {
            if (!lines[i].AsSpan().Trim().Equals(Header, StringComparison.OrdinalIgnoreCase)) continue;
            // Move only the comment so retained media coordinates and event order stay intact.
            int start = i;
            for (int j = i - 1; j >= 0; j--)
            {
                if (string.IsNullOrWhiteSpace(lines[j])) continue;
                if (EventType(lines[j]) is not ("0" or "Background" or "1" or "Video")) break;
                start = j;
            }
            if (start != i)
            {
                string header = lines[i];
                lines.RemoveAt(i);
                lines.Insert(start, header);
            }
            return start + 1;
        }
        return 0;
    }

    private static ReadOnlySpan<char> EventType(string line)
    {
        int comma = line.IndexOf(',');
        return comma < 0 ? default : line.AsSpan(0, comma).Trim();
    }
}
