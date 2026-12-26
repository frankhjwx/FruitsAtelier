using FruitsAtelier.App.Rendering;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private static readonly (string Key, Func<EditorThemePalette, uint> Read, Func<EditorThemePalette, uint, EditorThemePalette> Write)[] ThemeColours =
    [
        ("settings.theme.background", p => p.Background, (p, rgb) => p with { Background = rgb }),
        ("settings.theme.panels", p => p.Panel, (p, rgb) => p with { Panel = rgb }),
        ("settings.theme.controls", p => p.Surface, (p, rgb) => p with { Surface = rgb }),
        ("settings.theme.text", p => p.Foreground, (p, rgb) => p with { Foreground = rgb }),
        ("settings.theme.secondaryText", p => p.Muted, (p, rgb) => p with { Muted = rgb }),
        ("settings.theme.borders", p => p.Grid, (p, rgb) => p with { Grid = rgb }),
        ("settings.theme.accent", p => p.Accent, (p, rgb) => p with { Accent = rgb }),
        ("settings.theme.playhead", p => p.Gold, (p, rgb) => p with { Gold = rgb }),
        ("settings.theme.curves", p => p.Purple, (p, rgb) => p with { Purple = rgb }),
        ("settings.theme.errors", p => p.Error, (p, rgb) => p with { Error = rgb })
    ];

    private EditorThemePalette? customThemePreview;
    internal Rect CustomThemeBounds => new((width - 632) / 2, (height - 464) / 2, 632, 464);

    private void OpenCustomTheme()
    {
        hits.Clear();
        customThemePreview = draftCustomTheme ?? EditorThemePalette.For(draftEditorTheme ?? LibrarySettings.EditorTheme);
        OpenSettingsColourPicker(0);
    }

    private void ConfirmCustomTheme()
    {
        if (!CommitSettingsColourHex()) return;
        draftCustomTheme = customThemePreview;
        draftEditorTheme = EditorThemeId.Custom;
        CloseSettingsColourPicker();
    }

    private void DrawCustomTheme(ICanvas c, EditorThemePalette preview)
    {
        var r = CustomThemeBounds;
        c.Fill(new(0, 0, width, height), 0, opacity: .62f);
        c.Fill(r, Panel, 8);
        c.Stroke(r, Grid, radius: 8);
        c.Text(L.Get("settings.customTheme"), r.X + 20, r.Y + 17, 18, Foreground, 380, true);
        string reset = L.Get("settings.indicatorReset");
        float resetWidth = Math.Min(200, c.MeasureText(reset, SettingsTextSize) + 28);
        SettingsButton(c, new(r.Right - 20 - resetWidth, r.Y + 12, resetWidth, 32), reset, () =>
        {
            customThemePreview = EditorThemePalette.For(EditorThemeId.Graphite);
            OpenSettingsColourPicker(settingsColourIndex);
        });

        for (int i = 0; i < ThemeColours.Length; i++)
        {
            int index = i;
            var row = new Rect(r.X + 20, r.Y + 58 + i * 39, 236, 35);
            bool selected = settingsColourIndex == i;
            bool hover = row.Contains(mouseX, mouseY);
            c.Fill(row, selected ? SelectedSurface : hover ? HoverSurface : Surface, 4);
            if (selected) c.Stroke(row, Accent, radius: 4);
            uint colour = ThemeColours[i].Read(preview);
            var swatch = new Rect(row.X + 8, row.Y + 7, 21, 21);
            c.Fill(swatch, colour, 3);
            c.Stroke(swatch, Grid, radius: 3);
            c.Text(L.Get(ThemeColours[i].Key), row.X + 38, row.Y + 9, SettingsTextSize, Foreground, 128);
            c.Text($"#{colour:X6}", row.Right - 66, row.Y + 10, 12, Muted, 62);
            hits.Add(new(row, () =>
            {
                if (CommitSettingsColourHex()) OpenSettingsColourPicker(index);
            }, true));
        }

        float x = r.X + 276, w = r.Right - 20 - x;
        DrawThemePreview(c, new(x, r.Y + 58, w, 128), preview);
        settingsPalette = new(x, r.Y + 202, w, 112);
        DrawColourChart(c, settingsPalette, settingsHue, settingsSaturation, settingsValue);
        settingsHueTrack = new(x, settingsPalette.Bottom + 12, w, 18);
        DrawHueTrack(c, settingsHueTrack, settingsHue);
        c.Text(L.Get("settings.indicatorHex"), x, r.Y + 364, SettingsTextSize, Foreground, w - 188);
        DrawSettingsHexField(c, new(r.Right - 196, r.Y + 356, 134, 32));
        var sample = new Rect(r.Right - 52, r.Y + 356, 32, 32);
        c.Fill(sample, SettingsPickerColour, 4);
        c.Stroke(sample, Grid, radius: 4);
        c.Text(settingsColourError, x, r.Y + 390, SettingsHintSize, Error, w);
        float buttonWidth = (w - 12) / 2;
        SettingsButton(c, new(x, r.Bottom - 52, buttonWidth, 32), L.Get("settings.indicatorCancel"), CancelSettingsColourPicker);
        SettingsButton(c, new(x + buttonWidth + 12, r.Bottom - 52, buttonWidth, 32), L.Get("settings.indicatorDone"), ConfirmCustomTheme, active: true);
    }

    private static void DrawThemePreview(ICanvas c, Rect r, EditorThemePalette p)
    {
        c.Fill(r, p.Panel, 5);
        c.Text(L.Get("dock.preview"), r.X + 11, r.Y + 7, 12, p.Foreground, r.Width - 112, true);
        c.Text(Time(84500), r.Right - 86, r.Y + 7, 12, p.Muted, 62);
        c.Circle(r.Right - 14, r.Y + 15, 4, p.Error);

        float top = r.Y + 30, left = r.X + 105;
        c.Fill(new(left, top, r.Right - left, r.Bottom - top), p.Background);
        c.Line(r.X, top, r.Right, top, p.Grid);
        c.Line(left, top, left, r.Bottom, p.Grid);
        ReadOnlySpan<string> labels = ["tools.select", "tools.fruit", "tools.fslider"];
        for (int i = 0; i < labels.Length; i++)
        {
            var button = new Rect(r.X + 7, top + 7 + i * 29, 91, 25);
            c.Fill(button, i == 0 ? MixThemeColour(p.Surface, p.Accent, .18f) : p.Surface, 3);
            if (i == 0) c.Stroke(button, p.Accent, radius: 3);
            c.Text(L.Get(labels[i]), button.X + 8, button.Y + 5, 11, i == 0 ? p.Accent : p.Foreground, button.Width - 14);
        }

        for (int i = 1; i < 8; i++)
        {
            float x = left + (r.Right - left) * i / 8;
            c.Line(x, top, x, r.Bottom, p.Grid, opacity: .65f);
        }
        for (int i = 1; i < 5; i++)
            c.Line(left, top + 20 * i, r.Right, top + 20 * i, p.Grid);
        c.Line(left, top + 60, r.Right, top + 60, p.Gold, 1.5f);
        c.Fill(new(left, top + 57, 5, 6), p.Gold);
        float start = left + 58, end = left + 173;
        for (int i = 0; i <= 12; i++)
        {
            float t = i / 12f;
            c.Circle(start + (end - start) * t * t, top + 20 + 60 * t, i is 0 or 12 ? 6 : 2.5f, p.Purple);
        }
        c.Circle(end, top + 20, 6, p.Accent);
        c.Circle(start, top + 80, 6, p.Accent);
        c.Stroke(r, p.Grid, radius: 5);
    }
}
