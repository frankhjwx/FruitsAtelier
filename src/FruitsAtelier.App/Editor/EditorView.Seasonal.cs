using System.Numerics;
using FruitsAtelier.App.Rendering;
using L = FruitsAtelier.Localization.Strings;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private LibraryPapaya? papaya;
    private bool SeasonalLibraryActive => seasonalEvent.HasValue && LibraryVisible && ReferenceEquals(Theme, SeasonalPalette)
        && !StartupDialogVisible && !updatesPage && !resourcePage && !LibraryOpening && !IsTestplaying && !ErrorVisible && !SongSetupVisible;
    internal Core.Hitsound? LibraryMusicTrack => !SeasonalLibraryActive ? null
        : IsChineseNewYear ? Audio.LibraryMusic.ChineseNewYear : Audio.LibraryMusic.Christmas;
    private bool SeasonalLibraryVisible => SeasonalLibraryActive && !librarySettingsOpen && !collectionDialogOpen && !DiscardConfirmationVisible;
    private bool PapayaHit(float x, float y) => papaya is not null && SeasonalLibraryVisible
        && contextItems.Count == 0 && !languageMenuOpen && papaya.Contains(x, y);
    public bool PapayaHovered => papaya is { Pressed: true } || PapayaHit(mouseX, mouseY);

    private void DrawSeasonalLibrary(ICanvas c)
    {
        if (!SeasonalLibraryVisible) return;
        papaya ??= new LibraryPapaya(timeProvider, width * .16f, IsChineseNewYear);
        float time = (float)(papaya.Seconds % 3600);
        if (IsChineseNewYear) DrawLanterns(c, time);
        else DrawChristmasLights(c, time);
        DrawSeasonalParticles(c, time);
        papaya.Draw(c, width, height, LibrarySettings.EditorTheme, PapayaHovered);
    }

    private void DrawChristmasLights(ICanvas c, float time)
    {
        ReadOnlySpan<uint> colours = [0xFF686C, 0xFFD279, 0x78E3C2, 0xFFF0C9];
        int count = Math.Max(1, (int)Math.Round(width / 216)) * 6;
        float previous = HeaderHeight;
        for (int i = 1; i <= count; i++)
        {
            float x = width * i / count;
            float y = HeaderHeight + 16 * MathF.Abs(MathF.Sin(i * MathF.PI / 6));
            c.Line(width * (i - 1) / count, previous, x, y, 0x668E79, 1.25f, .8f);
            previous = y;
            if (i % 6 == 0) continue;
            uint colour = colours[i % colours.Length];
            float light = .8f + .2f * MathF.Sin(time * 2 + i * 3.6f);
            c.Line(x, y, x, y + 5, 0x799886, 2);
            c.Circle(x, y + 8, 8, colour, opacity: .08f * light);
            c.Circle(x, y + 8, 5, colour, opacity: .14f * light);
            c.Fill(new(x - 2.5f, y + 4, 5, 7), colour, 2.5f, light);
            c.Circle(x - .6f, y + 6, .9f, 0xFFFFFF, opacity: light);
        }
    }

    private static readonly string Lantern = Path.Combine(AppContext.BaseDirectory, "assets", "icons", "library", "lantern.png");

    private void DrawLanterns(ICanvas c, float time)
    {
        int spans = Math.Max(2, (int)Math.Round(width / 206));
        float step = width / spans;
        for (int i = 0; i < spans; i++)
        {
            float left = i * step;
            float previous = HeaderHeight;
            for (int j = 1; j <= 16; j++)
            {
                float u = j / 16f, y = HeaderHeight + 36 * u * (1 - u);
                c.Line(left + (j - 1) * step / 16, previous, left + j * step / 16, y, 0xC67E3B, 1, .72f);
                previous = y;
            }
            for (int j = -1; j <= 1; j++)
            {
                float x = left + step / 2 + j * 32;
                float sway = MathF.Sin(time * 1.5f + i * 1.7f + j * .5f);
                float size = j == 0 ? 32 : 21;
                float y = HeaderHeight + (j == 0 ? 10 : 8);
                c.Circle(x, y + size * .35f, size * .55f, 0xFF842C, opacity: .075f + .025f * sway);
                c.SpriteImage(Lantern, new(x - size * .4f + sway, y, size * .8f, size),
                    0xFFFFFF, new(0, 0, 128, 160), 1, -4 * sway, false);
            }
        }
    }

    private readonly record struct Particle(float X, float Y, float Speed, float Phase);
    private Particle[]? particles;

    private static Particle[] CreateParticles()
    {
        var random = new Random(1225);
        var flakes = new Particle[160];
        // Each layer fills a jittered grid and falls together so it cannot collapse into bands over time.
        const int columns = 5, rows = 4;
        for (int i = 0; i < flakes.Length; i++)
        {
            int layer = i / (columns * rows);
            float x = (i % columns + random.NextSingle()) / columns;
            float y = (i % rows + random.NextSingle()) / rows;
            flakes[i] = new(x, y, 21 + layer * 17 % 39, random.NextSingle() * MathF.Tau);
        }
        return flakes;
    }

    private void DrawSeasonalParticles(ICanvas c, float time)
    {
        particles ??= CreateParticles();
        bool confetti = IsChineseNewYear;
        int count = Math.Clamp((int)(width * height / 14500), 32, particles.Length);
        if (confetti) count /= 3;
        for (int i = 0; i < count; i++)
        {
            var flake = particles[i];
            float x = flake.X * width + 18 * MathF.Sin(time * .8f + flake.Phase);
            float y = (flake.Y * (height + 24) + time * flake.Speed) % (height + 24) - 12;
            float opacity = .36f + .18f * MathF.Sin(time * 1.4f + i * 3.7f);
            if (confetti)
            {
                float angle = time * 1.6f + flake.Phase;
                float dx = 2.6f * MathF.Cos(angle), dy = 2.6f * MathF.Sin(angle);
                c.Line(x - dx, y - dy, x + dx, y + dy, 0xFFCF62, 1 + 1.5f * MathF.Abs(MathF.Cos(angle * 1.7f)), opacity);
                continue;
            }
            if (i % 7 != 0)
            {
                c.Circle(x, y, flake.Speed * .034f, 0xE7FFFF, opacity: opacity);
                continue;
            }
            for (int arm = 0; arm < 3; arm++)
            {
                float angle = i + arm * MathF.PI / 3 + time * .42f;
                float dx = MathF.Cos(angle) * 4, dy = MathF.Sin(angle) * 4;
                c.Line(x - dx, y - dy, x + dx, y + dy, 0xE7FFFF, 1.2f, opacity);
            }
        }
    }

    private sealed class LibraryPapaya(TimeProvider clock, float startX, bool lunar)
    {
        private enum Edge { Floor, Left, Right, Top, Falling }
        private readonly string sprite = Path.Combine(AppContext.BaseDirectory, "assets", "icons", "library", lunar ? "papaya-lunar.png" : "papaya.png");
        private const float Size = 106, Half = Size / 2, Stride = 32;
        private readonly long start = clock.GetTimestamp();
        public double Seconds => clock.GetElapsedTime(start).TotalSeconds;
        private double lastDraw, hintUntil, restUntil;
        private Rect hintBounds;
        private Edge edge;
        private Vector2 centre = new(startX, 0);
        private Vector2? press;
        private Vector2 dragCentre;
        private bool dragging;
        private float speedY, walkPhase;
        private bool peeking;
        private double peekStarted;
        private float peek, peekFrom;
        private int direction = 1;
        public bool Pressed => press.HasValue;
        public bool Contains(float x, float y)
        {
            if (x < 0 || y < 0) return false;
            if (hintBounds.Contains(x, y)) return true;
            // Keep the area between the face and its edge active as the face moves away from the pointer.
            if (edge == Edge.Left) x = Math.Max(x, centre.X);
            if (edge == Edge.Right) x = Math.Min(x, centre.X);
            return Vector2.DistanceSquared(new(x, y), centre) < Half * Half;
        }

        public void Press(float x, float y)
        {
            hintUntil = 0;
            if (!hintBounds.Contains(x, y)) press = new(x, y);
        }

        public void Move(float x, float y)
        {
            if (press is not { } down) return;
            var delta = new Vector2(x, y) - down;
            if (delta.LengthSquared() > 16) dragging = true;
            dragCentre = centre + delta;
        }

        public void Cancel() { press = null; dragging = false; }

        public void Release(float x, float y, float width, float height)
        {
            Move(x, y);
            if (!dragging) hintUntil = Seconds + 6;
            else
            {
                float nearest = Math.Min(Math.Min(x, width - x), Math.Min(y, height - y));
                edge = nearest > Half ? Edge.Falling : nearest == y ? Edge.Top : nearest == height - y ? Edge.Floor
                    : nearest == x ? Edge.Left : Edge.Right;
                centre = edge == Edge.Falling ? dragCentre : new(x, y);
                peeking = false;
                peek = peekFrom = 0;
                speedY = 0;
                restUntil = Seconds + .45;
            }
            Cancel();
        }

        private void DrawFoot(ICanvas c, int side)
        {
            // Cancel the body's travel while this foot is planted. The other half-cycle advances it one stride.
            float phase = (walkPhase + (side > 0 ? .5f : 0)) % 1;
            float swing = Math.Max(0, phase - .5f) * MathF.Tau;
            float offset = Stride * (.25f - phase + .5f * (1 - MathF.Cos(swing)));
            float lift = MathF.Sin(swing);
            float x = centre.X + direction * (side * Size * 34 / 256 + offset);
            float y = centre.Y + Size * 104 / 256 - 7 * lift * lift;
            const float tile = Size / 4;
            c.SpriteImage(sprite, new(x - tile / 2, y - tile / 2, tile, tile), 0xFFFFFF, new(0, 768, 64, 64),
                1, direction * (side * 12 - 24 * lift), false);
        }

        private void UpdatePeek(double now, bool hovered)
        {
            if (hovered != peeking)
            {
                peeking = hovered;
                peekFrom = peek;
                peekStarted = now;
            }
            float t = Math.Clamp((float)((now - peekStarted) / (peeking ? .29 : .21)), 0, 1);
            float u = 1 - t;
            // Overshoot only on the way out. Reversals start at the current position.
            peek = peeking ? 1 - (1 - peekFrom) * u * u * (1 - 2.7f * t) : peekFrom * u * u * (1 + 2 * t);
        }

        public void Draw(ICanvas c, float width, float height, Core.EditorThemeId regularTheme, bool hovered)
        {
            double now = Seconds;
            float dt = Pressed ? 0 : (float)Math.Clamp(now - lastDraw, 0, .1);
            lastDraw = now;
            float floor = height - Half + 2;
            float inset = Half * .23f + 2 * MathF.Sin((float)now * 2);
            bool talking = now < hintUntil;
            bool blink = now % 3.8 > 3.64;
            bool walking = edge == Edge.Floor && !Pressed && !talking && now >= restUntil;
            float rotation = 0;
            int frame = talking ? 18 : blink ? 17 : 16;
            float margin = Math.Min(Half, width / 2);
            centre.X = Math.Clamp(centre.X, margin, width - margin);
            centre.Y = Math.Clamp(centre.Y, Math.Min(Half, floor), floor);
            switch (edge)
            {
                case Edge.Left:
                case Edge.Right:
                    if (!Pressed) UpdatePeek(now, hovered);
                    inset += (Half * .47f - inset) * peek;
                    centre.X = edge == Edge.Left ? inset : width - inset;
                    rotation = (edge == Edge.Left ? 1 : -1) * (90 - 7 * peek);
                    break;
                case Edge.Top:
                    centre.Y = inset;
                    rotation = 180;
                    break;
                case Edge.Falling:
                    centre.Y += speedY * dt + 980 * dt * dt;
                    speedY += 1960 * dt;
                    frame = 20;
                    if (centre.Y >= floor)
                    {
                        centre.Y = floor;
                        speedY *= -.2f;
                        if (speedY > -130) { edge = Edge.Floor; restUntil = now + .42; }
                    }
                    break;
                case Edge.Floor:
                    centre.Y = floor;
                    frame = talking ? 21 : blink ? 23 : 22;
                    if (walking)
                    {
                        float step = Math.Min(56 * dt, direction > 0 ? width - margin - centre.X : centre.X - margin);
                        walkPhase = (walkPhase + step / Stride) % 1;
                        centre.X += direction * step;
                        frame = (direction > 0 ? 0 : 8) + (int)(walkPhase * 8 + .5f) % 8;
                        DrawFoot(c, -1);
                        DrawFoot(c, 1);
                        if (centre.X <= margin || centre.X >= width - margin)
                        {
                            direction = centre.X <= margin ? 1 : -1;
                            walkPhase = 0;
                            restUntil = now + .9;
                        }
                    }
                    break;
            }
            var p = centre;
            if (dragging)
            {
                p = dragCentre;
                frame = 19;
                rotation = 7 * MathF.Sin((float)now * 6);
            }
            else if (talking) rotation += 5 * MathF.Sin((float)(hintUntil - now) * 8);
            // Two rows of eight walking poses, followed by peeking, airborne and resting poses.
            var source = new Rect(frame % 8 * 256, frame / 8 * 256, 256, 256);
            c.SpriteImage(sprite, new(p.X - Half, p.Y - Half, Size, Size), 0xFFFFFF, source, 1, rotation, false);
            if (talking) DrawHint(c, width, height, regularTheme);
            else hintBounds = default;
        }

        private void DrawHint(ICanvas c, float width, float height, Core.EditorThemeId regularTheme)
        {
            string greeting = L.Get(lunar ? "library.papayaNewYearHint" : "library.papayaHint", L.Get(EditorThemeKey(regularTheme)));
            string path = string.Join("  ›  ", L.Get("library.settings"), L.Get("settings.appearance"), L.Get("settings.editorTheme"));
            float w = Math.Max(c.MeasureText(greeting, 14), c.MeasureText(path, 14, true)) + 32;
            bool above = centre.Y > height / 2;
            float x = Math.Clamp(centre.X - w / 2, 10, Math.Max(10, width - w - 10));
            float y = above ? centre.Y - Half - 74 : centre.Y + Half + 10;
            const uint cream = 0xFFF6E5;
            float tail = Math.Clamp(centre.X, x + 17, x + w - 17);
            c.Fill(new(x, y + 3, w, 64), 0x071D1C, 12, .4f);
            hintBounds = new(x, y, w, 64);
            c.Fill(hintBounds, cream, 12);
            for (int i = 0; i < 9; i++)
                c.Line(tail - 9 + i, above ? y + 64 + i : y - i, tail + 9 - i, above ? y + 64 + i : y - i, cream, 1.5f);
            c.Text(greeting, x + 16, y + 10, 14, 0x163832, w - 28);
            c.Text(path, x + 16, y + 34, 14, 0xAF283A, w - 28, true);
        }
    }
}
