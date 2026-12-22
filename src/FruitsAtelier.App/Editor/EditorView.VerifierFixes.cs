using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    [Flags]
    private enum VerifierFixCategory { Objects = 1, Timing = 2, Kiai = 4, All = 7, Conflicts = 8, Duplicates = 16 }
    private const string TimingChecks = "MapsetVerifier.Checks.AllModes.Timing.";
    private static VerifierFixCategory? VerifierFixFor(string check, string level) => (check, level) switch
    {
        (TimingChecks + "CheckUnsnaps", "Minor") => VerifierFixCategory.Objects,
        (MapsetVerifierClient.TimingOffsetsCheck, "Minor") => VerifierFixCategory.Timing,
        (TimingChecks + "CheckKiaiUnsnap", "Minor") => VerifierFixCategory.Kiai,
        (TimingChecks + "CheckConcurrentLines", "Minor") => VerifierFixCategory.Conflicts,
        (TimingChecks + "CheckConcurrentLines", "Problem") => VerifierFixCategory.Duplicates,
        _ => null
    };

    private sealed record VerifierFixPrompt(EditorHistory Owner, long Revision, Guid Difficulty,
        VerifierFixCategory Category, int Objects, int Timing, int Kiai, IReadOnlySet<double>? Offsets);
    private VerifierFixPrompt? verifierFixPrompt;
    public bool VerifierFixPromptVisible => verifierFixPrompt is not null;

    private static IEnumerable<double> VerifierTimes(MapsetVerifierIssue issue) =>
        MapsetVerifierClient.Tokenize(issue.Message).Where(t => t.TimeMs.HasValue).Select(t => t.TimeMs!.Value);

    private void OfferVerifierFix(Guid difficulty, VerifierFixCategory category, IEnumerable<MapsetVerifierIssue> group)
    {
        if (difficulty != difficulties[activeDifficulty].Id || !ClipboardInteractionReady || MapsetVerifierBusy
            || IsTestplaying || history.HasActiveTransaction || LegacyDropletRefreshBusy) return;
        if (verifierRefreshPending || !VerifierRevisionsCurrent)
        { RefreshMapsetVerifier(); return; }
        if (category is VerifierFixCategory.Conflicts or VerifierFixCategory.Duplicates)
        {
            StartVerifierFix(difficulty, category, group.SelectMany(i => VerifierTimes(i).Take(1)).ToHashSet());
            return;
        }
        var offsets = verifierReport?.Difficulties.FirstOrDefault(d => d.Id == difficulty)?.Issues
            .Where(i => VerifierFixFor(i.Check, i.Level) == VerifierFixCategory.Objects)
            .SelectMany(i => VerifierTimes(i).Take(1)).ToHashSet();
        if (offsets is { Count: 0 } && category != VerifierFixCategory.Objects) offsets = null;
        int timing = TimingAlignment.Analyze(Document, alignObjects: false).TimingPointCount;
        int kiai = KiaiTimingEditing.CountOffsets(Document);
        if (category == VerifierFixCategory.Objects && timing == 0 && kiai == 0)
        { StartVerifierFix(difficulty, category, offsets); return; }
        int objects = TimingAlignment.Analyze(Document, alignTimingPoints: false, verifierOffsets: offsets).ObjectCount;
        if (category != VerifierFixCategory.Objects && objects > 0
            || category != VerifierFixCategory.Timing && timing > 0
            || category != VerifierFixCategory.Kiai && kiai > 0)
        {
            verifierFixPrompt = new(history, history.ContentRevision, difficulty, category, objects, timing, kiai, offsets);
            sliderDialogHits.Clear();
        }
        else StartVerifierFix(difficulty, category, offsets);
    }

    public void AnswerVerifierFix(bool includeOtherSections)
    {
        if (verifierFixPrompt is not { } prompt) return;
        verifierFixPrompt = null; sliderDialogHits.Clear();
        if (!ReferenceEquals(prompt.Owner, history) || prompt.Revision != history.ContentRevision || !VerifierRevisionsCurrent
            || MapsetVerifierBusy || verifierRefreshPending || history.HasActiveTransaction
            || prompt.Difficulty != difficulties[activeDifficulty].Id) return;
        StartVerifierFix(prompt.Difficulty, includeOtherSections ? VerifierFixCategory.All : prompt.Category, prompt.Offsets);
    }

    private void CancelVerifierFixPrompt()
    {
        verifierFixPrompt = null; sliderDialogHits.Clear();
    }

    private void StartVerifierFix(Guid difficulty, VerifierFixCategory category, IReadOnlySet<double>? timestamps)
    {
        var snapshot = Document.DeepClone();
        bool compensation = compensateTinyDroplets;
        verifierCleanupHistory = history; verifierCleanupRevision = history.ContentRevision;
        verifierCleanupDifficulty = difficulty; verifierCleanupCompensation = compensation;
        verifierCleanupCategory = category;
        verifierCleanupTask = Task.Run(() =>
        {
            if (category is VerifierFixCategory.Conflicts or VerifierFixCategory.Duplicates)
                return VerifierTimingEditing.ResolveLines(snapshot, timestamps!, category == VerifierFixCategory.Duplicates, compensation);
            bool changed = false;
            if ((category & (VerifierFixCategory.Objects | VerifierFixCategory.Timing)) != 0)
            {
                var plan = TimingAlignment.Analyze(snapshot,
                    alignTimingPoints: category.HasFlag(VerifierFixCategory.Timing),
                    alignObjects: category.HasFlag(VerifierFixCategory.Objects), verifierOffsets: timestamps);
                if (plan.HasChanges) { TimingAlignment.Apply(snapshot, plan); changed = true; }
            }
            if (category.HasFlag(VerifierFixCategory.Kiai) && KiaiTimingEditing.Prepare(snapshot, compensation) is { } aligned)
            { snapshot = aligned; changed = true; }
            if (!changed) return null;
            _ = OsuBeatmapWriter.Serialize(snapshot, compensation);
            return snapshot;
        });
        _ = verifierCleanupTask.ContinueWith(t => { _ = t.Exception; }, TaskScheduler.Default);
    }

    private VerifierFixCategory verifierCleanupCategory;

    private void PumpVerifierFix()
    {
        if (verifierCleanupTask is not { IsCompleted: true } task) return;
        if (!ReferenceEquals(verifierCleanupHistory, history) || verifierCleanupRevision != history.ContentRevision
            || verifierCleanupDifficulty != difficulties[activeDifficulty].Id || verifierCleanupCompensation != compensateTinyDroplets)
        { verifierCleanupTask = null; verifierCleanupHistory = null; return; }
        if (!ClipboardInteractionReady || history.HasActiveTransaction || LegacyDropletRefreshBusy || IsTestplaying) return;
        verifierCleanupTask = null; verifierCleanupHistory = null;
        if (!task.IsCompletedSuccessfully)
        { StatusMessage = fieldError = task.Exception?.GetBaseException().Message ?? L.Get("mv.timingUnsafe"); return; }
        bool offsets = (verifierCleanupCategory & VerifierFixCategory.All) != 0;
        if (task.Result is not { } candidate) { StatusMessage = L.Get(offsets ? "mv.noOffsets" : "mv.noSafeFix"); return; }
        if (notesLocked && verifierCleanupCategory is VerifierFixCategory.Objects or VerifierFixCategory.All)
        { StatusMessage = L.Get("assist.locked"); return; }
        history.Begin(L.Get(offsets ? "timingAlignment.undo" : "mv.title"));
        try
        {
            Document.Fruits.Clear(); Document.Fruits.AddRange(candidate.Fruits);
            Document.Tracks.Clear(); Document.Tracks.AddRange(candidate.Tracks);
            Document.ImportedSliders.Clear(); Document.ImportedSliders.AddRange(candidate.ImportedSliders);
            Document.BananaShowers.Clear(); Document.BananaShowers.AddRange(candidate.BananaShowers);
            Document.TimingPoints.Clear(); Document.TimingPoints.AddRange(candidate.TimingPoints);
            Document.DurationMs = candidate.DurationMs;
            CommitContentHistory();
            if (history.LastCommitBlockedBySectionLock || LegacyDropletRefreshBusy) return;
            convertedSnapshot = null;
            verifierReport = null; verifierLayout = null; verifierRuns.Clear();
            RefreshMapsetVerifier();
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or InvalidDataException)
        { history.Cancel(); StatusMessage = fieldError = error.Message; }
    }

    private void DrawVerifierFixPrompt(ICanvas c, Rect rect)
    {
        var prompt = verifierFixPrompt!;
        c.Text(L.Get("mv.relatedOffsetsTitle"), rect.X + 22, rect.Y + 20, 18, Foreground, rect.Width - 44, true);
        c.Text(L.Get("mv.relatedOffsetsQuestion"), rect.X + 22, rect.Y + 63, 13, Muted, rect.Width - 44);
        c.Text(L.Get("timingAlignment.objects", prompt.Objects), rect.X + 22, rect.Y + 104, 13, Foreground, rect.Width - 44);
        c.Text(L.Get("timingAlignment.points", prompt.Timing), rect.X + 22, rect.Y + 134, 13, Foreground, rect.Width - 44);
        c.Text(L.Get("mv.kiaiOffsets", prompt.Kiai), rect.X + 22, rect.Y + 164, 13, Foreground, rect.Width - 44);
        Button(c, new(rect.X + 22, rect.Bottom - 58, 100, 36), L.Get("sliderBatch.cancel"), CancelVerifierFixPrompt);
        Button(c, new(rect.Right - 350, rect.Bottom - 58, 158, 36), L.Get("mv.fixThisSection"), () => AnswerVerifierFix(false));
        Button(c, new(rect.Right - 180, rect.Bottom - 58, 158, 36), L.Get("mv.fixAllSections"), () => AnswerVerifierFix(true), true);
        sliderDialogHits.AddRange(hits);
    }
}
