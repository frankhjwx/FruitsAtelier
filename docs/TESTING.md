# Building and Testing

[Linux builds and regression tests](LINUX.md#build-and-test) cover the Avalonia host,
SDL audio, WebKitGTK, recording and the standalone archive on Ubuntu x64.

## Catch multiview

Run `App.Tests --multiview-check` for centred two-, three- and four-lane
layouts, beat lines aligned to the playfield edges, per-lane selection,
activation by click, wheel and header, shared and independent mapset clocks,
playback line dragging in active and inactive lanes, positions and zoom for
maps and sections, reference AR at different Y scales and playback speeds,
Kiai placement, movement lines and labels, Discussion availability, bookmarks on
both timelines, hitsounds, audio reuse, active-lane edits, undo and redo,
cross-lane clipboard edits, drag copies between sections and across maps with
source and destination tempo changes, Legacy Slider preservation on drop and
subsequent movement, preview alignment and cleanup, per-difficulty
exit choices, Save all across workspaces, Discard all, cancellation,
failed saves, preservation of inactive edits, Library search, collections,
grouping and sorting. The Windows editor's
`--render-check --multiview-render-check` exercises the selector and comparison
picker in English and Chinese at 96, 144 and 192 DPI. Inspect the two- and
four-lane frames at 12% zoom in the `zoom-two` and `zoom-four` captures, the active lane,
both timelines and preview panel before and after activating B, along with
the independent clocks and line heights in `independent`, the Library
columns, the two sections, the translucent drag preview and
the unsaved difficulty list under
`artifacts/tests/multiview/native/`.

## Empty difficulty identity

`Formats.Tests --reference-discovery-check` covers empty difficulties at known
paths, unrelated empty files with matching or different metadata, missing sources,
same-folder additions and online-ID recovery. `App.Tests --library-opening-check`
opens and reopens an unrelated empty difficulty after an older empty source has
disappeared, verifying the selected difficulty and project identity.

## Metadata and playback preferences

`App.Tests --romanised-metadata-check` verifies new-project creation with ASCII
title/artist followed by Unicode originals, including clearing the original first,
saved metadata, cancellation and Song Setup history.
`App.Tests --playback-preferences-check` covers Varispeed default, draft cancellation,
Apply and persistence, unchanged-speed pitch updates, DT/HT and testplay exits
resetting editor playback to 100%. `Audio.Tests --mod-speed-check` checks preserved
and shifted pitch plus duration at editor speeds including 10% and 25%.
`App.Tests --aimod-check` covers debounced automatic updates after committed edits,
undo/redo, deferral during gestures and retired workers after document replacement,
alongside manual refresh, navigation and resource checks.

`FruitsAtelier.App --render-check --playback-preferences-render-check` checks the
Audio control through native pointer input at two sizes and 96/144/192 DPI in
English and Chinese. Captures go under `artifacts/tests/playback-preferences/native`.
Run `--aimod-render-check` for the shared report input and rendering boundaries.

## Recording Panel

Run `App.Tests --recording-check` for panel controls, gameplay and storyboard
presets, audio channels, trim, size estimates, progress and editor isolation.
On Windows, [build the encoder](RECORDING.md#building-the-encoder) before
building the editor. From the repository root, launch `FruitsAtelier.App.exe`
with `--render-check --recording-render-check` to exercise Direct2D preview,
cancellation, audio preparation estimates and MP4 export. The check decodes
the resulting AAC to verify stereo separation and peak levels with overlapping
samples. Captures and clips go to `artifacts/tests/recording/`.

## Media panel

`App.Tests --media-panel-check` covers root-only media discovery, opt-in subfolder
discovery, scrollbar dragging and track clicks, collision-safe imports, signed video
offsets, resource copying across difficulty directories, related-history undo,
preserved storyboard/media placement, project and osu roundtrips, workspace-only
resource persistence, deterministic 3–8 colour palettes, grayscale and extreme
colour inputs, the generator's HSL/HSP brightness margins, modal image picking,
draft confirmation/cancellation, magnifier press/release and image edges, luminance
warning boundaries and nested confirmation, and underlying keyboard, pointer and drop isolation. Run
`--mapping-canvas-check`, `--song-dock-check` and `--testplay-mods-check` for the
shared background, Colours and docking boundaries.

`FruitsAtelier.App --render-check --media-panel-render-check` exercises native
background dropping, palette generation/application, refinement and narrow dock layouts in
English and Chinese at 96/144/192 DPI. Captures are stored under
`artifacts/tests/media-panel/native`. Inspect text wrapping and swatch separation.

## Settings modal input

`App.Tests --settings-modal-check` verifies that Settings blocks background hover,
clicks, drags, double-clicks, scrolling, file drops and keyboard commands in the
library and editor. It also checks Settings search input, navigation, Apply and
layout, plus key recording and conflict dialogs. The keybindings native render
check captures covered library and editor controls with the pointer over them.

## Custom keyboard bindings

`App.Tests --keybindings-check` verifies command IDs and descriptions, old-setting
compatibility, custom chords, removed defaults, independent interfaces and editing
profiles, recorder ownership, collision cancellation/replacement, persistence and
English/Chinese layout. The full App suite includes Testplay key recording and
existing shortcut, Settings, text-input and gameplay regressions.

On Windows, `FruitsAtelier.App --render-check --keybindings-render-check` opens the
native Settings page through pointer input and captures the default and customized
lists, Hitsounding command descriptions, key recorder and conflict dialog in English and Chinese under `artifacts/tests/keybindings-native`.
Inspect these images for complete rows, keycap labels and modal button spacing.

## Selected object intervals and testplay stacks

`App.Tests --selection-gap-check` verifies Catch-only DS Indicator intervals for
fruits, repeated FSliders and Legacy sliders, and banana showers, including overlap,
touching intervals, Ctrl-click selection in either order, undo, selection clearing and conversion reuse. It also checks
stack preference defaults, cancellation, persistence and unchanged judgments,
with English/Chinese settings layouts. `--movement-overlay-check`,
`--mapping-canvas-check` and `--cache-lifetime-check` cover the shared panel and caches.
`--selection-gap-performance` reports cold rendering and warm pointer, rendering
and gap-lookup CPU time and allocation on a mixed-object map.
Windows `FruitsAtelier.App --render-check --selection-gap-render-check` exercises
selection and the Appearance checkbox beside Hit lighting in both languages,
two window sizes and three DPI scales. Captures go under
`artifacts/tests/selection-gap/native`.

## Feedback editing regressions

`App.Tests --placement-bounds-check` checks Catch fruit placement and previews in
canvas padding at different zoom levels, horizontal pan limits and placement undo.
`--hidden-path-double-click-check` checks Legacy draft segment boundaries with
Slider Path visible or hidden, Windows and macOS click sequences, and undo/redo.
`--timeline-edge-drag-check` checks stationary-pointer scrolling in both directions,
frame-rate-independent speed, canvas coordination, Mapping/lazer modes, playing/paused transport,
group spacing, map boundaries, release, cancellation and one-step undo.
`FruitsAtelier.App --render-check --feedback-bugs-render-check` exercises these
interactions with native rendering in English and Chinese, two window sizes and
96/144/192 DPI. F6 row navigation is covered by `--timing-feedback-check` and the
native `--timing-clipboard-render-check`.

## Windows testplay latency

- `App.Tests --testplay-latency-check` covers device-time judgement, buffer
  compensation, speed, pause, resume, the Optimal default on fresh and upgraded
  settings, saved Compatibility overrides, output fallback and input timing.
- `App.Tests --ui-scale-check` verifies that only new installations default to
  Low latency in General. The native `--render-check` verifies that workspace
  polling requests idle repaints without bypassing the DXGI wait during drawing.
- `Audio.Tests --hitsound-check` exercises period bounds and stereo resampling.
  `Audio.Tests --live-testplay-check` collects the initial music device enumerator,
  opens live output, seeks during testplay and checks that editor playback resumes
  after live output closes. It uses silent PCM and checks endpoint callbacks or
  reports why the device requires compatibility.
- `FruitsAtelier.App.exe --render-check --testplay-latency-check` opens a temporary
  silent synthetic testplay window. The native message pump cycles through the
  five modes and returns to Compatibility. Compare successful submissions per
  second and P50/P95/P99 intervals in `artifacts/logs/editor.log`. Run with the
  window visible. The counts exclude rejected frames and do not measure scanout.
  Repeat with the target monitor, resolution and driver. For actual music and
  input traces see [audio diagnostics](AUDIO-DIAGNOSTICS.txt).
- `FruitsAtelier.App.exe --render-check --testplay-restore-check` runs Optimal
  before and after minimizing the editor and after sending it behind other
  windows. It posts 40 alternating movement presses and releases per phase
  to the testplay thread, checks movement and stopping, and logs processing
  and submission times. This synthetic check excludes physical input, audio,
  desktop composition and display scanout. Window stacking alone does not
  guarantee that other windows fully cover the editor.

## Artifact lifetime

Keep task-generated outputs under ignored `artifacts/`. After a feature is
implemented, validated and committed, delete its temporary builds, fixture
workspaces, logs, profiles, screenshots and copied media. Record concise validation
results in the conversation or review. Remove task-owned release staging and
packages after successful publication or task completion unless explicitly retained.

Keep the caches required by `Run-Editor.cmd`: `artifacts/dotnet-home`,
`artifacts/packages` and the Windows runtime at
`artifacts/mapset-verifier/win-x64`. Keep the verified recording encoder and
source caches in `artifacts/recording/<rid>` and `artifacts/recording/sources`
for subsequent builds. Preserve active outputs, explicitly requested
deliverables and user source or resources. Check temporary Git worktrees for changes
and remove clean ones through Git.

## Export path compatibility

`Formats.Tests --export-path-check` checks actual file-watcher events during new
Songs exports, updates, automatic metadata renames and failed-rename rollback.
It covers full-path limits, deterministic shortened names, Unicode boundaries,
generated mapset folders and rejection before writes when the destination cannot
leave room for safe temporary files.

## Difficulty import

`App.Tests --difficulty-import-check` checks imports with different or empty
metadata, conflicting media filenames in Downloads, retained
project resource paths after save/reopen, missing-resource isolation, source-file
collisions and same-directory difficulty selection.

## Error recovery

`App.Tests --render-recovery-check` injects a persistent resource-release failure,
checks that recovery rendering bypasses it, and verifies explicit retry and
roundtripping unsaved project copies without replacing existing files. It also
checks bounded, cached layout of million-character diagnostics and managed macOS
callback recovery when logging or refreshing fails.
It checks error input priority over synchronization and startup screens, retained
Pattern-project recovery copies, destination collisions, and macOS recovery close
requests while another file operation is busy.
Captured storyboard audio survives recovery save and reopen after the import source
has been deleted. Destination collisions roll back newly written audio files and
leave the original mapset and live registrations unchanged.
`App.Tests --recovery-state-matrix-check` combines cleanup failures with reentrant
input, unfinished transactions, retained Pattern projects and simultaneous FAZ
completion. It checks that recovery copies preserve committed edits and that
error transitions keep ownership of the original project. Tiny viewports and
underlying modal controls are covered by the same check.
`App.Tests --resource-error-layout-check` checks million-character resource errors,
viewport-only traversal of large reports, cached repaint, scrolling and resize.
The recovery state matrix also checks bounded slider conversion diagnostics and
cached repaint without splitting Unicode characters.
`App.Tests --background-task-recovery-check` injects faulted and canceled collection
and Legacy refresh tasks to check result retirement, transaction rollback, retained
content, saving and undo. Multiplier-validation faults must retire their draft
instead of resubmitting it. Banana preview failures must be consumed once while
leaving the dialog editable and cancellable; pending derived preview writes must
not block shutdown.

On Windows, `FruitsAtelier.App --render-check --paint-recovery-check` exercises native
paint, repeated polling and rendering failures, and an unavailable renderer. It
verifies bounded error reporting, recovery-copy reopening and explicit retry,
shortcut callback failures, modal message reentry, frame-wait failures and the
message-reader fallback, including input reentry during playback cleanup.
Native render checks isolate synthetic shortcuts from physical modifier keys.
The recovery check verifies that Home invokes the failing seek callback exactly
once before checking the recovery screen. Copies are stored under
`artifacts/tests/paint-recovery`. These injected failures
test recovery boundaries independently of any particular malformed input file.
The native check also verifies that a throwing thumbnail decoder is negatively
cached, releases worker capacity and disposes a late result after cache retirement.
The update lifecycle tests inject notification callback failures and verify that
subsequent checks and downloads can run.
`Core.Tests --storyboard-check` verifies bounded macro amplification, rejection
before oversized output allocation, per-reader output budgets, cancellation and
unchanged substitution order, including shrinking substitutions near each limit.
It also checks oversized and growing shared storyboard files, cancellation and
BOM-aware decoding of normal files.
The same suite checks AiMod and hitsound-cleanup admission, supported shared
samples, and shared expansion budgets with independent variable scopes.

## Slider event timing

`Formats.Tests --generated-slider-path-check` checks that rotating a folded
FSlider preserves its tail time after export and read-back.

`Formats.Tests --slider-timing-check` covers fractional sample greens within a
slider head's integer millisecond, generated and imported sliders, preservation
of sample/effect fields, later SV restoration, and cached/uncached equivalence.
It also checks integer storyboard sample export from retained Events sections.
`App.Tests --storyboard-drop-check` also checks integer sample timestamps,
consecutive edits with retained selection, shared `.osb` edits and undo.

`Core.Tests --slider-event-timing-check` exercises isolated event edits that need
more automatic SV while preserving rounded event times and neighbouring positions.
It covers consecutive edits, cached conversion, explicit-SV precedence, invalid
floors, schema 45/46 persistence and identical export after reload.
The editor integration suite covers DS numeric fields, preceding-event snapping,
selection-box priority, undo/cancel, and both shared and distinct rounded repeat
samples. DS expectations use actual converted event times, not ideal beat fractions.
The fractional last-tick regression checks the 10x SV diagnostic, red bold status
rendering, recovery to a reachable position and atomic undo. The Core suite
distinguishes the maximum SV limit from a lower explicit SV constraint. Native
`--slider-endpoint-snap-render-check` captures the warning in English and Chinese.

## Stored Beatmap Randomizer settings

Run `--beatmap-randomizer-check` in Core.Tests for project round trips,
unchanged gameplay positions and independent droplet processing. The same
flag in App.Tests checks menu visibility, saved layouts, picking and placement.
Formats.Tests `--export-path-check` covers linked writes and reopening a workspace.

## Precision indicator

Run `--note-precision-check` in Core.Tests and App.Tests. Core checks corrected
reference values for jumps, stacks and streams, event filtering, simultaneous
arrivals and missing context. App checks the four tolerance levels, unbounded
and missing windows, selection, placement, layout persistence and narrow
canvases. Use `App.Tests --canvas-feedback-performance` for placement with
precision enabled. The native `--render-check --osu-canvas-render-check
--canvas-feedback-render-check` captures the indicator in English and Chinese.
Append `--osu-configured-skin` to use the selected skin.

## Movement Analysis labels

`App.Tests --mapping-canvas-check` also checks the Movement Analysis label time
cutoff: older-settings defaults, finite bounds, draft cancellation, persistence,
cache refresh, exact cutoff boundaries, DS/speed modes and narrow English/Chinese
settings. `FruitsAtelier.App --render-check --mapping-canvas-settings-render-check` captures
the scrolled control and applies it through native pointer input.

## Bookmark panel checks

`App.Tests --bookmark-panel-check` checks timestamp editing, duplicate rejection,
default colours, swatch copy/paste, rejected and delayed clipboard results, interval
toggles, bulk interval undo, contextual insertion, deletion, scrolling and project
round trips. It also checks that timing offsets carry bookmark appearance data.
`FruitsAtelier.App --render-check --bookmark-panel-render-check` launches native
input and rendering checks in English and Chinese at two window sizes and three
DPI scales, with captures under `artifacts/tests/bookmark-panel/native`.

## Pattern Searcher

Run `--pattern-search-check` in Core.Tests and App.Tests. Core checks movement
strain, dash types, DS and speed with unrestricted or bounded intervals, and
similar patterns including reflections. App checks the dock filters, scrolling
and double-click navigation and selection. See [Pattern Searcher](EDITOR_UI.md#pattern-searcher)
for the search rules.

## Editor theme checks

`App.Tests --editor-theme-check` verifies the seven presets and the single custom
palette in English and Chinese. It checks Library, canvas and testplay previews,
skin textures, circle and slider separation, playback isolation, HEX input, cancellation,
confirmation, re-editing and persistence across preset changes. It also covers
older and unknown theme IDs, per-editor isolation, preset text contrast, unchanged
map content and osu! skin selection, and multilingual settings layouts.

On Windows, `FruitsAtelier.App --render-check --editor-theme-render-check` operates
the Appearance selector and colour picker through native pointer input, checks
that title-bar colours change only after confirming custom colours, and captures
all three preview pages, settings and the full editor window under
`artifacts/tests/editor-themes-native`. Add `--osu-configured-skin` to check
the selected skin and its default fallback.

## Video and storyboard playback

`App.Tests --difficulty-media-reuse-native-check <video-path>` uses actual Direct2D
textures and FFmpeg playback with a large shared image and long-duration scene.
It checks repeated same-directory difficulty switches without additional warm
image decodes or uploads, equal-offset video decoder/frame reuse, different-offset
frame selection, Windows path casing, per-difficulty sprites, resource removal,
file-version invalidation and full retirement on project or directory replacement
and Library exit. Supply a video at least two seconds long. Its hidden-window
resource checks do not measure physical presentation latency.

`App.Tests --difficulty-media-continuity-native-check <map.osu>` compares the native
Mapping media region at 72.324 seconds before a same-project switch, through six
deliberately delayed source-publication frames and after completion. Exact pixel
hashes, decode/upload counts and audio metadata must remain unchanged for the
identical target. It writes before/pending/after BMPs and a JSON result under
`artifacts/diff-media-continuity-20261031/real-map`. Supply a map with visible media
at that time; the check reads its resources without modifying the mapset.

`FruitsAtelier.App --render-check --difficulty-audio-continuity-render-check`
exercises the actual Windows host callback with controlled silent audio output.
Paused and playing switches retain transport/load identity and metadata while
pausing playback; an already paused cached switch must not rebuild native output.
Changed file versions reject reuse. Forced replacement also
checks reentrant timer/paint messages and position initialization. macOS compile
checks cover shared and host source; native macOS audio remains a separate check.

`App.Tests --storyboard-source-cache-check` checks scene reuse for ordinary General
value edits, including pending preparation. Widescreen, Events, Variables, source
directories, retirement, line positions and embedded section boundaries still
invalidate the scene; cached output is compared with a full source parse.

`App.Tests --storyboard-presentation-check` verifies that Mapping retains video
while Force background dim suppresses Preview, including pending video frames.
It also delays source publication, image readiness and video readiness independently,
checking complete prior media and stable audio metadata until atomic publication,
including empty target difficulties. It checks visible-editor difficulty preparation,
and delayed pause confirmation before same/different-audio source mutation,
frozen stale-clock snapshots, and canceled, failed or retired pause requests,
blocked editing/navigation/playback/file actions, failure and cancellation, and
Library exit with unsaved changes. Initial project preparation retains its loading
feedback. `FruitsAtelier.App --render-check --library-opening-render-check` captures
pending difficulty preparation and checks input gating and completion in both
languages, window sizes and DPI settings.
Frames with no video viewport, before the video offset, with visuals disabled or
in force-dim testplay retire the decoder. On Windows,
`App.Tests --media-toggle-native-check <video-path>` checks decoder identity across
repeated Mapping/Preview frames, paused seeking through uploaded frame serials,
testplay retirement and restoration, and media disable/reopen with real Direct2D.
Use a video longer than two seconds; the check seeks to one and two seconds.

`Core.Tests --storyboard-check` checks legacy commands, easing endpoints, variable
substitution, looping and trigger-relative animation at arbitrary timestamps.
It includes whitespace-bearing macro names and command values, ordered replacement
oracles, cancellation, differential command compilation, and interval/preload
queries checked against a linear scan. Warm evaluation must avoid sorting allocations.
`Core.Tests --storyboard-compile-performance` compares compilation time and allocations
against the reference algorithm on the same generated command fixture.
For compressed macro storyboards, compare original input with a reference scene
from equivalently expanded input. Check full sampled states, preload order and
scene metadata before comparing performance; incomplete scenes are not valid baselines.
`App.Tests --storyboard-audio-check` checks storyboard samples through the actual
muted WASAPI mixer and music clock, including pause, seek and playback speed.
Audio output remains muted by the harness; do not change system volume.

`App.Tests --storyboard-image-cache-check` also checks cross-scene decoded-image
identity, bounded reuse, changed/deleted/restored files, unavailable-image diagnostics
and an in-flight common image while retiring speculative loads. It uses a controlled decoder to verify
that current-frame requests take priority over queued prefetch, including multiple
required images and repeated preparation without duplicate decoding.
`App.Tests --storyboard-texture-pressure-check` checks a 320 MiB speculative image
set against the native texture budget: only required images upload, deferred
uploads retain redraw requests, and resident textures do not decode again after
CPU-cache eviction. The presentation check covers target-frame-only preparation
for paused/playing seeks and restoration of lookahead during continuous playback.
`FruitsAtelier.App --render-check --storyboard-seek-render-check <map.osu>` opens
the real Windows host with silent audio output and exercises progress-bar click
and drag messages. Supply a map with complete media resources and visible
storyboard images. Reports under `artifacts/tests/storyboard-seek-native` include
input/paint times, decode/upload counts and memory. Each target must publish its
complete storyboard frame.
`App.Tests --storyboard-first-playback <Platter.osu> <output-directory> <seed>`
checks the Wings of Courage storyboard's first s15/4–7 transitions after randomized
forward/backward seeks in a fresh hidden native renderer. Odd seeds add bounded
decoder delays. Reports record target/display images, pending work and cache sizes.

On Windows, use `App.Tests --storyboard-native-pixels <output-directory>` for
native sprite colour/alpha checks. Use `App.Tests --media-native-profile
<difficulty.osu> <report.json> <full-duration-ms>` for a hidden native renderer
profile. Pass the full audio/storyboard duration explicitly, including intros and
outros outside the hit-object range. Reports distinguish UI CPU and allocations
from completed GPU frames, and include memory samples and per-second gaps.
`App.Tests --media-video-corpus <inventory.json> <report.json>` exercises existing
video files through the packaged decoder. The inventory contains a `videos` array
whose entries provide `path` and `format.duration` (a string in seconds).
Local mapsets and media are read-only;
write reports and captures only under ignored `artifacts/`.

Media changes require cold open and warm playback on representative heavy
storyboards, alternating distant forward/backward seeks, and difficulty retirement
while loads are pending. Include storyboard samples, actual hit/miss triggers,
Pass/Fail transitions, alpha/colour/flip/rotation, animation and loop boundaries,
preview triggers absent on a paused seek, actual dispatch followed by historical
backward/forward seeks, and scheduling cancelled before consumption. Exercise
pause and seek immediately before and after a sample timestamp, including zero
output volume, without replacing consumed device-clock checks with scheduling logs.
Include
both widescreen flags, 4:3/16:9/narrow viewports, video start/end fades and
background dim at 0/50/100. Check that opening stays in its loading overlay until
the first image frame is ready, a seek retains the prior complete media frame
while immediately updating audio and the playhead, missing media completes
preparation with a diagnostic, and repeated seeks do not
grow worker queues, decoded-image memory or native textures without bound.

For Mapset Verifier changes, prepare the pinned engine with
`python scripts/Build-MapsetVerifier.py`, then run `App.Tests
--mapset-verifier-check` and `App.Tests --mapset-verifier-engine-check`.
On Windows run `FruitsAtelier.App --render-check --mapset-verifier-render-check`
for native layout and timestamp input. See [Mapset Verifier](MAPSET_VERIFIER.md).
The extracted Windows package check runs the real engine with system runtime
discovery disabled, requires its runtime path/version to match the editor, and
checks the separate source attachment and its checksum. The engine directory
must contain neither a second runtime nor the source archive.
The focused suite also checks the one-second edit debounce, undo/redo, idle frame
behavior and cancellation of reports superseded by newer content.
It covers category status icons, severity filters, compact toolbar alignment,
chevrons, timestamp hand cursors, thumb/track scrolling and pointer-capture release.
The native verifier check exercises scrolling and captures both category views.
Copy checks cover complete group messages, hover cursors, clipboard confirmation,
repeat clicks, fade completion and idle redraws. Severity checks cover exclusive
selection, switching levels and clicking the active level to restore all issues.

`Core.Tests --timing-alignment-check` covers read-only detection, red-line chains,
parent movement, spinner head/tail alignment, positive-duration guards, idempotence
and undo. `App.Tests
--timing-alignment-check` checks the default-off warning, toggling it within an
open workspace, initial difficulty selection,
localized counts, modal input, keep/align choices, undo/redo, project replacement
and one prompt per difficulty per open, including spinner-only offsets. Windows `--render-check
--timing-alignment-render-check` renders and operates the dialog in English and
Chinese at two window sizes and three DPI scales; captures go to
`artifacts/tests/timing-alignment-native`.

`Formats.Tests --export-snap-check` checks preservation of one-millisecond circle
and spinner offsets, unchanged authoring data, cached/idempotent export and
downstream banana/slider RNG agreement. It also checks exact Stream/Stack grid
times and unused timing pruning with slider samples preserved.
The Mapset Verifier interaction suite checks separate object/timing-line fixes,
read-only checking, report refresh and independent undo/redo in English and Chinese.
Kiai checks cover independent effect timing, retained SV and samples, occupied
boundaries and undo/redo. Related-offset prompts cover current-section/all-section
choices, cancellation, direct single-category fixes and one-step undo. Native
captures include title-row fix buttons and these prompts at the tested sizes and DPI scales.
The engine suite also checks fractional Stream/Stack starts and exported circle
offsets. The interaction suite covers read-only snapping reports at both
severities and coincident red/green settings. Core timing alignment tests cover
duplicate precedence, occupied targets and offset safety at a BPM transition.

`App.Tests --break-overlap-check` covers overview Shift-drag additions, Insert
Break Time, both edge-drag directions, merged previews, cancellation and one-step
undo/redo. It also places multiple objects inside a break, drags the resulting
fragments' start/end boundaries, and deletes those objects to check recombination.
Compression-only placements at either end check recovery after deleting the note,
including manual edge drags and preservation of the opposite boundary.
`Core.Tests --break-overlap-check` additionally covers batch and staged deletion,
retained outer boundaries and separation by remaining objects, as well as existing
overlapping Events, chained, contained and duplicate ranges, touching boundaries,
comments, unrelated events and project/export persistence.

## Embedded browser checks

`App.Tests --discussions-check` covers the Discussion tab's Read only / osu! Web
context-menu modes, preference persistence, legacy tab migration, canvas annotation
visibility with retained note-interval bands, and the website's initial Discussion URL,
scoped Canvas annotations, timestamp selection, toolbar command order, input
isolation, address copying, Settings coverage, and green Praise annotations.
Browser lifecycle regressions cover dock collapse, dragging to the left dock,
Timing, Library and full-screen errors, including removal of stale annotation hit targets.
`App.Tests --docking-check` covers the default tab and retained layout.

On Windows, `FruitsAtelier.App --render-check --browser-render-check` renders the
shared toolbar, synchronized copy-feedback fade and Settings in English and Chinese
at compact and wide sizes. Images go to `artifacts/tests/browser/native`.
`FruitsAtelier.App --browser-check <artifact-directory> write` followed by `read`
checks synthetic persistent cookies and localStorage across separate processes.
On the same isolated fixture directory, `clear` followed by `empty` verifies that
the browser clearing API removes those cookies and localStorage across processes.
The `embed` mode checks native child placement, text editing and retained drafts
across hide/show, and owner repaint notifications after hiding, moving and resizing.
These checks use hidden windows without taskbar entries and
isolated fixture profiles. Screenshots are generated from test controls; they do
not capture other desktop windows. They do not log in or submit website content.
The optional `web` mode loads a fixed public beatmap in a separate anonymous profile.

Windows requires an installed WebView2 Runtime for browser checks. macOS requires
native WebKit build validation on macOS, plus manual session persistence and native
view/input checks; a C# compile on Windows does not validate the Objective-C bridge.

## SDKs and builds

`App.Tests --discussions-check` verifies anonymous snapshot transport, shared and
per-difficulty categories, complete replies and review embeds, team badges,
timestamp and wrapped HTTP/HTTPS link navigation, tab overflow, retained scroll, annotation bounds and slider
duration, full long annotations at zero, negative view navigation with nonnegative
editing, relative posting ages and footer alignment, type/status icons, independent
category sorting, cache recovery, offline refresh retention, stalled headers/body
reads, unchanged content and conversion, and retirement of stale requests.
It also covers Markdown emphasis, links, literal code, quotes, extensionless image
transport and caching, pending-image idle frames, invalid-image fallback, shared
post/reply image requests, image navigation and retired image requests.
Interaction checks include object selection from numbered timestamps, destination
difficulty selection, image preview zoom/pan and input isolation, profile links,
hand/text cursor feedback, whole-link hover underlines across wrapped segments,
permalink clipboard hints and expiring confirmation, and body
text selection/copy across formatted text, Unicode, replies and canvas annotations.

`App.Tests --discussion-bounds-check` isolates crowded slider annotations at fractional
canvas heights, including repeated wheel scrolling, nonoverlapping card bounds,
unchanged content and conversion reuse. The native discussion check also scrolls
three long annotations together at each supported test size and DPI.
`App.Tests --discussion-navigation-check` follows retained numbered references
after partial and complete deletion while conversion is pending on both canvases,
then verifies undo, conversion reuse and unchanged authored content.

On Windows, `FruitsAtelier.App.exe --render-check --discussions-render-check`
captures compact and wide discussions, replies, type icons, offline states and
canvas quotes in English and
Chinese at 980×620 and 1440×900 with 96/144/192 DPI under
`artifacts/tests/discussions/native`.
The native check includes Markdown and image cards; pass
`--discussions-image-fixture=<absolute-image-path>` to use a local image fixture
without network access.

`App.Tests --faz-check` also verifies deferred storyboard audio in native and
complete archives, including deleted import sources and imports belonging only
to a later difficulty sharing the resource directory. It checks exported bytes,
unchanged source resources and data-only FAD exports.
It also covers registered audio without a media root and FAD imports into blank
hosts, including ordinary save/reopen after the original source is deleted.

`App.Tests --fad-check` verifies data-only difficulty exports, export with missing
source resources, legacy resource-package imports and local resource conflicts, matching, adding difficulties, native merge choices, undo/redo, Library
rejection and the FAZ export chooser. `FruitsAtelier.App.exe --render-check
--fad-render-check` captures the File menu, difficulty context menu, FAZ choices,
native merge review and Library error in English and Chinese at two window sizes
and 96/144/192 DPI under `artifacts/tests/fad-native`.
FAD import also checks retained collaboration bindings, unassignment notices
for missing dependencies, and import into a project with unrelated stale bindings.
Matching tests cover renamed online difficulties and projects without a resource
directory. Merge tests cover unavailable audio, resource conflicts while review
is open and restoring missing legacy resources for an unchanged difficulty.

The project targets .NET 10 with C# 12. Two `global.json` entry points pin SDK versions:

| Entry point | SDK | Purpose |
| --- | --- | --- |
| Repository root | 10.0.400 | Windows launch scripts and root builds |
| `macOS/` | 10.0.400 | Mac scripts and desktop CI |

Build on Windows from the repository root:

```powershell
dotnet build FruitsAtelier.sln -c Release -p:RestoreLockedMode=true
```

Desktop CI also builds from `macOS/`, which pins the same SDK:

```powershell
cd macOS
dotnet build ../FruitsAtelier.sln -c Release -p:RestoreLockedMode=true
```

See [Running on macOS](MACOS.md) for launch and packaging. Project files and `packages.lock.json` pin package versions; NuGet caches packages in `artifacts/packages`.

`App.Tests --droplet-defaults-check` verifies global Droplet Settings and Inspector
mode persistence, new-project initialization, the Legacy and Pen modes after
reloading preferences, and preservation of existing project values. Legacy single-
and multi-difficulty projects and imported maps exercise compatible drawing defaults,
explicit randomization, cancellation, undo/redo, persistence and exported output.

`App.Tests --legacy-droplet-modes-check` checks Legacy-only and mixed FSlider
selection, explicit overrides and Follow map, atomic undo/redo, single- and
multi-difficulty persistence, conversion to FSlider, subsequent default/strength/seed
changes, cached export equivalence and NM/HR exported tiny droplets.
Native `--render-check --legacy-droplet-modes-render-check` operates
the Inspector dropdown in English and Chinese at two sizes and three DPI scales;
captures go to `artifacts/tests/legacy-droplet-modes/native`.

Focused Core, Formats and App test commands catch test exceptions, print them to standard error and
return exit code 1. The full suite records failures per test and continues through
the remaining cases. Capture both output streams when retaining test logs.

### Windows sandbox permissions

`App.Tests --window-preferences-check` checks canvas switch persistence, settings
compatibility, window preference serialization, per-difficulty GS/DS, grid level,
Anchor Snap and beat-snap restoration, and temporary beat-grid isolation. It also
checks that snap slider movement defers saving until release and that Hitsounding
locks, mutes and view controls save locally per difficulty. Settings application
checks compare every serialized preference after an unrelated change and reload,
including canvas controls, locks, docking, window state and legacy Songs paths,
and verify cancellation and failed-save isolation in English and Chinese. On Windows,
`FruitsAtelier.App.exe --render-check --window-preferences-render-check` launches
native windows and checks normal/maximized restoration after minimized and
fullscreen states, setup isolation and work-area clamping.

Before running checks from a restricted agent sandbox, inspect the selected
command's access requirements. Run Windows `dotnet build`, the full App regression
suite, tests that write system temporary directories or application-data settings,
and native window checks with the required execution permissions from the start.
Do not first run these commands with workspace-only access to discover a known
permission failure. Other focused checks may use the sandbox when their required
paths and services are accessible.

The installed .NET SDK may need Service Control Manager access during build setup;
denied access can produce a failed build with no compiler errors. Existing App
regressions also use system temporary directories and application-data settings,
so workspace-only write access can cause `UnauthorizedAccessException` failures.
Native window checks require access to the desktop session.

If a build or test fails at one of these permission boundaries, rerun it with the
required execution permissions before classifying it as a code regression. Keep
logs and generated validation artifacts under `artifacts/` and retain the checks'
existing settings isolation and cleanup.

Windows distribution uses the self-contained ZIP and extracted-executable check described in [Windows releases](RELEASING.md). Desktop CI checks packaging before a version is tagged; the tag workflow reuses successful desktop regression for identical source content when available and always builds and checks its own package. See [CI validation and reuse](RELEASING.md#ci-validation-and-reuse) for fallback and forced-validation behavior.

`App.Tests --library-updates-check` uses a simulated public website and real
linked difficulties to check visible cards and two preloaded rows, request spacing,
cancellation of stalled requests on scroll, local-only and mixed sets,
independent progress with a blocked catalog writer, page reader or website,
HTTP backoff, countdown and recovery across F5, cancellation and hidden
controls when checks are disabled, resumption after re-enabling checks,
spinner continuity across pointer presses and tab switches, matched states,
checks before catalog startup completes, cache reuse
across tabs and local refreshes, detail action styling, per-set checks, F5,
confirmation, stale files, selected downloads, backup and conflict review on open.
It also opens a linked difficulty from All songs, checks the restored card and
detail rows on return, verifies two-line alignment and exercises cancellation
and confirmation of a single locally modified file from the context menu.

`App.Tests --library-search-check` compares indexed substring searches with the
independent catalog scan, including Unicode normalization, multiword and literal
punctuation queries, exact collection membership, metadata updates/deletions, and
publication after superseded input. The incremental Library suite includes it.
`App.Tests --library-search-profile <workspace-copy> <songs-root>` reports query
and initial page preparation time and managed allocations against a catalog copy.

`App.Tests --library-organization-check` checks field sorting, collapsed group
paging, historical source-file dates, collection creation/rename/removal, membership drafts,
restart restoration, content isolation web-link click isolation, compact default-collapsed groups, cached reordering and successful-open visit recording in English
and Chinese at compact and wide sizes. It also checks favourites and source set
deletion, including filtered difficulty counts, cancellation, changed files,
new project associations, recycling failures and scoped index refresh. It checks
immediate difficulty rows on selection, local read-ahead and refresh across a
64-row page boundary.
`FruitsAtelier.App.exe --render-check --library-organization-render-check` opens
native windows and captures grouping, sorting, collection membership, recent
visits and the source deletion prompt at 980×620 and 1440×900 with 96/144/192 DPI in both languages under
`artifacts/tests/library-organization-native`.

`App.Tests --my-maps-check` checks exact case-sensitive mapper filtering, multiple
usernames, mixed-mapper sets, native project difficulties, persisted and cancelled
Settings drafts, and disabling/re-enabling standard scanning without source changes.
The library organization native render check also captures My Maps, the missing-name
prompt and General library preferences in English and Chinese at both window sizes.

`App.Tests --library-persistent-cache-check` verifies cached startup while a database
writer blocks reconciliation, first-frame cards and difficulty rows with the startup
worker held, cross-restart star reuse with a locked source file,
retained stars during scans, changed-source invalidation, damaged-cache fallback,
My Maps project covers and Windows thumbnail reuse without rereading the original.
Fixtures are isolated under `artifacts/tests`. The incremental Library check also
runs this suite. The native Library organization check captures the first frame
after restarting with a saved expanded group in both languages, window sizes and
all three DPI values.

`App.Tests --library-category-cache-check` verifies independent membership, search,
sort and disk caches for all four tabs, two FA Collections and two osu! Collections
with matching names. It holds an uncached destination query to check that the
previous cards and details remain visible and read-only until the new page
is ready. With the database startup worker held after restart, it
switches through every cached view, reorders osu! Collections, and verifies that
neither memory nor disk caches are reused for another identity. The incremental
Library suite includes this check. Native Library checks also capture switching
the four tabs and FA/osu! Collections after restart in both languages.
The category cache check also verifies visit-order refresh while the editor is
open and double-click identity when a background refresh moves the clicked card.

For an optional read-only startup comparison against the configured Library, run
`App.Tests --library-startup-profile`. It copies the SQLite catalog and view
preferences into `artifacts/tests`, reads source project metadata without saving
it, and compares query construction with cached-page restoration using
RecordingCanvas. It also creates isolated preview files for the four tabs and
all configured FA/osu! Collections. The report excludes native drawing and image decoding.

### Asynchronous fixture cleanup

Before deleting a Library fixture or replacing its `EditorView`, stop file
monitoring and call `CompleteLibraryCacheWrites()` on each view that used it.
`CloseLibrary()` alone does not wait for background preview-cache writes.
Deleting the root while a writer owns `library-preview-*.json.*.tmp` can fail
with a Windows sharing violation. Likewise, wait for gallery I/O to complete
before polling its archive contents; repeated reads can block atomic replacement
on Windows. Wait for the owning operation rather than adding a fixed delay or
ignoring cleanup failures.

### macOS resource fixture paths

Tests that open or import maps, create workspaces, or copy resources through
workspace/resource path validation must create their macOS fixtures beneath `/private/tmp`:

```csharp
string root = Path.Combine(OperatingSystem.IsMacOS() ? "/private/tmp" : Path.GetTempPath(),
    "atelier-fixture-" + Guid.NewGuid().ToString("N"));
```

On macOS, `Path.GetTempPath()` can return a path beneath `/var/folders`; `/var`
is a symbolic link to `/private/var`. Resource validation rejects symbolic links
in any ancestor, so these fixtures can fail with `Resource paths cannot pass
through symbolic links: /var` even when the test created ordinary files.
`Path.GetFullPath()` does not resolve that link.

When this diagnostic occurs in a regression, check the fixture's complete path
and move its root to `/private/tmp`, following the Library and external-resource
tests. Keep the symbolic-link rejection in production code and its security
tests. Plain serialization tests that do not enter resource validation can keep
using the system temporary directory. Use a unique directory per fixture and
retain cleanup in `finally`. Run the affected suite and the macOS Desktop
regression on the final revision before release; a Windows pass does not verify
macOS path behavior.

Shared editor fixtures must pump both synchronization and `LibraryOpening` to
completion before editing or switching the loaded difficulty. Synchronization can
finish before the initial media frame is ready. Library fixtures must also pump
`LibraryLoading` and complete cache writes before deleting their directories.

## Automated regressions

`Formats.Tests --stable-droplets-check` covers the BUNASYNERGY!!! Overdose slider
at 01:32:782 with its original Legacy geometry and retained FSlider authoring data.
Golden stable tick/tiny times verify six droplets and eleven tiny droplets in the
native slider, including both three-tiny intervals. FSlider counts and times are
also checked against an independent calculation from the emitted SV and length.
NM/HR compensation, downstream RNG, cold/warm
exports, mode changes, undo/redo and project reopening are checked together.

App integration output includes each test's elapsed time and the total suite duration.
Library fixtures wait for loading and their expected results instead of rendering a
minimum number of frames; complete cache writes before replacing or deleting a fixture.
Audio-project creation covers every pair of language, Library/editor entry point,
export mode and audio format using twelve cases. Section synchronization runs the
multi-megabyte Events payload once in English and uses smaller multi-page payloads
for the same navigation and merge assertions in every other supported language.

`Core.Tests --pattern-search-check` covers DS and speed, exact and ranged intervals, tempo
boundaries, movement context, one-beat limits, long references, mirror tolerances
and curved or repeated sliders. `App.Tests --pattern-search-check` checks the
dock, aligned rows, sort and unit menus, numeric input, scrolling, double-click
navigation and selection, edit and undo refresh, and reference lifetime in English
and Chinese.

`Core.Tests --pattern-placement-check` checks beat-relative placement, optional
horizontal speed preservation, bounds, stream/stack data, destination droplet
settings, saved AR, hyperdash starts and deterministic previews. `Formats.Tests --pattern-gallery-check`
checks snapshot isolation, AR-preserving `.fpt` round trips, rename/delete persistence,
validation and atomic gallery writes, folder migration, copy/move identity isolation,
folder merges/deletion, Default preservation, version 4 folder packages and import collisions.
`App.Tests --pattern-clipboard-check` checks visible Base64 text round trips, malformed
input, a 100-character budget for short mixed and 20-fruit fixtures, archive-text compatibility,
cross-language decoding, cross-editor matching, beat-relative playhead insertion, complete selection,
undo/redo and import of unknown patterns in English and Chinese.

`App.Tests --pattern-gallery-check` checks gallery input, placement choices/cancellation,
drop/undo, context rename/delete, fixed card sizes during dock resizing,
preview alignment, saved-AR spacing, canvas scroll-direction settings, scrollbar position,
Alt-wheel zoom limits and preview reuse,
Library-style search, multi-tag filtering, tag creation/colour/name edits and persistence,
detail-page editing, single/multiple-object context capture and source navigation while retaining unsaved maps.
It also checks range selection across offscreen cards, category switching and merging,
cross-folder clipboard shortcuts, Move to submenus with scrolling and multi-selection,
single/multiple-card category dragging, preview-title rename, selection-only context exports,
external FPT drops and the new/existing-folder import submenu,
conditional folder menus, folder rename/deletion with keep/delete/cancel choices,
import destinations, 50% minimum card zoom, two-column maximum sizing and geometry reuse.
`FruitsAtelier.App.exe --render-check --pattern-gallery-render-check` checks the
grid, large scrolling preview, naming/rename dialogs, context deletion, placement menu,
drag/drop and editing banner in
English and Chinese at compact/wide sizes and 96/144 DPI, including warm raster
cache reuse, the Category sidebar and divider, folder selection/merge/import menus,
50% cards, enlarged cards filling two columns in a wide dock, Move to submenus,
and nonempty folder deletion confirmations.
Gallery popup occlusion checks cover timeline resize cursors, hover feedback and
drag gestures; timeline layout checks retain normal resizing outside the popup.
Captures are written under `artifacts/tests/pattern-gallery-native`.

`App.Tests --new-difficulty-check` checks independent complete copies, named
creation, template settings persistence, blank creation, cancellation and empty
name validation, plus template creation/editing/deletion, invalid values and
the Library management entry point in English and Chinese at compact and
standard window sizes. Icon selection, restart persistence and preservation
when applying general settings are included.
Source dropdown checks cover disabled controls, scrolling, mouse and keyboard
selection, and HP/CS/AR/OD layout and tab navigation.
Template sorting checks cover upward/downward and cross-page dragging, save and
restart, cancellation and capture loss, and matching creation-dropdown order.
`FruitsAtelier.App.exe --render-check --new-difficulty-render-check` checks the
native creation dialog and both tabs at two sizes and three DPI values, with
captures under `artifacts/tests/new-difficulty-native`.

`App.Tests --map-import-settings-check` checks General import preferences, saved
defaults, cancelled drafts, remembered Keep/Convert choices and the 95% automatic
FA decision threshold. Uncertain suspected maps still require a source choice.

`Formats.Tests --slider-import-policy-check` checks ordinary import modes, confirmed
compensation, source detection with head/tail-only sliders excluded from its denominator,
curved nonmatching evidence, retained L/B/P/C paths in mixed selections and after
banana shower edits, one to three traversals, repeated refreshes, conversion, mode toggles,
project persistence and undo against exported playback. `App.Tests --slider-batch-check`
checks localized source confirmation, Global import defaults, Ctrl+D, conversion,
cancellation, original Catch path display and existing-workspace isolation.
`FruitsAtelier.App.exe --render-check --osu-canvas-render-check --slider-import-render-check`
checks source/representation prompts and Droplet Settings in English/Chinese at two
window sizes and 96/144/192 DPI, including the original ordinary Legacy Catch path.
Captures are stored under `artifacts/tests/osu-canvas-native/import-*`.


`App.Tests --osu-link-check` verifies encoded timestamps, sequential combo
selection, source-object roundtrips, playback pausing, content isolation,
non-editor notifications, URI preservation, loop rejection, named-pipe activation,
registered-application discovery, icon and path rows, confirmation, the clear-binding action, the single fallback selector and
required setup after a system association. It
also runs the time-jump and settings layout regressions. Windows-specific routing
checks use isolated preferences and do not
change the OSU protocol association or launch an osu! client.
`FruitsAtelier.App.exe --render-check --osu-link-render-check` checks native
settings actions, notifications and activation during painting without timer messages in English and Chinese at two
window sizes and 96/144/192 DPI. Captures are stored under
`artifacts/tests/osu-links/native`; protocol actions use test callbacks.

`Formats.Tests --collaboration-check` checks same-project reference graphs,
half-open adjacent ranges, the inclusive final End, source edits/deletions, replacement of section red timing,
fractional beat-grid precision, boundary sample inheritance, repeated sliders,
FSliders, streams, banana showers, custom
samples, target STR precedence, cross-folder sample conflicts, project schemas
and undo/redo, bookmark section generation, unassigned section persistence and
strict overlap validation, complete slider/spinner section containment, optional
start-time ownership across adjacent sections, exclusion
reports, per-object SV across different BPM/base SV, section sample transitions
without source SV-only lines, and optional same-position target hitsound
preservation. Legacy path tests cover opposite difficulty defaults, blank targets
without an import policy, repeated sync, project reload and unrelated edits.
Mixed-mode tests check NM and HR tiny droplet positions on immediate export,
including sliders after the synchronized sections.
Repeated synchronization and moved/deleted source red points check
that section replacement never accumulates timing lines.
`App.Tests --collaboration-check` checks the dockable panel, active-difficulty
configuration, reverse references, osu! timestamps, integer milliseconds,
clipboard input, CSV round trips, invalid imports, undo and redo,
manual synchronization, resync from the exclusion report and
automatic AiMod refresh after sync.
It also checks grouped incoming ranges, reverse synchronization, cleanup and lock
undo, saved locks and 30% pink overlays confined to the canvas playfield. The
Formats collaboration suite checks reverse timing and metadata, disjoint-range
replacement, locked insertions/deletions/moves and lock schemas. The canvas feedback
performance benchmark compares the same mixed fixture with section locks off/on.
On Windows, `FruitsAtelier.App.exe --render-check --collaboration-render-check`
checks native panel input and synchronization in English and Chinese at two
window sizes and 96/144/192 DPI. Captures are written under
`artifacts/tests/collaboration/native`.
`Formats.Tests --collaboration-map-check <difficulty.catchdiff>` reads a saved
workspace manifest and its documents directly to check that difficulty's manual
references without opening a recovery session or changing source files.

`App.Tests --dirty-exit-check` verifies Save / Discard / Cancel on leaving a linked
project, read-only background checks while dirty, and uninterrupted object placement
when an external conflict is detected.

`Formats.Tests --semantic-sync-check` runs the synchronization regressions, including
playable slider equivalence, position tolerance, independent SV capture and
normalized timing choices. `FruitsAtelier.App.exe --render-check
--semantic-sync-render-check` exercises the English and Chinese break, timing and playable-object tables at
two window sizes and captures unresolved/resolved cells under
`artifacts/tests/semantic-sync-native`.

`App.Tests --simplified-sync-check` verifies mode selection, modal input isolation,
metadata/NC one-click resolution, mixed local geometry and external metadata,
choice preservation when switching modes, gameplay-affecting difficulty changes
with retained local sliders or external additions, explicit confirmation of red
timing edits and additions/deletions, automatic green-only sound changes,
and responsive Library navigation after cancelling with media preparation or
hidden slider import prompts pending.
It runs English and Chinese at compact and wide sizes. Native synchronization
checks capture the mode prompt as well as the detailed review and operate both
choices in the simplified red timing table.

`App.Tests --sync-details-check` also checks break start/end/duration columns,
aligned additions, changed-cell highlighting, independent break choices and
storyboard command preservation at both window sizes in English and Chinese.
It also checks neutral unchanged background borders and row clicks on break
start, end and duration cells, including switching a resolved choice, row-only
outlines and applying mixed FA/osu! break choices.
`Formats.Tests --break-sync-check` focuses on mixed break/event resolution,
additions/deletions, native and baseline-free comparisons, restart retention and
later edits, alongside the break writeback and save-rewrite regressions.

`Formats.Tests --fa-only-check` checks default compatibility, per-difficulty persistence, source exclusion, portable snapshots, individual saves, stale export rejection, source-change and deletion-failure isolation, and reenabling generation. `App.Tests --fa-only-check` checks new-difficulty defaults and FA-only selection, Song Setup dock and modal controls, keep/delete/cancel choices, independent policies and restart in English and Chinese at two sizes. It also covers marking missing difficulties from an inactive tab and during save or export, pending edits, undo and returning files. Native synchronization checks capture the creation choice, FA Settings, file-removal confirmation and missing-file dialog.

`Formats.Tests --full-sync-check` runs the focused connection-retention and version-history checks. `App.Tests --full-sync-check` checks full-sync confirmation and cancellation without writes, backup failure isolation, unchanged Stream retention, external object replacement, the named working snapshot, direct recovery, expired recovery points, undo and project isolation in English and Chinese at two window sizes. It also runs the synchronization and version-history UI regressions. Native synchronization rendering captures the full-sync confirmation. `Formats.Tests --semantic-sync-check` additionally verifies complete stream retention, edited/deleted/ambiguous stream rejection, external timing changes and project round trips.

`App.Tests --sync-details-check` checks playable event matching, position tolerance,
insertions and per-property unresolved/resolved colours.

`App.Tests --faz-check` checks portable project modes, native roundtrips, exact
identity/metadata matching, complete-folder coverage, resource isolation, ownership,
repeated imports, automatic file registration, archive validation and modal entry points.
`App.Tests --project-deletion-check` checks recycling failures, backup retention,
complete project/history/resource restoration and native system recycling. The native
fixture is left in the system Recycle Bin / Trash for restore verification.
`FruitsAtelier.App.exe --render-check
--faz-render-check` checks the native import dialog in English and Chinese at two
window sizes and DPI levels, including project-card selection and pagination,
saving captures under `artifacts/tests/faz-native`.

`App.Tests --difficulty-save-check` covers six-difficulty local and linked saves,
unchanged file timestamps, navigation and edits during saving, per-difficulty undo,
compressed history reconstruction and interrupted publication recovery.
`Core.Tests --deferred-history-check` checks deferred retention, idle cancellation,
new requests during maintenance, referenced rounds, unreadable references, pending
recovery and history compression. `App.Tests --storage-check` exercises the idle
scheduler and Settings controls in English and Chinese.
`App.Tests --history-maintenance-check` checks synchronization of a new difficulty
over the history limit and processing of queued retention in the idle Library.
`App.Tests --history-save-performance <artifact-directory>` measures save dispatch
and completion after adding a difficulty and after editing one, with six starting
difficulties, 2,500 unrelated references and more than 100 history rounds. It checks
the persisted authoring contents and writes timings to the specified directory.

`App.Tests --difficulty-save-performance` compares complete and single-difficulty
publication on identical one- and six-difficulty fixtures, including repeated
imported sliders. It reports CPU-thread allocations and elapsed storage work to
`artifacts/tests/difficulty-save-performance`; it does not measure native FPS.

`App.Tests --osu-canvas-check` verifies standard geometry, source-identity picking,
stacking, approach/disappearance, native editing, slider representation boundaries,
stable grid and anchor gestures, horizontal canvas overscan, independent DS,
undo and navigation. It also reports warm rendering and pointer
CPU/allocation measurements on a 10,000-circle fixture; its recording canvas
excludes native GPU rendering. `Formats.Tests --osu-model-check` verifies Mode=0
import/Catch export, coordinates and project compatibility, both slider conversion
directions, Legacy droplet effects, timing changes, failure atomicity and undo.

`App.Tests --canvas-feedback-check` covers cross-canvas hitsounds/NC/sample banks,
rotation shortcuts, live preview, cancellation, single-step undo and dialog dragging,
standalone fruit times and slider endpoints in mixed selections across BPM and
SV changes, export read-back, curve constraints and rollback, two-dimensional
Stream conversion, placement movement connections and Timing range navigation.
Native `--render-check --osu-canvas-render-check --canvas-feedback-render-check`
captures the rotation preview, moved dialog, Catch preview and Stream dialog,
their results and inherited Timing Audio
entry in both languages, two window sizes and three DPI settings under
`artifacts/tests/osu-canvas-native/feedback`.

`App.Tests --rotation-preview-performance` measures cold input plus paint and warm
pointer/paint median and p95 for both canvases on a mixed 3,000-note fixture. It
also reports allocation and verifies cancellation restores the document. Its
recording canvas excludes native GPU rendering.

`App.Tests --legacy-droplet-worker-check` verifies responsive submission, prepared
export publication, failure rollback, save blocking, cancellation, undo/redo and
rejection of stale content or history transactions.
Dragging and deleting Legacy sliders also cover maps with remaining sliders beyond
the saved workspace duration, including undo/redo, project saves and export.
It also checks that the first note placement and deletion finish without a
progress dialog. `App.Tests --legacy-edit-map <difficulty.catchdiff>` runs this
first-edit check against a saved document in memory without writing its source.

`FruitsAtelier.App.exe --render-check --osu-canvas-render-check` exercises the
native Direct2D renderer in English/Chinese at two sizes and three DPI values,
using skin and geometric fallback rendering. Captures are written to
`artifacts/tests/osu-canvas-native`.
Add `--osu-configured-skin` to inspect the configured selected/default skin paths
without changing saved preferences.
Add `--slider-display-render-check` to the osu canvas native check for original
and processed Legacy paths with the Inspector open, in English/Chinese at both
window sizes and 96/144/192 DPI. The shared osu canvas suite verifies both effect
modes, narrow panels, warm cache reuse and unchanged content/export during switches.
Use `--osu-skin-folder=/path/to/skin` and `--osu-default-skin=/path/to/default.osk`
to keep those fixtures independent of concurrent preference changes.

Add `--osu-image-cache-check --osu-configured-skin` to run the native texture
residency regression. It warms a scene with multiple combo colours and requires
zero additional image decodes during repeated static and playback rendering.
The CPU timing report is written to `artifacts/tests/osu-canvas-native/image-residency.txt`.

Add `--osu-map-folder=/path/to/beatmap-set` to load each `.osu` file and capture
both canvases at the slider with the most control points. The check verifies a
complete Catch conversion, the requested seek position and unchanged content.
`Formats.Tests --import-roundtrip /path/to/map.osu` verifies an external map's
project and Catch export without writing its source. `--import-set-roundtrip`
accepts a folder and verifies the complete multi-difficulty project.
`--xnor-timing-check` and `--large-imported-path-check` exercise the synthetic
legacy edge cases and compact project storage without external fixtures.

`--osu-performance-map=/path/to/map.osu` with the native canvas check measures
pointer movement, seeking, zoom and continuous playback in both canvases at
168 DPI. It reports CPU and submission frame percentiles, process working-set
peak, private memory, managed memory and cumulative allocations in
`artifacts/tests/dense-map-performance.json`. Skin arguments apply to this check.
Each phase also records total and current-thread allocations, GC collection
counts, process CPU time and elapsed time; the report identifies the GPU adapter.
Native frame times include CPU submission and DXGI Present, excluding GPU
completion and physical display latency. Phase allocations include diagnostic
collection overhead and background workers.
Use `--osu-performance-time=50836` to select a specific millisecond position;
otherwise the check starts at the slider with the most control points. Continuous
playback covers twenty seconds and reports the maximum as well as percentiles.
Audio samples are not sent to a hardware device. Cumulative allocations are not
simultaneous memory usage. The check waits for background star ratings before
sampling interactive frames. `App.Tests --map-performance` additionally reports
conversion and individual drawing phases with a recording canvas, excluding GPU
work. `Core.Tests --packed-slider-points-check`, `--hitsound-snapshot-check` and
`--imported-geometry-memo-check` verify lossless storage, snapshot isolation,
sample resolution and derived-cache invalidation.

`App.Tests --library-incremental-check` verifies scoped source scans, cached cards
remaining openable during refresh, standard-source protection and background
database locks. `App.Tests --benchmark-library-loading` creates 10,000 synthetic
standard/Catch difficulties in 1,000 sets under `artifacts/`, then measures cold and
warm scans, cached startup, query construction and a single-directory update.
Its report excludes native rendering, media and real library filesystem variance.

`Core.Tests --aimod-check` and `App.Tests --aimod-check` cover AiMod rules,
resource checks, read-only navigation, localization, Ctrl+Shift+A, table column
resizing/reordering, selection/copy and dock attachment.
`App.Tests --aimod-navigation-check` isolates retained-report navigation after
partial and complete target deletion, undo, mouse timestamp clicks and Enter on
both canvases in English and Chinese. It covers fruits, FSliders, Legacy sliders,
banana showers, findings without object targets and slider draft cancellation.
It also checks that operation-error dismissal drops missing selection targets
while preserving valid selection, content and file operations.
Audio-length regressions cover playback-duration reuse, delayed loading, reloads
and the 80 percent boundary without rechecking on playback-position updates. Run
`Core.Tests --aimod-twin-bloom <path.osu>` against the matching local Twin Bloom
fixture to compare stable screenshot findings and category/severity totals.
`Core.Tests --aimod-ethanol <path.osu>` checks the Ethanol difficulty
`Usok ng Sigarilyo at Amoy ng Ethanol.` against stable's messages, timestamps,
category totals and overlapping source-object pairs.
`FruitsAtelier.App.exe --render-check --aimod-render-check` checks the native
dock panels and continuous scrolling at multiple sizes and DPI values and captures English/Chinese reports
under `artifacts/tests/aimod-native`.
It includes mouse and Enter navigation after deleting a retained report's objects.
`FruitsAtelier.App.exe --render-check --paint-recovery-check` exercises native
renderer recovery, including a missing selection target, error dismissal and
resumed file operations without changing document content.
`App.Tests --verifier-navigation-check` checks retained timestamps after deletion,
undo, cross-difficulty navigation and rejection of retired difficulty targets on
both canvases in English and Chinese.

`App.Tests --group-drag-boundary-check` checks fractional fruit selections dragged
to either playfield edge, preserving conversion, export, relative spacing,
undo/redo and cancellation.

`App.Tests --inspector-panels-check` covers exported Inspector metrics including
tiny droplets, base-SV normalization across BPM changes, immediate randomization edits,
undo, numeric validation, horizontal overflow and Song Setup category buttons.
The checks include mixed-mode selection, mode overrides, correction retention and
reset, and undo/redo. `Core.Tests --droplet-modes-check` checks mixed modes, cache
invalidation, schema 25/26 roundtrips, and v7/v14 NM/HR export.
Native docking checks capture Inspector and Droplet Settings at both sizes and
all three DPI values.


`App.Tests --pattern-notes-check` verifies nonmodal pattern conversion and editing,
selection changes, immediate edits and splitting, undo, independent notes input, and project and
workspace notes roundtrips. Native docking checks also capture these panels.

`App.Tests --docking-check` exercises cross-side moves, tab groups, cancellation,
live tab ordering, symmetric dock resizing, Layout and context-menu panel management,
and independent Mapping/Timing layouts in English and Chinese,
including settings-file roundtrips, restart restoration and invalid layout entries,
alongside the existing sidebar rendering and seeking checks.
The docking check also compares strain-graph wheel navigation with the canvas
across snap divisions, reverse scrolling, fractional notches, editing profiles and
playback states in both dock positions. It checks bookmark colours and line-only
rendering even when bookmark intervals are enabled.
Add `--strain-graph-render-check` to the native docking command to focus on
strain-graph bookmarks, wheel navigation and content isolation across both
languages, window sizes and DPI scales.

`FruitsAtelier.App.exe --render-check --docking-render-check` runs the native
Direct2D gestures at two window sizes and three DPI values. Screenshots are
written under `artifacts/tests/docking-native`.

`FruitsAtelier.App.exe --render-check --dpi-render-check` checks window client
scaling at the 2520 × 1575 reference window, 3840 × 2160, 2560 × 1440,
1920 × 1080 and 1920 × 1200. The reference must retain 175% rendering. It injects
96/120/144/168/192/240 DPI notifications, compares native menu pixels at equal
client dimensions, and exercises button clicks, slider dragging, wheel input
and non-client frame sizing in English and Chinese. Captures and results are
written to `artifacts/tests/dpi-native`. These checks use real Direct2D rendering
with simulated DPI notifications; they do not change Windows display settings.

`App.Tests --object-snap-check` verifies global preference defaults, isolation from legacy
per-difficulty settings, Settings Apply, difficulty switching and restart persistence,
and full-beat search ranges across BPM changes
and independently of meter, bidirectional fruit and slider-start placement, exact X priority over Grid
and Distance Snap, undo, hover isolation, default preferences and Apply/Cancel.
Whole-object checks sweep horizontally in both directions with DS, object and
collinear candidates, with Grid Snap on/off, and verify ordering, export,
cancellation and one-step undo/redo. Legacy Slider checks cover fractional snap
targets, mixed selections at both edges and playback line hit testing.
Keyboard checks verify the guide at exact
horizontal alignment, one-unit steps, selection exclusion and guide dismissal.
On Windows, `FruitsAtelier.App.exe --render-check --object-snap-render-check`
checks placement, dragging, keyboard alignment and configuration in English and
Chinese at two window sizes and three DPI settings, saving captures under
`artifacts/tests/object-snap-native`.

`App.Tests --acknowledgements-check` verifies English-only consent, disabled
confirmation, cancellation, scrolling, startup blocking, persistent notice
revisions and failed saves, alongside first-time setup. On Windows,
`FruitsAtelier.App.exe --render-check --acknowledgements-render-check` captures
the unchecked, scrolled and checked dialog at three sizes and DPI settings under
`artifacts/tests/acknowledgements-native` without changing personal consent.
It also checks that Confirm presents the destination frame synchronously for
both setup and editor paths, including low-latency and fullscreen preferences.

`App.Tests --library-opening-check` verifies that opening a library project while
the workspace gate is held leaves rendering responsive, blocks duplicate opens
and competing operations, publishes once, retains the document on failure, and
retires results after a project replacement. It also checks direct difficulty-row
opening, exact difficulty selection for saved projects and source imports, and
selection after synchronization adds a new source difficulty. Source imports with
sliders must activate the clicked difficulty before import preparation starts and
retain it after preparation completes.

`App.Tests --mapping-canvas-check` verifies zoom-independent background bounds,
independent dim drafts and persistence, image-drop replacement confirmation,
filename collisions, retained images, undo/redo and project/export references.
It also checks local maps after reopening, X-axis grid colour/opacity drafts,
reset and persistence, unchanged horizontal lines, the canvas dim control’s
fade timing, pointer capture, preference saving and zoom-independent bounds,
and settings layouts and testplay background controls. On Windows, run `FruitsAtelier.App.exe --render-check
--mapping-canvas-render-check` for native background caching, settings and
replacement-dialog screenshots under `artifacts/tests/mapping-canvas-native`.
The native check also verifies background pixels across repeated preview toggles
and window sizes, including image dimensions that expose crop-rounding errors.

`App.Tests --timeline-range-check` compares indexed marker visibility and banana
segment clipping with full scans, checks tied ordering, overlapping long objects,
snapshot replacement and draft tail updates, and runs selection, pattern and undo
regressions. It prints cold index setup and warm query CPU/allocation measurements
for a synthetic 100,000-marker timeline; these exclude rendering and audio latency.

`App.Tests --object-timeline-check` checks Stream/Stack fruit markers, combo
numbering, internal NC, grouped movement/deletion, persistence, export and undo.
On Windows, `FruitsAtelier.App.exe --render-check --object-timeline-render-check`
runs the focused native checks and writes screenshots and CPU/allocation samples
under `artifacts/tests/object-timeline-native` at 96, 144 and 192 DPI.

Test projects are console programs run with `dotnet run`. Format-export quantization and read-back diagnostic checks iterate over every available language, verifying messages and parameters against localization tables rather than assuming the default UI language. Repeat-count checks verify preserved edge samples and silent default assignment to new edges in every language.

After building the solution, run on Windows from the repository root:

```powershell
foreach ($suite in @('Core', 'Gameplay', 'App', 'Skinning', 'SkinArchive')) {
    dotnet run --no-build --project "tests/FruitsAtelier.$suite.Tests" -c Release
    if ($LASTEXITCODE -ne 0) { throw "$suite tests failed" }
}
dotnet run --no-build --project tests/FruitsAtelier.Formats.Tests -c Release -- --skip-external-fixtures
```

Run on Mac from the repository root:

```bash
bash scripts/Test-Mac.sh                      # Shared regressions and Mac input/audio checks
bash scripts/Test-Mac.sh --skip-device-tests  # Shared regressions, Mac key mapping and offline PCM; skips native device checks
bash scripts/Test-Mac.sh --native-only        # Mac input/audio checks only
```

[Desktop regression](../.github/workflows/desktop.yml) runs on pushes and PRs: Windows builds the solution and runs shared regressions and Windows package checks. macOS CI is disabled; a successful CI run does not certify macOS compatibility. Results are available in [GitHub Actions](https://github.com/frankhjwx/FruitsAtelier/actions).

## Library scale benchmark

The opt-in `App.Tests --performance-scheduling` benchmark measures Timing frames
and Stream setup with synthetic data. `Formats.Tests --benchmark-sv-edits` measures
ordinary edits with an SV override and compares every export against uncached NM/HR
output. `App.Tests --sv-performance` measures SV/DPB draft input and Apply validation.
`App.Tests --sv-check` checks base SV compensation at Legacy heads, unused extreme
timing, FSlider generation, droplet and repeat timing at millisecond boundaries,
NM/HR playback, cache equivalence, persistence and undo.
Run the same fixtures and build configuration before and after an optimization;
capture console JSON in `artifacts/`. These are CPU/allocation measurements, not GPU
presentation or physical input latency.

Recovery compression can be measured against an existing project's history directory:

```powershell
dotnet run --no-build --project tests/FruitsAtelier.Core.Tests -c Release -- --benchmark-history <workspace/.sync-history/project-id>
```

The source remains read-only. The benchmark writes compressed payloads and its report
under `artifacts/history-compression`, verifies byte-for-byte decompression, and counts
every source file in the before/after totals. Identical payloads are measured once to
avoid repeating CPU work; their compressed sizes are counted for every occurrence.
This does not measure per-write latency or apply deduplication to actual backups.

Run the opt-in benchmark from the repository root after building:

```powershell
dotnet run --no-build --project tests/FruitsAtelier.App.Tests -c Release -- --benchmark-library
```

It creates 500,000 synthetic map records in distinct sets under `artifacts/library-scale/`, checks random SQL pages and the last set, and exercises 100 scrollbar jumps over 2,000 UI frames. `artifacts/library-scale/benchmark.json` records index time, page latency, UI timing, allocation and peak cached rows. Pass an existing fixture directory after `--benchmark-library` to reuse its database. The benchmark uses `RecordingCanvas`: it measures metadata/query/UI work, not GPU presentation, image decoding, real map scanning, or visible FPS. The native Windows `--render-check` separately checks asynchronous thumbnail decoding and drawing.

## External test resources

Run `dotnet run --project tests/FruitsAtelier.SkinArchive.Tests -c Release -- --import-archive <path.osk>`
to validate a user-owned skin archive and load its textures. The source archive is read-only;
the extracted cache stays under `artifacts/tests/skin-archive/external`.

To check an individual supported `.osu` without modifying it, run the Formats test executable with `--import-roundtrip <path>`. This verifies project persistence and v7/v14 export preserve raw object/timing lines and the converted Catch sequence, times and positions.

The repository contains synthetic format fixtures, older `.catchproj` compatibility fixtures, and OGG audio fixtures. These checks additionally require local resources:

- The two real-beatmap checks enabled by default in Formats need external beatmaps under `artifacts/beatmaps`. `--skip-external-fixtures` skips them and is used by CI and Mac scripts.
- Core's `--fixtures` option enables additional real-beatmap checks.
- A full Windows `Audio.Tests` run needs a default audio device and two MP3 fixtures under `artifacts/beatmaps`. To exercise parallel loading, use two-minute or longer MPEG-1 Layer III tracks on a machine with at least four logical processors. The suite compares all PCM bytes against continuous decoding before checking seeks. `--recovery-check` runs only injected output-failure checks. `--lifecycle-check` runs only playback lifecycle checks.
- Tests using a specific default skin or user project depend on uncommitted local files. Check test output for skipped cases.

`App.Tests --hitsound-check` checks sample resolution, preview scheduling and
stacked banana sounds in manual Testplay, autoplay and replay without device audio.
On Windows it also checks that a delayed loader cannot overwrite a newer project's samples.

Automated device tests output silent PCM; sample comparisons happen before muting. Run Windows audio tests with:

```powershell
dotnet run --project tests/FruitsAtelier.Audio.Tests -c Release
```

Use `Audio.Tests --vorbis-check [path.ogg]` to check OGG decoding, playback and
paused/playing seeks. It compares the first output buffer after a seek near EOF
with the same frames from continuous decoding. Without a path it uses the repository fixture; a supplied
project audio copy is read without modifying it.

`Audio.Tests --preroll-check` checks silent preparation PCM at multiple speeds and
channel counts, negative device positions, pause/resume and continuous playback
through zero using an injected output without opening an audio device.

`Audio.Tests --diagnostic-check` validates command/event correlation, repeated
pause positions with logging enabled, unsupported hitsound format identification,
issue markers without source-path disclosure, live report ZIP export excluding
map files, bounded queues and byte budgets, limited shutdown waits with stalled
writers, and continued loading when the diagnostic destination cannot be written.
It also checks ordinary editor log rotation across restarts, UTF-8 byte limits,
oversized legacy logs and queue pressure while the writer is stalled.
It uses an injected output and does not play sound. To capture real-device lifecycle
checks, set `FRUITSATELIER_AUDIO_DIAGNOSTICS=1` before running `--lifecycle-check`.

`Audio.Tests --pause-check` checks pause/resume PCM alignment with a blocked
in-flight clock read, seek/pause ordering and rapid resume, plus real-device WAV
pause, seek and EOF replay. The paused position remains at the request snapshot
even when the device advances before the worker handles it.

`Audio.Tests --transition-check` verifies the pause/resume gain envelope across
sample rates, channels and partial-frame reads. An injected buffered output checks
that the device consumes the fade before stopping, paused seeks retain the resume
fade, and queued pause/play/seek requests preserve playback intent. No physical
audio device is used by this focused check.

## Window checks

On Windows, `FruitsAtelier.App.exe --render-check --audio-shutdown-check` checks
paused and playing window disposal with silent injected music and setup outputs.
Both outputs must be stopped and disposed while a pending library cache write is
still blocked, so background cleanup cannot extend playback after window closure.

`FruitsAtelier.App.exe --render-check --workspace-save-render-check` verifies the
once-per-project Songs export offer and repeated saves after reopening, in English
and Chinese at two window sizes. It checks the persisted offer flag and waits for
both save completion and opening media before checking for another prompt.
Its workspace fixtures stay under `artifacts/`.

`FruitsAtelier.App.exe --render-check --library-opening-render-check` holds the
workspace project gate while a library open is pending. It verifies native
loading frames, difficulty-row input, target selection and UI-thread publication in English and Chinese
at two window sizes and 96/144/192 DPI. High-star detail-list captures and fixtures stay under
`artifacts/tests/library-opening`.

`FruitsAtelier.App.exe --render-check --sample-banks-render-check` runs the focused
tool-palette checks in English and Chinese at both window sizes and 96/144/192 DPI.
It checks menu dismissal and unchanged document content, and captures the Sampleset
and Additions menus under `artifacts/tests/sample-banks`.

`FruitsAtelier.App.exe --screenshot-render-check` exercises F12 capture and reads
the native clipboard image back at 96/144/192 DPI in editing and paused testplay.
It verifies pixel dimensions, colour and row order, and writes bitmap previews and
`report.json` under `artifacts/tests/screenshot-native/`. This check replaces the
system clipboard with its captured image.

`FruitsAtelier.App.exe --testplay-render-check` independently exercises background
decoding, custom Skip and pause textures, mouse/Space skip, keyboard Retry/Back,
and both languages at wide, narrow and portrait sizes with 96/144/192 DPI.
It also checks temporary AR changes and reuse on subsequent testplays.
It uses silent callbacks and writes `artifacts/tests/testplay-native/report.json`.
It also checks testplay shortcut dispatch before IME translation, process-key
press/release recovery, and 300 ms held retry while running and paused followed by
the 600 ms reaction countdown. Retry regressions verify frozen gameplay and delayed
audio restart until the same deadline used by Continue.
The shared App regressions additionally check dim transitions, frozen resume
countdowns, menu-free Ctrl+P pause and immediate Ctrl+P/Esc resume, stale audio
samples after skip, content isolation and preferences.
The Windows App retry PCM regression uses an injected silent output with the
real hitsound mixer to verify the pause loop during the hold and the retry click
after session audio reset.

The Windows `--render-check` injects nested timer and paint messages during audio
replacement, verifying that difficulty switches retain paused and playing
positions when the replacement audio becomes ready. This check uses a silent
fixture and an injected output without opening an audio device.

Audio diagnostic settings regressions cover deferred application, persistent
output profiles, scrolling at narrow sizes, issue markers, asynchronous export
and failure presentation, real-time marker key repeat handling, and unchanged map
content in English and Chinese.
Native Settings checks draw the Audio page throughout its scroll range.
`App.Tests --audio-settings-restart-native-check <FruitsAtelier.App.exe>` opens two
isolated silent native restore checks from serialized restart state, verifying
Audio settings reopening from Library and editor, retained scroll position, and
the editor’s active difficulty, paused time and speed. Settings tests verify the divider, deferred restart dispatch after
successful persistence, retained scrolling and no restart for unchanged options.

Settings preference regressions cover Audio sliders and the Appearance skin selector from both the Library and editor, shared values with the original controls, immediate persistence, menu dismissal, and unchanged beatmap content in English and Chinese. The Windows `--render-check` also exercises the Settings sliders and skin menu at its tested sizes and DPI values.

Update restart checks verify that Settings closes before the host prepares saving,
from both the Library and editor. Native rendering checks exercise the restart
button in both languages without installing an update or exiting the test process.

Shortcut routing regressions verify that Timing cannot move hidden Compose
selections, unsupported modifiers cannot delete timing rows or invoke base
transport commands, and export remains available outside Timing fields and modal
dialogs. Language dropdown checks cover arrow navigation, confirmation, Escape,
background shortcut isolation and unchanged document history in both languages.

Timing regressions cover draft cancellation, atomic apply/undo, clipboard session
isolation, red/green control points, reset/replacement, and FSlider time transforms.
Metronome tests compare scheduled timestamps for whole beats, Ctrl subdivisions,
pause and seek. The native render check draws the Timing page and all setup tabs
in English and Chinese at each tested window size and DPI.

The Windows `--render-check` injects nested paint/timer messages, nested native-modal
scopes, an abandoned drawing batch, and a real Direct2D wrong-state failure. It
checks that the renderer recovers, the error can be dismissed, and map content is
preserved. The intentional Direct2D exception is followed by a successful paint
lifecycle entry in the diagnostic log.

It also advances a fake update backend through checking, availability, download
progress, restart readiness, current-version and failure states. Checks cover both
paint polling and posted status notifications from an idle window with no pending
paint region. Notifications must invalidate the window and render the new status
without timer messages, input, resizing or minimizing.

The Windows `--render-check` also exercises testplay entry, movement, combo drawing,
return, catcher mirroring and binding settings at both window sizes and all tested
DPI values in English and Chinese. Testplay checks use silent callbacks. Shared App
tests cover key repeat/release, focus cancellation, end conditions, judging between
frames, custom bindings, and document isolation. Extended binding checks cover capture,
key labels, settings reload, movement/dash press and release, and reserved keys;
Mac key mappings also run without an audio device. `Audio.Tests --hitsound-check`
checks timestamped samples against music frames and preserves late catch attacks
without opening an audio device.

The App tests use an injected monotonic clock to check subframe taps, reversals,
dash changes, repeated audio snapshots, timestamp interpolation, device stalls,
and miss positions/opacity. Combo checks cover idle and miss fades, the delayed
main digit change, and removal of instruction text. Live trail checks compare
coarse and fine updates and preserve facing across reversals. Skin tests verify
combo prefixes, overlap, density and archive extraction. The Windows report also records nonblocking testplay
submission times and a queued Win32 key interrupting the frame wait. These hidden
window measurements do not measure physical keyboard-to-display latency.
The native report additionally measures synthetic messages delivered to the dedicated
testplay input thread while the owner UI thread is blocked. It checks that held
movement, release and catch callbacks continue without UI message processing, and
reports median, P95 and maximum queue-to-processing time. App tests compare shared
plate trajectories, retained snapshots, caught-only stacks and final effect expiry.
The same native check compares the 1000 Hz timer-only baseline with the 2000 Hz
bounded-tail worker, reporting actual median and P95 update intervals separately
from message dispatch latency. These rates do not measure hardware input or scanout.
Autoplay regressions cover Tab repeat/release, live judgement and sounds, return to
manual movement, and session reset. Held-key regressions cover movement and dash
at testplay entry, pause and Continue countdown, releases during audio restart,
focus loss, custom bindings and native startup key sampling with shortcut filtering.
Visual tests cover deterministic rotation,
banana arrival transforms, static editor sprites, combo palette offsets, and the
base-only additive hyperdash layer with independent overlay crop and rotation.

```bash
./Run-Editor-Mac.command --smoke-check
```

This opens a Mac window, checks fruit placement, undo, project round trips, both slider editing modes, and English/Chinese screenshots, then exits. Slider screenshots also cover narrow and scrolled properties panels. Screenshots go to `artifacts/macos-check` and logs to `artifacts/logs/macos.log`.

Shared Core and App regressions cover exact control-curve persistence, fixed AR reference ratios, bidirectional editing, local pen conversion and undo, control insertion/deletion, segment boundaries, global mode switching, and repeated-slider export. Switching editing modes must leave the document and history unchanged.

`Core.Tests --compact-arc-check` checks anchor counts and fixed-time trajectory
error against analytic circles across radii, arc spans, reference scales and both
directions, plus project round trips, endpoint identity, export and undo/redo.
`App.Tests --curve-edit-check` verifies local handle editing, unchanged mode
switches, control insertion/deletion and undo through editor input.

After changing input or drawing, manually check affected operations, language switching, window resizing, and file dialogs. Additional coverage is still needed for physical Windows window/audio behavior, Intel Mac, cross-display DPI, Mac MP3, and stable-client comparisons.

## Automatic New Combo

Run `App.Tests --auto-nc-check` for beat and multi-measure grouping, slider boundaries,
Stream offsets, selection changes, Q overrides, colour preferences, undo/redo
and project and .osu roundtrips. On Windows, run
`FruitsAtelier.App.exe --render-check --auto-nc-render-check` for the NC flyout
and dialog in English and Chinese at 96, 144 and 192 DPI.

## Editing performance benchmark

`App.Tests --imported-curve-range-check` compares imported-body line commands with
an independent full traversal across unsorted and tied parents, repeated and
overlapping sliders, selection appearance and conversion replacement/restoration.
`--imported-curve-range-performance` also measures cold and warm CPU time,
allocations and retained index-array payload. Existing `--osu-canvas-check`,
`--slider-batch-check` and `--cache-lifetime-check` cover path rendering, export,
undo and difficulty retirement.

`Core.Tests --autoplay-check` compares autoplay frames, facing direction, hyperdash
intervals and tint with an independent reference across empty, unordered and tied
events, alternate parent traversal, CS values and classic/lazer modes. It also
checks allocation-free warm playback queries. `--autoplay-performance` reports
construction and query CPU time and managed allocations on 100,000 mixed events.
`--autoplay-map-check <path.osu>` compares NM/HR autoplay against the reference at
each event boundary and checks that the source file remains unchanged.

`App.Tests --cache-lifetime-check` warms both canvases, clipboard, distance labels,
projected breaks, movement guides, snapping and collaboration selection. It checks
that returning to the Library and replacing a document release their event arrays,
sampled geometry, timing lookups and movement contexts as well as the document,
conversion and exported read-back.

`Core.Tests --timing-batch-check` compares batched length recalculation with the
unbatched calculation across timing boundaries, repeats, independent SV and v7/v14.
It also checks imported slider extents after timing edits, history and persistence.
`Formats.Tests --timing-retiming-check` checks those edits through export/read-back.
`App.Tests --timing-extent-check` moves a Legacy slider with absent or shorter audio,
then checks timestamp navigation, undo/redo and reopening in English and Chinese.

Green line resnap cases in `Core.Tests --timing-batch-check` cover red boundaries,
fractional grid times and occupied or competing destinations. The App
`--timing-feedback-check` exercises the Timing menu and F6 selection, draft
red changes, conflict counts, cancellation, repeated application and undo.

`App.Tests --selected-pen-nodes-check` checks control paint order, overlapping
handle priority, anchor priority and visible handles with offscreen anchors.
`App.Tests --selected-pen-nodes-performance` measures selected multi-node curves,
reporting render and last-handle pointer-down CPU time and allocations separately.
The counting canvas excludes native GPU submission and physical display latency.

`App.Tests --project-memory-performance <folder>` opens all sibling `.osu`
difficulties, waits for ratings and measures memory before and after returning
to the library. Its final forced collection distinguishes live data from garbage.
`FruitsAtelier.App.exe --render-check --project-memory-folder=<folder>` repeats
opening and closing twice in a native Direct2D window with silent audio decoding.
Each round visits both canvases and renders ten seconds of simulated playback.
It reports working set, private memory, managed heap and process peak in
`artifacts/tests/project-memory/native.txt`. Stable measurements use the editor's
normal lifecycle collection; process peak includes temporary loading allocations.

`App.Tests --difficulty-switch-performance <path.osz>` opens the set three times
and switches through every difficulty forwards and backwards, entering and leaving
testplay each time. It records editor switching, testplay frame CPU, allocations,
Gen2 collections and retained heap. Windows additionally loads every audio file
through the real transport with silent PCM output and reports load latency and
process private memory. Gameplay uses an accelerated clock and `RecordingCanvas`;
these measurements exclude GPU presentation and physical input latency. Imported
fixtures and logs belong under `artifacts/`.

On Windows, `FruitsAtelier.App.exe --difficulty-switch-render-check <path.osz>`
repeats the same difficulty traversal with Direct2D and silent WASAPI music.
Each testplay starts within the map and samples 30 submitted frames. It also
exercises SR sorting and verifies unchanged content. Results are written to
`artifacts/difficulty-switch/native.json`. This hidden-window check uses the UI
simulation driver; it excludes physical display latency and dedicated input-thread
dispatch, which are covered separately by the native testplay checks.

Follow the [editing performance constraints](EDITING_PERFORMANCE.md) when changing
interactive paths. For a read-only benchmark of an existing `.osu` map, run the App
test executable with `--fruit-placement-performance <path.osu-or-catchdiff>`. It measures warm
conversion/export, fruit hover and repeated same-time replacement, including pointer
dispatch, rendering and per-operation allocations, plus Fruit/FSlider hover during
playback with a stationary pointer, an active slider draft, and Grid Snap on/off.
It reports export sequence validity to identify
fallback preview work. Edits stay in memory. This uses
`RecordingCanvas` and does not measure physical display latency.

`--testplay-edit-performance <path.osu-or-catchdiff>` compares twenty seconds of
testplay simulation before and after 600 in-memory fruit edits with undo history
retained. It uses an injected clock, silent callbacks and a counting canvas, and
reports CPU time, allocations, heap size and Gen2 collections. This accelerates the
edit workload; it does not reproduce wall-clock aging, device scheduling or GPU load.

Windows builds automatically aggregate UI performance into `editor.log`. Every
five seconds with processed window messages, an interval containing a sample of
at least 16 ms or a submitted testplay input transition is written. Shutdown
flushes the remaining interval. Counters use fixed storage and do not write per input or frame.
Logs live in `artifacts/logs` for repository builds and
`%LOCALAPPDATA%/FruitsAtelier/logs` for distributed builds.
The background writer keeps `editor.log`, `editor.log.1` and `editor.log.2`
in newest-to-oldest order, up to 5 MiB each. It rotates before a record would
exceed the limit and drops individual records larger than the limit. On first
write to an oversized legacy log, it archives recent lines within the last
5 MiB and starts a fresh log. Opt-in [audio captures](AUDIO-DIAGNOSTICS.txt)
have separate per-run limits.

`UI performance` reports count, average, maximum, and count at or above 16 ms for
input queue age, input dispatch (including title updates), audio/update polling,
frame preparation, editor rendering, and combined `Submit` submission. Separate
`EndDraw` and `Present` counters distinguish drawing completion from presentation
waiting; both are nested within `Submit`. Conversion
snapshot comparison, rebuilding, and export/read-back are measured separately;
these are nested within editor rendering, and export is nested within rebuilding,
so their durations must not be added together. `InputToSubmit` measures the oldest
pending input's queue age plus time through the next completed submission. It is
an application-side latency estimate, not physical input-to-display latency.
Queue ages use the coarse Win32 message clock; coalesced mouse messages and modal
dialogs can affect these measurements. Native modal message loops are not sampled
by the main input-dispatch counter.

`TestplayPressToSubmit` and `TestplayReleaseToSubmit` start at Raw Input dispatch
on the gameplay thread and end at the first successful application submission
carrying the transition. Only the latest transition in a snapshot is counted.
These counters exclude hardware and OS input queue delay, desktop composition
and physical scanout. The first snapshot may precede visible movement.
Window minimize/restore events are logged separately. The foreground and
minimized fields describe the window at report time.

Each report includes the slowest dispatched input message ID, process-wide GC
collection deltas, and the editor state/object counts **at report time**. Startup
records the application/runtime/OS version and process ID. Request this log along
with the reproduction time and map when investigating stalls. Playback's five-second
average render rate alone cannot diagnose individual editing stalls. Shared
conversion counters are also available to tests; macOS does not enable or persist
these Windows host diagnostics.

Windows stall diagnostics also report `MessageDispatch` for every retrieved message,
including timer and paint handling, and the slowest message ID with testplay state
at dispatch start. `MessageWait` measures message retrieval while playback/testplay
is active, including sent messages processed inside retrieval. `FrameWait` measures
the DXGI frame-or-input wait. `FrameGap` measures intervals between paint attempts
while both endpoints are active; `frameGapTestplay` gives the testplay state at each
endpoint of the longest gap. Idle endpoints, minimized windows and native modal
scopes are excluded from this gap counter. Focus changes, suspension and scheduling
can still produce gaps, so a gap alone does not establish synchronous application work.

`LogWrite` measures synchronous application-log writes on the UI thread, including
failed writes. Background writes do not update UI counters. A performance summary's
own write appears in the following interval. Message dispatch contains the nested
paint stages, and frame gaps span drawing, waits and other UI work;
these counters must not be added together. They use the existing five-second aggregate
logging and fixed sample storage, without per-message or per-frame log writes.

Run the shared App test executable with `--benchmark-editing` to measure adding and
continuously dragging objects in synthetic maps of 1,000 fruits, 10,000 fruits,
and 1,000 FSliders. On macOS, from the repository root:

```bash
bash -c 'source scripts/macos-dotnet.sh; "$FA_DOTNET" run --project ../macOS/tests/App -c Release -- --benchmark-editing'
```

The report separates pointer handling, conversion, and drawing, and includes
current-thread allocations and submitted drawing commands. It uses a command-counting
canvas, so these are CPU measurements, not native rendering or end-to-end FPS.
Performance results depend on hardware and runtime warm-up; compare the same fixture
and environment. Functional tests compare cached conversion against full conversion
after edits to geometry, timing, repeats, source ordering, and RNG-consuming objects.

For slider endpoint dragging, run the App test executable with
`--slider-drag-performance <path.osu>`. This read-only benchmark alternates horizontal
movement of an imported slider's head and tail, reporting pointer-path CPU time,
counting-canvas rendering time, and current-thread allocations separately. It invokes
the selected-object drag path directly and excludes native input dispatch and GPU work.

`App.Tests --slider-draft-check` covers draft preview DS and movement indicators,
including Legacy endpoints preceded by fruits or droplets, repeated pointer updates,
invalid-position recovery, single endpoint rendering and cancellation. It also exercises Freehand fitting, hold, wheel navigation and zoom in both editing styles, rollback, fixed incoming direction and 50% strength, one-beat animated forecasts through turns and reversals, Select forecasts at the visible end and before the earliest selected object, fresh patterns after gaps, single-slider forecasts, the inclusive 2:1 interval limit at fractional beat times, out-of-bounds guides and placement, the inclusive three-beat exclusion across tempo changes, straight FSlider placement with Ctrl in all three modes, temporary bypass with Alt, hyper jump filtering, inclusive slider duration limits across timing changes, three-row Flow Snap layout with full preset lists and fruit placement priority. It checks global Flow Snap and Freehand preferences across difficulty and project changes, including saving and reloading an explicit choice to disable the hyper jump filter.
`FruitsAtelier.App --render-check --slider-draft-render-check` checks point-based preview readouts, Freehand navigation, the drawing flyout, the Mapping Canvas practice area, shared DS configuration and fruit placement along the animated arc, near the playfield edge and half a beat after a one-beat slider at two window sizes and three DPI settings. It also captures the guide with the placed fruit selected and after clearing the selection. English and Chinese captures go to `artifacts/tests/slider-drawing`.

The App test executable accepts `--slider-draft-performance <path.catchdiff>` for
new FSlider previews in Legacy, Pen and assisted Freehand modes. Use an isolated copy of the project.
It measures pointer dispatch, rendering and allocations for horizontal movement
and changing endpoint times, checks cancellation, and prints a digest of all
validated export text and NM/HR events for comparisons between builds.

The App test executable also accepts `--anchor-drag-performance <path.catchdiff>`
for a read-only benchmark of anchor pointer handling plus counting-canvas rendering.
It reports median/P95 CPU time after warm-up and verifies cancellation restores content.
The Core test executable accepts `--preserve-slider-positions <path.osu|path.catchdiff>`
to verify conversion with derandomization disabled, checking full-map event positions,
FSlider path alignment, project persistence, and export. Incompatible sliders remain
Legacy and are reported. Neither command saves the supplied map.

## Base SV validation benchmark

Run `FruitsAtelier.App.exe --render-check --sv-ds-render-check` for focused native
checks of the Timing **Adjust** entry and DS **SV / DPB** buttons. It checks both
languages, window sizes and 96/144/192 DPI, including Apply and undo, and captures
each unit mode under `artifacts/tests/sv-ds-native`.

Run `dotnet run --no-build --project tests/FruitsAtelier.App.Tests -c Release -- --sv-performance`
to measure SV/DPB draft input and Apply validation on 100 and 1,000 imported
Bezier sliders with repeats and BPM changes. Eight draft adjustments arrive
100 ms apart. The report separates input plus painting during the burst from
background validation after Apply, and records current-thread and process-wide
allocations. Regressions verify unit switching, SV limits, conflict loading,
playback preservation, cancellation, stale-result rejection and atomic undo.
The counting canvas measures CPU work; GPU presentation and physical display
latency are excluded.

## Playback rendering profile

`App.Tests --new-difficulty-profile <workspace-project-directory> <difficulty-name>`
reports difficulty copying, hitsound preload, first-frame rendering and export-plan
preparation time and calling-thread allocations. It reads the persisted project
without saving or exporting it. On Windows it also measures audio retirement after
silent playback and pause on an STA thread; it does not change system volume.
The regular UI performance log includes `DifficultyAdd`, `HitsoundPreload`,
`AudioReset`, `WorkspaceExportPlan`, `WorkspaceExportSave` and `WorkspaceExportReload` to distinguish these
stages when a native creation interaction stalls. On Windows, `HitsoundPreload` measures
snapshot creation and dispatch. The PCM loader runs independently. Background worker allocation is
not included in the calling-thread allocation values.

For a read-only CPU profile of an existing `.osu` or `.catchdiff` file, run the App test executable with `--map-performance <path> [startMs]`. It measures playback from the supplied time (default 89038 ms) at 32% Zoom and 1/16 Snap, reporting render median/p95, allocation per frame, rendering phases, and transport/hitsound scheduling with silent callbacks. The counting canvas excludes GPU and device submission.

`App.Tests --independent-scale-check` also checks allocation-free dense coordinate
projection after resizing and seeking. On Windows,
`FruitsAtelier.App.exe --render-check --text-resources-render-check` checks bounded
native text resources during animation and layout reuse for dense labels.

On Windows, run `FruitsAtelier.App.exe --profile-map <path> [startMs]` in a hidden Direct2D window with the active default skin. It opens an in-memory workspace session for the selected `.osu` or `.catchdiff` and sibling difficulties, including periodic resource checks, then samples 3,600 warmed frames per case from the supplied time (default 70000 ms) at 100% zoom and 1/4 snap with preview closed, NM, HR, and paused fruit hover. Playback advances thirty seconds per case. The report separates drawing submission, total rendering including `EndDraw`/`Present`, and silent transport updates. Per-frame samples include allocations, GC collections, and image decode counts to identify isolated stalls. It also measures document comparison time. The report is written to `artifacts/logs/playback-profile.json` in repository builds, or the application log directory in distributed builds. This is not a visible-screen FPS measurement. Neither profile saves or imports the map into the workspace, plays audio, or changes system volume.

## Imported slider corpus

`Core.Tests --slider-recovery-check` covers compensated export/import round trips
for straight lines, quadratic/cubic Beziers with nonlinear time controls, circular
arcs, BPM changes, repeat counts, different tick rates and sharp droplet reversals.
It checks whole-path samples against original authoring, NM/HR export positions
within 4 pixels, unchanged event kinds/times, cancellation, undo, persistence and
safe rejection of an incompatible baseline.

For a read-only authored-map round trip, run:

```powershell
dotnet run --project tests/FruitsAtelier.Core.Tests -c Release -- --slider-roundtrip "path/to/difficulty.catchdiff" "artifacts/slider-roundtrip/sample"
```

This exports the source to `.osu`, explicitly treats it as a confirmed compensated
import, and converts it to FSliders. It reports the independent detection ratio;
it does not simulate an automatic source-confirmation decision. Stream/Stack
tracks are excluded from the slider restoration denominator. A restored slider
uses no more anchors than its original and stays within 4 pixels at 2,001
normalized first-span times. The report also lists control counts, retained Legacy
objects, allocation, runtime and actual NM/HR playback errors. Reports, exported
files and recovered documents go only to the supplied output directory. The source
file hash and in-memory authoring content must remain unchanged.

The Core test executable accepts `--slider-corpus <workspace>` for opt-in, read-only
checks against existing `.catchdiff` documents. It never saves or opens a workspace
recovery session. The report compares fitted anchor counts with the previous 0.001
linear simplification, measures sampled error on the longest converted sliders, and
requires complete conversion and checks start time, duration, and repeats for every source slider. External map data is not required by CI or committed.

```bash
bash -c 'source scripts/macos-dotnet.sh; "$FA_DOTNET" run --project ../tests/FruitsAtelier.Core.Tests -c Release -- --slider-corpus "/path/to/workspace"'
```

Synthetic regressions cover long smooth curves, sharp reversals, boundaries, repeated
sliders, random smooth inputs, cancellation, first-import prompts, current-difficulty
menu scope, per-difficulty undo, and stale asynchronous results. The macOS smoke check
captures both localized import prompts and the Edit menu in the native renderer.

## Hitsound scheduling profile

Run the muted native profile to compare the time spent submitting 32 simultaneous hits
per UI tick over 120 ticks. It reports p50/p95/max submission time, decoded PCM memory,
and any sample loads or engine creations during playback. This measures the audio dispatch
path, not end-to-end editor FPS or acoustic latency.

```bash
bash -c 'source scripts/macos-dotnet.sh; "$FA_DOTNET" run --project ../tests/FruitsAtelier.Mac.Tests -c Release -- --profile-hitsounds'
```

Pass `--profile-map /path/to/difficulty.catchdiff` to the same Mac test project for a
read-only whole-map comparison with hitsounds disabled and enabled. It reports sample
preload time/memory, event density, transport and drawing-command CPU quantiles. It does
not open/recover a workspace session or save user data, and excludes native GPU rendering.

Use `--check-resume-music /path/to/music.mp3` with the Mac native test project to check an
existing music file against muted WAV hitsounds. This read-only check exercises repeated
pause/resume with different pause lengths, seek, and cancellation during the startup lead.
The music fixture must be at least three seconds long. Tests compare the actual music
position and native PCM render timestamps; all device output stays muted.

## Legacy sample boundary comparison

Run the App test executable with `--legacy-map <difficulty.osu>` for a read-only
report of sample-bank/index/volume boundary corrections during the first 40 seconds.
Synthetic App regressions cover the inclusive 5 ms edge boundary, the slider body's
6 ms start lookup, tick inheritance across timing changes, mapset clipboard
scope, combo reference numbers, horizontal grids, and timestamp precision.

`App.Tests --clipboard-hitsound-check` checks per-event additions, sample settings,
edge indices and inheritance through same- and cross-difficulty paste on both
canvases, including export read-back, clipboard snapshot isolation, cut and undo/redo.

`App.Tests --cross-difficulty-clipboard-check` checks mixed parent types across
different AR/CS/STR, BPM and base SV, preserved Legacy duration and geometry,
unchanged target settings and source content, undo/redo, unsupported SV rollback,
clipboard reuse and project-session boundaries. Existing same-difficulty and
overflow clipboard checks run alongside these cases.

The feedback regressions cover V/End navigation, scroll direction, persistent independent volume controls, skin sample precedence and cache upgrades, and compatible versus conflicting close SV timing. Windows PCM checks verify live and scheduled hitsound gain separately from song gain; headless Mac CI exercises the native mixer with no audio device. Native window checks exercise all three volume sliders in both languages.

`App.Tests --project-save-check` verifies project-wide Ctrl+S with independent
edits and synchronized metadata, unchanged clean files, newer edits during saving,
pending export dirty indicators, workspace-only saving and reopening, first export,
undo/redo, external conflicts, and FA-only/unlinked difficulties.

`App.Tests --song-dock-check` covers docked Song Setup, narrow-panel scrolling,
field focus, left docking, immediate edits, undo and retained Timing layouts, together
with the existing metadata and randomization checks. Native docking captures
include every Song Setup category and its scrolled controls.

Song Setup regressions cover difficulty-local metadata, explicit set-wide synchronization,
independent difficulty settings,
romanised fields, modal isolation, cancellation, undo/redo, palette HEX input and
project/`.osu` persistence. Native window checks open all four tabs in both
languages at each supported test size and DPI and exercise the color picker.

`FruitsAtelier.App.exe --render-check --song-setup-render-check` checks the General
dock at compact and wide window sizes in English and Chinese at 96/144/192 DPI.
Captures under `artifacts/tests/song-setup-native` cover inline fields and the
wrapped synchronization button below Tags.

## Synchronization regression coverage

`App.Tests --timing-precision-check` checks unchanged BPM input, external red-line
precision acceptance, repeated read-only synchronization and explicit linked saves.
Timing SV tests cover unchanged inherited input. `Formats.Tests --export-snap-check`
checks stable red/green numeric output, all three slider-length publication paths,
boundary repeat/tail and tiny-droplet times, cached publication and ten successive
rebuilt exports in NM and HR. Native slider timing input tests verify source-line
publication without changing authoring state; semantic
synchronization tests distinguish section reconstruction from real authoring edits.

`Formats.Tests --reference-discovery-check` verifies missing and relocated files,
normalized first-object filtering, complete-sequence rejection, later online IDs,
empty maps, cancellation and association ownership. `App.Tests
--synchronization-wait-check` also checks immediate navigation away from a read-only
search while save and publication waits remain in effect.

`App.Tests --synchronization-wait-check` checks that ordinary input and repeated
save shortcuts do not open waiting overlays, local publication still permits note
placement, and file/navigation waits resume on completion. Windows
`FruitsAtelier.App.exe --render-check --synchronization-wait-render-check` checks
the input and navigation behavior in English and Chinese at two sizes and
96/144/192 DPI.

Formats regressions exercise metadata and directory/file renames, uploaded IDs,
three-way field conflicts, timing updates, pending local choices, external deletion,
unavailable roots, truncated files, numeric spelling, identical copies, audio
replacement and recovery, duplicate ownership, unique-difficulty migration, baseline
persistence, emitted object mappings, multi-output curves, and interrupted exports.
Fixtures and retained recovery files live under `artifacts/tests/synchronization`.

Synchronization regressions also cover automatic external-only hitsounds, concurrent
local object edits, rounded imported heads, baseline-free review and restart.
Stream regressions verify uniform and per-event sound imports without changing
editable curves, project roundtrips, and explicit review when same-millisecond
events cannot reproduce the incoming samples independently.
The simplified-mode UI check keeps such stream changes undecided until an
explicit choice and verifies that retaining FA preserves the curve.
The shared App synchronization checks verify live object sounds after automatic
and reviewed merges, history replacement for imported objects, and subsequent saves.
Save-rewrite regressions cover fractional object times, implicit combo boundaries,
timing precision, and relocated break lines alongside storyboard commands. They
also verify real time, combo colour, SV, break and video edits remain reviewable,
and accepting a setting change preserves authoring precision and event text.

Timing synchronization regressions use editable curves whose exports add or
replace inherited SV points. They cover isolated green additions, edits and
deletions, sample edits at generated overrides, and revisiting retained choices
after restart. Shared UI checks verify one changed green produces one highlighted
row and preserves editable curves when applied in both languages and window sizes.
Native rendering checks also exercise the compact timing review.

Shared App tests cover asynchronous discovery, context rebasing through undo,
missing-file input isolation, explicit restoration, per-object choices, linked
deletion, and local-project exemptions in both languages and window sizes. Native
Windows `--render-check` draws conflict, missing and deletion states in English
and Chinese at each tested size and DPI without playing fixture audio.

Visual merge checks cover baseline-free field/object comparisons, sequential choices,
revisiting decisions, aligned highlights on both canvases, synchronized scrolling and
zoom, newer-save timestamps, and asynchronous result previews without content edits.
Native rendering checks include the baseline-free comparison and canvas navigation.

AR regressions compare note spacing with the editor's timing scale at AR 1, 5 and 9
and both window widths. Resolution-history checks cover repeated time moves across
anchors, ignored additions, older baseline migration, red/amber/green interval states,
clicking completed intervals and changing prior choices before applying the review.

File-monitor checks exercise notification coalescing, bounded overflow recovery,
native create/rename/delete events, archive/index exclusions and disposal. Editor
checks cover automatic metadata synchronization, directory identity recovery,
new difficulties, inactive conflict gating, pointer-capture deferral and external
changes during a pending merge. Apply must revalidate rather than commit a stale choice.

Project-library notification regressions add and remove external difficulties while
the My Maps view stays open, checking both card counts and detail rows. They
also verify muted retained FA entries, background filename/directory rediscovery,
duplicate-free listings and unchanged authoring/baseline files during discovery.

The focused `--testplay-render-check` also writes `background-cache.json` under
`artifacts/tests/testplay-native`. It compares the shared scene cache and resident
background path with a generated 4096×4096 image, recording warm frame time,
allocations and repeat decodes. The resident path must perform no warm decodes.

Version history regressions cover changed/unchanged saves, retained working copies,
deleted difficulty identities, project isolation, damaged snapshots, modal input,
managed storyboard audio after source deletion and mapset cleanup, full and
single-difficulty publication, deferred and compressed snapshots, unsaved audio,
and reclamation of snapshot-owned audio by retention. They also cover
selective restoration, save/restart and undo/redo. Deleted and missing-source
difficulties with storyboard audio but no music retain a persistent resource root.
Native `--render-check` draws the
browser and restores a deleted difficulty in both languages at its tested window
sizes and DPI values. The editing benchmark verifies ordinary interactions while
version-history work remains outside the pointer and paint paths.

## Experimental lazer editing

`App.Tests --break-preview-check` compares placement movement overlays with
committed Break reconciliation and checks cancellation and undo in both modes.
It includes generating the first break in a section gap. `Core.Tests
--break-overlap-check` checks the source-derived Catch minimum gaps at AR 0, 5,
7 and 10, just below/at/above each boundary, placement before and after sections,
repeated slider tails, overlapping durations, retiming, detached commits,
unaffected gaps and project/export persistence.
`App.Tests --movement-placement-performance <path.osu>` runs the placement
benchmark with Movement Analysis enabled, including projected Break filtering.

`App.Tests --distance-snap-check` exercises the shared Mapping/lazer configuration
layout, base velocity edits and undo, preset persistence, and interactive preview.

`App.Tests --lazer-editing-check` covers the experimental mode and shared hit
lighting settings, including missing-field defaults, draft cancellation,
persistence, mode switching, retained Mapping preferences and content isolation.
It checks both lighting layers across object colours with the fixed beam enabled
and disabled. `--selection-gap-check` covers the tint in preview and testplay,
and `--recording-check` covers the independent recording visibility switch.
The focused input, canvas and presentation regressions exercise the supported
lazer bindings, seek/scroll transitions, catcher drawing, caught-object removal,
movement guides and lighting boundaries. Lazer DS regressions cover global speed
persistence, fixed presets, preview interactions and map-dependent movement
colours with blended transitions. Core prefix-context regressions compare the
shared candidate evaluator with an independent full-sequence reference.

On Windows, run `FruitsAtelier.App.exe --render-check --lazer-editing-render-check`
for native Direct2D settings and canvas checks. The harness switches modes through
the settings controls, checks retained playback-line preferences and document
content, and captures canvas, preview, hit-lighting choices and Distance Snap
guides in English and Chinese at two logical window sizes and 96/144/192 DPI.
Images are written under `artifacts/tests/lazer-editing-native`. These checks
exercise the native renderer; they do not measure physical display latency or
audio-device timing.

For an optional read-only comparison on a representative `.osu` or `.catchdiff`,
run `App.Tests --lazer-map-performance <path>` alongside the existing
`--map-performance <path>` command. It enables lazer editing for the same
counting-canvas playback profile, reporting CPU time and allocations without
native GPU submission or physical display-latency measurements. The lazer profile
also measures visible guides with the maximum eight custom speeds after warming
their movement context cache.

## Banana shower patterns

`App.Tests --experimental-snap-check` checks the optional 1/24, 1/32 and 1/48
settings, cancellation/persistence, Ctrl+wheel families, Stream/Stack conversion,
Banana Shower fractions, export, project reopening and undo. On Windows,
`FruitsAtelier.App.exe --render-check --experimental-snap-render-check` captures
the settings and extended snap bar in English and Chinese at two window sizes
and three DPI settings under `artifacts/tests/experimental-snap-native`.

`Formats.Tests --banana-pattern-check` checks fraction boundaries, red-line
changes, grouped identities, persistence, undo, cache equivalence, exported NM/HR
randomness and base-SV changes with overlapping random parents.
`App.Tests --banana-edit-check` checks Ctrl+F, the full-map preview, draft
validation/cancellation, grouped range dragging, clipboard and undo.
On Windows, `FruitsAtelier.App.exe --render-check --banana-edit-render-check`
checks the native dialog, division lists and grouped canvas in English and Chinese
at three DPI settings and two window sizes. Captures and CPU/allocation samples
are written under `artifacts/tests/banana-edit/native`.

## Independent viewport scaling

`App.Tests --timeline-layout-check` checks the upper timeline’s 32–64 DIP and overview’s 16–40 DIP height limits,
saved view preferences, cancellation, minimum-height selection and seeking,
inline timestamp/progress alignment, divider double-click collapse/expansion, preserved height
and collapsed preferences, and the static playback-speed label with its expanded
speed buttons. `FruitsAtelier.App.exe --render-check --timeline-layout-render-check`
exercises resizing and speed selection at every UI-scale step in English and
Chinese at two client resolutions. Captures, including minimum heights, are
stored under `artifacts/tests/timeline-layout-native`.

`App.Tests --ui-scale-check` checks scale shortcuts with slider selections and persistence, selection-colour draft cancellation and HEX input on both canvases,
the 150% default, supported 25% steps,
settings normalization, draft cancellation, persistence, layout and content isolation.
`FruitsAtelier.App.exe --render-check --ui-scale-render-check` exercises every
UI-scale step in English and Chinese at two client resolutions, including native
settings selection, drawing, clicks, dragging and wheel input. Captures are stored
under `artifacts/tests/ui-scale-native`.

`App.Tests --independent-scale-check` checks the locked zoom behavior, independent
inline X/Y layout and limits, the 100% object-size and hit-region cap, smaller
minimum width, horizontal pan bounds, persisted preferences,
fruit dragging and undo, and experimental upper-timeline limits.
`FruitsAtelier.App.exe --render-check --canvas-scale-render-check` captures the
lock, X/Y controls, 200% scale, horizontal pan and dense 1/48 timeline in English
and Chinese at two sizes and three DPI values under
`artifacts/tests/canvas-scale-native`.

`App.Tests --conversion-docks-check` verifies direct conversion shortcuts, object action menus, live editing and merge undo. It compares right-click, long-press, Shift+F and timeline menus for fruits, FSliders, Legacy Sliders, streams, stacks, banana showers and multi-object selections, including enabled states, shortcuts, conversion reuse and delete/undo. `FruitsAtelier.App.exe --render-check --conversion-docks-render-check` captures the English/Chinese layouts and right-click/long-press menus at narrow and standard dock widths under `artifacts/tests/conversion-docks`.

`App.Tests --difficulty-tabs-check` verifies initial SR sorting, manual tab ordering,
pin/unpin, group boundaries, cancellation, rating refresh, keyboard navigation,
new difficulties and overflow in English and Chinese. It covers wrapping, cross-row
dragging, scrolling within the height limit, active-tab visibility on collapse,
and input over Mapping, Timing and Hitsounding.
`FruitsAtelier.App.exe --render-check --difficulty-tabs-render-check` checks native
dragging, pinned tabs, expanded rows and collapse at two sizes and three DPI values in both languages,
with captures under `artifacts/tests/difficulty-tabs-native`.

`App.Tests --independent-sv-check` checks Legacy Inspector SV editing, undo/redo,
Shift duration locking and unchanged authoring timing. `Formats.Tests
--independent-sv-check` checks v7/v14 independent SV import, movement, export,
project persistence, adjacent BPM/SV boundaries and compatible/incompatible coincident FSlider heads.
The App suite also checks project opening and automatic synchronization with a
Legacy slider one millisecond before a BPM boundary. Native
`--render-check --osu-canvas-render-check --independent-sv-render-check` exercises
Inspector input and Shift dragging in English/Chinese at both window sizes and
96/120/144/168/192 DPI, including compact corner controls, slider and button
input, and Catch coordinate readouts. `Formats.Tests --sv-timing-sync-check` checks timing/SV sync.

## Slider endpoint snapping

`App.Tests --slider-endpoint-snap-check` checks per-slider Inspector settings,
independent head/tail dragging, repeated Legacy slider length, undo/redo,
project persistence, representation conversion, timing boundaries and export.
`App.Tests --slider-endpoint-snap-performance` compares cold and warm endpoint
pointer dispatch and painting with global and independent snapping on the same
mixed fixture, reporting CPU time and per-thread allocation separately.
`App.Tests --experimental-snap-check` checks the global division control and
Stream/Stack conversion with experimental divisions enabled.
`FruitsAtelier.App.exe --render-check --slider-endpoint-snap-render-check`
checks Inspector input and endpoint menus in English and Chinese at two window
sizes and three DPI settings. Captures are stored under
`artifacts/tests/slider-endpoint-snap/native`.

`App.Tests --inspector-panels-check` also checks section collapse/expand, content
and conversion isolation, selection changes, actual endpoint fractions and NC
label separation in English and Chinese at narrow and standard widths. Native
`--slider-endpoint-snap-render-check` captures expanded/collapsed sections and
Catch endpoint labels alongside NC.

`App.Tests --same-time-placement-check` checks optional same-time placement in both canvases,
Catch slider replacement across X coordinates and the 2 ms boundary, draft cancellation,
circle retention when dragging an existing slider's head or moving the whole slider,
native circle/slider/spinner replacement, preview/export equivalence, project
roundtrips, undo/redo and Experimental setting
persistence and cancellation. Native `--render-check --experimental-snap-render-check`
also exercises its toggle in English and Chinese at compact and standard sizes.

## osu! collection browsing

`App.Tests --osu-collections-check` verifies official legacy database layouts before
and after the 2014, 2019 and 2025 format changes, exact difficulty subsets, changed
source hashes with retained osu! database identities, associated FA projects,
read-only membership controls, missing/malformed databases, background refresh,
and repeated browser retirement during an ordering transfer. The Library organization
check includes this suite. Native `--library-organization-render-check` also captures
the separate Collections sections and filtered osu! difficulties in both languages,
two sizes and three DPI values.

For an optional read-only report against an existing installation, run
`App.Tests --osu-collections-read <osu-root>`. It reports collection member paths
and difficulty names without importing projects or writing to the installation.

`App.Tests --timing-sv-check` verifies independent SV visibility and lock controls,
export-equivalent timing rows, unchanged hidden mode, read-only generated SV,
compound sample editing, Legacy/FSlider SV updates, undo and project persistence.
Windows `FruitsAtelier.App --render-check --timing-sv-render-check` exercises native
controls and captures both languages, compact/wide windows and 96/144/192 DPI under
`artifacts/tests/timing-sv-native`.

`App.Tests --timing-feedback-check` covers red and mixed red/green Kiai edits, draft and committed undo/redo, project roundtrips and osu export without extra green points. Native `--timing-sv-render-check` also operates the red-point Kiai toggle.

`App.Tests --timing-feedback-check` checks signed peaks, overview smoothing, the
20 ms waveform lead at full speed, 10% and pause, cursor and tap alignment with
delayed clock samples, subdivision colours, zoom and cached audio.
Checks for the floating F6 window cover undimmed editor rendering,
title dragging, four-corner proportional scaling down to 50%,
scaled numeric input, outside selection/deletion and undo, draft application after
object edits, stale timing rejection and document retirement in English and Chinese.
Windows `FruitsAtelier.App --render-check --timing-sv-render-check` captures and
operates the half-size window before and after dragging at both window sizes and
96/144/192 DPI under `artifacts/tests/timing-sv-native`.

## Canvas overlay controls

`App.Tests --mapping-canvas-check` verifies compact Background Dim,
Video/Storyboard and optional Discussion annotation rows, panel dragging,
proportional resizing from each corner down to 50%, scaled input and preference
persistence. `App.Tests --timeline-layout-check` checks the bookmark toolbar's
250 ms hover delay and fade to full opacity at 500 ms, dragging and content isolation alongside timeline controls.
Windows `FruitsAtelier.App.exe --render-check --canvas-overlay-render-check`
operates the panels in English and Chinese at three window sizes and three DPI
values, with captures under `artifacts/tests/mapping-canvas-native`.

## Cross-canvas slider editing

`App.Tests --slider-canvas-choice-check` checks horizontal movement, mirroring,
repeats, mixed clipboard cuts, modal input isolation, conversion, switching,
cancellation and undo in both canvases and languages. `--osu-canvas-check` also
checks silent selection and the optional canvas selection lock. Windows
`FruitsAtelier.App --render-check --osu-canvas-render-check` captures the choice
window and exercises cancellation at its supported sizes and DPI scales.


## Aspire BPM multiplier checks

`App.Tests --experimental-snap-check` verifies that Aspire defaults to off
and its saved state survives reloading settings. `App.Tests --aspire-check`
covers applying and cancelling the preference with existing DTB paths,
the Catch palette, DTB gap, distribution, Medium defaults, fixed spacing,
Pen, Legacy and Freehand corridors, four side
fills across red lines, grouped selection, inspector edits, break, copy,
project persistence, corridor handles, control insertion, red segment
boundaries, intersecting cuts, restored cells, empty rectangles,
independent cut selection, whole-path dragging, path widths and deletion,
copying paths within and between grids, overlapping duplicates, grid
corner resizing in both tools, grid spacing and width changes across
intersecting cuts, edge scrolling and time navigation,
brush edits, grid membership during asynchronous
droplet refresh, simultaneous slider export, dodge routing, gesture
cancellation, free and snapped fills with canvas snap off,
shared Draw selection across disconnected contours and saved groups,
layer removal, anchor insertion and deletion, persistent
fill and erase brushes, cross-layer erasure, coarse and fine spacing
adjustments, mask views and edits after deleting the source image,
history and exported red timing in English and Chinese.
`--aspire-performance` compares regular placement, DTB rows and curved
corridors on a mixed map with preview open. It measures cold load, route
preparation, warm pointer and recording-canvas work, commit, the first
following paint, dragging a corridor anchor and bending a fill. It also measures
pointer dispatch and painting while moving a 2,048-point brush stroke
across a 4,096-cell grid.

`App.Tests --mapset-verifier-engine-check` verifies that half-tempo sliders
share red points across dense runs and preserve circle, tail and Kiai snapping
without introducing nearby red-line warnings.

`Core.Tests --slider-bpm-check` checks presets and custom multipliers, unchanged
FSlider targets and native geometry, independent neighbour timing, equal-BPM
coalescing, red/green public properties including hitsound overrides, export
read-back, shared grids after fruit and Kiai edits, AiMod snapping at Kiai
transitions on and inside half-tempo sliders, cache invalidation,
conflicting heads, schema 47/48 persistence, representation conversion, undo
and invalid or unreachable multipliers.
`App.Tests --slider-bpm-check` covers English/Chinese preset and Custom input,
creation defaults, inspector changes, undo/redo, red-line visibility with SV
hidden and standard editing on a difficulty with saved multipliers.
Both checks also run in their full suites.
`App.Tests --slider-bpm-performance` compares small and 1,000-slider documents
with the feature disabled/enabled, reporting cold preparation and warm pointer
plus recording-canvas frame CPU time and allocation. Native presentation is excluded.
`FruitsAtelier.App --render-check --slider-bpm-render-check` launches the native
Windows renderer, checks the standard palette before opt-in, enables Aspire
in Experimental settings, exercises the palette and default multiplier input,
and captures DTB rows, corridors, inspector, grid tools, cut controls,
pasted paths, whole-path and brush previews, editable outlines, the mask
dialog and placed image controls,
settings and menus at narrow and ordinary window sizes under
`artifacts/tests/slider-bpm/native`.

`App.Tests --library-cold-existing-check` scans the currently selected Songs directory into a new temporary index, pauses the full scan before completion, and verifies names and drawing, including a cards-only startup preview. It reads source files without modifying them.

`App.Tests --library-rating-order-check` checks cold indexing with a deliberately blocked full scan, cards-only preview hydration, visible scan and star-calculation progress while workers are blocked, same-frame project selection names, retained rows across browser replacement, obsolete rating cancellation on selection changes, metadata visibility and scrolling while cold star calculations are blocked, descending star order across difficulty pages, unknown ratings, stable ties, reused calculations and persisted preview order.

## Hitsounding workspace checks

Hitsounding panel checks include missing and locked slot resources, recovery from
a deleted library directory, and synchronous/asynchronous audition failures without
modal interruption. Selected bank checks roundtrip every selector edit and verify
Auto inheritance after workspace save/reopen, timing changes, undo/redo and export.
The native Hitsounding render check verifies Auto selection persistence and captures
failed audition feedback. `Core.Tests --hitsound-copier` checks replacement across competing
extensions, external modifications, locked files, no-op assignment and save/export
with event overrides. `Audio.Tests --hitsound-check` verifies silent handling of
missing, malformed, locked and oversized custom samples without starting an
audition device, and continued playback of valid samples.

`App.Tests --hitsounding-feedback-check` covers the inherited-point shortcut, deferred affecting-line application, five-percent slider clicks and precise dragging, adjacent two-point volume ramps with tempo changes and undo, the compact interval dropdown and generated group selection, multi-selection Offset visibility, proportional scrollbar input, selection bank highlighting, and selected-target sound paste. It is included in the Hitsounding panel check.

`App.Tests --hitsound-library-files-check` covers real right-button context menus,
relative paths, multi-selection, file operations, one-second drag navigation,
exclusive audition progress and scrollbar dragging in English and Chinese.
`App.Tests --hitsounding-mute-check` covers all six lane filters, full-row dimming,
live transport, and Mapping/Testplay isolation. The panel check exercises label
visibility while dense neighbours enter and leave the viewport. Audio mixer checks
verify exclusive audition replacement and stop against silent PCM.
The timeline-layout check also exercises bookmark toolbar actions in Timing.
The panel check covers green handle dragging, group selection, Snap, live interval
previews without committed conversion rebuilds, red-point protection, cancellation,
undo/redo, inherited-point creation parity with Timing Panel, same-millisecond
collisions during creation, draft application, Offset edits and group drags, and block/handle
context menus that reopen Timing Helper or delete green points in both languages.
Precise audition checks cover selection-only Play controls, progress and Stop,
exclusive switching between timeline and library sounds, and unchanged map history
and playhead position. Native render checks include the active Precise control.

`App.Tests --timing-presentation-check` covers Mapping BPM flags, the four
Hitsounding timing tracks, independent merging of equal values, Kiai colours,
live inline bank and volume edits, invalid input, tag and playback updates,
Kiai toggling, undo at tied timestamps,
original timing handles, red-point drag prevention, exact ruler seeking while
playing or paused, and content/conversion reuse
in English and Chinese at two window sizes.

`App.Tests --hitsounding-navigation-check` compares Default/lazer navigation with
Mapping during paused/playing transport, including timing/boundary/bookmark jumps,
wheel modifiers, remapping, middle panning, bounded zoom, held-ghost navigation,
600 px/s edge scrolling, offscreen marquee selection, J/K multi-selection moves,
undo and conversion reuse. It covers previous/next note selection at the edges of
a group, slider repeats, skipped slider ticks, offscreen reveals, custom bindings and
edge-specific W/E/R edits. It is also included in the panel check. The panel check
covers skipping storyboard samples during note-selection navigation and
consecutive SB group nudges with source-line retention.
Native Hitsounding captures include edge-scroll previews and bounded-zoom panning,
alongside the Select/Draw tool controls at both window sizes.

`App.Tests --hitsounding-panel-check` covers F toggling of Notes highlights for
Ctrl-selected sound tags, Draw selector defaults across timing changes,
selection-only bank keys, default W/E/R addition toggles, saved custom bindings, the Snap ruler, actual slider ticks,
centred tags that narrow in dense passages, pointer-anchored Alt-wheel zoom, Precise HS lengths,
default bank labels, timing-tag order, the unified Config dock, library search/imports,
slot drag/drop, and resource undo/redo. Config checks include the eight-row SampleSet
dropdown, divider resize cursors, recursive folder imports, opening the current folder,
and live library create/rename/delete notifications. It also checks live Inspector edits,
undoable volume gestures with live playback and conversion reuse, nearby timing rows,
new-point drafts, event-specific additions, single-click placement and its undo,
placement-origin marquee selection without added sounds or history, empty-space selection, Q/ASD bank changes with single and multiple selections in both modes,
Normal/addition bank isolation (including inherited banks, existing-addition priority,
matching hover previews and project roundtrips when placing each addition), selection-aware bank selectors with mixed/Auto values and batch undo, direct right-click deletion,
placement and selection at the play line, and one-step bank-change undo through the selectors, playback flashes, normalized narrow waveforms,
visible interval labels, Kiai span boundaries and timing-drag previews, and play-line bounds. It also checks marquee copy/delete/paste,
red/green timing-index mismatch confirmation and cancellation, bank and event-index
override independence, inherited transfer indices following new timing lines in display,
playback and export/read-back (including saved zero-index overrides), right-click blank-space deselection, separate simultaneous red/green
sections and editing an existing timing point without inserting duplicates. Per-lane
Precise HS boundaries, visible tails with offscreen starts, drag preview, move
confirmation/cancellation and one-step move undo are also covered. `--hitsounding-performance` compares cold
setup and warm pointer/render work with Mapping on the same mixed-object fixture,
including allocations and committed-conversion reuse.

`FruitsAtelier.App.exe --render-check --hitsounding-render-check` includes selector
shortcut hover hints and renders English
and Chinese at 980×620 and 1440×900 under `artifacts/tests/hitsounding-native`,
including Mapping BPM flags and Hitsounding timing tracks.
Run the object-timeline, docking and hitsound regressions when changing this view,
because its note rendering, layouts and sample resolution share those boundaries.

The window-preferences check covers shared mapset workspace selection across difficulty
switches, Library navigation and restart, including automatic sound-library loading. Hitsounding checks also cover directional
snap alignment from off-grid timestamps, Dock toggle input priority, volume popover
mouse/keyboard/wheel input and non-seeking lane labels. Playback-line checks include
playback-time dragging and the fixed lazer line.

The Hitsounding panel regression also covers letter-only Note based labels, selection
without seeking, and storyboard sound clipboard, marquee, snap movement, shared file
edits and undo.

## Timing clipboard feedback

The timing clipboard checks cover F6 green-line copies pasted into Mapping and
Hitsounding across difficulties and separate maps, original timestamps and sample
fields, coincident red-point preservation, malformed input and destination undo.
The native check includes cross-map Hitsounding paste and undo. Hitsounding panel
checks also verify internal sound copies supersede previously copied timing text.

`App.Tests --timing-feedback-check` covers selected-row and empty-list context
menus, valid/invalid clipboard contents, copy feedback expiry, draft paste undo,
and stale asynchronous clipboard responses at normal and half window scale.
In Mapping and Hitsounding, it checks paste and undo when the seventh of eight
copied objects starts a new combo. It also verifies that malformed timing rows
cannot trigger a paste of previously copied objects.
`FruitsAtelier.App.exe --render-check --timing-clipboard-render-check` checks the
one-second popup and its fade, plus copy/paste menus in English and Chinese at
96/144/192 DPI. Captures go to `artifacts/tests/timing-clipboard-native`.

`App.Tests --hitsounding-notes-check` checks pale red locked-track backgrounds, sound selection rectangles starting in locked tracks while excluding locked sounds, unchanged Notes highlighting during sound selection, per-track locking, Draw-only Notes
creation and snapped previews at the canvas centre, marquee selection in both tools, atomic matching/empty/conflicting clipboard
pastes, slider head/tail timing, reverse shortcuts, undo/redo and cancellation in
English and Chinese. It checks linked highlights for Notes selections in both
display modes and after Ctrl+Left/Right navigation. It also compares slider head, repeat, tail and body
highlights with Mapping and checks W/E/R on single and grouped Notes, selected
slider edges, whole sliders and locked addition tracks in both profiles.

The Hitsounding panel check also covers grouped addition previews retaining their
mode-specific dimensions in both display modes and tools,
atomic rejection of incomplete destinations, cancellation, release commits, undo and
Shift-arrow playback navigation. The Notes check verifies retained originals with
translucent single/group previews and pointer capture. SB checks cover group retiming
and undo. Native Hitsounding captures include single and grouped sound ghosts.


## Testplay mod combinations

`App.Tests --testplay-mods-check` checks shared Preview/Testplay selection,
mutual exclusions, AR/CS, configured clock rate, settings persistence, content
isolation, Hidden fade timing, and dock layout restoration.
`Audio.Tests --mod-speed-check` checks both pitch-preserving custom speed and
DT/HT pitch-adjusted output frequency and duration using in-memory PCM.

`FruitsAtelier.App --testplay-render-check` also renders text mod controls and
Hidden/Flashlight gameplay at compact and wide sizes in English and Chinese,
and checks native Flashlight mask pixels. Set `FRUITS_TEST_SKIN` to a skin
directory to inspect its real HUD mod artwork. The check does not save that skin
preference. Output remains under `artifacts/tests/testplay-native/`.

`App.Tests --library-exit-check` verifies Library exit confirmation, cancellation,
input isolation and navigation in English and Chinese. On macOS,
`bash Run-Editor-Mac.command --smoke-check --library-exit-check` captures the
confirmation in both languages under `artifacts/macos-check/library-exit`.


`App.Tests --storyboard-drop-check` covers external and Audio Library drops,
single-file admission, timing snap, retained encoded audio after source deletion,
copy/cut/paste, deferred save materialization, shared-reference retention, final
reference cleanup, undo/redo and resource metadata roundtrips. The
check also covers clean-state restoration after drop/delete, preservation of
pre-existing empty Events sections and repeated saves of source-less maps. The native
Hitsounding check captures dropped SB audio after its source has been removed.
The simplified synchronization check covers secondary button hover, compact text
and reaching normal close validation from a pending review.

Storyboard drop checks also verify snapped hover previews, multi-file preview
rejection and full-width Precise HS movement. Library file checks verify that
moving files within their current directory does not reload the list or interrupt
audition.
