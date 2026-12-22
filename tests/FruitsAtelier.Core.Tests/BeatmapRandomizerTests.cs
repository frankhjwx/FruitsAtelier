using FruitsAtelier.Core;

internal static class BeatmapRandomizerTests
{
    public static void Run()
    {
        var map = new MapDocument { DurationMs = 10000, BeatLengthMs = 500 };
        foreach (int x in new[] { 0, 100, 218, 350, 245, 210, 512, 280, 352, 501 })
            map.Fruits.Add(new() { Id = Id(map.Fruits.Count), X = x, Y = 97, TimeMs = 1000 + map.Fruits.Count * 95.4 });
        var cache = new OsuWriteCache();
        var source = OsuBeatmapWriter.Serialize(map, cache: cache);
        Check(!ProjectSerializer.Serialize(map).Contains("BeatmapRandomizer"), "Unused effects changed older files.");
        var defaults = new BeatmapRandomizerSettings();
        map.BeatmapRandomizer = defaults;
        Check(!defaults.Enabled && OsuBeatmapWriter.Serialize(map, cache: cache).Text == source.Text, "Disabled output changed.");
        var enabled = defaults with { Enabled = true, Seed = -493, Strength = 50 };
        map.BeatmapRandomizer = enabled with { Strength = 0 };
        Check(OsuBeatmapWriter.Serialize(map, cache: cache).Text == source.Text, "Zero strength changed the map.");
        var reference = HyperDashCalculator.Calculate(source.PlayableObjects, map.CircleSize).Select(s => s.TargetIndex).ToArray();
        Check(reference.Any(i => i.HasValue), "Missing fixture hypers.");
        foreach (var fn in Enum.GetValues<RandomizerDistribution>())
        {
            var settings = enabled with { Distribution = fn, Targets = map.Fruits.Take(7).Select(f => f.Id).ToArray() };
            var samples = Enumerable.Range(0, 6000).Select(i => BeatmapRandomizer.Sample(settings, Id(i), 0)).ToArray();
            Check(Math.Abs(samples.Average()) < 3 && Math.Abs(Math.Sqrt(samples.Average(x => x * x)) - 50) < 3,
                $"Unexpected {fn} distribution.");
            if (fn == RandomizerDistribution.Binary) Check(samples.All(x => Math.Abs(x) == 50), "Binary magnitude.");
            for (int seed = -8; seed <= 8; seed++)
            {
                map.BeatmapRandomizer = settings with { Seed = seed };
                var snapshot = map.DeepClone();
                var output = OsuBeatmapWriter.Serialize(map, cache: cache);
                if (!BeatmapRandomizer.IsAvailable)
                {
                    Check(output.BeforeRandomization is null && output.Text == source.Text && output.RandomizerConstrained == 0
                        && output.PlayableObjects.SequenceEqual(source.PlayableObjects) && output.PlayableHardRockObjects.SequenceEqual(source.PlayableHardRockObjects)
                        && map.ContentEquals(snapshot), $"Stored {fn} settings changed authored or playable data.");
                    continue;
                }
                Check(output.ObjectSequenceMatches && output.BeforeRandomization?.Text == source.Text, $"Lost {fn} baseline.");
                Check(map.ContentEquals(snapshot) && output.ReadBack.Fruits.All(f => f.X is >= 0 and <= 512 && f.Y == 97),
                    "Changed source or exceeded horizontal bounds.");
                Check(HyperDashCalculator.Calculate(output.PlayableObjects, map.CircleSize).Select(s => s.TargetIndex).SequenceEqual(reference),
                    "Hyperdash changed across selection boundary.");
                Check(output.PlayableObjects.Skip(7).SequenceEqual(source.PlayableObjects.Skip(7)), "Selection leaked.");
                Check(OsuBeatmapWriter.Serialize(map).Text == output.Text, "Cold and cached results differ.");
            }
        }

        map.BeatmapRandomizer = enabled with { PreserveHyperdashes = false, Distribution = RandomizerDistribution.Binary };
        var loose = OsuBeatmapWriter.Serialize(map);
        if (BeatmapRandomizer.IsAvailable)
            Check(loose.PlayableObjects.Zip(source.PlayableObjects).All(p => Math.Abs(p.First.X - p.Second.X) == 50), "Binary offsets wrong.");
        else
            Check(loose.Text == source.Text && ReferenceEquals(BeatmapRandomizer.Preview(map, map.BeatmapRandomizer, source.PlayableObjects), source.PlayableObjects),
                "Stored settings affected a placement or export.");
        map.Fruits.Insert(0, new() { Id = Id(88), X = 245, TimeMs = 500 });
        Check(OsuBeatmapWriter.Serialize(map).PlayableObjects.Skip(1).SequenceEqual(loose.PlayableObjects), "Insertion rerolled other fruits.");
        map.BeatmapRandomizer = enabled with { Targets = [map.Fruits[2].Id] };
        var second = new MapDocument { DurationMs = 10000 };
        var project = BeatmapProject.FromDocuments([map, second]);
        var saved = ProjectSerializer.Serialize(project);
        var loaded = ProjectSerializer.ReadProject(saved);
        Check(saved.Contains("\"SchemaVersion\": 62") && loaded.Difficulties[0].Document.ContentEquals(map)
            && loaded.Difficulties[1].Document.BeatmapRandomizer is null, "Per-difficulty persistence.");
        var single = ProjectSerializer.Serialize(map);
        Check(single.Contains("\"SchemaVersion\": 61") && ProjectSerializer.Read(single).ContentEquals(map), "Single difficulty persistence.");
        var copy = map.DeepClone(); copy.BeatmapRandomizer!.Targets![0] = Id(985);
        Check(!copy.ContentEquals(map), "Cloned selection aliases source.");
        var lockedMap = map.DeepClone();
        lockedMap.BeatmapRandomizer = null;
        lockedMap.CollaborationEditableRanges = [new(900, 1400)];
        var allowed = lockedMap.DeepClone();
        allowed.BeatmapRandomizer = enabled with { Targets = [allowed.Fruits[2].Id] };
        Check(!CollaborationSectionEditing.ChangesLockedContent(lockedMap, allowed), "Editable selection rejected.");
        allowed.BeatmapRandomizer = enabled;
        Check(CollaborationSectionEditing.ChangesLockedContent(lockedMap, allowed) == BeatmapRandomizer.IsAvailable,
            "Section locks must only account for effective position changes.");
        CheckSliders();
        CheckLegacyDroplets();
    }

    private static void CheckLegacyDroplets()
    {
        var source = OsuBeatmapReader.Read("osu file format v14\n[General]\nMode:2\n[Difficulty]\nSliderMultiplier:1.4\nSliderTickRate:2\n[TimingPoints]\n0,500,4,1,0,100,1,0\n[HitObjects]\n100,192,1000,6,2,L|300:192,2,200,2|4|8,1:0|2:0|3:0,0:0:0:0:\n");
        var slider = source.ImportedSliders.Single();
        slider.DropletMode = SliderDropletMode.Randomize;
        source.RandomizeDropletSeed = 126;
        Check(SliderRepresentationEditing.RefreshLegacyDroplets(source).Success, "Legacy droplet setup failed.");
        var settings = new BeatmapRandomizerSettings { Enabled = true, Strength = 15,
            Distribution = RandomizerDistribution.Binary, PreserveHyperdashes = false };
        var plain = OsuBeatmapWriter.Serialize(source);
        source.BeatmapRandomizer = settings;
        var snapshot = source.DeepClone();
        var output = OsuBeatmapWriter.Serialize(source);
        Check(snapshot.ContentEquals(source) && output.ReadBack.ImportedSliders.Single().OriginalLine!.Contains(",6,2,")
            && output.ReadBack.ImportedSliders.Single().OriginalLine!.Contains("2|4|8"), "Legacy source, flags or samples lost.");
        var differences = output.PlayableObjects.Zip(plain.PlayableObjects, (a, b) => a.X - b.X).ToArray();
        Check(Math.Abs(differences[0]) == (BeatmapRandomizer.IsAvailable ? 15 : 0) && differences.All(d => Math.Abs(d - differences[0]) < .1),
            "Processed Legacy path or droplet offsets were applied twice.");
        source.BeatmapRandomizer = settings with { Sliders = RandomizerSliders.Individual };
        var previous = source.DeepClone();
        source.RandomizeDropletSeed++;
        Check(SliderRepresentationEditing.RefreshLegacyDroplets(source, previous: previous).Success, "Legacy seed refresh failed.");
        previous.BeatmapRandomizer = null;
        var expected = previous.DeepClone();
        expected.RandomizeDropletSeed++;
        Check(SliderRepresentationEditing.RefreshLegacyDroplets(expected, previous: previous).Success, "Reference refresh failed.");
        source.BeatmapRandomizer = null;
        Check(OsuBeatmapWriter.Serialize(source).Text == OsuBeatmapWriter.Serialize(expected).Text,
            "Legacy seed refresh baked the beatmap effect into the source.");
    }

    private static void CheckSliders()
    {
        var map = DropletRandomizationTests.Fixture();
        var f = map.Tracks.Single(); f.Id = Id(11); f.SpanCount = 2;
        f.DropletMode = SliderDropletMode.Randomize;
        var legacy = new ImportedSlider { Id = Id(12), X = 170, Y = 100, TimeMs = 5500, PathType = 'L', PixelLength = 170, SpanCount = 2 };
        legacy.ControlPoints.AddRange([new(170, 100), new(310, 200)]);
        map.ImportedSliders.Add(legacy);
        var stream = new CurveTrack { Id = Id(13), StreamSnapDivisor = 4, Kind = CurveKind.Linear };
        stream.Nodes.AddRange([new() { TimeMs = 7000, X = 200 }, new() { TimeMs = 8000, X = 300 }]);
        map.Tracks.Add(stream);
        map.BananaShowers.Add(new() { TimeMs = 8500, EndTimeMs = 9000 });
        var settings = new BeatmapRandomizerSettings { Enabled = true, Distribution = RandomizerDistribution.Binary,
            PreserveHyperdashes = false, Strength = 17, Seed = 554 };
        foreach (int dropletSeed in new[] { 1337, -324 })
        {
            map.RandomizeDropletSeed = dropletSeed;
            map.BeatmapRandomizer = null;
            var source = OsuBeatmapWriter.Serialize(map);
            foreach (var mode in Enum.GetValues<RandomizerSliders>())
            {
                map.BeatmapRandomizer = settings with { Sliders = mode };
                var copy = map.DeepClone();
                var output = OsuBeatmapWriter.Serialize(map);
                Check(output.ObjectSequenceMatches && output.PlayableObjects.Count == source.PlayableObjects.Count
                    && output.PlayableHardRockObjects.Count == source.PlayableHardRockObjects.Count && copy.ContentEquals(map),
                    "Randomization changed playable structure or wrote back.");
                if (!BeatmapRandomizer.IsAvailable)
                {
                    Check(source.Text == output.Text && source.PlayableObjects.SequenceEqual(output.PlayableObjects),
                        "Inactive settings changed a slider, stream, banana or droplet.");
                    continue;
                }
                var pairs = source.PlayableObjects.Zip(output.PlayableObjects).ToArray();
                Check(pairs.All(p => p.First.Kind == p.Second.Kind && Math.Abs(p.First.TimeMs - p.Second.TimeMs) < .001),
                    "Changed event timing.");
                Check(pairs.Where(p => p.First.Kind == CatchObjectKind.Banana).All(p => p.First == p.Second), "Banana RNG changed.");
                Check(pairs.Where(p => p.First.SourceId == stream.Id).All(p => Math.Abs(p.Second.X - p.First.X) == 17),
                    "Stream did not move per fruit.");
                foreach (var id in new[] { f.Id, legacy.Id })
                {
                    var notes = pairs.Where(p => p.First.SourceId == id).ToArray();
                    if (mode == RandomizerSliders.Ignore)
                        Check(notes.All(p => p.First == p.Second), "Ignored slider changed.");
                    else if (mode == RandomizerSliders.Translate)
                    {
                        double dx = notes[0].Second.X - notes[0].First.X;
                        Check(Math.Abs(dx) == 17 && notes.All(p => Math.Abs(p.Second.X - p.First.X - dx) < .01),
                            "Whole-slider offset lost droplet randomization.");
                    }
                    else
                        Check(notes.Where(p => p.First.Kind != CatchObjectKind.TinyDroplet)
                            .All(p => Math.Abs(Math.Abs(p.Second.X - p.First.X) - 17) < 2),
                            $"Individual slider targets missing for {id}, {dropletSeed}.");
                }
                map.BeatmapRandomizer = settings with { Sliders = mode, PreserveHyperdashes = true };
                var preserved = OsuBeatmapWriter.Serialize(map);
                Check(HyperDashCalculator.GetHyperDashStarts(source.PlayableObjects, map.CircleSize)
                    .SetEquals(HyperDashCalculator.GetHyperDashStarts(preserved.PlayableObjects, map.CircleSize)), "Slider Hyper changed.");
            }
        }
    }

    private static Guid Id(int value) => new(value + 1, 12, 53, 0, 1, 2, 3, 4, 5, 6, 7);
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
}
