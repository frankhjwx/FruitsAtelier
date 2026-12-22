# Interactive editing performance

Read this document before changing placement, hover previews, dragging, selection,
conversion, export read-back, or metadata refreshed by an edit. Functional correctness
on a small map does not establish that an interaction is responsive.

## High-frequency work

Trace the complete call chain from pointer input through the next render. Hover,
pointer movement, painting, inspector values, timeline layout and distance labels
must not introduce an uncached full-map export or conversion. A helper that returns
a time or position can still flatten a complete imported slider path.

- Reuse the editor's current conversion and playable export when content is unchanged.
- Use local candidate data for previews. Standalone fruits consume no normal-mode
  RNG; a fruit-only preview can merge the quantized candidate with existing playable
  events when no downstream FSlider uses droplet randomization. Droplet FX uses
  the same NM random draws as legacy conversion; standalone fruits do not advance
  its sequence. Replacing a slider or
  banana shower requires the full RNG-aware path.
- Batch timing queries through one `TimingMap.Lookup`. Calling `TimingMap.At` in a
  per-object loop constructs and sorts a new lookup for every object.
  Batch slider-length recalculation shares one lookup across Legacy sliders and
  FSliders while retaining their individual SV and repeat calculations.
- Fill beat grids into each view's reusable buffer with `TimingMap.Lookup.FillGrid`.
  The lookup owns timing values; the buffer is refilled for the current visible range
  and snap divisor, without retaining grid data across timing changes.
- Reuse `TimingMap.Lookup.Snap` for pointer placement. The editor checks the owned
  timing snapshot against current timing values so in-place edits and undo invalidate
  it even before the next render.
- Obtain slider end times from existing converted slider durations. Do not rebuild
  `ImportedSliderGeometry` just to display a duration already computed elsewhere.
- Refresh content-dependent data at its owning edit boundary. Viewport, selection,
  language and hover changes must not create content history or invalidate geometry.

Object snap retains one time-sorted fruit target array per editor, keyed by the
current authoring conversion identity. A new conversion replaces the array, so
content edits, undo and document replacement refresh its positions. Pointer
placement reuses the owned timing lookup to calculate the musical search window,
then binary-searches its first fruit and visits only that interval. Viewport and
preference changes reuse target data; subsequent slider draft points do not query it.
Whole-object dragging retains the gesture's fruit array and its first/last selected
fruit coordinates. Standalone fruit origins use authoring coordinates so applying
the offset does not introduce converted float rounding. Each pointer update searches just those two time windows,
excluding the selected source parents, without rebuilding conversion or flattening
slider paths. Release, cancellation and failed preparation discard the gesture
snapshot. Alignment is bounded by the complete selection's playable X extents.
The gesture also retains its DS reference array. DS presets, collinear positions
and object alignments compete against the raw horizontal offset before applying
the winning offset; pointer updates do not rebuild DS references from moved content.

## Full-map work and cache ownership

Autoplay preparation shares one hyperdash calculation between movement decisions
and hyperdash intervals. Playback queries binary-search the retained frame,
interval and tint arrays without allocating delegates per query.

Discussion annotations reuse the timeline's committed parent durations and combo
event numbers. Associations rebuild only when the committed conversion or online
snapshot changes. Viewport movement queries time-sorted regions with prefix end
times; quote wrapping and discussion text layout are cached independently of
hover and playback. Text selection uses logical offsets in cached runs so visual
wrapping does not change copied text. Project replacement cancels pending loads, and difficulty
cache retirement releases annotation associations and quote layouts. Network and
cache I/O run off the UI thread. Pending requests do not drive rendering; task
completion and ready-avatar queues request frames, while relative posting ages
refresh once per minute when the panel is visible.

Replacing a difficulty releases its conversion, export/read-back and presentation
caches, including when returning to the library. The next frame releases its
renderer geometry before drawing the new content. Within the active project,
switching difficulties in the same resource directory retains unchanged decoded
storyboard images, native textures, the resident background and video decoder.
The transition validates file size, modification time and creation time once at
the resource transition rather than on cached per-frame accesses and cancels
previous speculative image queues. The previous complete media composition and
image pins remain until scene, gameplay, required images and video are ready to
publish together. Its runtime triggers and samples retire immediately. Unchanged
ready audio retains its transport session and UI metadata while playback pauses;
the waveform is invalidated only when that audio is replaced. Image caches keep their existing byte and entry budgets; they do
not retain difficulty scenes or gameplay state. Project replacement, another
resource directory and returning to the library release these media resources.
Paused or discontinuous storyboard seeks prepare only the target frame's images;
continuous playback resumes the two-second decoded-image lookahead. Native textures
are uploaded on demand within the frame budget, and deferred uploads request another
frame. Windows does not upload speculative lookahead during painting: a lookahead
larger than the texture cache must not cause repeated eviction and upload of an
unchanged frame. Both renderers omit resident native images from decode prefetch.
Distance labels, projected breaks, movement guides, standard-canvas snapping,
timing-axis and collaboration-selection caches retire with the same difficulty.
Project replacement also clears the project-local clipboard. Retired rating,
resource and conversion workers cannot publish into the new session.
After project/difficulty preparation or retirement, a single idle collection
compacts large-object storage when committed managed memory exceeds 256 MiB.
It waits for retired workers and difficulty ratings, and is deferred during
playback and input gestures. Ordinary edits do not request this collection.

Imported control points use copy-on-write buffers: exact integer coordinates occupy
two 32-bit fields; coordinates requiring double precision retain it. History and
conversion snapshots share immutable storage, and every mutation detaches first.
Equality can reuse buffer identity. Derived geometry uses a weak memo keyed by all
geometry inputs, so inactive imports do not pin their sampled paths. Active
conversion results retain the geometry they use.
The standard canvas shares those immutable path samples; it creates renderer
stroke arrays only for visible slider bodies and retains them until invalidation.

Catch path drawing caches the original source path for ordinary imported Legacy
Sliders, keyed by the committed conversion snapshot. Drawing and hit testing share
its cumulative distances; processed event positions remain separate. Source paths
are sampled lazily and retired with the difficulty caches.
Imported body drawing lazily builds a conversion-owned maximum-end range index
and searches the first visible repeat before drawing. Visible parents retain their
original conversion paint order, including tied starts and overlaps. Conversion
replacement or difficulty retirement releases the index. Its cold setup and retained
arrays scale with slider count; hit testing alone does not build it.

Catch path drawing retains cumulative distances per conversion and binary-searches
the visible span interval. Screen polylines are reused while the viewport is
unchanged; subpixel screen samples do not change authoring or exported geometry.
Dense standard slider bodies use a bounded Direct2D raster cache with a 32 MiB
budget, retaining the border and gradient. Pan, zoom and fade reuse cached pixels.
Bitmap effect inputs compensate their 96 DPI before path-space transforms, keeping
body positions and radii aligned with anchors when window DPI changes.
Visible dense bodies share that budget; their per-texture resolution is bounded by
the simultaneous body count so cached bodies do not repeatedly evict one another.
During playback, new bodies use small preview textures while one background CPU
worker builds their detailed pixels. Only the rendering thread uploads native
bitmaps. Ready textures replace the previous image through a short premultiplied
cross-fade, preserving one application of object opacity. Budget reductions retain
the displayed texture until its replacement is ready. Both images count toward
the 32 MiB cache limit. Paused windows repaint until pending replacements finish.
Stopping playback permits synchronous detail generation.
Huge path bounds use a padded viewport window instead of allocating an unbounded
texture. Ordinary paths retain vector rendering.

Hitsound snapshots parse each parent's sample and edge fields once. Nested events
must not copy or split its slider geometry text while resolving their samples.

Hitsounding move gestures retain selected note markers, addition samples or SB samples
at pointer-down. Pointer movement updates candidate times; rendering draws translucent
previews without rebuilding conversion or export. Sound previews reuse the normal
sound renderer, with retained source tags and a time offset, so Precise HS keeps
its duration and waveform while the original drawing follows the pointer. Release submits
one edit, while cancellation and difficulty retirement discard the gesture snapshots.
Keyboard/wheel navigation and edge-scroll frames update those same candidates from
their original time anchors. Edge scrolling uses the shared desktop frame scheduler
and elapsed time, without rebuilding conversion. Notes marquees query the retained
timeline interval index so selection includes objects scrolled out of view.

Legacy droplet effects run on a detached candidate at the content commit boundary.
The active transaction retains its baseline until validation completes. Rendering
and playback reuse the prior committed conversion; save/export and content edits
wait for validation. Only the matching history transaction, content, compensation
and language may publish the prepared geometry, timing and warmed export cache.
Failure or cancellation restores the baseline. Worker caches are never shared
with the UI. Baseline fitting data preserves idempotent strength/seed changes and
is retimed when authored timing changes.
Compensated-import curve recovery also runs at this boundary. It fits batches of
candidate lines, Beziers and arcs with a bounded fitting budget, then shares one
write cache across candidate export validations. Samples are evaluated without
allocating control arrays per point. Final conversion validates NM and HR playback
after any rejected parents return to Legacy. Neither fitting nor its export checks
run during pointer movement, hover or painting.
Automatic Legacy droplet refresh reports progress in the status bar without
opening the slider conversion dialog. The pending transaction still gates further
content edits and save/export until validation completes; Escape cancels it.

Placement movement overlays project break reconciliation from cached parent
intervals and the candidate interval. They share the transaction's break algorithm
without cloning a document or exporting the map. The interval cache follows the
conversion snapshot; projected breaks follow the placement snapshot, committed
break array and AR. Leaving placement restores committed break filtering.
Vacated parent intervals query sorted occupied starts and prefix end times when
associating manually resized break fragments, avoiding a full-map scan per
removed parent in an empty gap.

Lazer distance guide colours retain a sorted playable fruit/droplet array and
movement prefix contexts, keyed by playable snapshot identity, CS and excluded
selected parents. Guide sampling binary-searches the preceding event and evaluates
one candidate using its cached context. Viewport movement and colour preferences
reuse these contexts; changing content, CS or the excluded parents rebuilds them.

`OsuBeatmapWriter.Serialize` validates, converts, emits text, parses it again,
reconverts the quantized map and computes playable NM/HR events and diagnostics.
It is not a cheap accessor. Explicit export needs this validation. The committed
editor snapshot also uses exported events for gameplay accuracy, but must reuse
unchanged work through its caller-owned `OsuWriteCache`.

`CatchConversionCache` reuses parent results only when input geometry, timing at the parent head,
conversion settings and incoming RNG state permit it. Authoring and read-back
conversion caches remain separate. Read-back slider and banana identities are
mapped to their source parents so reparsing does not discard every cache entry.
Parsed slider lines are reused by exact text and format, with independent mutable
copies and pruning of unused entries.
Authored curve targets can be reused when incoming RNG changes. The conversion
cache owns a detached track snapshot and exact-time position memo per parent,
invalidates it on track or conversion-setting changes, and prunes removed parents.
Each memo retains at most 16,384 positions. Control-curve time queries prepare the
segment's points and circular arc once for the complete binary search.
Authoring and read-back use the same effective base SV, with separate conversion
and parsed-line caches. Baseline matching compares authored content without cloning,
including the override value and ignoring only the editing lock. Continuous SV input retains
one detached validation snapshot until its owning history or content changes.

The write cache retains one emitted timing result, keyed by generated slider
start times and SV values, the complete timing input and imported slider head times.
Geometry or repeat edits that leave these inputs unchanged can reuse it. Changed
heads, generated SV, timing or imported head times rebuild it. Failed timing
validation must not populate this cache.
Timing emission sorts generated heads once and searches existing timing boundaries
by time; it does not repeatedly sort all following sliders for each head.
Callers that need both authoring events and exported events can use
`OsuWriteCache.Convert` before serialization to reuse the same source conversion.
Each conversion batches timing queries through one lookup, including downstream
parents invalidated by a changed incoming RNG state. Emitted SV queries scan the
current mutable timing points without rebuilding the full timing lookup per head.

Placement previews share their hyperdash calculation with the movement readout.
The indicator calculates corrected precision only when that mode is active
for a single event. It reuses the movement snapshot's sorted indices and
hyperdash states, retaining the resulting array for that snapshot. Each editor
reuses the calculation's working notes until difficulty retirement. Tiny-inclusive
snapshots do not calculate precision.
The ordered playable merge input is retained only for one exported snapshot.
An unstarted slider uses the same standalone ghost calculation as a fruit without
applying fruit replacement rules. Unmappable export sequences retain full validation.
Placement ordering maps read-back parents through the export's source identities;
grouped banana events use their containing exported segment's start time.

An active FSlider draft converts only its own track, merging provisional visual
events with the unchanged committed preview. Pen hover likewise uses a single-track
candidate without export/read-back. Timeline parent ordering and combo numbers are
retained while the draft tail changes. Hitsounds retain the pre-draft conversion.
Completing the curve commits one undo transaction, then queues full-map conversion
and export/read-back on a detached worker. The UI transfers exclusive ownership of
its warmed write cache to that worker. Only one job runs at a time; newer edits are
captured after the preceding job finishes, and results publish only when history,
content, compensation and language still match. A new draft delays publication.
Testplay requests wait for validated output. Save and export use their own authored
snapshots, never the provisional preview. Cancellation restores the pre-draft
preview; switching projects or difficulties retires the pending result.

Flow Snap uses sorted distance references and a track lookup tied to the current
conversion. Fruit previews use binary search and read up to three preceding
objects to estimate horizontal speed and its change over time. Check gaps and
the next reference against the three-beat window using the current timing lookup.
Select reuses the earliest start time cached with selection bounds. A selected
object limits the search to a span of references before that time. With no
selection, keep offscreen references for the three-beat check.
The animated guide samples one projection with a fixed segment budget and clips
dash generation to the visible canvas. Slider drafts retain the reference
snapshot until completion or cancellation.
Freehand fitting uses a fixed number of time samples from the current stroke.
The settings preview works on a separate curve and never requests map conversion.

Native osu slider drafts retain one local candidate and sampled path shared by
the geometric canvas and upper timeline. Controls, pointer, path type, timing
lookup identity, beat-snap state, divisor and effective base SV invalidate it.
Length snapping and duration queries reuse the editor's timing lookup. Pointer
movement does not export or convert the committed map for this draft geometry.

The object timeline retains Stream/Stack fruit times, stacking, combo numbers and
event lookup entries for the current conversion snapshot. The colour presentation
owns one combo-entry snapshot shared by numbering and preview combo ends. Content
and NC edits refresh these snapshots; viewport changes reuse them. Drawing queries
a snapshot-owned maximum-end range index, retaining overlapping long
objects while skipping offscreen markers. Draft tail changes update their indexed end;
viewport and selection changes reuse it. Banana pattern segments are ordered and
non-overlapping, so drawing binary-searches the first visible segment and stops
after the visible interval. Drawing filters
the cached chronological markers into a reusable visible buffer, preserving paint
and hit order without allocating or sorting a new visible array each frame.
Exact control-curve and internal NC snapshot comparisons use indexed lists to
avoid allocating enumerators per track during conversion, dirty-state and rating
checks. The transport overview retains sorted timing points with the Kiai
presentation snapshot; content and timing edits rebuild it.
Mapping BPM flags binary-search a red-point array rebuilt with displayed timing.
Hitsounding retains merged timing runs per track, keyed by the timing-label
snapshot, drag-preview delta and language. Viewport and pointer changes reuse
these runs and binary-search the visible intervals. Difficulty retirement clears
the run cache and its source reference.

Inline Hitsounding edits and Timing Helper volume drags reuse the committed
geometry and resolve playback against the live timing point. Each inline value
change invalidates the merged runs and the visible sound tags for that edit.
Bank edits share resolved samples by object kind and sample settings until the
next value change or field exit. Leaving the field ends one history transaction.

Base-SV input uses the editor's current exported snapshot for a constant-time
range rejection from inherited beat-length bounds, including compensated red
resets. Confirmation converts the confirmed and candidate snapshots on a detached
worker with its own write cache. NM and HR object identities, kinds, times and
positions must match before the new value commits.
SV/DPB input in Configure DS updates a local draft without changing content or
invalidating conversion. Apply queues detached validation; draft controls stay
inactive until it completes, while Cancel discards the pending result. Only the
current, matching snapshot may commit SV, DPB and DS presets in one undo step.
FSlider fitting and export read-back use the candidate's effective base.
Each write cache retains one current baseline and one validated override result,
keyed by document content, effective base, Tiny compensation and language. The baseline ignores
only the editing-lock flag. Content edits invalidate pending
results; a successful result commits after active history transactions end and
supplies the next render's export cache. Workers do not share mutable conversion
caches with the UI.

Coordinate projection reuses the current viewport transform until its origin,
dimensions, time range or time scale changes; drawing each object must not allocate
another transform.
Selected Pen controls use indexed node traversal for drawing and hit testing.
Handles remain eligible when their owning anchor is outside the viewport;
anchor-first hit priority and handle traversal order remain unchanged.

Windows drawing uses one mutable solid brush, at most 128 cached text formats and
256 cached text layouts. Layouts are keyed by text, size, clipping dimensions and
weight, so dense NC labels and timeline numbers reuse shaping while moving.
Position, colour and opacity do not invalidate a layout. Eviction and difficulty
retirement release layouts; continuous animation cannot grow the cache unbounded.
Animated text sizes keep exact dimensions; evicted formats are disposed, and all
remaining formats and the brush are released with the canvas.

Break reconciliation belongs to the same undo transaction as the edit. Its
history-owned slider length cache reuses geometry, while timing, SV and repeats
are applied from the current snapshot. Undo retains IDs, so ID alone is never a
sufficient geometry cache key.

The active difficulty rating worker can consume the immutable playable events
already produced for the matching editor snapshot. Starting another uncached
export in a worker still creates CPU and GC pressure that can stall UI frames.
Do not share mutable conversion caches across workers.
An inactive difficulty rating worker owns one write cache for its source conversion
and export/read-back, reusing the source conversion within that calculation. The
cache is released when the worker completes.

Synchronization context rebasing prepares one metadata delta for the entire undo/redo history.
Content-only saves retain each snapshot's existing sections and timing without
parsing or rebuilding them. Changed metadata still rebases across history while
preserving unrelated historical fields. Explicit resource checks use the same
snapshot-owned background worker as periodic checks; filesystem and storyboard
work must not run during save completion on the UI thread.
Stale synchronization results wait for a stable snapshot before retrying. Retries
reuse per-difficulty export caches passed from the completed worker; these caches
are released when the synchronization chain ends and never shared with UI conversion.

The Timing waveform fills one reusable grid for its two drawing passes and retains
sorted red-line values for the current timing snapshot. Stream previews initialize
Stack adjustments only when that mode is selected. With a native testplay driver,
transport polling leaves simulation updates to that driver and copies presentation
state during rendering. The fallback driver still advances with transport updates.

## Correctness boundaries

Project saves clone modified difficulty snapshots on the UI thread. Their worker
validates all affected linked files, then publishes each snapshot with its recovery
journal and prepares saved baselines. Completion acknowledges only successful
snapshots without rebuilding conversion; newer edits remain dirty. Unmodified
difficulties reuse their persisted snapshots.
Recovery history copies persisted difficulty files and records the current
difficulty separately; full project reconstruction happens when a version is read.
History compression remains deferred to the idle worker. See
[workspace publication](WORKSPACE.md#file-structure) for recovery boundaries.

Creating a history archive only queues workspace retention. Saving and synchronization
publish their recovery snapshots without enumerating other projects or enforcing
history limits. Retention runs in the idle Library worker and checks for resumed
editing between files and complete snapshot removals. Cancellation retains the
pending request; reference validation and recovery checks still precede deletion.

Optimizations must preserve source order for tied timestamps, exported time and
coordinate quantization, nested event identities, downstream random events, NM/HR
results, and undo/redo. Removing an RNG-consuming parent can invalidate later
parents even if their geometry is unchanged. Stream fruits and ordinary nested
slider fruits have different parent ordering rules.
When both event timestamp and source order tie, emission must retain the
converter's stable parent traversal order (parent start, source order, then input
order across fruits, tracks, imported sliders and banana showers). A stream fruit
uses its own timestamp as the primary event sort key.

For each cache, identify its owner, invalidation inputs and retention policy.
Compare optimized output against the existing full calculation after geometry,
timing, repeat, source-order and parent-removal changes, including undo and failed
edits. Keep the uncached calculation available as an independent correctness oracle.
Draft visuals may be provisional while the curve is being authored. Required
export validation and playable NM/HR results must complete before testplay consumes
them; benchmark completed output against the uncached calculation.

## Verification and review

Use the procedures in [Building and Testing](TESTING.md#editing-performance-benchmark).
Measure hover, pointer dispatch, committed edits and rendering separately on a
representative map with imported sliders, banana showers and timing changes.
Include cold setup and warm repeated interactions; report allocations as well as
elapsed time, because background allocation can trigger process-wide GC pauses.
A 60 Hz frame has about 16.7 ms; 120 Hz has about 8.3 ms. A long commit may span
multiple frames even if ordinary playback remains smooth.

Inspect `editor.log` for `InputDispatch`, `ConversionRebuild`, `ExportReadback`,
`ViewRender`, `InputToSubmit` and GC counters. High input queue time may be a
consequence of earlier synchronous work rather than slow input handling itself.

Before handing off an editing change:

1. Check the diff and call sites for new `Serialize`, `Convert`, `Read`, geometry
   construction and per-object timing lookups in interactive paths.
2. Run output-equivalence and undo regressions for the changed cache boundaries.
3. Compare the same interaction and map before and after the change. Distinguish
   CPU measurements from native rendering and physical display latency.
4. Keep benchmark outputs, profiles and screenshots in ignored `artifacts/`.
   Record measured results and remaining limitations in the task, not as permanent
   performance guarantees in this document.

## Dock inspectors and live editing

The Beatmap Randomizer dock applies settings directly to the current difficulty.
The deferred conversion worker coalesces successive values during a strength
drag and checks the full snapshot before publishing. The drag owns a single
undo transaction. Output retains its original read-back. The canvas
indexes changed positions once per display snapshot. Placement and drag feedback
use the position solver on converted events, with provisional TinyDroplet offsets
between adjacent slider events. Final slider paths and NM hyperdash targets are
checked against export read-back on commit. Geometry edits, snapping and
representation changes use the authored data.

Collaboration selection locks retain one set of selectable parent IDs per editor,
keyed by the conversion snapshot and editable-range list. The set reads the object
timeline's existing parent intervals; pointer hit tests reuse it without rebuilding
slider geometry. Lock overlays iterate only the configured ranges. Transaction
validation checks changes against locked content at commit, including pasted and
retimed parents and timing inherited into locked gaps.

Rotation previews retain one history transaction and restore only the selected
objects from its baseline for each new angle. Repeated values reuse the preview.
Catch validation uses a preview-owned conversion cache; canvas rendering uses the
content-drag conversion path, deferring full-map export/read-back until confirmation
or cancellation. Ratings and file operations wait for the preview to finish.
When an angle exceeds Catch constraints, a bounded angle search finds a valid
boundary. The dialog retains that boundary for subsequent input with the same
direction and origin; changing either or reopening the dialog resets the bounds.

Slider Inspector caches rows by committed conversion snapshot, playable-export
identity and selected parent IDs. It reads existing exported events and timing;
repainting and horizontal scrolling do not export or convert. Tiny droplets are
always included in its peak DS and horizontal-speed calculations.

Song Setup, Stream/Stack and Droplet Settings commit valid changes at input
boundaries through editing transactions. Unchanged values do not create edits.
Graph and snap drags retain their candidate preview until pointer release. Local
edit snapshots preserve focus when committed conversion catches up; external
changes and undo reload the panel. Randomization uses the editor's committed
conversion pipeline rather than starting a separate export for each repaint.

DockHorizontal owns per-panel content width, viewport clipping and scrollbar
input. Panels with a minimum content width can reuse it without tying their
content geometry to the resizable dock width.

Mapset Verifier observes per-history content revisions and difficulty membership;
it does not compare/export complete documents to detect edits. It debounces
committed changes for one second and clones documents once at check submission.
Export, media copying and upstream checks run off the UI thread. Pending delays
request a frame only when due and visible; retired workers cannot publish.

AiMod uses the same revision and one-second debounce boundary for automatic
updates. It snapshots only when visible and no edit transaction is active, then
exports and checks resources on a worker. Newer revisions retire stale results;
painting and input do not perform automatic analysis. Explicit Refresh remains immediate.

Timing SV presentation retains sorted references to the editor's committed export
read-back in visible mode and authoring timing in hidden mode. Conversion publication
or a display-mode switch rebuilds the array and pure-SV classification; painting,
selection and lock toggles reuse them. Difficulty cache retirement clears both.
Timing presentation never starts an export or conversion from painting or pointer
movement.


Aspire row, corridor and shape previews use local candidates. A corridor
uses the FSlider draft as a centre guide. Both walls share one sampled
screen path while editing and retain the full curve geometry on commit.
Corridor sides, grid rectangles and snapped shapes reuse a beat-grid
buffer from the current timing lookup. Cut previews use a snapshot of
the target grid and evaluate a curve once per occupied time. Brush moves
test the latest stroke segment. A path or control drag snapshots the other
cuts' combined coverage once. Moving a control evaluates the moving curve
or the brush segments touching that point. Translating a path reuses a
detached copy and applies the displacement to the original anchors on
each move. Brush segments use binary search on the cells sorted by time
and test only rows within reach. The gesture commits at pointer release.
A grid corner drag retains existing cells and tests only newly exposed
candidates against all cuts. The element, frame and wall index uses
document identity and content revision. A pending droplet
refresh also invalidates this index because the edited parents are visible
to the selection and sound controls before the history revision advances.
Shape gestures reuse scan-line and point buffers. Disconnected outlines
share one sampling origin. Sampling merges overlapping time spans and skips
the empty intervals between them. Erase gestures snapshot
the other fills once and update the moving outline during preview. Content
commits reconcile hidden cells against the current layer order.
Image masks decode on a worker. The inspector caches the preview until
the mask or view changes and
copies the paint channel once per stroke. History and clipboard snapshots
share the immutable mask channels. Edits resample the selected fill and
commit at pointer release or mask confirmation. A pair of DTB sliders shares one SV and
validates export at commit. The write cache retains the validated result for
the next unchanged frame. Dodge routes depend on the playable snapshot,
modded CS and preview mode. Each row uses two sliding minima over positions
2 px apart. Playback and seeks query retained frames.

Aspire BPM multipliers participate in each parent's conversion-cache identity.
Timing export plans shared red points from the converted slider spans,
standalone events, spinner edges and Kiai transitions before checking the
timing cache. Its key includes the resulting timing points, effective beat
length and duration. Creation defaults do not
change existing parent geometry. The authoring timing lookup and beat grid
remain independent of generated Aspire red points.

Storyboard file-drop hover retains a single candidate tag and snapped time. It
uses the waveform cache and performs no resource copying or full-map conversion.
Accepted drops capture bounded encoded audio once; history and clipboard share
that immutable payload. Save workers materialize referenced copies and collect
protected resource references once per mapset when cleanup is needed. Returning
library files to their current directory does not start an I/O task or invalidate
the file list and audio cache.
