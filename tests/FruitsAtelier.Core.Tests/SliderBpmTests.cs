using FruitsAtelier.Core;

internal static class SliderBpmTests
{
    public static void Run()
    {
        SharedGrid();
        KiaiTransitions();
        KiaiAtFirstSubdivision();
        KiaiAtIntegerBoundary();
        var map = new MapDocument { EnableSliderBpmMultiplier = true, DurationMs = 20000, SliderMultiplier = 1.4 };
        map.TimingPoints.Add(new() { TimeMs = 0, BeatLengthMs = 500, Meter = 3, SampleSet = 2, SampleIndex = 4, Volume = 67, Effects = 1 });
        map.TimingPoints.Add(new() { TimeMs = 0, BeatLengthMs = -50, Uninherited = false, Meter = 3, SampleSet = 2, SampleIndex = 4, Volume = 67, Effects = 1 });
        var first = Track(1000, 2000, 4); var next = Track(2100, 3100, 4); var normal = Track(3200, 4200, 1);
        map.Tracks.AddRange([first, next, normal]);
        var conversionCache = new CatchConversionCache(); var writeCache = new OsuWriteCache();
        foreach (double multiplier in SliderBpm.Presets.Concat(new[] { 3.7, 16d, 32d }))
        {
            first.BpmMultiplier = multiplier;
            var converted = CatchStreamConverter.Convert(map, cache: conversionCache);
            Check(converted.Success, string.Join(";", converted.Diagnostics));
            Near(converted.Sliders.First().BeatLengthMs, 500 / multiplier, "Per-parent beat length");
            Check(converted.Objects.Where(o => o.SourceId == first.Id).All(o => Math.Abs(o.X - CurveMath.PositionAtTime(first, o.TimeMs)) < .001
                || o.Kind == CatchObjectKind.TinyDroplet), "BPM edit changed the authored trajectory");
            var output = OsuBeatmapWriter.Serialize(map, cache: writeCache);
            Check(output.ObjectSequenceMatches, string.Join(";", output.Diagnostics));
            var timing = new TimingMap.Lookup(output.ReadBack);
            Near(timing.At(1000).BeatLengthMs, 500 / multiplier, "First exported BPM");
            Near(timing.At(2100).BeatLengthMs, 125, "Next slider's independent BPM");
            Near(timing.At(3200).BeatLengthMs, 500, "Normal slider's restored BPM");
            Near(timing.At(5000).BeatLengthMs, 500, "Final restored BPM");
            AssertPairs(output.ReadBack);
            Check(output.Text == OsuBeatmapWriter.Serialize(map).Text, "Timing cache returned stale BPM output");
        }
        first.BpmMultiplier = 4;
        // Adjacent equal-BPM sliders share the effective red line when their lifetimes meet.
        next.Nodes[0].TimeMs = 2000;
        Check(!OsuBeatmapWriter.Serialize(map).ReadBack.TimingPoints.Any(p => p.Uninherited && p.TimeMs == 2000), "Equal BPM emitted a redundant red");
        map.HitsoundOverrides.Add(new(first.Id, 0, new HitSampleSettings(3, 3, 5, 41)));
        AssertPairs(OsuBeatmapWriter.Serialize(map).ReadBack);
        map.HitsoundOverrides.Clear();
        var representation = map.DeepClone();
        Check(SliderRepresentationEditing.ConvertToLegacy(representation, first.Id).Success, "BPM track did not convert to Legacy");
        Check(representation.ImportedSliders.Single().BpmMultiplier == 4, "Representation lost BPM");
        var priorLegacy = representation.DeepClone();
        representation.ImportedSliders.Single().BpmMultiplier = 8;
        Check(SliderRepresentationEditing.RefreshLegacyDroplets(representation, previous: priorLegacy).Success, "Legacy BPM refresh failed");
        Check(representation.ImportedSliders.Single().BpmMultiplier == 8, "Legacy refresh lost BPM");
        Check(SliderRepresentationEditing.ConvertToTrack(representation, first.Id).Success, "BPM Legacy did not convert to track");
        var boundary = map.DeepClone();
        boundary.TimingPoints.Add(new() { TimeMs = 1500, BeatLengthMs = 400, Meter = 5, SampleSet = 3, SampleIndex = 2, Volume = 52, Effects = 0 });
        boundary.TimingPoints.Add(new() { TimeMs = 2000, BeatLengthMs = -50, Uninherited = false, Meter = 5, SampleSet = 2, SampleIndex = 7, Volume = 36, Effects = 1 });
        var boundaryOutput = OsuBeatmapWriter.Serialize(boundary);
        Check(boundaryOutput.ObjectSequenceMatches, "Authored timing boundary changed slider playback");
        Near(new TimingMap.Lookup(boundaryOutput.ReadBack).At(2000).BeatLengthMs, 100, "New base BPM was not multiplied independently");
        AssertPairs(boundaryOutput.ReadBack);
        var conflicting = map.DeepClone();
        conflicting.Tracks[1].Nodes[0].TimeMs = conflicting.Tracks[0].Nodes[0].TimeMs;
        conflicting.Tracks[1].Nodes[1].TimeMs = conflicting.Tracks[0].Nodes[1].TimeMs;
        conflicting.Tracks[1].BpmMultiplier = 2;
        bool collision = false;
        try { OsuBeatmapWriter.Serialize(conflicting); } catch (InvalidDataException) { collision = true; }
        Check(collision, "Conflicting BPMs at the same exported head were accepted");
        var serialized = ProjectSerializer.Serialize(map);
        Check(serialized.Contains("\"SchemaVersion\": 47"), "Missing BPM schema");
        Check(ProjectSerializer.Read(serialized).ContentEquals(map), "Single difficulty lost BPM settings");
        var project = BeatmapProject.FromDocuments([map]);
        var multi = ProjectSerializer.Serialize(project);
        Check(multi.Contains("\"SchemaVersion\": 48") && ProjectSerializer.ReadProject(multi).Difficulties[0].Document.ContentEquals(map), "Project lost BPM settings");
        var history = new EditorHistory(map); history.Begin("BPM"); history.Document.Tracks[0].BpmMultiplier = 8; history.Commit();
        history.Undo(); Check(history.Document.ContentEquals(map), "BPM undo lost content");
        history.Redo(); Check(history.Document.Tracks[0].BpmMultiplier == 8, "BPM redo failed");
        map.EnableSliderBpmMultiplier = false;
        Near(CatchStreamConverter.Convert(map, cache: conversionCache).Sliders[0].BeatLengthMs, 500, "Disabled multiplier still applied");
        var native = OsuBeatmapReader.Read("osu file format v14\n[Difficulty]\nSliderMultiplier:1.4\nSliderTickRate:1\n[TimingPoints]\n0,500,4,2,3,62,1,1\n[HitObjects]\n100,192,1000,2,0,L|300:192,1,200\n100,192,2000,2,0,L|300:192,1,200\n");
        native.EnableSliderBpmMultiplier = true;
        native.ImportedSliders[0].BpmMultiplier = 8;
        var geometry = ImportedSliderConverter.Path(native.ImportedSliders[0]).ToArray();
        var nativeOutput = OsuBeatmapWriter.Serialize(native);
        Check(nativeOutput.ObjectSequenceMatches, "Native BPM export failed");
        AssertPairs(nativeOutput.ReadBack);
        Check(ImportedSliderConverter.Path(native.ImportedSliders[0]).SequenceEqual(geometry), "Native geometry changed");
        Near(new TimingMap.Lookup(nativeOutput.ReadBack).At(2000).BeatLengthMs, 500, "BPM leaked into native neighbour");
        native.ImportedSliders[0].BpmMultiplier = .05;
        var slow = OsuBeatmapWriter.Serialize(native);
        Check(slow.ObjectSequenceMatches, "Slow native BPM export failed");
        Near(new TimingMap.Lookup(slow.ReadBack).At(1000).BeatLengthMs, 10000, "Red line below 0.1x");
        Near(new TimingMap.Lookup(slow.ReadBack).At(2000).BeatLengthMs, 500, "Slow BPM leaked into neighbour");
        foreach (double invalid in new[] { 0d, -1, double.NaN, double.PositiveInfinity })
        {
            map.DefaultSliderBpmMultiplier = invalid;
            bool rejected = false;
            try { ProjectSerializer.Serialize(map); } catch (InvalidDataException) { rejected = true; }
            Check(rejected, "Invalid custom BPM accepted");
        }
        var fast = new MapDocument { EnableSliderBpmMultiplier = true, SliderMultiplier = 1, DurationMs = 2000 };
        var fastTrack = Track(1000, 1010, 32); fastTrack.Nodes[1].X = 400; fast.Tracks.Add(fastTrack);
        Check(CatchStreamConverter.Convert(fast).Success, "BPM did not permit speed above 10x base SV");
        fastTrack.BpmMultiplier = .125;
        Check(!CatchStreamConverter.Convert(fast).Success, "Low BPM silently changed an impossible curve");
    }

    private static void SharedGrid()
    {
        var map = new MapDocument { EnableSliderBpmMultiplier = true, DurationMs = 5000 };
        map.TimingPoints.Add(new() { TimeMs = 0, BeatLengthMs = 600 });
        map.Tracks.AddRange([Track(1200, 1600, .5), Track(2400, 3000, 1)]);
        var cache = new OsuWriteCache();
        var baseline = OsuBeatmapWriter.Serialize(map, cache: cache);
        map.Fruits.Add(new() { TimeMs = 1750, X = 240 });
        CheckGrid(OsuBeatmapWriter.Serialize(map, cache: cache));
        map.Fruits.Clear();
        map.TimingPoints.Add(new() { TimeMs = 1750, Uninherited = false, BeatLengthMs = -100, Volume = 62, Effects = 1 });
        var kiai = OsuBeatmapWriter.Serialize(map, cache: cache);
        CheckGrid(kiai);
        Check(kiai.ReadBack.TimingPoints.First(p => (p.Effects & 1) != 0).TimeMs == 1750, "Kiai start moved");
        map.TimingPoints.RemoveAt(1);
        Check(OsuBeatmapWriter.Serialize(map, cache: cache).Text == baseline.Text, "Retired red line survived cache reuse");
        map.Fruits.Add(new() { TimeMs = 1763, X = 240 });
        var offGrid = OsuBeatmapWriter.Serialize(map, cache: cache);
        Check(offGrid.ReadBack.TimingPoints.Select(p => p.TimeMs).SequenceEqual(baseline.ReadBack.TimingPoints.Select(p => p.TimeMs)),
            "A genuinely off-grid fruit changed exported timing");

        map.Tracks.RemoveAt(1);
        map.Fruits[0].TimeMs = 1875;
        var final = OsuBeatmapWriter.Serialize(map, cache: cache);
        var restored = new TimingMap.Lookup(final.ReadBack);
        Check(restored.RedTimes.Length == 3 && restored.At(1600).BeatLengthMs == 600
            && VerifierTimingEditing.GridDistance(1875, restored.At(1875)) < 1,
            "The final BPM restoration should also cover the following fruit");

        void CheckGrid(OsuWriteResult output)
        {
            var timing = new TimingMap.Lookup(output.ReadBack);
            Check(output.ObjectSequenceMatches && output.Text == OsuBeatmapWriter.Serialize(map).Text, "Stale generated timing");
            Check(output.ReadBack.TimingPoints.Count(p => p.Uninherited) == 3, "A shared grid needs only the two BPM changes");
            foreach (double time in new[] { 1200d, 1600, 1750, 2400, 3000 })
                Check(VerifierTimingEditing.GridDistance(time, timing.At(time)) < 1, $"Lost snap at {time}");
            AssertPairs(output.ReadBack);
        }
    }

    private static void KiaiTransitions()
    {
        var map = new MapDocument { EnableSliderBpmMultiplier = true, DurationMs = 380000, SliderTickRate = 2 };
        map.TimingPoints.AddRange([
            new() { TimeMs = 2512, BeatLengthMs = 413.793103448276, Meter = 6 },
            new() { TimeMs = 98718, Uninherited = false, BeatLengthMs = -100, Effects = 1 },
            new() { TimeMs = 99339, Uninherited = false, BeatLengthMs = -100 },
            new() { TimeMs = 236718, BeatLengthMs = 318.302387267905 },
            new() { TimeMs = 375497, Uninherited = false, BeatLengthMs = -100, Effects = 1 },
            new() { TimeMs = 376134, Uninherited = false, BeatLengthMs = -100 }
        ]);
        // Occupied subdivisions limit which red lines can cover the following slider and fruit run.
        foreach (int time in new[] { 99029, 375816, 375975, 376054 })
            map.TimingPoints.Add(new() { TimeMs = time, Uninherited = false, BeatLengthMs = -100, Effects = 1, Volume = 70 });
        map.TimingPoints.Add(new() { TimeMs = 376452, Uninherited = false, BeatLengthMs = -100, Volume = 75 });
        map.Tracks.AddRange([
            Track(98925.7931034483, 99029.24137931038, 1),
            Track(99132.68965517245, 99443.03448275865, .5),
            Track(99546.48275862072, 99649.93103448278, 1),
            Track(376134, 376372.72679045086, .5),
            Track(377089, 377248.1511936339, 1)
        ]);
        foreach (int time in new[] { 376054, 376452, 376532, 376611, 376691, 376771 })
            map.Fruits.Add(new() { TimeMs = time, X = 256 });
        var before = map.DeepClone();
        var output = OsuBeatmapWriter.Serialize(map);
        var timing = new TimingMap.Lookup(output.ReadBack);
        var warnings = Aimod.Analyze(map, output).Where(i => i.Code is "kiaiStartUnsnapped" or "kiaiEndUnsnapped").ToArray();
        Check(warnings.Length == 0, "Lost Kiai snaps at " + string.Join(", ", warnings.Select(i => i.TimeMs)));
        var transitions = output.ReadBack.TimingPoints.Zip(output.ReadBack.TimingPoints.Skip(1))
            .Where(p => ((p.First.Effects ^ p.Second.Effects) & 1) != 0).Select(p => p.Second.TimeMs);
        Check(transitions.SequenceEqual([98718d, 99339, 375497, 376134]), "Kiai transitions moved");
        Near(timing.At(99132).BeatLengthMs, 827.586206896552, "Half tempo with an interior Kiai end");
        Near(timing.At(376134).BeatLengthMs, 636.60477453581, "Half tempo at a Kiai end");
        Check(Aimod.SnapDivisor(timing.At(376532), 376532) == 1, "Restoring BPM introduced a rare snap after Kiai");
        Check(output.ObjectSequenceMatches && map.ContentEquals(before), "Kiai timing changed gameplay or source content");
        AssertPairs(output.ReadBack);
    }

    private static void KiaiAtFirstSubdivision()
    {
        var map = new MapDocument { EnableSliderBpmMultiplier = true };
        map.TimingPoints.AddRange([
            new() { BeatLengthMs = 600 },
            new() { TimeMs = 75, Uninherited = false, BeatLengthMs = -50, Effects = 1, Volume = 62 },
            new() { TimeMs = 300, Uninherited = false, BeatLengthMs = -100 }
        ]);
        map.Tracks.Add(Track(0, 600, .5));
        var cache = new OsuWriteCache();
        var output = OsuBeatmapWriter.Serialize(map, cache: cache);
        Check(!Aimod.Analyze(map, output).Any(i => i.Code is "kiaiStartUnsnapped" or "kiaiEndUnsnapped"),
            "The first eighth after a half-tempo head must stay snapped");
        var start = output.ReadBack.TimingPoints.First(p => (p.Effects & 1) != 0);
        Check(start.TimeMs == 75 && start.Volume == 62 && TimingMap.At(output.ReadBack, 75).SliderVelocityMultiplier == 2,
            "Restoring the grid changed the Kiai start or its timing properties");
        AssertPairs(output.ReadBack);
        map.TimingPoints[1].TimeMs = 76;
        var edited = OsuBeatmapWriter.Serialize(map, cache: cache);
        Check(Aimod.Analyze(map, edited).Any(i => i.Code == "kiaiStartUnsnapped" && i.TimeMs == 76),
            "An authored off-grid Kiai start must remain visible to AiMod");
    }

    private static void KiaiAtIntegerBoundary()
    {
        var map = new MapDocument { EnableSliderBpmMultiplier = true };
        map.TimingPoints.AddRange([
            new() { TimeMs = 2512, BeatLengthMs = 666.666666666667 },
            new() { TimeMs = 2762, Uninherited = false, BeatLengthMs = -100, Effects = 1 },
            new() { TimeMs = 3595, Uninherited = false, BeatLengthMs = -100 }
        ]);
        map.Tracks.AddRange([Track(2678, 3345, .5), Track(4012, 4678, 1)]);
        Check(!Aimod.Analyze(map).Any(i => i.Code is "kiaiStartUnsnapped" or "kiaiEndUnsnapped"),
            "The written half-tempo beat length must keep the 2762 ms boundary snapped");
    }

    private static CurveTrack Track(double start, double end, double multiplier)
    {
        var track = new CurveTrack { BpmMultiplier = multiplier, CompensateTinyDroplets = false };
        track.Nodes.AddRange([new() { TimeMs = start, X = 100 }, new() { TimeMs = end, X = 200 }]);
        return track;
    }

    private static void AssertPairs(MapDocument map)
    {
        foreach (var group in map.TimingPoints.GroupBy(p => p.TimeMs))
        {
            var red = group.LastOrDefault(p => p.Uninherited); var green = group.LastOrDefault(p => !p.Uninherited);
            if (red is null || green is null) continue;
            Check(red.Meter == green.Meter && red.SampleSet == green.SampleSet && red.SampleIndex == green.SampleIndex
                && red.Volume == green.Volume && red.Effects == green.Effects, "Red/green public properties differ");
        }
    }
    private static void Near(double a, double b, string message) => Check(Math.Abs(a - b) < 1e-6, message);
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
}
