using FruitsAtelier.App.Audio;
using FruitsAtelier.Core;
using L = FruitsAtelier.Localization.Strings;

internal static class EditorThemeTests
{
    public static void Run()
    {
        string language = L.Language;
        string root = Path.GetFullPath(Path.Combine("artifacts/tests/editor-themes", Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(root);
        string path = Path.Combine(root, "settings.json");
        File.WriteAllText(path, "{}");
        Check(LibrarySettings.Load(path).EditorTheme == EditorThemeId.Graphite, "Older settings retain Graphite.");
        File.WriteAllText(path, "{\"EditorTheme\":999}");
        Check(LibrarySettings.Load(path).EditorTheme == EditorThemeId.Graphite, "Unknown theme falls back safely.");
        Check(Enum.GetValues<EditorThemeId>().Length == 7, "Seven editor themes are available.");
        try
        {
            CheckSeasonalTheme(root);
            foreach (string locale in new[] { "en", "zh-CN" })
            foreach (var theme in Enum.GetValues<EditorThemeId>())
            {
                L.SetLanguage(locale);
                var ui = new Ui(false); ui.Resize(1440, 900);
                ui.View.LibrarySettings.Workspace = root;
                ui.View.LibrarySettings.OsuRoot = "";
                ui.View.LibrarySettings.EditorTheme = EditorThemeId.Graphite;
                var document = ui.View.Document;
                bool dirty = ui.View.IsDirty;
                string? skin = ui.View.LibrarySettings.SelectedSkin;
                ui.View.OpenSettings(); ui.Paint(); ui.ClickText(L.Get("settings.appearance"));
                Select();
                Check(ui.Canvas.Fills.Any(f => f.Color == EditorThemePalette.For(theme).Panel), "Preview updates panel colors.");
                Check(ui.View.LibrarySettings.EditorTheme == EditorThemeId.Graphite, "Preview does not persist before Apply.");
                ui.Key(27);
                Check(ui.Canvas.Fills.Any(f => f.Color == EditorThemePalette.For(EditorThemeId.Graphite).Background), "Cancel restores original colors.");
                ui.View.OpenSettings(); ui.Paint(); ui.ClickText(L.Get("settings.appearance")); Select();
                ui.View.ApplySettings(path, force: true); ui.Paint(); ui.Key(27);
                Check(LibrarySettings.Load(path).EditorTheme == theme, "Applied theme survives persistence.");
                Check(ReferenceEquals(ui.View.Document, document) && ui.View.IsDirty == dirty, "Theme changes preserve map content and dirty state.");
                Check(ui.View.LibrarySettings.SelectedSkin == skin, "Editor themes preserve osu skin selection.");
                var other = new Ui(false);
                other.View.LibrarySettings.EditorTheme = EditorThemeId.Graphite; other.Paint();
                Check(other.Canvas.Fills.Any(f => f.Color == EditorThemePalette.For(EditorThemeId.Graphite).Background), "Theme is per editor instance.");
                var palette = EditorThemePalette.For(theme);
                Check(!ui.View.LightEditorTheme, "All seven editor themes use dark surfaces.");
                Check(Contrast(palette.Foreground, palette.Panel) >= 4.5 && Contrast(palette.Muted, palette.Surface) >= 3,
                    "Themes retain readable body and secondary text.");

                void Select()
                {
                    var bounds = ui.View.EditorThemeSelectorBounds;
                    ui.Click(bounds.X + 12, bounds.Y + 12);
                    string name = L.Get("settings.theme." + theme.ToString().ToLowerInvariant());
                    var item = ui.Canvas.Texts.Last(t => t.Value == name || t.Value == "✓ " + name);
                    ui.Click(item.X + 3, item.Y + 3);
                }
            }
        }
        finally { L.SetLanguage(language); }
    }

    private sealed class Clock(int offset = 8) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone { get; } = TimeZoneInfo.CreateCustomTimeZone("Local", TimeSpan.FromHours(offset), "Local", "Local");
        public DateTimeOffset Utc = new(2026, 12, 23, 16, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Utc;
        public override long GetTimestamp() => Utc.Ticks;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
    }

    private static void CheckSeasonalTheme(string root)
    {
        var clock = new Clock();
        string path = Path.Combine(root, "seasonal.json");
        new LibrarySettings { Workspace = Path.Combine(root, "workspace"), EditorTheme = EditorThemeId.Midnight }.Save(path);
        var ui = Start();
        string texture = "papaya.png";
        bool Visible() => ui.Canvas.Images.Any(i => Path.GetFileName(i.Path) == texture);
        bool Snow() => ui.Canvas.Circles.Any(d => d.Color == 0xE7FFFF);
        bool Festive() => ui.Canvas.Fills.Any(f => f.Color == EditorThemePalette.Christmas.Background);
        bool NewYear() => ui.Canvas.Fills.Any(f => f.Color == EditorThemePalette.ChineseNewYear.Background);
        bool Lanterns() => ui.Canvas.Images.Any(i => Path.GetFileName(i.Path) == "lantern.png");
        bool Confetti() => ui.Canvas.Lines.Any(l => l.Color == 0xFFCF62);
        FruitsAtelier.App.Rendering.Rect Pet() => ui.Canvas.Images.Last(i => Path.GetFileName(i.Path) == texture).Bounds;
        void Advance(int ms) { clock.Utc = clock.Utc.AddMilliseconds(ms); ui.Paint(); }
        void CheckSnowCoverage()
        {
            var start = clock.Utc;
            foreach (var (width, height, seconds) in new[] { (980, 620, 362.5), (1440, 900, 520), (1920, 1080, 792) })
            {
                clock.Utc = start.AddSeconds(seconds);
                ui.Resize(width, height);
                var regions = ui.Canvas.Circles.Where(c => c.Color == 0xE7FFFF && c.X >= 0 && c.X < width && c.Y >= 0 && c.Y < height)
                    .Select(c => ((int)(c.X * 4 / width), (int)(c.Y * 3 / height))).Distinct().Count();
                Check(regions >= 10, $"Snow covers the Library at {width}x{height} after {seconds}s.");
            }
            clock.Utc = start;
            ui.Resize(980, 620);
        }
        void CheckWalk(int direction)
        {
            var feet = ui.Canvas.Images.Where(i => Path.GetFileName(i.Path) == texture).Take(2).ToArray();
            float startX = Pet().X;
            Advance(80);
            var moved = ui.Canvas.Images.Where(i => Path.GetFileName(i.Path) == texture).Take(2).ToArray();
            Check(direction * (Pet().X - startX) > 0, "Papaya walks in the expected direction.");
            Check(Math.Abs(moved[0].Bounds.X - feet[0].Bounds.X) < .01f && moved[0].Bounds.Y == feet[0].Bounds.Y,
                "The supporting foot stays planted as the body advances.");
            Check(direction * (moved[1].Bounds.X - feet[1].Bounds.X) > 0 && moved[1].Bounds.Y < feet[1].Bounds.Y,
                "The raised foot swings in the direction of travel.");
        }
        void Drag(float x, float y)
        {
            var p = Pet();
            ui.View.PointerDown(Math.Clamp(p.X + p.Width / 2, 1, ui.Width - 1), Math.Clamp(p.Y + p.Height / 2, 1, ui.Height - 1), 0, false, false);
            Check(ui.View.WantsCapture, "The pet captures a drag.");
            ui.View.PointerMove(x, y, false, false);
            ui.View.PointerUp(x, y, 0); ui.Paint();
            Check(!ui.View.WantsCapture, "Release clears capture.");
        }
        void CheckPeek(bool left)
        {
            float x = left ? 2 : ui.Width - 2;
            float Reach() => left ? Pet().Right : ui.Width - Pet().X;
            Drag(x, 290);
            ui.View.PointerLeave(); ui.Paint(); Advance(250);
            float tucked = Reach();
            Check(tucked is > 53 and < 70, "Papaya rests partly behind the edge.");
            ui.View.PointerMove(x, 255, false, false); ui.Paint(); Advance(50);
            Check(Reach() > tucked && Reach() < 78, "Papaya eases out under the pointer.");
            Advance(120);
            float peak = Reach();
            Check(peak is > 78 and < 81, "The head bounces out with both feet hidden behind the edge.");
            Advance(200);
            Check(ui.View.PapayaHovered && Reach() > tucked + 9 && Reach() < peak, "Papaya settles with the original edge still hovered.");
            if (left) ui.View.PointerLeave();
            else ui.View.PointerMove(480, 290, false, false);
            ui.Paint(); Advance(100);
            Check(Reach() > tucked && Reach() < 78, "Papaya eases back when the pointer moves away.");
            Advance(150);
            Check(!ui.View.PapayaHovered && Math.Abs(Reach() - tucked) < 5, "Papaya returns to the edge.");
        }
        void OpenChoices()
        {
            ui.View.OpenSettings(); ui.Paint(); ui.ClickSettingsCategory("settings.appearance");
            Check((ui.View.LibraryMusicTrack is not null) == (ui.View.LibraryVisible && (Festive() || NewYear())), "Library volume and theme settings keep the current music.");
            var r = ui.View.EditorThemeSelectorBounds;
            ui.Click(r.X + 10, r.Y + 10);
        }
        Ui Start()
        {
            var window = new Ui(false, clock);
            window.View.InitializeLibrary(true, LibrarySettings.Load(path));
            window.Resize(980, 620);
            for (int i = 0; i < 400 && window.View.LibraryLoading; i++) { Thread.Sleep(10); window.Paint(); }
            Check(!window.View.LibraryLoading, "The seasonal Library fixture finished loading.");
            window.View.StopFileMonitoring();
            window.View.CompleteLibraryCacheWrites();
            return window;
        }

        Check(Festive() && Visible() && Snow() && ui.View.LibraryMusicTrack == LibraryMusic.Christmas, "Local midnight on the 24th activates the Library theme and music.");
        CheckWalk(1);
        ui.Click(Pet().X + 53, ui.Height - 46);
        Check(ui.Canvas.Texts.Any(t => t.Value == L.Get("library.papayaHint", L.Get("settings.theme.midnight"))),
            "Clicking names the user's regular theme.");
        CheckPeek(true);
        Drag(490, 2); Check(Pet().Y < 0 && Pet().Bottom > 0 && !ui.View.LibraryTextFocused, "Peeks from the top without focusing search.");
        CheckPeek(false);
        Drag(500, 210); float start = Pet().Y; Advance(80);
        Check(Pet().Y > start && Pet().Bottom < 620, "An interior release falls gradually.");
        for (int i = 0; i < 20; i++) Advance(50);
        Check(Math.Abs(Pet().Bottom - 620) < 5, "The pet lands on the floor.");
        Drag(270, 618); Check(Math.Abs(Pet().Bottom - 620) < 5, "The bottom edge accepts direct drops.");
        Drag(972, 619); Advance(500); Advance(900);
        CheckWalk(-1);
        OpenChoices(); ui.ClickText(L.Get("settings.theme.midnight"));
        Check(!Festive() && !Visible() && ui.View.LibraryMusicTrack is null, "The regular palette preview stops the Library music.");
        ui.Key(27); Check(Festive() && Visible() && ui.View.LibraryMusicTrack == LibraryMusic.Christmas, "Cancel restores the seasonal preview and music.");
        OpenChoices(); ui.ClickText(L.Get("settings.theme.midnight")); ui.View.ApplySettings(path); ui.Key(27);
        Check(!Visible() && !Snow() && !Festive(), "Apply removes all Library effects.");
        ui = Start();
        Check(!Festive() && !Visible() && ui.View.LibraryMusicTrack is null, "A same-day restart honours the saved choice.");
        clock.Utc = clock.Utc.AddDays(1); ui.Paint();
        Check(!Festive() && !Visible() && !Snow() && ui.View.LibraryMusicTrack is null, "Midnight keeps the chosen theme on the 25th.");
        ui = Start();
        Check(!Festive() && !Visible() && ui.View.LibraryMusicTrack is null, "A restart on the 25th honours the choice made on the 24th.");
        clock.Utc = clock.Utc.AddYears(1).AddDays(-1);
        ui = Start();
        Check(Festive() && Visible() && ui.View.LibraryMusicTrack == LibraryMusic.Christmas, "Next year's event starts normally.");
        clock.Utc = clock.Utc.AddDays(1);
        ui = Start();
        Check(Festive() && Visible() && ui.View.LibraryMusicTrack == LibraryMusic.Christmas, "The 25th is included without a dismissal.");
        ui.View.CloseLibrary(); ui.PaintUntilReady();
        Check(!ui.View.LibraryVisible && Festive() && !Visible() && !Snow() && ui.View.LibraryMusicTrack is null, "The editor only changes colours.");
        ui.View.StartTestplay(); ui.Paint();
        Check(ui.View.IsTestplaying && Festive() && !Visible() && !Snow() && ui.View.LibraryMusicTrack is null, "Testplay only changes colours.");
        ui.View.StopTestplay();
        ui = Start();
        CheckSnowCoverage();
        clock.Utc = clock.Utc.AddDays(1); ui.Paint();
        Check(!Festive() && ui.View.LibraryMusicTrack is null && ui.Canvas.Fills.Any(f => f.Color == EditorThemePalette.For(EditorThemeId.Midnight).Background),
            "An open window restores the regular palette on the 26th.");
        OpenChoices();
        Check(!ui.Canvas.Texts.Any(t => t.Value.Contains(L.Get("settings.theme.christmas"))), "The seasonal choice is hidden outside the event.");
        ui.Key(27); ui.Key(27);

        foreach (int offset in new[] { -12, 14 })
        {
            var eve = new DateTimeOffset(2027, 2, 4, 16, 0, 0, TimeSpan.Zero);
            clock = new Clock(offset) { Utc = eve.AddTicks(-1) };
            ui = Start();
            Check(!NewYear() && ui.View.LibraryMusicTrack is null, "Before midnight in China the regular theme is active.");
            clock.Utc = eve;
            ui = Start();
            Check(NewYear() && Lanterns() && Confetti() && !Snow() && !Visible() && ui.View.LibraryMusicTrack == LibraryMusic.ChineseNewYear,
                "New Year's Eve starts at UTC+8 midnight in every time zone.");
            var pet = ui.Canvas.Images.Last(i => Path.GetFileName(i.Path) == "papaya-lunar.png").Bounds;
            ui.Click(pet.X + 53, ui.Height - 46);
            Check(ui.Canvas.Texts.Any(t => t.Value == L.Get("library.papayaNewYearHint", L.Get("settings.theme.midnight"))),
                "The New Year greeting identifies the saved theme.");
            clock.Utc = eve.AddDays(2).AddTicks(-1); ui.Paint();
            Check(NewYear() && Lanterns(), "The full first lunar day is included.");
            clock.Utc = eve.AddDays(2); ui.Paint();
            Check(!NewYear() && !Lanterns() && !Confetti() && ui.View.LibraryMusicTrack is null, "Day two ends the event at midnight in China.");
        }

        clock = new Clock(-12) { Utc = new(2025, 1, 27, 16, 0, 0, TimeSpan.Zero) };
        ui = Start();
        OpenChoices();
        Check(ui.Canvas.Texts.Any(t => t.Value.Contains(L.Get("settings.theme.chineseNewYear"))), "The January event appears in Appearance.");
        ui.ClickText(L.Get("settings.theme.midnight")); ui.View.ApplySettings(path); ui.Key(27);
        Check(LibrarySettings.Load(path).SeasonalThemeDismissedOn == new DateOnly(2025, 1, 28), "Dismissal follows the event calendar.");
        ui = Start();
        Check(!NewYear() && !Lanterns() && ui.View.LibraryMusicTrack is null, "Restart respects the UTC+8 dismissal.");
        clock.Utc = clock.Utc.AddDays(1); ui.Paint();
        Check(!NewYear() && !Lanterns() && ui.View.LibraryMusicTrack is null, "The previous evening's choice survives midnight in China.");
        ui = Start();
        Check(!NewYear() && !Confetti() && ui.View.LibraryMusicTrack is null, "The previous evening's choice survives restart on lunar day one.");
        clock.Utc = new(2025, 12, 25, 0, 0, 0, TimeSpan.Zero);
        ui = Start();
        Check(Festive() && Visible(), "A New Year dismissal leaves Christmas available.");
        clock.Utc = new(2026, 2, 15, 16, 0, 0, TimeSpan.Zero);
        ui = Start();
        Check(NewYear() && Lanterns() && ui.View.LibraryMusicTrack == LibraryMusic.ChineseNewYear, "The next New Year's Eve starts normally.");
        texture = "papaya-lunar.png";
        CheckPeek(true);
        CheckPeek(false);
        ui.View.CloseLibrary(); ui.PaintUntilReady();
        Check(NewYear() && !Lanterns() && !Confetti() && ui.View.LibraryMusicTrack is null, "Only New Year colours remain in the editor.");
        ui.View.StartTestplay(); ui.Paint();
        Check(ui.View.IsTestplaying && NewYear() && !Lanterns() && !Confetti() && ui.View.LibraryMusicTrack is null,
            "Only New Year colours remain in testplay.");
        ui.View.StopTestplay();
    }

    private static double Contrast(uint a, uint b)
    {
        static double Channel(uint value) { double c = value / 255d; return c <= .04045 ? c / 12.92 : Math.Pow((c + .055) / 1.055, 2.4); }
        static double Luminance(uint c) => .2126 * Channel((c >> 16) & 255) + .7152 * Channel((c >> 8) & 255) + .0722 * Channel(c & 255);
        double x = Luminance(a), y = Luminance(b);
        return (Math.Max(x, y) + .05) / (Math.Min(x, y) + .05);
    }

    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
}
