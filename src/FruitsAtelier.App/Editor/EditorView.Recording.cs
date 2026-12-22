using System.Globalization;
using FruitsAtelier.App.Media;
using FruitsAtelier.App.Rendering;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    internal Func<int, int, IRecordingSurface>? CreateRecordingSurface { get; set; }
    internal Action? RequestRecordingExport { get; set; }
    internal Action<double>? RequestRecordingPlay { get; set; }
    private RecordingSession? recording;
    internal bool RecordingVisible => recording is not null;
    internal bool RecordingReady => recording?.Scene is not null;
    internal string RecordingMessage => recording?.Message ?? "";
    internal bool RecordingBusy => recording?.Export is not null;
    internal RecordingOptions? RecordingSettings => recording?.Settings;
    internal Rect RecordingTimeline => recording?.Timeline ?? default;
    internal double RecordingPosition => recording?.Position ?? 0;

    private sealed class RecordingSession
    {
        internal required RecordingOptions Settings;
        internal readonly CancellationTokenSource Loading = new();
        internal Task<RecordingScene>? Prepare;
        internal RecordingScene? Scene;
        internal RecordingScene.Renderer? Renderer;
        internal CancellationTokenSource? Cancellation;
        internal Task? Export;
        internal volatile RecordingProgress Progress = new(0, 0, 0, 0);
        internal string Destination = "", Message = "";
        internal bool Failed, Playing, UsingAudio, Dragging, PendingFrame;
        internal double Duration, Position, ClockStart, ReturnSpeed;
        internal string? NumberField;
        internal string NumberText = "";
        internal Rect NumberBounds;
        internal bool InvalidNumber;
        internal RecordingOptions? BeforeNumber;
        internal int NextSound;
        internal Rect Timeline;
        internal float Scroll, MaxScroll;
    }

    internal void OpenRecording()
    {
        if (RecordingVisible || !HasEditorProject || LibraryVisible || IsTestplaying || AudioLoading || !PrepareFileOperation()) return;
        EnsureConversion();
        if (deferredConversion || conversion is not { Success: true }) { SetNotice(conversion?.Diagnostics.FirstOrDefault() ?? L.Get("editor.status.convertingSlider")); return; }
        menu = -1; contextItems.Clear(); hits.Clear(); fields.Clear(); volumePopoverOpen = false;
        if (AudioPlaying) RequestPausePlayback?.Invoke();
        ResetHitsounds();
        var options = new RecordingOptions(LibrarySettings.Recording ?? new());
        if (!RecordingSizes.Contains((options.Width, options.Height))) options = options with { Width = 1920, Height = 1080 };
        if (!RecordingRates.Contains(options.Fps)) options = options with { Fps = 60 };
        var r = recording = new() { Settings = options, ReturnSpeed = PlaybackSpeed, Position = playhead };
        SetPlaybackSpeed(1);
        r.Duration = Math.Clamp(Math.Max(AudioDurationMs > 0 ? AudioDurationMs : TimelineDurationMs,
            playableObjects.Count == 0 ? 0 : playableObjects[^1].TimeMs + 1000), 1, int.MaxValue);
        r.Settings = r.Settings with { EndMs = r.Duration };
        r.Prepare = PrepareRecordingScene(r.Loading.Token);
    }

    internal void StopRecording()
    {
        if (recording is not { } r) return;
        r.Cancellation?.Cancel();
        r.Loading.Cancel();
        r.Loading.Dispose();
        if (r.Export is { } export)
        {
            try { export.GetAwaiter().GetResult(); }
            catch (Exception) { /* Closing the host also cancels any pending encode. */ }
            r.Cancellation?.Dispose();
        }
        PauseRecording(r);
        SetPlaybackSpeed(r.ReturnSpeed);
        if (AudioReady) RequestSeek?.Invoke(playhead);
        recording = null;
        SaveRecordingPreferences(r);
        storyboardPreloadTime = double.NaN; storyboardPinnedGeneration = -1;
        hits.Clear();
    }

    private void SaveRecordingPreferences(RecordingSession r)
    {
        var next = r.Settings.Snapshot();
        if (LibrarySettings.Recording == next) return;
        LibrarySettings.Recording = next;
        RequestViewPreference?.Invoke();
    }

    private void CloseRecording(RecordingSession r)
    {
        if (r.Export is not null) r.Cancellation?.Cancel();
        else StopRecording();
    }

    private void PauseRecording(RecordingSession r)
    {
        if (r.UsingAudio) RequestPausePlayback?.Invoke();
        r.Playing = r.UsingAudio = r.Dragging = false;
        ResetHitsounds(); ApplyAudioVolume();
    }

    private void PlayRecording(RecordingSession r)
    {
        if (r.Playing) { PauseRecording(r); return; }
        if (r.Scene is null || r.Export is not null) return;
        if (r.Position < r.Settings.StartMs || r.Position >= r.Settings.EndMs) r.Position = r.Settings.StartMs;
        r.ClockStart = TestplayRealtime - r.Position;
        r.Playing = true;
        int low = 0, high = r.Scene.Sounds.Length;
        while (low < high)
        {
            int mid = (low + high) / 2;
            if (r.Scene.Sounds[mid].TimeMs < r.Position) low = mid + 1; else high = mid;
        }
        r.NextSound = low;
        r.UsingAudio = AudioReady && RequestRecordingPlay is not null && r.Position < AudioDurationMs;
        if (r.UsingAudio)
        {
            if (!r.Settings.Music) RequestAudioVolume?.Invoke(0, LibrarySettings.MasterVolume * LibrarySettings.HitsoundVolume / 10000f);
            RequestRecordingPlay!(r.Position);
        }
    }

    private void AdvanceRecording(RecordingSession r)
    {
        if (!r.Playing || r.Scene is null) return;
        if (!r.UsingAudio || r.Position >= AudioDurationMs - 1) r.Position = TestplayRealtime - r.ClockStart;
        if (r.Position >= r.Settings.EndMs) { r.Position = r.Settings.EndMs; PauseRecording(r); return; }
        var sounds = r.Scene.Sounds;
        bool schedule = r.UsingAudio && RequestScheduleHitsound is not null && r.Position < AudioDurationMs - 1;
        double through = r.Position + (schedule ? HitsoundLookaheadMs : 0);
        while (r.NextSound < sounds.Length && sounds[r.NextSound].TimeMs <= through)
        {
            var sound = sounds[r.NextSound++];
            if (!r.Settings.Includes(sound) || sound.TimeMs >= r.Settings.EndMs) continue;
            if (schedule) RequestScheduleHitsound!(sound.Sound, sound.TimeMs);
            else RequestHitsound?.Invoke(sound.Sound);
        }
    }

    internal void BeginRecordingExport(string path)
    {
        if (recording is not { Export: null, Scene: { } scene } r || CreateRecordingSurface is not { } create) return;
        PauseRecording(r);
        path = Path.GetFullPath(path);
        if (scene.IsSource(path))
        {
            r.Failed = true;
            r.Message = L.Get("files.failed", L.Get("recording.source"));
            return;
        }
        SaveRecordingPreferences(r);
        var settings = r.Settings;
        var renderer = new RecordingScene.Renderer(scene);
        var token = (r.Cancellation = new()).Token;
        r.Progress = new(0, 0, 0, 0);
        r.Destination = path; r.Message = ""; r.Failed = false;
        r.Export = Task.Run(() => RecordingExport.Run(path, settings, scene.Song, scene.Sounds, create,
            (c, time) => renderer.Draw(c, new(0, 0, settings.Width, settings.Height), settings, time, true),
            p => r.Progress = p, token), token);
        hits.Clear();
    }

    private static void PumpRecording(RecordingSession r)
    {
        if (r.Prepare is { IsCompleted: true } task)
        {
            r.Prepare = null;
            if (task.IsCompletedSuccessfully)
            {
                r.Scene = task.Result; r.Renderer = new(r.Scene);
                r.Duration = Math.Clamp(Math.Max(r.Duration, r.Scene.MediaEnd), 1, int.MaxValue);
                r.Position = Math.Clamp(r.Position, 0, r.Duration);
                r.Settings = r.Settings with { EndMs = r.Duration };
            }
            else { r.Failed = true; r.Message = L.Get("files.failed", task.Exception?.GetBaseException().Message); }
        }
        if (r.Export is not { IsCompleted: true } export) return;
        r.Export = null;
        r.Failed = export.IsFaulted && !r.Cancellation!.IsCancellationRequested;
        r.Message = export.IsCompletedSuccessfully ? L.Get("library.exported", r.Destination)
            : r.Failed ? L.Get("files.failed", export.Exception!.GetBaseException().Message) : "";
        r.Cancellation!.Dispose(); r.Cancellation = null;
    }

    private void RecordingText(RecordingSession r, string text)
    {
        if (r.NumberField is not { } field) return;
        text = text.Trim().Replace(',', '.');
        if (text.Length == 0 || text.Any(c => !char.IsAsciiDigit(c) && (field != "recording.rate" || c != '.'))) return;
        r.NumberText = InsertInput(field, r.NumberText, text, 8);
        UpdateRecordingNumber(r);
    }

    private static void UpdateRecordingNumber(RecordingSession r)
    {
        bool rate = r.NumberField == "recording.rate";
        r.InvalidNumber = !decimal.TryParse(r.NumberText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal number)
            || number > 100 || (rate && number < .5m);
        r.Settings = r.InvalidNumber ? r.BeforeNumber! : rate
            ? r.Settings with { Kbps = (int)Math.Round(number * 1000) }
            : r.Settings with { Dim = (int)number };
    }

    private void RecordingKey(RecordingSession r, int key, bool ctrl, bool shift)
    {
        if (r.NumberField is { } field)
        {
            if (key is 27 or 13 or 9)
            {
                if (key == 27) r.Settings = r.BeforeNumber!;
                r.NumberField = null;
            }
            else if (InputKey(field, ref r.NumberText, key, ctrl, shift, 8, RequestPasteField)) UpdateRecordingNumber(r);
            return;
        }
        if (key == 27) { CloseRecording(r); return; }
        if (r.Export is not null) return;
        if (key == 32) PlayRecording(r);
        if (key is 37 or 39 or 36 or 35)
        {
            PauseRecording(r);
            r.Position = key switch
            {
                36 => r.Settings.StartMs, 35 => r.Settings.EndMs,
                _ => Math.Clamp(r.Position + (key == 37 ? -1 : 1) * 1000d / r.Settings.Fps, 0, r.Duration)
            };
        }
    }

    private void RecordingDown(RecordingSession r, float x, float y, int button)
    {
        mouseX = x; mouseY = y;
        if (button != 0) return;
        if (r.NumberField is { } field)
        {
            if (r.NumberBounds.Contains(x, y)) { FocusInput(field, r.NumberText, x); return; }
            r.NumberField = null;
        }
        if (r.Export is null && r.Timeline.Contains(x, y))
        {
            PauseRecording(r); r.Dragging = true;
            ScrubRecording(r, x); return;
        }
        for (int i = hits.Count - 1; i >= 0; i--)
            if (hits[i].Bounds.Contains(x, y)) { if (hits[i].Enabled) hits[i].Action(); break; }
    }

    private static void ScrubRecording(RecordingSession r, float x)
    {
        if (r.Dragging) r.Position = Math.Round(r.Duration * Math.Clamp((x - r.Timeline.X) / r.Timeline.Width, 0, 1));
    }
}
