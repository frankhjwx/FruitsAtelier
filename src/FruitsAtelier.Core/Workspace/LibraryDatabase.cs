using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.Core;

public enum TestplayLatencyMode { Compatibility, Optimal, PowerSaving, Unlimited, VSync }
public enum CatchHitLightingMode { FollowMode, On, Off }
public enum ImportSliderConversionMode { Ask, KeepLegacy, ConvertToFSlider }

public sealed class LibrarySettings
{
    private Dictionary<string, ShortcutBinding[]> shortcutBindings = [];
    public Dictionary<string, ShortcutBinding[]> ShortcutBindings
    {
        get => shortcutBindings;
        set => shortcutBindings = (value ?? []).ToDictionary(pair => pair.Key, pair => (pair.Value ?? [])
            .Where(binding => binding?.Keys is not null).Select(binding => ShortcutBinding.From(binding.Keys))
            .Where(binding => binding.Keys.Length > 0).ToArray());
    }
    public List<MapTemplate> MapTemplates { get; set; } = [];
    public bool NewDifficultyUseSource { get; set; }
    public EditorDockLayouts? DockLayouts { get; set; }
    public bool DiscussionWebMode { get; set; }
    public bool ShowCanvasDiscussionAnnotations { get; set; } = true;
    public const int CurrentFirstRunSetupVersion = 1;
    public int FirstRunSetupVersion { get; set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public bool FirstRunSetupCompleted
    {
        get => FirstRunSetupVersion >= CurrentFirstRunSetupVersion;
        set => FirstRunSetupVersion = value ? CurrentFirstRunSetupVersion : 0;
    }
    public const uint DefaultManualComboColour = 0xF2C66D;
    public const uint DefaultAutoComboColour = 0x69DDB5;
    public uint ManualComboColour { get; set; } = DefaultManualComboColour;
    public uint AutoComboColour { get; set; } = DefaultAutoComboColour;
    public const uint DefaultCanvasGridColour = 0x8F8F8F;
    public const uint DefaultSelectionHighlightColour = 0x59D3C3;
    private uint selectionHighlightColour = DefaultSelectionHighlightColour;
    public uint SelectionHighlightColour
    {
        get => selectionHighlightColour;
        set => selectionHighlightColour = value & 0xFFFFFF;
    }
    public const uint DefaultCanvasCentreLineColour = 0xFFFFFF;
    public const int DefaultCanvasGridOpacity = 40;
    public const uint DefaultStandIndicatorColour = 0xC0C0C0;
    public const uint DefaultWalkIndicatorColour = 0x63B99D;
    public const uint DefaultDashIndicatorColour = 0xD6B365;
    public const uint DefaultHyperDashIndicatorColour = 0xCE7683;
    public string Workspace { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments, Environment.SpecialFolderOption.DoNotVerify), "FruitsAtelier Workspace");
    private string osuRoot = "", legacySongs = "";
    public string OsuRoot { get => osuRoot; set { osuRoot = value; legacySongs = ""; } }
    public string? SelectedSkin { get; set; }
    public string? DefaultSkin { get; set; }
    public bool UseSkinSounds { get; set; } = true;
    public bool Varispeed { get; set; }
    public bool RomanisedMetadata { get; set; } = true;
    public List<string> MapperUsernames { get; set; } = [];
    public bool ScanStandardMaps { get; set; } = true;
    public bool CheckBeatmapUpdates { get; set; } = true;
    private ImportSliderConversionMode importSliderConversion;
    public ImportSliderConversionMode ImportSliderConversion
    {
        get => importSliderConversion;
        set => importSliderConversion = Enum.IsDefined(value) ? value : ImportSliderConversionMode.Ask;
    }
    public bool ConfirmCompensatedImports { get; set; } = true;
    public bool WarnOnTimingOffsets { get; set; }
    public bool DerandomizeDroplets { get; set; } = true;
    public bool DerandomizeNewProjects { get; set; } = true;
    public bool DefaultDropletHardRock { get; set; }
    private double defaultDropletStrength = 20;
    public double DefaultDropletStrength
    {
        get => defaultDropletStrength;
        set => defaultDropletStrength = double.IsFinite(value) ? Math.Clamp(value, 0, 100) : 20;
    }
    public int DefaultDropletSeed { get; set; } = 1337;
    private SliderDropletMode defaultDropletMode = SliderDropletMode.FollowMap;
    public SliderDropletMode DefaultDropletMode
    {
        get => defaultDropletMode;
        set => defaultDropletMode = Enum.IsDefined(value) ? value : SliderDropletMode.FollowMap;
    }
    public bool ExperimentalSnapDivisions { get; set; }
    public bool ExperimentalAspireMapping { get; set; }
    public bool PreserveSameTimeObjects { get; set; }
    public bool LazerEditing { get; set; }
    public bool MappingSpeedDistanceSnap { get; set; }
    public bool LazerSpeedDistanceSnap { get; set; } = true;
    public bool LazerDistanceGuidesVisible { get; set; } = true;
    // Immutable snapshots let canvas guides cache the combined fixed and custom speeds by identity.
    private IReadOnlyList<double> lazerDistanceCustomSpeeds = Array.AsReadOnly(Array.Empty<double>());
    public IReadOnlyList<double> LazerDistanceCustomSpeeds
    {
        get => lazerDistanceCustomSpeeds;
        set => lazerDistanceCustomSpeeds = Array.AsReadOnly((value ?? []).Where(speed => double.IsFinite(speed)
            && speed > 0 && speed <= 3 && speed != .5 && speed != 1).Distinct().Order().Take(DistanceSnap.MaximumPresets).ToArray());
    }
    private CatchHitLightingMode catchHitLighting;
    public CatchHitLightingMode CatchHitLighting
    {
        get => catchHitLighting;
        set => catchHitLighting = Enum.IsDefined(value) ? value : CatchHitLightingMode.FollowMode;
    }
    public bool UseFixedHitLightingColour { get; set; }
    private uint hitLightingColour = 0xFFFFFF;
    public uint HitLightingColour
    {
        get => hitLightingColour;
        set => hitLightingColour = value & 0xFFFFFF;
    }
    public bool ReverseCanvasScroll { get; set; }
    private SliderDrawingOptions sliderDrawing = new();
    public SliderDrawingOptions SliderDrawing
    {
        get => sliderDrawing;
        set => sliderDrawing = value?.Validated() ?? new();
    }
    private FreehandOptions freehand = new();
    public FreehandOptions Freehand
    {
        get => freehand;
        set => freehand = value == null ? new() : value with
        {
            Stabilization = Math.Clamp(value.Stabilization, 0, 100),
            Smoothing = Math.Clamp(value.Smoothing, 0, 100)
        };
    }
    public bool LockDropletSelection { get; set; } = true;
    public bool LockSlidersToCanvas { get; set; }
    public bool RotationSelectionCentre { get; set; } = true;
    public bool RotationClockwise { get; set; } = true;
    private double osuSliderDefaultSv = 1;
    public double OsuSliderDefaultSv
    {
        get => osuSliderDefaultSv;
        set => osuSliderDefaultSv = double.IsFinite(value) ? Math.Clamp(value, .1, 10) : 1;
    }
    private TestplayLatencyMode testplayLatency = TestplayLatencyMode.Optimal;
    // The old TestplayLatency key also stored implicit defaults. Persist choices under the new default separately.
    [System.Text.Json.Serialization.JsonPropertyName("TestplayLatencyPreference")]
    public TestplayLatencyMode TestplayLatency
    {
        get => testplayLatency;
        set => testplayLatency = Enum.IsDefined(value) ? value : TestplayLatencyMode.Compatibility;
    }
    public bool LowLatencyDisplay { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public DateOnly? SeasonalThemeDismissedOn { get; set; }
    private EditorThemeId editorTheme;
    public EditorThemeId EditorTheme
    {
        get => editorTheme;
        set => editorTheme = Enum.IsDefined(value) ? value : EditorThemeId.Graphite;
    }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EditorThemePalette? CustomTheme { get; set; }
    public const int DefaultUiScalePercent = 150;
    public const int MinimumUiScalePercent = 50;
    public const int MaximumUiScalePercent = 200;
    public const int UiScaleStep = 25;
    private int uiScalePercent = DefaultUiScalePercent;
    public int UiScalePercent
    {
        get => uiScalePercent;
        set => uiScalePercent = Math.Clamp((int)Math.Round(value / (double)UiScaleStep),
            MinimumUiScalePercent / UiScaleStep, MaximumUiScalePercent / UiScaleStep) * UiScaleStep;
    }
    public bool AudioDiagnostics { get; set; }
    public bool AudioDiagnosticFrames { get; set; }
    private string audioDiagnosticProfile = "event-10";
    public string AudioDiagnosticProfile
    {
        get => audioDiagnosticProfile;
        set => audioDiagnosticProfile = value is "event-50" or "poll-10" or "poll-50" ? value : "event-10";
    }
    public bool Fullscreen { get; set; }
    // Hosts retain their native dimensions: Windows outer pixels and macOS logical client units.
    public EditorWindowPreferences? WindowsWindow { get; set; }
    public EditorWindowPreferences? MacWindow { get; set; }
    public EditorWindowPreferences? LinuxWindow { get; set; }
    public bool ShowSliderPaths { get; set; } = true;
    public bool ShowSelectionRect { get; set; } = true;
    public uint StandIndicatorColour { get; set; } = DefaultStandIndicatorColour;
    public uint WalkIndicatorColour { get; set; } = DefaultWalkIndicatorColour;
    public uint DashIndicatorColour { get; set; } = DefaultDashIndicatorColour;
    public uint HyperDashIndicatorColour { get; set; } = DefaultHyperDashIndicatorColour;
    private double playbackLineFromBottom = .25;
    public double PlaybackLineFromBottom
    {
        get => playbackLineFromBottom;
        set => playbackLineFromBottom = double.IsFinite(value) ? Math.Clamp(value, .05, .95) : .25;
    }
    public RecordingPreferences Recording { get; set; } = new();
    public bool ShowTestplayCombo { get; set; } = true;
    public bool ShowTestplayFruitStack { get; set; } = true;
    public bool ForceBackgroundDim { get; set; }
    public bool EnableVideoStoryboard { get; set; } = true;
    public float CanvasControlsOffsetX { get; set; }
    public float CanvasControlsOffsetY { get; set; }
    private float canvasControlsScale = 1;
    public float CanvasControlsScale { get => canvasControlsScale; set => canvasControlsScale = float.IsFinite(value) ? Math.Clamp(value, .5f, 1) : 1; }
    public float BookmarkToolbarOffsetX { get; set; }
    public uint CanvasGridColour { get; set; } = DefaultCanvasGridColour;
    public uint CanvasCentreLineColour { get; set; } = DefaultCanvasCentreLineColour;
    private int canvasGridOpacity = DefaultCanvasGridOpacity;
    public int CanvasGridOpacity { get => canvasGridOpacity; set => canvasGridOpacity = Math.Clamp(value, 0, 100); }
    public const double DefaultMovementLabelTimeThresholdMs = 37.5;
    private double movementLabelTimeThresholdMs = DefaultMovementLabelTimeThresholdMs;
    public double MovementLabelTimeThresholdMs
    {
        get => movementLabelTimeThresholdMs;
        set => movementLabelTimeThresholdMs = double.IsFinite(value) ? Math.Clamp(value, 0, 500) : DefaultMovementLabelTimeThresholdMs;
    }
    private int mappingCanvasBackgroundDim = 90;
    public int MappingCanvasBackgroundDim { get => mappingCanvasBackgroundDim; set => mappingCanvasBackgroundDim = Math.Clamp(value, 0, 100); }
    private int backgroundDim = 90;
    public int BackgroundDim { get => backgroundDim; set => backgroundDim = Math.Clamp(value, 0, 100); }
    public Dictionary<Guid, MapEditingPreferences> MapEditingPreferences { get; set; } = [];
    public const int MaximumObjectSnapBeats = 4;
    public bool ObjectSnap { get; set; }
    private int objectSnapEarlierBeats = 2, objectSnapLaterBeats = 1;
    public int ObjectSnapEarlierBeats { get => objectSnapEarlierBeats; set => objectSnapEarlierBeats = Math.Clamp(value, 0, MaximumObjectSnapBeats); }
    public int ObjectSnapLaterBeats { get => objectSnapLaterBeats; set => objectSnapLaterBeats = Math.Clamp(value, 0, MaximumObjectSnapBeats); }

    private double canvasZoom = .6, objectTimelineScale = .18, waveformSpanMs = 10000;
    public double CanvasZoom { get => canvasZoom; set => canvasZoom = double.IsFinite(value) ? Math.Clamp(value, .01, 2) : .6; }
    private double canvasTimeZoom = .6;
    public bool UniformCanvasScale { get; set; } = true;
    public double CanvasTimeZoom { get => canvasTimeZoom; set => canvasTimeZoom = double.IsFinite(value) ? Math.Clamp(value, .01, 2) : .6; }
    public double ObjectTimelineScale { get => objectTimelineScale; set => objectTimelineScale = double.IsFinite(value) ? Math.Clamp(value, .025, 16) : .18; }
    private float objectTimelineHeight = 64, overviewTimelineHeight = 40;
    public float ObjectTimelineHeight { get => objectTimelineHeight; set => objectTimelineHeight = float.IsFinite(value) ? Math.Clamp(value, 32, 64) : 64; }
    public float OverviewTimelineHeight { get => overviewTimelineHeight; set => overviewTimelineHeight = float.IsFinite(value) ? Math.Clamp(value, 16, 40) : 40; }
    public bool OverviewTimelineCollapsed { get; set; }
    public double WaveformSpanMs { get => waveformSpanMs; set => waveformSpanMs = double.IsFinite(value) ? Math.Clamp(value, 100, int.MaxValue * 2d) : 10000; }
    public int TestplayLeftKey { get; set; } = 37;
    public int TestplayRightKey { get; set; } = 39;
    public int TestplayDashKey { get; set; } = 16;
    private double testplayStartupDelaySeconds = 1;
    private double testplaySpeed = 1;
    private CatchMods testplayMods;
    public CatchMods TestplayMods { get => testplayMods; set => testplayMods = CatchModRules.Normalize(value); }
    public double TestplaySpeed
    {
        get => testplaySpeed;
        set => testplaySpeed = double.IsFinite(value) ? Math.Clamp(value, .1, 1.5) : 1;
    }
    public double TestplayStartupDelaySeconds
    {
        get => testplayStartupDelaySeconds;
        set => testplayStartupDelaySeconds = double.IsFinite(value) ? Math.Clamp(value, 0, 5) : 1;
    }
    private int masterVolume = 50, songVolume = 50, hitsoundVolume = 50;
    public int MasterVolume { get => masterVolume; set => masterVolume = Math.Clamp(value, 0, 100); }
    public int SongVolume { get => songVolume; set => songVolume = Math.Clamp(value, 0, 100); }
    public int HitsoundVolume { get => hitsoundVolume; set => hitsoundVolume = Math.Clamp(value, 0, 100); }
    [System.Text.Json.Serialization.JsonIgnore]
    public string Songs
    {
        get => string.IsNullOrWhiteSpace(OsuRoot) ? legacySongs : Path.Combine(OsuRoot, "Songs");
        set
        {
            if (string.IsNullOrWhiteSpace(value)) { OsuRoot = ""; return; }
            string path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(value));
            if (Path.GetFileName(path).Equals("Songs", StringComparison.OrdinalIgnoreCase)) OsuRoot = Path.GetDirectoryName(path)!;
            else { osuRoot = ""; legacySongs = path; }
        }
    }
    [System.Text.Json.Serialization.JsonPropertyName("Songs")]
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? LegacySongs { get => legacySongs.Length == 0 ? null : legacySongs; set { if (value is not null) Songs = value; } }
    [System.Text.Json.Serialization.JsonIgnore]
    public string Skins => string.IsNullOrWhiteSpace(OsuRoot) ? "" : Path.Combine(OsuRoot, "Skins");
    public static string SettingsPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify), "FruitsAtelier", "library.json");
    // Settings drafts replace changed collections; unchanged preference data stays shared.
    public LibrarySettings ShallowCopy() => (LibrarySettings)MemberwiseClone();
    public static LibrarySettings Load(string? path = null) => File.Exists(path ?? SettingsPath)
        ? JsonSerializer.Deserialize<LibrarySettings>(File.ReadAllText(path ?? SettingsPath)) ?? new()
        : new() { LowLatencyDisplay = true };
    public void Save(string? path = null)
    {
        Workspace = Path.GetFullPath(Workspace);
        if (!string.IsNullOrWhiteSpace(OsuRoot)) OsuRoot = Path.GetFullPath(OsuRoot);
        WorkspaceProject.ValidateRoots(Workspace, Songs);
        Directory.CreateDirectory(Workspace);
        path = Path.GetFullPath(path ?? SettingsPath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        AtomicFile.Write(path, JsonSerializer.Serialize(this));
    }
}

public sealed class MapEditingPreferences
{
    private string activePanel = "Mapping";
    public string ActivePanel
    {
        get => activePanel;
        set => activePanel = value is "Timing" or "Hitsounding" ? value : "Mapping";
    }
    public bool AnchorSnap { get; set; }
    private int beatSnapDivisor = 4;
    public int BeatSnapDivisor
    {
        get => beatSnapDivisor;
        set => beatSnapDivisor = value is >= 1 and <= 12 or 16 or 24 or 32 or 48 ? value : 4;
    }
    public bool GridSnap { get; set; }
    public bool DistanceSnap { get; set; }
    public bool MovementAnalysis { get; set; }
    public int HitsoundingMutedLanes { get; set; }
    public int HitsoundingLockedLanes { get; set; } = 1;
    public bool HitsoundingDraw { get; set; }
    public bool? HitsoundingPrecise { get; set; }
    public bool? HitsoundingShowText { get; set; }
    public double HitsoundingSpan { get; set; } = 4000;
    public double HitsoundingHeadRatio { get; set; } = .3;
    private int gridLevel = 4;
    public int GridLevel { get => gridLevel; set => gridLevel = value is 4 or 8 or 16 or 32 ? value : 4; }
}

public sealed record LibraryMap(string Path, string Directory, string Title, string TitleUnicode, string Artist, string ArtistUnicode,
    string Creator, string Difficulty, string Tags, string Source, string Audio, string Background, string? ProjectPath = null, bool ExternalMissing = false, int Mode = 2, bool ReferenceSearching = false, long BeatmapId = 0, long BeatmapSetId = 0, long DateAddedUtcTicks = 0)
{
    [System.Text.Json.Serialization.JsonIgnore] public string? LinkedOsuPath { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public bool CanCheckOnline => BeatmapId > 0 && BeatmapSetId > 0 && !ExternalMissing && !ReferenceSearching
        && (LinkedOsuPath ?? Path).EndsWith(".osu", StringComparison.OrdinalIgnoreCase);
}
public sealed record LibraryScan(int Count, IReadOnlyList<string> Errors);
public sealed record LibraryScanProgress(int Files, int Indexed, int Errors);

public sealed class LibraryDatabase
{
    private readonly string workspace, songs;
    private long revision;
    private (string Path, long Stamp, long Size)[]? projectIndexFiles;
    public long Revision => Interlocked.Read(ref revision);
    public LibraryDatabase(string workspace, string songs)
    {
        WorkspaceProject.ValidateRoots(workspace, songs, false);
        this.workspace = Path.GetFullPath(workspace); this.songs = string.IsNullOrWhiteSpace(songs) ? "" : Path.GetFullPath(songs);
        Directory.CreateDirectory(workspace);
        using var db = Open();
        using var command = db.CreateCommand();
        command.CommandText = "PRAGMA journal_mode=WAL; CREATE TABLE IF NOT EXISTS maps(path TEXT PRIMARY KEY, root TEXT NOT NULL, stamp INTEGER NOT NULL, size INTEGER NOT NULL, data TEXT NOT NULL, search TEXT NOT NULL); CREATE TABLE IF NOT EXISTS projects(path TEXT PRIMARY KEY, source TEXT, name TEXT NOT NULL); CREATE TABLE IF NOT EXISTS external_sources(path TEXT PRIMARY KEY, archive TEXT); CREATE TABLE IF NOT EXISTS project_sources(project TEXT NOT NULL, source TEXT NOT NULL, PRIMARY KEY(project,source));";
        command.ExecuteNonQuery();
        command.CommandText = "CREATE TABLE IF NOT EXISTS project_metadata(project TEXT PRIMARY KEY,path TEXT,stamp INTEGER,size INTEGER,data TEXT); CREATE TABLE IF NOT EXISTS source_dates(directory TEXT PRIMARY KEY COLLATE NOCASE, ticks INTEGER NOT NULL);";
        command.ExecuteNonQuery();
        command.CommandText = "CREATE TABLE IF NOT EXISTS project_difficulty_metadata(project TEXT NOT NULL,path TEXT PRIMARY KEY,stamp INTEGER,size INTEGER,data TEXT NOT NULL,source TEXT); CREATE INDEX IF NOT EXISTS project_difficulty_source ON project_difficulty_metadata(source); CREATE INDEX IF NOT EXISTS project_difficulty_project ON project_difficulty_metadata(project);";
        command.ExecuteNonQuery();
        command.CommandText = "PRAGMA user_version";
        if (Convert.ToInt64(command.ExecuteScalar()) < 5)
        {
            // Rebuild derived metadata so unchanged files acquire online identities.
            command.CommandText = "DELETE FROM maps WHERE COALESCE(json_extract(data,'$.Mode'),2) NOT IN (0,2); UPDATE maps SET stamp=-1; PRAGMA user_version=5;";
            command.ExecuteNonQuery();
        }
        command.CommandText = "PRAGMA user_version";
        if (Convert.ToInt64(command.ExecuteScalar()) < 7)
        {
            command.CommandText = "UPDATE maps SET stamp=-1; DELETE FROM project_metadata; PRAGMA user_version=7;";
            command.ExecuteNonQuery();
        }
        command.CommandText = "PRAGMA user_version";
        if (Convert.ToInt64(command.ExecuteScalar()) < 9)
        {
            command.CommandText = "UPDATE project_metadata SET stamp=-1; UPDATE project_difficulty_metadata SET stamp=-1; PRAGMA user_version=9;";
            command.ExecuteNonQuery();
        }
        command.CommandText = "CREATE INDEX IF NOT EXISTS maps_root ON maps(root); CREATE INDEX IF NOT EXISTS maps_directory_nocase ON maps(json_extract(data,'$.Directory') COLLATE NOCASE); CREATE INDEX IF NOT EXISTS project_sources_source ON project_sources(source,project);";
        command.ExecuteNonQuery();
        command.CommandText = "CREATE INDEX IF NOT EXISTS maps_identity ON maps(root,json_extract(data,'$.BeatmapId')); CREATE INDEX IF NOT EXISTS maps_song ON maps(root,json_extract(data,'$.Artist'),json_extract(data,'$.Title'));";
        command.ExecuteNonQuery();
        command.CommandText = "CREATE INDEX IF NOT EXISTS maps_search ON maps(root,search,path)";
        command.ExecuteNonQuery();
    }
    private SqliteConnection Open()
    {
        string path = Path.Combine(workspace, "library.db"); WorkspaceProject.RejectLinks(path);
        var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString()); db.Open(); return db;
    }
    public LibrarySearchSnapshot SearchSnapshot(string query, bool projectsOnly = false, IReadOnlyCollection<string>? favourites = null, LibraryOrganization? organization = null) => new(Open(), songs, query, projectsOnly, favourites, organization);
    public void ClearDerivedCache()
    {
        using var db = Open();
        using var command = db.CreateCommand();
        // Source registrations and project associations survive an index rebuild.
        command.CommandText = "DELETE FROM maps; DELETE FROM source_dates;";
        command.ExecuteNonQuery();
        command.CommandText = "VACUUM";
        command.ExecuteNonQuery();
    }
    public void RegisterSource(string directory, string? archive = null)
    {
        directory = Path.GetFullPath(directory);
        WorkspaceProject.RejectLinks(directory);
        if (!Directory.Exists(directory)) throw new DirectoryNotFoundException(directory);
        if (WorkspaceProject.Within(directory, workspace)
            || WorkspaceProject.Within(workspace, directory) && !WorkspaceProject.Within(Path.Combine(workspace, "Resources"), directory))
            throw new InvalidOperationException(L.Get("library.externalOverlap"));
        if (songs.Length > 0 && WorkspaceProject.Within(songs, directory)) return;
        using var db = Open(); using var command = db.CreateCommand();
        command.CommandText = "INSERT INTO external_sources VALUES($p,$a) ON CONFLICT(path) DO UPDATE SET archive=COALESCE(excluded.archive,archive)";
        command.Parameters.AddWithValue("$p", directory);
        command.Parameters.AddWithValue("$a", archive is null ? DBNull.Value : Path.GetFullPath(archive));
        command.ExecuteNonQuery();
    }
    public IReadOnlyList<string> SourceDirectories()
    {
        using var db = Open(); using var command = db.CreateCommand();
        command.CommandText = "SELECT path FROM external_sources ORDER BY path";
        using var reader = command.ExecuteReader(); var paths = new List<string>();
        while (reader.Read()) paths.Add(reader.GetString(0));
        return paths;
    }
    public string? ProjectForSource(string directory)
    {
        ReindexProjects();
        using var db = Open(); using var command = db.CreateCommand();
        command.CommandText = "SELECT project FROM project_sources WHERE source=$s ORDER BY project LIMIT 1";
        command.Parameters.AddWithValue("$s", Path.GetFullPath(directory));
        return command.ExecuteScalar() as string;
    }

    public LibrarySetDeletion PrepareSetDeletion(LibraryMap map)
    {
        if ((map.ProjectPath ?? ProjectForSource(map.Directory)) is { } project)
            throw new InvalidOperationException(L.Get("library.sourceAlreadyLinked", project));

        // A search or collection may show only a subset of the indexed difficulties.
        using var db = Open();
        using var command = db.CreateCommand();
        command.CommandText = "SELECT path,root,stamp,size FROM maps WHERE json_extract(data,'$.Directory') COLLATE NOCASE=$directory "
            + "AND (root=$songs OR root IN (SELECT path FROM external_sources)) ORDER BY path";
        command.Parameters.AddWithValue("$directory", map.Directory);
        command.Parameters.AddWithValue("$songs", songs);
        var files = new List<(string Path, string Hash)>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var file = new FileInfo(reader.GetString(0));
            if (file.DirectoryName != map.Directory || !WorkspaceProject.Within(reader.GetString(1), file.FullName)
                || !file.Extension.Equals(".osu", StringComparison.OrdinalIgnoreCase))
                throw new IOException(L.Get("library.setChanged"));
            WorkspaceProject.RejectLinks(file.FullName);
            if (file.Length != reader.GetInt64(3) || file.LastWriteTimeUtc.Ticks != reader.GetInt64(2))
                throw new IOException(L.Get("library.setChanged"));
            files.Add((file.FullName, WorkspaceProject.Hash(file.FullName)));
        }
        if (!files.Any(f => f.Path == map.Path))
            throw new FileNotFoundException(L.Get("library.setChanged"), map.Path);
        if (ReadMetadata(map.Path) != map)
            throw new IOException(L.Get("library.setChanged"));
        return new LibrarySetDeletion(this, workspace, map, files);
    }

    public static string Normalize(string value) => value.Normalize(NormalizationForm.FormKC).ToUpperInvariant();
    public LibraryScan Scan(CancellationToken cancellation = default, Action<LibraryScanProgress>? progress = null)
        => ScanDirectories(null, cancellation, progress);

    public LibraryScan ScanDirectories(IEnumerable<string>? changedDirectories, CancellationToken cancellation = default,
        Action<LibraryScanProgress>? progress = null, bool scanStandardMaps = true, string? priorityDirectory = null)
    {
        if (!scanStandardMaps)
        {
            using var db = Open(); using var remove = db.CreateCommand();
            remove.CommandText = "DELETE FROM maps WHERE json_extract(data,'$.Mode')=0";
            Interlocked.Add(ref revision, remove.ExecuteNonQuery());
        }
        int files = 0, indexed = 0, failures = 0;
        void Report(bool accepted, bool failed)
        {
            files++; if (accepted) indexed++; if (failed) failures++;
            progress?.Invoke(new(files, indexed, failures));
        }
        progress?.Invoke(new(0, 0, 0));
        var roots = SourceDirectories().ToList();
        if (songs.Length > 0) roots.Add(songs);
        string[]? changed = changedDirectories?.Select(Path.GetFullPath).Distinct(WorkspaceSynchronization.Paths).ToArray();
        int count = 0; var errors = new List<string>();
        foreach (string root in roots.Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(root => priorityDirectory is not null && WorkspaceProject.Within(root, priorityDirectory)))
        {
            cancellation.ThrowIfCancellationRequested();
            if (!Directory.Exists(root))
            {
                errors.Add(L.Get("library.sourceMissing", root));
                ScanRoot(root, cancellation, Report, root, scanStandardMaps);
                continue;
            }
            string[] scopes = changed is null ? [root] : changed.Where(p => WorkspaceProject.Within(root, p))
                .Where(p => !changed.Any(parent => !WorkspaceSynchronization.Paths.Equals(p, parent) && WorkspaceProject.Within(parent, p))).ToArray();
            foreach (string scope in scopes)
            {
                var result = ScanRoot(root, cancellation, Report, scope, scanStandardMaps, priorityDirectory); count += result.Count; errors.AddRange(result.Errors);
            }
        }
        ReindexProjects(); return new(count, errors);
    }
    private LibraryScan ScanRoot(string root, CancellationToken cancellation, Action<bool, bool> report, string scope, bool scanStandardMaps, string? priorityDirectory = null)
    {
        using var db = Open();
        int count = 0;
        var errors = new List<string>(); var seen = new HashSet<string>(StringComparer.Ordinal);
        var unreadableDirectories = new List<string>();
        var cached = new Dictionary<string, (long Stamp, long Size)>();
        using (var command = db.CreateCommand())
        {
            command.CommandText = "SELECT path,stamp,size FROM maps WHERE root=$root"; command.Parameters.AddWithValue("$root", root);
            if (!WorkspaceSynchronization.Paths.Equals(root, scope))
            {
                command.CommandText += " AND (json_extract(data,'$.Directory') COLLATE NOCASE=$scope OR substr(json_extract(data,'$.Directory'),1,length($prefix)) COLLATE NOCASE=$prefix)";
                command.Parameters.AddWithValue("$scope", scope);
                command.Parameters.AddWithValue("$prefix", Path.TrimEndingDirectorySeparator(scope) + Path.DirectorySeparatorChar);
            }
            using var reader = command.ExecuteReader(); while (reader.Read()) cached[reader.GetString(0)] = (reader.GetInt64(1), reader.GetInt64(2));
        }
        var pending = new List<(string Path, long Stamp, long Size, LibraryMap? Map)>();
        void Flush()
        {
            if (pending.Count == 0) return;
            using var transaction = db.BeginTransaction();
            using var write = db.CreateCommand(); write.Transaction = transaction;
            write.CommandText = "INSERT OR REPLACE INTO maps VALUES($p,$r,$t,$s,$d,$q)";
            foreach (string name in new[] { "$p", "$r", "$t", "$s", "$d", "$q" }) write.Parameters.AddWithValue(name, "");
            using var delete = db.CreateCommand(); delete.Transaction = transaction;
            delete.CommandText = "DELETE FROM maps WHERE path=$p"; delete.Parameters.AddWithValue("$p", "");
            foreach (var item in pending)
            {
                if (item.Map is not { } map)
                { delete.Parameters["$p"].Value = item.Path; delete.ExecuteNonQuery(); continue; }
                write.Parameters["$p"].Value = item.Path; write.Parameters["$r"].Value = root;
                write.Parameters["$t"].Value = item.Stamp; write.Parameters["$s"].Value = item.Size;
                write.Parameters["$d"].Value = JsonSerializer.Serialize(map);
                write.Parameters["$q"].Value = Normalize(string.Join(" ", map.Title, map.TitleUnicode, map.Artist, map.ArtistUnicode, map.Creator, map.Difficulty, map.Tags, map.Source));
                write.ExecuteNonQuery();
            }
            transaction.Commit(); Interlocked.Add(ref revision, pending.Count); pending.Clear();
        }
        var directories = new Stack<string>();
        directories.Push(scope);
        while (directories.TryPop(out string? directory))
        {
            cancellation.ThrowIfCancellationRequested();
            FileInfo[] files;
            try
            {
                WorkspaceProject.RejectLinks(directory);
                var folder = new DirectoryInfo(directory);
                foreach (var child in folder.EnumerateDirectories().OrderBy(child => priorityDirectory is not null && WorkspaceProject.Within(child.FullName, priorityDirectory) ? 1 : 0))
                    if ((child.Attributes & FileAttributes.ReparsePoint) == 0) directories.Push(child.FullName);
                files = folder.EnumerateFiles().Where(p => p.Extension.Equals(".osu", StringComparison.OrdinalIgnoreCase)).ToArray();
            }
            catch (DirectoryNotFoundException) when (!Directory.Exists(directory)) { continue; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                unreadableDirectories.Add(directory);
                errors.Add(directory + ": " + e.Message);
                continue;
            }
            if (files.Length > 0)
            {
                using var dates = db.CreateCommand();
                dates.CommandText = "INSERT INTO source_dates VALUES($directory,$ticks) ON CONFLICT(directory) DO UPDATE SET ticks=excluded.ticks WHERE ticks<>excluded.ticks";
                dates.Parameters.AddWithValue("$directory", directory);
                dates.Parameters.AddWithValue("$ticks", files.Min(f => f.LastWriteTimeUtc.Ticks));
                if (dates.ExecuteNonQuery() > 0) Interlocked.Increment(ref revision);
            }
            foreach (var info in files)
            {
                string file = info.FullName;
                cancellation.ThrowIfCancellationRequested();
                bool accepted = false, failed = false;
                try
                {
                    // Enumeration supplies size, timestamp and attributes without one stat per field.
                    if ((info.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException(L.Get("resource.link", file));
                    var stamp = info.LastWriteTimeUtc.Ticks;
                    if (cached.TryGetValue(file, out var old) && old == (stamp, info.Length)) { seen.Add(file); accepted = true; continue; }
                    var map = ReadMetadata(file);
                    if (map is null || !scanStandardMaps && map.Mode == 0) continue;
                    seen.Add(file);
                    pending.Add((file, stamp, info.Length, map));
                    if (count == 0 || pending.Count >= 128) Flush();
                    accepted = true;
                }
                catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException) { seen.Add(file); failed = true; errors.Add(file + ": " + e.Message); }
                finally { if (accepted) count++; report(accepted, failed); }
            }
            if (priorityDirectory is not null && WorkspaceSynchronization.Paths.Equals(directory, priorityDirectory)) Flush();
        }
        // A removed folder is never visited. Only failed subtrees can still contain unseen maps.
        foreach (var path in cached.Keys.Where(p => !seen.Contains(p)))
            if (!unreadableDirectories.Any(directory => WorkspaceProject.Within(directory, path)))
            {
                pending.Add((path, 0, 0, null));
                if (pending.Count >= 128) Flush();
            }
        Flush();
        return new(count, errors);
    }

    public void ReindexProjects() { lock (WorkspaceProject.Gate) ReindexProjectsLocked(); }
    private void ReindexProjectsLocked()
    {
        foreach (var previous in Directory.EnumerateDirectories(workspace, "*.previous")) WorkspaceProject.Recover(previous[..^9]);
        foreach (var updating in Directory.EnumerateDirectories(workspace, "*.updating")) WorkspaceProject.Recover(updating[..^9]);
        var manifests = Directory.EnumerateDirectories(workspace)
            .Where(folder => !folder.EndsWith(".saving") && !folder.EndsWith(".previous") && !folder.EndsWith(".updating"))
            .Select(folder => new FileInfo(Path.Combine(folder, WorkspaceProject.ManifestName))).Where(file => file.Exists)
            .Select(file => (Path: file.FullName, Stamp: file.LastWriteTimeUtc.Ticks, Size: file.Length)).OrderBy(file => file.Path, WorkspaceSynchronization.Paths).ToArray();
        if (projectIndexFiles is not null && projectIndexFiles.SequenceEqual(manifests)) return;
        using var db = Open();
        if (manifests.Length == 0)
        {
            using var existing = db.CreateCommand();
            existing.CommandText = "SELECT EXISTS(SELECT 1 FROM projects) OR EXISTS(SELECT 1 FROM project_sources)";
            if (Convert.ToInt64(existing.ExecuteScalar()) == 0) { projectIndexFiles = manifests; return; }
        }
        using var transaction = db.BeginTransaction();
        bool projectsReadable = true;
        using (var clear = db.CreateCommand()) { clear.Transaction = transaction; clear.CommandText = "DELETE FROM projects; DELETE FROM project_sources"; clear.ExecuteNonQuery(); }
        foreach (var file in manifests)
        {
            string folder = Path.GetDirectoryName(file.Path)!;
            try
            {
                var manifest = WorkspaceProject.ReadManifest(folder, includeSync: false);
                using var command = db.CreateCommand(); command.Transaction = transaction;
                command.CommandText = "INSERT INTO projects VALUES($p,$s,$n)";
                command.Parameters.AddWithValue("$p", folder);
                command.Parameters.AddWithValue("$s", manifest.SongsRoot is not null && manifest.SourceDirectory is not null ? Path.GetFullPath(Path.Combine(manifest.SongsRoot, manifest.SourceDirectory)) : manifest.ExternalSourceDirectory is { } external ? Path.GetFullPath(external) : DBNull.Value);
                command.Parameters.AddWithValue("$n", manifest.Name); command.ExecuteNonQuery();
                try
                {
                    long added = manifest.Difficulties.Where(d => Path.GetFileName(d.File) == d.File)
                        .Select(d => new FileInfo(Path.Combine(folder, d.File))).Where(f => f.Exists)
                        .Select(f => f.LastWriteTimeUtc.Ticks).DefaultIfEmpty(0).Min();
                    IndexProjectMetadata(db, transaction, folder, manifest, added);
                    foreach (var difficulty in manifest.Difficulties)
                        IndexProjectMetadata(db, transaction, folder, manifest, added, difficulty);
                    using var stale = db.CreateCommand(); stale.Transaction = transaction;
                    stale.CommandText = "DELETE FROM project_difficulty_metadata WHERE project=$p AND path NOT IN (SELECT value FROM json_each($paths))";
                    stale.Parameters.AddWithValue("$p", folder);
                    stale.Parameters.AddWithValue("$paths", JsonSerializer.Serialize(manifest.Difficulties.Select(d => Path.Combine(folder, d.File))));
                    stale.ExecuteNonQuery();
                }
                catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException or InvalidDataException)
                { /* An unreadable difficulty must not hide its workspace project. */ }
                var sources = manifest.Difficulties.Select(d => d.Source).Where(p => p is not null)
                    .Select(p => Path.GetDirectoryName(Path.GetFullPath(p!))!).ToList();
                if (manifest.ExternalSourceDirectory is { } externalDirectory) sources.Add(externalDirectory);
                if (manifest.SongsRoot is not null && manifest.SourceDirectory is not null) sources.Add(Path.Combine(manifest.SongsRoot, manifest.SourceDirectory));
                foreach (string source in sources.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    using var link = db.CreateCommand(); link.Transaction = transaction;
                    link.CommandText = "INSERT OR IGNORE INTO project_sources VALUES($p,$s)";
                    link.Parameters.AddWithValue("$p", folder); link.Parameters.AddWithValue("$s", Path.GetFullPath(source)); link.ExecuteNonQuery();
                }
            }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { projectsReadable = false; }
        }
        using (var cleanup = db.CreateCommand())
        {
            cleanup.Transaction = transaction;
            cleanup.CommandText = "DELETE FROM project_metadata WHERE project NOT IN (SELECT path FROM projects); DELETE FROM project_difficulty_metadata WHERE project NOT IN (SELECT path FROM projects);";
            cleanup.ExecuteNonQuery();
        }
        transaction.Commit();
        Interlocked.Increment(ref revision);
        projectIndexFiles = projectsReadable ? manifests : null;
    }

    private static void IndexProjectMetadata(SqliteConnection db, SqliteTransaction transaction, string folder, WorkspaceManifest manifest, long added, WorkspaceDifficulty? selectedDifficulty = null)
    {
        var difficulty = selectedDifficulty ?? manifest.Difficulties.FirstOrDefault();
        if (difficulty is null || Path.GetFileName(difficulty.File) != difficulty.File) return;
        string path = Path.Combine(folder, difficulty.File);
        var file = new FileInfo(path);
        if (!file.Exists) return;
        using var command = db.CreateCommand(); command.Transaction = transaction;
        string table = selectedDifficulty is null ? "project_metadata" : "project_difficulty_metadata";
        command.Parameters.AddWithValue("$added", added);
        string sourceCondition = selectedDifficulty is null ? "" : " AND source IS $source";
        command.CommandText = $"SELECT EXISTS(SELECT 1 FROM {table} WHERE project=$p AND path=$f AND stamp=$t AND size=$s AND json_extract(data,'$.DateAddedUtcTicks')=$added{sourceCondition})";
        command.Parameters.AddWithValue("$p", folder); command.Parameters.AddWithValue("$f", path);
        command.Parameters.AddWithValue("$t", file.LastWriteTimeUtc.Ticks); command.Parameters.AddWithValue("$s", file.Length);
        if (selectedDifficulty is not null)
        {
            command.Parameters.AddWithValue("$source", (object?)WorkspaceSynchronization.Target(selectedDifficulty) ?? DBNull.Value);
        }
        if (Convert.ToInt64(command.ExecuteScalar()) != 0) return;
        var document = ProjectSerializer.ReadFile(path);
        string Get(string key) => OsuBeatmapReader.Setting(document, "Metadata", key) ?? "";
        var map = new LibraryMap(path, folder, Get("Title") is { Length: > 0 } title ? title : manifest.Name,
            Get("TitleUnicode"), Get("Artist"), Get("ArtistUnicode"), Get("Creator"), difficulty.Name, Get("Tags"), Get("Source"),
            document.AudioPath ?? "", ProjectBackground(document, folder), folder, Mode: OsuBeatmapReader.Setting(document, "General", "Mode") == "0" ? 0 : 2,
            BeatmapId: long.TryParse(Get("BeatmapID"), out var mapId) ? mapId : 0,
            BeatmapSetId: long.TryParse(Get("BeatmapSetID"), out var setId) ? setId : 0, DateAddedUtcTicks: added);
        command.Parameters.RemoveAt("$added");
        command.CommandText = selectedDifficulty is null ? "INSERT OR REPLACE INTO project_metadata VALUES($p,$f,$t,$s,$d)"
            : "INSERT OR REPLACE INTO project_difficulty_metadata VALUES($p,$f,$t,$s,$d,$source)";
        command.Parameters.AddWithValue("$d", JsonSerializer.Serialize(map)); command.ExecuteNonQuery();
    }

    private static string ProjectBackground(MapDocument document, string folder)
    {
        if (OsuTimeline.BackgroundFilename(document) is not { } name) return "";
        string? origin = document.SourcePath ?? document.AudioPath;
        string directory = origin is null ? folder : Path.GetDirectoryName(origin)!;
        return Path.GetFullPath(Path.Combine(directory, name));
    }

    public IReadOnlyList<LibraryMap> Search(string query, bool projectsOnly = false)
    {
        using var db = Open(); using var command = db.CreateCommand();
        var words = Normalize(query).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        command.CommandText = "SELECT m.data,(SELECT p.project FROM project_sources p WHERE p.source=json_extract(m.data,'$.Directory') ORDER BY p.project LIMIT 1) FROM maps m WHERE (m.root=$r OR m.root IN (SELECT path FROM external_sources))";
        command.Parameters.AddWithValue("$r", songs);
        for (int i = 0; i < words.Length; i++) { command.CommandText += $" AND instr(m.search,$q{i})>0"; command.Parameters.AddWithValue("$q" + i, words[i]); }
        command.CommandText += " ORDER BY json_extract(m.data,'$.Title') COLLATE NOCASE,path";
        var maps = new List<LibraryMap>();
        using (var reader = command.ExecuteReader())
            while (reader.Read())
            {
                var map = JsonSerializer.Deserialize<LibraryMap>(reader.GetString(0))!;
                if (!reader.IsDBNull(1)) map = map with { ProjectPath = reader.GetString(1) };
                if (!projectsOnly || map.ProjectPath is not null) maps.Add(map);
            }
        if (projectsOnly)
        {
            using var projects = db.CreateCommand(); projects.CommandText = "SELECT path,name FROM projects";
            using var reader = projects.ExecuteReader();
            while (reader.Read())
            {
                string path = reader.GetString(0), name = reader.GetString(1);
                if (!maps.Any(m => m.ProjectPath == path) && words.All(w => Normalize(name).Contains(w)))
                    maps.Add(new(path, path, name, "", "", "", "", "", "", "", "", "", path));
            }
        }
        return maps;
    }

    public static LibraryMap? ReadMetadata(string path)
    {
        if (new FileInfo(path).Length > OsuBeatmapReader.MaximumFileBytes) throw new InvalidDataException(L.Get("core.reader.fileLimit"));
        var values = new Dictionary<string, string>(); string section = "", background = "";
        foreach (string line in File.ReadLines(path))
        {
            string s = line.Trim();
            if (s.StartsWith('[')) { section = s.Trim('[', ']'); if (section == "HitObjects") break; continue; }
            if (section is "General" or "Metadata") { var parts = s.Split(':', 2); if (parts.Length == 2) values[parts[0]] = parts[1].Trim(); }
            if (section == "Events" && s.StartsWith("0,")) { var parts = WorkspaceProject.Csv(s); if (parts.Length > 2) background = parts[2]; }
        }
        string Get(string key) => values.GetValueOrDefault(key, "");
        int mode = int.TryParse(Get("Mode"), out int parsedMode) ? parsedMode : 0;
        if (mode is not (0 or 2)) return null;
        string Resolve(string resource) => resource.Length == 0 ? "" : OsuBeatmapReader.ResolveResource(path, resource.Replace('\\', '/'));
        return new(path, Path.GetDirectoryName(path)!, Get("Title"), Get("TitleUnicode"), Get("Artist"), Get("ArtistUnicode"), Get("Creator"), Get("Version"), Get("Tags"), Get("Source"), Resolve(Get("AudioFilename")), Resolve(background), Mode: mode,
            BeatmapId: long.TryParse(Get("BeatmapID"), out var id) ? id : 0, BeatmapSetId: long.TryParse(Get("BeatmapSetID"), out var setId) ? setId : 0);
    }

    public IReadOnlyList<LibraryMap> AssociationCandidates(MapDocument document)
    {
        string Get(string key) => OsuBeatmapReader.Setting(document, "Metadata", key) ?? "";
        long.TryParse(Get("BeatmapID"), out long id);
        long.TryParse(Get("BeatmapSetID"), out long setId);
        var byId = id > 0 ? Query("json_extract(data,'$.BeatmapId')=$id") : [];
        if (byId.Count > 0) return byId;
        var bySet = setId > 0 ? Query("json_extract(data,'$.BeatmapSetId')=$set") : [];
        if (bySet.Count > 0) return bySet;
        if (Get("Artist").Length == 0 || Get("Title").Length == 0) return [];
        return Query("json_extract(data,'$.Artist')=$artist AND json_extract(data,'$.Title')=$title");

        List<LibraryMap> Query(string predicate)
        {
            using var db = Open(); using var command = db.CreateCommand();
            command.CommandText = "SELECT data FROM maps WHERE root=$root AND (" + predicate + ") ORDER BY path";
            command.Parameters.AddWithValue("$root", songs);
            command.Parameters.AddWithValue("$id", id); command.Parameters.AddWithValue("$set", setId);
            command.Parameters.AddWithValue("$artist", Get("Artist")); command.Parameters.AddWithValue("$title", Get("Title"));
            using var reader = command.ExecuteReader(); var result = new List<LibraryMap>();
            while (reader.Read())
            {
                var map = JsonSerializer.Deserialize<LibraryMap>(reader.GetString(0))!;
                if (File.Exists(map.Path)) result.Add(map);
            }
            return result;
        }
    }
}
