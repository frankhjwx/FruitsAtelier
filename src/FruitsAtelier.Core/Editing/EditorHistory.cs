using L = FruitsAtelier.Localization.Strings;
namespace FruitsAtelier.Core;

public sealed class EditorHistory
{
    private sealed record Change(string Label, MapDocument Before, MapDocument After, Action<bool, MapDocument, MapDocument>? RestoreRelated);

    private readonly Stack<Change> undo = new();
    private readonly Stack<Change> redo = new();
    private readonly ImportedSliderLengthCache breakSliderLengths = new();
    private MapDocument baseline;
    private MapDocument? transactionStart;
    private long transactionVersion;
    private string transactionLabel = "";
    private Action<bool, MapDocument, MapDocument>? transactionRelated;
    private object resourceState = new(), savedResourceState = new();

    public EditorHistory(MapDocument document)
    {
        Document = document.DeepClone();
        baseline = Document.DeepClone();
        savedResourceState = resourceState;
    }

    public MapDocument Document { get; private set; }
    public long ContentRevision { get; private set; }
    public bool HasDocumentChanges => !Document.ContentEquals(baseline);
    public bool IsDirty => resourceState != savedResourceState || HasDocumentChanges;
    public bool CanUndo => undo.Count > 0;
    public bool CanRedo => redo.Count > 0;
    public bool CanUndoDocumentOnly => undo.TryPeek(out var change) && change.RestoreRelated is null;
    public bool CanRedoDocumentOnly => redo.TryPeek(out var change) && change.RestoreRelated is null;
    public bool HasActiveTransaction => transactionStart is not null;
    public bool LastCommitBlockedBySectionLock { get; private set; }
    public bool RejectLockedSectionEdit()
    {
        if (transactionStart is null || !CollaborationSectionEditing.ChangesLockedContent(transactionStart, Document)) return false;
        Cancel();
        LastCommitBlockedBySectionLock = true;
        return true;
    }
    public long ActiveTransactionVersion => transactionStart is null ? 0 : transactionVersion;
    public MapDocument CaptureTransactionStart() => transactionStart?.DeepClone()
        ?? throw new InvalidOperationException(L.Get("core.history.activeEdit"));
    public bool TryCommitPreparedTransaction(long version, MapDocument expected, MapDocument prepared)
    {
        if (!HasActiveTransaction || version != transactionVersion || !Document.ContentEquals(expected)) return false;
        if (CollaborationSectionEditing.ChangesLockedContent(transactionStart!, prepared)) { Cancel(); return false; }
        Document = prepared;
        Commit(reconcileContent: false);
        return true;
    }
    public static bool PrepareDetachedCommit(MapDocument before, MapDocument prepared)
    {
        var breaks = OsuTimeline.Breaks(prepared);
        var lengths = new ImportedSliderLengthCache();
        bool flagsChanged = AutoComboResolver.Reconcile(before, prepared, lengths);
        OsuTimeline.ReconcileBreaks(before, prepared, lengths);
        return flagsChanged || !breaks.SequenceEqual(OsuTimeline.Breaks(prepared));
    }
    public bool TransactionNeedsLegacyDropletRefresh => transactionStart is not null
        && SliderRepresentationEditing.NeedsLegacyDropletRefresh(transactionStart, Document);
    public bool TransactionChangesSliderGeometry(IEnumerable<Guid> ids, bool ignoreSliderVelocity = false, bool ignoreDropletMode = false)
    {
        if (transactionStart is null) return false;
        var protectedIds = ids.ToHashSet();
        if (protectedIds.Count == 0) return false;
        var tracks = Document.Tracks.ToDictionary(t => t.Id);
        var sliders = Document.ImportedSliders.ToDictionary(s => s.Id);
        foreach (var track in transactionStart.Tracks.Where(t => protectedIds.Contains(t.Id)))
        {
            if (!tracks.TryGetValue(track.Id, out var current)) return true;
            if (track.ContentEquals(current)) continue;
            var shape = current.DeepClone();
            shape.OriginalLine = track.OriginalLine;
            shape.BpmMultiplier = track.BpmMultiplier;
            if (ignoreSliderVelocity) shape.SliderVelocityMultiplier = track.SliderVelocityMultiplier;
            if (ignoreDropletMode) shape.DropletMode = track.DropletMode;
            shape.StreamNewComboOffsets.Clear(); shape.StreamNewComboOffsets.AddRange(track.StreamNewComboOffsets);
            if (!track.ContentEquals(shape)) return true;
        }
        foreach (var slider in transactionStart.ImportedSliders.Where(s => protectedIds.Contains(s.Id)))
        {
            if (!sliders.TryGetValue(slider.Id, out var current)) return true;
            if (slider.ContentEquals(current)) continue;
            var shape = current.DeepClone(); shape.OriginalLine = slider.OriginalLine;
            shape.BpmMultiplier = slider.BpmMultiplier;
            if (ignoreSliderVelocity) shape.SliderVelocityMultiplier = slider.SliderVelocityMultiplier;
            if (ignoreDropletMode) shape.DropletMode = slider.DropletMode;
            if (!slider.ContentEquals(shape)) return true;
        }
        return false;
    }
    public SliderRepresentationResult RefreshLegacyDroplets(bool compensateTinyDroplets = true)
        => transactionStart is not null && SliderRepresentationEditing.NeedsLegacyDropletRefresh(transactionStart, Document)
            ? SliderRepresentationEditing.RefreshLegacyDroplets(Document, compensateTinyDroplets, transactionStart)
            : new(true, []);
    public string UndoLabel => undo.TryPeek(out var change) ? change.Label : "";

    public void MarkSaved()
    {
        if (transactionStart is not null) throw new InvalidOperationException(L.Get("core.history.saveDuringEdit"));
        MarkSaved(Document);
    }

    // A background save acknowledges its frozen snapshot, including while a newer edit is active.
    public void MarkSaved(MapDocument savedDocument) { baseline = savedDocument.DeepClone(); savedResourceState = resourceState; }

    // The caller transfers a detached baseline prepared by its completed save worker.
    public void AdoptSavedSnapshot(MapDocument savedDocument) { baseline = savedDocument; savedResourceState = resourceState; }

    public MapDocument CaptureSavedDocument() => baseline.DeepClone();

    public void DiscardDocumentChanges()
    {
        if (HasActiveTransaction) throw new InvalidOperationException(L.Get("core.history.activeEdit"));
        if (!HasDocumentChanges) return;
        // Keep history through the save point, which may be ahead of the current version after Undo.
        var saved = redo.TakeWhile(c => c.RestoreRelated is null).FirstOrDefault(c => c.After.ContentEquals(baseline));
        if (saved is not null)
        {
            while (redo.TryPop(out var change))
            {
                undo.Push(change);
                if (ReferenceEquals(change, saved)) break;
            }
        }
        else
            while (undo.TryPop(out var change) && !change.Before.ContentEquals(baseline)) { }
        redo.Clear();
        Document = CaptureSavedDocument();
        breakSliderLengths.Retain(Document);
        ContentRevision++;
    }

    public void EditResources(string label, Action<bool> transition)
    {
        if (HasActiveTransaction) throw new InvalidOperationException(L.Get("core.history.activeEdit"));
        var before = resourceState;
        var after = new object();
        transition(true);
        resourceState = after;
        undo.Push(new(label, Document.DeepClone(), Document.DeepClone(), (forward, _, _) =>
        {
            transition(forward);
            resourceState = forward ? after : before;
        }));
        redo.Clear(); ContentRevision++;
    }

    // A set-wide edit may change only sibling documents and still needs an undo step here.
    public void EditRelatedDocuments(string label, Action<bool> transition)
    {
        if (HasActiveTransaction) throw new InvalidOperationException(L.Get("core.history.activeEdit"));
        var snapshot = Document.DeepClone();
        transition(true);
        undo.Push(new(label, snapshot, Document.DeepClone(), (forward, _, _) => transition(forward)));
        redo.Clear(); ContentRevision++;
    }

    public void Begin(string label, Action<bool, MapDocument, MapDocument>? restoreRelated = null)
    {
        if (transactionStart is not null) throw new InvalidOperationException(L.Get("core.history.activeEdit"));
        LastCommitBlockedBySectionLock = false;
        transactionStart = Document.DeepClone();
        transactionVersion++;
        transactionLabel = label;
        transactionRelated = restoreRelated;
    }

    public void Commit() => Commit(reconcileContent: true);

    private void Commit(bool reconcileContent)
    {
        LastCommitBlockedBySectionLock = false;
        if (transactionStart is null) return;
        if (reconcileContent) AutoComboResolver.Reconcile(transactionStart, Document, breakSliderLengths);
        if (RejectLockedSectionEdit()) { LastCommitBlockedBySectionLock = true; return; }
        // Break changes belong to the same undo step as the notes that occupy them.
        if (reconcileContent) OsuTimeline.ReconcileBreaks(transactionStart, Document, breakSliderLengths);
        breakSliderLengths.Retain(Document);
        if (!Document.ContentEquals(transactionStart))
        {
            undo.Push(new Change(transactionLabel, transactionStart, Document.DeepClone(), transactionRelated));
            redo.Clear();
            ContentRevision++;
        }
        transactionStart = null;
        transactionLabel = "";
        transactionRelated = null;
    }

    public void Cancel()
    {
        if (transactionStart is null) return;
        Document = transactionStart;
        transactionStart = null;
        transactionLabel = "";
        transactionRelated = null;
    }

    // Each prepared document is detached and transfers to its history after every target passes validation.
    public static void CommitPreparedVersions(string label, IReadOnlyList<(EditorHistory History, MapDocument Document)> versions)
    {
        foreach (var (history, document) in versions)
        {
            if (history.HasActiveTransaction) throw new InvalidOperationException(L.Get("core.history.activeEdit"));
            OsuBeatmapReader.Validate(document);
            if (CollaborationSectionEditing.ChangesLockedContent(history.Document, document))
                throw new InvalidOperationException(L.Get("collab.locked"));
        }

        var owners = versions.Select(v => new WeakReference<EditorHistory>(v.History)).ToArray();
        bool restoring = false;
        void Follow(bool forward, MapDocument _, MapDocument __)
        {
            if (restoring) return;
            restoring = true;
            try
            {
                // Only follow this edit at the top of a sibling's stack. Later local edits take precedence.
                foreach (var owner in owners)
                {
                    if (!owner.TryGetTarget(out var history) || history.HasActiveTransaction) continue;
                    var stack = forward ? history.redo : history.undo;
                    if (!stack.TryPeek(out var next) || next.RestoreRelated != Follow) continue;
                    if (forward) history.Redo(); else history.Undo();
                }
            }
            finally { restoring = false; }
        }
        foreach (var (history, document) in versions)
        {
            history.Begin(label, Follow);
            history.Document = document;
            history.Commit(reconcileContent: false);
        }
    }

    public void RestoreVersion(string label, MapDocument document, Action<bool, MapDocument, MapDocument>? restoreRelated = null)
    {
        OsuBeatmapReader.Validate(document);
        Begin(label, restoreRelated);
        Document = document.DeepClone();
        // A complete historical snapshot already owns its authored break intervals.
        if (!Document.ContentEquals(transactionStart!))
        {
            undo.Push(new Change(label, transactionStart!, Document.DeepClone(), transactionRelated));
            redo.Clear();
            ContentRevision++;
        }
        transactionStart = null;
        transactionLabel = "";
        transactionRelated = null;
    }

    public void Undo()
    {
        if (transactionStart is not null) { Cancel(); return; }
        if (!undo.TryPop(out var change)) return;
        var previous = Document;
        Document = change.Before.DeepClone();
        try { change.RestoreRelated?.Invoke(false, previous, Document); }
        catch { Document = previous; undo.Push(change); throw; }
        redo.Push(change);
        ContentRevision++;
    }

    public void Redo()
    {
        if (transactionStart is not null) { Cancel(); return; }
        if (!redo.TryPop(out var change)) return;
        var previous = Document;
        Document = change.After.DeepClone();
        try { change.RestoreRelated?.Invoke(true, previous, Document); }
        catch { Document = previous; redo.Push(change); throw; }
        undo.Push(change);
        ContentRevision++;
    }

    public void Reset(MapDocument document)
    {
        resourceState = savedResourceState = new object();
        ContentRevision++;
        Document = document.DeepClone();
        breakSliderLengths.Retain(Document);
        baseline = Document.DeepClone();
        undo.Clear();
        redo.Clear();
        transactionStart = null;
        transactionLabel = "";
        transactionRelated = null;
    }

    // Shared project metadata must survive unrelated difficulty-local undo steps.
    // Leave the saved baseline intact so these changes still mark the difficulty dirty.
    public void RebaseSharedMetadata(Action<MapDocument> update)
    {
        update(Document);
        ContentRevision++;
        foreach (var change in undo.Concat(redo)) { update(change.Before); update(change.After); }
        if (transactionStart is not null) update(transactionStart);
    }
}
