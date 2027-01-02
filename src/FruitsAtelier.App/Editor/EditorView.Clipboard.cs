using L = FruitsAtelier.Localization.Strings;
using System.Globalization;
using FruitsAtelier.Core;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private MapDocument? objectClipboard;
    private Guid? clipboardDifficulty;
    public Action<string>? RequestCopyText { get; set; }
    public string ObjectClipboardText { get; private set; } = "";
    private (Guid Id, int EventIndex, int Flags, bool IsBanana, double Offset)[] comboEntries = [];

    private void StoreClipboard(MapDocument? snapshot, string text, CutClipboard? path = null)
    {
        copiedPatternText = null;
        copiedCut = path;
        objectClipboard = snapshot;
        clipboardDifficulty = snapshot is null ? null : CurrentSession.Id;
        ObjectClipboardText = text;
        RequestCopyText?.Invoke(text);
    }

    private string SelectionReference(MapDocument snapshot)
    {
        var parents = ClipboardParents(snapshot).OrderBy(p => p.TimeMs).ThenBy(p => p.SourceOrder).ToArray();
        var numbers = ComboNumbers();
        return Time(parents[0].TimeMs) + " (" + string.Join(",", parents.Select(p => numbers[p.Id])) + ") - ";
    }

    private Dictionary<Guid, int> ComboNumbers()
    {
        EnsureConversion();
        var result = new Dictionary<Guid, int>();
        int number = 0;
        bool afterSpinner = false;
        // A pasted batch can precede publication of its cached rendering entries.
        foreach (var item in BuildComboEntries())
        {
            if ((item.Flags & 4) != 0 || item.IsBanana || afterSpinner) number = 0;
            result.TryAdd(item.Id, ++number);
            afterSpinner = item.IsBanana;
        }
        return result;
    }

    private Dictionary<(Guid Id, int EventIndex), int> ComboEventNumbers()
    {
        var result = new Dictionary<(Guid, int), int>();
        int number = 0;
        bool afterSpinner = false;
        foreach (var item in ComboEntries())
        {
            if ((item.Flags & 4) != 0 || item.IsBanana || afterSpinner) number = 0;
            result[(item.Id, item.EventIndex)] = ++number;
            afterSpinner = item.IsBanana;
        }
        return result;
    }

    private IReadOnlyList<(Guid Id, int EventIndex, int Flags, bool IsBanana, double Offset)> ComboEntries() => comboEntries;

    private IEnumerable<(Guid Id, int EventIndex, int Flags, bool IsBanana, double Offset)> BuildComboEntries()
    {
        var lines = Document.Fruits.Select(f => (f.Id, f.OriginalLine))
            .Concat(Document.Tracks.Select(t => (t.Id, t.OriginalLine)))
            .Concat(Document.ImportedSliders.Select(t => (t.Id, t.OriginalLine)))
            .Concat(Document.BananaShowers.Select(t => (t.Id, t.OriginalLine))).ToDictionary(p => p.Id, p => p.OriginalLine);
        var spinners = Document.BananaShowers.Select(s => s.Id).ToHashSet();
        var streams = Document.Tracks.Where(t => t.StreamSnapDivisor is not null).ToDictionary(t => t.Id);
        if (streams.Count == 0 && bananaSegments.Count == 0)
        {
            foreach (var parent in ClipboardParents(Document).OrderBy(p => p.TimeMs).ThenBy(p => p.SourceOrder))
            {
                var parts = lines[parent.Id]?.Split(',');
                int flags = parts is { Length: > 3 } && int.TryParse(parts[3], out int value) ? value : 0;
                yield return (parent.Id, 0, flags, spinners.Contains(parent.Id), 0);
            }
            yield break;
        }
        var children = (conversion?.Objects ?? []).Where(o => streams.ContainsKey(o.SourceId)).GroupBy(o => o.SourceId)
            .ToDictionary(g => g.Key, g => g.Select(o => (o.EventIndex, o.TimeMs)).ToArray());
        foreach (var group in bananaSegments) children[group.Key] = group.Value.Select((s, i) => (EventIndex: i, s.TimeMs)).ToArray();
        var entries = ClipboardParents(Document).OrderBy(p => p.TimeMs).ThenBy(p => p.SourceOrder)
            .SelectMany((p, order) => children.TryGetValue(p.Id, out var events)
                ? events.Select(o => (p.Id, o.EventIndex, o.TimeMs, p.SourceOrder, Order: order))
                : [(p.Id, EventIndex: 0, p.TimeMs, p.SourceOrder, Order: order)])
            .OrderBy(p => p.TimeMs).ThenBy(p => p.SourceOrder).ThenBy(p => p.Order);
        foreach (var parent in entries)
        {
            int flags;
            if (parent.EventIndex > 0 && streams.TryGetValue(parent.Id, out var stream))
                flags = SliderFruitStream.IsNewCombo(stream, parent.EventIndex, parent.TimeMs) ? 4 : 0;
            else
            {
                var parts = lines[parent.Id]?.Split(',');
                flags = parts is { Length: > 3 } && int.TryParse(parts[3], out int value) ? value : 0;
            }
            double offset = parent.EventIndex > 0 && streams.TryGetValue(parent.Id, out var track) ? parent.TimeMs - track.Nodes[0].TimeMs : 0;
            yield return (parent.Id, parent.EventIndex, flags, spinners.Contains(parent.Id), offset);
        }
    }

    private bool ClipboardInteractionReady => draftTrack == Guid.Empty && draftBanana == Guid.Empty && drag == DragKind.None && editField < 0;

    public bool CanCopySelection => CanCopyObjects || HasMultiviewSelection || ClipboardInteractionReady && SelectedCutGrid() is not null;

    private bool CanCopyObjects
    {
        get
        {
            if (!ClipboardInteractionReady) return false;
            var ids = ClipboardSelectedParentIds();
            return ids.Count > 0 && ids.IsSubsetOf(Document.Fruits.Select(f => f.Id)
                .Concat(Document.Tracks.Where(t => t.Nodes.Count >= 2).Select(t => t.Id))
                .Concat(Document.ImportedSliders.Select(s => s.Id)).Concat(Document.BananaShowers.Select(s => s.Id)));
        }
    }

    public bool CanPasteSelection => ClipboardInteractionReady && (objectClipboard is not null || AspireEnabled && copiedCut is not null);

    private bool CanCopyTimestamp => ClipboardInteractionReady && tool == Tool.Select
        && ClipboardSelectedParentIds().Count == 0;

    public bool CopySelection()
    {
        ActivateMultiviewSelection();
        if (ClipboardInteractionReady && SelectedCutGrid() is { } grid && FocusedPath(grid) is { } cut)
        {
            var copy = cut with { Path = cut.Path.DeepClone() };
            StoreClipboard(null, Time(cut.Path.Nodes[0].TimeMs) + " - " + L.Get(cut.BrushScale > 0 ? "dtb.brush" : "dtb.carve"),
                new(copy, grid.Group, GridOrigin(grid)));
            StatusMessage = L.Get("dtb.pathCopied");
            return true;
        }
        if (CanCopyTimestamp)
        {
            StoreClipboard(null, Time(playhead) + " - ");
            StatusMessage = L.Get("editor.status.timestampCopied");
            return true;
        }
        if (!TryCopySnapshot(out var snapshot)) return false;
        StoreClipboard(snapshot!, SelectionReference(snapshot!));
        StatusMessage = L.Get("editor.status.objectsCopied", ClipboardParents(snapshot!).Count());
        return true;
    }

    public bool CutSelection()
    {
        ActivateMultiviewSelection();
        if (!TryCopySnapshot(out var snapshot)) return false;
        var ids = ClipboardParents(snapshot!).Select(p => p.Id).ToHashSet();
        string reference = SelectionReference(snapshot!);
        if (!Edit(L.Get("editor.command.cutObjects"), () =>
        {
            RemoveDtbGrids(ids);
            Document.Fruits.RemoveAll(f => ids.Contains(f.Id));
            Document.Tracks.RemoveAll(t => ids.Contains(t.Id));
            Document.ImportedSliders.RemoveAll(s => ids.Contains(s.Id));
            Document.BananaShowers.RemoveAll(s => ids.Contains(s.Id));
            Document.HitsoundOverrides.RemoveAll(h => ids.Contains(h.SourceId));
        }, allowSliderDeletion: true)) return false;
        StoreClipboard(snapshot!, reference);
        Select(Guid.Empty);
        StatusMessage = L.Get("editor.status.objectsCut", ids.Count);
        return true;
    }

    public bool PasteSelection()
    {
        if (!CanPasteSelection)
        {
            StatusMessage = ClipboardInteractionReady ? L.Get("editor.error.clipboardEmpty") : L.Get("editor.status.finishBeforePaste");
            return false;
        }
        if (objectClipboard is null && copiedCut is { } path) return PasteCut(path);
        // A paste can be the first action after switching difficulties. The
        // validation worker needs a committed canvas to display until it finishes.
        if (renderedTiming is null) EnsureConversion();
        Guid[] pastedIds = [];
        if (!Edit(L.Get("editor.command.pasteObjects"), () =>
        {
            if (!double.IsFinite(playhead) || playhead < 0 || playhead > int.MaxValue)
                throw new InvalidOperationException(L.Get("editor.error.pasteTimeRange"));
            var pasted = objectClipboard!.DeepClone();
            bool crossDifficulty = clipboardDifficulty != CurrentSession.Id;
            var sourceTiming = crossDifficulty && pasted.ImportedSliders.Count > 0 ? new TimingMap.Lookup(objectClipboard) : null;
            var targetTiming = sourceTiming is not null ? new TimingMap.Lookup(Document) : null;
            var parents = ClipboardParents(pasted).OrderBy(p => p.TimeMs).ThenBy(p => p.SourceOrder).ToArray();
            if (parents.Length == 0) throw new InvalidOperationException(L.Get("editor.error.clipboardInvalid"));
            double ShiftTime(double time) => playhead + (time - parents[0].TimeMs);
            int firstOrder = NextClipboardSourceOrder(parents.Length);
            var replacements = parents.Select((parent, index) => (parent.Id, NewId: Guid.NewGuid(), Order: firstOrder + index))
                .ToDictionary(p => p.Id);
            pastedIds = parents.Select(p => replacements[p.Id].NewId).ToArray();
            if (Document.AutoCombo is { Enabled: true } target && pasted.AutoCombo is { } sourceCombos)
            {
                foreach (var (id, replacement) in replacements)
                    if (sourceCombos.Managed.Contains(id)) target.Managed.Add(replacement.NewId);
                foreach (var manual in sourceCombos.Manual)
                    if (replacements.TryGetValue(manual.Id, out var replacement))
                        target.Manual.Add(manual with { Id = replacement.NewId });
            }
            DtbElement.RemapGroups(pasted);
            foreach (var grid in pasted.DtbGrids) grid.TransformFrom(grid, ShiftTime, x => x);
            AppendFillLayers(Document, pasted);
            double end = playhead;
            foreach (var fruit in pasted.Fruits)
            {
                var replacement = replacements[fruit.Id];
                fruit.Id = replacement.NewId; fruit.SourceOrder = replacement.Order; fruit.TimeMs = ShiftTime(fruit.TimeMs);
                IncludeEnd(fruit.TimeMs);
            }
            foreach (var track in pasted.Tracks)
            {
                var replacement = replacements[track.Id];
                track.Id = replacement.NewId; track.SourceOrder = replacement.Order;
                ShiftTrack(track);
                IncludeEnd(CurveMath.EndTimeMs(track));
            }
            foreach (var slider in pasted.ImportedSliders)
            {
                if (sourceTiming is not null)
                    RetargetSlider(slider, ShiftTime(slider.TimeMs));
                var replacement = replacements[slider.Id];
                slider.Id = replacement.NewId; slider.SourceOrder = replacement.Order; slider.TimeMs = ShiftTime(slider.TimeMs);
                slider.OriginalLine = WithClipboardTimes(slider.OriginalLine, (2, slider.TimeMs));
                if (slider.RandomizationSource is { } source)
                {
                    source.Id = slider.Id; source.SourceOrder = slider.SourceOrder; source.TimeMs = ShiftTime(source.TimeMs);
                    source.OriginalLine = WithClipboardTimes(source.OriginalLine, (2, source.TimeMs));
                }
                if (slider.RandomizationTrack is { } baseline)
                {
                    // Effect refresh restores this baseline as the copied parent before fitting it again.
                    baseline.Id = slider.Id; baseline.SourceOrder = slider.SourceOrder;
                    baseline.OriginalLine = slider.OriginalLine;
                    ShiftTrack(baseline);
                    // Saved slider length can round below the retained effect baseline's exact endpoint.
                    IncludeEnd(CurveMath.EndTimeMs(baseline));
                }
                double sliderEnd;
                try { sliderEnd = ImportedSliderConverter.EndTimeMs(Document, slider); }
                catch (Exception error) when (error is not OutOfMemoryException)
                { throw new InvalidOperationException(L.Get("editor.error.sliderPasteFailed", error.Message), error); }
                if (sliderEnd <= slider.TimeMs) throw new InvalidOperationException(L.Get("editor.error.zeroDurationSlider"));
                IncludeEnd(sliderEnd);
            }
            foreach (var shower in pasted.BananaShowers)
            {
                var replacement = replacements[shower.Id];
                shower.Id = replacement.NewId; shower.SourceOrder = replacement.Order;
                shower.TimeMs = ShiftTime(shower.TimeMs); shower.EndTimeMs = ShiftTime(shower.EndTimeMs);
                shower.OriginalLine = WithClipboardTimes(shower.OriginalLine, (2, shower.TimeMs), (5, shower.EndTimeMs));
                IncludeEnd(shower.EndTimeMs);
            }

            for (int i = 0; i < pasted.HitsoundOverrides.Count; i++)
            {
                var sound = pasted.HitsoundOverrides[i];
                pasted.HitsoundOverrides[i] = sound with { SourceId = replacements[sound.SourceId].NewId };
            }
            pasted.DurationMs = Math.Max(Document.DurationMs, end);
            if (crossDifficulty)
            {
                pasted.SliderMultiplier = Document.SliderMultiplier;
                pasted.SliderMultiplierOverride = Document.SliderMultiplierOverride;
            }
            OsuBeatmapReader.Validate(pasted);
            var errors = CurveMath.Validate(pasted);
            if (errors.Count > 0) throw new InvalidOperationException(errors[0]);
            Document.Fruits.AddRange(pasted.Fruits);
            Document.Tracks.AddRange(pasted.Tracks);
            Document.ImportedSliders.AddRange(pasted.ImportedSliders);
            Document.BananaShowers.AddRange(pasted.BananaShowers);
            Document.HitsoundOverrides.AddRange(pasted.HitsoundOverrides);
            Document.DurationMs = pasted.DurationMs;
            if (crossDifficulty && (pasted.Tracks.Count > 0 || pasted.ImportedSliders.Count > 0))
            {
                var output = OsuBeatmapWriter.Serialize(Document, compensateTinyDroplets, editorWriteCache);
                if (!output.ObjectSequenceMatches)
                    throw new InvalidDataException(string.Join(L.Get("core.diagnostics.separator"), output.Diagnostics));
            }

            void RetargetSlider(ImportedSlider slider, double time)
            {
                var sourceState = sourceTiming!.At(slider.TimeMs);
                var targetState = targetTiming!.At(time);
                // Keep geometric speed when BPM and the map's stored SV basis differ.
                double scale = objectClipboard.SliderMultiplier * targetState.BeatLengthMs
                    / (Document.SliderMultiplier * sourceState.BeatLengthMs);
                double own = slider.SliderVelocityMultiplier ?? sourceState.SliderVelocityMultiplier
                    * objectClipboard.EffectiveSliderMultiplier / objectClipboard.SliderMultiplier;
                slider.SliderVelocityMultiplier = own * scale;
                if (slider.ProcessedSliderVelocityMultiplier is { } processed) slider.ProcessedSliderVelocityMultiplier = processed * scale;
                if (slider.RandomizationBaseVelocity is { } baseline) slider.RandomizationBaseVelocity = baseline * scale;
                if (slider.RandomizationSource is { } original) RetargetSlider(original, time);
                double effective = (slider.ProcessedSliderVelocityMultiplier ?? slider.SliderVelocityMultiplier.Value)
                    * Document.SliderMultiplier / Document.EffectiveSliderMultiplier;
                if (!double.IsFinite(effective) || effective is < .1 or > 10
                    || !double.IsFinite(slider.SliderVelocityMultiplier.Value) || slider.SliderVelocityMultiplier is < .1 or > 10)
                    throw new InvalidDataException(L.Get("timing.sliderMultiplierSvLimit"));
            }

            void ShiftTrack(CurveTrack track)
            {
                foreach (var node in track.Nodes)
                {
                    node.Id = Guid.NewGuid(); node.TimeMs = ShiftTime(node.TimeMs);
                    if (node.OutgoingCurve is { } curve)
                        foreach (var point in curve.Controls) point.Id = Guid.NewGuid();
                }
            }

            void IncludeEnd(double objectEnd)
            {
                if (!double.IsFinite(objectEnd) || objectEnd < playhead || objectEnd > int.MaxValue)
                    throw new InvalidOperationException(L.Get("editor.error.pasteEndRange"));
                end = Math.Max(end, objectEnd);
            }
        })) return false;
        SelectObjects(pastedIds, pastedIds[0]);
        tool = Tool.Select;
        StatusMessage = L.Get("editor.status.objectsPasted", pastedIds.Length);
        return true;
    }

    private bool TryCopySnapshot(out MapDocument? snapshot, bool forTransfer = false)
    {
        snapshot = null;
        if (!CanCopyObjects)
        {
            StatusMessage = ClipboardInteractionReady ? L.Get("editor.error.incompleteSelection") : L.Get("editor.status.finishBeforeCopy");
            return false;
        }
        var selected = new MapDocument
        {
            DurationMs = Document.DurationMs, BeatLengthMs = Document.BeatLengthMs, TimingOffsetMs = Document.TimingOffsetMs,
            ApproachRate = Document.ApproachRate, CircleSize = Document.CircleSize,
            SliderMultiplier = Document.SliderMultiplier, SliderMultiplierOverride = Document.SliderMultiplierOverride,
            LegacySliderTicks = Document.LegacySliderTicks, SliderTickRate = Document.SliderTickRate
        };
        var ids = ClipboardSelectedParentIds();
        if (Document.AutoCombo is { } state)
        {
            selected.AutoCombo = new();
            selected.AutoCombo.Managed.UnionWith(ids.Where(state.Managed.Contains));
            selected.AutoCombo.Manual.UnionWith(state.Manual.Where(t => ids.Contains(t.Id)));
        }
        selected.Fruits.AddRange(Document.Fruits.Where(f => ids.Contains(f.Id)));
        selected.DtbGrids.AddRange(GridsFor(ids));
        selected.Tracks.AddRange(Document.Tracks.Where(t => ids.Contains(t.Id)));
        selected.ImportedSliders.AddRange(Document.ImportedSliders.Where(s => ids.Contains(s.Id)));
        selected.BananaShowers.AddRange(Document.BananaShowers.Where(s => ids.Contains(s.Id)));
        selected.HitsoundOverrides.AddRange(Document.HitsoundOverrides.Where(h => ids.Contains(h.SourceId)));
        if (forTransfer || selected.ImportedSliders.Count > 0) selected.TimingPoints.AddRange(Document.TimingPoints);
        if (forTransfer)
        {
            selected.EnableSliderBpmMultiplier = Document.EnableSliderBpmMultiplier;
            selected.DerandomizeFSliderDroplets = Document.DerandomizeFSliderDroplets;
            selected.DerandomizeDropletsForHardRock = Document.DerandomizeDropletsForHardRock;
            selected.RandomizeDropletStrength = Document.RandomizeDropletStrength;
            selected.RandomizeDropletSeed = Document.RandomizeDropletSeed;
        }
        try
        {
            OsuBeatmapReader.Validate(selected);
            snapshot = selected.DeepClone();
            return true;
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or InvalidDataException)
        {
            StatusMessage = L.Get("editor.error.copyFailed", error.Message);
            return false;
        }
    }

    private HashSet<Guid> ClipboardSelectedParentIds()
    {
        if (objectSelection.Count > 0) return [.. objectSelection];
        Guid id = SelectedFruit?.Id ?? SelectedTrack?.Id ?? SelectedImportedSlider?.Id ?? SelectedBananaShower?.Id ?? Guid.Empty;
        return id == Guid.Empty ? [] : [id];
    }

    private int NextClipboardSourceOrder(int count)
    {
        // int.MaxValue denotes unordered authored objects, so reserve it instead of assigning tied paste orders.
        int largest = ClipboardParents(Document).Select(p => p.SourceOrder).Where(order => order < int.MaxValue)
            .DefaultIfEmpty(-1).Max();
        if ((long)largest + count >= int.MaxValue)
            throw new InvalidOperationException(L.Get("editor.error.pasteOrderCapacity"));
        return largest + 1;
    }

    private static IEnumerable<(Guid Id, double TimeMs, int SourceOrder)> ClipboardParents(MapDocument document)
        => document.Fruits.Select(f => (f.Id, f.TimeMs, f.SourceOrder))
            .Concat(document.Tracks.Select(t => (t.Id, t.Nodes.Count > 0 ? t.Nodes[0].TimeMs : 0, t.SourceOrder)))
            .Concat(document.ImportedSliders.Select(s => (s.Id, s.TimeMs, s.SourceOrder)))
            .Concat(document.BananaShowers.Select(s => (s.Id, s.TimeMs, s.SourceOrder)));

    private static string? WithClipboardTimes(string? originalLine, params (int Index, double Time)[] updates)
    {
        if (originalLine is null) return null;
        string[] values = originalLine.Split(',');
        foreach (var update in updates)
        {
            if (update.Index >= values.Length) throw new InvalidDataException(L.Get("editor.error.originalTimeMissing"));
            // Imported-object export checks the raw line against its model, including shifted times.
            values[update.Index] = update.Time.ToString("R", CultureInfo.InvariantCulture);
        }
        return string.Join(',', values);
    }
}
