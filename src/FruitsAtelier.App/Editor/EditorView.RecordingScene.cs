using FruitsAtelier.App.Media;
using FruitsAtelier.App.Rendering;
using FruitsAtelier.App.Skinning;
using FruitsAtelier.Core;

namespace FruitsAtelier.App.Editor;

public sealed partial class EditorView
{
    private Task<RecordingScene> PrepareRecordingScene(CancellationToken token)
    {
        var document = Document.DeepClone();
        var objects = playableObjects.ToArray();
        var ends = PreviewComboEnds(objects);
        var colours = objects.ToDictionary(o => (o.SourceId, o.EventIndex), ObjectColour);
        var fixedLightingColour = FixedHitLightingColour;
        var indices = skinIndices;
        var selectedSkin = skin;
        var folders = HitsoundSkinFolders;
        string? directory = StoryboardMediaDirectory(document);
        var scene = LibrarySettings.EnableVideoStoryboard ? storyboardScene : null;
        string? background = beatmapBackground;
        return Task.Run(() =>
        {
            if (scene is null && directory is not null)
                scene = ReadStoryboard(document.OriginalSections.Where(s => s.Name is "Events" or "General" or "Variables")
                    .Select(s => (s.Name, s.Lines.ToArray())), directory, false, token);
            var resolver = new HitsoundResolver(document, objects, folders);
            CatchStoryboardPlayback? playback = null;
            var breaks = OsuTimeline.Breaks(document);
            if (scene is { RequiresGameplay: true } || breaks.Count > 0)
            {
                double hp = double.TryParse(SongSetup.Get(document, "Difficulty", "HPDrainRate", "5"),
                    System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double parsed) ? parsed : 5;
                playback = new(new CatchStoryboardHealth(objects, breaks, hp, token),
                    scene?.TriggerNames ?? [], objects, resolver, Math.Min(0, objects.FirstOrDefault()?.TimeMs ?? 0));
                foreach (var item in objects) playback.Judge(item, true);
            }
            List<RecordingSound> sounds = [];
            double? lastBananaTime = null;
            foreach (var item in objects.Concat(SpinnerHitsounds.Events(document)))
            {
                token.ThrowIfCancellationRequested();
                if (!ShouldPlayCatchHitsound(item, ref lastBananaTime)) continue;
                foreach (var sound in resolver.Resolve(item)) sounds.Add(new(item.TimeMs, sound, false));
            }
            List<StoryboardTrigger> triggers = [];
            long version = -1;
            playback?.CopyTriggers(triggers, ref version);
            foreach (var sample in scene?.Samples ?? [])
            {
                bool pass = playback?.CopyAt(sample.TimeMs, triggers, ref version) ?? true;
                if (sample.Layer == StoryboardLayer.Fail && pass || sample.Layer == StoryboardLayer.Pass && !pass) continue;
                string relative = Path.GetRelativePath(directory!, sample.Path).Replace('\\', '/');
                document.StoryboardAudio.TryGetValue(relative, out var audio);
                sounds.Add(new(sample.TimeMs, new(CatchObjectKind.Fruit, sample.Path, sample.Volume / 100f, "storyboard", Data: audio?.Data), true));
            }
            var auto = new CatchAutoPreview(objects, document.CircleSize);
            return new RecordingScene(objects, auto, new(objects, auto, document.CircleSize, ends), colours, fixedLightingColour, indices,
                selectedSkin, document.CircleSize, document.ApproachRate, background ?? scene?.BackgroundPath, scene, playback, breaks,
                sounds.OrderBy(s => s.TimeMs).ToArray(), document.AudioPath);
        }, token);
    }

    // Preview and export share immutable map data. Each renderer owns its own seek and media buffers.
    private sealed class RecordingScene(ConvertedCatchObject[] objects, CatchAutoPreview auto, CatchPlatePreview plate,
        Dictionary<(Guid, int), uint> colours, uint? fixedLightingColour, Dictionary<Guid, int> indices, CatchSkin? skin, double cs, double ar,
        string? background, StoryboardScene? storyboard, CatchStoryboardPlayback? playback, IReadOnlyList<BreakPeriod> breaks, RecordingSound[] sounds, string? song)
    {
        private readonly (double Time, float From, float To)[] dimChanges = BuildDimChanges(objects, breaks);
        private readonly CatchLightingEvent[] lighting = BuildLighting(objects, auto);
        private readonly ConvertedCatchObject[] combo = objects.Where(o => o.Kind is CatchObjectKind.Fruit or CatchObjectKind.Droplet).ToArray();
        private readonly HashSet<(Guid, int)> hyper = HyperDashCalculator.GetHyperDashStarts(objects, cs);
        internal RecordingSound[] Sounds => sounds;
        internal string? Song => song;
        internal bool IsSource(string path)
        {
            bool Matches(string? file) => !string.IsNullOrEmpty(file) &&
                string.Equals(path, Path.GetFullPath(file), StringComparison.OrdinalIgnoreCase);
            return Matches(song) || storyboard?.Videos.Any(v => Matches(v.Path)) == true;
        }
        internal double MediaEnd => storyboard?.EndTimeMs ?? 0;
        private uint Colour(ConvertedCatchObject item) => colours[(item.SourceId, item.EventIndex)];

        // The fade must give the same result after a seek, a trim or a second pass.
        private static (double Time, float From, float To)[] BuildDimChanges(ConvertedCatchObject[] objects, IReadOnlyList<BreakPeriod> breaks)
        {
            if (objects.Length == 0) return [];
            List<(double Time, float From, float To)> changes = [];
            double start = objects[0].TimeMs - 2000, end = objects[^1].TimeMs;
            if (start > 0) { Change(0, 1); Change(start, 0); }
            foreach (var period in breaks)
            {
                if (period.EndMs - period.StartMs < 650 || period.StartMs >= end || period.EndMs - 325 <= start) continue;
                Change(Math.Max(start, period.StartMs), 1);
                Change(Math.Min(end, period.EndMs - 325), 0);
            }
            Change(end, 1);
            return changes.ToArray();

            void Change(double time, float to)
            {
                float from = 0;
                if (changes.Count > 0)
                {
                    var previous = changes[^1];
                    from = FadeDim(previous.From, previous.To, time - previous.Time);
                }
                changes.Add((time, from, to));
            }
        }

        private float BackgroundDim(RecordingOptions settings, double time)
        {
            float dim = settings.Dim / 100f;
            if (!settings.Gameplay || dim == 0) return dim;
            int low = 0, high = dimChanges.Length;
            while (low < high)
            {
                int mid = (low + high) / 2;
                if (dimChanges[mid].Time <= time) low = mid + 1; else high = mid;
            }
            if (low == 0) return dim;
            var change = dimChanges[low - 1];
            return dim - Math.Min(.3f, dim) * FadeDim(change.From, change.To, time - change.Time);
        }

        internal sealed class Renderer(RecordingScene scene)
        {
            internal readonly List<StoryboardSpriteState> Sprites = [];
            internal readonly List<StoryboardTrigger> Triggers = [];
            internal readonly List<string> Images = [];
            internal readonly HashSet<string> Seen = new(StringComparer.OrdinalIgnoreCase);
            internal long Version = -1;

            internal bool Draw(ICanvas c, Rect bounds, RecordingOptions settings, double time, bool exporting)
                => scene.Draw(c, bounds, settings, time, exporting, this);
        }

        private bool Draw(ICanvas c, Rect bounds, RecordingOptions settings, double time, bool exporting, Renderer renderer)
        {
            var sprites = renderer.Sprites;
            var triggers = renderer.Triggers;
            var images = renderer.Images;
            var seen = renderer.Seen;
            ref long version = ref renderer.Version;
            bool sb = settings.Storyboard && storyboard is not null;
            var video = settings.Video ? storyboard?.Videos.FirstOrDefault() ?? default : default;
            bool showVideo = video.Path is not null && time >= video.OffsetMs;
            images.Clear(); seen.Clear();
            if (sb)
            {
                bool passing = playback?.CopyAt(time, triggers, ref version) ?? true;
                storyboard!.Evaluate(time, sprites, passing, triggers);
                foreach (var sprite in sprites) if (seen.Add(sprite.Path)) images.Add(sprite.Path);
            }
            c.PrepareStoryboardImages(images);
            bool ready = c.StoryboardImagesReady(images);
            if (ready) c.RetainStoryboardImages(images);
            if (showVideo) ready &= c.PrepareVideoImage(video.Path!, time - video.OffsetMs, true, 1);
            if (exporting && c.MediaError is { } error) throw new InvalidDataException(error);
            if (exporting && !ready) return false;
            c.Clip(bounds);
            try
            {
                c.Fill(bounds, 0);
                if (settings.Background && background is not null && (!sb || !storyboard!.ReplacesBackground))
                    c.BackgroundImage(background, bounds);
                if (showVideo) c.VideoImage(video.Path!, bounds, time - video.OffsetMs, true, 1);
                if (sb) DrawStoryboardLayer(c, bounds, storyboard!, sprites, false);
                float dim = BackgroundDim(settings, time);
                c.DimBackground(bounds, 0, dim);
                if (sb && storyboard is { Widescreen: false, SpriteCount: > 0 }) DrawLetterbox(c, bounds);
                if (settings.Gameplay) DrawPlayfield(c, bounds, time, settings);
                if (sb) DrawStoryboardLayer(c, bounds, storyboard!, sprites, true, 1 - dim);
                if (settings.Gameplay && settings.BreakIndicators)
                {
                    double until = (objects.FirstOrDefault()?.TimeMs ?? 0) - time;
                    foreach (var period in breaks)
                    {
                        if (period.StartMs > time) break;
                        if (period.EndMs < time) continue;
                        until = period.EndMs - time;
                        double age = time - period.StartMs;
                        if (period.EndMs - period.StartMs >= 2880 && age < 1400)
                        {
                            bool pass = playback?.CopyAt(period.StartMs, triggers, ref version) ?? true;
                            if (skin?.MenuTexture(pass ? "section-pass" : "section-fail", age) is { } texture)
                            {
                                float scale = bounds.Height / 768 / texture.Density;
                                float w = texture.PixelWidth * scale, h = texture.PixelHeight * scale;
                                c.Image(texture.FilePath, new(bounds.X + (bounds.Width - w) / 2, bounds.Y + (bounds.Height - h) / 2, w, h),
                                    opacity: (float)Math.Clamp(Math.Min(age, 1400 - age) / 200, 0, 1));
                            }
                        }
                        break;
                    }
                    DrawWarningArrows(c, skin, bounds, until);
                }
            }
            finally { c.Unclip(); }
            return ready;
        }

        private void DrawPlayfield(ICanvas c, Rect bounds, double time, RecordingOptions settings)
        {
            float h = Math.Min(bounds.Height, bounds.Width * .75f);
            float field = h * 4 / 3 * .8f, left = bounds.X + (bounds.Width - field) / 2;
            float line = bounds.Y + (bounds.Height - h) / 2 + h * .15f + (float)CatchScrollTiming.CatchY * field / 512;
            float unit = field / 512;
            double speed = CatchScrollTiming.PixelsPerMs(ar, field);
            double end = time + (line - bounds.Y + CatchSize.FruitDiameter(cs) * unit) / speed;
            for (int i = FirstAfter(objects, time); i < objects.Length && objects[i].TimeMs <= end; i++)
            {
                var item = objects[i];
                Fruit(item, item.X, line - (float)((item.TimeMs - time) * speed), 1, false);
            }
            var frame = auto.At(time);
            float x = left + (float)frame.X * unit;
            if (settings.Trail)
            {
                for (double at = Math.Max(0, Math.Ceiling((time - 800) / 16) * 16); at <= time; at += 16)
                {
                    var past = auto.At(at);
                    bool dash = auto.HyperDashingAt(at);
                    if (past.Dashing || dash)
                        DrawTrail(c, skin, new(at, past.X, auto.FacingLeftAt(at), dash, false), left, field, line, time, cs);
                }
                foreach (double at in auto.HyperStarts(time - 1200, time))
                    DrawTrail(c, skin, new(at, auto.At(at).X, auto.FacingLeftAt(at), true, true), left, field, line, time, cs);
            }
            if (settings.Stack)
                foreach (var sprite in plate.At(time, frame.X))
                    Fruit(sprite.Object, sprite.X, line + (float)sprite.Y * unit, sprite.Opacity, true);
            if (settings.Catcher)
            {
                bool facing = auto.FacingLeftAt(time);
                DrawBody(c, skin, x, line, field, 0xFFFFFF, 1, false, facing, cs);
                float tint = (float)auto.HyperTintAt(time);
                if (tint > .001f) DrawBody(c, skin, x, line, field, skin?.HyperDashColour ?? 0xFF0000, tint, false, facing, cs);
            }
            if (settings.Lighting) DrawLighting(c, lighting, time, x, field, line, cs, Colour, fixedLightingColour);
            int count = FirstAfter(combo, time);
            if (settings.Combo && count > 0)
            {
                var last = combo[count - 1];
                float age = (float)(time - last.TimeMs);
                DrawCombo(c, skin, x, line - 175 * unit, unit, count, count - 1, Colour(last), age,
                    1 - Math.Clamp((age - 1000) / 300, 0, 1), 0, animateText: false);
            }
            void Fruit(ConvertedCatchObject item, double position, float y, float opacity, bool caught)
                => DrawFruit(c, skin, item, left + (float)position * unit, y, caught ? field * .5f : field, opacity,
                    cs, CatchObjectVisual.At(item, time, ar, caught), Colour(item), indices.GetValueOrDefault(item.SourceId),
                    hyper.Contains((item.SourceId, item.EventIndex)));
        }
    }
}
