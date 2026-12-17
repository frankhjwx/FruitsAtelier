using System.Globalization;
using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private bool timingApplyAll;
    private sealed class TimingBatch(Task<Action> preparation)
    {
        public Task<Action> Preparation { get; } = preparation;
        public Action? StepAfterCommit;
    }
    private TimingBatch? timingBatch;
    internal Rect TimingApplyAllBounds { get; private set; }

    private static void ApplyRedPoint(MapDocument map, TimingPoint? before, TimingPoint after, TimingApplyOptions options)
    {
        var points = map.TimingPoints.Select(p => p == before ? after : p).ToList();
        if (before is null || !map.TimingPoints.Contains(before)) points.Add(after);
        TimingEditing.Apply(map, points, before is null ? [] : [(before, after)], options);
    }

    private static TimingPoint[] RedLines(MapDocument map) => map.TimingPoints.Where(p => p.Uninherited)
        .OrderBy(p => p.TimeMs).ThenBy(p => p.SourceOrder).ToArray();

    private static bool MatchingTiming(TimingPoint[] source, TimingPoint[] target)
    {
        // Stable saves can change the last digits of a beat length without changing the timing.
        static string Precision(double value) => value.ToString("G15", CultureInfo.InvariantCulture);
        return source.Length == target.Length && source.Zip(target).All(pair =>
            pair.First.TimeMs == pair.Second.TimeMs && pair.First.Meter == pair.Second.Meter
            && (pair.First.BeatLengthMs == pair.Second.BeatLengthMs || Precision(pair.First.BeatLengthMs) == Precision(pair.Second.BeatLengthMs)));
    }

    private bool ApplyPageTiming(string label, TimingPoint? before, TimingPoint after, bool share)
    {
        var options = new TimingApplyOptions(Scale: timingMoveNotes, OffsetMarkers: timingMoveMarkers);
        if (!share || !timingApplyAll || DifficultyCount < 2 || before is null || !Document.TimingPoints.Contains(before))
            return Edit(label, () => ApplyRedPoint(Document, before, after, options));
        if (before.BeatLengthMs == after.BeatLengthMs && before.TimeMs == after.TimeMs) return true;
        if (notesLocked) { SetNotice(L.Get("assist.locked")); return false; }
        if (SliderConversionBusy || SynchronizationBusy || difficulties.Any(d => d.History.HasActiveTransaction))
        { SetNotice(L.Get("sync.waitHelp")); return false; }

        var source = RedLines(Document);
        int section = Array.IndexOf(source, before);
        var targets = difficulties.Where((d, i) => d.History == history ||
                (DifficultySyncState(i) is WorkspaceSyncState.Local or WorkspaceSyncState.Current or WorkspaceSyncState.Missing)
                && MatchingTiming(source, RedLines(d.History.Document)))
            .Select(d => (Session: d, Before: d.History.Document.DeepClone())).ToArray();
        bool compensation = compensateTinyDroplets;
        string language = L.Language;
        bool changeBpm = before.BeatLengthMs != after.BeatLengthMs;

        Action Prepare()
        {
            var versions = new List<(EditorHistory, MapDocument)>();
            foreach (var (session, original) in targets)
            {
                var map = original.DeepClone();
                var red = RedLines(map)[section];
                var updated = TimingEditing.Copy(red);
                updated.TimeMs = after.TimeMs;
                if (changeBpm) updated.BeatLengthMs = after.BeatLengthMs;
                ApplyRedPoint(map, red, updated, options);
                if (SliderRepresentationEditing.NeedsLegacyDropletRefresh(original, map))
                {
                    var result = SliderRepresentationEditing.RefreshLegacyDroplets(map, compensation, original);
                    if (!result.Success) throw new InvalidDataException(string.Join(L.Get("editor.diagnostics.separator"), result.Diagnostics));
                }
                EditorHistory.PrepareDetachedCommit(original, map);
                versions.Add((session.History, map));
            }
            return () =>
            {
                if (language != L.Language || compensation != compensateTinyDroplets
                    || targets.Any(t => !difficulties.Contains(t.Session) || !t.Before.ContentEquals(t.Session.History.Document)))
                    throw new InvalidOperationException(L.Get("collab.stale"));
                EditorHistory.CommitPreparedVersions(label, versions);
                timingError = "";
                ResetHitsounds();
                SetNotice(L.Get("timing.appliedAll", targets.Length, DifficultyCount));
            };
        }

        if (targets.Any(t => t.Before.ImportedSliders.Count > 0 || t.Before.Tracks.Count > 0 || t.Before.SliderMultiplierOverride is not null))
        {
            sliderDialogHits.Clear();
            timingBatch = new(Task.Run(Prepare));
            SetNotice(L.Get("sync.applying"));
            return true;
        }
        try { var commit = Prepare(); commit(); return true; }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or InvalidDataException)
        { SetNotice(error.Message); return false; }
    }

    private void PumpTimingBatch()
    {
        if (timingBatch is not { Preparation.IsCompleted: true } batch) return;
        timingBatch = null;
        try
        {
            var commit = batch.Preparation.GetAwaiter().GetResult();
            commit();
            batch.StepAfterCommit?.Invoke();
        }
        catch (Exception error) { StatusMessage = timingError = L.Reformat(error.Message); }
    }
}
