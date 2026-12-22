using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private (Guid Id, int Event)? hitsoundingSelected;
    private readonly List<(Rect Bounds, ConvertedCatchObject Note, int Lane)> hitsoundingSoundHits = [];
    private readonly Dictionary<(Guid, int), EventHitsound> hitsoundingPaint = [];
    private bool hitsoundingPainting, hitsoundingErase, hitsoundingHeadDrag;
    private float hitsoundingPaintX;
    private double hitsoundingHeadBefore;
    private int hitsoundingPaintLane;
    private (Guid Id, int Event)? inspectorSelection;
    private CatchConversionResult? inspectorConversion;
    private double inspectorTime;
    private bool inspectorPlaying;
    private TimingPoint? hitsoundingSelectedTiming, inspectorTimingSelection;
    private sealed class TimingHelperPoint(TimingPoint source)
    {
        public TimingPoint Source = source;
        public double Time { get => Source.TimeMs; set => Source.TimeMs = value; }
        public double BeatLength { get => Source.BeatLengthMs; set => Source.BeatLengthMs = value; }
        public int Bank { get => Source.SampleSet; set => Source.SampleSet = value; }
        public int Index { get => Source.SampleIndex; set => Source.SampleIndex = value; }
        public int Volume { get => Source.Volume; set => Source.Volume = value; }
        public int Meter { get => Source.Meter; set => Source.Meter = value; }
        public int Effects { get => Source.Effects; set => Source.Effects = value; }
    }
    private TimingHelperPoint[] timingHelperPoints = [];
    private TimingHelperPoint? timingHelperVolumeDrag;
    private Rect timingHelperVolumeTrack;
    private float timingHelperVolumeStartX;
    private bool timingHelperVolumeMoved;
    private void MoveTimingHelperVolume(float x)
    {
        if (timingHelperVolumeDrag is not { } entry) return;
        timingHelperVolumeMoved |= Math.Abs(x - timingHelperVolumeStartX) >= ContentDragThreshold;
        if (!timingHelperVolumeMoved) return;
        int volume = (int)Math.Round(Math.Clamp((x - timingHelperVolumeTrack.X) / Math.Max(1, timingHelperVolumeTrack.Width), 0, 1) * 100);
        if (entry.Volume == volume) return;
        entry.Volume = volume;
        RequestStopHitsounds?.Invoke(); scheduledThrough = null;
    }
    private void FinishTimingHelperVolume(bool cancel = false)
    {
        if (timingHelperVolumeDrag is null) return;
        timingHelperVolumeDrag = null;
        if (cancel) history.Cancel(); else CommitContentHistory();
        hitsoundConversion = null; hitsoundingConversion = null;
        RequestStopHitsounds?.Invoke(); scheduledThrough = null;
        inspectorConversion = null;
    }
    private int inspectorBank, inspectorIndex, inspectorVolume;
    private Rect hitsoundingInspectorBounds;
    private float hitsoundingInspectorScroll, hitsoundingInspectorScrollMaximum;
    private bool timingHelperScrolling;
    private float timingHelperScrollGrab;
    internal (Rect Track, Rect Thumb) TimingHelperScrollbar { get; private set; }
    private void MoveTimingHelperScroll(float y)
    {
        var (track, thumb) = TimingHelperScrollbar;
        float travel = track.Height - thumb.Height;
        hitsoundingInspectorScroll = travel <= 0 ? 0 : Math.Clamp((y - track.Y - timingHelperScrollGrab) / travel, 0, 1) * hitsoundingInspectorScrollMaximum;
    }
    private ConvertedCatchObject? HitsoundingSelectedNote => hitsoundingSelected is { } selected
        ? hitsoundingNoteLookup.GetValueOrDefault((selected.Id, selected.Event)) : null;
    private bool HitsoundingHeadHovered(float x, float y) => HitsoundingPageVisible && hitsoundingBounds.Contains(x, y)
        && Math.Abs(x - (hitsoundingGridBounds.X + hitsoundingGridBounds.Width * hitsoundingHeadRatio)) <= 6;

    private void RefreshHitsoundingInspector()
    {
        var note = HitsoundingSelectedNote;
        if (!ReferenceEquals(inspectorConversion, hitsoundingConversion) && hitsoundingSelectedTiming is not null && !Document.TimingPoints.Contains(hitsoundingSelectedTiming)) hitsoundingSelectedTiming = null;
        double time = hitsoundingSelectedTiming?.TimeMs ?? note?.TimeMs ?? playhead;
        bool changed = inspectorPlaying != AudioPlaying || inspectorTimingSelection != hitsoundingSelectedTiming || inspectorSelection != hitsoundingSelected || !ReferenceEquals(inspectorConversion, hitsoundingConversion);
        if (!changed && inspectorTime == time) return;
        if (inspectorTimingSelection != hitsoundingSelectedTiming || inspectorSelection != hitsoundingSelected) hitsoundingInspectorScroll = 0;
        inspectorSelection = hitsoundingSelected; inspectorConversion = hitsoundingConversion;
        inspectorTimingSelection = hitsoundingSelectedTiming; inspectorPlaying = AudioPlaying;
        timingHelperPoints = (hitsoundingSelectedTiming is { } selectedPoint ? new[] { selectedPoint }
            : !AudioPlaying || note is not null ? TimingHelperPointsAt(time) : []).Select(p => new TimingHelperPoint(p)).ToArray();
        inspectorTime = time;
        var sample = hitsoundingResolver!.Describe(new(Guid.Empty, 0, CatchObjectKind.Fruit, time - 5, 0, 0, 0, 0, true));
        inspectorBank = sample.NormalSet; inspectorIndex = sample.Index; inspectorVolume = sample.Volume;
    }
    private IEnumerable<TimingPoint> TimingHelperPointsAt(double time)
    {
        // Match the millisecond precision shown by Time(), including fractional snap positions.
        double timestamp = Math.Truncate(time);
        int lo = 0, hi = overviewTiming.Length;
        while (lo < hi) { int mid = (lo + hi) / 2; if (Math.Truncate(overviewTiming[mid].TimeMs) < timestamp) lo = mid + 1; else hi = mid; }
        for (int i = lo; i < overviewTiming.Length && Math.Truncate(overviewTiming[i].TimeMs) == timestamp; i++) yield return overviewTiming[i];
    }
    private void DrawHitsoundingInspector(ICanvas c, Rect r)
    {
        RefreshHitsoundingInspector();
        hitsoundingInspectorBounds = r;
        var nearby = TimingHelperNearbyRange();
        bool ramp = TimingHelperRampEndpoints() is not null;
        bool multiple = hitsoundingTimingSelection.Count > 1;
        float contentHeight = 186 + (ramp ? 76 : 0) + (timingHelperPoints.Length > 0
            ? timingHelperPoints.Sum(d => (d.Source.Uninherited ? 366 : 292) - (multiple ? 37 : 0)) + (timingHelperPoints.Length - 1) * 44 : 226);
        float nearbyHeight = nearby.Count > 0 ? 30 + nearby.Count * 20 : 0;
        float editorHeight = Math.Max(0, r.Height - nearbyHeight - 8);
        var nearbyBounds = TimingHelperNearbyBounds = new Rect(r.X + 10, r.Y + editorHeight + 8, Math.Max(0, r.Width - 20), nearbyHeight);
        r = new(r.X, r.Y, r.Width, editorHeight);
        hitsoundingInspectorScrollMaximum = Math.Max(0, contentHeight - r.Height);
        hitsoundingInspectorScroll = Math.Clamp(hitsoundingInspectorScroll, 0, hitsoundingInspectorScrollMaximum);
        int firstHit = hits.Count, firstField = fields.Count;
        c.Clip(r);
        float y = r.Y + 8 - hitsoundingInspectorScroll, x = r.X + 10, w = Math.Max(0, r.Width - 20);
        DrawTimingHelperHeader(c, new(x, y, w, 148)); y += 158;
        c.Line(x, y, x + w, y, Grid); y += 12;
        TimingHelperRampControls = default;
        if (ramp) DrawTimingHelperRamp(c, x, ref y, w);
        if (timingHelperPoints.Length > 0)
        {
            foreach (var entry in timingHelperPoints)
            {
                if (entry != timingHelperPoints[0])
                {
                    c.Text(L.Get(entry.Source.Uninherited ? "hitsounding.redPoint" : "hitsounding.greenPoint", Time(entry.Time)), x, y, 12,
                        entry.Source.Uninherited ? 0xE77785u : 0x72C686u, w, true); y += 28;
                }
                DrawTimingHelperPoint(c, x, ref y, w, entry);
                if (entry != timingHelperPoints[^1]) { c.Line(x, y, x + w, y, Grid); y += 16; }
            }
        }
        else
        {
            c.Text(L.Get("samples.sampleset"), x, y, 11, Muted, w); y += 18;
            for (int i = 0; i < 3; i++)
            {
                int bank = new[] { 2, 1, 3 }[i];
                Button(c, new(x + i * w / 3, y, w / 3 - 3, 28), L.Get(bank == 2 ? "timing.soft" : bank == 1 ? "timing.normal" : "timing.drum"), () => { inspectorBank = bank; }, inspectorBank == bank);
            }
            y += 38;
            Field(c, x, ref y, w, L.Get("hitsounding.index"), inspectorIndex, v => { inspectorIndex = ValidHsIndex(v); }, 80);
            fields[^1] = fields[^1] with { Preference = true };
            Field(c, x, ref y, w, L.Get("hitsounding.volume"), inspectorVolume, v => { inspectorVolume = (int)Math.Clamp(Math.Round(v), 0, 100); }, 80);
            fields[^1] = fields[^1] with { Preference = true };
            Button(c, new(x, y + 4, w, 48), L.Get("hitsounding.applyTiming"), ApplyHitsoundingTiming, fontSize: 10);
            Button(c, new(x, y + 56, w, 40), L.Get("hitsounding.applyAffecting"), ApplyHitsoundingAffectingTiming,
                enabled: overviewTiming.Any(p => p.TimeMs <= inspectorTime), fontSize: 10);
        }
        c.Unclip();
        for (int i = firstHit; i < hits.Count; i++)
        {
            var b = hits[i].Bounds; float top = Math.Max(r.Y, b.Y), bottom = Math.Min(r.Bottom, b.Bottom);
            hits[i] = hits[i] with { Bounds = bottom > top ? new(b.X, top, b.Width, bottom - top) : default };
        }
        for (int i = firstField; i < fields.Count; i++)
            if (fields[i].Bounds.Y < r.Y || fields[i].Bounds.Bottom > r.Bottom) fields[i] = fields[i] with { Bounds = default };
        if (hitsoundingInspectorScrollMaximum > 0)
        {
            var track = new Rect(r.Right - 8, r.Y, 8, r.Height);
            float thumbHeight = Math.Min(r.Height, Math.Max(24, r.Height * r.Height / contentHeight));
            var thumb = new Rect(track.X, r.Y + hitsoundingInspectorScroll / hitsoundingInspectorScrollMaximum * (r.Height - thumbHeight), track.Width, thumbHeight);
            TimingHelperScrollbar = (track, thumb);
            c.Fill(track, Surface, 4);
            c.Fill(new(thumb.X + 1, thumb.Y, thumb.Width - 2, thumb.Height), timingHelperScrolling ? Accent : Muted, 3);
            hits.Add(new(track, () =>
            {
                if (!CommitField()) return;
                timingHelperScrolling = true;
                timingHelperScrollGrab = thumb.Contains(mouseX, mouseY) ? mouseY - thumb.Y : thumb.Height / 2;
                MoveTimingHelperScroll(mouseY);
            }, true));
        }
        else TimingHelperScrollbar = default;
        DrawTimingHelperNearby(c, nearbyBounds, nearby);
    }
    private void DrawTimingHelperHeader(ICanvas c, Rect r)
    {
        c.Fill(r, Surface, 6);
        float x = r.X + 10, w = Math.Max(0, r.Width - 20);
        c.Text(L.Get(hitsoundingSelectedTiming is not null ? "hitsounding.selectedTiming" : hitsoundingSelected is null ? "hitsounding.currentTime" : "hitsounding.selectedNote"), x, r.Y + 8, 11, Muted, w);
        c.Text(Time(inspectorTime), x, r.Y + 27, 20, Foreground, Math.Max(0, w - 60), true);
        string jumpLabel = L.Get("timeJump.go");
        float jumpPadding = Math.Max(0, (54 - c.MeasureText(jumpLabel, 12, true)) / 2);
        Button(c, new(r.Right - 64, r.Y + 28, 54, 28), jumpLabel, () =>
        {
            if (CommitField()) SeekTo(Math.Max(0, hitsoundingSelectedTiming?.TimeMs ?? inspectorTime));
        }, enabled: Math.Truncate(playhead) != Math.Truncate(Math.Max(0, inspectorTime)), bold: true,
            textPadding: jumpPadding, textRightPadding: jumpPadding);
        var timing = renderedTiming!.At(inspectorTime);
        c.Text(L.Get("timing.bpm") + " " + Number(60000 / timing.BeatLengthMs), x, r.Y + 54, 10, Muted, w);
        c.Line(x, r.Y + 73, x + w, r.Y + 73, Grid);
        var red = LatestHitsoundingPoint(hitsoundingRedPoints, inspectorTime);
        var green = LatestHitsoundingPoint(hitsoundingGreenPoints, inspectorTime);
        c.Text(L.Get("hitsounding.affectingTiming"), x, r.Y + 80, 11, Foreground, w, true);
        if (green is not null && green.TimeMs < (red?.TimeMs ?? double.NegativeInfinity)) green = null;
        DrawAffectingRow(red, r.Y + 102, 0xE77785);
        DrawAffectingRow(green, r.Y + 122, 0x72C686);
        void DrawAffectingRow(TimingPoint? point, float y, uint color)
        {
            if (point is null) c.Text("—", x + 4, y + 3, 10, color, w);
            else DrawTimingHelperRow(c, new(x, y, w, 19), point, ReferenceEquals(point, hitsoundingSelectedTiming));
        }
    }
    private void DrawTimingHelperPoint(ICanvas c, float x, ref float y, float w, TimingHelperPoint entry)
    {
        bool red = entry.Source.Uninherited;
        if (hitsoundingTimingSelection.Count <= 1)
        {
            Field(c, x, ref y, w, L.Get("timing.offset"), entry.Time, v => entry.Time = v, 100);
            fields[^1] = fields[^1] with { TimingOffset = entry.Source };
        }
        if (red) Field(c, x, ref y, w, L.Get("timing.bpm"), 60000 / entry.BeatLength,
            v => { if (!double.IsFinite(v) || v <= 0 || v > 10000) throw new ArgumentException(L.Get("timing.range")); entry.BeatLength = 60000 / v; }, 100);
        if (red) Field(c, x, ref y, w, L.Get("timing.meter"), entry.Meter, v => { if (v < 1 || v > 32 || v != Math.Truncate(v)) throw new ArgumentException(L.Get("timing.range")); entry.Meter = (int)v; }, 100);
        c.Text(L.Get("samples.sampleset"), x, y, 11, Muted, w); y += 20;
        int displayedBank = entry.Bank > 0 ? entry.Bank : hitsoundingResolver!.Describe(new(Guid.Empty, 0, CatchObjectKind.Fruit, entry.Time - 5, 0, 0, 0, 0, true)).NormalSet;
        float bankWidth = w * .44f, choiceX = x + bankWidth + 8, choiceWidth = w - bankWidth - 8;
        float customLabelWidth = Math.Min(choiceWidth - 40, c.MeasureText(L.Get("timing.custom"), 11) + 26);
        for (int i = 0; i < 3; i++)
        {
            int bank = i + 1;
            Button(c, new(x, y + i * 30, bankWidth, 28), L.Get(bank == 2 ? "timing.soft" : bank == 1 ? "timing.normal" : "timing.drum"),
                () => EditTimingHelperPoint(() => entry.Bank = bank), displayedBank == bank);
            int index = i;
            var choice = new Rect(choiceX, y + i * 30, index == 2 && entry.Index >= 2 ? customLabelWidth : choiceWidth, 28);
            bool active = index == 2 ? entry.Index >= 2 : entry.Index == index;
            c.Circle(choice.X + 7, choice.Y + 14, 6, Muted, false, 2);
            if (active) c.Circle(choice.X + 7, choice.Y + 14, 3, Accent);
            c.Text(L.Get(index == 0 ? "timing.default" : index == 1 ? "timing.custom1" : "timing.custom"), choice.X + 20, choice.Y + 7, 11, Foreground, choice.Width - 20);
            hits.Add(new(choice, () => EditTimingHelperPoint(() => entry.Index = index == 2 ? Math.Max(2, entry.Index) : index), true));
        }
        if (entry.Index >= 2)
        {
            float customY = y + 60;
            Field(c, choiceX + customLabelWidth, ref customY, choiceWidth - customLabelWidth, L.Get("hitsounding.index"), entry.Index, v => { entry.Index = Math.Max(2, ValidHsIndex(v)); }, 0);
        }
        y += 94;
        float volumeY = y;
        float labelWidth = Math.Min(64, c.MeasureText(L.Get("volume.title"), 11) + 8);
        c.Text(L.Get("volume.title"), x, volumeY + 8, 11, Muted, labelWidth);
        Field(c, x + w - 60, ref y, 46, L.Get("hitsounding.volume"), entry.Volume, v => { entry.Volume = (int)Math.Clamp(Math.Round(v), 0, 100); }, 0);
        c.Text("%", x + w - 10, volumeY + 8, 11, Muted, 10);
        var slider = new Rect(x + labelWidth + 4, volumeY + 3, Math.Max(1, w - labelWidth - 74), 24);
        c.Line(slider.X, slider.Y + 12, slider.Right, slider.Y + 12, Grid, 4);
        c.Circle(slider.X + slider.Width * entry.Volume / 100, slider.Y + 12, 6, Accent);
        hits.Add(new(slider, () =>
        {
            if (!CommitField()) return;
            EnsureConversion(); GetHitsoundConversion();
            history.Begin(L.Get("timing.edit"));
            timingHelperVolumeDrag = entry; timingHelperVolumeTrack = slider;
            timingHelperVolumeStartX = mouseX; timingHelperVolumeMoved = false;
            float thumb = slider.X + slider.Width * entry.Volume / 100;
            if (Math.Abs(mouseX - thumb) > 6) entry.Volume = Math.Clamp(entry.Volume + Math.Sign(mouseX - thumb) * 5, 0, 100);
        }, true));
        string[] sounds = ["hitnormal", "hitfinish", "hitwhistle", "hitclap"];
        for (int i = 0; i < sounds.Length; i++)
        {
            string sound = sounds[i];
            Button(c, new(x + i % 2 * w / 2, y + i / 2 * 32, w / 2 - 4, 28), L.Get("timing." + sound), () =>
            {
                if (!CommitField()) return;
                var point = TimingEditing.Copy(entry.Source);
                point.SampleSet = entry.Bank; point.SampleIndex = entry.Index; point.Volume = entry.Volume;
                PreviewTimingSample(point, sound);
            });
        }
        y += 66;
        ToggleSwitch(c, new(x, y, w, 32), L.Get("timing.kiai"), (entry.Effects & 1) != 0,
            () => EditTimingHelperPoint(() => entry.Effects ^= 1)); y += 38;
    }
    private void EditTimingHelperPoint(Action change)
    {
        if (!CommitField()) return;
        Edit(L.Get("timing.edit"), change);
        inspectorConversion = null;
    }
    private static TimingPoint? LatestHitsoundingPoint(TimingPoint[] points, double time)
    {
        int lo = 0, hi = points.Length;
        while (lo < hi) { int mid = (lo + hi) / 2; if (points[mid].TimeMs <= time) lo = mid + 1; else hi = mid; }
        return lo > 0 ? points[lo - 1] : null;
    }
    private const int MaxHitsoundIndex = 10000;
    private static int ValidHsIndex(double value)
    {
        if (!double.IsFinite(value) || value < 0 || value > MaxHitsoundIndex || value != Math.Truncate(value)) throw new ArgumentException(L.Get("timing.range"));
        return (int)value;
    }
    private void ApplyHitsoundingTiming()
    {
        if (!CommitField()) return;
        if (HitsoundingPointAt(inspectorTime) is { } existing)
        {
            ApplyHitsoundingSamples(existing);
            return;
        }
        var active = overviewTiming.LastOrDefault(p => p.TimeMs <= inspectorTime);
        var state = renderedTiming!.At(inspectorTime);
        var point = new TimingPoint { TimeMs = inspectorTime, Uninherited = false,
            BeatLengthMs = active is { Uninherited: false } ? active.BeatLengthMs : -100 / state.SliderVelocityMultiplier,
            Meter = state.Meter, SampleSet = inspectorBank, SampleIndex = inspectorIndex, Volume = inspectorVolume,
            Effects = active?.Effects ?? 0 };
        Edit(L.Get("hitsounding.applyTiming"), () => Document.TimingPoints.Add(point));
    }
    private void ApplyHitsoundingAffectingTiming()
    {
        if (!CommitField()) return;
        var point = overviewTiming.LastOrDefault(p => p.TimeMs <= inspectorTime);
        if (point is not null) ApplyHitsoundingSamples(point);
    }
    private void ApplyHitsoundingSamples(TimingPoint point)
    {
        Edit(L.Get("hitsounding.applyAffecting"), () =>
        {
            point.SampleSet = inspectorBank; point.SampleIndex = inspectorIndex; point.Volume = inspectorVolume;
        });
    }
    private void SetHitsoundingEvent(EventHitsound setting)
    {
        if (hitsoundingNoteLookup.TryGetValue((setting.SourceId, setting.EventIndex), out var note))
        {
            if (note.Kind == CatchObjectKind.Droplet && HitsoundingLaneLocked(5)) return;
            var original = hitsoundingResolver!.EventSettings(note);
            var sample = setting.Sample;
            var inherited = setting.InheritedFields;
            bool lockedAddition = false;
            for (int lane = 2; lane <= 4; lane++)
            {
                if (!HitsoundingLaneLocked(lane)) continue;
                int flag = 1 << (lane - 1);
                sample = sample with { Additions = (sample.Additions & ~flag) | (original.Sample.Additions & flag) };
                lockedAddition |= (original.Sample.Additions & flag) != 0;
            }
            void Preserve(InheritedSampleFields field) => inherited = (inherited & ~field) | (original.InheritedFields & field);
            if (HitsoundingLaneLocked(1)) { sample = sample with { NormalSet = original.Sample.NormalSet }; Preserve(InheritedSampleFields.NormalSet); }
            if (lockedAddition)
            {
                sample = sample with { AdditionSet = original.Sample.AdditionSet }; Preserve(InheritedSampleFields.AdditionSet);
                if (inherited.HasFlag(InheritedSampleFields.AdditionSet) && (sample.NormalSet != original.Sample.NormalSet
                    || inherited.HasFlag(InheritedSampleFields.NormalSet) != original.InheritedFields.HasFlag(InheritedSampleFields.NormalSet)))
                {
                    sample = sample with { AdditionSet = hitsoundingResolver.Describe(note).AdditionSet };
                    inherited &= ~InheritedSampleFields.AdditionSet;
                }
            }
            if (HitsoundingLaneLocked(1) || lockedAddition)
            {
                sample = sample with { Index = original.Sample.Index, Volume = original.Sample.Volume, FileName = original.Sample.FileName };
                Preserve(InheritedSampleFields.Index | InheritedSampleFields.Volume);
            }
            setting = setting with { Sample = sample, InheritedFields = inherited };
            if (setting == original) return;
        }
        if (setting.EventIndex >= int.MaxValue - 9999
            && Document.BananaShowers.FirstOrDefault(s => s.Id == setting.SourceId) is { } shower)
        {
            SpinnerHitsounds.SetSample(shower, setting);
            return;
        }
        int index = Document.HitsoundOverrides.FindIndex(s => s.SourceId == setting.SourceId && s.EventIndex == setting.EventIndex);
        if (index >= 0) Document.HitsoundOverrides[index] = setting; else Document.HitsoundOverrides.Add(setting);
    }
    private void SelectHitsoundingNote(ConvertedCatchObject note, bool seek)
    {
        if (!CommitField()) return;
        hitsoundingHighlightedNotes.Clear();
        hitsoundingSelectedTiming = null;
        PickObject(note.SourceId, false); PickSoundEdge(note);
        hitsoundingSelected = (note.SourceId, note.EventIndex);
        if (seek) SeekTo(note.TimeMs);
    }
    private ConvertedCatchObject? HitsoundingNoteAt(float x, float y)
    {
        var hit = hitsoundingSoundHits.LastOrDefault(h => h.Bounds.Contains(x, y));
        if (hit.Note is not null) return hit.Note;
        float notesBottom = hitsoundingGridBounds.Y + hitsoundingGridBounds.Height / 7;
        if (y < hitsoundingGridBounds.Y || y >= notesBottom) return null;
        var marker = timelineObjects.LastOrDefault(m => m.Bounds.Contains(x, y));
        if (marker.Id == Guid.Empty) return null;
        double time = HitsoundingStart + (x - hitsoundingGridBounds.X) / hitsoundingGridBounds.Width * hitsoundingSpan;
        return hitsoundingNotes.Where(n => n.SourceId == marker.Id).MinBy(n => (Math.Abs(n.TimeMs - time), SpinnerHitsounds.IsEndEvent(n) ? 0 : 1));
    }
    private ConvertedCatchObject? HitsoundingPlacementNoteAt(float x, float y)
    {
        if (!hitsoundingGridBounds.Contains(x, y)) return null;
        double time = HitsoundingStart + (x - hitsoundingGridBounds.X) / hitsoundingGridBounds.Width * hitsoundingSpan;
        double tolerance = 14 / hitsoundingGridBounds.Width * hitsoundingSpan;
        int first = FirstAfter(hitsoundingNotes, time - tolerance - .001);
        ConvertedCatchObject? best = null;
        for (int i = first; i < hitsoundingNotes.Length && hitsoundingNotes[i].TimeMs <= time + tolerance; i++)
            if (hitsoundingNotes[i].Kind == CatchObjectKind.Fruit
                && (best is null || Math.Abs(hitsoundingNotes[i].TimeMs - time) < Math.Abs(best.TimeMs - time))) best = hitsoundingNotes[i];
        return best;
    }
    private bool BeginHitsoundingCanvasPointer(float x, float y, int button, bool ctrl, bool shift)
    {
        if (!hitsoundingBounds.Contains(x, y)) return false;
        if (button == 1 && hitsoundingGridBounds.Contains(x, y))
        {
            if (!CommitField()) return true;
            CancelInteraction();
            hitsoundingPanning = true; hitsoundingPanX = x; hitsoundingPanTime = playhead;
            return true;
        }
        RememberHitsoundingNavigation();
        if (button == 0 && !ctrl && HitsoundingPrecise && hitsoundingPreciseAuditionButton is { } audition && audition.Bounds.Contains(x, y))
        { ToggleHitsoundingLibraryAudition(audition.Sound); return true; }
        if (BeginHitsoundingTimingPointer(x, y, button, ctrl, shift)) return true;
        if (button == 0 && !ctrl && !hitsoundingGridBounds.Contains(x, y) && HitsoundingHeadHovered(x, y))
        { hitsoundingHeadBefore = hitsoundingHeadRatio; hitsoundingHeadDrag = true; return true; }
        if (button == 0 && x >= hitsoundingGridBounds.X && x < hitsoundingGridBounds.Right && y < hitsoundingBounds.Y + 53)
        {
            if (CommitField()) SeekTo(HitsoundingPointerTime(x));
            return true;
        }
        if (button == 0)
        {
            var pointHit = hitsoundingTimingBoxes.LastOrDefault(t => t.Bounds.Contains(x, y)
                || Math.Abs(t.Anchor - x) <= 4 && y >= t.Bounds.Bottom && y < hitsoundingGridBounds.Y);
            if (pointHit.Point is not null)
            {
                if (!CommitField()) return true;
                SelectHitsoundingTimingPoint(pointHit.Point); return true;
            }
        }
        if (!hitsoundingGridBounds.Contains(x, y)) return false;
        int pointerLane = Math.Clamp((int)((y - hitsoundingGridBounds.Y) / (hitsoundingGridBounds.Height / 7)), 0, 6);
        if (HitsoundingLaneLocked(pointerLane))
        {
            if (button == 0 && CommitField())
            {
                hitsoundingNotesSelection = false;
                hitsoundingTimingSelection.Clear(); hitsoundingMultiSelection.Clear(); hitsoundingStoryboardSelection.Clear();
                hitsoundingSelectedTiming = null; hitsoundingSelected = null; SelectObjects([]);
                hitsoundingMarquee = true; hitsoundingMarqueeMoved = false;
                hitsoundingMarqueeStartTime = HitsoundingStart + (x - hitsoundingGridBounds.X) / hitsoundingGridBounds.Width * hitsoundingSpan;
                hitsoundingMarqueeStart = hitsoundingMarqueeEnd = (x, y);
            }
            return true;
        }
        if (BeginHitsoundingNotesPointer(x, y, button, ctrl, shift)) return true;
        hitsoundingNotesSelection = false;
        hitsoundingTimingSelection.Clear();
        if (button == 2 && (hitsoundingMultiSelection.Count > 0 || hitsoundingStoryboardSelection.Count > 0))
        { DeleteHitsoundingAt(x, y); return true; }
        if (BeginHitsoundingStoryboardPointer(x, y, button, ctrl)) return true;
        var note = HitsoundingNoteAt(x, y);
        int lane = Math.Clamp((int)((y - hitsoundingGridBounds.Y) / (hitsoundingGridBounds.Height / 7)), 0, 6);
        var pressedSound = hitsoundingSoundHits.LastOrDefault(h => h.Bounds.Contains(x, y));
        if (button == 0 && ctrl)
        {
            if (!CommitField()) return true;
            if (pressedSound.Note is { } soundNote)
            {
                var key = (soundNote.SourceId, soundNote.EventIndex, pressedSound.Lane);
                if (!hitsoundingMultiSelection.Add(key)) hitsoundingMultiSelection.Remove(key);
            }
            else if (note is not null)
            {
                var keys = hitsoundingSoundHits.Where(h => h.Note.SourceId == note.SourceId && h.Note.EventIndex == note.EventIndex && h.Lane > 0)
                    .Select(h => (h.Note.SourceId, h.Note.EventIndex, h.Lane)).Distinct().ToArray();
                if (keys.All(hitsoundingMultiSelection.Contains)) hitsoundingMultiSelection.ExceptWith(keys);
                else hitsoundingMultiSelection.UnionWith(keys);
            }
            if (note is not null) SyncHitsoundingNoteSelection(note, highlightNotes: hitsoundingHighlightedNotes.Count > 0);
            return true;
        }
        var placement = lane is >= 2 and <= 4 && note is null && button == 0
            ? HitsoundingPlacementNoteAt(x, y) : null;
        if (button == 0 && note is null && placement is null && HitsoundingHeadHovered(x, y))
        { hitsoundingHeadBefore = hitsoundingHeadRatio; hitsoundingHeadDrag = true; return true; }
        bool selectedGroup = hitsoundingMultiSelection.Count > 1 && pressedSound.Note is { } pressedNote
            && hitsoundingMultiSelection.Contains((pressedNote.SourceId, pressedNote.EventIndex, pressedSound.Lane));
        bool canMove = (!hitsoundingDraw || selectedGroup) && button == 0 && pressedSound.Note is { Kind: CatchObjectKind.Fruit } && pressedSound.Lane is >= 2 and <= 4;
        if (canMove)
        {
            if (!CommitField()) return true;
            hitsoundingMoveSource = (pressedSound.Note!.SourceId, pressedSound.Note.EventIndex, pressedSound.Lane);
            hitsoundingMoveStart = (x, y); hitsoundingMoveTarget = null; hitsoundingMoveActive = false;
            if (!hitsoundingMultiSelection.Contains(hitsoundingMoveSource.Value))
            {
                hitsoundingMultiSelection.Clear();
                hitsoundingMultiSelection.Add(hitsoundingMoveSource.Value);
            }
            hitsoundingStoryboardSelection.Clear();
            hitsoundingMoveTime = pressedSound.Note.TimeMs;
            hitsoundingMovePointerTime = HitsoundingPointerTime(x);
            hitsoundingMoveSources = hitsoundingMultiSelection.Where(k => k.Lane is >= 2 and <= 4
                && !HitsoundingLaneLocked(k.Lane) && hitsoundingNoteLookup.ContainsKey((k.Id, k.Event))).ToArray();
            hitsoundingMoveCopies = hitsoundingMoveSources.Select(k =>
            {
                var selected = hitsoundingNoteLookup[(k.Id, k.Event)];
                return new HitsoundingCopy(selected.TimeMs - hitsoundingMoveTime, k.Lane, hitsoundingResolver!.Describe(selected),
                    HitsoundingTimingIndex(selected.TimeMs), hitsoundingResolver.EventSettings(selected).InheritedFields.HasFlag(InheritedSampleFields.Index));
            }).ToArray();
            hitsoundingMoveTags = hitsoundingTagLanes.SelectMany(t => t).Where(t => t.Note is { } n
                && hitsoundingMoveSources.Contains((n.SourceId, n.EventIndex, t.Lane))).OrderBy(t => t.Time).ToArray();
            SyncHitsoundingNoteSelection(pressedSound.Note, highlightNotes: selectedGroup && hitsoundingHighlightedNotes.Count > 0);
            return true;
        }
        if (note is not null) SelectHitsoundingNote(note, seek: false);
        else if (button == 0) { hitsoundingSelectedTiming = null; hitsoundingSelected = null; SelectObjects([]); }
        if (button == 0)
        {
            hitsoundingMultiSelection.Clear(); hitsoundingStoryboardSelection.Clear();
            var soundHit = hitsoundingSoundHits.LastOrDefault(h => h.Bounds.Contains(x, y));
            if (soundHit.Note is not null && soundHit.Lane > 0) hitsoundingMultiSelection.Add((soundHit.Note.SourceId, soundHit.Note.EventIndex, soundHit.Lane));
            else if (note is not null)
                foreach (var hit in hitsoundingSoundHits.Where(h => h.Note.SourceId == note.SourceId && h.Note.EventIndex == note.EventIndex && h.Lane > 0))
                    hitsoundingMultiSelection.Add((hit.Note.SourceId, hit.Note.EventIndex, hit.Lane));
            if (note is null || hitsoundingDraw)
            {
                hitsoundingMarquee = true; hitsoundingMarqueeMoved = false;
                hitsoundingMarqueeStartTime = HitsoundingStart + (x - hitsoundingGridBounds.X) / hitsoundingGridBounds.Width * hitsoundingSpan;
                hitsoundingMarqueeStart = hitsoundingMarqueeEnd = (x, y);
            }
            else SyncHitsoundingNoteSelection(note);
        }
        if (lane is >= 2 and <= 4 && (button == 2 || hitsoundingDraw && button == 0 && note is null))
        {
            hitsoundingPainting = true; hitsoundingErase = button == 2; hitsoundingPaintLane = lane;
            hitsoundingPaintX = x; hitsoundingPaint.Clear();
            var target = note ?? (button == 0 ? HitsoundingPlacementNoteAt(x, y) : null);
            if (target is { Kind: CatchObjectKind.Fruit }) PaintHitsoundingNote(target);
        }
        return true;
    }
    private void PaintHitsoundingNote(ConvertedCatchObject note)
    {
        var key = (note.SourceId, note.EventIndex);
        if (hitsoundingPaint.ContainsKey(key)) return;
        int flag = 1 << (hitsoundingPaintLane - 1);
        var setting = hitsoundingResolver!.EventSettings(note);
        var original = setting;
        int additions = hitsoundingErase ? setting.Sample.Additions & ~flag : setting.Sample.Additions | flag;
        if (!hitsoundingErase && (setting.Sample.Additions & 14) == 0)
            setting = setting with { Sample = setting.Sample with { AdditionSet = Math.Max(1, nextAdditionBank) },
                InheritedFields = nextAdditionBank == 0 ? setting.InheritedFields | InheritedSampleFields.AdditionSet
                    : setting.InheritedFields & ~InheritedSampleFields.AdditionSet };
        setting = setting with { Sample = setting.Sample with { Additions = additions } };
        if (setting != original) hitsoundingPaint[key] = setting;
    }
    private void ToggleHitsoundingAddition(int flag)
    {
        if (HitsoundingLaneLocked(flag == 2 ? 2 : flag == 4 ? 3 : 4)) return;
        if (hitsoundingResolver is not { } resolver) return;
        EventHitsound[] targets;
        if (hitsoundingNotesSelection)
        {
            if (!hitsoundingAllowNotes || hitsoundingNoteGesture != HitsoundingNoteGesture.None) return;
            int? edge = SoundEdge(selection);
            IEnumerable<ConvertedCatchObject> selectedNotes = hitsoundingHighlightedNotes.Count > 0 && HitsoundingSelectedNote is { } exactNote
                ? [exactNote]
                : objectSelection.Where(CanSelectCollaborationObject).SelectMany(id => hitsoundingParentNotes.GetValueOrDefault(id) ?? []);
            targets = selectedNotes
                .Where(note => note.Kind == CatchObjectKind.Fruit)
                .Select(resolver.EventSettings)
                .Where(setting => edge is null || setting.EdgeIndex == edge)
                .ToArray();
        }
        else if (HitsoundingSelectedNote is { Kind: CatchObjectKind.Fruit } note)
            targets = [resolver.EventSettings(note)];
        else return;

        if (targets.Length == 0) return;
        bool enable = targets.Any(setting => (setting.Sample.Additions & flag) == 0);
        Edit(L.Get("assist.soundChange"), () =>
        {
            foreach (var setting in targets)
            {
                int additions = enable ? setting.Sample.Additions | flag : setting.Sample.Additions & ~flag;
                SetHitsoundingEvent(setting with { Sample = setting.Sample with { Additions = additions } });
            }
        });
    }
    private bool MoveHitsoundingCanvasPointer(float x, float y)
    {
        if (MoveHitsoundingNotesPointer(x, y)) return true;
        if (MoveHitsoundingTimingPointer(x)) return true;
        if (hitsoundingHeadDrag)
        { hitsoundingHeadRatio = Math.Clamp((x - hitsoundingGridBounds.X) / Math.Max(1, hitsoundingGridBounds.Width), .05, .95); return true; }
        if (MoveHitsoundingStoryboard(x, y)) return true;
        if (MoveHitsoundingSound(x, y)) return true;
        if (hitsoundingMarquee)
        {
            hitsoundingMarqueeEnd = (Math.Clamp(x, hitsoundingGridBounds.X, hitsoundingGridBounds.Right), Math.Clamp(y, hitsoundingGridBounds.Y, hitsoundingGridBounds.Bottom));
            hitsoundingMarqueeMoved |= Math.Abs(x - hitsoundingMarqueeStart.X) >= ContentDragThreshold || Math.Abs(y - hitsoundingMarqueeStart.Y) >= ContentDragThreshold;
            if (hitsoundingMarqueeMoved) { hitsoundingPainting = false; hitsoundingPaint.Clear(); }
            UpdateHitsoundingMarquee(); return true;
        }
        if (!hitsoundingPainting) return false;
        double from = HitsoundingStart + (Math.Min(x, hitsoundingPaintX) - hitsoundingGridBounds.X) / hitsoundingGridBounds.Width * hitsoundingSpan;
        double to = HitsoundingStart + (Math.Max(x, hitsoundingPaintX) - hitsoundingGridBounds.X) / hitsoundingGridBounds.Width * hitsoundingSpan;
        int first = FirstAfter(hitsoundingNotes, from - .001);
        if (hitsoundingGridBounds.Contains(x, y))
            for (int i = first; i < hitsoundingNotes.Length && hitsoundingNotes[i].TimeMs <= to + .001; i++)
                if (hitsoundingNotes[i].Kind == CatchObjectKind.Fruit) PaintHitsoundingNote(hitsoundingNotes[i]);
        hitsoundingPaintX = x; return true;
    }
    private bool EndHitsoundingCanvasPointer()
    {
        if (EndHitsoundingNotesPointer()) return true;
        if (EndHitsoundingTimingPointer()) return true;
        if (hitsoundingHeadDrag)
        {
            hitsoundingHeadDrag = false;
            if (hitsoundingHeadRatio != hitsoundingHeadBefore) SaveHitsoundingViewPosition();
            return true;
        }
        if (EndHitsoundingStoryboardMove()) return true;
        if (EndHitsoundingSoundMove()) return true;
        if (hitsoundingMarquee)
        {
            hitsoundingMarquee = false;
            if (hitsoundingMarqueeMoved) SyncHitsoundingNoteSelection();
            if (!hitsoundingPainting) return true;
        }
        if (!hitsoundingPainting) return false;
        hitsoundingPainting = false;
        var changes = hitsoundingPaint.Values.ToArray(); hitsoundingPaint.Clear();
        if (changes.Length > 0) Edit(L.Get("assist.soundChange"), () => { foreach (var setting in changes) SetHitsoundingEvent(setting); });
        return true;
    }
}
