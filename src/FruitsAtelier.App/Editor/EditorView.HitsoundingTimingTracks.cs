using System.Globalization;
using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private const float HitsoundingTimingRowHeight = 24;
    private const uint HitsoundingKiaiOn = 0xD89532, HitsoundingKiaiOff = 0x54728C;
    private readonly List<(Rect Bounds, TimingPoint Point)> hitsoundingBpmBoxes = [];
    private (Rect Bounds, string Text)? hitsoundingTimingTooltip;
    private sealed record HitsoundingTimingRun(double Start, double End, double Value, string Text, uint Colour);
    private HitsoundingTimingRun[][] hitsoundingTimingRuns = [];
    private HitsoundingTimingLabel[]? hitsoundingRunSource;
    private double hitsoundingRunDelta;
    private string? hitsoundingRunLanguage;

    private const string HitsoundingSetField = "hitsounding:set", HitsoundingVolumeField = "hitsounding:volume";
    private Rect hitsoundingTimingInputBounds;
    private string hitsoundingTimingInitial = "";
    private (int Bank, int Index, int Volume) hitsoundingTimingOriginal;
    private TimingPoint? hitsoundingTimingEdit;
    private readonly Dictionary<SoundTag, SoundTag> hitsoundingTimingTags = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<(CatchObjectKind, HitSampleSettings), IReadOnlyList<Hitsound>> hitsoundingTimingSamples = [];
    private bool EditingTimingSamples => hitsoundingTimingEdit is not null || timingHelperVolumeDrag is not null;
    private bool HitsoundingTimingFocused => textEditor.Field is HitsoundingSetField or HitsoundingVolumeField
        && HitsoundingPageVisible && DockContentInputAvailable;

    private void BeginHitsoundingTimingInput(bool sampleSet, string bank, TimingPoint point)
    {
        if (history.HasActiveTransaction || !Document.TimingPoints.Contains(point)) return;
        hitsoundingTimingOriginal = (point.SampleSet, point.SampleIndex, point.Volume);
        editBuffer = hitsoundingTimingInitial = sampleSet ? $"{bank}:{point.SampleIndex}" : point.Volume.ToString(CultureInfo.InvariantCulture);
        SelectInput(sampleSet ? HitsoundingSetField : HitsoundingVolumeField, editBuffer);
    }

    private (int Bank, int Index, int Volume) HitsoundingTimingValue()
    {
        // An unchanged displayed bank may be inherited from the map.
        var original = hitsoundingTimingOriginal;
        if (editBuffer.Equals(hitsoundingTimingInitial, StringComparison.OrdinalIgnoreCase)) return original;
        if (textEditor.Field == HitsoundingSetField)
        {
            if (editBuffer.Length < 3 || editBuffer[1] != ':') return original;
            int bank = editBuffer[0] switch { 'N' or 'n' => 1, 'S' or 's' => 2, 'D' or 'd' => 3, _ => 0 };
            if (bank != 0 && int.TryParse(editBuffer.AsSpan(2), NumberStyles.None, CultureInfo.InvariantCulture, out int index)
                && index <= MaxHitsoundIndex) return (bank, index, original.Volume);
        }
        else if (int.TryParse(editBuffer, NumberStyles.None, CultureInfo.InvariantCulture, out int volume) && volume is >= 5 and <= 100)
            return (original.Bank, original.Index, volume);
        return original;
    }

    private void InsertHitsoundingTimingText(string text)
    {
        editBuffer = InsertInput(textEditor.Field, editBuffer, text, 30);
        UpdateHitsoundingTimingInput();
    }

    private void UpdateHitsoundingTimingInput()
    {
        if (hitsoundingSelectedTiming is not { } point) return;
        var value = HitsoundingTimingValue();
        if (value == (point.SampleSet, point.SampleIndex, point.Volume)) return;
        if (hitsoundingTimingEdit is null)
        {
            history.Begin(L.Get("timing.edit"));
            hitsoundingTimingEdit = point;
        }
        (point.SampleSet, point.SampleIndex, point.Volume) = value;
        RefreshHitsoundingTimingInput();
    }

    private void EndHitsoundingTimingInput(bool cancel = false)
    {
        if (textEditor.Field is not (HitsoundingSetField or HitsoundingVolumeField)) return;
        textEditor.Field = "";
        textSelecting = false;
        hitsoundingTimingInputBounds = default;
        if (hitsoundingTimingEdit is not { } point) return;
        hitsoundingTimingEdit = null;
        // Restore in place so the interval and inspector keep their point references.
        if (cancel) (point.SampleSet, point.SampleIndex, point.Volume) = hitsoundingTimingOriginal;
        CommitContentHistory();
        if (history.LastCommitBlockedBySectionLock)
        {
            // A rejected edit replaces the document, including every cached timing reference.
            convertedSnapshot = null;
            hitsoundConversion = hitsoundingConversion = null;
        }
        RefreshHitsoundingTimingInput();
    }

    private void RefreshHitsoundingTimingInput()
    {
        hitsoundingTimingTags.Clear();
        hitsoundingTimingSamples.Clear();
        hitsoundingRunSource = null;
        RequestStopHitsounds?.Invoke(); scheduledThrough = null;
    }

    private SoundTag LiveHitsoundingTag(SoundTag tag, ConvertedCatchObject note)
    {
        // Resolve just the visible tags once per input value, retaining the committed lane layout.
        if (hitsoundingTimingTags.TryGetValue(tag, out var current)) return current;
        var resolver = hitsoundPlaybackResolver!;
        var settings = resolver.Describe(note);
        if (!hitsoundingTimingSamples.TryGetValue((note.Kind, settings), out var resolved))
            hitsoundingTimingSamples[(note.Kind, settings)] = resolved = resolver.Resolve(note);
        var sounds = resolved.Where(s => HitsoundingSoundLane(s) == tag.Lane).ToArray();
        if (sounds.Length == 0) return tag;
        int index = settings.Index;
        string label = HitsoundingBankLabel(sounds);
        string digits = index.ToString(CultureInfo.InvariantCulture);
        string widthText = digits.Length > label.Length ? digits : label;
        return hitsoundingTimingTags[tag] = tag with { Label = label, Index = index, Sounds = sounds,
            WidthText = widthText.Length > tag.WidthText.Length ? widthText : tag.WidthText };
    }

    private void DrawHitsoundingTimingInput(ICanvas c, Rect selection)
    {
        if (!HitsoundingTimingFocused) return;
        if (selection.Width <= 0) { EndHitsoundingTimingInput(); return; }
        bool sampleSet = textEditor.Field == HitsoundingSetField;
        float inputWidth = Math.Clamp(c.MeasureText(editBuffer, 12) + 14, 32, 68);
        float w = Math.Min(hitsoundingGridBounds.Width, Math.Max(selection.Width, inputWidth));
        float x = Math.Min(selection.X, hitsoundingGridBounds.Right - w);
        float y = selection.Y + (sampleSet ? 0 : HitsoundingTimingRowHeight);
        var box = hitsoundingTimingInputBounds = new Rect(x, y, w, HitsoundingTimingRowHeight - 2);
        hitsoundingTimingTooltip = null;
        c.Fill(box, Chrome(0x273638, SelectedSurface), 3);
        c.Stroke(box, Accent, 1.5f, 3);
        DrawInputText(c, new(x + 5, y + 3, Math.Max(1, w - 10), 16), editBuffer, 12, true, textEditor.Field);
    }

    private void RefreshHitsoundingTimingRuns()
    {
        var source = hitsoundingTimingPreview ?? hitsoundingTimingLabels;
        if (ReferenceEquals(source, hitsoundingRunSource) && hitsoundingRunDelta == hitsoundingTimingDelta && hitsoundingRunLanguage == L.Language) return;
        hitsoundingRunSource = source; hitsoundingRunDelta = hitsoundingTimingDelta; hitsoundingRunLanguage = L.Language;
        hitsoundingTimingRuns = new HitsoundingTimingRun[4][];
        for (int lane = 0; lane < 4; lane++)
        {
            var points = lane == 0 ? source.Where(p => p.Red).ToArray() : source;
            var runs = new List<HitsoundingTimingRun>();
            for (int i = 0; i < points.Length; i++)
            {
                var point = points[i];
                // Only the last point at a tied timestamp owns a non-empty interval.
                if (i + 1 < points.Length && points[i + 1].Time == point.Time) continue;
                double value = lane switch { 0 => TimingMap.EffectiveBeatLength(point.Point.BeatLengthMs), 1 => point.Index,
                    2 => point.Volume, _ => point.Point.Effects & 1 };
                string text = lane switch { 0 => TimingN(60000 / value), 1 => point.Index > 0 ? $"{point.Bank}:{point.Index}" : point.Bank,
                    2 => $"{point.Volume}%", _ => L.Get(value != 0 ? "inspector.on" : "inspector.off") };
                if (runs.Count > 0 && runs[^1].Value == value && runs[^1].Text == text) continue;
                if (runs.Count > 0) runs[^1] = runs[^1] with { End = point.Time };
                uint colour = lane == 0 ? 0xE77785u : lane == 3 ? value != 0 ? HitsoundingKiaiOn : HitsoundingKiaiOff : 0x72C686u;
                runs.Add(new(point.Time, double.PositiveInfinity, value, text, colour));
            }
            hitsoundingTimingRuns[lane] = runs.ToArray();
        }
    }

    private void DrawHitsoundingTimingTracks(ICanvas c, double start, double end, Rect selection)
    {
        RefreshHitsoundingTimingRuns();
        hitsoundingBpmBoxes.Clear(); hitsoundingTimingTooltip = null;
        float X(double time) => hitsoundingGridBounds.X + (float)((time - start) / hitsoundingSpan * hitsoundingGridBounds.Width);
        for (int lane = 0; lane < 4; lane++)
        {
            var runs = hitsoundingTimingRuns[lane];
            int lo = 0, hi = runs.Length;
            while (lo < hi) { int mid = (lo + hi) / 2; if (runs[mid].End <= start) lo = mid + 1; else hi = mid; }
            for (int i = lo; i < runs.Length && runs[i].Start < end; i++)
            {
                var run = runs[i];
                float left = X(Math.Max(start, run.Start)), right = X(Math.Min(end, run.End));
                if (right <= left) continue;
                var box = new Rect(left, hitsoundingBounds.Y + 53 + lane * HitsoundingTimingRowHeight, right - left, HitsoundingTimingRowHeight - 2);
                bool hovered = DockContentInputAvailable && box.Contains(mouseX, mouseY);
                c.Fill(box, Panel, 3); c.Fill(box, run.Colour, 3, hovered ? .4f : .25f); c.Stroke(box, run.Colour, 1, 3);
                float labelX = box.X + 6, textWidth = c.MeasureText(run.Text, 11, true);
                if (lane == 3 && selection.Width >= 32 && box.Contains(selection.X + selection.Width / 2, box.Y))
                {
                    float toggleX = selection.X + 3;
                    if (labelX + textWidth + 4 > toggleX) labelX = toggleX + 30;
                    c.Fill(new(toggleX, box.Y + 4, 26, 14), run.Value != 0 ? HitsoundingKiaiOn : HitsoundingKiaiOff, 7);
                    c.Circle(toggleX + (run.Value != 0 ? 19 : 7), box.Y + 11, 5, 0xFFFFFF);
                }
                float labelWidth = box.Right - labelX - 4;
                if (textWidth <= labelWidth)
                    c.Text(run.Text, labelX, box.Y + 4, 11, 0xFFFFFF, labelWidth, true);
                else if (hovered) hitsoundingTimingTooltip = (box, run.Text);
            }
        }
        // Hit regions retain the original red points even when equal BPM intervals merge visually.
        int first = 0, last = hitsoundingRedPoints.Length;
        while (first < last) { int mid = (first + last) / 2; if (hitsoundingRedPoints[mid].TimeMs < start) first = mid + 1; else last = mid; }
        for (int i = Math.Max(0, first - 1); i < hitsoundingRedPoints.Length && hitsoundingRedPoints[i].TimeMs <= end; i++)
        {
            var point = hitsoundingRedPoints[i];
            double until = i + 1 < hitsoundingRedPoints.Length ? hitsoundingRedPoints[i + 1].TimeMs : end;
            float left = X(Math.Max(start, point.TimeMs)), right = X(Math.Min(end, until));
            if (right <= left) continue;
            var box = new Rect(left, hitsoundingBounds.Y + 53, right - left, HitsoundingTimingRowHeight - 2);
            hitsoundingBpmBoxes.Add((box, point));
            if (hitsoundingSelectedTiming == point) c.Stroke(box, 0xE77785, 2.5f, 3);
        }
    }
}
