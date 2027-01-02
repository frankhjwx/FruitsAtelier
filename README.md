# FruitsAtelier

![FruitsAtelier](assets/branding/wordmark-en.svg)

**English** | [简体中文](README.zh-CN.md) | [日本語](README.ja.md) | [한국어](README.ko.md)

An independent osu!catch beatmap editor for Windows, macOS and Linux. Find a track, shape a pattern, and play it back—all in one workspace.

[Website](https://fruitsatelier.himiko.moe/) · [Download](https://github.com/frankhjwx/FruitsAtelier/releases/latest) · [Discord](https://discord.gg/Dwe7bshYHY)

**Current version: 1.7.1**

![FruitsAtelier's editing canvas, object timeline, and Catch preview](assets/screenshots/twin-bloom.png)

*Gardens — Twin Bloom · Yumeno Himiko [Double Radiance].*

## Make your next Catch beatmap

- **Start from your library.** Browse and search osu!stable Songs, import folders or `.osz` archives, and resume saved projects. Work on multiple difficulties in tabs; Library names stay visible while stars calculate in the background, then sort by descending rating. [Check for beatmap updates](docs/WORKSPACE.md#online-difficulty-updates) in the Library. Review the differences and confirm which `.osu` files to replace. You can turn off online checks in **Settings → General**.
- **Shape patterns directly.** Place fruits and banana showers on a vertical canvas where horizontal position is Catch placement and vertical position is time. Pan and zoom, then move, duplicate, flip, and delete selections with undo and redo. Press **Ctrl+Shift+R** to preview a rotation. On the Catch canvas, each standalone fruit and each slider endpoint stays at its original time.
- **Tune timing and hitsounds.** Edit red and green timing points, tap tempo, resnap objects, and hear the beat metronome. Set new combos and hitsounds, including individual slider edges. Hitsound Copier (Beta) copies samples from another difficulty, with a preview before applying.
- **Listen, preview, and testplay.** Play MP3, OGG, and WAV with hitsounds at 10%, 25%, 50%, 75%, 100%, or 150% speed. Share difficulty, visibility and speed mods between Preview and Testplay; testplay from the current position with configurable movement keys, dash, combo feedback, and optional autoplay. Enable Varispeed in Audio settings to make music pitch follow playback speed.
- **Record a video.** Open [View → Recording Panel](docs/RECORDING.md) to trim an autoplay or storyboard clip and export an H.264 MP4. Choose music, hitsounds and storyboard samples independently.
- **Use your own skin and language.** Load osu!stable skins or import `.osk` files. The interface supports English, Simplified Chinese, Traditional Chinese, Japanese, Korean, Russian, Spanish, French, German, Polish, Dutch, Filipino, Indonesian, and Thai.
- **Customize the editor.** Choose a preset or create a custom theme under **Settings → Appearance**. Preview your colours in the Library, Mapping Canvas and Testplay before applying them.
- **Keep editing, then export.** Save projects to retain editable sliders and difficulty data. Export `.osu` difficulties or `.osz` sets, and synchronize linked difficulties with osu!stable. Review conflicting external changes and restore saved difficulty snapshots from Version history.
- **Manage media and colours.** Use the Media dock to assign backgrounds and videos, set video offsets, and synchronize media across difficulties. Browse the mapset root or opt into subfolders, and generate a previewable 3–8-colour combo palette from the background. Fine-tune it by picking colours from the image with a magnifier, and review luminance warnings before keeping your changes.
- **Work in Hitsounding.** Edit sound tracks, copy red/green timing selections between difficulties, and generate beat-spaced volume ramps between compatible green points. Kiai supports red and mixed red/green timing selections. Sound selection can start in a locked track and includes only unlocked tracks. Move selected Notes, additions and SB sounds with translucent previews and edge scrolling. Placement defaults preserve existing addition banks and Auto inheritance. Step between selected notes with Ctrl+Left/Right, and use W/E/R to edit additions on individual slider edges. Each difficulty remembers its Hitsounding view settings.
- **Compare difficulties and sections.** [Catch (Multiview)](docs/EDITOR_UI.md#catch-multiview) shows up to four difficulties from one mapset, two different maps or two positions in the same difficulty. Turn off **Sync timelines** to scroll difficulties independently. Click or scroll in a lane to switch playback and both timelines to it. Drag selected objects between lanes to copy them. On exit, save or discard changes per difficulty or all at once.
- **Customize your controls.** Switch Catch/osu!Legacy with the Mapping Canvas selector and configure keyboard commands in Settings → Key Bindings, with separate Default/Lazer profiles and matching tool hints.

## Tools built for Catch

- **Auto NC.** Hover over New Combo and open **Configure NC…** to group notes by measures or beats. Press Q on selected notes to override automatic grouping.
- **Aspire mapping.** Enable **Aspire mapping mode** in **Settings → Experimental**, then click **Aspire** on the Catch canvas. Draw dodge corridors, fill outlines and image masks with fruits, or set a BPM multiplier for a slider.
- **FSliders.** Draw horizontal movement over time with control points, Bézier handles or a freehand stroke. Add repeats or convert selected Legacy Sliders into separate FSliders in one undo step. FSliders export as ordinary osu! sliders. Projects retain the editable curves.
- **Collab Mapping.** Share section assignments as a CSV file. Import the list in the receiving difficulty, review the ranges and choose **Sync references** to copy objects from the other difficulties in the project.
- **Flow Snap.** Enable it in **Configure DS…** to preview the next beat of a pattern. Follow the guide to place a fruit or shape a new FSlider. Hold Alt to pause the assist.
- **Direct droplet editing.** Select individual slider fruits and droplets, drag them horizontally, or enter their X positions. Use grid and distance snapping to refine their spacing.
- **Randomization and derandomization.** Compensate TinyDroplet randomness for NM or HR, or customize randomization strength and seed. Inspect the result in both preview modes when targeting HR.
- **DPB and Distance Snap.** Set Distance Per Beat as the horizontal spacing reference, with up to eight simultaneous distance presets for different patterns. Beat Snap controls time, while Grid Snap controls horizontal alignment.
- **Movement indicators and analysis.** Read incoming and outgoing spacing and see Stand, Walk, Dash, and Hyperdash connections on the canvas. Use the whole-song Movement strain graph to find and jump to demanding sections. AiMod checks Catch object snapping, timing, resources and mapset metadata. The visible AiMod panel refreshes automatically after edits.
- **Editable streams and stacks.** Turn a slider curve into a fruit stream at a chosen beat subdivision, or an alternating stack with a variable width envelope. Keep the parent curve editable, adjust individual fruits, or separate the pattern into independent fruits. Both export as hit circles.
- **[Pattern Searcher](docs/EDITOR_UI.md#pattern-searcher).** Open **Layout → Pattern Searcher** to find demanding passages, filter consecutive notes by DS or speed, or find repeats and mirrors of a selection. Double-click a result to jump to it and select the objects.
- **Pattern Gallery.** Save independent pattern snapshots, browse skinned previews, drag them into another map at its BPM, and share `.fpt` packages. [Edit patterns](docs/PATTERN_GALLERY.md) in the main canvas while retaining your current map's unsaved work.

Catch `.osu` import supports versions 7–14 and stable-compatible lazer v128. Version 7 maps retain v7 on export to preserve their slider ticks; other maps export as v14. Video and storyboard playback follows the song transport in the mapping canvas, Catch preview and testplay, including storyboard samples and gameplay triggers. Preview hitsound triggers follow actual sound playback; seeking alone does not activate them.

## Get started

### Windows

1. Download the Windows x64 ZIP from [Releases](https://github.com/frankhjwx/FruitsAtelier/releases/latest).
2. Extract the entire ZIP and run `FruitsAtelier.exe`. Keep the extracted files together. The package includes .NET; Windows 10/11 and DirectX 11 are required.
3. Follow the first-launch setup to choose folders, language, skin, audio, and testplay settings. These options remain available in **Library > Settings**.
4. Import a beatmap or create a new project, then open a difficulty to start editing.

Updater-enabled installations can use **Settings > Application updates > Check for updates**, then download, save, and restart. Keep projects and custom skins outside the application's `current/` folder.

### macOS

Build from source with .NET SDK **10.0.400** and Xcode Command Line Tools. From the repository root:

```bash
bash scripts/Install-Mac-SDK.sh
./Run-Editor-Mac.command
```

Install the [recording encoder build tools](docs/RECORDING.md#building-the-encoder) before packaging. Run `bash scripts/Publish-Mac.sh` to create a standalone app. See the [macOS guide](docs/MACOS.md) for details.

### Linux

Download the Linux x64 tarball and checksum from [Releases](https://github.com/frankhjwx/FruitsAtelier/releases/latest). On an X11 or XWayland desktop, verify and extract the tarball and run `./FruitsAtelier/FruitsAtelier.Linux`. See the [Linux guide](docs/LINUX.md) for download, dependencies and source builds.

## Learn the editor

The [user manual](docs/USER_MANUAL.md) covers setup, editing, saving, and testplay. The [keyboard and mouse reference](docs/KEY_BINDINGS.md) lists the full controls.

In the regular editor, **Ctrl+S** also updates linked `.osu` files after export. In **Catch (Multiview)**, it saves only the active difficulty to your workspace. Use **Ctrl+Alt+E** to open the export choices.

Workspace `.catchdiff` files retain authoring data; older `.catchproj` projects can also be opened. Keep the complete project folder and referenced resources. Version history lets you compare snapshots and restore a difficulty; its retention policy normally limits history to 30 days and 100 rounds per project. See [synchronization and recovery](docs/SYNCHRONIZATION.md) for details.

Join [Discord](https://discord.gg/Dwe7bshYHY) to try the editor and share feedback. Report bugs on [GitHub Issues](https://github.com/frankhjwx/FruitsAtelier/issues), or [contact me on osu!](https://osu.ppy.sh/users/1806962).

## Development

The editor uses C# 12 and .NET 10. Windows source builds use SDK **10.0.400**, pinned in `global.json`; run [Run-Editor.cmd](Run-Editor.cmd) to build and launch. macOS scripts use the SDK pinned under `macOS/`.

- [Building and testing](docs/TESTING.md) · [Packaging and releases](docs/RELEASING.md)
- [Editing controls](docs/EDITOR_UI.md) · [Workspace and files](docs/WORKSPACE.md)
- [Project archives](docs/PROJECT_ARCHIVES.md) · [Synchronization and recovery](docs/SYNCHRONIZATION.md)
- [Pattern Gallery](docs/PATTERN_GALLERY.md) · [Hitsounds](docs/HITSOUNDS.md)
- [AiMod](docs/AIMOD.md) · [Mapset Verifier](docs/MAPSET_VERIFIER.md)
- [Editing performance](docs/EDITING_PERFORMANCE.md)
- [Architecture](docs/ARCHITECTURE.md) · [Project model](docs/PROJECT_MODEL.md) · [File format](docs/STABLE_FORMAT.md)
- [Localization](docs/LOCALIZATION.md) · [Third-party licenses](THIRD_PARTY_NOTICES.md)

Technical documentation and the user manual are maintained in English.

## Credits

- [ppy/osu](https://github.com/ppy/osu) — osu!catch algorithms and reference behavior for conversion, gameplay, difficulty calculation, and compatibility.
- [Naxesss/MapsetVerifier](https://github.com/Naxesss/MapsetVerifier) — the external beatmap verification engine used by the Mapset Verifier panel.
- [Exsper/osucatch-editor-realtimeviewer](https://github.com/Exsper/osucatch-editor-realtimeviewer) — inspiration for real-time Catch gameplay preview while mapping.
- [Phob144/DropletDerandomizer](https://github.com/Phob144/DropletDerandomizer) — inspiration for droplet derandomization and authoring Catch slider patterns.

## License

FruitsAtelier's original source code is licensed under the [MIT License](LICENSE). Third-party code and assets retain their own licenses; see [third-party notices](THIRD_PARTY_NOTICES.md) for attribution and retained license texts. In particular, the included osu! resources under CC BY-NC 4.0 retain their non-commercial restriction, and SoundTouch.Net remains under LGPL-2.1-or-later.
