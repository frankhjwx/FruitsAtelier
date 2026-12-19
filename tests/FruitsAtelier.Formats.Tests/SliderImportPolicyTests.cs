using FruitsAtelier.Core;

internal static class SliderImportPolicyTests
{
    public static void Run()
    {
        SliderImportDetectionTests.Run();
        MixedCompensatedImport();
        KeepLegacyGeometry();
        RestorePreviouslyProcessedImports();
        foreach (bool derandomize in new[] { false, true })
        {
            var map = Native();
            var original = OsuBeatmapWriter.Serialize(map);
            map.SliderImportState = SliderImportState.Pending;
            map.DerandomizeFSliderDroplets = derandomize;
            Check(!SliderImportEditing.LooksCompensated(map), "Ordinary line detected as compensation.");
            var initialized = SliderImportEditing.Initialize(map, false);
            Check(initialized.Success, string.Join("; ", initialized.Diagnostics));
            var imported = OsuBeatmapWriter.Serialize(map);
            Equivalent(original.PlayableObjects, imported.PlayableObjects, 0);
            var before = map.DeepClone();
            var result = SliderImportEditing.ConvertFollowingMap(map, map.ImportedSliders.Select(s => s.Id).ToArray());
            Check(result.Tracks.Count == 1 && result.Failures.Count == 0, "Native conversion failed.");
            Check(map.Tracks[0].RandomizesDroplets(map) == !derandomize, "Converted mode disagrees with the map.");
            var converted = OsuBeatmapWriter.Serialize(map);
            if (!derandomize) Equivalent(imported.PlayableObjects, converted.PlayableObjects, 1);
            else Check(converted.PlayableObjects.Where(o => o.Kind == CatchObjectKind.TinyDroplet)
                .All(o => Math.Abs(o.X - 256) <= 1), "Derandomized FSlider did not follow the source path.");
            Check(ProjectSerializer.Read(ProjectSerializer.Serialize(before)).ContentEquals(before), "Import state/baseline lost in persistence.");
            Check(SliderRepresentationEditing.ConvertToLegacy(map, map.Tracks.Single().Id).Success,
                "Could not convert an imported FSlider back to Legacy.");
            map.DerandomizeFSliderDroplets = false;
            Check(SliderRepresentationEditing.RefreshLegacyDroplets(map).Success
                && map.ImportedSliders.Single().RandomizationTrack is not null,
                "Native randomization discarded the converted FSlider baseline.");
        }

        foreach (int spans in new[] { 1, 2, 3 })
        foreach (bool curved in new[] { false, true })
        {
            var authored = new MapDocument { DurationMs = 12000, DerandomizeFSliderDroplets = true };
            var track = new CurveTrack { Kind = CurveKind.Linear, SpanCount = spans, DropletMode = SliderDropletMode.Derandomize };
            track.Nodes.AddRange([new() { TimeMs = 1000, X = 100 }, new() { TimeMs = 1500, X = curved ? 340 : 200 },
                new() { TimeMs = 2000, X = 300 }]);
            authored.Tracks.Add(track);
            var map = OsuBeatmapReader.Read(OsuBeatmapWriter.Serialize(authored).Text);
            var imported = OsuBeatmapWriter.Serialize(map);
            Check(SliderImportEditing.LooksCompensated(map), "Generated compensation was not detected.");
            map.SliderImportState = SliderImportState.Pending;
            map.DerandomizeFSliderDroplets = false;
            var initialized = SliderImportEditing.Initialize(map, true);
            Check(initialized.Success, $"Compensated import {spans}/{curved}: {string.Join("; ", initialized.Diagnostics)}");
            Check(map.DerandomizeFSliderDroplets && map.SliderImportState == SliderImportState.Compensated,
                "Confirmed source did not override the randomized import default.");
            Equivalent(imported.PlayableObjects, OsuBeatmapWriter.Serialize(map).PlayableObjects, 0);
            var saved = ProjectSerializer.Read(ProjectSerializer.Serialize(map));
            Check(saved.ContentEquals(map), "Confirmed source lost its baseline on reload.");
            var refreshed = SliderRepresentationEditing.RefreshLegacyDroplets(map);
            Check(refreshed.Success, string.Join("; ", refreshed.Diagnostics));
            Equivalent(imported.PlayableObjects, OsuBeatmapWriter.Serialize(map).PlayableObjects, 4);
            var once = OsuBeatmapWriter.Serialize(map);
            Check(SliderRepresentationEditing.RefreshLegacyDroplets(map).Success, "Repeated refresh failed.");
            Equivalent(once.PlayableObjects, OsuBeatmapWriter.Serialize(map).PlayableObjects, .001);
            var history = new EditorHistory(map);
            history.Begin("Convert");
            var converted = SliderImportEditing.ConvertFollowingMap(history.Document, [map.ImportedSliders[0].Id]);
            Check(converted.Failures.Count == 0 && converted.Tracks.Count == 1, "Compensated conversion failed.");
            history.Commit();
            Equivalent(imported.PlayableObjects, OsuBeatmapWriter.Serialize(history.Document).PlayableObjects, 4);
            history.Undo(); Check(history.Document.ContentEquals(map), "Conversion undo lost the source baseline.");
            history.Redo();
            history.Document.Tracks[0].DropletMode = SliderDropletMode.Randomize;
            var randomized = OsuBeatmapWriter.Serialize(history.Document);
            Check(randomized.PlayableObjects.Zip(imported.PlayableObjects).Any(p => Math.Abs(p.First.X - p.Second.X) > 2),
                "Randomize did not add offsets around the recovered baseline.");
            history.Document.Tracks[0].DropletMode = SliderDropletMode.Derandomize;
            Equivalent(imported.PlayableObjects, OsuBeatmapWriter.Serialize(history.Document).PlayableObjects, 4);
            history.Document.DerandomizeFSliderDroplets = false;
            var legacy = SliderRepresentationEditing.ConvertToLegacy(history.Document, history.Document.Tracks.Single().Id);
            Check(legacy.Success, string.Join("; ", legacy.Diagnostics));
            Check(SliderRepresentationEditing.RefreshLegacyDroplets(history.Document).Success,
                "Explicit slider mode failed after converting back to Legacy.");
            Check(history.Document.ImportedSliders.Single().RandomizationTrack!.DropletMode == SliderDropletMode.Derandomize,
                "Legacy refresh replaced the slider's explicit mode with the map mode.");
            Equivalent(imported.PlayableObjects, OsuBeatmapWriter.Serialize(history.Document).PlayableObjects, 4);
            Console.WriteLine($"PASS compensated import, refresh and modes: spans={spans}, curved={curved}");
        }
    }

    private static void KeepLegacyGeometry()
    {
        const string text = "osu file format v14\n[General]\nMode:2\n[Difficulty]\nSliderMultiplier:1.4\nSliderTickRate:1\n"
            + "[TimingPoints]\n0,500,4,1,0,100,1,0\n[HitObjects]\n"
            + "256,64,1000,2,0,L|256:344,1,280\n"
            + "64,260,3000,6,2,B|130:20|130:20|240:350|340:35,2,503.125,2|4|8,1:2|2:3|3:1,1:2:3:60:slide.wav\n"
            + "200,95,8000,2,0,P|260:150|334:90,1,210\n"
            + "84,61,10000,2,0,C|170:160|340:64,1,256\n";
        foreach (bool compensated in new[] { false, true })
        foreach (bool mapDefault in new[] { false, true })
        {
            var map = OsuBeatmapReader.Read(text);
            var lines = map.ImportedSliders.Select(s => s.OriginalLine).ToArray();
            map.DerandomizeFSliderDroplets = mapDefault;
            map.SliderImportState = SliderImportState.Pending;
            Check(SliderImportEditing.Initialize(map, compensated).Success, "Legacy import failed.");
            var history = new EditorHistory(ProjectSerializer.Read(ProjectSerializer.Serialize(map)));
            var cache = new OsuWriteCache();
            string?[] Export()
            {
                var output = OsuBeatmapWriter.Serialize(history.Document, cache: cache);
                Check(output.Text == OsuBeatmapWriter.Serialize(history.Document).Text, "Cached Legacy output diverged.");
                return output.ReadBack.ImportedSliders.Select(s => s.OriginalLine).ToArray();
            }
            Check(Export().SequenceEqual(lines), "Import or reload changed Legacy geometry.");
            history.Begin("Add banana shower");
            history.Document.BananaShowers.Add(new() { TimeMs = 0, EndTimeMs = 700 });
            Check(!history.TransactionNeedsLegacyDropletRefresh, "Unrelated edits scheduled Legacy fitting.");
            history.Commit();
            Check(Export().SequenceEqual(lines), "Earlier RNG changes rewrote retained paths.");
            history.Begin("Derandomize first slider");
            history.Document.ImportedSliders[0].DropletMode = SliderDropletMode.Derandomize;
            var result = history.RefreshLegacyDroplets();
            Check(result.Success, string.Join("; ", result.Diagnostics));
            history.Commit();
            var processed = Export();
            Check(processed[0] != lines[0] && processed.Skip(1).SequenceEqual(lines.Skip(1)),
                "Explicit derandomization must affect only the chosen Legacy slider.");
            history.Begin("Delete banana shower");
            history.Document.BananaShowers.Clear();
            result = history.RefreshLegacyDroplets();
            Check(result.Success, string.Join("; ", result.Diagnostics));
            history.Commit();
            Check(Export().Skip(1).SequenceEqual(lines.Skip(1)), "Managed refresh changed an untouched neighbour.");
            history.Undo(); Check(Export().SequenceEqual(processed), "Undo changed the retained paths.");
            history.Undo(); Check(Export().SequenceEqual(lines), "Undo failed to restore the original slider.");
            history.Redo(); Check(Export().SequenceEqual(processed), "Redo changed the prepared slider.");
        }
    }

    private static void RestorePreviouslyProcessedImports()
    {
        var map = OsuBeatmapReader.Read("osu file format v14\n[General]\nMode:2\n[Difficulty]\nSliderMultiplier:1.4\n"
            + "SliderTickRate:1\n[TimingPoints]\n0,500\n[HitObjects]\n100,64,1000,2,0,P|230:300|400:80,2,460\n");
        var original = map.ImportedSliders.Single();
        map.SliderImportState = SliderImportState.Pending;
        map.DerandomizeFSliderDroplets = true;
        var prepared = SliderRepresentationEditing.RefreshLegacyDroplets(map);
        Check(prepared.Success, string.Join("; ", prepared.Diagnostics));
        var processed = map.ImportedSliders.Single();
        Check(processed.RandomizationSource is not null && !processed.ControlPoints.SequenceEqual(original.ControlPoints),
            "Fixture must contain both the imported and the implicitly processed path.");
        ObjectFlags.SetNewCombo(map, processed.Id, true);
        foreach (var state in new[] { SliderImportState.Native, SliderImportState.Compensated })
        {
            map.SliderImportState = state;
            var saved = ProjectSerializer.Serialize(map);
            var restored = ProjectSerializer.Read(saved);
            var slider = restored.ImportedSliders.Single();
            Check(slider.ProcessedSliderVelocityMultiplier is null && slider.RandomizationTrack is not null
                && slider.SliderVelocityMultiplier == processed.SliderVelocityMultiplier, "Restoring geometry lost the conversion baseline or authored SV.");
            var output = OsuBeatmapWriter.Serialize(restored).ReadBack;
            var exported = output.ImportedSliders.Single();
            Check(exported.ControlPoints.SequenceEqual(original.ControlPoints) && exported.PathType == original.PathType
                && exported.PixelLength == original.PixelLength && exported.SpanCount == original.SpanCount
                && ObjectFlags.NewCombo(output, exported.Id), "Restoring imported geometry must preserve later combo edits.");
            Check(ProjectSerializer.Read(ProjectSerializer.Serialize(restored)).ContentEquals(restored),
                "Restored geometry was not stable across saves.");
            var adjusted = map.DeepClone();
            adjusted.ImportedSliders.Single().RandomizationTrack!.DropletRandomization!.Adjustments.Add(new(.5, 3));
            Check(ProjectSerializer.Read(ProjectSerializer.Serialize(adjusted)).ContentEquals(adjusted),
                "Opening a slider with manual droplet adjustments replaced its path.");
            foreach (var mode in Enum.GetValues<SliderDropletMode>())
            {
                var explicitMap = map.DeepClone();
                explicitMap.ImportedSliders.Single().DropletMode = mode;
                Check(ProjectSerializer.Read(ProjectSerializer.Serialize(explicitMap)).ContentEquals(explicitMap),
                    "Opening an explicitly processed Legacy slider replaced its path.");
            }
        }
    }

    private static void MixedCompensatedImport()
    {
        var authored = new MapDocument { DurationMs = 12000, DerandomizeFSliderDroplets = true };
        var track = new CurveTrack { Kind = CurveKind.Linear, DropletMode = SliderDropletMode.Derandomize };
        track.Nodes.AddRange([new() { TimeMs = 1000, X = 128 }, new() { TimeMs = 2000, X = 384 }]);
        authored.Tracks.Add(track);
        var map = OsuBeatmapReader.Read(OsuBeatmapWriter.Serialize(authored).Text);
        var native = OsuBeatmapReader.Read(
            "osu file format v14\n[General]\nMode:0\n[Difficulty]\nSliderMultiplier:1.4\nSliderTickRate:1\n"
            + "[TimingPoints]\n0,500,4,1,0,100,1,0\n[HitObjects]\n256,64,4000,2,0,L|556:64,3,300\n").ImportedSliders.Single();
        map.ImportedSliders.Add(native);
        map.SliderImportState = SliderImportState.Pending;
        var original = OsuBeatmapWriter.Serialize(map);
        var initialized = SliderImportEditing.Initialize(map, true);
        Check(initialized.Success, "Mixed compensated import failed: " + string.Join("; ", initialized.Diagnostics));
        Check(map.SliderImportState == SliderImportState.Compensated && map.ImportedSliders.Count == 2
            && map.ImportedSliders.Select(s => s.Id).Distinct().Count() == 2 && map.Tracks.Count == 0,
            "Mixed import did not retain each Legacy parent exactly once.");
        Check(map.ImportedSliders.Single(s => s.Id == native.Id).RandomizationTrack is null,
            "An incompatible repeated slider received a recovered baseline.");
        Check(map.ImportedSliders.Single(s => s.Id != native.Id).RandomizationTrack is not null,
            "A compatible slider lost its recovered baseline.");
        var output = OsuBeatmapWriter.Serialize(map);
        Equivalent(original.PlayableObjects, output.PlayableObjects, 0);
        Equivalent(original.PlayableHardRockObjects, output.PlayableHardRockObjects, 0);
        Check(ProjectSerializer.Read(ProjectSerializer.Serialize(map)).ContentEquals(map), "Mixed import lost its resolved state on reload.");
        var converted = SliderImportEditing.ConvertFollowingMap(map, map.ImportedSliders.Select(s => s.Id).ToArray());
        Check(converted.Tracks.Count + map.ImportedSliders.Count == 2, "Mixed conversion lost a parent.");
        output = OsuBeatmapWriter.Serialize(map);
        Equivalent(original.PlayableObjects, output.PlayableObjects, 4);
        Equivalent(original.PlayableHardRockObjects, output.PlayableHardRockObjects, 4);
    }

    internal static MapDocument Native() => OsuBeatmapReader.Read(
        "osu file format v14\n[General]\nMode:0\n[Difficulty]\nSliderMultiplier:1.4\nSliderTickRate:1\n"
        + "[TimingPoints]\n0,500,4,1,0,100,1,0\n[HitObjects]\n256,64,1000,2,0,L|256:344,1,280\n");

    private static void Equivalent(IReadOnlyList<ConvertedCatchObject> a, IReadOnlyList<ConvertedCatchObject> b, double tolerance)
        => Check(a.Count == b.Count && a.Zip(b).All(p => p.First.Kind == p.Second.Kind
            && Math.Abs(p.First.TimeMs - p.Second.TimeMs) <= 1e-6 && Math.Abs(p.First.X - p.Second.X) <= tolerance),
            $"Playback changed (tolerance {tolerance}; max X error {(a.Count == b.Count ? a.Zip(b).Max(p => Math.Abs(p.First.X - p.Second.X)) : -1)}).");
    private static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
}
