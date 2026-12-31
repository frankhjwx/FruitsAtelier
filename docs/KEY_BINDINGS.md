# Keyboard and mouse shortcut manual

In Compose, Tab toggles the Catch and osu! canvases. In Catch (Multiview), Tab returns to Catch.
In Multiview, **Ctrl+C** and **Ctrl+X** activate the lane containing the selection. Use **Set active** on the destination lane before pressing **Ctrl+V**. Text fields, dialogs and Testplay retain their own Tab actions.
See [osu! canvas](EDITOR_UI.md#osu-canvas) for native slider controls and distance spacing.

This reference describes the current factory-default bindings. Bindings depend on the active page,
focused field, selected object and drawing state. For differences from osu!stable
and proposed additions, see the [compatibility review](KEY_BINDINGS_REVIEW.md).

## Reading the tables

- `Ctrl` also accepts Command on macOS. `Alt` corresponds to Option. Some Mac
  keyboards require Fn for function keys.
- Number shortcuts use the main number row. UI scale accepts main-row and keypad plus/minus.
- Unless stated otherwise, editing shortcuts apply in Compose, outside text
  fields and dialogs, after releasing a drag and finishing a drawing draft.
- Selection-dependent commands require a compatible selection. Lock Notes blocks
  moving, reshaping and deleting existing objects, but allows selection, playback,
  placement, flags and undo/redo.
- Keyboard command bindings are configurable in **Settings → Key Bindings**, independently for Default and Lazer. The tables below describe factory defaults.

## Hitsounding

Valid **Hitsound Set** and **Volume** values on a selected timing interval take effect as you type. Press **Enter** to finish or **Esc** to restore the original value.

In Hitsounding, **5** adds an inherited timing point at the playhead or selects the one already at that millisecond.
**F** toggles Notes highlights for the selected sound tags.
**Ctrl+Left/Right** selects the previous or next sound-editable note beyond the
current selection. Slider repeats count as notes. Slider ticks and SB samples
are skipped. With no selection, the keys seek bookmarks in Default or parent
starts in Lazer. **Alt+Shift+Left/Right** in Default and **Alt+Left/Right** in
Lazer seek bookmarks even with a selection.
Left/Right and Shift+Left/Right follow Mapping navigation for the active Default/lazer profile,
including during drags. J/K moves the unlocked Notes, addition or SB selection by one Snap step.
Shift+Q/W/E/R sets Sampleset to Auto/Normal/Soft/Drum; Ctrl+Q/W/E/R sets Additions.
Q/A/S/D changes selected banks only. W/E/R toggles Whistle/Finish/Clap on selected
Notes, including a selected slider edge, or on the selected fruit event in the
sound tracks. The corresponding addition track must be unlocked.
Customize these bindings in Settings; selector hover hints show the active bindings.
See [Hitsounding controls](HITSOUNDS.md) and [Mapping command coverage](HITSOUND_MAPPING_PARITY.md)
for navigation, selection, volume ramps and timing drafts.

## Experimental lazer editing

Enable **Settings → Experimental → lazer editing**, then Apply, to use these
Compose overrides. The remaining tables describe Mapping controls. Existing
FruitsAtelier commands without a conflicting lazer assignment remain available;
testplay and focused text/dialog controls retain their own bindings. Testplay key
assignments and Mapping view preferences are preserved when switching modes.

| Input | lazer Compose action |
| --- | --- |
| T / Y | Toggle Distance Snap. Y remains an alias. |
| Alt+Left / Alt+Right | Seek previous / next bookmark. |
| Ctrl+Left / Ctrl+Right | Move selected objects by one X unit; with no selection, seek the previous / next parent start. |
| Ctrl+Shift+Left / Ctrl+Shift+Right | Seek previous / next sample point: slider head, first-span midpoint, reverses and tail, or the neighbouring parent's tail/start. Samples are edited through the existing sample controls. |
| Up / Down | Previous / next timing point. Backward navigation while playing allows one second at the current playback rate. |
| F3 / F4 | Open Timing / Song Setup. |
| - / = | Compress / expand canvas time spacing without changing its horizontal scale; available in both editing modes. |
| Alt+Q/W/E/R | Set the additions sampleset to Auto / Normal / Soft / Drum. |
| Ctrl+J | Reserved; use the slider's menu action to extend it. |
| Ctrl+wheel | Cycle beat-divisor presets within the current family. |
| Shift+1–9 | Select the corresponding divisor family. |
| Wheel / Left / Right | Seek along the lazer beat grid; Shift uses a coarser lattice. Playback seeks use the upstream BPM-dependent seek-distance adjustment. |
| Z / V | Seek first object / maximum object end; pressing at that boundary seeks song start / end. |
| Right-click object | Open its context menu. |
| Right-click away from draft points in Legacy or Pen mode | Finish the FSlider. |
| Shift+right-click object | Delete the object. Middle-click also deletes on the object timeline. |
| Middle-button drag on canvas | Pan horizontally without seeking, bounded by the enlarged game screen. |
| Middle-button drag on empty object timeline | Marquee selection. |
| Shift+click object timeline | Select the full range from the selection pivot; Ctrl adds it to the current selection. |
| Alt+wheel over canvas | Scale both axes together around the fixed catch line, with 200 ms easing; 25%–100% while locked, up to 200% when unlocked. |
| Ctrl+Alt+wheel | No Compose action. |

Ctrl+wheel uses the common family `1, 2, 4, 8, 16`, the triplet family
`1, 3, 6, 12`, or the integer divisors of a selected custom divisor. Short paused
seeks ease over 300 ms; running playback and jumps beyond 5000 ms seek immediately.
These view and navigation operations do not alter beatmap AR or content.

Alt+wheel over the upper object timeline changes its normalized zoom by 0.02 of
the allowed range per notch, easing over 200 ms. The visible range starts at
6000 ms and is limited to 500–10000 ms, bounded by song length. Mapping retains
its separately saved timeline scale.

Fruit/FSlider/Banana aliases F/B/N, Ctrl+M, Ctrl+G, Shift+F and the Stream/Stack
and merge shortcuts retain their FruitsAtelier functions. Commands that lose a
Compose shortcut remain accessible through their existing menus and controls.

## Files and pages

| Keys | Action |
| --- | --- |
| Alt+Enter | Toggle fullscreen and save the preference. Available in Library, Settings and testplay as well as the editor. |
| Ctrl+O | Choose a difficulty in the current project. |
| Ctrl+Shift+O | Open a supported beatmap, archive or project file. |
| Ctrl+S | Save the project and update linked exported difficulties. In Catch (Multiview), save only the active difficulty to the workspace. |
| Catch (Multiview) — Tab or Esc | Return to Catch when idle. Esc dismisses an open picker, menu or gesture first. |
| Compare maps picker — Page Up / Page Down | Move one page through the results. |
| Compare maps picker — Enter | Load the selected difficulty. |
| Ctrl+L | Confirm rollback of the current difficulty to its previous saved version. Requires a workspace save history; unavailable after only the first save. Undo restores the edits from before rollback. |
| Ctrl+Alt+E | Open export choices from Compose or Timing, outside focused Timing fields and modal dialogs. |
| Ctrl+Tab / Ctrl+Shift+Tab | Next / previous difficulty. Press Esc to collapse expanded difficulty tabs. |
| F1 | Return from Timing to Compose / Details. |
| F3 | Open the Timing page. |
| F4 | Open Song Setup. |
| F5 | Start testplay at the playhead with the configured lead-in. |
| Ctrl+Shift+A | Open or refresh AiMod for the current difficulty. |
| F6 | Open Timing and Control Points. |
| F12 | Copy the current editor window content to the system clipboard as an image, including visible dialogs or testplay. Paste it into a chat or image editor. |
| Esc | Dismiss the current field, popup, menu or gesture first. From idle Compose, request return to Library; from Timing, return to Compose. Unsaved changes can prompt. In the Library main view, open the exit confirmation; Enter or Esc cancels it. |

F2 has no Compose page action. It has a separate meaning during testplay.
Windows Alt+F4 requests closing the application window; use Esc to return to
Library. Finish a text edit with Enter before using page or file commands.

## Tools and selection

| Keys | Action |
| --- | --- |
| 1 | Select tool. |
| 2 / F | Fruit tool. |
| 3 / B | FSlider tool. |
| 4 / N | Banana Shower tool. |
| Ctrl+A | Select all parent objects. |
| Ctrl+X / Ctrl+C / Ctrl+V | Cut / copy / paste selected parent objects. |
| Ctrl+D | Clone the selection, positioning its earliest start one measure after the last selected start. |
| Delete | Delete selected objects or selected slider controls. On macOS, Backspace also works outside text fields. |
| Ctrl+Z | Undo. |
| Ctrl+Y / Ctrl+Shift+Z | Redo. |
| Ctrl+H | Mirror selected objects around X=256. |
| Ctrl+Shift+R | Open **Rotate by** with a live preview. Enter confirms the rotation and Esc cancels it. |
| Ctrl+comma / Ctrl+period | Rotate by −5° / +5° on the Catch canvas or −90° / +90° on the osu! canvas. |
| Ctrl+Shift+Left / Ctrl+Shift+Right | Move selected objects by the current horizontal grid step. |
| J / K | Move selected objects earlier / later by one current Snap subdivision, using the earliest selected start's BPM. |
| L | Toggle Lock Notes. |

Catch rotation preserves the time of each standalone fruit and both endpoints of each FSlider, including in mixed selections. See [rotation controls](USER_MANUAL.md#rotation-and-selection) for curve restrictions.

Undo and redo keep the current tool. Changed or removed objects lose their selection;
unchanged selected objects retain it. Restored objects are not automatically selected.
When all affected positions are outside the canvas, undo/redo reveals the nearest affected position. Visible changes keep the viewport in place. When no history step is available, selection stays unchanged. Existing slider controls
are edited in Select; B / 3 clears selection and prepares a new FSlider.

Object paste works across difficulties in the current mapset and aligns the earliest
copied start to the playhead. Copy also writes an osu! timestamp reference to the
system clipboard. Slider controls use their own editing selection; the object
clipboard works on complete parent objects.

During an FSlider draft, 1–4 finish valid geometry (or cancel insufficient geometry)
before changing tools. Pressing 3 prepares another slider. Shift+1–9 remains
available during drafting. An unfinished Banana Shower is cancelled on a tool
change. Other shortcuts may be blocked until the draft or drag ends.

## Playback, navigation and bookmarks

| Keys | Action |
| --- | --- |
| Space / C | Play / pause. Available while holding a canvas or upper-timeline marquee. With beat snapping enabled, pausing aligns to the nearest current Snap grid line; see [pause behavior](EDITOR_UI.md#playback-pause-snapping). |
| X | Seek to song start and play. |
| Home | Seek to song start without forcing playback. |
| Z | Seek to the first object's start; if already at or before it, seek to zero. |
| V / End | Seek to the end of the last object by start order; if already at or after it, seek to song end. |
| Left / Right | Seek earlier / later by one full beat during playback. While paused, move to the preceding / following Snap grid line, including timing boundaries. |
| Shift+Left / Shift+Right | Seek four full beats during playback. While paused, move four Snap grid lines in the chosen direction. |
| Up / Down | Next / previous timing point, including inherited points. |
| Ctrl+Up / Ctrl+Down | Increase / decrease speed by 25 percentage points, within 10%–150%. |
| Ctrl+Shift+Up / Ctrl+Shift+Down | Increase / decrease speed by 5 percentage points. |
| Ctrl+B | Add a bookmark at the playhead. |
| Ctrl+Shift+B | Remove the nearest bookmark within two seconds. |
| Ctrl+Left / Ctrl+Right | In Compose, move selected objects by one X unit; without a selection, seek the previous / next bookmark. Timing always navigates bookmarks. |
| Alt+Left / Alt+Right | Open volume controls and select Master, Music or Effect. |
| Alt+Up / Alt+Down | Open volume controls and change the selected channel by five percentage points. |

Click the current timestamp to open Jump to time. It accepts milliseconds,
`mm:ss:ms`, and copied osu! timestamp references. There is no keyboard shortcut to
open it. Enter seeks; Esc cancels. Volume shortcuts also work during testplay.

## Snapping, combos and hitsounds

| Keys | Action |
| --- | --- |
| Shift+1 through Shift+9 | Set Snap to 1/1 through 1/9. |
| Ctrl+M | Cycle 1/3, 1/4, 1/6, 1/8; start at 1/3 from another divisor. |
| Ctrl+1 / Ctrl+2 / Ctrl+3 / Ctrl+4 | Set horizontal grid spacing to 4 / 8 / 16 / 32. |
| G | Cycle those horizontal grid spacings. |
| T | Toggle Grid Snap in Compose. In Timing, T is tap tempo. |
| Y | Toggle Distance Snap. |
| Hold Alt | Temporarily invert Distance Snap and pause Flow Snap. |
| Hold Shift | Temporarily invert horizontal Grid Snap, unless Alt is also held. |
| Q | Toggle New Combo for the selection or placement state. On selected notes, Q overrides Auto NC. |
| W / E / R | Toggle Whistle / Finish / Clap for the selection or placement state. |
| Shift+Q/W/E/R | Set the normal sampleset to Auto / Normal / Soft / Drum for the selection or placement state, in both editing modes. |
| Ctrl+Q/W/E/R | Set the additions sampleset to Auto / Normal / Soft / Drum for the selection or placement state, in both editing modes. |

The standard Snap choices are 1/1–1/9, 1/12 and 1/16. The last two are accessible from
the Snap slider or Ctrl+wheel. [Settings → Experimental](EDITOR_UI.md#settings)
adds 1/24, 1/32 and 1/48; Ctrl+wheel can reach them within their doubling/halving
families. Beat snapping is independent of Slider Tick Rate.

## [Aspire mapping](EDITOR_UI.md#aspire-mapping)

| Keys | Action |
| --- | --- |
| Ctrl+click a Draw edge | Insert an anchor without changing the curve. |
| Ctrl+click a corridor line / handle | Insert a control / create a red segment boundary. |
| Double-click an interior corridor control | Toggle the segment boundary. |
| Ctrl+C / Ctrl+V with a cut selected | Copy a path or brush stroke, then paste into the same grid or another selected grid. |
| Delete with a cut selected | Remove only that path. |
| Esc | Cancel the current drag or return from a selected path to its grid. |
| Ctrl+Z / Ctrl+Y in Image mask | Undo / redo edits in the dialog. |

## Slider editing

| Keys | Action |
| --- | --- |
| Enter | Finish a point-based slider draft. |
| Left-drag upward in Freehand mode | Draw an FSlider. Release to finish. |
| Wheel / Shift+wheel while drawing freehand | Scroll through time / take larger steps. Alt+wheel zooms. |
| Ctrl+right-click the tail after placing the head | Draw a straight FSlider in Legacy or Pen mode with Flow Snap enabled. |
| Hold Ctrl when releasing a Freehand stroke | With Flow Snap enabled, join the endpoints with a straight line. |
| Esc | Cancel a draft or active gesture. |
| Shift+F | Immediately open the long-press actions for a slider under the canvas pointer, or a selected slider visible on the canvas. Selection from the upper object timeline is supported; a selected target retains the complete selection. **Convert to FSlider** converts each selected Legacy Slider separately in one undo step. |
| Edit → Toggle straight / curved point | Toggle the selected control between straight and curved. |
| Ctrl+Shift+I | Insert a control on the curve under the pointer in Compose. |
| Ctrl+= / Ctrl+- | In Compose, add or remove a reverse on each selected slider. With no slider selected, change UI scale by 25 percentage points within 50%–200%. |
| Ctrl+G | Reverse the selection in time, including each slider’s own path. A single FSlider retains its time range and repeats. |
| Ctrl+J | Extend the selected FSlider to the pointer at a valid later canvas time. |
| Ctrl+Shift+F | Open/focus the Stream/Stack dock, adding it if closed. Existing patterns retain their mode; ordinary sliders start on Stream. |
| Ctrl+Shift+M | Open/focus merge controls in Slider Inspector. Select at least two consecutive circles/sliders to merge. |

The Stream/Stack dock previews its output on the main canvas. Valid parameter
changes apply with project undo; graph and snap drags commit on release. A stream
retains an editable slider parent and exports fruit objects. **Break into Fruits**
is an explicit action that creates independent editable fruits.

Holding a selected object retains the complete selection for batch slider actions.
Merge offers straight segments and a curved path; a selection containing a curved
slider offers only the curved path. A selected banana shower blocks merging.
Enter applies the merge; Esc cancels. Saving stores the resulting slider without
the original objects; reopening cannot restore them, while session undo remains
available.

Ctrl+L restores the previous saved version with confirmation. Ctrl+J and Ctrl+Shift+I have editor-specific meanings; do not assume
osu!stable behavior. Ctrl++ (Ctrl+Shift+= on a US keyboard) and Ctrl+keypad plus/minus
follow the same selection rules. You can also drag the final tail in the object timeline to change repeats.
Scale changes use the saved 50%–200% range in 25% steps, outside text fields,
dialogs and active gestures.

## Mouse combinations

| Input and location | Action |
| --- | --- |
| Wheel over canvas, object timeline or overview | Up seeks earlier; down seeks later. One notch is a Snap subdivision while paused, or a whole beat while playing. |
| Shift+wheel | Seek four times the normal wheel distance. During marquee selection, wheel seeking remains single-step. |
| Ctrl+wheel over canvas or either timeline | Double / halve the current divisor within supported choices, stopping at the family boundary. |
| Alt+wheel over canvas | Scale X and Y together around the pointer's time, including when uniform scaling is unlocked. |
| Alt+wheel across the editor, including Catch Preview and the bottom overview | Adjust the selected Master, Music or Effect channel by five percentage points and show the volume overlay. Dedicated zoom surfaces keep their zoom binding. Library and Settings keep their normal scrolling. |
| Alt+wheel over object timeline | Zoom that timeline independently. |
| Alt+wheel over Timing waveform | Zoom the waveform time scale. Ctrl+wheel on the waveform currently does nothing. |
| Ctrl+Alt+wheel over canvas or object timeline | Wheel down advances Select → Fruit → FSlider → Banana Shower; wheel up reverses this cycle. |
| Middle-button drag over canvas | Pan vertically; also pan horizontally when uniform scaling is unlocked. |
| Ctrl+click object / Ctrl+marquee | Toggle selection / add objects to selection; slider control actions take priority when applicable. |
| Shift+drag object in upper timeline | Move without beat snapping. |
| Double-click an object in the upper timeline | Select it and seek to its start without changing content. |
| Ctrl+click bottom overview | Toggle a bookmark at the clicked time; clicking near an existing bookmark removes it. |
| Shift+drag bottom overview | Create a break interval. Esc cancels. |
| Right-click a break in bottom overview | Remove that break. |
| Ctrl+click in Pen mode | Add a straight segment. |
| Ctrl+click an existing slider control | Make it straight. |
| Ctrl+click within an editable slider's time range | Insert a control at the pointer; may change its shape. |
| Shift while adjusting a DS preset or Prev DS slider | Use 0.01 steps instead of 0.1. |
| Shift while dragging a Song Setup difficulty slider | Use 0.1 steps instead of whole units. |

Slider endpoint and timeline-tail drags accept ordinary wheel navigation, Ctrl+wheel Snap and Alt+wheel zoom; Space/C still plays or pauses. Release commits one edit; Esc cancels it.

Ctrl+Shift+wheel has no current canvas zoom binding. Alt+wheel over the canvas
changes zoom rather than DS presets. For right-click drafting, deletion and
double-click slider editing, see [Editing Controls](EDITOR_UI.md#fsliders).

## Timing page and F6 dialog

| Context and keys | Action |
| --- | --- |
| Timing page: T | Register a tempo tap. Apply timing commits the measured BPM and offset. |
| Timing page: hold Ctrl during metronome playback | Use three ticks per beat for Snap divisors divisible by three, two for other even divisors, otherwise one. |
| Compose or Timing: Ctrl+P / Ctrl+Shift+P | Open the timing draft and add a red / green point at the playhead. |
| Compose or Timing: Ctrl+I | Delete the current timing section, protecting the first red point. |
| F6 list: Ctrl+A | Select all visible rows. |
| F6 list: Ctrl+click / Shift+click | Toggle rows / select a range. |
| F6 list: Up/Down, Page Up/Down, Home/End | Navigate rows, eight rows per page step, or first/last row. Shift extends selection; Ctrl toggles the destination row. |
| F6 list: Ctrl+C / Ctrl+X / Ctrl+V | Copy / cut / paste `.osu` timing-row text. |
| Mapping or Hitsounding: Ctrl+V after copying F6 rows | Paste timing rows at their original timestamps, including across maps; green rows preserve coincident red points. |
| F6 list: Delete / Ctrl+I | Delete selected rows, protecting the first red point. |
| F6 list: Ctrl+P / Ctrl+Shift+P | Add a red / green point to the draft. |
| F6 list: Ctrl+Z / Ctrl+Y / Ctrl+Shift+Z | Undo / redo / redo draft changes outside a text field. |
| F6: Tab | Focus the first numeric field; while editing, Tab / Shift+Tab commits and moves to the next / previous field. |
| F6: Enter | Commit the focused field; when no field is active, apply the dialog as one undo step. |
| F6: Esc | Cancel the focused field first; otherwise discard and close the dialog. |
| Timing command confirmation: Enter / Esc | Apply / cancel. |

When using BPM stepper buttons, normal/Ctrl/Shift steps are 1/0.25/5 BPM.
Offset steps are 2/1/10 ms. Ctrl takes precedence if both Ctrl and Shift are held.
Slider velocity is preserved on import but has no editable precision shortcut.

Playback, time navigation, bookmarks, speed, undo/redo and difficulty switching
remain available on the Timing page outside its fields. Use the visible Snap bar
or Shift+1–9 / Ctrl+M there. Ctrl+Shift+Left/Right is inactive in Timing; return
to Compose before moving selected objects.

## Testplay

| Keys | Action |
| --- | --- |
| Left / Right | Move catcher, by default. |
| Hold Shift | Dash, by default. |
| Tab | Toggle autoplay. |
| Hold `~` / backtick for 300 ms | Dim the screen, then retry once from this session's start, including its lead-in, with the pause-menu Retry click. Release early to cancel; available while running or paused. |
| Ctrl+R | Retry from this session's start including its lead-in, retaining autoplay and speed. One retry per press; available while running or paused. |
| F3 | During autoplay, toggle speed between 1.0x and 1.5x. |
| Ctrl+Up / Ctrl+Down | During autoplay, increase / decrease speed by 25 percentage points, within 10%–150%. Works while paused too. |
| Ctrl+Shift+Up / Ctrl+Shift+Down | During autoplay, increase / decrease speed by 5 percentage points. |
| Esc / Ctrl+P | Open the pause menu / resume the session. |
| Space | Skip the opening empty time while Skip is available; clicking Skip also works. |
| Up / Down, Enter (pause menu) | Select Continue, Retry or Back, then activate it. |
| Ctrl+B / Ctrl+Shift+B | Add a bookmark / remove the nearest within two seconds at the live position. |
| F1 | Exit and return to the selected testplay start position. |
| F2 | Exit at the current testplay position. |
| Alt+arrows | Select and adjust volume channels as above. |
| Up / Down (active testplay) | Open volume controls and change the selected channel by five percentage points. |

Combo visibility is configured in **Settings → Testplay** and has no shortcut.

Change movement and dash in **Settings → Key Bindings → Testplay**. Choose Default or
Lazer, click a binding, press a key combination, then **Use binding**. Confirm any
conflicting assignment before replacing it. **Apply** saves the draft. Use the
recorder's mouse buttons to cancel or clear; Esc and Enter can be assigned too.
System shortcuts can intercept some combinations. See [Custom shortcuts](EDITOR_UI.md#custom-shortcuts).

## Recording Panel

Open **View → Recording Panel** to [preview and export a clip](RECORDING.md).

| Input | Action |
| --- | --- |
| Space | Play or pause the preview. |
| Left / Right | Pause and step one frame back or forward. |
| Home / End | Jump to the start or end of the trim range. |
| Enter / Esc in a numeric field | Keep the value or restore the previous one. |
| Esc | Cancel an active export or close the panel. |

## Text fields, Library and other dialogs

| Context and keys | Action |
| --- | --- |
| Text: Ctrl+A, Ctrl+C/X/V | Select all, copy/cut selection, paste at the caret. |
| Text: Left/Right, Home/End | Move caret; hold Shift to extend selection. |
| Text: Backspace / Delete | Remove selection or the previous / next character. |
| Compose numeric field: Enter / Esc | Commit / cancel. Tab / Shift+Tab commits and cycles fields. |
| Prev DS or X input: Enter / Tab / Esc | Commit / commit / cancel the live adjustment. Ctrl+Z ends and undoes a changed preview. |
| Song Setup: Tab / Shift+Tab | Cycle editable fields on the active tab. |
| Song Setup | Valid dock fields apply immediately with project undo; there is no dialog-wide Apply/Cancel. |
| Library: Ctrl+F | Focus and select the search text. |
| Library: F5 | Rescan local files and clear online check results. |
| Library update confirmation — Enter or Esc | Cancel without replacing any files. |
| Library: Enter | Leave a text field; with no field focused, open the selected map. |
| Pattern Searcher: double-click a result | Jump to the start of the match and select its objects. Slider events select the parent slider. |
| Pattern Searcher: Shift+wheel | Scroll horizontally in a narrow dock. |
| Custom theme preview: Esc | Discard the draft colours and return to Appearance. |
| Settings: Esc | Cancel key capture or field focus first, then close without applying pending drafts. |
| Export: Up / Down | Cycle export modes when no filename field is focused. |
| Export: Tab | Toggle filename focus for modes that accept a name. |
| Export: Enter | Leave filename editing first; with no field focused, submit the export. |
| Export: Esc | Close export choices. |
| Language dropdown in Settings | Up/Down chooses a language; Enter applies; Esc closes only the dropdown. Other background shortcuts are blocked while it is open. |
| DS configuration: Enter / Esc in base field | Leave base-field editing. Use Apply or Cancel for the dialog draft. |
| DS configuration: Esc outside base field | Cancel an active drag first; otherwise close the dialog. |
| Volume settings dialog: Esc | Close the dialog. |
| Media colour refinement: Esc | Discard the current refinement; in its luminance confirmation, return to refining. |
| Error dialog: Enter / Esc | Dismiss the error. |
| Unsaved-change confirmation: Enter / Esc | Cancel the pending operation; does not choose Save or Discard. |
| Slider import/conversion panel: Esc | Decline import conversion, cancel a running conversion, or dismiss its errors, as applicable. |
| Updates page: Esc | Leave the page. |

Text fields do not currently implement word navigation/deletion or general text
undo/redo. Dialogs consume background editing keys. Some Compose page/file keys
are processed before its numeric-field handler, so explicitly commit the field
before invoking those commands.

Unlocking canvas Zoom shows two persistent toolbar sliders, X above Y, each up to 200%. Object drawing and hit regions are capped at 100%. See [canvas scaling](EDITOR_UI.md#workspace).

## References

- [User manual](USER_MANUAL.md)
- [Editing controls and mouse gestures](EDITOR_UI.md)
- [Shortcut compatibility review and possible additions](KEY_BINDINGS_REVIEW.md)
- [osu!stable default shortcut reference](https://osu.ppy.sh/wiki/en/Client/Keyboard_shortcuts)
