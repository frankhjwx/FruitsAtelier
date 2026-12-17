using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

static class AutoComboTests
{
    public static void Run()
    {
        Measures();
        Intervals();
        Sliders();
        Selection();
        Editor();
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static void Measures()
    {
        const double downbeat = 107055, beat = 60000d / 175;
        var document = new MapDocument { DurationMs = 140000, AutoCombo = new() { Enabled = true } };
        document.TimingPoints.Add(new() { TimeMs = downbeat, BeatLengthMs = beat, Meter = 4 });
        document.TimingPoints.Add(new() { TimeMs = 120000, BeatLengthMs = 500, Meter = 3 });
        document.Fruits.Add(new() { TimeMs = downbeat - beat });
        var history = new EditorHistory(document);
        var map = history.Document;
        var slider = new CurveTrack { Kind = CurveKind.Linear };
        slider.Nodes.AddRange([new() { TimeMs = downbeat, X = 330 }, new() { TimeMs = downbeat + beat, X = 440 }]);
        history.Begin("manual slider");
        map.Tracks.Add(slider);
        ObjectFlags.SetNewCombo(map, slider.Id, true);
        history.Commit();
        var resolver = new AutoComboResolver(map, CatchStreamConverter.Convert(map));
        Check(!resolver.Preview(downbeat + beat * 1.5, downbeat + beat * 1.5, true),
            "A manual slider at the downbeat should cover the whole measure in preview.");
        history.Begin("fill measures");
        double[] times = [downbeat + beat * 1.5, downbeat + beat * 4, downbeat + beat * 8, 120000, 121500, 123000];
        foreach (double time in times) map.Fruits.Add(new() { TimeMs = time, X = 288 });
        history.Commit();
        bool Starts(int index) => ObjectFlags.NewCombo(history.Document, history.Document.Fruits[index + 1].Id);
        Check(ObjectFlags.NewCombo(map, slider.Id) && !Starts(0) && Starts(1) && Starts(2) && Starts(3) && Starts(4) && Starts(5),
            "Default NC did not group by the active measure.");
        history.Begin("two measures"); map.AutoCombo!.Measures = 2; history.Commit();
        Check(!Starts(0) && !Starts(1) && Starts(2) && Starts(3) && !Starts(4) && Starts(5),
            "Two measures did not follow manual ownership, meter and red line changes.");
        var saved = ProjectSerializer.Read(ProjectSerializer.Serialize(map));
        Check(saved.ContentEquals(map) && saved.AutoCombo?.Measures == 2, "Multi-measure interval was not persisted.");
        history.Undo();
        Check(Starts(1) && Starts(4) && history.Document.AutoCombo!.Measures == 1, "Measure interval undo failed.");
    }

    private static void Intervals()
    {
        var map = new MapDocument();
        var prior = new Fruit { TimeMs = 0 };
        map.Fruits.Add(prior);
        var history = new EditorHistory(map);
        MapDocument Doc() => history.Document;
        void Change(Action<MapDocument> change) { history.Begin("NC"); change(Doc()); history.Commit(); }
        void CheckStarts(params double[] times) => Check(Doc().Fruits.Where(f => ObjectFlags.NewCombo(Doc(), f.Id))
            .Select(f => f.TimeMs).Order().SequenceEqual(times), "Unexpected auto NC starts, expected " + string.Join(", ", times));
        Change(d => d.AutoCombo = new() { Enabled = true, Beats = 1 });
        foreach (double time in new double[] { 1750, 225, 750, 1000, 498, 650 })
            Change(d => d.Fruits.Add(new() { TimeMs = time, X = 123 }));
        CheckStarts(498, 1000, 1750);
        Change(d => d.Fruits.RemoveAll(f => f.TimeMs == 498));
        CheckStarts(650, 1000, 1750);
        history.Undo(); CheckStarts(498, 1000, 1750);
        history.Redo(); CheckStarts(650, 1000, 1750);
        Change(d => d.Fruits.Single(f => f.TimeMs == 650).TimeMs = 2750);
        CheckStarts(750, 1000, 1750, 2750);
        Change(d => d.AutoCombo!.Beats = 2);
        CheckStarts(1000, 2750);
        Change(d => d.TimingPoints.AddRange([new() { TimeMs = 0 }, new() { TimeMs = 1600, BeatLengthMs = 400, Meter = 3 }]));
        CheckStarts(1000, 1750, 2750);
        Change(d => d.AutoCombo!.Beats = 0);
        CheckStarts(1750);
        Change(d => d.AutoCombo!.Enabled = false);
        Change(d => d.Fruits.Add(new() { TimeMs = 3000 }));
        CheckStarts(1750);
        Check(!Doc().AutoCombo!.Managed.Contains(Doc().Fruits[^1].Id), "Disabled NC claimed a new note.");
        var saved = ProjectSerializer.Serialize(Doc());
        Check(Doc().ContentEquals(ProjectSerializer.Read(saved)), "Auto NC metadata failed roundtrip.");
        var multi = BeatmapProject.FromDocuments([Doc(), map]);
        Check(Doc().ContentEquals(ProjectSerializer.ReadProject(ProjectSerializer.Serialize(multi)).Difficulties[0].Document),
            "Multi-difficulty project lost auto NC.");
    }

    private static void Sliders()
    {
        var history = new EditorHistory(new MapDocument { AutoCombo = new() { Enabled = true, Beats = 1 } });
        var map = history.Document;
        var track = new CurveTrack { Kind = CurveKind.Linear, SpanCount = 2 };
        track.Nodes.AddRange([new() { TimeMs = 375, X = 10 }, new() { TimeMs = 500, X = 90 }]);
        var after = new Fruit { TimeMs = 750 };
        history.Begin("add");
        map.Tracks.Add(track);
        map.Fruits.AddRange([new() { TimeMs = 125 }, after, new() { TimeMs = 1000 }]);
        history.Commit();
        void CheckNext(bool next)
        {
            Check(ObjectFlags.NewCombo(map, track.Id) == next && ObjectFlags.NewCombo(map, after.Id) != next
                && ObjectFlags.NewCombo(map, map.Fruits[^1].Id), "Crossing slider shifted a later boundary.");
        }
        CheckNext(false);
        history.Begin("join next"); map.AutoCombo!.JoinNext = true; history.Commit();
        CheckNext(true);
        history.Begin("tail on beat"); track.SpanCount = 1; history.Commit();
        CheckNext(false);
        history.Begin("stream"); track.StreamSnapDivisor = 4; track.Nodes[^1].TimeMs = 875; history.Commit();
        Check(track.StreamNewComboOffsets.SequenceEqual([125d]), "Internal stream NC was not placed on the beat.");
        history.Begin("manual"); map.AutoCombo.Manual.Add(new(track.Id, 125));
        ObjectFlags.SetStreamNewCombo(map, track.Id, 1, 500, false); history.Commit();
        Check(track.StreamNewComboOffsets.Count == 0 && !ObjectFlags.NewCombo(map, after.Id), "Manual stream NC moved.");
        history.Undo();
        Check(history.Document.Tracks.Single().StreamNewComboOffsets.SequenceEqual([125d]), "Stream NC undo failed.");
    }

    private static void Selection()
    {
        var source = new MapDocument();
        source.Fruits.AddRange([new() { TimeMs = 125 }, new() { TimeMs = 500 }, new() { TimeMs = 750 },
            new() { TimeMs = 1000 }, new() { TimeMs = 1500 }]);
        var chosen = source.Fruits.Skip(1).Take(3).Select(f => f.Id).ToHashSet();
        ObjectFlags.SetNewCombo(source, source.Fruits[2].Id, true);
        var history = new EditorHistory(source);
        var map = history.Document;
        var conversion = CatchStreamConverter.Convert(map);
        var keep = AutoComboResolver.PlanSelection(map, chosen, true, 1, false, conversion);
        Check(keep.Added == 1 && keep.Removed == 0 && map.ContentEquals(source), "Selection preview changed content.");
        var replace = AutoComboResolver.PlanSelection(map, chosen, false, 1, false, conversion);
        Check(replace.Added == 2 && replace.Removed == 1, "Selection override preview did not replace a manual flag.");
        history.Begin("preserve"); map.AutoCombo = keep.State; history.Commit();
        Check(!ObjectFlags.NewCombo(map, map.Fruits[1].Id) && ObjectFlags.NewCombo(map, map.Fruits[2].Id)
            && ObjectFlags.NewCombo(map, map.Fruits[3].Id) && !ObjectFlags.NewCombo(map, map.Fruits[4].Id),
            "Selection overwrote an existing combo or changed an unrelated interval.");
        history.Begin("delete"); map.Fruits.RemoveAt(2); history.Commit();
        Check(!ObjectFlags.NewCombo(map, map.Fruits[1].Id), "Deleting a manual start transferred it.");
        history.Undo(); history.Undo();
        Check(history.Document.ContentEquals(source), "Selection changes and suppression did not undo.");
        var prepared = source.DeepClone(); prepared.AutoCombo = replace.State;
        Check(EditorHistory.PrepareDetachedCommit(source, prepared) && ObjectFlags.NewCombo(prepared, prepared.Fruits[1].Id),
            "Prepared export did not invalidate changed NC flags.");
    }

    private static void Editor()
    {
        var map = new MapDocument { DurationMs = 12000 };
        map.Fruits.AddRange([new() { TimeMs = 500, X = 180 }, new() { TimeMs = 750, X = 280 }]);
        ObjectFlags.SetNewCombo(map, map.Fruits[1].Id, true);
        var ui = new Ui(); ui.LoadDocument(map);
        var view = ui.View;
        void Open()
        {
            var button = view.AssistButtonBounds[0];
            view.PointerMove(button.X + 10, button.Y + 10, false, false); ui.Paint();
            ui.ClickText(L.Get("nc.configure"));
            Check(view.ComboDialogVisible, "NC dialog failed to open.");
        }
        void Click(string key)
        {
            var label = ui.Canvas.Texts.Last(t => t.Value == L.Get(key) && view.ComboDialogBounds.Contains(t.X, t.Y));
            ui.Click(label.X + 4, label.Y + 6);
        }
        void Hex(int row, string text)
        {
            var dialog = view.ComboDialogBounds;
            ui.Click(dialog.Right - 160, dialog.Y + 49 + (row + .5f) * (dialog.Height - 98) / 9);
            foreach (var c in text) view.TextInput(c);
            ui.Paint();
        }
        Open(); Hex(7, "112233"); Hex(8, "445566"); ui.Key(27);
        Check(!view.IsDirty && view.LibrarySettings.AutoComboColour == LibrarySettings.DefaultAutoComboColour,
            "Cancel changed NC preferences.");
        Open(); Hex(7, "112233"); Hex(8, "445566"); Click("library.apply");
        Check(!view.IsDirty && view.LibrarySettings.ManualComboColour == 0x112233
            && view.LibrarySettings.AutoComboColour == 0x445566, "Colour-only edit changed content or failed to apply.");
        Open(); Click("ds.reset"); Click("library.apply");
        Check(!view.IsDirty && view.LibrarySettings.ManualComboColour == 0x112233
            && view.LibrarySettings.AutoComboColour == LibrarySettings.DefaultAutoComboColour, "Reset leaked between colours.");
        Open();
        var reset = ui.Canvas.Texts.First(t => t.Value == L.Get("ds.reset") && view.ComboDialogBounds.Contains(t.X, t.Y));
        ui.Click(reset.X + 2, reset.Y + 5);
        Click("library.apply");
        Check(!view.IsDirty && view.LibrarySettings.ManualComboColour == LibrarySettings.DefaultManualComboColour,
            "Manual colour reset did not restore gold.");
        Open(); Click("nc.enable"); Click("library.apply");
        Check(view.Document.AutoCombo is { Enabled: true, Beats: 0, Measures: 1 }, "Auto NC should default to one measure.");
        Open();
        var interval = view.ComboDialogBounds;
        ui.Click(interval.Right - 68, interval.Y + 49 + 2.5f * (interval.Height - 98) / 9);
        view.TextInput('0'); ui.Key(13);
        Check(view.ComboDialogVisible && view.Document.AutoCombo!.Measures == 1, "Zero measures accepted.");
        ui.Key('A', ctrl: true); view.TextInput('6'); ui.Key(13);
        Check(view.Document.AutoCombo!.Measures == 6, "Custom measure count was ignored.");
        Open(); Hex(7, "112233"); Click("nc.beat"); Click("library.apply");
        Check(view.Document.AutoCombo?.Enabled == true && !ObjectFlags.NewCombo(view.Document, map.Fruits[0].Id)
            && ObjectFlags.NewCombo(view.Document, map.Fruits[1].Id), "Enabling Auto NC changed an existing note.");
        ui.Key('F'); ui.MoveMap(1250, 190);
        Check(ui.Canvas.Texts.Any(t => t.Value == "NC" && t.Color == LibrarySettings.DefaultAutoComboColour), "Missing preview NC.");
        ui.ClickMap(1250, 190); ui.ClickMap(1000, 310);
        var first = view.Document.Fruits.Single(f => f.TimeMs == 1000);
        var later = view.Document.Fruits.Single(f => f.TimeMs == 1250);
        bool Flag(Fruit f) => ObjectFlags.NewCombo(view.Document, f.Id);
        Check(Flag(first) && !Flag(later), "Earlier insertion failed to move NC.");
        ui.Key('1'); ui.ClickFruit(first.Id); ui.Key('Q');
        Check(!Flag(first) && !Flag(later) && !view.Document.AutoCombo!.Automatic(first.Id), "Q cancellation was not manual.");
        ui.Key('Q');
        Check(Flag(first) && !view.Document.AutoCombo!.Automatic(first.Id)
            && ui.Canvas.Texts.Any(t => t.Value == "NC" && t.Color == 0x112233), "Second Q lost manual ownership or colour.");
        var saved = view.Document.DeepClone();
        Check(saved.ContentEquals(ProjectSerializer.Read(ProjectSerializer.Serialize(saved))), "Manual NC lost on reopen.");
        Check(OsuBeatmapWriter.Serialize(saved).ReadBack.Fruits.Count(f => f.OriginalLine!.Split(',')[3] == "5") == 2,
            "Exported combo flags do not match the editor.");
        ui.Key('Z', ctrl: true); ui.Key('Z', ctrl: true);
        Check(Flag(first) && view.Document.AutoCombo!.Automatic(first.Id), "Undo did not restore ownership.");
        ui.ClickFruit(first.Id); ui.Key(46);
        Check(Flag(later), "Deleting an auto head did not transfer the flag.");
        ui.Key('Z', ctrl: true);
        ui.ClickFruit(first.Id); ui.Key('Q'); ui.Key('Q');
        Open(); Click("nc.restore"); Click("library.apply");
        Check(Flag(first) && view.Document.AutoCombo!.Automatic(first.Id), "Restore Auto did not release manual ownership.");
        ui.ClickFruit(later.Id); ui.Key('Q'); ui.Key('Q');
        Check(!Flag(later) && !view.Document.AutoCombo!.Automatic(later.Id) && Flag(first),
            "Double Q on an unflagged note disturbed the automatic start.");
        ui.ClickFruit(first.Id);
        Check(view.CopySelection(), "Copy auto head failed.");
        view.UpdateTransport(1375, 12000, true, false, false, null, null);
        Check(view.PasteSelection(), "Paste auto head failed.");
        var copy = view.Document.Fruits.Single(f => f.TimeMs == 1375);
        Check(view.Document.AutoCombo!.Automatic(copy.Id) && !Flag(copy), "Pasted auto head became a manual start.");
        ui.Key('Z', ctrl: true);
        Check(view.Document.Fruits.All(f => f.Id != copy.Id) && !view.Document.AutoCombo!.Managed.Contains(copy.Id),
            "Paste undo retained ownership.");
    }
}
