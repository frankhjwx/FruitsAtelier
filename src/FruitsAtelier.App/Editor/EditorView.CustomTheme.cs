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

    private enum ThemePage { Library, Canvas, Testplay }
    private ThemePage themePage;
    private EditorView? customThemePreview;
    internal Rect CustomThemeBounds => new(Math.Max(20, (width - 900) / 2), (height - 548) / 2, Math.Min(width - 40, 900), 548);
    internal Rect ThemePreviewBounds => new(CustomThemeBounds.X + 276, CustomThemeBounds.Y + 100, CustomThemeBounds.Width - 296, 382);

    private void OpenCustomTheme()
    {
        hits.Clear();
        themePage = LibraryVisible ? ThemePage.Library : ThemePage.Canvas;
        var preview = customThemePreview = new EditorView(loadDemo: false)
        {
            skin = skin, HasEditorProject = true, ProjectName = L.Get("dock.preview"), pinPlayhead = true
        };
        preview.LibrarySettings.Workspace = LibrarySettings.Workspace;
        preview.LibrarySettings.EditorTheme = EditorThemeId.Custom;
        preview.LibrarySettings.CustomTheme = draftCustomTheme ?? EditorThemePalette.For(draftEditorTheme ?? LibrarySettings.EditorTheme);
        preview.LibrarySettings.RomanisedMetadata = LibrarySettings.RomanisedMetadata;
        preview.Document.Name = preview.ProjectName;
        preview.Document.ApproachRate = 5;
        preview.Document.Fruits.Add(new Fruit { TimeMs = 250, X = 128 });
        preview.Document.Tracks.Add(new CurveTrack
        {
            Name = L.Get("tools.fslider"), Kind = CurveKind.Linear,
            Nodes = { new Anchor { TimeMs = 625, X = 288 }, new Anchor { TimeMs = 1000, X = 408 } }
        });
        preview.EnsureConversion();
        preview.PreviewObjects();
        preview.testplayFrame = new(0, 256, 0, false, false, false, null, 0, [], [], [], []);
        PrepareThemeLibrary(preview);
        OpenSettingsColourPicker(0);
    }

    private void PrepareThemeLibrary(EditorView preview)
    {
        // Snapshot only cached rows. A colour change must not request pages or start a difficulty scan.
        var rows = new List<LibrarySetRow>();
        if (libraryBrowser is { } browser)
        {
            int first = Math.Min(browser.IndexAtOffset(libraryScroll), Math.Max(0, browser.Count - 8));
            for (int i = first; i < Math.Min(first + 16, browser.Count); i++)
                if (browser.Get(i) is { Header: null } row) rows.Add(row with { Index = rows.Count });
        }
        if (rows.Count == 0)
        {
            var map = new LibraryMap("", "", preview.ProjectName, "", L.Get("app.name"), "", "", preview.CurrentDifficultyName, "", "", "", "");
            rows.Add(new(0, preview.ProjectName, map, 1));
        }
        var selected = rows.FirstOrDefault(row => row.Key == libraryBrowser?.Selected?.Key) ?? rows[0];
        var details = new List<LibraryMap>();
        if (libraryBrowser?.Selected?.Key == selected.Key)
            for (int i = 0; i < 14 && libraryBrowser.Detail(i) is { } map; i++) details.Add(map);
        if (details.Count == 0) details.Add(selected.Map);
        foreach (var map in details) preview.libraryRatings[map.Path] = libraryRatings.GetValueOrDefault(map.Path);
        preview.libraryBrowser = LibraryBrowser.Restore(new(rows.Count, rows.Count, [], [new(0, rows.ToArray())],
            selected, selected.Key, 0, details.ToArray()));
        preview.selectedLibraryGroup = selected.Key;
        preview.libraryResultsReady = true;
    }

    private void ConfirmCustomTheme()
    {
        if (!CommitSettingsColourHex()) return;
        draftCustomTheme = customThemePreview!.Theme;
        draftEditorTheme = EditorThemeId.Custom;
        CloseSettingsColourPicker();
    }

    private void DrawCustomTheme(ICanvas c, EditorView preview)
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
            preview.LibrarySettings.CustomTheme = EditorThemePalette.For(EditorThemeId.Graphite);
            OpenSettingsColourPicker(settingsColourIndex);
        });

        for (int i = 0; i < ThemeColours.Length; i++)
        {
            int index = i;
            var row = new Rect(r.X + 20, r.Y + 58 + i * 29, 236, 26);
            bool selected = settingsColourIndex == i;
            bool hover = row.Contains(mouseX, mouseY);
            c.Fill(row, selected ? SelectedSurface : hover ? HoverSurface : Surface, 4);
            if (selected) c.Stroke(row, Accent, radius: 4);
            uint colour = ThemeColours[i].Read(preview.Theme);
            var swatch = new Rect(row.X + 8, row.Y + 4, 18, 18);
            c.Fill(swatch, colour, 3);
            c.Stroke(swatch, Grid, radius: 3);
            c.Text(L.Get(ThemeColours[i].Key), row.X + 34, row.Y + 4, SettingsTextSize, Foreground, 132);
            c.Text($"#{colour:X6}", row.Right - 66, row.Y + 5, 12, Muted, 62);
            hits.Add(new(row, () =>
            {
                if (CommitSettingsColourHex()) OpenSettingsColourPicker(index);
            }, true));
        }

        settingsPalette = new(r.X + 20, r.Y + 358, 236, 96);
        DrawColourChart(c, settingsPalette, settingsHue, settingsSaturation, settingsValue);
        settingsHueTrack = new(settingsPalette.X, settingsPalette.Bottom + 10, settingsPalette.Width, 18);
        DrawHueTrack(c, settingsHueTrack, settingsHue);
        float footer = r.Bottom - 52;
        c.Text(L.Get("settings.indicatorHex"), r.X + 20, footer + 7, SettingsTextSize, Foreground, 114);
        DrawSettingsHexField(c, new(r.X + 140, footer, 76, 32));
        var sample = new Rect(r.X + 224, footer, 32, 32);
        c.Fill(sample, SettingsPickerColour, 4);
        c.Stroke(sample, Grid, radius: 4);
        c.Text(settingsColourError, r.X + 20, footer + 33, SettingsHintSize, Error, r.Width - 40);

        var frame = ThemePreviewBounds;
        float tabWidth = (frame.Width - 16) / 3;
        ReadOnlySpan<string> tabs = ["library.title", "settings.mappingCanvas", "settings.testplay"];
        for (int i = 0; i < tabs.Length; i++)
        {
            var page = (ThemePage)i;
            SettingsButton(c, new(frame.X + i * (tabWidth + 8), r.Y + 58, tabWidth, 32),
                L.Get(tabs[i]), () => themePage = page, active: themePage == page);
        }
        DrawThemePreview(c, frame, preview);
        SettingsButton(c, new(r.Right - 272, footer, 120, 32), L.Get("settings.indicatorCancel"), CancelSettingsColourPicker);
        SettingsButton(c, new(r.Right - 140, footer, 120, 32), L.Get("settings.indicatorDone"), ConfirmCustomTheme, active: true);
    }

    private void DrawThemePreview(ICanvas c, Rect frame, EditorView preview)
    {
        float scale = frame.Height / 900;
        var scaled = new ScaledCanvas(c, frame, scale);
        preview.width = frame.Width / scale;
        preview.height = 900;
        preview.LibraryVisible = themePage == ThemePage.Library;
        preview.hits.Clear();
        c.Clip(frame);
        try
        {
            switch (themePage)
            {
                case ThemePage.Library: preview.DrawLibrary(scaled); break;
                case ThemePage.Canvas: preview.Render(scaled, preview.width, preview.height); break;
                case ThemePage.Testplay: preview.DrawTestplay(scaled); break;
            }
        }
        finally { c.Unclip(); }
        c.Stroke(frame, Grid);
    }
}
