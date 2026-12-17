using L = FruitsAtelier.Localization.Strings;
using FruitsAtelier.Core;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private bool EditSliderRepresentation(string label, Action change, bool conversion = true)
    {
        bool previous = osuAllowSliderConversion;
        osuAllowSliderConversion |= conversion;
        try { return Edit(label, change); }
        finally { osuAllowSliderConversion = previous; }
    }

    private readonly HashSet<Guid> pendingImplicitSliderConversions = [];
    private void ExtendSlider(Guid id, MapPoint target)
    {
        if (Document.Tracks.FirstOrDefault(t => t.Id == id) is not { } track || track.Nodes.Count < 2) return;
        if (target.TimeMs < CurveMath.EndTimeMs(track) + CurveMath.MinimumAnchorSpacingMs) return;
        var node = new Anchor { TimeMs = target.TimeMs, X = target.X };
        if (!Edit(L.Get("editor.command.extendSlider"), () =>
        {
            // Preserve all existing segments and incoming endpoint handles.
            // The added segment belongs to the base path, so every repeat extends.
            track.Nodes[^1].HandleOut = default;
            track.Nodes[^1].OutgoingKind = CurveKind.Linear;
            track.Nodes.Add(node);
            Document.DurationMs = Math.Max(Document.DurationMs, CurveMath.EndTimeMs(track));
        })) return;
        Select(node.Id, track.Id);
        tool = Tool.Select;
    }

    private void ConvertSelectedImportedSliders()
    {
        if (!ClipboardInteractionReady || notesLocked) return;
        var ids = ClipboardSelectedParentIds();
        if (ids.Count > 1) StartSliderBatch([activeDifficulty], ids);
        else if (SelectedImportedSlider is { } slider) ConvertSelectedImportedSlider(slider.Id);
    }

    private ImportedSliderEditResult ConvertImportedSlider(Guid id, CatchConversionCache? cache = null)
    {
        if (!osuAllowSliderConversion)
        {
            ShowSliderCanvasChoice([id]);
            throw new InvalidOperationException(StatusMessage);
        }
        var batch = SliderImportEditing.ConvertFollowingMap(Document, [id]);
        if (batch.Tracks.Count == 0) throw new InvalidOperationException(batch.Failures[0].Reason);
        var result = new ImportedSliderEditResult(batch.Tracks[0], []);
        if (drag != DragKind.None && Document.DerandomizeDroplets is null) pendingImplicitSliderConversions.Add(id);
        return result;
    }

    private void ConvertSelectedImportedSlider(Guid id)
    {
        string notice = "";
        osuAllowSliderConversion = true;
        try
        {
            if (!Edit(L.Get("editor.command.editImportedSlider"), () =>
            {
                var result = SliderRepresentationEditing.ConvertToTrack(Document, id);
                if (!result.Success) throw new InvalidOperationException(string.Join(L.Get("editor.diagnostics.separator"), result.Diagnostics));
                Document.DerandomizeDroplets = Document.DerandomizeFSliderDroplets;
                notice = string.Join(L.Get("editor.diagnostics.separator"), result.Diagnostics);
            })) return;
            if (IsOsuCanvas) SelectObjects([id], id);
            else SelectAnchors(Document.Tracks.Single(track => track.Id == id), []);
            StatusMessage = notice.Length == 0 ? L.Get("editor.status.importedSliderEditable") : notice;
        }
        finally { osuAllowSliderConversion = false; }
    }
}
