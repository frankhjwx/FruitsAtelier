# Catch Rendering and Conversion

Both views use actual conversion results, AR fall scaling, CS sizes, and skin rendering, with multiple timing points, standalone fruits, imported L/B/P/C sliders, mixed linear/Bezier tracks with repeats, and banana showers. The canvas uses the map's original settings. Catch Preview is a collapsed-by-default, resizable right sidebar with the shared Testplay mod combination described below. The real audio transport drives current time; without audio, explicitly indicated manual positioning remains available.

Easy multiplies AR and CS by 0.5. Hard Rock multiplies AR by 1.4 and CS by 1.3, capped at 10. Hard Rock's preview replays complete-parent RNG ordering, including standalone-fruit offsets, slider droplet draws and banana draws, against the exported osu read-back geometry. Each mode recalculates hyperdash indicators with its effective CS. Preview results are cached by conversion result and mode, and only the current time window is drawn. These controls do not edit, save or export modified beatmap settings.

## AR and center positions

- The playfield is 512 units wide; fall starts at Y=−100 and ends at the catch line Y=340, a distance of 440 (geometric playfield height is 384).
- For AR ≤ 5, preempt is `1200 + 120 × (5 − AR)` ms; for AR > 5, it is `1200 − 150 × (AR − 5)` ms.
- AR is first converted to float, and the piecewise result is truncated to integer milliseconds. AR 0 / 5 / 8 / 10 gives 1800 / 1200 / 750 / 450 ms.
- For effective displayed width W, `DIP/ms = (440 / preemptMs) × (W / 512)`.
- With remaining time Δt, `screenY = catchLineY − Δt × DIP/ms`. The preview queries through its upper edge plus sprite overscan, drawing partially entering sprites before their centres enter the viewport.

The preview offers 4:3, 16:9 and Fit modes. Mode and Resolution controls remain at the top; standard viewports are centred horizontally and vertically in the remaining sidebar area. The preview area represents the full game view, including the catcher. Standard modes have no frame. Fit retains its outer boundary and an internal, bottom-aligned 4:3 reference frame covering the complete legacy game view, including the catcher area. No catch-line guide is drawn. Standard modes fit the full game viewport into the panel: the field width is `viewportHeight × 1024/768 × 0.8`, its top is at 15% of viewport height, and the catch line is another 340 map units below that top. Fit fills the available panel and uses 80% of its inset reference-frame width for the playfield, with the same legacy catch-line placement inside that frame. Increasing panel height therefore exposes more future notes while retaining object proportions and AR-based fall speed.

The automatic catcher follows converted objects using cached replay frames and binary-search interpolation, including when seeking backwards. Its movement follows the pinned [CatchAutoGenerator.cs](https://github.com/ppy/osu/blob/48c4800e3ae4ee752452cdff83bd3787ccf3105f/osu.Game.Rulesets.Catch/Replays/CatchAutoGenerator.cs) rules. Legacy skin artwork aligns its top-origin offset of 16 logical pixels to the Y=340 catch line, with artwork scale `0.35 × 2 × CatchScale × fieldWidth/512`. The idle pose uses the first animation frame or static idle image, without the fruit texture crop. Missing artwork uses a geometric catcher. See [LegacyCatcher.cs](https://github.com/ppy/osu/blob/48c4800e3ae4ee752452cdff83bd3787ccf3105f/osu.Game.Rulesets.Catch/Skinning/Legacy/LegacyCatcher.cs).

The main canvas uses the same timing formula with its zoomed playfield width. The Zoom slider and Alt+scroll scale that width, object sizes, and time spacing together, from 256 DIP to the available width with edge padding. Reset view restores full width. These view changes preserve map coordinates and beatmap AR/CS.

The main play line is `plotBottom − plotHeight × playbackLineFromBottom`. The session value defaults to 0.25 and is clamped to 0.05–0.95 by the paused handle drag described in [Editing Controls](EDITOR_UI.md#workspace). Playback, seek, view reset, and resize retain that placement. Empty space is allowed before/after beatmap boundaries; paused navigation permits manual panning. Bottom navigation moves continuously.

Pinned sources: [CatchPlayfieldAdjustmentContainer.cs](https://github.com/ppy/osu/blob/48c4800e3ae4ee752452cdff83bd3787ccf3105f/osu.Game.Rulesets.Catch/UI/CatchPlayfieldAdjustmentContainer.cs), [CatchHitObject.cs](https://github.com/ppy/osu/blob/48c4800e3ae4ee752452cdff83bd3787ccf3105f/osu.Game.Rulesets.Catch/Objects/CatchHitObject.cs), and [IBeatmapDifficultyInfo.cs](https://github.com/ppy/osu/blob/48c4800e3ae4ee752452cdff83bd3787ccf3105f/osu.Game/Beatmaps/IBeatmapDifficultyInfo.cs).

This project truncates preempt to integer milliseconds; the reference version's scrolling time range retains fractions, creating a rounding difference for fractional AR.

Catcher dash trails sample map time every 16 ms and fade from 0.4 opacity over 800 ms with OutQuint easing. Hyperdash starts at the departure fruit, colours the body over a 180 ms transition, and adds a 1200 ms afterimage that rises 10 field units and grows from 0.95 to 1.2 scale. Skin sprites use additive blending for trails and afterimages; geometric fallback ghosts use alpha blending. `HyperDashFruit` colours marked departure notes, `HyperDash` colours the catcher, and `HyperDashAfterImage` colours its afterimage. Effects reconstruct from cached movement and hyperdash intervals when seeking, rather than accumulating render-frame history. These rules reference `Catcher.cs`, `CatcherArea.cs`, `CatcherTrail.cs` and `CatcherTrailDisplay.cs` at the pinned ppy/osu revision above.

Caught Fruits and Bananas remain on the plate at half size with deterministic collision-separated offsets; Droplets eject immediately and TinyDroplets do not stack. At the last converted event of the parent before a New Combo (and at the final parent), the stack explodes: 250 ms upward, 500 ms downward, horizontal spreading and a 750 ms fade. Plate batches and transient droplets are cached and queried by time so seeks restore them without replaying all prior frames. Stack offset randomness is deterministic for preview rather than sharing the runtime random generator. Source rules: Catcher.cs, CaughtObject.cs, CaughtDroplet.cs and CatchBeatmapProcessor.cs at the pinned revision.

## Experimental lazer canvas

The experimental lazer editing preference adds an automatic catcher to the main
canvas at a fixed judgement line at `plotTop + 0.9 × plotHeight`.
The catcher extends below that line and is clipped at the canvas bottom.
White corner brackets project the normal 4:3 gameplay screen above its catcher
into the editor. Their bottom is the catch line and width is `fieldWidth / 0.8`.
The top uses the same visible time as Catch Preview's Fit reference:
`(0.15 × gameScreenHeight + 340 × fieldWidth / 512) / gameplayPixelsPerMs`.
Multiplying that time by the editor's pixels per millisecond gives the bracket
height. Independent Y zoom therefore preserves the
gameplay visibility cutoff; the catcher body is below the brackets.
It uses the cached playable object sequence;
successfully caught objects are omitted at and after their timestamp. Missed
overlap objects continue falling below the line and fade over 250 ms. This canvas does not
draw a caught-object stack. Preview and testplay continue to render their existing
plate trajectories. The saved Mapping playback-line ratio remains independent
of the lazer line and is restored when returning to Mapping.

The lazer field scale is `min(0.8 × plotWidth / 512, 0.9 × plotHeight / 384)`
multiplied by the session horizontal zoom. Zoom starts locked at 100%, with a
25%–100% range. Unlocking shows separate X and Y sliders, each reaching 200%.
Locking again aligns Y to X and caps both at 100%. Alt+wheel scales both axes by
1.16 per notch, including while unlocked. Changes use 200 ms OutQuint easing
around the fixed catch line, preserving current time and saved Mapping preferences.
Middle-button dragging pans horizontally without seeking;
pan is bounded by the game-screen width and recentres as zoom is reduced.
Its time scale is `384 × baseScale × verticalZoom / preemptMs / scrollMultiplier`, using the
untruncated AR preempt. In both editing modes, `-` increases the session scroll
multiplier by one (up to 10), compressing time spacing, and `=` decreases it
(down to 1), expanding time spacing. This uses 200 ms OutQuint easing, preserving
the playhead and horizontal scale. Numeric fields retain ordinary text input;
Ctrl+- and Ctrl+= retain their slider-reverse actions. F3 opens Timing and F4
opens Song Setup.

Hit lighting has one global **Follow mode / On / Off** preference in
**Settings → Appearance**. Follow mode is enabled for lazer editing and disabled for Mapping.
Preview and canvas use seekable autoplay catches; testplay uses successful live
judgements. Repainting does not create additional catches, and missed objects do
not produce catch lighting.

Lighting uses the classic two-texture `LegacyHitExplosion` animation: a 300 ms
tall flash with a 160 ms OutQuad expansion and a 700 ms wide flash with a 500 ms
OutQuad expansion. Droplets omit the tall component. Combo scaling is clamped
between 0.35 and 1.125, and both components use additive tinting. Both use
the caught object's colour unless **Fixed beam colour** overrides it at draw
time. The [osu! skin.ini reference](https://osu.ppy.sh/wiki/en/Skinning/skin.ini#%5Bcatchthebeat%5D)
defines separate hyperdash colours but no independent beam tint. The existing
legacy sprite renderer also supplies this effect for the geometric catcher
fallback; Argon and default-skin glow variants are not implemented.

With Distance Snap enabled and Speed presets selected, either canvas displays perfect-walk and
perfect-dash movement guides from the last prior eligible object, using 0.5 and
1 playfield units per millisecond respectively. These are movement distances in
the time–X plane, independent of conversion and beat snapping division. A vertical
stand guide shares the reference. The reference is the most
recent preceding parent whose full duration has ended, excluding the current
draft and selected parents; slider references use their last non-tiny,
non-banana converted object. Guides appear during Fruit/FSlider placement or
with a selection, and are clipped to the playfield. Turning Distance Snap off
hides them.

Distance Snap chooses the nearest guide X at the candidate's snapped time within
50 screen units, including the stand guide. Selection dragging excludes its own
parents. Guides stop at the top or either horizontal playfield boundary; the
stand guide extends at most 1024 ms. Global custom speeds supplement the fixed
0.5 and 1.0 presets, up to 3.0 logical pixels per millisecond. Strokes use the
configured movement colours at half opacity and scale with the field. Each
candidate position is evaluated against the preceding playable fruit or droplet,
including its incoming direction and excess allowance and the map's CS. A speed
above 1.0 is not necessarily a hyperdash. Short screen-space gradients blend
category transitions along each guide.

Speed placement keeps beat snapping and uses these movement guides in
place of DS mode's horizontal grid and object-alignment candidates. Whole-object
dragging retains its guide reference at gesture start. Slider-event and stream
endpoint horizontal movement also uses these guides, while the existing
FSlider geometry and control-point solver remains in use. Invisible caught
objects do not intercept canvas hits.

Paused short navigation seeks interpolate for 300 ms with OutQuint easing.
Playback and jumps beyond 5000 ms seek immediately. Repeated navigation targets
the already requested destination while drawing catches up; rendering does not
submit additional audio seeks. Zoom changes use a separate 200 ms
OutQuint transition. This presentation state is reset at document and mode
boundaries, keeping the saved Mapping view preferences independent.

Upper object-timeline zoom uses a separate normalized scale, initially
`1 / 6000 ms`. Its range is `1 / min(songLength, 10000 ms)` through
`1 / min(songLength, 500 ms)`; songs shorter than the limits cap the visible
range. Each Alt+wheel notch moves the target by 0.02 of that scale range and
interpolates for 200 ms with OutQuint easing. Resizing derives pixels per
millisecond from the current timeline width. Mapping's persisted
`ObjectTimelineScale` is independent of this session zoom.

The upstream editor clock and Catch editor presentation references are pinned to
[ppy/osu revision 7318ef41b01bdc618d1bc1ec86de617223705077](https://github.com/ppy/osu/tree/7318ef41b01bdc618d1bc1ec86de617223705077).
The adaptation keeps the application's native hosts and audio backends; see
[third-party notices](../THIRD_PARTY_NOTICES.md#experimental-lazer-editing-references).

## CS and skin sizing

CatchScale follows legacy CircleSize, retaining float arithmetic boundaries:

```text
cs = (float)CircleSize
scale = (float)(1.0f − 0.7f × ((cs − 5) / 5)) / 2
nominal fruit diameter = 128 × scale
full catcher width = 106.75 × (2 × scale)
effective catch width = full catcher width × 0.8
```

Multiply these dimensions by view width / 512. At CS=5, nominal fruit diameter is 64 units. Basic-shape fallback Droplet / TinyDroplet radii are `32 × scale` / `16 × scale`; the ordinary Droplet diameter is half the Fruit diameter, and the TinyDroplet diameter is half the Droplet diameter. These differ from legacy PNG visible-size rules. Fallback Fruits, Droplets, and TinyDroplets blend their combo colour 40% with white 60%, keeping dark beatmap colours visible at a lighter value. Bananas retain their gold colour.

PNGs use original logical dimensions; `@2x` logical dimensions are half their pixel dimensions. Each axis is center-cropped to at most 160 logical pixels rather than scaling the whole oversized image down. Target size is `cropped logical size × nominal fruit diameter / 128 × view width / 512`, additionally multiplied by 0.8 for drops, 0.4 for tiny droplets, and 0.6 for bananas. Transparent margins count toward size; overlays do not inherit base-image tint.

Bananas use the static arrival scale 0.6 in both views, scaling base and overlay together. The fallback radius is `FruitRadius(CS) × 0.6`. Random scale/rotation animations are not implemented; this visual simplification does not change banana RNG consumption order.

Selection hit testing uses the union of actual base/overlay destination rectangles with a minimum click tolerance. It excludes the enlarged hyperdash layer and does not test pixel alpha. Missing textures fall back to the corresponding geometric sizes. The first click on a slider Fruit, Droplet, or TinyDroplet selects its parent by SourceId. A second click selects an individual Droplet or TinyDroplet only after its parent is an FSlider; Legacy Slider children remain parent selections. Selection does not change conversion output.

Fruit variants cycle pear / grapes / apple / orange by index in the complete parent-object order. Nested slider fruits inherit the parent index. The repository does not bundle a skin; users can configure a default skin `.osk` file in Library Settings and import custom archives through the skin selector. Each image resolves from the selected custom skin, then the configured default skin, then the existing geometric renderer. Base and overlay images resolve independently; unreadable images also try the default. See [Architecture](ARCHITECTURE.md) for ZIP limits and [Third-party notices](../THIRD_PARTY_NOTICES.md) for asset licensing.

Sizing sources: [LegacyRulesetExtensions.cs](https://github.com/ppy/osu/blob/48c4800e3ae4ee752452cdff83bd3787ccf3105f/osu.Game/Rulesets/Objects/Legacy/LegacyRulesetExtensions.cs), [Catcher.cs](https://github.com/ppy/osu/blob/48c4800e3ae4ee752452cdff83bd3787ccf3105f/osu.Game.Rulesets.Catch/UI/Catcher.cs). Skin sources and mappings are in [Skinning/REFERENCE.md](../src/FruitsAtelier.App/Skinning/REFERENCE.md).

## Actual streams, tiny droplets, and hyperdash

Time–X tracks evaluate each anchor's OutgoingKind (null inherits track Kind), supporting mixed linear and Bezier segments. A first-span path satisfies velocity constraints; SpanCount then generates head / tick / repeat / legacy-last-tick / tail and tiny events. Later traversals reuse first-span nodes. Objects follow arc length with fixed Legacy RNG applied. Splitting preserves segment shape and does not automatically create a tick. SliderTickRate is independent of editing beat subdivisions.

Legacy Sliders use original L/B/P/C geometry, declared length, and repeats. Reversed spans preserve corresponding tick positions and generate repeat fruits. **Convert to FSlider** from properties or the context menu replaces each selected Legacy Slider in one transaction with a fitted time–X track for its first span, preserving parent ID, source order, SpanCount, and original samples. Conversion compares object types/times and verifies TinyDroplet alignment; failure preserves the Legacy Slider. See [Project Model](PROJECT_MODEL.md) for current fitting rules and tolerances.

Parent start times and source order across the whole map determine RNG consumption. Even for overlapping times, one stream's complete nested sequence is processed before the next parent. Ordinary Droplets lie on the path and consume rotation randomness only; TinyDroplets receive lateral RNG offsets. Legacy Sliders retain offsets, while FSliders reverse-adjust exported geometry to match the target time–X track. New FSliders require alignment. Imported conversion may save a non-compensated approximate track when boundaries, shared repeats, or SV prevent strict alignment; automatic SV is capped at stable's 10. Failed tracks leave an incomplete result instead of displaying fabricated streams.

Hyperdash uses stably time-sorted Fruits / Droplets, excluding TinyDroplets and Bananas. It truncates each time to an integer and uses the `1000f / 60f / 4` time allowance, full catcher half-width, previous direction, and remaining movement. A negative allowance marks the current departure object. Sources: [CatchBeatmapProcessor.cs](https://github.com/ppy/osu/blob/48c4800e3ae4ee752452cdff83bd3787ccf3105f/osu.Game.Rulesets.Catch/Beatmaps/CatchBeatmapProcessor.cs) and [CatchBeatmap.cs](https://github.com/ppy/osu/blob/48c4800e3ae4ee752452cdff83bd3787ccf3105f/osu.Game.Rulesets.Catch/Beatmaps/CatchBeatmap.cs).

The Catch canvas, preview and testplay advance one colour per circle or slider
in beatmap order, independently of New Combo (NC) flags and skip offsets. Each
Stream or Stack circle counts separately. All fruits and droplets of a slider
share its colour. Beatmap `[Colours]` takes precedence over the skin palette.
Overlays stay white. Bananas use the three deterministic yellow tints from
`Banana.cs`. Without a palette or skin, ordinary geometric objects stay white.

The upper object timeline and Hitsounding Notes use NC groups, including skip
offsets for beatmap colours. Both use `hitcircle`/`hitcircleoverlay` for all
endpoint markers. Gameplay `SliderTrackOverride` and slider start/end textures
do not replace these timeline markers.

Colour lookup references at osu!lazer revision
[`325c8f5c68413ca3085e4faa7dbf28c237c19ae7`](https://github.com/ppy/osu/tree/325c8f5c68413ca3085e4faa7dbf28c237c19ae7):
`PalpableCatchHitObject.GetComboColour` selects `IndexInBeatmap + 1` and
`CatchBeatmapProcessor.PostProcess` shares the index with nested objects.
Fruits Atelier applies this index to both Catch palettes. The timeline and
Hitsounding use `LegacyBeatmapSkin.GetComboColour`'s `ComboIndexWithOffsets`
rule for beatmap colours.

Hyperdash draws only the base texture as a 1.2× additive underlay at 70% opacity,
tinted with `HyperDashFruit` (falling back to `HyperDash` / red), followed by the
normal base and white overlay. Caught and missed objects retain the hyperdash glow.
Windows, macOS and Linux apply the same source crop, rotation and layer order.

Only right-side preview and F5 testplay apply `CatchObjectVisual` animation.
Fruits have a deterministic angle within ±20 degrees. Droplets rotate 720 degrees
over preempt + 2000 ms. Bananas interpolate between two angles within ±180 degrees
and shrink from `0.6 + 1.6 * RandomSingle(3)` to the 0.6 arrival scale over preempt.
Caught objects retain their arrival transform; missed bananas continue interpolating.
The seed is the truncated object time and uses the pinned osu! `StatelessRNG`.
The main editing canvas keeps zero rotation and banana arrival size.

## Testplay

The editor's testplay session consumes the same converted preview stream, including
preview difficulty and Hard Rock positions. Movement uses 0.5 playfield units per
map millisecond while walking and 1.0 while dashing, bounded to X=0..512. Opposing
direction keys cancel. Catch judgement uses the CS-dependent catch width at each
object's timestamp; updates split movement at those timestamps to avoid skipping
judgements on slow frames. Hyperdash activates only after catching its departure
object. Fruits and droplets build or break combo; bananas and tiny droplets do not.
Only caught objects trigger testplay hitsounds; preview lookahead scheduling is
disabled during testplay. On Windows the transport reports how far its submitted
PCM is ahead of the device position. Compatibility advances judgement by that measured
lead plus 25 ms of output time for polling and the next buffer callback, then
schedules each caught sample at its original map timestamp in the music stream.
The margin scales with playback speed. If an input arrives after that frame has
already been submitted, its complete sample starts in the next writable buffer.
Low-latency sessions use the device position directly for both the initial
clock and subsequent samples. Their real-time mix starts after a successful catch.
Pause, retry and exit clear live voices. See [Testplay modes](EDITOR_UI.md#testplay)
for output fallback. The editor's return position remains on the device clock. Mac continues to use
its live hitsound mixer. First-note judgement waits for the audio device to advance.

Tab toggles autoplay without seeking or resetting combo. It uses the same cached
automatic catcher path as the preview and feeds live judgements, sounds, stacks
and effects. Held Tab toggles once; another press or a movement/dash key restores
manual control. Each new session starts in manual mode.

Input and drawing use a continuous monotonic clock between audio samples, with
50 ms half-life drift correction and at most 100 ms of extrapolation if the audio
device stalls. Audio startup holds the map clock until its position advances.
The catcher integrates each key transition before applying its new held state;
short taps between frames are retained. See [Architecture](ARCHITECTURE.md) for
platform frame scheduling.

Live dash history samples the integrated movement every 16 ms. Ordinary and
hyperdash trails use the 800 ms OutQuint fade; entering hyperdash adds the 1200 ms
rising, expanding afterimage described above. Each entry retains its original
position and facing, including when the player reverses direction.

The following combo display uses legacy `ComboPrefix` / `ComboOverlap` glyphs
(default prefix `score`), with @2x density handling and no `x` suffix. It starts
hidden. Following `LegacyCatchComboCounter`, an increment overlays a growing,
400 ms fading burst; the main counter changes after 250 ms and pulses. It fades
after 1000 ms of inactivity over 300 ms. A broken combo rolls down and fades over
400 ms. The counter follows catcher X; its vertical centre uses `CatcherArea`'s
350-unit bottom margin with a centre origin, placing it 175 field units above
the plate. Missing font glyphs use a numeric text fallback with the same timing.

The catch interval includes both edges. A caught object disappears from the falling
stream immediately. A missed object keeps its X and continues below the catch line
at the same scroll speed while fading over 250 ms, following
`DrawableCatchHitObject.UpdateHitStateTransforms` and `ConstantScrollAlgorithm` at
the pinned osu! revision.

Caught fruit and bananas enter the same half-size stack used by automatic preview;
droplets use its immediate release animation and tiny droplets do not stack.
The stack follows the live catcher. At a combo end, a catch releases the stack with
the preview explosion; a miss drops it 75 units over 750 ms with InSine easing and
fade, following `Catcher.applyDropAnimation`. Released objects retain their release
position independently of subsequent catcher movement. Completion waits for the
last miss and plate animation unless the music ends or the user exits first.

Movement and facing reference `Catcher.cs` and `CatcherArea.cs` at the pinned osu!
revision above. Session entry/return was compared with
`osu.Game/Screens/Edit/GameplayTest/EditorPlayer.cs` at the same revision. Testplay
skips prior objects and starts a fresh combo, uses no failure or results screen,
and restores the starting playhead on exit. See [Editing controls](EDITOR_UI.md#testplay).

## Layers

Main-canvas curves render above actual objects, at 100% opacity when selected and 50% otherwise. Hiding curves retains objects. Legacy overlays use the original path; FSliders draw their authored mixed segments rather than connecting random tiny positions as a substitute track.


## Shared Testplay mods

The Testplay tab exposes the same movement bindings, lead-in, speed, combo,
background, video/storyboard and dim preferences as Settings, plus the fruit-stack
preference. Changes in the tab apply immediately and persist as user preferences.
The panel scrolls independently without modifying beatmap content.

Preview and Testplay share one mod combination. Both selectors use text buttons:
Easy and Half Time on the first row; Hard Rock, Double Time, Hidden and Flashlight
on the second. Easy/Hard Rock and Double Time/Half Time are mutually exclusive.
Preview explicitly indicates that Testplay uses the same combination.

Easy halves AR and CS; Hard Rock multiplies AR by 1.4 and CS by 1.3, caps both at
10, and uses the existing HR object-position conversion. Double Time and Half
Time select 1.5x and 0.75x playback, including pitch adjustment. These rate mods
override the custom Testplay speed. Without a rate mod, Testplay uses its saved
custom speed. Leaving Testplay restores the editor transport speed.

Hidden fades objects between 60% and 44% of their remaining preempt and hides
caught fruit stacks. Flashlight follows the catcher with a 203.125-field-unit
radius, a smooth edge extending to 1.4 times the radius, and radius factors of
0.885 at 100 combo and 0.770 at 200 combo. Breaks expand the radius to 1.538.
Both effects also appear in Preview.

Only the playing Testplay HUD draws mod artwork. It loads the skin's
`selection-mod-easy`, `selection-mod-halftime`, `selection-mod-hardrock`,
`selection-mod-doubletime`, `selection-mod-hidden` and
`selection-mod-flashlight` PNGs, preferring `@2x` and using the configured
fallback skin. HUD textures retain their aspect ratio and full logical dimensions;
the gameplay reference height scales them to the window, with a right-edge HUD
anchor. Missing artwork is omitted rather than replaced with a fabricated icon.
