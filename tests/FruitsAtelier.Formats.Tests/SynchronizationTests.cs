using FruitsAtelier.Core;

internal static class SynchronizationTests
{
    public static IEnumerable<(string, Action)> Cases()
    {
        yield return ("Sync: stream sound preservation is revalidated after timing choices", () => Run(f =>
        {
            var document = f.Diff.Document; document.Fruits.Clear();
            var track = new CurveTrack { StreamSnapDivisor = 4, SourceOrder = 0 };
            track.Nodes.AddRange([new() { TimeMs = 1000, X = 100 }, new() { TimeMs = 2000, X = 400 }]);
            document.Tracks.Add(track);
            var output = OsuBeatmapWriter.Serialize(document);
            File.WriteAllText(f.Source, output.Text);
            f.Session.Manifest.Difficulties[0].Sync = WorkspaceSynchronization.Capture(f.Source, document, f.Session.Directory,
                output.Text, output.ObjectSources);
            string incoming = output.Text.Replace("0,500,4,1,0,100,1,0", "0,250,4,1,0,100,1,0");
            foreach (string line in WorkspaceSynchronization.ObjectLines(output.Text))
            { var parts = line.Split(','); parts[4] = "2"; incoming = incoming.Replace(line, string.Join(',', parts)); }
            File.WriteAllText(f.Source, incoming);
            var merge = f.Merge();
            string objects = merge.Conflicts.Single(c => c.Key.StartsWith("$objects:")).Key;
            Check(merge.RequiresAuthoringReview(objects) && !merge.HasAutomaticObjectChanges,
                "timing changes leave potentially incompatible stream sounds for explicit object review");
            var choices = merge.Conflicts.ToDictionary(c => c.Key, _ => true);
            var external = WorkspaceSynchronization.Resolve(merge, choices);
            Check(WorkspaceSynchronization.ObjectLines(OsuBeatmapWriter.Serialize(external).Text)
                .SequenceEqual(WorkspaceSynchronization.ObjectLines(incoming)), "explicit external choices retain the nine incoming fruits");
            choices["TimingPoints/"] = false;
            var preserved = WorkspaceSynchronization.Resolve(merge, choices);
            Check(TrackEquals(preserved.Tracks.Single(), track)
                && WorkspaceSynchronization.ObjectLines(OsuBeatmapWriter.Serialize(preserved).Text)
                    .SequenceEqual(WorkspaceSynchronization.ObjectLines(incoming)), "local timing allows exact stream preservation with incoming sounds");
            choices["TimingPoints/"] = true; choices[objects] = false;
            var retained = WorkspaceSynchronization.Resolve(merge, choices);
            Check(retained.Tracks.Single().Id == track.Id && retained.Fruits.Count == 0,
                "retaining FA objects keeps stream authoring when external timing is chosen");
        }));
        yield return ("Sync: automatic stream sounds retain editable authoring and per-event samples", () =>
        {
            foreach (bool uniform in new[] { true, false }) Run(f =>
            {
                var document = f.Diff.Document;
                document.Fruits.Clear();
                var track = new CurveTrack { StreamSnapDivisor = 4, Kind = CurveKind.Bezier, SourceOrder = 0 };
                track.Nodes.AddRange([new() { TimeMs = 1000, X = 100, HandleOut = new(150, 40) },
                    new() { TimeMs = 2000, X = 400, HandleIn = new(-100, -30) }]);
                document.Tracks.Add(track);
                var output = OsuBeatmapWriter.Serialize(document);
                File.WriteAllText(f.Source, output.Text);
                f.Session.Manifest.Difficulties[0].Sync = WorkspaceSynchronization.Capture(f.Source, document, f.Session.Directory,
                    output.Text, output.ObjectSources);
                string incoming = output.Text;
                var lines = WorkspaceSynchronization.ObjectLines(output.Text);
                for (int i = 0; i < lines.Length; i++)
                {
                    var parts = lines[i].Split(',');
                    parts[4] = uniform || i % 2 == 0 ? "2" : "8";
                    if (!uniform) parts[5] = i % 2 == 0 ? "2:3:4:65:" : "0:0:0:0:";
                    incoming = incoming.Replace(lines[i], string.Join(',', parts));
                }
                File.WriteAllText(f.Source, incoming);
                var merge = f.Merge();
                Check(!merge.RequiresResolution, "representable sound edits import automatically");
                var resolved = WorkspaceSynchronization.Resolve(merge, new Dictionary<string, bool>());
                Check(resolved.Tracks.Count == 1 && resolved.Fruits.Count == 0 && TrackEquals(resolved.Tracks[0], track),
                    "automatic sounds preserve stream identity, anchors, handles and settings");
                Check(WorkspaceSynchronization.ObjectLines(OsuBeatmapWriter.Serialize(resolved).Text)
                    .SequenceEqual(WorkspaceSynchronization.ObjectLines(incoming)), "stream event samples reproduce incoming output");
                var reopened = ProjectSerializer.Read(ProjectSerializer.Serialize(resolved, f.Source), f.Source);
                Check(TrackEquals(reopened.Tracks.Single(), track)
                    && WorkspaceSynchronization.ObjectLines(OsuBeatmapWriter.Serialize(reopened).Text)
                        .SequenceEqual(WorkspaceSynchronization.ObjectLines(incoming)), "stream authoring and event samples survive project reload");
            });
        });
        yield return ("Sync: unrepresentable stream samples require review without flattening authoring", () => Run(f =>
        {
            var document = f.Diff.Document;
            document.Fruits.Clear();
            document.BeatLengthMs = document.TimingPoints[0].BeatLengthMs = 1;
            var track = new CurveTrack { StreamSnapDivisor = 4, SourceOrder = 0 };
            track.Nodes.AddRange([new() { TimeMs = 1000, X = 100 }, new() { TimeMs = 1002, X = 400 }]);
            document.Tracks.Add(track);
            var output = OsuBeatmapWriter.Serialize(document);
            File.WriteAllText(f.Source, output.Text);
            f.Session.Manifest.Difficulties[0].Sync = WorkspaceSynchronization.Capture(f.Source, document, f.Session.Directory,
                output.Text, output.ObjectSources);
            string incoming = output.Text;
            var lines = WorkspaceSynchronization.ObjectLines(output.Text);
            Check(lines.GroupBy(line => line.Split(',')[2]).Any(g => g.Count() > 1), "fixture contains stream events sharing a published millisecond");
            for (int i = 0; i < lines.Length; i++)
            {
                var parts = lines[i].Split(','); parts[4] = i % 2 == 0 ? "2" : "8";
                incoming = incoming.Replace(lines[i], string.Join(',', parts));
            }
            File.WriteAllText(f.Source, incoming);
            var merge = f.Merge();
            Check(merge.RequiresResolution && !merge.HasAutomaticObjectChanges,
                "samples that cannot be reproduced independently at one published millisecond remain an explicit conflict");
            var retained = WorkspaceSynchronization.Resolve(merge, merge.Conflicts.ToDictionary(c => c.Key, _ => false));
            Check(TrackEquals(retained.Tracks.Single(), track) && retained.Fruits.Count == 0,
                "retaining FA leaves stream authoring intact after rejected automatic preservation");
        }));
        yield return ("Sync: external sounds and rounded import times merge without losing local edits", () => Run(f =>
        {
            string original = Fixture().Replace("1000,1,0", "1000.75,1,0");
            File.WriteAllText(f.Source, original);
            f.Diff.Document = OsuBeatmapReader.ReadFile(f.Source);
            var entry = f.Session.Manifest.Difficulties[0];
            entry.Sync = WorkspaceSynchronization.Capture(f.Source, f.Diff.Document, f.Session.Directory);
            string incoming = original.Replace("1000.75,1,0", "1001,1,2").Replace("1500,1,0", "1500,1,8");
            File.WriteAllText(f.Source, incoming);
            f.Diff.Document.Fruits[2].X = 220;
            var merge = f.Merge();
            Check(!merge.RequiresResolution, "unrelated local edits do not block external sounds or rounded fractional heads");
            var result = WorkspaceSynchronization.Resolve(merge, new Dictionary<string, bool>());
            var lines = WorkspaceSynchronization.ObjectLines(OsuBeatmapWriter.Serialize(result).Text);
            Check(lines[0].Contains("1001,5,2") && lines[1].Contains("1500,1,8") && result.Fruits.Any(fruit => fruit.X == 220),
                "external sounds and rounded times apply while unrelated local geometry survives");
            Check(WorkspaceSynchronization.CompareWithoutBaseline(f.Diff.Document, merge.External, f.Session.Directory, true).RequiresResolution,
                "without a shared baseline, sounds still require review");
            f.Diff.Document.Fruits[1].OriginalLine = "150,192,1500,1,8,0:0:0:0:";
            Check(!f.Merge().RequiresResolution, "identical sound edits on both sides need no choice");
            f.Diff.Document.Fruits[1].OriginalLine = "150,192,1500,1,0,0:0:0:0:";
            f.Diff.Document.Fruits[0].OriginalLine = "100,192,1000.75,1,4,0:0:0:0:";
            Check(f.Merge().RequiresResolution, "different local and external sounds remain conflicts");
            f.Diff.Document.Fruits[0].OriginalLine = "100,192,1000.75,1,0,0:0:0:0:";
            f.Diff.Document.Fruits[0].X++;
            Check(f.Merge().RequiresResolution, "concurrent local edits to the same object remain conflicts");
            f.Diff.Document = result;
            WorkspaceSynchronization.Accept(f.Session, entry, merge.External, result, true, review: merge, choices: new Dictionary<string, bool>());
            WorkspaceProject.Save(f.Session, f.Session.Project);
            var reopened = WorkspaceProject.Open(f.Session.Directory);
            Check(!WorkspaceSynchronization.Merge(reopened.Manifest.Difficulties[0], reopened.Project.Difficulties[0].Document,
                WorkspaceSynchronization.ReadStable(f.Source), reopened.Directory, true).RequiresResolution,
                "automatic sounds remain accepted after restart");
        }));
        yield return ("Sync: stable timing precision and section reconstruction do not create authoring edits", () => Run(f =>
        {
            string text = Fixture().Replace("0,500,4,1,0,100,1,0", "315,434.7826086956522,4,2,1,50,1,0");
            f.Diff.Document = OsuBeatmapReader.Read(text, f.Source);
            File.WriteAllText(f.Source, text);
            var entry = f.Session.Manifest.Difficulties[0];
            entry.ExportConfirmed = true;
            entry.Sync = WorkspaceSynchronization.Capture(f.Source, f.Diff.Document, f.Session.Directory);
            File.WriteAllText(f.Source, text.Replace("434.7826086956522", "434.782608695652"));
            var merge = f.Merge();
            Check(!merge.RequiresResolution, "Stable numeric formatting needs no timing conflict choice");
            var resolved = WorkspaceSynchronization.Resolve(merge, new Dictionary<string, bool>());
            Check(resolved.TimingPoints[0].BeatLengthMs == 434.782608695652 && resolved.BeatLengthMs == 434.782608695652,
                "Accepted file precision reaches both timing points and the document fallback");
            WorkspaceSynchronization.Accept(f.Session, entry, merge.External, resolved, true);
            var working = resolved.DeepClone();
            working.OriginalSections.Reverse();
            foreach (var section in working.OriginalSections.Where(s => s.Name is "General" or "Metadata" or "Difficulty")) section.Lines.Reverse();
            Check(!WorkspaceSynchronization.HasLocalChanges(entry, working, f.Session.Directory), "Section ordering alone is not a local edit");
            working.Fruits[0].X++;
            Check(WorkspaceSynchronization.HasLocalChanges(entry, working, f.Session.Directory), "Object edits still count");
            working.Fruits[0].X--;
            Set(working, "Tags", "changed");
            Check(WorkspaceSynchronization.HasLocalChanges(entry, working, f.Session.Directory), "Metadata edits still count");
        }));
        yield return ("Sync: independent break choices preserve mixed events across restart", () => Run(f =>
        {
            string original = Fixture().Replace("[HitObjects]", "[Events]\n// Background\n0,0,\"bg.png\",0,0\n// Breaks\n2,5000,6000\n2,9000,10000\n2,13000,14000\n// Storyboard\nSprite,Foreground,Centre,\"sprite.png\",320,240\n F,0,0,500,0,1\n[HitObjects]");
            f.Diff.Document = OsuBeatmapReader.Read(original, f.Source);
            File.WriteAllText(f.Source, original);
            var entry = f.Session.Manifest.Difficulties[0];
            entry.Sync = WorkspaceSynchronization.Capture(f.Source, f.Diff.Document, f.Session.Directory);
            File.WriteAllText(f.Source, original.Replace("5000,6000", "5000,6500").Replace("9000,10000", "9000,11000")
                .Replace("2,13000,14000\n", "").Replace("[HitObjects]", "2,17000,18000\n[HitObjects]").Replace("bg.png", "other.png"));
            var review = f.Merge();
            Check(review.Conflicts.Count == 5, "four break changes and the other event block are independent conflicts");
            var choices = review.Conflicts.ToDictionary(c => c.Key, c => c.Key != "Events/" && !c.Key.StartsWith("Events/break/5000/"));
            Reject(() => WorkspaceSynchronization.Resolve(review, choices.Where(c => !c.Key.StartsWith("Events/break/17000/")).ToDictionary()));
            var result = WorkspaceSynchronization.Resolve(review, choices);
            Check(OsuTimeline.Breaks(result).Select(b => (b.StartMs, b.EndMs)).SequenceEqual(new[] { (5000, 6000), (9000, 11000), (17000, 18000) }), "mixed choices apply edits, deletion and addition independently");
            string events = WorkspaceSynchronization.Fields(result)["Events/"]!;
            Check(events.Contains("// Background\n0,0,\"bg.png\",0,0") && events.Contains(" F,0,0,500,0,1"), "other event source and storyboard indentation survive mixed break choices");
            var noBaseline = WorkspaceSynchronization.CompareWithoutBaseline(f.Diff.Document, review.External, f.Session.Directory, true);
            var native = WorkspaceSynchronization.CompareNativeDifficulty(f.Diff.Document, review.External.Document, f.Source, true);
            foreach (var comparison in new[] { noBaseline, native })
                Check(OsuTimeline.Breaks(WorkspaceSynchronization.Resolve(comparison, comparison.Conflicts.ToDictionary(c => c.Key, c => choices.GetValueOrDefault(c.Key))))
                    .Select(b => (b.StartMs, b.EndMs)).SequenceEqual(OsuTimeline.Breaks(result).Select(b => (b.StartMs, b.EndMs))), "baseline-free and native review support mixed break choices");
            WorkspaceSynchronization.Accept(f.Session, entry, review.External, result, true, review: review, choices: choices);
            f.Diff.Document = result;
            var retained = f.Merge();
            Check(!retained.RequiresResolution && retained.PreviouslyResolved.Contains("Events/break/5000/0") && retained.PreviouslyResolved.Contains("Events/"),
                $"retained break and background choices are recognized independently: local={retained.CanExportLocalChanges}, conflicts={string.Join(',', retained.Conflicts.Select(c => c.Key))}, retained={string.Join(',', retained.PreviouslyResolved)}");
            WorkspaceProject.Save(f.Session, f.Session.Project);
            var reopened = WorkspaceProject.Open(f.Session.Directory);
            Check(!WorkspaceSynchronization.Merge(reopened.Manifest.Difficulties[0], reopened.Project.Difficulties[0].Document,
                WorkspaceSynchronization.ReadStable(f.Source), reopened.Directory, true).RequiresResolution, "mixed event decisions survive project restart");
            File.WriteAllText(f.Source, File.ReadAllText(f.Source).Replace("9000,11000", "9000,11500"));
            var next = f.Merge();
            Check(next.Conflicts.Count(c => !next.PreviouslyResolved.Contains(c.Key)) == 1
                && next.Conflicts.Single(c => !next.PreviouslyResolved.Contains(c.Key)).Key == "Events/break/9000/0", "a later break edit does not reopen retained break or background decisions");
        }));
        yield return ("Sync: playable slider comparison includes droplets and a one pixel tolerance", () => Run(f =>
        {
            string text = Fixture() + "\n100,192,2500,2,0,L|200:292,1,140\n";
            f.Diff.Document = OsuBeatmapReader.Read(text, f.Source);
            File.WriteAllText(f.Source, text);
            f.Session.Manifest.Difficulties[0].Sync = WorkspaceSynchronization.Capture(f.Source, f.Diff.Document, f.Session.Directory);
            foreach (var (path, equal) in new[] { ("L|200:92", true), ("L|201:92", true), ("L|210:92", false) })
            {
                File.WriteAllText(f.Source, text.Replace("L|200:292", path));
                var merge = f.Merge();
                Check(merge.RequiresResolution != equal, "playable comparison distinguishes path representation from actual horizontal changes");
            }
            File.WriteAllText(f.Source, text.Replace("1,140", "1,280"));
            Check(f.Merge().RequiresResolution, "changed duration and nested objects require review");
            File.WriteAllText(f.Source, text.Replace("2500,2,0", "2500,2,8"));
            var soundMerge = f.Merge();
            Check(!soundMerge.RequiresResolution, "external-only object hitsounds import automatically");
            var soundResult = WorkspaceSynchronization.Resolve(soundMerge, new Dictionary<string, bool>());
            Check(WorkspaceSynchronization.ObjectLines(OsuBeatmapWriter.Serialize(soundResult).Text).Any(l => l.Contains("2500,2,8")),
                "automatic resolution applies the external hitsound");
        }));
        yield return ("Sync: timing normalization preserves generated gameplay", () => Run(f =>
        {
            var output = CaptureCurveTiming(f);
            var doc = OsuBeatmapReader.Read(output.Text);
            var before = CatchStreamConverter.Convert(doc).Objects;
            WorkspaceTimingSynchronization.NormalizeDocument(doc);
            var after = CatchStreamConverter.Convert(doc).Objects;
            Check(before.Select(o => (o.Kind, o.TimeMs, o.X)).SequenceEqual(after.Select(o => (o.Kind, o.TimeMs, o.X))), "normalizing imported SV preserves every nested object");
            Check(doc.TimingPoints.All(t => t.Uninherited || t.BeatLengthMs == -100), "green points only carry sound and effects");
            var native = f.Diff.Document.DeepClone();
            var nativeBefore = OsuBeatmapWriter.Serialize(native).Text;
            WorkspaceTimingSynchronization.NormalizeDocument(native);
            Check(nativeBefore == OsuBeatmapWriter.Serialize(native).Text, "normalizing native timing preserves curve conversion");
        }));
        yield return ("Sync: external SV edits update independent Legacy multipliers", () => Run(f =>
        {
            f.Diff.Document = OsuBeatmapReader.Read(Fixture() + "\n100,192,2500,2,0,L|300:192,1,200\n", f.Source);
            var output = OsuBeatmapWriter.Serialize(f.Diff.Document);
            File.WriteAllText(f.Source, output.Text);
            f.Session.Manifest.Difficulties[0].Sync = WorkspaceSynchronization.Capture(f.Source, f.Diff.Document, f.Session.Directory, output.Text, output.ObjectSources);
            File.WriteAllText(f.Source, output.Text.Replace("0,500,4,1,0,100,1,0", "0,500,4,1,0,100,1,0\r\n0,-50,4,1,0,100,0,0"));
            var merge = f.Merge();
            var resolved = WorkspaceSynchronization.Resolve(merge, merge.Conflicts.ToDictionary(c => c.Key, _ => true));
            Check(resolved.ImportedSliders.Single().SliderVelocityMultiplier == 2
                && OsuBeatmapWriter.Serialize(resolved).ObjectSequenceMatches, "Accepted external green SV did not update the Legacy object's own SV");
        }));
        yield return ("Sync: timing sound choice does not accept an external slider velocity", () => Run(f =>
        {
            f.Diff.Document = OsuBeatmapReader.Read(Fixture() + "\n100,192,2500,2,0,L|300:192,1,200\n", f.Source);
            var output = OsuBeatmapWriter.Serialize(f.Diff.Document);
            File.WriteAllText(f.Source, output.Text);
            f.Session.Manifest.Difficulties[0].Sync = WorkspaceSynchronization.Capture(f.Source, f.Diff.Document, f.Session.Directory, output.Text, output.ObjectSources);
            File.WriteAllText(f.Source, output.Text.Replace("0,500,4,1,0,100,1,0", "0,500,4,1,0,100,1,0\r\n0,-50,4,1,0,70,0,0"));
            var merge = f.Merge();
            Check(merge.Conflicts.Any(c => c.Key == "TimingPoints/") && merge.Conflicts.Any(c => c.Key.StartsWith("$objects:")), "sound and playable duration are separate conflicts");
            var resolved = WorkspaceSynchronization.Resolve(merge, merge.Conflicts.ToDictionary(c => c.Key, c => c.Key == "TimingPoints/"));
            Check(resolved.ImportedSliders.Single().SliderVelocityMultiplier == 1 && resolved.TimingPoints.Last().Volume == 70,
                "accepting sound timing preserves the selected local slider SV");
        }));
        yield return ("Sync: legacy associations require explicit export consent before automatic publication", () => Run(f =>
        {
            var entry = f.Session.Manifest.Difficulties[0];
            entry.ExportTarget = f.Source; entry.ExportHash = WorkspaceProject.Hash(f.Source);
            WorkspaceProject.Save(f.Session, f.Session.Project);
            string path = Path.Combine(f.Session.Directory, WorkspaceProject.ManifestName);
            var manifest = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!;
            manifest["Difficulties"]![0]!.AsObject().Remove("ExportConfirmed");
            File.WriteAllText(path, manifest.ToJsonString());
            f.Session = WorkspaceProject.Open(f.Session.Directory);
            entry = f.Session.Manifest.Difficulties[0];
            Check(!entry.ExportConfirmed && !WorkspaceProject.SnapshotManifest(f.Session.Manifest).Difficulties[0].ExportConfirmed,
                "legacy export target and hash do not imply consent");
            string original = File.ReadAllText(f.Source);
            f.Diff.Document.Fruits[0].X++;
            var merge = f.Merge();
            Check(!merge.CanExportLocalChanges && !merge.RequiresResolution, "unconfirmed local edits remain available for explicit export");
            Reject(() => WorkspaceSynchronization.PlanLocalChanges(f.Session, entry, merge));
            Check(File.ReadAllText(f.Source) == original, "rejected automatic export preserves source bytes");
            var plan = WorkspaceExport.Plan(f.Session, f.Diff, f.Songs, true, f.Diff.Name, true);
            string receipt = WorkspaceExportRecovery.Prepare(f.Session, f.Session.Project, plan, entry.Id);
            WorkspaceExport.Commit(f.Session, plan);
            WorkspaceExportRecovery.Recover(f.Session.Directory);
            f.Session = WorkspaceProject.Open(f.Session.Directory);
            Check(f.Session.Manifest.Difficulties[0].ExportConfirmed, "confirmed overwrite survives recovery and restart");
            f.Diff.Document.Fruits[0].X++;
            Check(f.Merge().CanExportLocalChanges, "subsequent local edits can automatically publish");
            WorkspaceExportRecovery.Complete(receipt);
        }));
        yield return ("Sync: General SampleSet differences require no review", () =>
        {
            foreach (string? value in new string?[] { "None", "Normal", "Soft", "Drum", null }) Run(f =>
            {
                SongSetup.Set(f.Diff.Document, "General", "SampleSet", "Soft");
                var output = OsuBeatmapWriter.Serialize(f.Diff.Document);
                File.WriteAllText(f.Source, output.Text);
                var entry = f.Session.Manifest.Difficulties[0];
                entry.Sync = WorkspaceSynchronization.Capture(f.Source, f.Diff.Document, f.Session.Directory, output.Text, output.ObjectSources);
                entry.Sync.LocalOverrides.Add("General/SampleSet");
                string externalText = value is null ? output.Text.Replace("SampleSet:Soft", "")
                    : output.Text.Replace("SampleSet:Soft", "SampleSet:" + value);
                File.WriteAllText(f.Source, externalText);
                var candidate = WorkspaceSynchronization.ReadStable(f.Source);
                Check(!WorkspaceSynchronization.HasFieldDifferences(f.Diff.Document, candidate.Document), "SampleSet alone is not a field difference");
                foreach (var merge in new[] { f.Merge(), WorkspaceSynchronization.CompareWithoutBaseline(f.Diff.Document, candidate, f.Session.Directory, true) })
                {
                    Check(!merge.RequiresResolution && merge.Conflicts.Count == 0, "SampleSet needs no choice with or without a baseline or retained override");
                    var resolved = WorkspaceSynchronization.Resolve(merge, new Dictionary<string, bool>());
                    Check(OsuBeatmapReader.Setting(resolved, "General", "SampleSet") == "Soft", "ignored field preserves the local setting");
                }
                candidate.Document.TimingPoints[0].SampleSet = 3;
                Check(WorkspaceSynchronization.HasFieldDifferences(f.Diff.Document, candidate.Document), "timing sample-bank changes remain reviewable");
            });
        });
        yield return ("Sync: metadata saves rename linked files without adding difficulties", () =>
        {
            foreach (string key in new[] { "Artist", "Title", "Creator", "Version" })
            foreach (bool automatic in new[] { false, true }) Run(f =>
            {
                string original = f.Source;
                Set(f.Diff.Document, key, "Changed value");
                if (key == "Version") f.Diff.Name = "Changed value";
                var entry = f.Session.Manifest.Difficulties.Single();
                var plan = automatic ? WorkspaceSynchronization.PlanLocalChanges(f.Session, entry, f.Merge())
                    : WorkspaceExport.Plan(f.Session, f.Diff, f.Songs, true, "", true);
                string expected = Path.Combine(f.Set, WorkspaceProject.DifficultyFileName(f.Diff.Document, f.Diff.Name, ".osu"));
                Check(plan.Target == expected && plan.ExistingTarget == original, "metadata determines the new filename");
                WorkspaceExport.Commit(f.Session, plan);
                WorkspaceProject.Save(f.Session, f.Session.Project);
                f.Session = WorkspaceProject.Open(f.Session.Directory);
                Check(!File.Exists(original) && Directory.GetFiles(f.Set, "*.osu").Single() == expected, "old file is replaced by one renamed file");
                Check(entry.Source == expected && entry.ExportTarget == expected && entry.Sync!.Path == expected, "all associations follow the rename");
                Check(f.Scan().Additions.Count == 0 && f.Scan().Difficulties.Single().State == WorkspaceSyncState.Current, "restart discovers one current difficulty");
                Check(!f.Merge().RequiresResolution && (!automatic || !f.Merge().CanExportLocalChanges), "renaming preserves the resolved authoring baseline");
            });
        });
        yield return ("Sync: metadata filenames sanitize characters and preserve case changes", () => Run(f =>
        {
            foreach (string title in new[] { "New: / Title?", "new: / title?" })
            {
                Set(f.Diff.Document, "Title", title);
                var plan = WorkspaceSynchronization.PlanLocalChanges(f.Session, f.Session.Manifest.Difficulties[0], f.Merge());
                WorkspaceExport.Commit(f.Session, plan);
                Check(Directory.GetFiles(f.Set, "*.osu").Single() == plan.Target, "one file retains the requested filename casing");
                Check(Path.GetFileName(plan.Target) == WorkspaceProject.DifficultyFileName(f.Diff.Document, f.Diff.Name, ".osu"), "cross-platform filename sanitization");
            }
        }));
        yield return ("Sync: metadata filename collisions and stale writes preserve existing files", () =>
        {
            foreach (bool collisionBeforePlan in new[] { false, true }) Run(f =>
            {
                string original = File.ReadAllText(f.Source);
                Set(f.Diff.Document, "Version", "Changed"); f.Diff.Name = "Changed";
                string target = Path.Combine(f.Set, WorkspaceProject.DifficultyFileName(f.Diff.Document, "Changed", ".osu"));
                if (collisionBeforePlan) File.WriteAllText(target, "other difficulty");
                if (collisionBeforePlan) Reject(() => WorkspaceSynchronization.PlanLocalChanges(f.Session, f.Session.Manifest.Difficulties[0], f.Merge()));
                else
                {
                    var plan = WorkspaceSynchronization.PlanLocalChanges(f.Session, f.Session.Manifest.Difficulties[0], f.Merge());
                    File.WriteAllText(target, "other difficulty");
                    Reject(() => WorkspaceExport.Commit(f.Session, plan));
                }
                Check(File.ReadAllText(f.Source) == original && File.ReadAllText(target) == "other difficulty", "collision preserves both files");
            });
            Run(f =>
            {
                Set(f.Diff.Document, "Title", "Changed");
                var plan = WorkspaceSynchronization.PlanLocalChanges(f.Session, f.Session.Manifest.Difficulties[0], f.Merge());
                File.AppendAllText(f.Source, "\n// external edit");
                string changed = File.ReadAllText(f.Source);
                Reject(() => WorkspaceExport.Commit(f.Session, plan));
                Check(File.ReadAllText(f.Source) == changed && !File.Exists(plan.Target), "stale source is not renamed");
            });
        });
        yield return ("Sync: interrupted metadata rename completes on recovery", () => Run(f =>
        {
            string original = f.Source;
            Set(f.Diff.Document, "Title", "Changed");
            var plan = WorkspaceSynchronization.PlanLocalChanges(f.Session, f.Session.Manifest.Difficulties[0], f.Merge());
            WorkspaceExportRecovery.Prepare(f.Session, f.Session.Project, plan, f.Diff.Id);
            File.WriteAllText(original, plan.Output.Text, new System.Text.UTF8Encoding(false));
            f.Session = WorkspaceProject.Open(f.Session.Directory);
            Check(!File.Exists(original) && File.Exists(plan.Target), "recovery finishes the pending rename");
            Check(f.Session.Manifest.Difficulties.Single().Source == plan.Target && f.Scan().Additions.Count == 0, "recovery retains one owner");
        }));
        yield return ("Sync: FA content writes back against the resolved external version", () => Run(f =>
        {
            f.Diff.Document.Fruits.Add(new() { TimeMs = 14000, X = 300 });
            OsuTimeline.AddBreak(f.Diff.Document, 4000, 10000);
            OsuTimeline.AddBookmark(f.Diff.Document, 5000);
            f.Diff.Document.TimingPoints.Add(new TimingPoint { TimeMs = 500, BeatLengthMs = -100, Uninherited = false });
            void Synchronize()
            {
                var entry = f.Session.Manifest.Difficulties[0];
                var merge = f.Merge();
                Check(!merge.RequiresResolution && merge.CanExportLocalChanges, "FA changes need no choice");
                var plan = WorkspaceSynchronization.PlanLocalChanges(f.Session, entry, merge);
                string receipt = WorkspaceExportRecovery.Prepare(f.Session, f.Session.Project, plan, entry.Id);
                WorkspaceExport.Commit(f.Session, plan);
                WorkspaceProject.Save(f.Session, f.Session.Project);
                WorkspaceExportRecovery.Complete(receipt);
                Check(!f.Merge().RequiresResolution && !f.Merge().CanExportLocalChanges, "write advances the baseline");
                Check(WorkspaceSynchronization.ObjectLines(File.ReadAllText(f.Source)).SequenceEqual(
                    WorkspaceSynchronization.ObjectLines(OsuBeatmapWriter.Serialize(f.Diff.Document).Text)), "notes match the complete FA export");
            }
            Synchronize();
            var history = new EditorHistory(f.Diff.Document);
            history.Begin("note in break");
            history.Document.Fruits.Add(new Fruit { TimeMs = 7000, X = 200 });
            history.Commit(); f.Diff.Document = history.Document;
            Check(OsuTimeline.Breaks(f.Diff.Document).Count == 2, "note splits the break");
            Synchronize();
            history.Undo(); f.Diff.Document = history.Document; Synchronize();
            Check(OsuTimeline.Breaks(OsuBeatmapReader.ReadFile(f.Source)).Single() == new BreakPeriod(4000, 10000), "undo writes back the restored break");
            history.Redo(); f.Diff.Document = history.Document; Synchronize();
            File.WriteAllText(f.Source, File.ReadAllText(f.Source).Replace("2,4000,", "2,4100,"));
            Check(f.Merge().RequiresResolution, "external break edits remain reviewable");
        }));
        yield return ("Sync: automatic export keeps curves and generated SV together", () => Run(f =>
        {
            var track = new CurveTrack(); track.Nodes.AddRange([new() { TimeMs = 3000, X = 100 }, new() { TimeMs = 3500, X = 400 }]);
            f.Diff.Document.Tracks.Add(track);
            f.Diff.Document.TimingPoints.Add(new TimingPoint { TimeMs = 500, BeatLengthMs = -100, Uninherited = false });
            var merge = f.Merge();
            var plan = WorkspaceSynchronization.PlanLocalChanges(f.Session, f.Session.Manifest.Difficulties[0], merge);
            WorkspaceExport.Commit(f.Session, plan);
            var exported = OsuBeatmapReader.ReadFile(f.Source);
            Check(exported.ImportedSliders.Count == 1 && exported.TimingPoints.Any(t => t.TimeMs == 3000), "curve and its generated SV are written together");
            Check(!f.Merge().RequiresResolution && !f.Merge().CanExportLocalChanges, "export advances both baselines");
        }));
        yield return ("Sync: local break write rejects an external save after comparison", () => Run(f =>
        {
            OsuTimeline.AddBreak(f.Diff.Document, 4000, 10000);
            var merge = f.Merge();
            var plan = WorkspaceSynchronization.PlanLocalChanges(f.Session, f.Session.Manifest.Difficulties[0], merge);
            string changed = File.ReadAllText(f.Source).Replace("Title:Title", "Title:external");
            File.WriteAllText(f.Source, changed);
            bool rejected = false;
            try { WorkspaceExport.Commit(f.Session, plan); }
            catch (IOException) { rejected = true; }
            Check(rejected && File.ReadAllText(f.Source) == changed, "stale write preserves external bytes");
        }));
        yield return ("Sync: a new FA break edit writes back after a retained decision", () => Run(f =>
        {
            File.WriteAllText(f.Source, Fixture().Replace("[HitObjects]", "[Events]\n2,4000,10000\n[HitObjects]"));
            var merge = f.Merge();
            var choices = merge.Conflicts.ToDictionary(c => c.Key, _ => false);
            WorkspaceSynchronization.Accept(f.Session, f.Session.Manifest.Difficulties[0], merge.External, f.Diff.Document, true, review: merge, choices: choices);
            Check(!f.Merge().RequiresResolution && !f.Merge().CanExportLocalChanges, "unchanged retained choice stays pending");
            OsuTimeline.AddBreak(f.Diff.Document, 5000, 9000);
            merge = f.Merge();
            Check(!merge.RequiresResolution && merge.CanExportLocalChanges, "new FA edit replaces the retained difference");
            WorkspaceExport.Commit(f.Session, WorkspaceSynchronization.PlanLocalChanges(f.Session, f.Session.Manifest.Difficulties[0], merge));
            Check(OsuTimeline.Breaks(OsuBeatmapReader.ReadFile(f.Source)).Single() == new BreakPeriod(5000, 9000), "new break is written");
        }));
        yield return ("Sync: uniform timing offset has one summary and keeps generated SV derived", () => Run(f =>
        {
            var output = CaptureCurveTiming(f);
            var shifted = output.ReadBack.DeepClone();
            foreach (var point in shifted.TimingPoints) point.TimeMs += 12;
            foreach (var slider in shifted.ImportedSliders) slider.SliderVelocityMultiplier = null;
            LegacySliderVelocityEditing.Capture(shifted);
            string external = OsuBeatmapWriter.Serialize(shifted).Text;
            File.WriteAllText(f.Source, external);
            var merge = f.Merge();
            var conflict = merge.Conflicts.Single(c => c.Key == "TimingPoints/");
            Check(conflict.External.StartsWith("12,500,"), "shifted red timing is reviewed without generated SV");
            var choices = merge.Conflicts.ToDictionary(c => c.Key, c => c.Key == "TimingPoints/");
            var resolved = WorkspaceSynchronization.Resolve(merge, choices);
            Check(resolved.TimingPoints.Count == WorkspaceTimingSynchronization.Normalize(f.Diff.Document.TimingPoints).Count
                && resolved.TimingPoints.Zip(WorkspaceTimingSynchronization.Normalize(f.Diff.Document.TimingPoints)).All(pair => pair.First.TimeMs == pair.Second.TimeMs + 12
                    && pair.First.BeatLengthMs == pair.Second.BeatLengthMs), "only authored timing moves; generated SV is not imported");
            choices["TimingPoints/"] = false;
            Check(TimingValues(WorkspaceSynchronization.Resolve(merge, choices).TimingPoints) == TimingValues(WorkspaceTimingSynchronization.Normalize(f.Diff.Document.TimingPoints)), "FA choice keeps normalized timing exact");
            shifted.TimingPoints.Add(new TimingPoint { TimeMs = 6000, BeatLengthMs = -50, Uninherited = false, Volume = 70 });
            File.WriteAllText(f.Source, OsuBeatmapWriter.Serialize(shifted).Text);
            conflict = f.Merge().Conflicts.Single(c => c.Key == "TimingPoints/");
            Check(conflict.External.Contains("6000,-100") && conflict.External.Contains(",70,"), "sound edits remain visible beside the offset without SV");
        }));
        yield return ("Sync: sound and combo edits retain exact editable curve handles", () => Run(f =>
        {
            CaptureCurveTiming(f);
            var track = f.Diff.Document.Tracks[0];
            track.Kind = CurveKind.Bezier;
            track.Nodes[0].HandleOut = new(80, 40); track.Nodes[1].HandleIn = new(-80, -20);
            var output = OsuBeatmapWriter.Serialize(f.Diff.Document);
            File.WriteAllText(f.Source, output.Text);
            f.Session.Manifest.Difficulties[0].Sync = WorkspaceSynchronization.Capture(f.Source, f.Diff.Document, f.Session.Directory,
                output.Text, output.ObjectSources);
            var lines = WorkspaceSynchronization.ObjectLines(output.Text);
            int index = output.ObjectSources.ToList().IndexOf(track.Id);
            string originalLine = output.ReadBack.ImportedSliders.Single(s => s.SourceOrder == index).OriginalLine!;
            var parts = originalLine.Split(',');
            Array.Resize(ref parts, 11);
            parts[3] = "6"; parts[4] = "8"; parts[8] = "8|2"; parts[9] = "2:3|3:2"; parts[10] = "2:3:0:0:";
            string edited = string.Join(',', parts);
            File.WriteAllText(f.Source, output.Text.Replace(originalLine, edited));
            var merge = f.Merge();
            var choices = merge.Conflicts.ToDictionary(c => c.Key, _ => true);
            foreach (var resolved in new[] { WorkspaceSynchronization.Resolve(merge, choices), WorkspaceSynchronization.ResolveExternal(merge) })
            {
                var retained = resolved.Tracks.Single(t => t.Id == track.Id);
                Check(retained.Nodes.Select(n => (n.Id, n.TimeMs, n.X, n.HandleIn, n.HandleOut))
                    .SequenceEqual(track.Nodes.Select(n => (n.Id, n.TimeMs, n.X, n.HandleIn, n.HandleOut))), "anchors and handles stay exact");
                Check(retained.OriginalLine!.Split(',').Skip(8).SequenceEqual(parts.Skip(8)) && ObjectFlags.NewCombo(resolved, track.Id)
                    && ObjectFlags.Sounds(resolved, track.Id).SequenceEqual(new[] { 8, 2 }), "external flags and sample fields are applied");
                Check(WorkspaceSynchronization.ObjectLines(OsuBeatmapWriter.Serialize(resolved).Text).SequenceEqual(WorkspaceSynchronization.ObjectLines(merge.External.Text)),
                    "export reproduces the accepted external attributes");
                var saved = ProjectSerializer.Read(ProjectSerializer.Serialize(resolved, f.Source), f.Source);
                Check(saved.Tracks.Single(t => t.Id == track.Id).Nodes[0].HandleOut == track.Nodes[0].HandleOut, "project round trip retains handles");
            }
            parts[5] = "L|300:192";
            File.WriteAllText(f.Source, output.Text.Replace(originalLine, string.Join(',', parts)));
            merge = f.Merge();
            Check(WorkspaceSynchronization.Resolve(merge, merge.Conflicts.ToDictionary(c => c.Key, _ => true)).Tracks.All(t => t.Id != track.Id),
                "changed geometry imports the external slider");
        }));
        yield return ("Sync: base SV overrides retain authoring and review the actual exported value", () => Run(f =>
        {
            var document = f.Diff.Document;
            document.OverrideSliderMultiplier = true; SliderMultiplierEditing.Apply(document, 1.3);
            double authoringMultiplier = document.SliderMultiplier;
            var output = OsuBeatmapWriter.Serialize(document);
            File.WriteAllText(f.Source, output.Text);
            f.Session.Manifest.Difficulties[0].Sync = WorkspaceSynchronization.Capture(f.Source, document, f.Session.Directory,
                output.Text, output.ObjectSources);
            var merge = f.Merge();
            Check(!merge.RequiresResolution, "Unchanged override export has no synchronization conflict");
            var retained = WorkspaceSynchronization.Resolve(merge, new Dictionary<string, bool>());
            Check(retained.SliderMultiplier == authoringMultiplier && retained.SliderMultiplierOverride == 1.3,
                "Keeping the exported value retains the independent authoring base");
            SliderMultiplierEditing.Apply(document, 1.5);
            File.WriteAllText(f.Source, output.Text.Replace("SliderMultiplier:1.3", "SliderMultiplier:1.2"));
            merge = f.Merge();
            Check(merge.Conflicts.Any(c => c.Key == "Difficulty/SliderMultiplier" && c.Local == "1.5" && c.External == "1.2"),
                "Concurrent SV edits review actual local and external values");
            var choices = merge.Conflicts.ToDictionary(c => c.Key, _ => false);
            retained = WorkspaceSynchronization.Resolve(merge, choices);
            Check(retained.SliderMultiplierOverride == 1.5 && retained.SliderMultiplier == authoringMultiplier,
                "Choosing FA retains the confirmed override");
        }));
        yield return ("Sync: sound timing additions edits and deletions exclude generated SV", () => Run(f =>
        {
            var output = CaptureCurveTiming(f);
            var original = f.Diff.Document.DeepClone();
            string green = "500,-50,4,1,0,70,0,1";
            string external = output.Text.Replace("0,500,4,1,0,100,1,0", "0,500,4,1,0,100,1,0\r\n" + green);
            foreach (string version in new[] { external, external.Replace(",70,", ",80,"), output.Text })
            {
                File.WriteAllText(f.Source, version);
                var merge = f.Merge();
                Check(merge.Conflicts.All(c => c.Key == "TimingPoints/"), "sound changes are reviewed only in Timing");
                var choices = merge.Conflicts.ToDictionary(c => c.Key, _ => true);
                var resolved = WorkspaceSynchronization.Resolve(merge, choices);
                Check(TimingValues(resolved.TimingPoints) == TimingValues(WorkspaceTimingSynchronization.Normalize(merge.External.Document.TimingPoints)),
                    "accepted timing contains only effective sound and red timing changes");
                Check(resolved.Tracks.Select(t => t.Id).SequenceEqual(original.Tracks.Select(t => t.Id)), "timing edits preserve native curves");
                WorkspaceSynchronization.Accept(f.Session, f.Session.Manifest.Difficulties[0], merge.External, resolved, true, review: merge, choices: choices);
                f.Diff.Document = resolved;
                WorkspaceProject.Save(f.Session, f.Session.Project);
                f.Session = WorkspaceProject.Open(f.Session.Directory);
                Check(!f.Merge().RequiresResolution, "accepted sound timing stays resolved after reopen");
            }
        }));
        yield return ("Sync: baseline-free timing choice preserves curves and sound changes", () => Run(f =>
        {
            var output = CaptureCurveTiming(f);
            string external = output.Text.Replace("0,500,4,1,0,100,1,0", "0,500,4,1,0,100,1,0\r\n500,-50,4,2,2,70,0,1");
            File.WriteAllText(f.Source, external);
            var merge = WorkspaceSynchronization.CompareWithoutBaseline(f.Diff.Document, WorkspaceSynchronization.ReadStable(f.Source), f.Session.Directory, true);
            Check(merge.Conflicts.Count == 1 && merge.Conflicts[0].Key == "TimingPoints/", "one timing conflict without slider geometry noise");
            var kept = WorkspaceSynchronization.Resolve(merge, new Dictionary<string, bool> { ["TimingPoints/"] = false });
            Check(TimingValues(kept.TimingPoints) == TimingValues(WorkspaceTimingSynchronization.Normalize(f.Diff.Document.TimingPoints)), "FA choice retains normalized local timing");
            var incoming = WorkspaceSynchronization.Resolve(merge, new Dictionary<string, bool> { ["TimingPoints/"] = true });
            Check(TimingValues(incoming.TimingPoints) == TimingValues(WorkspaceTimingSynchronization.Normalize(merge.External.Document.TimingPoints)), "osu choice retains all sound transitions");
        }));
        yield return ("Sync: osu save rewrites do not conflict with storyboard settings", () => Run(f =>
        {
            string before = Fixture().Replace("Mode:2", "Mode:2\nWidescreenStoryboard:0")
                .Replace("[TimingPoints]", "[Events]\n//Background\n0,0,\"bg.jpg\",0,0\n//Break Periods\n//Storyboard\nSprite,Foreground,Centre,\"sprite.png\",320,240\n F,0,0,500,0,1\n2,2100,2900\n[TimingPoints]")
                .Replace("0,500,4,1,0,100,1,0", "0,413.793103448276,4,1,0,100,1,0\n1000,-76.25857146343249,4,1,0,100,0,0")
                .Replace("100,192,1000,1,0", "100,192,1000.82758620691,1,0")
                .Replace("150,192,1500,1,0,0:0:0:0:", "256,192,1500.7,8,0,2000.9,0:0:0:0:")
                .Replace("200,192,2000,1,0", "200,192,3000,1,0");
            File.WriteAllText(f.Source, before);
            f.Diff.Document = OsuBeatmapReader.ReadFile(f.Source);
            f.Session.Manifest.Difficulties[0].Sync = WorkspaceSynchronization.Capture(f.Source, f.Diff.Document, f.Session.Directory);
            string saved = before.Replace("WidescreenStoryboard:0", "WidescreenStoryboard:1")
                .Replace("//Break Periods", "//Break Periods\nBreak,2100,2900")
                .Replace("2,2100,2900\n[TimingPoints]", "\n[TimingPoints]")
                .Replace("-76.25857146343249", "-76.2585714634325")
                .Replace("1000.82758620691,1", "1000,5")
                .Replace("1500.7,8,0,2000.9", "1500,8,0,2000")
                .Replace("200,192,3000,1", "200,192,3000,5");
            File.WriteAllText(f.Source, saved);
            var merge = f.Merge();
            Check(merge.Conflicts.Select(c => c.Key).SequenceEqual(["General/WidescreenStoryboard"]), "only the changed storyboard setting needs review");
            var resolved = WorkspaceSynchronization.Resolve(merge, new Dictionary<string, bool> { ["General/WidescreenStoryboard"] = true });
            Check(resolved.Fruits[0].TimeMs == f.Diff.Document.Fruits[0].TimeMs
                && resolved.TimingPoints.Single().BeatLengthMs == f.Diff.Document.TimingPoints[0].BeatLengthMs,
                "comparison does not round authoring values");
            Check(resolved.OriginalSections.Single(s => s.Name == "Events").Lines.SequenceEqual(
                f.Diff.Document.OriginalSections.Single(s => s.Name == "Events").Lines), "comparison preserves event source text");
            WorkspaceSynchronization.Accept(f.Session, f.Session.Manifest.Difficulties[0], merge.External, resolved, true,
                review: merge, choices: new Dictionary<string, bool> { ["General/WidescreenStoryboard"] = true });
            f.Diff.Document = resolved;
            Check(!f.Merge().RequiresResolution && f.Session.Manifest.Difficulties[0].Sync!.LocalOverrides.Count == 0,
                "save rewrites do not become pending local overrides");
            Check(!WorkspaceSynchronization.CompareWithoutBaseline(resolved, WorkspaceSynchronization.ReadStable(f.Source), f.Session.Directory, true).RequiresResolution,
                "baseline-free comparison uses the same save semantics");
            foreach (var (text, key) in new[] {
                (saved.Replace("Break,2100,2900", "Break,2101,2900"), "Events/"),
                (saved.Replace(" F,0,0,500,0,1", " F,0,0,501,0,1"), "Events/"),
                (saved.Replace("//Background", "Video,0,\"movie.mp4\"\n//Background"), "Events/"),
                (saved.Replace("1000,5", "1001,5"), "$objects:"),
                (saved.Replace("1500,8,0,2000", "1500,8,0,2001"), "$objects:"),
                (saved.Replace("1000,5,0", "1000,21,0"), "$objects:") })
            {
                File.WriteAllText(f.Source, text);
                Check(f.Merge().Conflicts.Any(c => c.Key.StartsWith(key)), "real edit stays visible: " + key);
            }
        }));
        yield return ("Sync: TimelineZoom follows osu without conflicts or local overrides", () => Run(f =>
        {
            string before = Fixture().Replace("[Metadata]", "[Editor]\nTimelineZoom:1\nBookmarks:100\n[Metadata]");
            File.WriteAllText(f.Source, before);
            f.Diff.Document = OsuBeatmapReader.ReadFile(f.Source);
            var entry = f.Session.Manifest.Difficulties[0];
            entry.Sync = WorkspaceSynchronization.Capture(f.Source, f.Diff.Document, f.Session.Directory);
            entry.Sync.LocalOverrides.Add("Editor/TimelineZoom");
            foreach (string? zoom in new string?[] { "3.899998", null, "1.5" })
            {
                File.WriteAllText(f.Source, before.Replace("TimelineZoom:1\n", zoom is null ? "" : "TimelineZoom:" + zoom + "\n"));
                var merge = f.Merge();
                Check(!merge.RequiresResolution, "osu-only zoom must not require review");
                var resolved = WorkspaceSynchronization.Resolve(merge, new Dictionary<string, bool>());
                Check(OsuBeatmapReader.Setting(resolved, "Editor", "TimelineZoom") == zoom, "latest external zoom is preserved, including removal");
                Check(!WorkspaceSynchronization.HasFieldDifferences(f.Diff.Document, merge.External.Document), "zoom is not an authored field difference");
                var noBaseline = WorkspaceSynchronization.CompareWithoutBaseline(f.Diff.Document, merge.External, f.Session.Directory, true);
                Check(!noBaseline.RequiresResolution && OsuBeatmapReader.Setting(WorkspaceSynchronization.Resolve(noBaseline,
                    new Dictionary<string, bool>()), "Editor", "TimelineZoom") == zoom, "baseline-free comparison also follows external zoom");
                WorkspaceSynchronization.Accept(f.Session, entry, merge.External, resolved, true);
                f.Diff.Document = resolved;
                Check(!entry.Sync!.LocalOverrides.Contains("Editor/TimelineZoom"), "obsolete zoom override is retired");
            }
            File.WriteAllText(f.Source, File.ReadAllText(f.Source).Replace("Bookmarks:100", "Bookmarks:200"));
            Check(f.Merge().Conflicts.Any(c => c.Key == "Editor/Bookmarks"), "editable Editor fields still need review");
        }));
        yield return ("Sync: legacy fractional break recovery survives osu save rewrites", () => Run(f =>
        {
            var map = f.Diff.Document;
            map.ApproachRate = 9.8; map.DurationMs = 260000;
            var track = new CurveTrack { Kind = CurveKind.Linear };
            track.Nodes.AddRange([new() { TimeMs = 236719, X = 100 }, new() { TimeMs = 246904.67639257296, X = 400 }]);
            map.Tracks.Add(track); map.Fruits.Add(new() { TimeMs = 257090.35278514592, X = 200 });
            map.OriginalSections.Add(new OsuSection { Name = "Events", Lines = {
                "//Background and Video events", "0,0,\"background.jpg\",0,0", "//Break Periods",
                "//Storyboard Layer 0 (Background)", "Sprite,Foreground,Centre,\"sprite.png\",320,240", " F,0,0,500,0,1",
                "//Storyboard Sound Samples", "", "2,54850,57406", "2,247105,256536" } });
            var output = OsuBeatmapWriter.Serialize(map);
            File.WriteAllText(f.Source, output.Text);
            var entry = f.Session.Manifest.Difficulties[0];
            entry.Sync = WorkspaceSynchronization.Capture(f.Source, map, f.Session.Directory, output.Text, output.ObjectSources);
            entry.Sync.LocalOverrides.Add("Events/");
            string saved = output.Text.Replace("\r", "").Replace("//Break Periods", "//Break Periods\n2,54850,57406\n2,247104,256536")
                .Replace("\n2,54850,57406\n2,247105,256536", "");
            File.WriteAllText(f.Source, saved);
            var merge = f.Merge();
            Check(!merge.RequiresResolution && merge.Conflicts.Count == 0, "fractional recovery and section layout rewrites need no review");
            Check(!WorkspaceSynchronization.HasFieldDifferences(output.ReadBack, merge.External.Document), "same save semantics apply to field detection");
            Check(!WorkspaceSynchronization.CompareWithoutBaseline(map, merge.External, f.Session.Directory, true).RequiresResolution,
                "legacy boundary also compares correctly without a baseline");
            var resolved = WorkspaceSynchronization.Resolve(merge, new Dictionary<string, bool>());
            Check(new MapDocument { Tracks = { resolved.Tracks.Single() } }.ContentEquals(new MapDocument { Tracks = { track } }),
                "comparison retains fractional authored controls");
            WorkspaceSynchronization.Accept(f.Session, entry, merge.External, resolved, true);
            f.Diff.Document = resolved;
            Check(!entry.Sync!.LocalOverrides.Contains("Events/"), "legacy recovery is not a pending local override");
            WorkspaceProject.Save(f.Session, f.Session.Project);
            var reopened = WorkspaceProject.Open(f.Session.Directory);
            Check(!WorkspaceSynchronization.Merge(reopened.Manifest.Difficulties[0], reopened.Project.Difficulties[0].Document,
                WorkspaceSynchronization.ReadStable(f.Source), reopened.Directory, true).RequiresResolution, "restart must not repeat the conflict");
            foreach (string changed in new[] { saved.Replace("2,54850,57406", "2,54851,57406"),
                saved.Replace("2,247104,256536", "2,247103,256536"), saved.Replace("2,247104,256536", "2,247104,256537"),
                saved.Replace(" F,0,0,500,0,1", " F,0,0,501,0,1") })
            {
                File.WriteAllText(f.Source, changed);
                Check(f.Merge().Conflicts.Any(c => c.Key.StartsWith("Events/")), "actual break and storyboard edits remain reviewable");
            }
        }));
        yield return ("Sync: ordinary combo edits and timing order remain visible", () => Run(f =>
        {
            File.WriteAllText(f.Source, Fixture().Replace("1500,1,0", "1500,5,0"));
            Check(f.Merge().Conflicts.Count(c => c.Key.StartsWith("$objects:")) == 1, "ordinary new combo edit");
            string before = Fixture().Replace("0,500,4,1,0,100,1,0", "0,500,4,1,0,100,1,0\n0,-50,4,1,0,100,0,0\n0,-100,4,1,0,100,0,0");
            File.WriteAllText(f.Source, before);
            f.Diff.Document = OsuBeatmapReader.ReadFile(f.Source);
            f.Session.Manifest.Difficulties[0].Sync = WorkspaceSynchronization.Capture(f.Source, f.Diff.Document, f.Session.Directory);
            File.WriteAllText(f.Source, before.Replace("0,-50,4,1,0,100,0,0\n0,-100,4,1,0,100,0,0", "0,-100,4,1,0,100,0,0\n0,-50,4,1,0,100,0,0"));
            Check(!f.Merge().RequiresResolution, "SV-only timing order without affected sliders is ignored");
        }));
        yield return ("Sync: all section fields support additions, retained choices and deletions", () =>
        {
            foreach (var (section, line, key) in new[] {
                ("General", "PreviewTime: 1234", "General/PreviewTime"),
                ("Editor", "Bookmarks: 100,200", "Editor/Bookmarks"),
                ("Difficulty", "HPDrainRate:7", "Difficulty/HPDrainRate"),
                ("Metadata", "CustomField:extra", "Metadata/CustomField"),
                ("Colours", "Combo1 : 10,20,30", "Colours/Combo1"),
                ("Events", "// storyboard\nSprite,Foreground,Centre,\"test.png\",320,240\n F,0,1000,2000,0,1", "Events/"),
                ("CustomSection", "arbitrary:text\nunchanged payload", "CustomSection/") }) Run(f =>
            {
                string addition = "[" + section + "]\n" + line + "\n";
                string added = Fixture().Replace("[HitObjects]", addition + "[HitObjects]");
                File.WriteAllText(f.Source, added);
                var merge = f.Merge();
                Check(merge.Conflicts.Any(c => c.Key == key) && merge.RequiresResolution, key + " addition is reviewable");
                var local = WorkspaceSynchronization.Resolve(merge, merge.Conflicts.ToDictionary(c => c.Key, _ => false));
                WorkspaceSynchronization.Accept(f.Session, f.Session.Manifest.Difficulties[0], merge.External, local, true,
                    review: merge, choices: merge.Conflicts.ToDictionary(c => c.Key, _ => false));
                f.Diff.Document = local;
                Check(!f.Merge().RequiresResolution && f.Merge().PreviouslyResolved.Contains(key), key + " local choice remains accepted");
                merge = f.Merge();
                var external = WorkspaceSynchronization.Resolve(merge, merge.Conflicts.ToDictionary(c => c.Key, _ => true));
                Check(OsuBeatmapWriter.Serialize(external).Text.Contains(line.Replace("\n", "\r\n")), key + " complete text is applied");
                WorkspaceSynchronization.Accept(f.Session, f.Session.Manifest.Difficulties[0], merge.External, external, true);
                f.Diff.Document = external;
                File.WriteAllText(f.Source, Fixture());
                merge = f.Merge();
                Check(merge.RequiresResolution && merge.Conflicts.Any(c => c.Key == key && c.External == ""), key + " removal is reviewable");
                var deleted = WorkspaceSynchronization.Resolve(merge, merge.Conflicts.ToDictionary(c => c.Key, _ => true));
                Check(!OsuBeatmapWriter.Serialize(deleted).Text.Contains(line.Split('\n')[0]), key + " removal is applied");
                Check(deleted.Fruits[0].Id == f.Diff.Document.Fruits[0].Id, key + " preserves authoring identity");
            });
        });
        yield return ("Sync: retained timing choices survive new volume edits", () =>
        {
            foreach (bool takeExternal in new[] { false, true }) Run(f =>
            {
                string initial = Fixture().Replace("0,500,4,1,0,100,1,0",
                    "0,500,4,1,0,100,1,0\n50532,-100,4,2,1,70,0,1\n51401,-50,4,2,1,70,0,1\n83793,-100,4,2,1,5,0,0");
                File.WriteAllText(f.Source, initial);
                f.Diff.Document = OsuBeatmapReader.ReadFile(f.Source);
                WorkspaceTimingSynchronization.NormalizeDocument(f.Diff.Document);
                var entry = f.Session.Manifest.Difficulties[0];
                entry.Sync = WorkspaceSynchronization.Capture(f.Source, f.Diff.Document, f.Session.Directory);
                string retained = initial.Replace("[HitObjects]", "84662,-100,4,2,1,20,0,0\n[HitObjects]");
                File.WriteAllText(f.Source, retained);
                var review = f.Merge();
                var choices = review.Conflicts.ToDictionary(c => c.Key, _ => false);
                var local = WorkspaceSynchronization.Resolve(review, choices);
                WorkspaceSynchronization.Accept(f.Session, entry, review.External, local, true, review: review, choices: choices);
                f.Diff.Document = local;
                Check(f.Merge().PreviouslyResolved.Contains("TimingPoints/"), "old timing difference is accepted");

                File.WriteAllText(f.Source, retained.Replace("50532,-100,4,2,1,70", "50532,-100,4,2,1,60"));
                review = f.Merge();
                var timing = review.Conflicts.Single(c => c.Key == "TimingPoints/");
                Check(timing.Local.Contains("50532,") && timing.External.Contains("50532,")
                    && timing.External.Contains("51401,"), "new volume and restoration boundary are reviewed");
                Check(!timing.Local.Contains("84662,") && !timing.External.Contains("84662,"), "old retained row is not reopened");
                choices = review.Conflicts.ToDictionary(c => c.Key, _ => takeExternal);
                var resolved = WorkspaceSynchronization.Resolve(review, choices);
                Check(resolved.TimingPoints.Single(t => t.TimeMs == 50532).Volume == (takeExternal ? 60 : 70), "chosen volume applies");
                Check(!resolved.TimingPoints.Any(t => t.TimeMs == 84662), "both choices preserve earlier local deletion");
                Check(!takeExternal || resolved.TimingPoints.Single(t => t.TimeMs == 51401).Volume == 70, "incoming choice restores volume");
                WorkspaceSynchronization.Accept(f.Session, entry, review.External, resolved, true, review: review, choices: choices);
                f.Diff.Document = resolved;
                Check(!f.Merge().RequiresResolution, "accepted new timing is stable on rescan");
                File.WriteAllText(f.Source, File.ReadAllText(f.Source).Replace("84662,-100,4,2,1,20", "84662,-100,4,2,1,30"));
                Check(f.Merge().Conflicts.Any(c => c.Key == "TimingPoints/" && c.External.Contains("84662,")),
                    "a subsequent edit to the retained row is reviewed");
            });
        });
        yield return ("Sync: timing choices preserve ordered inherited and uninherited points", () => Run(f =>
        {
            f.Diff.Document.TimingPoints[0].BeatLengthMs = 600;
            File.WriteAllText(f.Source, Fixture().Replace("0,500,4,1,0,100,1,0", "0,400,3,2,1,70,1,1\n0,-50,3,3,2,60,0,0"));
            var merge = f.Merge();
            Check(merge.Conflicts.Any(c => c.Key == "TimingPoints/"), "timing text conflict");
            var local = WorkspaceSynchronization.Resolve(merge, merge.Conflicts.ToDictionary(c => c.Key, _ => false));
            var external = WorkspaceSynchronization.Resolve(merge, merge.Conflicts.ToDictionary(c => c.Key, _ => true));
            Check(local.TimingPoints.Single().BeatLengthMs == 600, "local timing choice");
            Check(external.TimingPoints.Count == 2 && external.TimingPoints[0].Uninherited && !external.TimingPoints[1].Uninherited
                && external.TimingPoints[1].BeatLengthMs == -100 && external.TimingPoints[1].Volume == 60, "external timing order and fields");
        }));
        yield return ("Sync: osu save precision and omitted slider defaults preserve real edits", () => Run(f =>
        {
            string[] lines = [
                "100,192,1000,2,0,L|180:220,1,129.68676013495843,4|0,0:0|0:0,0:0:0:0:",
                "200,192,2000,2,0,L|280:220,1,209.99999999999994,0|0,0:0|0:0,0:0:0:0:",
                "300,192,3000,2,0,L|380:220,1,78.75000300407498,,,0:0:0:0:",
                "400,192,4000,1,2,0:0:0:0:"];
            string prefix = Fixture().Split("[HitObjects]")[0] + "[HitObjects]\n";
            File.WriteAllText(f.Source, prefix + string.Join('\n', lines));
            f.Diff.Document = OsuBeatmapReader.ReadFile(f.Source);
            WorkspaceSynchronization.Accept(f.Session, f.Session.Manifest.Difficulties[0], WorkspaceSynchronization.ReadStable(f.Source), f.Diff.Document, true);
            WorkspaceProject.Save(f.Session, f.Session.Project);
            string[] rewritten = [
                lines[0].Replace("129.68676013495843", "129.686760134958"),
                "200,192,2000,2,0,L|280:220,1,210",
                "300,192,3000,2,0,L|380:220,1,78.750003004075",
                lines[3]];
            File.WriteAllText(f.Source, prefix + string.Join('\n', rewritten));
            Check(f.Merge().Conflicts.Count(c => c.Key.StartsWith("$objects:")) == 0, "save-only precision and default fields create no object conflicts");
            foreach (string changed in new[] {
                rewritten[0].Replace("4|0", "2|0"),
                rewritten[0].Replace("0:0:0:0:", "0:0:0:80:custom.wav"),
                rewritten[0].Replace("0:0|0:0", "1:2|0:0") })
            {
                File.WriteAllText(f.Source, prefix + string.Join('\n', new[] { changed }.Concat(rewritten.Skip(1))));
                var merge = f.Merge();
                Check(!merge.Conflicts.Any(c => c.Key.StartsWith("$objects:")), "external-only sound changes import automatically");
                var resolved = WorkspaceSynchronization.Resolve(merge, merge.Conflicts.ToDictionary(c => c.Key, _ => false));
                Check(WorkspaceSynchronization.ObjectLines(OsuBeatmapWriter.Serialize(resolved).Text)[0] == WorkspaceSynchronization.ObjectLines(prefix + changed)[0],
                    "non-default external sounds survive automatic import");
            }
            rewritten[0] = rewritten[0].Replace("180:220", "160:220");
            rewritten[3] = rewritten[3].Replace("400,192", "399,193");
            File.WriteAllText(f.Source, prefix + string.Join('\n', rewritten));
            Check(f.Merge().Conflicts.Count(c => c.Key.StartsWith("$objects:")) == 2, "two actual geometry edits remain exactly two conflicts");
            rewritten[0] = lines[0].Replace("129.68676013495843", "129.686761134958");
            rewritten[3] = lines[3];
            File.WriteAllText(f.Source, prefix + string.Join('\n', rewritten));
            Check(f.Merge().Conflicts.Count(c => c.Key.StartsWith("$objects:")) == 1, "a small real slider length change remains visible");
        }));
        yield return ("Sync: FA metadata exports automatically while new external metadata requires review", () =>
        {
            foreach (string key in new[] { "Title", "TitleUnicode", "Artist", "ArtistUnicode", "Creator", "Version", "Source", "Tags", "BeatmapID", "BeatmapSetID" })
            foreach (bool localOnly in new[] { false, true }) Run(f =>
            {
                var external = OsuBeatmapReader.ReadFile(f.Source);
                Set(localOnly ? f.Diff.Document : external, key, key.EndsWith("ID") ? "12345" : "Changed value");
                if (!localOnly) File.WriteAllText(f.Source, OsuBeatmapWriter.Serialize(external).Text);
                var merge = f.Merge();
                if (localOnly)
                {
                    Check(merge.CanExportLocalChanges && !merge.RequiresResolution, key + " FA edit exports without a choice");
                    WorkspaceExport.Commit(f.Session, WorkspaceSynchronization.PlanLocalChanges(f.Session, f.Session.Manifest.Difficulties[0], merge));
                    Check(!f.Merge().CanExportLocalChanges && !f.Merge().RequiresResolution, key + " export records the resolved version");
                    Set(external, key, key.EndsWith("ID") ? "67890" : "Changed again");
                    File.WriteAllText(f.Source, OsuBeatmapWriter.Serialize(external).Text);
                    Check(f.Merge().RequiresResolution, key + " new external edit requires selection");
                    return;
                }
                Check(merge.RequiresResolution && merge.Conflicts.Any(c => c.Key == "Metadata/" + key), key + " external change requires selection");
                var choices = merge.Conflicts.ToDictionary(c => c.Key, _ => false);
                var kept = WorkspaceSynchronization.Resolve(merge, choices);
                WorkspaceSynchronization.Accept(f.Session, f.Session.Manifest.Difficulties[0], merge.External, kept, true, review: merge, choices: choices);
                f.Diff.Document = kept;
                var again = f.Merge();
                Check(!again.RequiresResolution && again.PreviouslyResolved.Contains("Metadata/" + key), key + " accepted difference remains resolved");
                Set(external, key, key.EndsWith("ID") ? "67890" : "Changed again");
                File.WriteAllText(f.Source, OsuBeatmapWriter.Serialize(external).Text);
                Check(f.Merge().RequiresResolution, key + " new external edit renews conflict");
            });
        });
        yield return ("Sync: deleting copied difficulties does not steal surviving exact associations", () =>
        {
            foreach (bool copiedIds in new[] { false, true }) Run(f =>
            {
                string survivor = copiedIds ? Fixture().Replace("BeatmapID:0", "BeatmapID:123").Replace("BeatmapSetID:-1", "BeatmapSetID:456") : Fixture();
                File.WriteAllText(f.Source, survivor);
                var copies = new List<string>();
                foreach (string name in new[] { "Test", "Test2" })
                {
                    string path = Path.Combine(f.Set, name + ".osu"); copies.Add(path);
                    string text = survivor.Replace("Version:Rain", "Version:" + name);
                    if (copiedIds) text = text.Replace("100,192,1000", "400,192,1000");
                    File.WriteAllText(path, text);
                    f.Session.Project.Difficulties.AddRange(BeatmapProject.FromDocuments([OsuBeatmapReader.ReadFile(path)]).Difficulties);
                }
                WorkspaceProject.Save(f.Session, f.Session.Project);
                foreach (string copy in copies) File.Delete(copy);
                f.Session = WorkspaceProject.Open(f.Session.Directory);
                var scan = f.Scan();
                Check(scan.Difficulties[0].Candidate?.Path == f.Source && scan.Difficulties[0].State != WorkspaceSyncState.Duplicate, "survivor keeps its exact association");
                Check(scan.Difficulties.Skip(1).All(s => s.State == WorkspaceSyncState.Missing && s.Candidate is null), "deleted copies remain missing even with copied objects or IDs");
                Check(scan.Additions.Count == 0 && f.Session.Project.Difficulties.Count == 3, "discovery neither imports duplicates nor removes authoring");
            });
        });
        yield return ("Sync: competing inferred rename matches require association rather than duplicate cleanup", () => Run(f =>
        {
            string copy = Path.Combine(f.Set, "Test.osu"); File.WriteAllText(copy, Fixture().Replace("Version:Rain", "Version:Test"));
            f.Session.Project.Difficulties.AddRange(BeatmapProject.FromDocuments([OsuBeatmapReader.ReadFile(copy)]).Difficulties);
            WorkspaceProject.Save(f.Session, f.Session.Project);
            string moved = Path.Combine(f.Set, "renamed.osu"); File.Move(f.Source, moved); File.Delete(copy);
            var scan = f.Scan();
            Check(scan.Difficulties.All(s => s.State == WorkspaceSyncState.Ambiguous && s.Candidate is null && s.Candidates.SequenceEqual(new[] { moved })), "unproven identity cannot trigger destructive duplicate cleanup");
            Check(scan.Additions.Count == 0, "contested candidate is not imported again");
        }));
        yield return ("Sync: periodic checks stay in associated folders while explicit discovery finds moved maps", () => Run(f =>
        {
            string moved = Path.Combine(f.Songs, "moved"); Directory.CreateDirectory(moved);
            File.Move(f.Source, Path.Combine(moved, "map.osu"));
            File.Move(Path.Combine(f.Set, "audio.mp3"), Path.Combine(moved, "audio.mp3"));
            Check(WorkspaceSynchronization.Scan(f.Session, f.Songs, searchMissing: false).Difficulties.Single().State == WorkspaceSyncState.Missing,
                "periodic check does not search unrelated folders");
            Check(f.Scan().Difficulties.Single().State == WorkspaceSyncState.Changed, "explicit discovery finds the relocated association");
        }));
        yield return ("Sync: reference discovery preserves normalized heads and rejects different tails", () => Run(f =>
        {
            File.Delete(f.Source);
            string other = Path.Combine(f.Songs, "other"); Directory.CreateDirectory(other);
            string moved = Path.Combine(other, "moved.osu");
            File.WriteAllText(moved, Fixture().Replace("100,192,1000,1", "100.0,192.0,1000.9,5"));
            File.WriteAllText(Path.Combine(other, "different-tail.osu"), Fixture().Replace("200,192,2000", "300,192,2000"));
            var status = f.Scan().Difficulties.Single();
            Check(status.State == WorkspaceSyncState.Changed && status.Candidate!.Path == moved,
                "Discovery must fully compare candidates after the normalized first-object filter");
        }));
        yield return ("Sync: reference discovery finds changed heads by online IDs after object sections", () => Run(f =>
        {
            string text = Fixture().Replace("BeatmapID:0", "BeatmapID:12").Replace("BeatmapSetID:-1", "BeatmapSetID:34");
            File.WriteAllText(f.Source, text);
            f.Session.Manifest.Difficulties[0].Sync = WorkspaceSynchronization.Capture(f.Source, f.Diff.Document, f.Session.Directory, text);
            File.Delete(f.Source);
            string other = Path.Combine(f.Songs, "other"); Directory.CreateDirectory(other);
            string moved = Path.Combine(other, "moved.osu");
            File.WriteAllText(moved, text.Replace("100,192,1000", "300,192,1000")
                .Replace("BeatmapID:12\nBeatmapSetID:34\n", "") + "\n[Metadata]\nBeatmapID:12\nBeatmapSetID:34\n");
            var status = f.Scan().Difficulties.Single();
            Check(status.State == WorkspaceSyncState.Changed && status.Candidate!.Path == moved,
                "Discovery cannot reject changed objects before reading later online IDs");
        }));
        yield return ("Sync: reference discovery retains empty maps with online identity and cancellation", () => Run(f =>
        {
            string text = (Fixture().Split("[HitObjects]")[0] + "[HitObjects]\n")
                .Replace("BeatmapID:0", "BeatmapID:12").Replace("BeatmapSetID:-1", "BeatmapSetID:34");
            File.WriteAllText(f.Source, text);
            f.Diff.Document = OsuBeatmapReader.ReadFile(f.Source);
            f.Session.Manifest.Difficulties[0].Sync = WorkspaceSynchronization.Capture(f.Source, f.Diff.Document, f.Session.Directory, text);
            File.Delete(f.Source);
            string other = Path.Combine(f.Songs, "other"); Directory.CreateDirectory(other);
            string moved = Path.Combine(other, "empty.osu"); File.WriteAllText(moved, text);
            Check(f.Scan().Difficulties.Single().Candidate!.Path == moved, "Empty maps remain discoverable");
            WorkspaceProject.Save(f.Session, f.Session.Project);
            Check(WorkspaceAssociations.FindProject(f.Workspace, moved) == f.Session.Directory, "Online identity recovers an empty project's association");
            using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
            try { WorkspaceSynchronization.Scan(f.Session, f.Songs, cancellation: cancellation.Token); }
            catch (OperationCanceledException) { return; }
            throw new Exception("Cancelled reference discovery must stop");
        }));
        yield return ("Sync: empty difficulty discovery never associates unrelated missing sources", () =>
        {
            foreach (bool sameFolder in new[] { false, true })
            foreach (bool matchingMetadata in new[] { false, true })
            Run(f =>
            {
                string text = Fixture().Split("[HitObjects]")[0] + "[HitObjects]\n// no objects\n";
                File.WriteAllText(f.Source, text);
                f.Diff.Document = OsuBeatmapReader.ReadFile(f.Source);
                f.Session.Manifest.Difficulties[0].Sync = WorkspaceSynchronization.Capture(f.Source, f.Diff.Document, f.Session.Directory, text);
                WorkspaceProject.Save(f.Session, f.Session.Project);
                string directory = sameFolder ? f.Set : Path.Combine(f.Songs, "unrelated"); Directory.CreateDirectory(directory);
                string unrelated = Path.Combine(directory, "empty.osu");
                File.WriteAllText(unrelated, matchingMetadata ? text : text.Replace("Title:Title", "Title:Other").Replace("Version:Rain", "Version:Empty"));
                Check(WorkspaceAssociations.FindProject(f.Workspace, f.Source) == f.Session.Directory, "An exact empty association remains valid");
                File.Delete(f.Source);
                Check(WorkspaceAssociations.FindProject(f.Workspace, unrelated) is null, "An empty signature cannot identify a project, even with identical metadata");
                var scan = f.Scan(); var status = scan.Difficulties.Single();
                Check(status.State == WorkspaceSyncState.Missing && status.Candidate is null && status.Candidates.Count == 0,
                    "Missing empty sources stay missing rather than binding or becoming ambiguous with unrelated empty files");
                Check(scan.Additions.Any(a => a.Path == unrelated) == sameFolder, "Only actual new difficulties in the associated folder are additions");
            });
        });
        yield return ("Sync: missing difficulty search skips unrelated oversized and invalid maps", () => Run(f =>
        {
            File.Delete(f.Source);
            string other = Path.Combine(f.Songs, "other"); Directory.CreateDirectory(other);
            foreach (string folder in new[] { f.Set, other })
            {
                using (var oversized = File.Create(Path.Combine(folder, "oversized.osu")))
                    oversized.SetLength(OsuBeatmapReader.MaximumFileBytes + 1L);
                File.WriteAllText(Path.Combine(folder, "invalid.osu"), Fixture().Replace("osu file format v14", "osu file format v999"));
            }
            Check(f.Scan().Difficulties.Single().State == WorkspaceSyncState.Missing, "unrelated invalid files must not block missing-file resolution");
            using (var oversized = File.Create(f.Source)) oversized.SetLength(OsuBeatmapReader.MaximumFileBytes + 1L);
            Check(f.Scan().Difficulties.Single().State == WorkspaceSyncState.Unavailable, "oversized linked file remains unavailable rather than deleted");
        }));
        yield return ("Sync: older accepted baselines recover reviewable retained objects", () => Run(f =>
        {
            f.Diff.Document.Fruits[0].TimeMs = 800;
            File.WriteAllText(f.Source, Fixture().Replace("100,192,1000", "320,192,1800"));
            WorkspaceSynchronization.Accept(f.Session, f.Session.Manifest.Difficulties[0], WorkspaceSynchronization.ReadStable(f.Source), f.Diff.Document, true);
            f.Session.Manifest.Difficulties[0].Sync!.RetainedObjectsRecorded = false;
            var review = f.Merge();
            Check(!review.RequiresResolution && review.PreviouslyResolved.Count == 1, "older accepted difference is already resolved and reviewable");
            var replaced = WorkspaceSynchronization.Resolve(review, review.Conflicts.ToDictionary(c => c.Key, _ => true));
            Check(replaced.Fruits.Count == 3 && replaced.Fruits.Any(o => o.TimeMs == 1800) && replaced.Fruits.All(o => o.TimeMs != 800), "older decision can be changed without duplicate objects");
        }));
        yield return ("Sync: retained fields can be reviewed again without becoming new conflicts", () => Run(f =>
        {
            Set(f.Diff.Document, "Title", "FA title");
            File.WriteAllText(f.Source, Fixture().Replace("Title:Title", "Title:External title"));
            var first = f.Merge(); var decisions = first.Conflicts.ToDictionary(c => c.Key, _ => false);
            var kept = WorkspaceSynchronization.Resolve(first, decisions);
            WorkspaceSynchronization.Accept(f.Session, f.Session.Manifest.Difficulties[0], first.External, kept, true, review: first, choices: decisions);
            f.Diff.Document = kept;
            var review = f.Merge();
            Check(!review.RequiresResolution && review.PreviouslyResolved.Contains("Metadata/Title"), "resolved field remains reviewable");
            Check(OsuBeatmapReader.Setting(WorkspaceSynchronization.Resolve(review, new Dictionary<string, bool>()), "Metadata", "Title") == "FA title", "automatic updates retain the choice");
            Check(OsuBeatmapReader.Setting(WorkspaceSynchronization.Resolve(review, new Dictionary<string, bool> { ["Metadata/Title"] = true }), "Metadata", "Title") == "External title", "field can be resolved again");
        }));
        yield return ("Sync: retained FA objects track repeated external time moves across anchors after restart", () => Run(f =>
        {
            Guid id = f.Diff.Document.Fruits[0].Id;
            f.Diff.Document.Fruits[0].TimeMs = 800;
            File.WriteAllText(f.Source, Fixture().Replace("100,192,1000", "300,192,1800"));
            var first = f.Merge(); var decisions = first.Conflicts.ToDictionary(c => c.Key, _ => false);
            var kept = WorkspaceSynchronization.Resolve(first, decisions);
            WorkspaceSynchronization.Accept(f.Session, f.Session.Manifest.Difficulties[0], first.External, kept, true, review: first, choices: decisions);
            f.Diff.Document = kept; WorkspaceProject.Save(f.Session, f.Session.Project);
            f.Session = WorkspaceProject.Open(f.Session.Directory);
            var history = f.Merge();
            Check(f.Scan().Difficulties.Single().State == WorkspaceSyncState.Current && !history.RequiresResolution && history.PreviouslyResolved.Count == 1,
                "resolved difference remains reviewable without requiring another decision");
            File.WriteAllText(f.Source, Fixture().Replace("100,192,1000", "320,192,1900"));
            var second = f.Merge(); var conflict = second.Conflicts.Single(c => c.Key.StartsWith("$objects:"));
            Check(second.WasPreviouslyRetained(conflict.Key) && second.ConflictSources(conflict.Key, false).SetEquals(new[] { id }), "retained identity survives time changes");
            var accepted = WorkspaceSynchronization.Resolve(second, second.Conflicts.ToDictionary(c => c.Key, _ => true));
            Check(accepted.Fruits.Count == 3 && accepted.Fruits.All(o => o.Id != id) && accepted.Fruits.Any(o => o.TimeMs == 1900), "external replaces the retained local object instead of duplicating it");
            WorkspaceSynchronization.Accept(f.Session, f.Session.Manifest.Difficulties[0], second.External, accepted, true, review: second, choices: second.Conflicts.ToDictionary(c => c.Key, _ => true));
            Check(f.Session.Manifest.Difficulties[0].Sync!.RetainedObjects.Count == 0, "external choice clears the previous local decision");
        }));
        yield return ("Sync: ignored external additions conflict again without claiming unrelated FA objects", () => Run(f =>
        {
            File.WriteAllText(f.Source, Fixture() + "\n320,192,2300,1,0,0:0:0:0:\n");
            var first = f.Merge(); var decisions = first.Conflicts.ToDictionary(c => c.Key, _ => false);
            var kept = WorkspaceSynchronization.Resolve(first, decisions);
            WorkspaceSynchronization.Accept(f.Session, f.Session.Manifest.Difficulties[0], first.External, kept, true, review: first, choices: decisions);
            f.Diff.Document = kept;
            File.WriteAllText(f.Source, Fixture() + "\n340,192,2400,1,0,0:0:0:0:\n");
            var second = f.Merge(); var conflict = second.Conflicts.Single(c => c.Key.StartsWith("$objects:"));
            Check(second.WasPreviouslyRetained(conflict.Key) && second.ConflictSources(conflict.Key, false).Count == 0, "previously rejected insertion is explicit");
            var accepted = WorkspaceSynchronization.Resolve(second, second.Conflicts.ToDictionary(c => c.Key, _ => true));
            Check(accepted.Fruits.Count == 4 && kept.Fruits.All(o => accepted.Fruits.Any(a => a.Id == o.Id)), "unrelated FA objects survive accepting the new addition");
        }));
        yield return ("Sync: baseline-free deletions expose an absent side and retain unrelated identities", () => Run(f =>
        {
            string text = string.Join('\n', OsuBeatmapWriter.Serialize(f.Diff.Document).Text.Split('\n').Where(line => !line.StartsWith("100,192,1000,")));
            File.WriteAllText(f.Source, text);
            var merge = WorkspaceSynchronization.CompareWithoutBaseline(f.Diff.Document, WorkspaceSynchronization.ReadStable(f.Source), f.Session.Directory, true);
            var conflict = merge.Conflicts.Single(c => c.Key.StartsWith("$objects:"));
            Check(merge.ConflictSources(conflict.Key, false).Contains(f.Diff.Document.Fruits[0].Id) && merge.ConflictSources(conflict.Key, true).Count == 0, "absent counterpart");
            var result = WorkspaceSynchronization.Resolve(merge, merge.Conflicts.ToDictionary(c => c.Key, _ => true));
            Check(result.Fruits.Count == 2 && result.Fruits.Any(o => o.Id == f.Diff.Document.Fruits[1].Id), "deletion applies independently");
        }));
        yield return ("Sync: no baseline supports independent field and ordered object choices", () => Run(f =>
        {
            string text = OsuBeatmapWriter.Serialize(f.Diff.Document).Text.Replace("Title:Title", "Title:External")
                .Replace("100,192,1000", "300,192,1000").Replace("150,192,1500", "350,192,1500");
            File.WriteAllText(f.Source, text);
            var merge = WorkspaceSynchronization.CompareWithoutBaseline(f.Diff.Document, WorkspaceSynchronization.ReadStable(f.Source), f.Session.Directory, true);
            Check(merge.Conflicts.Count == 3, "one field and two ordered objects");
            Reject(() => WorkspaceSynchronization.Resolve(merge, new Dictionary<string, bool>()));
            var choices = merge.Conflicts.ToDictionary(c => c.Key, c => c.Key == "Metadata/Title" || c.Key == "$objects:1");
            var result = WorkspaceSynchronization.Resolve(merge, choices);
            Check(OsuBeatmapReader.Setting(result, "Metadata", "Title") == "External", "external field chosen");
            Check(result.Fruits.Any(o => o.Id == f.Diff.Document.Fruits[0].Id && o.X == 100)
                && result.Fruits.Any(o => o.TimeMs == 1500 && o.X == 350), "mixed object choices");
        }));
        yield return ("Sync: deleting a stale association requires resolving an external rename first", () => Run(f =>
        {
            string renamed = Path.Combine(f.Set, "renamed.osu"); File.Move(f.Source, renamed);
            Reject(() => WorkspaceAssociations.DeleteDifficulty(f.Session, f.Session.Project, f.Diff.Id));
            Check(File.Exists(renamed) && WorkspaceProject.Open(f.Session.Directory).Project.Difficulties.Count == 1, "neither side removed from stale association");
        }));
        yield return ("Sync: choosing the complete FA version retains unchanged local fields against future external edits", () => Run(f =>
        {
            File.WriteAllText(f.Source, Fixture().Replace("Title:Title", "Title:External"));
            WorkspaceSynchronization.Accept(f.Session, f.Session.Manifest.Difficulties[0], WorkspaceSynchronization.ReadStable(f.Source), f.Diff.Document, true, retainLocalFields: true);
            File.WriteAllText(f.Source, Fixture().Replace("Title:Title", "Title:External again"));
            Check(f.Merge().Conflicts.Any(c => c.Key == "Metadata/Title"), "explicit full FA choice stays pending");
        }));
        yield return ("Sync: source changes between reading and baseline capture cannot become the baseline", () => Run(f =>
        {
            var imported = OsuBeatmapReader.Read(File.ReadAllText(f.Source), f.Source);
            File.WriteAllText(f.Source, Fixture().Replace("Title:Title", "Title:Changed during import"));
            bool rejected = false;
            try { WorkspaceSynchronization.Capture(f.Source, imported, f.Session.Directory); }
            catch (IOException) { rejected = true; }
            Check(rejected, "concurrent source edit rejected");
        }));
        yield return ("Sync: tied-time external insertion preserves output order", () => Run(f =>
        {
            File.WriteAllText(f.Source, Fixture().Replace("100,192,1000,1,0,0:0:0:0:", "300,192,1000,1,0,0:0:0:0:\n100,192,1000,1,0,0:0:0:0:"));
            var merge = f.Merge(); var result = WorkspaceSynchronization.Resolve(merge, merge.Conflicts.ToDictionary(c => c.Key, _ => true));
            var output = OsuBeatmapWriter.Serialize(result);
            Check(WorkspaceSynchronization.ObjectLines(output.Text).Take(2).Select(l => l.Split(',')[0]).SequenceEqual(new[] { "300", "100" }), "same-time ordering");
        }));
        yield return ("Sync: independent local additions survive external object deletion", () => Run(f =>
        {
            var added = new Fruit { TimeMs = 3000, X = 321 }; f.Diff.Document.Fruits.Add(added);
            File.WriteAllText(f.Source, Fixture().Replace("100,192,1000,1,0,0:0:0:0:\n", ""));
            var merge = f.Merge(); var result = WorkspaceSynchronization.Resolve(merge, merge.Conflicts.ToDictionary(c => c.Key, _ => true));
            Check(result.Fruits.Count == 3 && result.Fruits.Any(o => o.Id == added.Id), "local addition retained: " + string.Join(";", result.Fruits.Select(o => $"{o.TimeMs}:{o.X}:{o.Id == added.Id}")));
        }));
        yield return ("Sync: interrupted deletion rolls back the external removal", () => Run(f =>
        {
            foreach (bool compressed in new[] { false, true })
            {
                string backup = WorkspaceSynchronization.Archive(f.Session, "delete-test");
                if (compressed) WorkspaceHistoryFile.Write(Path.Combine(backup, "external.osu"), File.ReadAllBytes(f.Source));
                else File.Copy(f.Source, Path.Combine(backup, "external.osu"));
                string journal = System.Text.Json.JsonSerializer.Serialize(new { DifficultyId = f.Diff.Id, Path = f.Source, Backup = backup, Hash = WorkspaceProject.Hash(f.Source) });
                File.WriteAllText(Path.Combine(f.Session.Directory, "delete.json"), journal); File.Delete(f.Source);
                var reopened = WorkspaceProject.Open(f.Session.Directory);
                Check(File.Exists(f.Source) && reopened.Project.Difficulties[0].Id == f.Diff.Id, "legacy and compressed external recovery restore both sides");
            }
        }));
        yield return ("Sync: two legacy difficulties in one project require one retained owner", () => Run(f =>
        {
            var copy = new ProjectDifficulty { Name = f.Diff.Name, Document = f.Diff.Document.DeepClone() };
            f.Session.Project.Difficulties.Add(copy);
            var entry = f.Session.Manifest.Difficulties[0];
            f.Session.Manifest.Difficulties.Add(new WorkspaceDifficulty { Id = copy.Id, Name = copy.Name, Source = f.Source, SourceHash = entry.SourceHash, Sync = entry.Sync });
            WorkspaceProject.Save(f.Session, f.Session.Project);
            Check(f.Scan().Difficulties.All(s => s.State == WorkspaceSyncState.Duplicate), "all duplicate owners blocked");
            var keep = WorkspaceAssociations.Claims(f.Workspace).Single(c => c.DifficultyId == copy.Id);
            var result = WorkspaceAssociations.KeepOnly(f.Session, f.Session.Project, f.Source, keep);
            Check(result.Project.Difficulties.Single().Id == copy.Id && File.Exists(f.Source), "selected owner only");
        }));
        yield return ("Sync: metadata rename and audio replacement can happen together", () => Run(f =>
        {
            string folder = Path.Combine(f.Songs, "new set"); Directory.Move(f.Set, folder);
            string path = Path.Combine(folder, "new.osu"); File.Move(Path.Combine(folder, "map.osu"), path);
            File.Delete(Path.Combine(folder, "audio.mp3")); File.WriteAllText(Path.Combine(folder, "new.mp3"), "different recording");
            File.WriteAllText(path, Fixture().Replace("audio.mp3", "new.mp3").Replace("Title:Title", "Title:New").Replace("Artist:Artist", "Artist:New").Replace("Creator:Mapper", "Creator:New"));
            var status = f.Scan().Difficulties.Single(); var result = f.Resolve(status.Candidate!);
            Check(result.AudioPath == Path.Combine(folder, "new.mp3") && result.Fruits[0].Id == f.Diff.Document.Fruits[0].Id, "joint rename and replacement");
        }));
        yield return ("Sync: timestamp and size equality cannot hide a metadata change", () => Run(f =>
        {
            var stamp = File.GetLastWriteTimeUtc(f.Source);
            File.WriteAllText(f.Source, Fixture().Replace("Title:Title", "Title:Other")); File.SetLastWriteTimeUtc(f.Source, stamp);
            Check(f.Scan().Difficulties.Single().State == WorkspaceSyncState.Changed, "content check");
        }));
        yield return ("Sync: a truncated live source is unavailable rather than deleted", () => Run(f =>
        {
            File.WriteAllText(f.Source, "osu file format v14\n");
            Check(f.Scan().Difficulties.Single().State == WorkspaceSyncState.Unavailable, "incomplete save must not relink or delete");
        }));
        yield return ("Sync: missing referenced audio requires explicit repair", () => Run(f =>
        {
            File.Delete(Path.Combine(f.Set, "audio.mp3"));
            Check(f.Scan().Difficulties.Single().State == WorkspaceSyncState.AudioMissing, "audio missing");
        }));
        yield return ("Sync: matching metadata changes on both sides need no choice", () => Run(f =>
        {
            Set(f.Diff.Document, "Title", "Same"); File.WriteAllText(f.Source, Fixture().Replace("Title:Title", "Title:Same"));
            Check(f.Merge().Conflicts.Count == 0, "same value");
        }));
        yield return ("Sync: accepted local metadata stays pending through later external edits", () => Run(f =>
        {
            Set(f.Diff.Document, "Title", "Local"); File.WriteAllText(f.Source, Fixture().Replace("Title:Title", "Title:External"));
            var merge = f.Merge(); var result = WorkspaceSynchronization.Resolve(merge, merge.Conflicts.ToDictionary(c => c.Key, _ => false));
            WorkspaceSynchronization.Accept(f.Session, f.Session.Manifest.Difficulties[0], merge.External, result, true); f.Diff.Document = result;
            File.WriteAllText(f.Source, Fixture().Replace("Title:Title", "Title:External again"));
            Check(f.Merge().Conflicts.Any(c => c.Key == "Metadata/Title"), "local choice cannot be silently overwritten later");
        }));
        yield return ("Sync: external timing and difficulty settings update while retaining object IDs", () => Run(f =>
        {
            File.WriteAllText(f.Source, Fixture().Replace("0,500,4", "0,400,3").Replace("CircleSize:5", "CircleSize:6"));
            var result = f.Resolve(WorkspaceSynchronization.ReadStable(f.Source));
            Check(result.TimingPoints[0].BeatLengthMs == 400 && result.TimingPoints[0].Meter == 3 && result.CircleSize == 6, "settings applied");
            Check(result.Fruits[0].Id == f.Diff.Document.Fruits[0].Id, "object retained");
        }));
        yield return ("Sync: exported curves keep anchors and handles after metadata updates", () => Run(f =>
        {
            var track = new CurveTrack { Kind = CurveKind.Bezier };
            track.Nodes.AddRange([new() { TimeMs = 3000, X = 100, HandleOut = new(100, 20) }, new() { TimeMs = 4000, X = 250, HandleIn = new(-100, -20) }]);
            f.Diff.Document.Tracks.Add(track);
            var plan = WorkspaceExport.Plan(f.Session, f.Diff, f.Songs, true, "", true); WorkspaceExport.Commit(f.Session, plan);
            File.WriteAllText(f.Source, File.ReadAllText(f.Source).Replace("Creator:Mapper", "Creator:Uploaded mapper"));
            var result = f.Resolve(WorkspaceSynchronization.ReadStable(f.Source));
            Check(result.Tracks.Single().Id == track.Id && result.Tracks[0].Nodes[0].Id == track.Nodes[0].Id
                && result.Tracks[0].Nodes[0].HandleOut == track.Nodes[0].HandleOut, "curve authoring retained");
        }));
        yield return ("Sync: changing one stream output resolves its complete authoring group", () => Run(f =>
        {
            var track = new CurveTrack { Kind = CurveKind.Linear, StreamSnapDivisor = 4 };
            track.Nodes.AddRange([new() { TimeMs = 3000, X = 100 }, new() { TimeMs = 4000, X = 250 }]); f.Diff.Document.Tracks.Add(track);
            var plan = WorkspaceExport.Plan(f.Session, f.Diff, f.Songs, true, "", true); WorkspaceExport.Commit(f.Session, plan);
            string[] lines = WorkspaceSynchronization.ObjectLines(plan.Output.Text); int index = plan.Output.ObjectSources.ToList().FindIndex(id => id == track.Id);
            string changed = "350," + lines[index][(lines[index].IndexOf(',') + 1)..];
            File.WriteAllText(f.Source, plan.Output.Text.Replace(lines[index], changed));
            var merge = f.Merge(); var result = WorkspaceSynchronization.Resolve(merge, merge.Conflicts.ToDictionary(c => c.Key, _ => true));
            Check(result.Tracks.Count == 0 && result.Fruits.Count == lines.Length, "all stream members retained when accepting external structure");
        }));
        yield return ("Sync: entire osu version preserves only complete unchanged stream connections", () =>
        {
            foreach (string edit in new[] { "unrelated", "first", "member", "delete", "duplicate", "timing" }) Run(f =>
            {
                f.Diff.Document.DurationMs = 10000;
                if (edit == "first") f.Diff.Document.Fruits.Clear();
                var stream = new CurveTrack { Kind = CurveKind.Bezier, StreamSnapDivisor = 4 };
                stream.Nodes.AddRange([new() { TimeMs = 3000, X = 100, HandleOut = new(60, 20) },
                    new() { TimeMs = 4000, X = 250, HandleIn = new(-60, -20) }]);
                f.Diff.Document.Tracks.Add(stream);
                var slider = stream.DeepClone(); slider.Id = Guid.NewGuid(); slider.StreamSnapDivisor = null;
                foreach (var node in slider.Nodes) { node.Id = Guid.NewGuid(); node.TimeMs += 3000; }
                f.Diff.Document.Tracks.Add(slider);
                var output = OsuBeatmapWriter.Serialize(f.Diff.Document);
                File.WriteAllText(f.Source, output.Text);
                f.Session.Manifest.Difficulties[0].Sync = WorkspaceSynchronization.Capture(f.Source, f.Diff.Document,
                    f.Session.Directory, output.Text, output.ObjectSources);
                string[] lines = output.Text.Replace("\r", "").Split("[HitObjects]\n", 2)[1]
                    .Split('\n', StringSplitOptions.RemoveEmptyEntries).Where(line => !line.TrimStart().StartsWith("//")).ToArray();
                int first = output.ObjectSources.ToList().IndexOf(stream.Id);
                string incoming = output.Text.Replace("\r", "");
                if (edit == "first") incoming += "350,192,9000,1,0,0:0:0:0:\n";
                else incoming = incoming.Replace(lines[0], "110," + lines[0][(lines[0].IndexOf(',') + 1)..]);
                if (edit == "member") incoming = incoming.Replace(lines[first], "150," + lines[first][(lines[first].IndexOf(',') + 1)..]);
                if (edit == "delete") incoming = incoming.Replace(lines[first] + "\n", "");
                if (edit == "duplicate") incoming = incoming.Replace(lines[first], lines[first] + "\n" + lines[first]);
                if (edit == "timing") incoming = incoming.Replace("0,500,4", "0,400,4");
                File.WriteAllText(f.Source, incoming);
                var merge = f.Merge();
                var result = WorkspaceSynchronization.ResolveExternal(merge);
                Check(result.Tracks.Any(t => t.Id == stream.Id) == (edit is "unrelated" or "first"), "retain only complete unambiguous streams under external timing: " + edit);
                if (edit is "unrelated" or "first")
                {
                    var retained = result.Tracks.Single(t => t.Id == stream.Id);
                    Check(retained.Nodes.Select(n => (n.Id, n.TimeMs, n.X, n.HandleIn, n.HandleOut)).SequenceEqual(
                        stream.Nodes.Select(n => (n.Id, n.TimeMs, n.X, n.HandleIn, n.HandleOut))), "native stream anchors and handles remain exact");
                    Check(result.Tracks.Any(t => t.Id == slider.Id), "unrelated slider connection also remains editable");
                    var reopened = ProjectSerializer.Read(ProjectSerializer.Serialize(result, f.Source), f.Source);
                    Check(reopened.Tracks.Single(t => t.Id == stream.Id).Nodes[0].Id == stream.Nodes[0].Id, "connection survives saving and reopening");
                }
                Check(WorkspaceSynchronization.ObjectLines(OsuBeatmapWriter.Serialize(result).Text).SequenceEqual(
                    WorkspaceSynchronization.ObjectLines(incoming)), "complete external object edits are respected: " + edit);
            });
        });
        yield return ("Sync: interrupted export restores pending authoring without overwriting newer osu content", () => Run(f =>
        {
            f.Diff.Document.Fruits[0].X = 430;
            var plan = WorkspaceExport.Plan(f.Session, f.Diff, f.Songs, true, "", true);
            foreach (bool compressed in new[] { false, true })
            {
                string receipt = WorkspaceExportRecovery.Prepare(f.Session, f.Session.Project, plan, f.Diff.Id);
                Check(File.Exists(receipt + WorkspaceHistoryFile.Extension), "new recovery receipt is binary");
                if (!compressed)
                {
                    File.WriteAllBytes(receipt, WorkspaceHistoryFile.Read(receipt));
                    File.Delete(receipt + WorkspaceHistoryFile.Extension);
                }
                File.WriteAllText(f.Source, Fixture().Replace("100,192", "321,192"));
                var reopened = WorkspaceProject.Open(f.Session.Directory);
                Check(reopened.Project.Difficulties[0].Document.Fruits[0].X == 430, "legacy and compressed pending authoring recovered");
                Check(OsuBeatmapReader.ReadFile(f.Source).Fruits[0].X == 321, "newer external state not overwritten");
                Check(WorkspaceSynchronization.Scan(reopened, f.Songs).Difficulties.Single().State == WorkspaceSyncState.Changed, "external difference still detected");
            }
        }));
        yield return ("Sync: legacy missing baseline requires explicit version choice", () => Run(f =>
        {
            f.Session.Manifest.Difficulties[0].Sync = null;
            File.WriteAllText(f.Source, Fixture().Replace("100,192", "321,192"));
            Check(f.Scan().Difficulties.Single().State == WorkspaceSyncState.NeedsBaseline, "unknown history must not auto merge");
        }));
        yield return ("Sync: numeric spelling and newline changes are not object conflicts", () => Run(f =>
        {
            File.WriteAllText(f.Source, Fixture().Replace("100,192,1000", "100.0,192.0,1000.0").Replace("\n", "\r\n"));
            Check(f.Merge().Conflicts.Count == 0, "semantic normalization");
        }));
        yield return ("Sync: duplicate project resolution preserves unique difficulties", () => Run(f =>
        {
            f.CopyProject(); var copy = WorkspaceProject.Open(Path.Combine(f.Workspace, "copied-project"));
            string unique = Path.Combine(f.Set, "unique.osu"); File.WriteAllText(unique, Fixture().Replace("100,192", "333,192"));
            var diff = BeatmapProject.FromDocuments([OsuBeatmapReader.ReadFile(unique)]).Difficulties.Single(); copy.Project.Difficulties.Add(diff);
            WorkspaceProject.Save(copy, copy.Project);
            var keep = WorkspaceAssociations.Claims(f.Workspace).First(c => c.Project == f.Session.Directory);
            var winner = WorkspaceAssociations.KeepOnly(f.Session, f.Session.Project, f.Source, keep);
            Check(winner.Project.Difficulties.Count == 2 && winner.Project.Difficulties.Any(d => d.Id == diff.Id), "unique difficulty moved");
            Check(File.Exists(unique) && File.Exists(f.Source) && WorkspaceAssociations.Claims(f.Workspace).Select(c => c.Project).Distinct().Count() == 1, "one project, both external files");
        }));
        yield return ("Sync: selecting FA audio can recover overwritten bytes", () => Run(f =>
        {
            File.WriteAllText(Path.Combine(f.Set, "audio.mp3"), "external replacement");
            string path = WorkspaceSynchronization.LocalAudioVersion(f.Session.Manifest.Difficulties[0], f.Diff.Document, f.Session.Directory)!;
            Check(File.ReadAllText(path) == "original audio" && Path.GetExtension(path) == ".mp3", "original playable audio restored");
        }));
        yield return ("Sync: retained FA audio remains its own version after restart and another replacement", () => Run(f =>
        {
            File.WriteAllText(Path.Combine(f.Set, "audio.mp3"), "external replacement");
            var entry = f.Session.Manifest.Difficulties[0];
            f.Diff.Document.AudioPath = WorkspaceSynchronization.LocalAudioVersion(entry, f.Diff.Document, f.Session.Directory);
            WorkspaceSynchronization.Accept(f.Session, entry, WorkspaceSynchronization.ReadStable(f.Source), f.Diff.Document, true);
            WorkspaceProject.Save(f.Session, f.Session.Project);
            var reopened = WorkspaceProject.Open(f.Session.Directory);
            var local = reopened.Project.Difficulties[0].Document;
            File.WriteAllText(local.AudioPath!, "overwritten retained audio");
            string recovered = WorkspaceSynchronization.LocalAudioVersion(reopened.Manifest.Difficulties[0], local, reopened.Directory)!;
            Check(File.ReadAllText(recovered) == "original audio", "authoring hash is independent of external baseline");
        }));
        yield return ("Sync: library accepts standard and Catch and excludes other rulesets", () => Run(f =>
        {
            var db = new LibraryDatabase(f.Workspace, f.Songs);
            foreach (int mode in new[] { 0, 1, 3 })
            {
                string directory = mode == 3 ? Path.Combine(f.Songs, "mania-only") : f.Set;
                Directory.CreateDirectory(directory);
                string other = Path.Combine(directory, $"mode-{mode}.osu");
                File.WriteAllText(other, Fixture().Replace("Mode:2", $"Mode:{mode}"));
            }
            Check(db.Scan().Count == 2 && db.Scan().Count == 2, "fresh and cached scans count standard and Catch");
            Check(db.Search("").All(m => m.Mode is 0 or 2), "only standard and Catch indexed");
            using (var snapshot = db.SearchSnapshot(""))
                Check(snapshot.Count == 1, "non-Catch sets excluded from paged library");
            Check(f.Scan().Additions.Count == 1, "standard difficulty is available for import");

            using (var connection = new Microsoft.Data.Sqlite.SqliteConnection(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
                { DataSource = Path.Combine(f.Workspace, "library.db"), Pooling = false }.ToString()))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = "INSERT INTO maps SELECT path || '.other',root,stamp,size,json_set(data,'$.Mode',3),search FROM maps; PRAGMA user_version=2;";
                command.ExecuteNonQuery();
            }
            db = new LibraryDatabase(f.Workspace, f.Songs);
            Check(db.Search("").Count == 2, "reopening removes unsupported rulesets before scanning");
            using (var snapshot = db.SearchSnapshot(""))
                Check(snapshot.Page(0).Count == 1, "paged library excludes migrated entries");
            Check(db.Scan().Count == 2, "rescanning preserves standard and Catch catalog");
        }));
        yield return ("Sync: metadata, file and folder rename retain authoring identities", () => Run(f =>
        {
            f.Diff.Document.Fruits[0].X = 401;
            string moved = Path.Combine(f.Songs, "renamed"); Directory.Move(f.Set, moved);
            string path = Path.Combine(moved, "new name.osu"); File.Move(Path.Combine(moved, "map.osu"), path);
            File.WriteAllText(path, Fixture().Replace("Title:Title", "Title:New title").Replace("Artist:Artist", "Artist:New artist").Replace("Creator:Mapper", "Creator:New mapper"));
            var status = f.Scan().Difficulties.Single(); Check(status.State == WorkspaceSyncState.Changed && status.Candidate!.Path == path, "rename association");
            var merged = f.Resolve(status.Candidate!);
            Check(merged.Fruits[0].Id == f.Diff.Document.Fruits[0].Id && merged.Fruits[0].X == 401, "pending FA objects retained");
            Check(OsuBeatmapReader.Setting(merged, "Metadata", "Title") == "New title", "metadata copied");
            Check(merged.AudioPath == Path.Combine(moved, "audio.mp3"), "audio relocated");
            Check(WorkspaceAssociations.FindProject(f.Workspace, path) == f.Session.Directory, "reopening rename finds old project");
        }));
        yield return ("Sync: uploaded IDs update without replacing objects", () => Run(f =>
        {
            File.WriteAllText(f.Source, Fixture().Replace("BeatmapID:0", "BeatmapID:12345").Replace("BeatmapSetID:-1", "BeatmapSetID:789"));
            var resolved = f.Resolve(WorkspaceSynchronization.ReadStable(f.Source));
            Check(resolved.Fruits[0].Id == f.Diff.Document.Fruits[0].Id, "identity");
            Check(OsuBeatmapReader.Setting(resolved, "Metadata", "BeatmapID") == "12345", "ID");
        }));
        yield return ("Sync: all differing metadata fields require individual choices", () => Run(f =>
        {
            Set(f.Diff.Document, "Title", "FA title"); Set(f.Diff.Document, "Tags", "local tags");
            File.WriteAllText(f.Source, Fixture().Replace("Title:Title", "Title:osu title").Replace("Creator:Mapper", "Creator:External mapper"));
            var merge = f.Merge(); Check(merge.Conflicts.Select(c => c.Key).ToHashSet().SetEquals(new[] { "Metadata/Title", "Metadata/Creator", "Metadata/Tags" }), "single-sided and two-sided differences require choices");
            Reject(() => WorkspaceSynchronization.Resolve(merge, new Dictionary<string, bool>()));
            var resolved = WorkspaceSynchronization.Resolve(merge, new Dictionary<string, bool> { ["Metadata/Title"] = false, ["Metadata/Creator"] = true, ["Metadata/Tags"] = false });
            Check(OsuBeatmapReader.Setting(resolved, "Metadata", "Title") == "FA title", "local choice");
            Check(OsuBeatmapReader.Setting(resolved, "Metadata", "Creator") == "External mapper", "external disjoint");
            Check(OsuBeatmapReader.Setting(resolved, "Metadata", "Tags") == "local tags", "local disjoint");
        }));
        yield return ("Sync: external deletion retains authoring and new files are visible", () => Run(f =>
        {
            File.Delete(f.Source);
            Check(f.Scan().Difficulties.Single().State == WorkspaceSyncState.Missing, "missing state");
            Check(WorkspaceProject.Open(f.Session.Directory).Project.Difficulties.Count == 1, "authoring retained");
            File.WriteAllText(Path.Combine(f.Set, "new.osu"), Fixture().Replace("100,192", "220,192"));
            Check(f.Scan().Additions.Count == 1, "new difficulty");
        }));
        yield return ("Sync: unavailable Songs is not a deletion", () => Run(f =>
        {
            Directory.Move(f.Songs, f.Songs + "-offline");
            Check(f.Scan().Difficulties.Single().State == WorkspaceSyncState.Unavailable, "offline state");
        }));
        yield return ("Sync: identical relocation candidates require explicit association", () => Run(f =>
        {
            File.Delete(f.Source);
            File.WriteAllText(Path.Combine(f.Set, "copy1.osu"), Fixture()); File.WriteAllText(Path.Combine(f.Set, "copy2.osu"), Fixture());
            var scan = f.Scan(); Check(scan.Difficulties.Single().State == WorkspaceSyncState.Ambiguous && scan.Additions.Count == 0, "ambiguity not additions");
        }));
        yield return ("Sync: a live association is not stolen by an identical copy", () => Run(f =>
        {
            File.WriteAllText(Path.Combine(f.Set, "copy.osu"), Fixture());
            var scan = f.Scan(); Check(scan.Difficulties.Single().Candidate!.Path == f.Source && scan.Additions.Count == 1, "copy stays separate");
        }));
        yield return ("Sync: renamed and replaced audio synchronizes with metadata", () => Run(f =>
        {
            File.Delete(Path.Combine(f.Set, "audio.mp3")); File.WriteAllText(Path.Combine(f.Set, "new.mp3"), "replacement");
            File.WriteAllText(f.Source, Fixture().Replace("audio.mp3", "new.mp3"));
            var merge = f.Merge(); Check(merge.Conflicts.Count == 1 && merge.Conflicts[0].Key == "General/AudioFilename", "renamed filename is reviewed without a spurious audio-content conflict");
            var result = WorkspaceSynchronization.Resolve(merge, new Dictionary<string, bool> { ["General/AudioFilename"] = true });
            Check(result.AudioPath == Path.Combine(f.Set, "new.mp3"), "new audio");
            Check(result.Fruits[0].TimeMs == 1000, "no implicit retiming");
        }));
        yield return ("Sync: same-name audio replacement is detected and prior bytes retained", () => Run(f =>
        {
            string hash = f.Session.Manifest.Difficulties[0].Sync!.AudioHash!;
            File.WriteAllText(Path.Combine(f.Set, "audio.mp3"), "replaced audio");
            Check(f.Scan().Difficulties.Single().State == WorkspaceSyncState.Changed, "audio changed");
            Check(File.ReadAllText(Path.Combine(f.Workspace, ".sync-history", "resources", hash)) == "original audio", "old audio saved");
        }));
        yield return ("Sync: independently replaced audio requires resource choice", () => Run(f =>
        {
            string local = Path.Combine(f.Set, "local.mp3"); File.WriteAllText(local, "local audio"); f.Diff.Document.AudioPath = local;
            File.WriteAllText(Path.Combine(f.Set, "audio.mp3"), "external audio");
            var merge = f.Merge(); Check(merge.Conflicts.Any(c => c.Key == "$audio"), "audio conflict");
            var result = WorkspaceSynchronization.Resolve(merge, merge.Conflicts.ToDictionary(c => c.Key, _ => false));
            Check(result.AudioPath == local, "local audio retained");
        }));
        yield return ("Sync: changes to separate objects can be resolved independently", () => Run(f =>
        {
            f.Diff.Document.Fruits[0].X = 300;
            File.WriteAllText(f.Source, Fixture().Replace("100,192", "250,192").Replace("200,192", "400,192"));
            var merge = f.Merge(); Check(merge.Conflicts.Count >= 1, "object conflict");
            var result = WorkspaceSynchronization.Resolve(merge, merge.Conflicts.ToDictionary(c => c.Key, _ => true));
            Check(result.Fruits.Any(o => o.X == 250) && result.Fruits.Any(o => o.X == 400), "external objects selected");
        }));
        yield return ("Sync: plain local save does not advance synchronization baseline", () => Run(f =>
        {
            string text = f.Session.Manifest.Difficulties[0].Sync!.Text;
            f.Diff.Document.Fruits[0].X = 400; WorkspaceProject.Save(f.Session, f.Session.Project);
            Check(f.Session.Manifest.Difficulties[0].Sync!.Text == text, "baseline unchanged");
        }));
        yield return ("Sync: export records actual emitted objects and authoring mapping", () => Run(f =>
        {
            f.Diff.Document.Fruits[0].X = 350;
            var plan = WorkspaceExport.Plan(f.Session, f.Diff, f.Songs, true, "", true); WorkspaceExport.Commit(f.Session, plan);
            var sync = f.Session.Manifest.Difficulties[0].Sync!;
            Check(sync.Text == File.ReadAllText(f.Source) && sync.ObjectSources[0] == f.Diff.Document.Fruits[0].Id, "export baseline");
        }));
        yield return ("Sync: late external edits reject stale resolution", () => Run(f =>
        {
            var candidate = WorkspaceSynchronization.ReadStable(f.Source);
            File.AppendAllText(f.Source, "\n// later change");
            Reject(() => WorkspaceSynchronization.Accept(f.Session, f.Session.Manifest.Difficulties[0], candidate, f.Diff.Document, true));
        }));
        yield return ("Sync: difficulty deletion removes both files and retains recovery data", () => Run(f =>
        {
            string diff = Path.Combine(f.Session.Directory, f.Session.Manifest.Difficulties[0].File);
            WorkspaceAssociations.DeleteDifficulty(f.Session, f.Session.Project, f.Diff.Id);
            Check(!File.Exists(f.Source) && !File.Exists(diff) && !File.Exists(Path.Combine(f.Session.Directory, WorkspaceProject.ManifestName)), "both removed");
            Check(Directory.EnumerateFiles(Path.Combine(f.Workspace, ".sync-history"), "external.osu" + WorkspaceHistoryFile.Extension, SearchOption.AllDirectories).Any(), "external recovery");
        }));
        yield return ("Sync: duplicate ownership blocks export and ordinary deletion", () => Run(f =>
        {
            f.CopyProject();
            Check(f.Scan().Difficulties.Single().State == WorkspaceSyncState.Duplicate, "duplicate state");
            Reject(() => WorkspaceExport.Plan(f.Session, f.Diff, f.Songs, true, "", true));
            Reject(() => WorkspaceAssociations.DeleteDifficulty(f.Session, f.Session.Project, f.Diff.Id));
            Check(File.Exists(f.Source), "shared external untouched");
        }));
        yield return ("Sync: resolving duplicate projects leaves one owner and preserves osu", () => Run(f =>
        {
            f.CopyProject(); var keep = WorkspaceAssociations.Claims(f.Workspace).First(c => c.Project == f.Session.Directory);
            WorkspaceAssociations.KeepOnly(f.Session, f.Session.Project, f.Source, keep);
            Check(WorkspaceAssociations.Claims(f.Workspace).Count == 1 && File.Exists(f.Source), "one owner, external retained");
        }));
        yield return ("Sync: baseline survives project save and restart", () => Run(f =>
        {
            var reopened = WorkspaceProject.Open(f.Session.Directory);
            Check(reopened.Manifest.Difficulties[0].Sync!.ObjectSources.SequenceEqual(f.Session.Manifest.Difficulties[0].Sync!.ObjectSources), "mapping persists");
            Check(WorkspaceSynchronization.Scan(reopened, f.Songs).Difficulties.Single().State == WorkspaceSyncState.Current, "restart current");
        }));
    }
    private sealed class FixtureContext
    {
        public string Root = Path.GetFullPath(Path.Combine("artifacts/tests/synchronization", Guid.NewGuid().ToString("N")));
        public string Workspace => Path.Combine(Root, "Workspace");
        public string Songs => Path.Combine(Root, "Songs");
        public string Set => Path.Combine(Songs, "original");
        public string Source => Session?.Manifest.Difficulties.FirstOrDefault()?.Source ?? Path.Combine(Set, "map.osu");
        public WorkspaceSession Session;
        public ProjectDifficulty Diff => Session.Project.Difficulties[0];
        public FixtureContext()
        {
            Directory.CreateDirectory(Set); File.WriteAllText(Source, Fixture()); File.WriteAllText(Path.Combine(Set, "audio.mp3"), "original audio");
            Session = WorkspaceProject.Create(Workspace, BeatmapProject.FromDocuments([OsuBeatmapReader.ReadFile(Source)]), Songs);
            Session.Manifest.Difficulties[0].ExportConfirmed = true;
        }
        public WorkspaceSyncScan Scan() => WorkspaceSynchronization.Scan(Session, Songs);
        public WorkspaceMerge Merge() => WorkspaceSynchronization.Merge(Session.Manifest.Difficulties[0], Diff.Document, WorkspaceSynchronization.ReadStable(Source), Session.Directory, true);
        public MapDocument Resolve(WorkspaceSyncCandidate candidate)
        {
            var merge = WorkspaceSynchronization.Merge(Session.Manifest.Difficulties[0], Diff.Document, candidate, Session.Directory, true);
            return WorkspaceSynchronization.Resolve(merge, merge.Conflicts.Where(c => !c.Key.StartsWith('$')).ToDictionary(c => c.Key, _ => true));
        }
        public void CopyProject()
        {
            string copy = Path.Combine(Workspace, "copied-project"); Directory.CreateDirectory(copy);
            foreach (string file in Directory.EnumerateFiles(Session.Directory)) File.Copy(file, Path.Combine(copy, Path.GetFileName(file)));
        }
    }
    private static void Run(Action<FixtureContext> action) => action(new FixtureContext());
    private static OsuWriteResult CaptureCurveTiming(FixtureContext f, bool sampleBoundary = false)
    {
        f.Diff.Document.DurationMs = 10000;
        f.Diff.Document.TimingPoints.Add(new TimingPoint { TimeMs = 3000, BeatLengthMs = -100, Uninherited = false, SampleSet = 1 });
        if (sampleBoundary) f.Diff.Document.TimingPoints.Add(new TimingPoint { TimeMs = 4000, BeatLengthMs = -100, Uninherited = false, SampleSet = 1 });
        foreach (var (start, end) in new[] { (3000, 3500), (4000, 4250) })
        {
            var track = new CurveTrack(); track.Nodes.AddRange([new() { TimeMs = start, X = 100 }, new() { TimeMs = end, X = 400 }]);
            f.Diff.Document.Tracks.Add(track);
        }
        var output = OsuBeatmapWriter.Serialize(f.Diff.Document);
        File.WriteAllText(f.Source, output.Text);
        f.Session.Manifest.Difficulties[0].Sync = WorkspaceSynchronization.Capture(f.Source, f.Diff.Document, f.Session.Directory,
            output.Text, output.ObjectSources);
        return output;
    }
    private static string TimingValues(IEnumerable<TimingPoint> points) => string.Join('\n', points.Select(t => string.Join(',',
        t.TimeMs.ToString("R", System.Globalization.CultureInfo.InvariantCulture), t.BeatLengthMs.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
        t.Meter, t.SampleSet, t.SampleIndex, t.Volume, t.Uninherited, t.Effects)));
    private static bool TrackEquals(CurveTrack left, CurveTrack right)
    {
        var a = new MapDocument(); a.Tracks.Add(left);
        var b = new MapDocument(); b.Tracks.Add(right);
        return a.ContentEquals(b);
    }
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static void Reject(Action action) { try { action(); } catch (Exception e) when (e is IOException or InvalidOperationException) { return; } throw new Exception("Expected rejection"); }
    private static void Set(MapDocument document, string key, string value)
    {
        var section = document.OriginalSections.Single(s => s.Name == "Metadata"); section.Lines.RemoveAll(l => l.StartsWith(key + ":")); section.Lines.Add(key + ":" + value);
    }
    private static string Fixture() => """
osu file format v14
[General]
AudioFilename:audio.mp3
Mode:2
[Metadata]
Title:Title
Artist:Artist
Creator:Mapper
Version:Rain
BeatmapID:0
BeatmapSetID:-1
[Difficulty]
CircleSize:5
ApproachRate:5
SliderMultiplier:1.4
SliderTickRate:1
[TimingPoints]
0,500,4,1,0,100,1,0
[HitObjects]
100,192,1000,1,0,0:0:0:0:
150,192,1500,1,0,0:0:0:0:
200,192,2000,1,0,0:0:0:0:
""".Replace("\r", "");
}
