using FruitsAtelier.App.Media;
using FruitsAtelier.App.Rendering;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private static readonly (int Width, int Height)[] RecordingSizes =
        [(640, 360), (854, 480), (1024, 768), (1280, 720), (1440, 1080), (1920, 1080), (2560, 1440), (3840, 2160)];
    private static readonly int[] RecordingRates = [24, 25, 30, 50, 60, 120];

    private void DrawRecordingPanel(ICanvas c, RecordingSession r)
    {
        PumpRecording(r);
        AdvanceRecording(r);
        var s = r.Settings;
        bool busy = r.Export is not null;
        hits.Clear(); fields.Clear();
        var panel = SettingsBounds;
        float left = panel.X, top = panel.Y, right = panel.Right, bottom = panel.Bottom;
        float side = Math.Clamp(panel.Width * .31f, 300, 398);
        float divider = right - side;
        float space = Math.Max(40, divider - left - 48);
        c.Fill(new(0, 0, width, height), Background, opacity: .8f);
        c.Fill(panel, Panel, 8);
        c.Fill(new(left + 1, top + 56, panel.Width - side - 1, panel.Height - 57), Background, 8);
        c.Stroke(panel, Grid, radius: 8);
        c.Circle(left + 26, top + 28, 6, 0xF25E67);
        string title = L.Get("recording.title");
        c.Text(title, left + 44, top + 15, 19, Foreground, panel.Width - 190, true);
        float nameX = left + 68 + c.MeasureText(title, 19, true);
        c.Text(CurrentDifficultyName, nameX, top + 19, 14, Muted, Math.Max(0, right - nameX - 90));
        c.Line(divider, top + 56, divider, bottom, Grid);
        c.Line(left, top + 56, right, top + 56, Grid);
        float controls = bottom - 178;
        var box = new Rect(left + 24, top + 74, space, Math.Max(16, controls - top - 86));
        float ratio = (float)s.Width / s.Height;
        float h = Math.Min(box.Height, box.Width / ratio);
        var stage = new Rect(box.X + (box.Width - h * ratio) / 2, box.Y + (box.Height - h) / 2, h * ratio, h);
        c.Fill(stage, 0);
        if (r.Renderer is { } renderer)
        {
            videoRequestedThisFrame = s.Video;
            r.PendingFrame = !renderer.Draw(c, stage, s, r.Position, false);
        }
        else if (r.Prepare is not null) c.Text(L.Get("media.loading"), box.X + 12, box.Y + box.Height / 2, 14, Muted, space - 24);
        c.Stroke(stage, Grid);
        c.Text(Time(r.Position), left + 24, controls, 14, Accent, space / 2, true);
        string duration = Time(r.Duration);
        c.Text(duration, divider - 24 - c.MeasureText(duration, 14), controls, 14, Muted);
        r.Timeline = new(left + 24, controls + 23, space, 28);
        float X(double time) => left + 24 + space * (float)(time / r.Duration);
        float y = controls + 37;
        c.Fill(new(left + 24, y - 3, space, 6), Grid, 3);
        c.Fill(new(X(s.StartMs), y - 3, X(s.EndMs) - X(s.StartMs), 6), Accent, 3, .55f);
        c.Fill(new(X(s.StartMs), y - 3, X(Math.Clamp(r.Position, s.StartMs, s.EndMs)) - X(s.StartMs), 6), Accent, 3);
        c.Line(X(s.StartMs), y - 7, X(s.StartMs), y + 7, Accent, 2);
        c.Line(X(s.EndMs), y - 7, X(s.EndMs), y + 7, Accent, 2);
        c.Circle(X(r.Position), y, r.Dragging ? 8 : 6, Foreground);
        float cell = (space - 18) / 4;
        y += 21;
        Control(new(left + 24, y, cell, 33), L.Get(r.Playing ? "timeline.transport.pause" : "timeline.transport.play"), () => PlayRecording(r), true, r.Scene is not null);
        Control(new(left + 30 + cell, y, cell, 33), L.Get("recording.start"),
            () => Change(s with { StartMs = r.Position }), enabled: r.Position + 1000d / s.Fps <= s.EndMs);
        Control(new(left + 36 + cell * 2, y, cell, 33), L.Get("recording.end"),
            () => Change(s with { EndMs = r.Position }), enabled: r.Position >= s.StartMs + 1000d / s.Fps);
        Control(new(left + 42 + cell * 3, y, cell, 33), L.Get("ds.reset"), () => Change(s with { StartMs = 0, EndMs = r.Duration }));
        c.Text($"{Time(s.StartMs)}   –   {Time(s.EndMs)}", left + 24, y + 45, 13, Muted, space);
        if (r.Message.Length > 0) c.Text(r.Message, left + 24, y + 69, 12, r.Failed ? Error : Foreground, space);

        float x = divider + 18, w = side - 36;
        var list = new Rect(divider, top + 57, side, Math.Max(1, panel.Height - 166));
        int first = hits.Count;
        c.Clip(list);
        y = top + 70 - r.Scroll;
        int size = Array.IndexOf(RecordingSizes, (s.Width, s.Height));
        Step(L.Get("preview.resolution"), $"{s.Width} × {s.Height}", d =>
        {
            var next = RecordingSizes[size + d];
            Change(s with { Width = next.Width, Height = next.Height });
        }, size > 0, size < RecordingSizes.Length - 1);
        int rate = Array.IndexOf(RecordingRates, s.Fps);
        Step("FPS", s.Fps.ToString(), d => Change(s with { Fps = RecordingRates[rate + d] }), rate > 0, rate < RecordingRates.Length - 1);
        c.Text(L.Get("recording.codec"), x, y + 7, 13, Foreground, w - 159);
        string format = L.Get("recording.format");
        c.Text(format, x + w - 77 - c.MeasureText(format, 12, true) / 2, y + 7, 12, Foreground, 140, true);
        y += 38;
        Step(L.Get("recording.rate"), $"{s.Kbps / 1000d:0.###} Mbps", d => Change(s with
        {
            Kbps = Math.Clamp(s.Kbps + d * (s.Kbps + d < 5000 ? 500 : s.Kbps + d < 20000 ? 1000 : 5000), 500, 100000)
        }), s.Kbps > 500, s.Kbps < 100000, "recording.rate", s.Kbps / 1000m);
        Check("recording.passes", s.TwoPass, s with { TwoPass = !s.TwoPass });
        Divider();
        Control(new(x, y, w * .64f - 3, 32), L.Get("recording.gameplay"),
            () => Change(s with { Gameplay = true, Dim = !s.Gameplay ? s.GameplayDim : s.Dim }), s.Gameplay);
        Control(new(x + w * .64f + 3, y, w * .36f - 3, 32), L.Get("recording.sbOnly"), () =>
        {
            Change(s with { Background = true, Video = true, Storyboard = true, Gameplay = false, GameplayDim = s.Gameplay ? s.Dim : s.GameplayDim, Dim = 0 });
        }, !s.Gameplay);
        y += 40;
        Step(L.Get("testplay.dimLabel"), $"{s.Dim}%", d => Change(s with { Dim = Math.Clamp(s.Dim + d * 5, 0, 100) }), s.Dim > 0, s.Dim < 100, "recording.dim", s.Dim);
        Pair("media.background", s.Background, s with { Background = !s.Background }, "media.video", s.Video, s with { Video = !s.Video });
        Check("SB", s.Storyboard, s with { Storyboard = !s.Storyboard });
        if (s.Gameplay)
        {
            Divider();
            Pair("recording.catcher", s.Catcher, s with { Catcher = !s.Catcher }, "testplay.showCombo", s.Combo, s with { Combo = !s.Combo });
            Pair("recording.lighting", s.Lighting, s with { Lighting = !s.Lighting }, "recording.stack", s.Stack, s with { Stack = !s.Stack });
            Pair("recording.trail", s.Trail, s with { Trail = !s.Trail }, "recording.breaks", s.BreakIndicators, s with { BreakIndicators = !s.BreakIndicators });
        }
        Divider();
        c.Text(L.Get("settings.audio"), x, y, 13, Accent, w, true); y += 22;
        Pair("volume.music", s.Music, s with { Music = !s.Music }, "volume.hitsound", s.Hitsounds, s with { Hitsounds = !s.Hitsounds });
        Check("recording.samples", s.Samples, s with { Samples = !s.Samples });
        c.Unclip();
        r.MaxScroll = Math.Max(0, y + 8 + r.Scroll - list.Bottom);
        r.Scroll = Math.Min(r.Scroll, r.MaxScroll);
        if (r.MaxScroll > 0)
        {
            float thumb = list.Height * list.Height / (r.MaxScroll + list.Height);
            c.Fill(new(right - 6, list.Y + (list.Height - thumb) * r.Scroll / r.MaxScroll, 4, thumb), Muted, 2);
        }
        for (int i = first; i < hits.Count; i++)
        {
            var hit = hits[i]; var b = hit.Bounds;
            float clippedTop = Math.Max(list.Y, b.Y);
            hits[i] = hit with { Bounds = new(b.X, clippedTop, b.Width, Math.Max(0, Math.Min(b.Bottom, list.Bottom) - clippedTop)) };
        }
        c.Line(divider, bottom - 109, right, bottom - 109, Grid);
        c.Text(L.Get("recording.estimate", s.EstimatedMB), x, bottom - 95, 15, Foreground, w, true);
        Control(new(x, bottom - 59, w, 39), L.Get("recording.export"), () =>
        {
            PauseRecording(r); RequestRecordingExport?.Invoke();
        }, true, r.Scene is not null && RequestRecordingExport is not null);
        if (!busy)
        {
            Control(new(right - 48, top + 10, 32, 28), "×", StopRecording);
            return;
        }

        hits.Clear();
        c.Fill(new(0, 0, width, height), 0, opacity: .65f);
        float modal = Math.Min(510, width - 40), mx = (width - modal) / 2, my = (height - 190) / 2;
        c.Fill(new(mx, my, modal, 190), Panel, 10);
        c.Stroke(new(mx, my, modal, 190), Grid, radius: 10);
        var progress = r.Progress;
        double fraction = progress.Fraction(s.Passes);
        string label = progress.Total == 0 ? L.Get("media.loading")
            : progress.Pass == 0 ? $"{L.Get("settings.audio")} · {(int)(fraction * 100)}%" :
            L.Get("recording.progress", progress.Pass, s.Passes, Math.Min(99, (int)(fraction * 100)));
        c.Text(label, mx + 25, my + 22, 18, Foreground, modal - 50, true);
        c.Fill(new(mx + 25, my + 65, modal - 50, 10), Grid, 5);
        c.Fill(new(mx + 25, my + 65, (modal - 50) * (float)fraction, 10), Accent, 5);
        string remaining = progress.Pass > 0 && fraction >= 1 ? L.Get("recording.finalizing")
            : progress.Remaining(s.Passes) is { } seconds ? L.Get("recording.eta", Time(Math.Ceiling(seconds) * 1000)[..^4])
            : L.Get("recording.calculating");
        c.Text(remaining, mx + 25, my + 88, 14, Muted, modal - 50);
        Control(new(mx + modal - 145, my + 133, 120, 34), L.Get("browser.cancel"), () => CloseRecording(r), enabled: !r.Cancellation!.IsCancellationRequested);

        void Change(RecordingOptions next)
        {
            if (r.Playing) PauseRecording(r);
            r.Settings = next;
            if (r.Scene is not null) { r.Message = ""; r.Failed = false; }
            hits.Clear();
        }
        void Control(Rect b, string label, Action action, bool active = false, bool enabled = true)
        {
            c.Fill(b, active ? Accent : Surface, 5, enabled ? 1 : .45f);
            if (enabled && b.Contains(mouseX, mouseY)) c.Fill(b, Foreground, 5, .09f);
            float font = Math.Clamp(13 * (b.Width - 10) / Math.Max(1, c.MeasureText(label, 13, active)), 10, 13);
            float pad = Math.Max(4, (b.Width - c.MeasureText(label, font, active)) / 2);
            c.Text(label, b.X + pad, b.Y + (b.Height - font - 4) / 2, font, !enabled ? Muted : active ? AccentForeground : Foreground, b.Width - pad - 3, active);
            hits.Add(new(b, action, enabled));
        }
        void Step(string key, string value, Action<int> adjust, bool down = true, bool up = true, string? field = null, decimal number = 0)
        {
            float valueX = x + w - 154;
            c.Text(key, x, y + 7, 13, Foreground, w - 159);
            Control(new(valueX, y, 28, 30), "‹", () => adjust(-1), enabled: down);
            Control(new(x + w - 28, y, 28, 30), "›", () => adjust(1), enabled: up);
            bool editing = field is not null && r.NumberField == field;
            if (field is not null)
            {
                Rect input = new(valueX + 32, y, 90, 30);
                c.Fill(input, Background, 4);
                if (editing || input.Contains(mouseX, mouseY)) c.Stroke(input, editing && r.InvalidNumber ? Error : Accent, radius: 4);
                if (editing)
                {
                    r.NumberBounds = input;
                    DrawInputText(c, new(input.X + 4, y + 6, 82, 18), r.NumberText, 13, true, field, centered: true);
                }
                hits.Add(new(input, () =>
                {
                    if (r.Playing) PauseRecording(r);
                    r.BeforeNumber = r.Settings;
                    r.NumberField = field;
                    r.InvalidNumber = false;
                    r.NumberText = number.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
                    SelectInput(field, r.NumberText);
                }, true));
            }
            if (!editing) c.Text(value, valueX + 77 - c.MeasureText(value, 12, true) / 2, y + 7, 12, Foreground, 100, true);
            y += 38;
        }
        void Divider() { y += 8; c.Line(x, y, x + w, y, Grid); y += 12; }
        void Pair(string a, bool firstValue, RecordingOptions firstNext, string b, bool secondValue, RecordingOptions secondNext)
        {
            Check(a, firstValue, firstNext, 0); Check(b, secondValue, secondNext, 1);
        }
        void Check(string key, bool value, RecordingOptions next, int column = -1)
        {
            var b = new Rect(x + (column == 1 ? w / 2 : 0), y, column < 0 ? w : w / 2, 30);
            DrawTestplayCheckbox(c, b, key == "SB" ? key : L.Get(key), value, () => Change(next));
            if (column != 0) y += 30;
        }
    }
}
