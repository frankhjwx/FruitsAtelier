# stable .osu File Contract

The project implements its own `.osu` reader/writer for the beatmap format used by osu!stable. Output retains `osu file format v7` for maps using legacy slider ticks and uses v14 for other maps, with Catch `Mode: 2`. Fields follow the [official osu! format documentation](https://osu.ppy.sh/wiki/en/Client/File_formats/osu_%28file_format%29).

## Input and output

- Accept v7 through v14 and stable-compatible lazer v128, in osu!standard Mode=0 or Catch Mode=2. Export retains v7 tick semantics for imported v7 maps; other maps export as v14 with Catch Mode=2. The reader rejects other rulesets, format versions and unsupported object types.
- Imported spinners with an end before their start use zero playback duration while retaining the original object line.
- Preserve General, Editor, Metadata, Difficulty, Events, TimingPoints, Colours, HitObjects, and audio/sample references.
- Import/export `[Editor] DistanceSpacing` as the per-difficulty spacing multiplier.
- Synchronization accepts osu!'s `Editor/TimelineZoom` without a conflict; it is
  an osu! editor preference and does not control FA's viewport.
- New projects start with `[Difficulty] SliderMultiplier` 1.92 and editor DPB 192 px. Imported maps initially derive DPB as 100 × their stored SliderMultiplier. Subsequent DPB edits belong to the `.catchproj` editor configuration; `.osu` export retains SliderMultiplier and slider playback unchanged.
- A confirmed Timing-panel SV override replaces exported SliderMultiplier and compensates inherited SV at red resets and green points. Export keeps the generated object lines and validates NM/HR playback before returning text. The authoring multiplier and DPB remain unchanged; see [Timing editing](EDITOR_UI.md#timing-editing).
- Base-SV compensation starts at existing timing points. If a slider starts before all timing points, export writes its implicit BPM followed by the compensated green at that slider's head; it does not add an unused green at 0 ms.
- Read and edit `[Editor] Bookmarks` and `[Events]` break periods as difficulty-local timeline content. Unrelated event lines retain their source text and order.
- In `[Events]`, media edits place the background before the video under `//Background and Video events`. Empty sections get this comment when media is added. Export moves a misplaced comment above the preceding media lines while preserving their text and order.
- Project files preserve raw source sections. `.osu` exports normalize section spacing and setting layout while retaining comments, unknown content, and unedited object lines; unsupported object types are errors.
- Synchronization compares osu! save representations: truncated object start/end
  milliseconds, 15-significant-digit slider lengths and timing values, and implicit
  first-object/post-spinner combo boundaries. Events comparisons ignore comments,
  blank lines and break placement within the section, while retaining break
  intervals and storyboard command order/indentation. Break starts at an object's
  200 ms recovery boundary use truncated integer milliseconds. Synchronization
  also recognizes the former FA ceil-rounded start at that same fractional object
  boundary; other break-time edits remain reviewable. Comparison does not rewrite
  authoring values or retained section text; actual edits remain reviewable.
- Timing synchronization compares changes against the captured emitted timing
  baseline and reviews only changed timestamp groups. Unchanged generated SV
  points remain derived. Applying external timing transfers edited fields and
  added/deleted groups to the saved authoring timing, preserving unrelated
  authoring values and same-time ordering. Retained local timing choices remain
  reviewable after saving and restarting.
- Uniform timing shifts are summarized as an offset with the affected point count,
  with unmatched changes shown below. FA/osu! confirmation remains required.
  Applying a pure shift moves authored timing; generated SV stays derived.
- Accepting external slider sound, sample or combo edits retains the exact FSlider
  anchors and handles when its single exported slider has unambiguous matching
  geometry, start time, repeats and playback velocity. Changed paths or ambiguous
  matches are imported as external sliders. This also applies to the entire osu!
  version choice.
- Save authored anchors, Bezier handles, and editing constraints in the editor project, rather than custom `.osu` object fields.

## Object and timing rules

Finite red-line beat lengths retain their source values, including zero and negative values. Playback, beat grids and timing edits retain positive source beat lengths, including sub-millisecond values, so imported slider durations follow the stable file-format formula. Zero and negative red values use a 6 ms fallback beat. Negative red values also supply inherited SV independently (for example, `-50` gives SV 2 with a 6 ms beat). Project saves and unedited exports preserve the raw timing line; nonfinite red values are rejected.

Imported sliders retain their full actual path length and duration. Legacy tick generation caps its distance at 100,000 px and computes tick progress against that cap, while repeat and tail times retain the full span duration. Authored paths retain their 100,000 px limit. A collapsed imported path has zero duration and coincident head, repeat and tail fruits, even when its retained expected length is positive; duplicate final path points prevent extension as in the pinned upstream implementation.

Lazer v128 imports use the same supported object and timing fields. They require integer-valued coordinates after float parsing and ordinary L/B/C/P slider paths. Fractional coordinates, explicit mixed path segments and B-spline degree syntax are rejected; these need a stable-compatible export before import. This prevents interpreting lazer's fractional coordinates with stable's integer truncation. Project saves preserve accepted raw fields, and export still writes v14. See the pinned [ConvertHitObjectParser](https://github.com/ppy/osu/blob/48c4800e3ae4ee752452cdff83bd3787ccf3105f/osu.Game/Rulesets/Objects/Legacy/ConvertHitObjectParser.cs) for the coordinate and path syntax boundaries.

Versions 8–14 share the Catch timing and slider tick rules used here. Version 7 additionally multiplies tick distance by the reciprocal of inherited SV, so changing only its header can change droplets and downstream RNG. Imported v7 maps retain this rule through project saves, undo, conversion caches, new FSliders and v7 export. New maps and other supported imports use v14 export. Synchronization reviews changes between these tick rules as `Format/Version`; this comparison field is not written as an `.osu` section. Import preserves raw sections and object/sample fields. All supported stable versions use the same legacy coordinate rules; the timing offset for versions below v5 remains outside the supported input range. These boundaries follow the pinned [LegacyBeatmapDecoder](https://github.com/ppy/osu/blob/48c4800e3ae4ee752452cdff83bd3787ccf3105f/osu.Game/Beatmaps/Formats/LegacyBeatmapDecoder.cs) and [CatchBeatmapConverter](https://github.com/ppy/osu/blob/48c4800e3ae4ee752452cdff83bd3787ccf3105f/osu.Game.Rulesets.Catch/Beatmaps/CatchBeatmapConverter.cs).

Slider ticks and tiny droplets follow stable's float distance-to-time and integer
timestamp boundaries. A nominal 200 ms gap can become 201 ms and generate three
tiny droplets instead of one. Tiny positions sample the path at their truncated
times; their counts also determine subsequent NM/HR random draws. See the pinned
[conversion references](../src/FruitsAtelier.Core/Conversion/UPSTREAM.md).

| Item | Representation |
| --- | --- |
| Standalone fruit | Hit circle preserving X, geometric Y, time, type flags, and samples |
| Ordinary slider | Slider with curve type/points, span count, path length, and edge samples; the stream is derived |
| Slider-managed fruit stream | Hit circles sampled at the saved StreamSnapDivisor; no slider or SV override |
| Banana shower | Spinner start/end times; individual banana X positions are not serialized |
| Time | Object times use integer milliseconds; projects retain doubles and report export rounding error |
| Coordinates | Object and path coordinates are written as integers; generation accounts for quantization error |
| Timing | Time and beatLength permit format-supported decimals; preserve uninherited/inherited semantics and same-time ordering |
| Slider count | File `slides` maps to model `SpanCount`, the number of traversals |
| Beat subdivision | Editor BeatDivisor and gameplay SliderTickRate are independent |

These rules follow the [official format document](https://github.com/ppy/osu-wiki/blob/master/wiki/Client/File_formats/osu_(file_format)/en.md).

## Writer behavior

With [Beatmap Randomizer](EDITOR_UI.md#beatmap-randomizer) enabled, the writer
uses authored NM read-back as its reference and serializes a temporary copy.
It checks event identity, kind and time, and optionally every NM hyperdash
target. A slider whose path cannot preserve the required sequence may retain
its original geometry. The published `.osu` contains normal hit objects.
Effect settings belong to the [project](PROJECT_MODEL.md).

Conversion and export preserve authored one-millisecond offsets in circles,
slider heads, Stream/Stack subdivisions and spinner edges. Export applies ordinary
integer truncation without automatically aligning these times to a beat grid.
Legacy sliders authored in the osu! canvas also truncate their exported head time,
including when their retained object text contains a fractional authoring time.
Their generated SV points use the same integer head; project times and native
path geometry remain unchanged.
Mapset Verifier exposes explicit, undoable fixes for object and timing-line offsets
in the current difficulty. The optional [alignment check on open](EDITOR_UI.md#1-ms-alignment-on-open)
applies corrections only when confirmed.
Stream/Stack subdivisions multiply the whole division count before dividing by
the snap divisor, preventing intermediate floating-point rounding from moving an
exact integer grid point one millisecond earlier.

Exports with generated SV omit inherited timing sections whose SV, sample and
effect changes affect no objects. Sample checks retain slider bodies and stable's
five-millisecond edge lookahead. A sample point just after a fractional slider tail
can therefore be required even when a verifier calls it unused.

The generator first produces a two-dimensional slider that satisfies its targets; the writer then serializes it. Generated FSliders start at geometric Y=192 and initially travel upwards when vertical travel is nonzero. Vertical travel continues in the current direction until folding at Y=1/383. The writer emits `B` paths, repeating each internal point to form red anchors between straight Bezier segments. Unedited imported sliders retain their original path representation. Serialization uses invariant culture with consistent newline and UTF-8 policies. Integer object times truncate toward zero, matching stable snapping as modeled by MapsetVerifier. Coordinates round midpoints away from zero. Generated SV points use the same truncated time as their slider heads. Beat grids calculate offsets from whole subdivision counts before dividing, retaining exact whole-millisecond grid points. Unchanged fields retain their original numeric spelling. Rebuilt red beat lengths, green SV beat lengths and published slider lengths use 15 significant digits, matching stable file output. New sliders, generated FSliders and native-canvas slider source lines share this export boundary; unchanged imported source lines retain their original spelling. Authored values retain their calculation precision; exported gameplay is derived from read-back values. Focusing and leaving unchanged BPM or SV inputs does not recompute those values.

Read-back maps events by source and nested event identity when quantization changes their order. An integer slider head can precede an unchanged fractional fruit at the same authored time. Playable NM/HR output retains the actual exported order; this ordering change alone does not invalidate a base-SV override. Compensation failures report the affected object time and count or time/position changes where available, with guidance for changing SV or reporting an editing failure.

Metadata exports Title, TitleUnicode, Artist, ArtistUnicode, Creator, Version,
Source, Tags, BeatmapID, and BeatmapSetID in that order, followed by any additional
fields or comments. Metadata fields are contiguous. The header and named sections
are separated by exactly one blank line. Settings use stable's `key: value` style
in General and Editor, `key:value` in Metadata and Difficulty, and `key : value`
in Colours. Other section bodies retain their lines and internal spacing. Timing
data starts directly below its section header, with any retained comments before
the data.

Standard sections emit in General, Editor, Metadata, Difficulty, Events,
TimingPoints, Colours, and HitObjects order. General, Editor, and Difficulty
settings follow the official field order; combo colours sort by their numeric
index before slider colours. Duplicate settings retain their source precedence,
and unknown fields and comments follow known settings. Unknown sections retain
their slots and relative source order. Timing points always sort chronologically,
including exports without generated sliders; same-time points retain source order.

Output defaults to a new file. It validates all objects before writing a temporary file and safely replacing the destination. Failure preserves the original file. Hosts copy available associated resources and manage relative paths for exports across directories; missing song audio and same-name content conflicts are errors. Optional video, storyboard, background, and custom sample files may be absent; their original references are preserved.

Unedited sliders are not resampled. SV changes are checked against parameters affecting simultaneous and later objects; required restoration points are written and verified. `.osu` export and project saving maintain separate success states and dirty-state handling.

Generated sliders write explicit edge sounds, edge sample banks and hit samples
when expanding omitted optional columns. Empty optional sample columns in retained
slider lines and empty entries within edge lists are also filled on export.
Default edges inherit the object's sound
and sample banks; explicit edge values and omitted trailing columns on unedited
sliders retain their source representation.

Legacy sliders with independent SV encode their actual per-object multiplier at
the head, using the processed value when droplet effects are materialized. Their
stored green points are unchanged by drawing, movement or Inspector SV editing.
The writer merges per-object SV requirements with original timing/sample/effect
states at the exported head. Unchanged imported SV requires no generated override. Coincident incompatible requirements
fail explicitly; FSliders at a Legacy head must generate at its actual SV.

At generated slider heads, the writer consolidates duplicate green points and replaces a differing SV, preserving red points and effective sample fields in source-order precedence. This also applies when the effective SV already matches the generated slider. Catch interprets inherited SV within stable's 0.1–10 range; FSliders requiring SV above 10 fail generation and export. A restoration point is written at the first unedited slider head before the next independent timing boundary that still depends on the old velocity. Otherwise it is omitted.

Slider timing and SV are locked at the exported head, following the pinned [legacy decoder](https://github.com/ppy/osu/blob/48c4800e3ae4ee752452cdff83bd3787ccf3105f/osu.Game/Beatmaps/Formats/LegacyBeatmapDecoder.cs). A subsequent BPM/SV point or slider head may occur one millisecond later or at a fractional offset. Fractional green points within the head's integer millisecond receive its locked SV on export, so resolving those points in the same millisecond cannot reset the slider to a different velocity. Their sample, volume, effect and timestamp fields remain intact. The first later slider that depends on their original SV receives a restoration point when no intervening timing boundary restores it. This protection also applies to imported sliders. Export verifies unchanged sliders retain their timing state at their exported heads. Coincident incompatible SV requirements and quantized heads crossing a BPM boundary still fail explicitly. Duration regressions calculate `length × spans × beatLength / (100 × SliderMultiplier × SV)` directly from exported fields.

Storyboard sample placement, paste and movement write integer milliseconds by truncating toward zero, including edits in shared `.osb` files. Retained selection uses the written timestamp so repeated edits and undo address the same sample. `.osu` export also truncates numeric fractional sample timestamps retained in existing Events sections without modifying the source document or the sample's other fields.

See [Building and Testing](TESTING.md) for tests and the [format module reference](../src/FruitsAtelier.Core/Formats/REFERENCE.md) for APIs and sources.

FSlider generation evaluates the authoring curve at actual fruit, droplet, and tiny-droplet events. Only these event targets constrain path construction and required SV; intermediate anchors and Bezier curvature do not impose additional speed constraints. Tiny alignment retains its existing random-offset compensation and repeated-path compatibility rules. Connections between event targets may differ from the authoring curve without changing event positions or duration.

FSlider tiny intervals use the exported integer head time when counting nested
events. Their times are then mapped back to the precise authored origin for curve
sampling and editing. This keeps tiny counts and NM/HR random consumption consistent
with export at integer interval thresholds while retaining saved anchor times and
span durations. Imported Legacy Sliders continue to use their retained source times.


## Aspire slider timing export

Enabled per-slider BPM multipliers divide the effective head beat length by the
saved multiplier while keeping inherited SV within 0.1–10. Each slider locks its
own head timing. Export reuses the active red point while its grid preserves
authored snaps for circles, slider heads, repeats, tails, spinner edges and Kiai
transitions. Kiai starts and ends aligned to [AiMod's common grids](AIMOD.md#stable-compatibility)
retain an exact integer-millisecond match on a 1/6 or 1/8 grid. If no earlier
origin works, the transition itself can anchor a red point at its existing time.
When a change is needed, the writer compares the head timestamp
with nearby fractional beat subdivisions and chooses a grid that covers the
longest consecutive run. This can place a generated red point before the head
or restore authored BPM during a slider. The final slider restores authored
BPM by its end. A generated red point between heads can stand alone when the
default SV and tick settings apply. Paired red and green points share meter,
sample and effect properties after hitsound overrides.
Multipliers are project authoring data; `.osu` output represents them using
ordinary timing points. See [Aspire controls](EDITOR_UI.md#aspire-slider-bpm-multipliers).
