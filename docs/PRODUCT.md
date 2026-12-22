# Features and Files

FruitsAtelier edits osu!catch beatmaps on a time–X canvas and previews object placement alongside music. The application has separate Windows and macOS desktop hosts.

## Editable objects

| Object | Editing |
| --- | --- |
| Fruit | Place, move, and delete at a specific time and X position |
| FSlider | Define a path with increasing-time anchors and Bezier handles; mix straight and curved segments and repeat spans |
| Legacy Slider | Preserve imported L/B/P/C paths and samples; convert to FSlider to edit nodes |
| Banana shower | Edit start and end times; individual banana positions come from the beatmap RNG |

The main canvas and right-hand preview show converted Fruit, Droplet, TinyDroplet, and Banana objects. FSliders generate the corresponding Catch slider sequence; auxiliary anchors do not add ticks.

Converting a Legacy Slider to FSlider preserves its parent ID, source order, span count, and sample information. Conversion is constrained by path boundaries, SV, and the shared repeat path. On failure, the original object is retained and the reason is displayed.

See [Editing Controls](EDITOR_UI.md) for shortcuts, selection, and control-point operations.

## Files

| Format | Purpose |
| --- | --- |
| `.osz` | Open a beatmap archive with its difficulties and associated resources |
| `.osu` | Read v7–v14 and stable-compatible lazer v128, Mode=0 or Mode=2; export Catch Mode=2, retaining v7 for v7 maps and v14 otherwise |
| `.catchproj` | Compatible editor project format containing nodes, handles, timing, imported context, and resource references |
| `.catchdiff` | Workspace project manifest and separate difficulty documents; see [Workspace](WORKSPACE.md) |
| `.faz` / `.fad` | Portable editable project / difficulty archives; see [Project archives](PROJECT_ARCHIVES.md) |
| `.fpt` | Portable Pattern Gallery package |
| `.csv` | Share section assignments and time ranges in [Collab Mapping](EDITOR_UI.md#collab-mapping) |
| `.osk` | Import Catch skin images and configuration |
| `.mp4` | Export autoplay or storyboard clips from the [Recording Panel](RECORDING.md) |

Projects reference audio by path. Preserve the relative resource locations when moving a project. Exporting `.osu` quantizes times and path coordinates and reports read-back results; save the editor project to retain editable data.

## Current scope

Supported features include multiple timing points, inherited SV, beat snapping, batch object operations, undo/redo, [14 interface languages](LOCALIZATION.md#language-tables-and-new-entries), and MP3 / OGG / WAV playback and seeking. The preview uses AR, CS, and the selected skin to display objects and hyperdash markers.

Song playback supports 10%, 25%, 50%, 75%, 100%, and 150% speed. Hitsounds keep their original speed. Preview and Testplay share difficulty, visibility and speed mods. Varispeed and DT/HT change music pitch with playback speed. Other speed changes preserve pitch. Testplay starts from the selected position with its configured lead-in and supports movement, dash, combo feedback, pause and autoplay. Preview and testplay animate fruit and banana sprites and catcher effects; the editing canvas uses static sprites. Slider-to-stream conversion retains editable geometry and exports individual fruits.

The Media dock assigns backgrounds/videos, synchronizes media between difficulties, and generates background-based combo-colour palettes. Hitsounding provides per-track editing, cross-difficulty timing-point paste and beat-spaced volume ramps. Library names remain visible while background star calculations complete. Keyboard commands are configurable separately for Default and Lazer profiles.

Video and storyboard playback follows the song transport, including storyboard samples and gameplay triggers. Timing editing and bookmarks are described in the editing controls guide. See the [user manual](USER_MANUAL.md) for a concise feature guide and keyboard reference.
