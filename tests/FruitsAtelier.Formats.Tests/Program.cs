using FruitsAtelier.Core;
using System.Globalization;
using L = FruitsAtelier.Localization.Strings;
try
{
if (args.Contains("--export-path-check")) { ExportPathTests.Run(); return 0; }
if (args.Contains("--stable-droplets-check")) { StableDropletTests.Run(); Console.WriteLine("PASS stable droplet counts, timing and NM/HR derandomization"); return 0; }
if (args.Contains("--timing-retiming-check")) { TimingRetimingTests.Run(); return 0; }
if (args.Contains("--export-snap-check")) { ExportSnapTests.Run(); Console.WriteLine("PASS export offset preservation and stream grid"); return 0; }
if (args.Contains("--pattern-gallery-check")) { PatternGalleryTests.Run(); return 0; }
if (args.Contains("--slider-import-policy-check")) { SliderImportPolicyTests.Run(); Console.WriteLine("PASS unified slider import policy"); return 0; }
if (args.Contains("--slider-reimport-check")) { SliderReimportTests.Run(); Console.WriteLine("PASS compensated osu reimport and fitted FSlider playback"); return 0; }

if (args.Contains("--collaboration-check")) { CollaborationMappingTests.Run(); return 0; }
if (args.Length == 2 && args[0] == "--collaboration-map-check") { CollaborationMapCheck.Run(args[1]); return 0; }
if (args.Length == 2 && args[0] == "--collaboration-map-sequence-check") { CollaborationMapCheck.Sequence(args[1]); return 0; }
if (args.Contains("--fa-only-check")) { FaOnlyTests.Run(); return 0; }
if (args.Contains("--full-sync-check"))
{
    foreach (var (name, run) in SynchronizationTests.Cases().Where(c => c.Item1.Contains("entire osu version")
        || c.Item1.Contains("sound and combo") || c.Item1.Contains("exported curves keep") || c.Item1.Contains("uploaded IDs")))
    { run(); Console.WriteLine("PASS " + name); }
    VersionHistoryTests.Run(); return 0;
}
if (args.Contains("--break-sync-check"))
{
    foreach (var (name, run) in SynchronizationTests.Cases().Where(c => c.Item1.Contains("break", StringComparison.OrdinalIgnoreCase)))
    { run(); Console.WriteLine("PASS " + name); }
    return 0;
}
if (args.Contains("--semantic-sync-check"))
{
    FaOnlyTests.Run();
    foreach (var (name, run) in SynchronizationTests.Cases()) { run(); Console.WriteLine("PASS " + name); }
    return 0;
}

if (args.Contains("--reference-discovery-check"))
{
    foreach (var (name, run) in SynchronizationTests.Cases().Where(c => new[] { "discovery", "missing", "relocat", "candidate", "rename", "unavailable", "duplicate" }
        .Any(keyword => c.Item1.Contains(keyword, StringComparison.OrdinalIgnoreCase))))
    { run(); Console.WriteLine("PASS " + name); }
    return 0;
}

if (args.Contains("--sv-timing-sync-check"))
{
    foreach (var (name, run) in SynchronizationTests.Cases().Where(c => c.Item1.Contains("timing", StringComparison.OrdinalIgnoreCase)
        || c.Item1.Contains("SV", StringComparison.Ordinal))) { run(); Console.WriteLine("PASS " + name); }
    return 0;
}

if (args.Contains("--independent-sv-check")) { IndependentSliderSvTests.Run(); Console.WriteLine("PASS Independent Legacy SV, overlap and editing"); return 0; }

if (args.Contains("--large-imported-path-check")) { LargeImportedPathTests.Run(); Console.WriteLine("PASS large imported paths and compact projects"); return 0; }
if (args.Length == 2 && args[0] == "--import-set-roundtrip")
{
    var project = BeatmapProject.FromDocuments(Directory.EnumerateFiles(args[1], "*.osu").Order().Select(OsuBeatmapReader.ReadFile));
    string text = ProjectSerializer.Serialize(project);
    var restored = ProjectSerializer.ReadProject(text);
    Check(project.Difficulties.Count == restored.Difficulties.Count && project.Difficulties.Zip(restored.Difficulties).All(p => p.First.Document.ContentEquals(p.Second.Document)), "Beatmap set project round trip changed content");
    Console.WriteLine($"PASS {project.Difficulties.Count} difficulties, {System.Text.Encoding.UTF8.GetByteCount(text)} project bytes");
    return 0;
}

if (args.Contains("--xnor-timing-check")) { XnorTimingTests.Run(); Console.WriteLine("PASS Legacy red timing, sub-millisecond slider lifetime and source preservation"); return 0; }
if (args.Contains("--benchmark-sv-edits")) return WriteCacheTests.BenchmarkMultiplierEdits();
if (args.Contains("--osu-model-check")) { OsuCanvasModelTests.Run(); Console.WriteLine("PASS osu canvas model and slider conversions"); return 0; }
if (args.Contains("--legacy-v7-check")) { LegacyV7Tests.Run(); Console.WriteLine("PASS v7 tick rules, persistence, editing and export"); return 0; }
if (args.Contains("--generated-slider-path-check")) { GeneratedSliderPathTests.Run(); Console.WriteLine("PASS Generated slider paths"); return 0; }

if (args.Length == 2 && args[0] == "--import-roundtrip")
{
    var imported = OsuBeatmapReader.ReadFile(args[1]);
    var restored = ProjectSerializer.Read(ProjectSerializer.Serialize(imported));
    Check(imported.ContentEquals(restored), "Project round trip changed imported content");
    var exported = OsuBeatmapWriter.Serialize(restored);
    Preserved(imported, exported.ReadBack);
    Check(exported.ObjectSequenceMatches && exported.MaxConvertedXError == 0 && exported.MaxConvertedTimeErrorMs == 0, "Import/export changed Catch objects");
    Console.WriteLine($"PASS {Path.GetFileName(args[1])}: {imported.Fruits.Count} fruits, {imported.ImportedSliders.Count} sliders, {imported.BananaShowers.Count} showers; project and v{(imported.LegacySliderTicks ? 7 : 14)} export preserve content");
    return 0;
}

if (args.Contains("--banana-pattern-check")) { BananaPatternTests.Run(); Console.WriteLine("PASS Banana patterns"); return 0; }

var tests = new (string Name, Action Run)[]
{
    ("Stable droplet timing and Overdose derandomization survive export, modes, cache and history", StableDropletTests.Run),
    ("Retimed Legacy sliders preserve project and export data", TimingRetimingTests.Run),
    ("Circle and spinner offsets are preserved and stream grids agree with internal playback", ExportSnapTests.Run),
    ("Pattern snapshots and FPT packages preserve independent authoring data", PatternGalleryTests.Run),
    ("Slider import modes and compensated baselines remain stable through conversion", SliderImportPolicyTests.Run),
    ("Reimported compensated sliders recover straight playback", SliderReimportTests.Run),
    ("Independent Legacy SV preserves per-object timing, postprocessing and overlap constraints", IndependentSliderSvTests.Run),
    ("Large imported paths preserve compact project data and capacity limits", LargeImportedPathTests.Run),
    ("Legacy red timing preserves positive beat lengths, slider lifetime and raw source values", XnorTimingTests.Run),
    ("Generated sliders start upwards and export Bezier red anchors with equivalent NM/HR playback", GeneratedSliderPathTests.Run),
    ("Current base SV governs slider editing, cached conversion, export and reload", UnifiedSliderMultiplierTests.Run),
    ("Version history preserves saved, unsaved and deleted authoring by project identity", VersionHistoryTests.Run),

    ("Banana patterns preserve grouped editing, project data and exported NM/HR RNG", BananaPatternTests.Run),
    ("Fractional banana endpoints preserve exported counts and downstream tiny compensation", BananaQuantizationTests.Run),
    ("Fractional FSlider heads preserve exported tiny counts, NM/HR RNG, editing and undo", FractionalSliderQuantizationTests.Run),
    ("Export keeps timing data below its header and a blank before Colours", TimingSectionSpacing),
    ("Export uses stable metadata order, setting spacing and section separation", MetadataLayout),
    ("Background and video events follow their section comment", MediaEventLayout),
    ("All standard sections and fields normalize without changing values or gameplay", StandardExportLayout),
    ("Cached export matches full serialization across edits, order, RNG, timing and streams", WriteCacheTests.MatchesUncached),
    ("Equal-time/order fruits, streams and random parents retain converter order through export and undo", WriteCacheTests.StableParentOrder),
    ("Sliders beside fractional imported fruits preserve SV export, identities, project persistence and undo", WriteCacheTests.FractionalFruitBesideSlider),
    ("v8 through v14 and compatible v128 imports preserve gameplay, optional fields and v14 export", CompatibleVersions),
    ("v8 through v14 preserve inherited SV tick spacing and legacy coordinates", LegacyVersionTiming),
    ("v7 preserves legacy ticks, RNG, project rules and generated slider exports", LegacyV7Tests.Run),
    ("v128 rejects fractional coordinates and unsupported slider syntax", LazerExtensions),
    ("Workspace difficulty FA-only policy controls synchronization, generation and external file removal", FaOnlyTests.Run),
    ("Workspace isolation, recovery, indexing and explicit export", WorkspaceTests.Run),
    ("Multi-difficulty projects preserve content, history and compatibility", MultiProjectTests.Run),
    ("Collaboration references preserve range ownership, timing and hitsounds", CollaborationMappingTests.Run),
    ("Pre-rename schema 1 projects preserve user names and editable curves", RenameCompatibilityTests.Run),
    ("Reader preserves original timing order, duplicates, samples and unknown sections", ReadOriginal),
    ("Unedited export retains all object and timing text", OriginalRoundTrip),
    ("Edited fruit preserves flags, geometry Y and sample suffix", EditFruit),
    ("Legacy fractional coordinates truncate but original spelling survives", LegacyCoordinates),
    ("Sixth beat time quantization is reported without mutating source", SixthBeat),
    ("Stable integer snaps truncate fruits and preserve exact grid boundaries", StableTimeSnaps),
    ("Stable slider heads and SV share a snap while repeat edges retain duration", SliderTimingTests.StableSnappedHeadsAndEdges),
    ("Collapsing fractional times preserves current parent order rather than stale source order", QuantizedOrder),
    ("Generated Bezier exports as slider and reports actual reconversion", () => EachLanguage(CurveExport)),
    ("Authored repeats retain span count and every repeat fruit and tick after export", AuthoredRepeats),
    ("Mixed segment kinds and repeat counts survive project files and old defaults", MixedProject),
    ("Converted Legacy repeat retains identity, object count and samples as a FSlider", PromotedRepeat),
    ("Changing promoted repeat count resizes edge samples without losing head or tail", () => EachLanguage(ChangedRepeatEdges)),
    ("Temporary SV restores following imported slider speed", RestoreSv),
    ("Base SV overrides avoid unused leading greens and preserve pre-timing sliders", SliderTimingTests.BaseSvDoesNotAddLeadingInheritedPoint),
    ("Independent duration formula restores SV at the following head", SliderTimingTests.RestorationUsesFollowingHead),
    ("An isolated edited slider does not restore unused original SV", SliderTimingTests.IsolatedEditedSliderDoesNotRestoreUnusedSv),
    ("Storyboard sample export truncates fractional times and preserves source text", SliderTimingTests.StoryboardSampleTimes),
    ("Same-time SV replaces greens while preserving red timing and effective samples", SliderTimingTests.SameTimeOverrideReplacesGreensAndPreservesRed),
    ("Natural red and green boundary is not overwritten by an SV restore", SliderTimingTests.NaturalBoundaryIsNotOverwrittenByRestore),
    ("Adjacent generated heads use one SV each and independent durations", SliderTimingTests.AdjacentGeneratedHeadsHaveOneSvEach),
    ("Shared generated SV restores only for the following imported slider", SliderTimingTests.SharedGeneratedSvRestoresOnlyForFollowingImportedSlider),
    ("A following generated head reestablishes original SV without an unused restore", SliderTimingTests.FollowingGeneratedHeadReestablishesOriginalSv),
    ("FSliders above stable's SV=10 limit are not exported", SliderTimingTests.HighSvExportIsRejected),
    ("Following BPM boundaries and adjacent imported heads preserve durations", SliderTimingTests.FollowingTimingBoundaryPreservesHead),
    ("Following SV boundaries retain timing and sample metadata", SliderTimingTests.CloseSvBoundaryPreservesTimingAndSamples),
    ("Adjacent generated heads retain independent SV", SliderTimingTests.AdjacentHeadsRetainIndependentSv),
    ("Natural SV boundaries preserve preceding slider timing", SliderTimingTests.CloseSvBoundaryRespectsNaturalRestoration),
    ("Compatible and independent adjacent timing exports", SliderTimingTests.CompatibleCloseTiming),
    ("Fractional head restores original NaN state at the following imported head", SliderTimingTests.NaNAndFractionalHeadRestoreOriginalState),
    ("User project export durations pass an independent raw-field calculation", SliderTimingTests.UserProjectExportHasIndependentCorrectDurations),
    ("NaN inherited metadata does not cause a spurious same-time Catch SV conflict", InheritedNaN),
    ("Conflicting same-time imported slider blocks export", ConflictingSv),
    ("Quantized curve head cannot cross a BPM boundary", QuantizedBoundary),
    ("Imported sliders require promotion while banana times preserve metadata", ReadOnlyObjects),
    ("Project JSON retains curves, IDs, paths, original sections and NaN timing", ProjectRoundTrip),
    ("Project resources are relative on disk and resolve on reload", ProjectResourcePaths),
    ("Project rejects missing or unknown schema, duplicate IDs and invalid numbers", InvalidProjects),
    ("Reader rejects unsupported modes, formats and unknown objects", InvalidBeatmaps),
    ("Saving refuses original osu and failed serialization leaves target untouched", SafeWrites),
    ("Beatmap audio paths stay local and changed audio exports its new name", AudioReferences),
    ("Supplied real maps preserve original objects and timing on export", RealMaps),
    ("Real B/P/L and repeat sliders remain exportable after per-segment editing", RealEditableWrites)
};

static void TimingSectionSpacing()
{
    const string timing = "0,500,4,1,0,100,1,0";
    var document = OsuBeatmapReader.Read("osu file format v14\n[General]\nMode:2\n[TimingPoints]\n\n" + timing
        + "\n\n\n[Colours]\nCombo1 : 0,128,255\n\n[HitObjects]\n123,192,1000,1,0,0:0:0:0:\n\n");
    var before = document.DeepClone();
    string text = OsuBeatmapWriter.Serialize(document).Text;
    Check(text.Contains("[TimingPoints]\r\n" + timing + "\r\n\r\n[Colours]"), "Timing section spacing is misplaced");
    Check(text == OsuBeatmapWriter.Serialize(OsuBeatmapReader.Read(text)).Text, "Repeated exports accumulate blank lines");
    Check(document.ContentEquals(before), "Export changed source content");
    document.OriginalSections.Insert(document.OriginalSections.FindIndex(section => section.Name == "Colours"),
        new OsuSection { Name = "Extra", Lines = { "Value:1", "", " ", "" } });
    string withExtra = OsuBeatmapWriter.Serialize(document).Text;
    Check(withExtra.Contains("Value:1\r\n\r\n[") && withExtra.Contains("\r\n\r\n[Colours]"),
        "Sections must have exactly one separating blank regardless of preserved source spacing");
}
static void MetadataLayout()
{
    const string ordered = "Title:18sai\r\nTitleUnicode:18歳\r\nArtist:Goose house\r\nArtistUnicode:Goose house\r\nCreator:mingmichael\r\nVersion:Rain (FruitsAtelier)\r\nSource:\r\nTags:tag\r\nBeatmapID:0\r\nBeatmapSetID:242856\r\n";
    var document = OsuBeatmapReader.Read("osu file format v14\n\n\n[General]\n\nMode:2\n\n[Editor]\nDistanceSpacing:0.6\n[Metadata]\n"
        + string.Join('\n', ordered.Replace(":", " : ").Split("\r\n").Reverse())
        + "\nExtraField : keep:this\n// retained metadata comment\n[Difficulty]\nHPDrainRate : 7\n[TimingPoints]\n0,500,4,1,0,100,1,0\n[Colours]\nCombo1:0,128,255\n[HitObjects]\n");
    var before = document.DeepClone();
    string text = OsuBeatmapWriter.Serialize(document).Text;
    Check(text.StartsWith("osu file format v14\r\n\r\n[General]\r\nMode: 2\r\n\r\n[Editor]\r\nDistanceSpacing: 0.6\r\n\r\n[Metadata]"),
        "Header, sections and editor settings must use stable spacing");
    Check(text.Contains("[Metadata]\r\n" + ordered + "ExtraField:keep:this\r\n// retained metadata comment\r\n\r\n[Difficulty]\r\nHPDrainRate:7"),
        "Metadata order, retained fields or section spacing differs from stable layout");
    Check(text.Contains("\r\n\r\n[Colours]\r\nCombo1 : 0,128,255\r\n\r\n[HitObjects]"), "Colour setting or section spacing differs from stable layout");
    Check(OsuBeatmapWriter.Serialize(OsuBeatmapReader.Read(text)).Text == text, "Metadata layout changes on repeated export");
    Check(document.ContentEquals(before), "Export formatting changed authored content");
}
static void MediaEventLayout()
{
    const string header = "//Background and Video events";
    const string background = "0,0,\"BG.jpg\",0,0";
    const string video = "Video,-30,\"clip.mp4\",10,20";
    string[] remaining = ["//Break Periods", "2,3000,4000", "//Storyboard Layer 0 (Background)",
        "Sprite,Background,Centre,\"sprite.png\",320,240", " F,0,0,500,0,1"];
    var fresh = new MapDocument();
    new BeatmapMedia("BG.jpg", "clip.mp4", -30).Apply(fresh);
    Check(fresh.OriginalSections.Single(s => s.Name == "Events").Lines.SequenceEqual([header, background, "Video,-30,\"clip.mp4\""]),
        "New media section is out of order");
    var map = new MapDocument();
    var events = new OsuSection { Name = "Events", Lines = { header } };
    map.OriginalSections.Add(events);
    events.Lines.AddRange(remaining);
    new BeatmapMedia("BG.jpg", null, 0).Apply(map);
    Check(events.Lines.SequenceEqual([header, background, .. remaining]), "Background insertion crossed the media comment");
    events.Lines.Insert(2, video);
    OsuTimeline.SetBackgroundFilename(map, "other.jpg");
    Check(events.Lines.SequenceEqual([header, "0,0,\"other.jpg\",0,0", video, .. remaining]), "Background replacement moved the video");
    new BeatmapMedia("BG.jpg", "clip.mp4", -30).Apply(map);
    (BeatmapMedia.Read(map) with { OffsetMs = 15 }).Apply(map);
    Check(events.Lines.SequenceEqual([header, background, "Video,15,\"clip.mp4\",10,20", .. remaining]), "Video offset edit changed media order or coordinates");

    events.Lines.Clear();
    events.Lines.AddRange([background, header, .. remaining]);
    var output = OsuBeatmapWriter.Serialize(map);
    string[] expected = ["[Events]", header, background, .. remaining];
    Check(output.Text.Contains(string.Join("\r\n", expected)), "Export left the background above its comment");
    Check(events.Lines[0] == background, "Export rewrote the source events");
    Equal(output.Text, OsuBeatmapWriter.Serialize(output.ReadBack).Text);
}
static void StandardExportLayout()
{
    const string source = """
osu file format v14
[General]
AudioFilename: sub/song.mp3
AudioLeadIn: 0
AudioHash: retained
PreviewTime: -1
Countdown: 0
SampleSet: Soft
StackLeniency: 0.6
Mode: 2
LetterboxInBreaks: 1
StoryFireInFront: 1
UseSkinSprites: 0
AlwaysShowPlayfield: 0
OverlayPosition: NoChange
SkinPreference: Default
EpilepsyWarning: 0
CountdownOffset: 0
SpecialStyle: 0
WidescreenStoryboard: 1
SamplesMatchPlaybackRate: 1
[Editor]
Bookmarks: 100,200
DistanceSpacing: 0.6
BeatDivisor: 4
GridSize: 8
TimelineZoom: 1
[Metadata]
Title:Layout
Version:Catch
[Difficulty]
HPDrainRate:5
CircleSize:5
OverallDifficulty:7.5
ApproachRate:7.5
SliderMultiplier:1.4
SliderTickRate:2
[Events]
0,0,"cover.jpg",0,0
Video,-3300,"video.avi"
2,3000,4000
Sprite,Foreground,Centre,"sprite.png",320,240
 F,0,1000,2000,0,1
[TimingPoints]
0,500,4,2,1,70,1,0
1000,-50,4,2,2,65,0,1
1000,-80,4,1,3,55,0,1
[Colours]
Combo1 : 0,128,255
Combo2 : 255,0,128
Combo10 : 128,255,0
SliderTrackOverride : 100,100,100
SliderBorder : 255,255,255
[HitObjects]
123,176,250,21,8,2:3:4:80:custom.wav
100,192,1800,6,2,L|250:192,2,150,2|4|8,2:3|3:2|1:0,2:3:4:65:edge.wav
256,192,4500,12,0,4800,1:2:3:60:spinner.wav
""";
    var document = OsuBeatmapReader.Read(source);
    var reference = OsuBeatmapWriter.Serialize(document);
    foreach (var section in document.OriginalSections.Where(s => s.Name is "General" or "Editor" or "Metadata" or "Difficulty" or "Colours"))
        Check(section.Lines.Where(l => !string.IsNullOrWhiteSpace(l)).SequenceEqual(
            reference.ReadBack.OriginalSections.Single(s => s.Name == section.Name).Lines.Where(l => !string.IsNullOrWhiteSpace(l))),
            $"Canonical {section.Name} field order or values changed");
    document.OriginalSections.Reverse();
    foreach (var section in document.OriginalSections.Where(s => s.Name is "General" or "Editor" or "Difficulty" or "Colours"))
    {
        var lines = section.Lines.Reverse().ToArray();
        section.Lines.Clear(); section.Lines.AddRange(lines);
    }
    var head = document.TimingPoints[0];
    document.TimingPoints.RemoveAt(0); document.TimingPoints.Add(head);
    var before = document.DeepClone();
    var actual = OsuBeatmapWriter.Serialize(document);
    Check(actual.Text == reference.Text, "Scrambled sections, settings or timing changed canonical export");
    Preserved(reference.ReadBack, actual.ReadBack);
    Check(actual.ObjectSequenceMatches && actual.PlayableObjects.SequenceEqual(reference.PlayableObjects)
        && actual.PlayableHardRockObjects.SequenceEqual(reference.PlayableHardRockObjects), "Layout changed NM/HR objects");
    Check(document.ContentEquals(before), "Layout changed the source document");
    Check(actual.Text == OsuBeatmapWriter.Serialize(OsuBeatmapReader.Read(actual.Text)).Text, "Canonical layout is not stable on repeated export");
    var general = actual.ReadBack.OriginalSections.Single(s => s.Name == "General");
    general.Lines.Insert(0, "Countdown: 1");
    var duplicate = OsuBeatmapWriter.Serialize(actual.ReadBack).ReadBack;
    Equal("0", OsuBeatmapReader.Setting(duplicate, "General", "Countdown"));
    Check(duplicate.OriginalSections.Single(s => s.Name == "General").Lines.Contains("Countdown: 1"), "Duplicate setting was discarded");
    var defaults = OsuBeatmapWriter.Serialize(new MapDocument()).ReadBack;
    Equal("2", OsuBeatmapReader.Setting(defaults, "General", "Mode"));
    Near(1.92, defaults.SliderMultiplier); Near(1, defaults.SliderTickRate);
    Check(defaults.OriginalSections.Where(s => s.Name.Length > 0).Select(s => s.Name)
        .SequenceEqual(new[] { "General", "Editor", "Metadata", "Difficulty", "TimingPoints", "HitObjects" }), "New map sections are out of order");
}

int failed = 0, skipped = 0;
tests = tests.Concat(SynchronizationTests.Cases()).Append(("Export path compatibility", (Action)ExportPathTests.Run)).ToArray();
if (args.Contains("--slider-timing-check"))
    tests = tests.Where(t => t.Run.Method.DeclaringType == typeof(SliderTimingTests)
        || t.Run.Method.DeclaringType == typeof(IndependentSliderSvTests)).ToArray();
foreach (var (name, run) in tests)
{
    if (args.Contains("--skip-external-fixtures") && (run == (Action)RealMaps || run == (Action)RealEditableWrites))
    {
        skipped++; Console.WriteLine("SKIP " + name + " (external beatmap fixtures explicitly excluded)"); continue;
    }
    try { run(); Console.WriteLine("PASS " + name); }
    catch (Exception error) { failed++; Console.WriteLine("FAIL " + name + ": " + error); }
}
Console.WriteLine($"{tests.Length - failed - skipped}/{tests.Length - skipped} format tests passed; {skipped} external-fixture tests skipped.");
return failed == 0 ? 0 : 1;

static void EachLanguage(Action test)
{
    string previous = L.Language;
    try
    {
        foreach (string language in L.AvailableLanguages)
        {
            L.SetLanguage(language);
            try { test(); }
            catch (Exception error) { throw new Exception($"{language}: {error.Message}", error); }
        }
    }
    finally { L.SetLanguage(previous); }
}

static string Fixture() => """
osu file format v14

[General]
AudioFilename: song.mp3
Mode: 2
SampleSet: Soft

[Metadata]
Title:Fixture
TitleUnicode:测试曲
Artist:Test
Version:Catch

[Difficulty]
CircleSize:5
ApproachRate:8
OverallDifficulty:7
SliderMultiplier:1.4
SliderTickRate:1

[Events]
0,0,"cover.jpg",0,0
Video,0,"unloaded.mp4"
// Original event comment

[TimingPoints]
-100,500,4,2,1,70,1,0
1000,-50,4,2,2,65,0,1
1000,400,3,1,1,80,1,1
1000,-80,3,1,3,55,0,1
5000,600,4,1,1,75,1,0

[PrivateData]
custom:value
keep,this,line

[HitObjects]
123,176,250,21,8,2:3:4:80:custom.wav
100,192,1800,6,2,B|150:100|150:100|250:192,2,280,2|4|8,2:3|3:2|1:0,2:3:4:65:edge.wav
256,192,4500,12,0,4800,1:2:3:60:spinner.wav
400,120,6000,1,4,1:2:3:50:tail.wav
""";

static string ConvertibleRepeatFixture() => Fixture().Replace(",2,280,2|4|8,", ",2,1,2|4|8,", StringComparison.Ordinal);

static void ReadOriginal()
{
    var d = OsuBeatmapReader.Read(Fixture());
    Equal("测试曲", d.Name); Check(!d.IsDemo, "Imported map must not be demo");
    Equal(5, d.TimingPoints.Count); Equal(-100d, d.TimingPoints[0].TimeMs);
    Equal(400d, TimingMap.At(d, 1000).BeatLengthMs); Near(1.25, TimingMap.At(d, 1000).SliderVelocityMultiplier);
    Equal(2, d.Fruits.Count); Equal(1, d.ImportedSliders.Count); Equal(1, d.BananaShowers.Count);
    Equal(2, d.ImportedSliders[0].SpanCount); Equal(4, d.ImportedSliders[0].ControlPoints.Count);
    Equal(d.ImportedSliders[0].ControlPoints[1], d.ImportedSliders[0].ControlPoints[2]);
    Check(d.OriginalSections.Any(s => s.Name == "PrivateData" && s.Lines.Contains("keep,this,line")), "Unknown section missing");
}

static void OriginalRoundTrip()
{
    var d = OsuBeatmapReader.Read(Fixture());
    var r = OsuBeatmapWriter.Serialize(d);
    Preserved(d, r.ReadBack);
    Check(r.Text.Contains("Video,0,\"unloaded.mp4\""), "Video reference dropped");
    Check(r.Text.Contains("[PrivateData]\r\ncustom:value\r\nkeep,this,line"), "Unknown section altered");
    Check(r.ObjectSequenceMatches, "Unedited sequence changed"); Near(0, r.MaxConvertedXError); Near(0, r.MaxConvertedTimeErrorMs);
}

static void CompatibleVersions()
{
    foreach (int version in new[] { 8, 9, 10, 11, 12, 13, 14, 128 })
    foreach (bool optional in new[] { false, true })
    {
        string text = Fixture();
        if (optional) text = text.Replace("ApproachRate:8", "")
            .Replace(",2|4|8,2:3|3:2|1:0,2:3:4:65:edge.wav", "")
            .Replace(",1:2:3:60:spinner.wav", "");
        var reference = CatchStreamConverter.Convert(OsuBeatmapReader.Read(text));
        var document = OsuBeatmapReader.Read("\uFEFF\n" + text.Replace("format v14", $"format v{version}"));
        Near(optional ? 7 : 8, document.ApproachRate);
        var converted = CatchStreamConverter.Convert(document);
        Check(reference.Success && converted.Success, "Old-format conversion failed");
        Check(reference.Objects.Select(o => (o.Kind, o.TimeMs, o.X)).SequenceEqual(converted.Objects.Select(o => (o.Kind, o.TimeMs, o.X))), "Version changed gameplay");
        var restored = ProjectSerializer.Read(ProjectSerializer.Serialize(document));
        Check(document.ContentEquals(restored), "Old-format project round trip changed content");
        var result = OsuBeatmapWriter.Serialize(restored);
        Check(result.Text.StartsWith("osu file format v14\r\n"), "Output must use v14");
        Preserved(document, result.ReadBack);
        Check(result.ObjectSequenceMatches, "Old-format export changed object sequence");
        Near(0, result.MaxConvertedXError); Near(0, result.MaxConvertedTimeErrorMs);
    }
}

static void LegacyVersionTiming()
{
    foreach (int version in Enumerable.Range(8, 7))
    {
        string text = $"osu file format v{version}\n[General]\nMode:2\n[Difficulty]\nOverallDifficulty:7\nSliderMultiplier:1.4\nSliderTickRate:2\n"
            + "[TimingPoints]\n0,500\n0,-50,4,1,0,100,0,0\n[HitObjects]\n100.9,192.9,1000,2,0,L|380.9:192.9,2,280\n";
        var document = OsuBeatmapReader.Read(text);
        Near(7, document.ApproachRate);
        var slider = document.ImportedSliders.Single();
        Near(100, slider.X); Near(192, slider.Y);
        Near(380, slider.ControlPoints[1].X); Near(192, slider.ControlPoints[1].GeometryY);
        var converted = CatchStreamConverter.Convert(document);
        Check(converted.Success, "Legacy slider conversion failed");
        Check(converted.Objects.Where(o => o.Kind == CatchObjectKind.Fruit).Select(o => (o.TimeMs, o.X))
            .SequenceEqual(new[] { (1000d, 100d), (1500d, 380d), (2000d, 100d) }), "Legacy slider timing or repeats changed");
        Check(converted.Objects.Where(o => o.Kind == CatchObjectKind.Droplet).Select(o => (o.TimeMs, o.X))
            .SequenceEqual(new[] { (1250d, 240d), (1750d, 240d) }), "v8+ ticks must include inherited SV in their spacing");
        var restored = ProjectSerializer.Read(ProjectSerializer.Serialize(document));
        var result = OsuBeatmapWriter.Serialize(restored);
        Preserved(document, result.ReadBack);
        var reference = OsuBeatmapWriter.Serialize(OsuBeatmapReader.Read(text.Replace($"format v{version}\n", "format v14\n")));
        Check(result.ObjectSequenceMatches
            && result.PlayableObjects.Select(o => o with { SourceId = Guid.Empty }).SequenceEqual(reference.PlayableObjects.Select(o => o with { SourceId = Guid.Empty }))
            && result.PlayableHardRockObjects.Select(o => o with { SourceId = Guid.Empty }).SequenceEqual(reference.PlayableHardRockObjects.Select(o => o with { SourceId = Guid.Empty })),
            "Legacy version changed NM/HR playback");
    }
}

static void LazerExtensions()
{
    string text = Fixture().Replace("format v14", "format v128");
    foreach (string coordinates in new[] { "123.5,176", "123,176.5" })
        EachLanguage(() =>
        {
            try { OsuBeatmapReader.Read(text.Replace("123,176", coordinates)); }
            catch (InvalidDataException error)
            {
                Check(error.Message.Contains(L.Get("core.reader.lazerCoordinates")), "Missing fractional-coordinate diagnostic");
                return;
            }
            throw new Exception("Fractional lazer coordinates were truncated");
        });
    string slider = "osu file format v128\n[General]\nMode:2\n[TimingPoints]\n0,500\n[HitObjects]\n";
    foreach (string line in new[]
    {
        "100.5,192,1000,2,0,L|200:192,1,100",
        "100,192.5,1000,2,0,L|200:192,1,100",
        "100,192,1000,2,0,L|200.5:192,1,100",
        "100,192,1000,2,0,L|200:192.5,1,100",
        "100,192,1000,2,0,B2|150:160|200:192,1,100",
        "100,192,1000,2,0,B|150:160|L|200:192,1,100"
    }) Throws(() => OsuBeatmapReader.Read(slider + line), "unsupported lazer path");
}

static void EditFruit()
{
    var d = OsuBeatmapReader.Read(Fixture());
    d.Fruits[0].X = 222.5; d.Fruits[0].TimeMs = 333.5;
    var r = OsuBeatmapWriter.Serialize(d);
    Check(r.Text.Contains("223,176,333,21,8,2:3:4:80:custom.wav"), "Fruit sample or flags changed");
    Equal(222.5, d.Fruits[0].X); Equal(333.5, d.Fruits[0].TimeMs);
    Near(0.5, r.MaxTimeQuantizationMs); Near(0.5, r.MaxCoordinateQuantization);
}

static void LegacyCoordinates()
{
    string text = Fixture().Replace("123,176,250", "123.9,176.8,250").Replace("150:100", "150.9:100.9");
    var d = OsuBeatmapReader.Read(text);
    Equal(123d, d.Fruits[0].X); Equal(new SliderPathPoint(150, 100), d.ImportedSliders[0].ControlPoints[1]);
    var r = OsuBeatmapWriter.Serialize(d);
    Check(r.Text.Contains("123.9,176.8,250"), "Original fractional head was rewritten");
    Check(r.Text.Contains("150.9:100.9"), "Original fractional path was rewritten");
}

static void SixthBeat()
{
    var d = new MapDocument();
    double time = BeatGrid.Snap(83, 0, 500, 6);
    d.Fruits.Add(new Fruit { TimeMs = time, X = 127.5 });
    var r = OsuBeatmapWriter.Serialize(d);
    Equal(83d, r.ReadBack.Fruits.Single().TimeMs); Equal(128d, r.ReadBack.Fruits.Single().X);
    Near(1d / 3, r.MaxTimeQuantizationMs, 1e-10); Equal(time, d.Fruits.Single().TimeMs);
}

static void StableTimeSnaps()
{
    var document = new MapDocument { TimingOffsetMs = 2512, BeatLengthMs = 413.793103448276 };
    document.TimingPoints.Add(new TimingPoint { TimeMs = 2512, BeatLengthMs = document.BeatLengthMs });
    foreach (var (time, expected) in new[] { (24857d, 24856d), (25133d, 25132d), (25684d, 25684d) })
    {
        document.Fruits.Clear();
        document.Fruits.Add(new Fruit { TimeMs = TimingMap.Snap(document, time, 12), X = 127.5 });
        var before = document.DeepClone();
        var output = OsuBeatmapWriter.Serialize(document);
        Equal(expected, output.ReadBack.Fruits.Single().TimeMs);
        Equal(128d, output.ReadBack.Fruits.Single().X);
        Check(document.ContentEquals(before), "Time quantization mutated the source");
    }
    Equal(-10d, OsuBeatmapWriter.QuantizeTime(-10.8));
    Equal(10d, OsuBeatmapWriter.QuantizeTime(10.8));
    var exact = new MapDocument { TimingOffsetMs = 8900, BeatLengthMs = 300 };
    Equal(47675d, TimingMap.Snap(exact, 47675.000000004, 12));
    Equal(47675d, BeatGrid.Snap(47675.000000004, 8900, 300, 12));
    Check(TimingMap.Grid(exact, 47674, 47676, 12).Single().TimeMs == 47675,
        "Grid and snap must compute the same exact whole-ms point");
    var seventh = new MapDocument { BeatLengthMs = 150 };
    Equal(450d, TimingMap.Snap(seventh, 450.000000004, 7));
    Equal(450d, BeatGrid.Snap(450.000000004, 0, 150, 7));
    Equal(450d, TimingMap.Grid(seventh, 449, 451, 7).Single().TimeMs);
    seventh.Fruits.Add(new Fruit { TimeMs = TimingMap.Snap(seventh, 450.000000004, 7), X = 256 });
    Equal(450d, OsuBeatmapWriter.Serialize(seventh).ReadBack.Fruits.Single().TimeMs);
}

static void CurveExport()
{
    var d = new MapDocument();
    AddCurve(d, 1000, 3000);
    var before = d.DeepClone();
    var r = OsuBeatmapWriter.Serialize(d);
    Check(d.ContentEquals(before), "Export mutated authoring model");
    Equal(1, r.ReadBack.ImportedSliders.Count); Equal(0, r.ReadBack.Tracks.Count);
    Equal('B', r.ReadBack.ImportedSliders[0].PathType); Equal(1, r.ReadBack.ImportedSliders[0].SpanCount);
    Check(r.MaxCoordinateQuantization <= 0.5, "Unexpected integer error");
    Check(r.ObjectSequenceMatches, "Reconversion changed object sequence");
    Check(r.Diagnostics.Contains(L.Get("core.writer.rounding", r.MaxTimeQuantizationMs.ToString("R", CultureInfo.InvariantCulture), r.MaxCoordinateQuantization.ToString("R", CultureInfo.InvariantCulture))), "No quantization report");
    Check(r.Diagnostics.Contains(L.Get("core.writer.readBackError", r.MaxConvertedTimeErrorMs.ToString("R", CultureInfo.InvariantCulture), r.MaxConvertedXError.ToString("R", CultureInfo.InvariantCulture))), "No reconversion report");
}

static void QuantizedOrder()
{
    var d = new MapDocument();
    d.Fruits.Add(new Fruit { TimeMs = 774.1428571428571, X = 370, SourceOrder = 0 });
    d.Fruits.Add(new Fruit { TimeMs = 774, X = 378, SourceOrder = 1 });
    var r = OsuBeatmapWriter.Serialize(d);
    Check(r.ObjectSequenceMatches, "Time quantization reordered parent identity");
    Equal(378d, r.ReadBack.Fruits[0].X); Equal(370d, r.ReadBack.Fruits[1].X);
    Near(0, r.MaxConvertedXError); Near(0.1428571428571, r.MaxConvertedTimeErrorMs);
}

static void AuthoredRepeats()
{
    var d = new MapDocument();
    AddCurve(d, 1000, 2000, 256, 256);
    d.Tracks[0].SpanCount = 3;
    var before = d.DeepClone();
    var result = OsuBeatmapWriter.Serialize(d, false);
    Check(d.ContentEquals(before), "Repeat export changed authoring data");
    var slider = result.ReadBack.ImportedSliders.Single();
    Equal(3, slider.SpanCount); Near(3000, ImportedSliderConverter.DurationMs(result.ReadBack, slider));
    Check(result.ObjectSequenceMatches, "Repeated event identities were lost");
    var converted = CatchStreamConverter.Convert(result.ReadBack, false);
    var fruit = converted.Objects.Where(o => o.Kind == CatchObjectKind.Fruit).ToArray();
    Equal(4, fruit.Length);
    for (int i = 0; i < fruit.Length; i++) Near(1000 + i * 1000, fruit[i].TimeMs);
    Equal(3, converted.Objects.Count(o => o.Kind == CatchObjectKind.Droplet));
    Check(converted.Objects.Any(o => o.Kind == CatchObjectKind.TinyDroplet), "Repeated stream lost tiny droplets");
    Near(0, result.MaxConvertedXError); Near(0, result.MaxConvertedTimeErrorMs);
    string[] fields = slider.OriginalLine!.Split(',');
    Equal(4, fields[8].Split('|').Length); Equal(4, fields[9].Split('|').Length);
}

static void MixedProject()
{
    var d = new MapDocument();
    var track = new CurveTrack { Kind = CurveKind.Bezier, SpanCount = 4 };
    track.Nodes.Add(new Anchor { TimeMs = 1000, X = 100, OutgoingKind = CurveKind.Linear, HandleOut = new(200, 100) });
    track.Nodes.Add(new Anchor { TimeMs = 2000, X = 300, OutgoingKind = CurveKind.Bezier, HandleIn = new(-200, -100), HandleOut = new(200, -120) });
    track.Nodes.Add(new Anchor { TimeMs = 3000, X = 200, HandleIn = new(-200, 100) });
    d.Tracks.Add(track);
    InTemp(folder =>
    {
        string path = Path.Combine(folder, "mixed.catchproj");
        ProjectSerializer.WriteFile(d, path);
        var restored = ProjectSerializer.ReadFile(path);
        Check(d.ContentEquals(restored), "Mixed project lost curve fields");
        Equal(4, restored.Tracks[0].SpanCount);
        Equal(CurveKind.Linear, restored.Tracks[0].Nodes[0].OutgoingKind!.Value);
        Equal(CurveKind.Bezier, restored.Tracks[0].Nodes[1].OutgoingKind!.Value);
        Check(restored.Tracks[0].Nodes[2].OutgoingKind is null, "Inherited segment kind changed");
        Near(CurveMath.Evaluate(track, 0, 0.37).X, CurveMath.Evaluate(restored.Tracks[0], 0, 0.37).X);
        Near(CurveMath.Evaluate(track, 1, 0.37).X, CurveMath.Evaluate(restored.Tracks[0], 1, 0.37).X);
    });
    string json = ProjectSerializer.Serialize(d);
    Throws(() => ProjectSerializer.Read(json.Replace("\"SpanCount\": 4", "\"SpanCount\": 0")), "invalid authored span count");
    Throws(() => ProjectSerializer.Read(json.Replace("\"OutgoingKind\": 1", "\"OutgoingKind\": 99")), "undefined segment kind");
    var legacy = System.Text.Json.Nodes.JsonNode.Parse(json)!;
    var legacyTrack = legacy["Document"]!["Tracks"]![0]!.AsObject();
    legacyTrack.Remove("SpanCount");
    legacyTrack.Remove("OriginalLine");
    legacyTrack.Remove("CompensateTinyDroplets");
    foreach (var node in legacyTrack["Nodes"]!.AsArray()) node!.AsObject().Remove("OutgoingKind");
    var restoredLegacy = ProjectSerializer.Read(legacy.ToJsonString());
    Equal(1, restoredLegacy.Tracks.Single().SpanCount);
    Check(restoredLegacy.Tracks[0].Nodes.All(n => n.OutgoingKind is null), "Old project must inherit whole-track kind");
}

static void PromotedRepeat()
{
    var d = OsuBeatmapReader.Read(ConvertibleRepeatFixture());
    var original = d.ImportedSliders.Single();
    Guid originalId = original.Id;
    int originalOrder = original.SourceOrder;
    string[] originalFields = original.OriginalLine!.Split(',');
    var edit = ImportedSliderEditing.ConvertToTrack(d, original.Id);
    Equal(originalId, edit.Track.Id); Equal(originalOrder, edit.Track.SourceOrder); Equal(2, edit.Track.SpanCount);
    Equal(0, d.ImportedSliders.Count); Equal(1, d.Tracks.Count);
    edit.Track.Name = "Edited repeat";
    foreach (var node in edit.Track.Nodes) node.X += 3;
    var restored = ProjectSerializer.Read(ProjectSerializer.Serialize(d));
    Check(d.ContentEquals(restored), "Editable imported repeat did not persist");
    Equal(true, restored.Tracks.Single().CompensateTinyDroplets!.Value);
    var result = OsuBeatmapWriter.Serialize(restored, false);
    Equal(1, result.ReadBack.ImportedSliders.Count); Equal(2, result.ReadBack.ImportedSliders[0].SpanCount);
    Equal(original.X + 3, result.ReadBack.ImportedSliders[0].X);
    Equal(d.Fruits.Count, result.ReadBack.Fruits.Count); Equal(d.BananaShowers.Count, result.ReadBack.BananaShowers.Count);
    Check(result.ObjectSequenceMatches, "Promotion/export dropped or reordered repeat objects");
    string[] fields = result.ReadBack.ImportedSliders[0].OriginalLine!.Split(',');
    foreach (int column in new[] { 3, 4, 8, 9, 10 }) Equal(originalFields[column], fields[column]);
}

static void ChangedRepeatEdges()
{
    var d = OsuBeatmapReader.Read(ConvertibleRepeatFixture());
    var edit = ImportedSliderEditing.ConvertToTrack(d, d.ImportedSliders.Single().Id);
    int diagnosticCount = OsuBeatmapWriter.Serialize(d, false).Diagnostics.Count;
    edit.Track.SpanCount = 3;
    var result = OsuBeatmapWriter.Serialize(d, false);
    var slider = result.ReadBack.ImportedSliders.Single();
    Equal(3, slider.SpanCount);
    string[] fields = slider.OriginalLine!.Split(',');
    Equal("2|4|0|8", fields[8]); Equal("2:3|3:2|0:0|1:0", fields[9]); Equal("2:3:4:65:edge.wav", fields[10]);
    Check(result.ObjectSequenceMatches, "Repeat-count change lost generated events on export");
    Equal(diagnosticCount, result.Diagnostics.Count);
}

static void RestoreSv()
{
    var d = OsuBeatmapReader.Read(Fixture());
    AddCurve(d, 1200, 1500, 20, 480);
    double oldDuration = ImportedSliderConverter.DurationMs(d, d.ImportedSliders.Single());
    var r = OsuBeatmapWriter.Serialize(d);
    var old = r.ReadBack.ImportedSliders.Single(s => s.TimeMs == 1800);
    Near(oldDuration, ImportedSliderConverter.DurationMs(r.ReadBack, old));
    Near(TimingMap.At(d, 1800).SliderVelocityMultiplier, TimingMap.At(r.ReadBack, 1800).SliderVelocityMultiplier);
    var originals = d.TimingPoints.Select(t => t.OriginalLine).ToArray();
    var retained = r.ReadBack.TimingPoints.Select(t => t.OriginalLine).Where(l => originals.Contains(l)).ToArray();
    Check(originals.SequenceEqual(retained), "Original timing order changed");
}

static void ConflictingSv()
{
    var d = OsuBeatmapReader.Read(Fixture());
    AddCurve(d, 1800, 1950, 10, 500);
    Throws(() => OsuBeatmapWriter.Serialize(d), "same-time SV conflict");
}

static void InheritedNaN()
{
    var d = OsuBeatmapReader.Read(Fixture().Replace("1000,-80,", "1000,NaN,"));
    AddCurve(d, 1800, 2800, 200, 200);
    var r = OsuBeatmapWriter.Serialize(d, false);
    Check(r.ReadBack.TimingPoints.Select(t => t.OriginalLine).SequenceEqual(d.TimingPoints.Select(t => t.OriginalLine)), "Unnecessary SV override replaced NaN metadata");
    Check(r.ObjectSequenceMatches, "NaN Catch event sequence changed");
}

static void QuantizedBoundary()
{
    var d = new MapDocument();
    d.TimingPoints.Add(new TimingPoint { TimeMs = 0, BeatLengthMs = 500 });
    d.TimingPoints.Add(new TimingPoint { TimeMs = 1000.5, BeatLengthMs = 400 });
    AddCurve(d, 1000.8, 1800);
    Throws(() => OsuBeatmapWriter.Serialize(d), "truncated head crossing timing");
}

static void ReadOnlyObjects()
{
    var d = OsuBeatmapReader.Read(Fixture()); d.ImportedSliders[0].PixelLength++;
    Throws(() => OsuBeatmapWriter.Serialize(d), "modified raw slider");
    d = OsuBeatmapReader.Read(Fixture());
    d.BananaShowers[0].TimeMs += 100; d.BananaShowers[0].EndTimeMs += 250;
    var written = OsuBeatmapWriter.Serialize(d);
    var shower = written.ReadBack.BananaShowers.Single();
    Near(4600, shower.TimeMs); Near(5050, shower.EndTimeMs);
    Check(written.Text.Contains("256,192,4600,12,0,5050,1:2:3:60:spinner.wav"),
        "Editing banana times discarded original flags or sample metadata");
}

static void ProjectRoundTrip()
{
    var d = OsuBeatmapReader.Read(Fixture()); AddCurve(d, 7000, 9000);
    d.TimingPoints.Add(new TimingPoint { TimeMs = 10000, BeatLengthMs = double.NaN, Uninherited = false });
    var restored = ProjectSerializer.Read(ProjectSerializer.Serialize(d));
    Check(d.ContentEquals(restored), "Project did not round-trip all authoring fields");
    Check(!ReferenceEquals(d.Tracks[0].Nodes, restored.Tracks[0].Nodes), "Lists alias original model");
    Equal(d.Tracks[0].Nodes[0].HandleOut, restored.Tracks[0].Nodes[0].HandleOut);
    Check(double.IsNaN(restored.TimingPoints[^1].BeatLengthMs), "Inherited NaN metadata lost");
}

static void ProjectResourcePaths()
{
    InTemp(folder =>
    {
        string map = Path.Combine(folder, "input.osu"), project = Path.Combine(folder, "work.catchproj");
        var d = OsuBeatmapReader.Read(Fixture(), map);
        ProjectSerializer.WriteFile(d, project);
        var restored = ProjectSerializer.ReadFile(project);
        Check(d.ContentEquals(restored), "Relative resources changed effective paths");
        Check(!File.ReadAllText(project).Contains(folder.Replace("\\", "\\\\")), "Absolute workspace leaked into portable project");
    });
}

static void InvalidProjects()
{
    Throws(() => ProjectSerializer.Read("{}"), "missing schema");
    Throws(() => ProjectSerializer.Read("{\"SchemaVersion\":2,\"Document\":{}}"), "unknown schema");
    var d = new MapDocument(); d.Fruits.Add(new Fruit { X = 100, TimeMs = 100 });
    d.Fruits.Add(new Fruit { Id = d.Fruits[0].Id, X = 200, TimeMs = 200 });
    Throws(() => ProjectSerializer.Serialize(d), "duplicate IDs");
    d.Fruits.RemoveAt(1); d.Fruits[0].X = double.NaN;
    Throws(() => ProjectSerializer.Serialize(d), "non-finite fruit");
    Throws(() => ProjectSerializer.Read(ProjectSerializer.Serialize(new MapDocument()).Replace("\"CircleSize\": 5", "\"CircleSize\": 11")), "invalid CS on input");
}

static void InvalidBeatmaps()
{
    Throws(() => OsuBeatmapReader.Read(Fixture().Replace("Mode: 2", "Mode: 1")), "unsupported mode input");
    foreach (string version in new[] { "v6", "v15", "v127", "v129", "v7x", "v8x", "v08", "v12x", "v128x" })
        Throws(() => OsuBeatmapReader.Read(Fixture().Replace("format v14", "format " + version)), "unsupported version");
    Throws(() => OsuBeatmapReader.Read(Fixture().Replace("250,21,8", "250,128,8")), "unknown object");
    Throws(() => OsuBeatmapReader.Read(Fixture().Replace("-100,500,4", "-100,NaN,4")), "NaN red timing");
}

static void SafeWrites()
{
    InTemp(folder =>
    {
        string source = Path.Combine(folder, "source.osu"), target = Path.Combine(folder, "target.catchproj");
        File.WriteAllText(source, Fixture()); File.WriteAllText(target, "sentinel");
        var d = OsuBeatmapReader.ReadFile(source);
        Throws(() => OsuBeatmapWriter.WriteFile(d, source), "original file protection");
        Throws(() => ProjectSerializer.WriteFile(d, source), "project cannot replace original osu");
        Equal(Fixture(), File.ReadAllText(source));
        d.Fruits[0].TimeMs = double.NaN;
        Throws(() => ProjectSerializer.WriteFile(d, target), "invalid document atomic save");
        Equal("sentinel", File.ReadAllText(target));
    });
}

static void RealMaps()
{
    string root = FindRoot();
    string folder = Path.Combine(root, "artifacts", "beatmaps");
    string[] files = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.osu", SearchOption.AllDirectories)
        .Where(f => Path.GetFileName(f).Contains("Vidro Moyou") || Path.GetFileName(f).Contains("Oriental Blossom")).ToArray() : [];
    if (files.Length < 2) throw new Exception("Both supplied real-map fixtures must be extracted under artifacts/beatmaps.");
    foreach (string file in files)
    {
        var d = OsuBeatmapReader.ReadFile(file);
        var r = OsuBeatmapWriter.Serialize(d);
        Preserved(d, r.ReadBack); Check(r.ObjectSequenceMatches, "Real-map output sequence changed");
        Near(0, r.MaxConvertedXError); Near(0, r.MaxConvertedTimeErrorMs);
        Check(d.ContentEquals(ProjectSerializer.Read(ProjectSerializer.Serialize(d))), "Real-map project lost fields");
        Console.WriteLine($"  REAL {Path.GetFileName(file)}: {d.Fruits.Count} fruit, {d.ImportedSliders.Count} sliders, {d.BananaShowers.Count} showers, {d.TimingPoints.Count} timing");
    }
}

static void AudioReferences()
{
    foreach (string name in new[] { "../outside.mp3", "C:\\outside.mp3", "\\\\server\\audio.mp3", "/audio.mp3" })
        Throws(() => OsuBeatmapReader.Read(Fixture().Replace("song.mp3", name)), "unsafe audio path");
    InTemp(folder =>
    {
        var d = OsuBeatmapReader.Read(Fixture().Replace("TitleUnicode:测试曲", "TitleUnicode:"), Path.Combine(folder, "source.osu"));
        Equal("Fixture", d.Name);
        d.AudioPath = Path.Combine(folder, "replacement.mp3");
        Check(OsuBeatmapWriter.Serialize(d).Text.Contains("AudioFilename: replacement.mp3"), "Changed audio path did not export");
        d.AudioPath = "\\\\server\\audio.mp3";
        Throws(() => ProjectSerializer.Serialize(d), "UNC project resource");
    });
}

static void RealEditableWrites()
{
    string fixtureRoot = Path.Combine(FindRoot(), "artifacts", "beatmaps");
    foreach (string name in new[] { "Vidro Moyou", "Oriental Blossom" })
    {
        string path = Directory.EnumerateFiles(fixtureRoot, "*.osu", SearchOption.AllDirectories).Single(p => p.Contains(name));
        var original = OsuBeatmapReader.ReadFile(path);
        var candidates = original.ImportedSliders.GroupBy(s => (s.PathType, Repeats: s.SpanCount > 1))
            .Select(group => group.OrderByDescending(s => s.ControlPoints.Count).First()).ToArray();
        Check(candidates.Any(s => s.PathType is 'B' or 'P'), "Non-linear real fixture missing");
        if (name == "Oriental Blossom") Check(candidates.Any(s => s.SpanCount > 1), "Real repeat fixture missing");
        foreach (var source in candidates)
        {
            var document = original.DeepClone();
            var promotion = ImportedSliderEditing.ConvertToTrack(document, source.Id);
            var first = promotion.Track.Nodes[0];
            first.OutgoingKind = CurveKind.Bezier;
            Check(CurveMath.SegmentKind(promotion.Track, 0) == CurveKind.Bezier, "Segment edit did not take effect");
            InTemp(folder =>
            {
                string projectPath = Path.Combine(folder, "edited.catchproj");
                ProjectSerializer.WriteFile(document, projectPath);
                var restored = ProjectSerializer.ReadFile(projectPath);
                Check(document.ContentEquals(restored), "Real editable project lost curve, span or metadata");
                var result = OsuBeatmapWriter.Serialize(restored);
                Check(result.ObjectSequenceMatches, $"{name} {source.PathType}/{source.SpanCount}: edited real slider lost object sequence: {string.Join("; ", result.Diagnostics)}");
                Equal(original.ImportedSliders.Count, result.ReadBack.ImportedSliders.Count);
                Check(double.IsFinite(result.MaxConvertedXError) && double.IsFinite(result.MaxConvertedTimeErrorMs), "Real export lacks measured errors");
                Console.WriteLine($"  EDIT-EXPORT {name} {source.PathType} spans={source.SpanCount} sourceControls={source.ControlPoints.Count} anchors={promotion.Track.Nodes.Count} edit=segment0Bezier X={result.MaxConvertedXError:R} timeMs={result.MaxConvertedTimeErrorMs:R}");
            });
        }
    }
}

static void AddCurve(MapDocument d, double start, double end, double x1 = 100, double x2 = 350)
{
    var t = new CurveTrack { Name = "Fixture Bezier", Kind = CurveKind.Bezier };
    double duration = end - start;
    t.Nodes.Add(new Anchor { TimeMs = start, X = x1, HandleOut = new(duration / 3, (x2 - x1) / 3) });
    t.Nodes.Add(new Anchor { TimeMs = end, X = x2, HandleIn = new(-duration / 3, -(x2 - x1) / 3) });
    d.Tracks.Add(t); d.DurationMs = Math.Max(d.DurationMs, end + 1000);
}

static void Preserved(MapDocument a, MapDocument b)
{
    Check(a.TimingPoints.Select(t => t.OriginalLine).SequenceEqual(b.TimingPoints.Select(t => t.OriginalLine)), "Timing lines changed");
    Check(a.Fruits.Select(t => t.OriginalLine).SequenceEqual(b.Fruits.Select(t => t.OriginalLine)), "Fruit lines changed");
    Check(a.ImportedSliders.Select(t => t.OriginalLine).SequenceEqual(b.ImportedSliders.Select(t => t.OriginalLine)), "Slider lines changed");
    Check(a.BananaShowers.Select(t => t.OriginalLine).SequenceEqual(b.BananaShowers.Select(t => t.OriginalLine)), "Spinner lines changed");
}

static void InTemp(Action<string> action)
{
    string folder = Path.Combine(FindRoot(), "artifacts", "format-tests", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(folder); action(folder);
}
static string FindRoot()
{
    for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        if (File.Exists(Path.Combine(d.FullName, "global.json"))) return d.FullName;
    throw new Exception("Workspace root not found");
}
static void Check(bool value, string message) { if (!value) throw new Exception(message); }
static void Equal<T>(T expected, T actual) { if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new Exception($"Expected {expected}; got {actual}"); }
static void Near(double expected, double actual, double tolerance = 1e-8) { if (!double.IsFinite(actual) || Math.Abs(expected - actual) > tolerance) throw new Exception($"Expected {expected}; got {actual}"); }
static void Throws(Action action, string label)
{
    try { action(); }
    catch (Exception ex) when (ex is InvalidDataException or InvalidOperationException or ArgumentException) { return; }
    throw new Exception("Expected rejection: " + label);
}

}
catch (Exception error)
{
    Console.Error.WriteLine(error);
    return 1;
}
