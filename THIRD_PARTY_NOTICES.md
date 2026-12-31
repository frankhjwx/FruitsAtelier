# Third-party dependencies

FruitsAtelier's original source code is licensed under the [MIT License](LICENSE).
The third-party code, libraries, and assets described below retain their own
licenses. The project license does not replace their notices or grant additional
rights to those resources. Community-tool acknowledgements are listed in the
[README credits](README.md#credits).

## Background palette colour space

`BackgroundPalette` uses the linear-sRGB/Oklab transforms published by Björn
Ottosson in [A perceptual color space for image processing](https://bottosson.github.io/posts/oklab/),
using the **2021-01-25 matrix revision**. The author makes the conversion code
available in the public domain (with an optional MIT alternative). FA uses the
public-domain grant; clustering, candidate selection and brightness constraints
are implemented by FruitsAtelier.

## Automatic Catch breaks

`OsuTimeline.ReconcileBreaksCore` adapts the Catch gap eligibility, recovery and
preempt calculation from `EditorBeatmapProcessor.autoGenerateBreaks`,
`Beatmaps/Timing/BreakPeriod.cs` and `CatchHitObject.cs` in
[ppy/osu revision 28b6db67db8de82d28c03aa0f7cefdff912f7b33](https://github.com/ppy/osu/tree/28b6db67db8de82d28c03aa0f7cefdff912f7b33).
FA applies generation at edited gap boundaries while retaining its existing
manual-boundary reconciliation and integer `.osu` timestamps. The upstream MIT
notice is retained in `src/FruitsAtelier.Core/Gameplay/LICENSE.osu.txt`.

## Timing waveform

The Timing panel follows the 20 ms visual offset defined in
[Editor.cs](https://github.com/ppy/osu/blob/fbbb469a0f91864804a1bd2b1f39a03b020a8add/osu.Game/Screens/Edit/Editor.cs#L71-L82)
and applied by [WaveformComparisonDisplay.cs](https://github.com/ppy/osu/blob/fbbb469a0f91864804a1bd2b1f39a03b020a8add/osu.Game/Screens/Edit/Timing/WaveformComparisonDisplay.cs#L217-L226)
at ppy/osu revision `fbbb469a0f91864804a1bd2b1f39a03b020a8add`. The upstream
MIT notice is retained in `src/FruitsAtelier.Core/Gameplay/LICENSE.osu.txt`.

The zoomed-out contour uses a centred Gaussian filter informed by
[osu!framework waveform resampling](https://github.com/ppy/osu-framework/blob/5b63f685ccf45aaecb2bbd89d49f702ac2ffe022/osu.Framework/Audio/Track/Waveform.cs#L279-L343).
The upstream MIT notice is retained in `src/FruitsAtelier.Core/Conversion/LICENCE.osu-framework.txt`.

## Standard canvas temporal layers

`EditorView.OsuCanvas.cs` uses an independently implemented time-proximity layer
order informed by `ComposeBlueprintContainer.ApplySelectionOrder` in
[ppy/osu revision 40106d1a054423524bb13fc5a7fe9f2b52c528a3](https://github.com/ppy/osu/blob/40106d1a054423524bb13fc5a7fe9f2b52c528a3/osu.Game/Screens/Edit/Compose/Components/ComposeBlueprintContainer.cs).
FA shares this order between drawing and picking. The upstream MIT notice is
retained in `src/FruitsAtelier.Core/Conversion/LICENCE.osu.txt`.

## Localization terminology

Equivalent editor labels and gameplay terms reference osu!stable's official
`https://m1.ppy.sh/release/Localisation/<language>.txt` tables and
[ppy/osu-resources](https://github.com/ppy/osu-resources) revision
`e4010bddabce61374aacfa676d0175d5788b14b4`. The latter's localization resources
are credited to ppy and the osu! translation contributors under CC BY-NC 4.0;
the upstream licence is retained in
`src/FruitsAtelier.Core/Localization/LICENCE.osu-resources.txt` and copied to
application outputs. Referenced labels are incorporated into FA language tables;
FA-specific prose is translated separately. Resource groups and term decisions
are recorded in [Localization terminology](docs/LOCALIZATION_TERMINOLOGY.md).

## Runtime packages

The application uses the following NuGet packages, pinned by project files and `packages.lock.json`:

| Package | Version | License |
| --- | --- | --- |
| Microsoft.Web.WebView2 | 1.0.4258.31 | Microsoft WebView2 SDK license |
| Vortice.Direct3D11 / Direct2D1 / DXGI / DirectX | 3.6.2 | MIT |
| Vortice.Mathematics | 1.9.2 | MIT |
| SharpGen.Runtime / SharpGen.Runtime.COM | 2.2.0-beta | MIT |
| NAudio.Core / NAudio.WinMM / NAudio.Wasapi | 2.2.1 | MIT |
| NAudio.Vorbis | 1.5.0 | MIT |
| NVorbis | 0.10.4 | MIT |
| FFmpeg.AutoGen | 4.3.0.1 | LGPL-3.0 |
| ppy.osu.Framework.NativeLibs (FFmpeg libraries only) | 2025.806.0-nativelibs | MIT package; FFmpeg LGPL-2.1-or-later |
| TagLibSharp | 2.3.0 | LGPL-2.1-only |

The WebView2 SDK license is retained in `src/FruitsAtelier.App/Platform/Licenses/WebView2.txt` and copied to Windows outputs. The browser runtime is supplied by Microsoft Edge WebView2 on Windows, system WebKit on macOS and WebKitGTK on Linux.

Package metadata is available in the restored package `.nuspec` files under `artifacts/packages`. Source builds use the installed .NET 10 runtime; self-contained Windows, macOS and Linux packages include it. Audio source references and limits are recorded in [Audio/REFERENCE.md](src/FruitsAtelier.App/Audio/REFERENCE.md); licence texts in `Audio/Licenses` are copied to builds.

Source and notices: [Vortice.Windows](https://github.com/amerkoleci/Vortice.Windows), [Vortice.Mathematics](https://github.com/amerkoleci/Vortice.Mathematics), [SharpGenTools](https://github.com/SharpGenTools/SharpGenTools).

Video decoding dynamically loads FFmpeg 4.3.3 from the pinned native package at
osu!framework revision `a7b203bee6289e15d29490ec1d578dbc07257290`. FFmpeg's
source is available as the
[4.3.3 release archive](https://ffmpeg.org/releases/ffmpeg-4.3.3.tar.xz);
the upstream package's build scripts are in
[`osu.Framework.NativeLibs/scripts/ffmpeg`](https://github.com/ppy/osu-framework/tree/a7b203bee6289e15d29490ec1d578dbc07257290/osu.Framework.NativeLibs/scripts/ffmpeg).
Only `avcodec`, `avformat`, `avutil` and `swscale` are redistributed; BASS and other
native runtimes in that package are excluded. FFmpeg.AutoGen's binding source is
maintained at [Ruslan-B/FFmpeg.AutoGen revision 02622b8c80e4c3beeae4cad38cae13c8aafe1c1c](https://github.com/Ruslan-B/FFmpeg.AutoGen/tree/02622b8c80e4c3beeae4cad38cae13c8aafe1c1c);
the distributed binding version is pinned to the 4.3.0.1 NuGet package and its lock-file hash.
License texts are retained in `src/FruitsAtelier.App/Media/Licenses` and copied to
application outputs. These external shared libraries may be replaced with
ABI-compatible modified builds, including for debugging those modifications.
The video AVIO, timestamp and seek compatibility references are recorded in
[Media/REFERENCE.md](src/FruitsAtelier.App/Media/REFERENCE.md).

The editor owns its models, curve editing and transactions. Catch conversion and gameplay calculations adapt MIT-licensed osu!lazer algorithms; the original osu!framework host and drawable classes are not bundled.

## Recording encoder

MP4 export runs a separate FFmpeg executable built with GPL support and
the following pinned sources under GNU GPL version 2 or later.

- [FFmpeg 8.1.4](https://github.com/FFmpeg/FFmpeg/tree/b591b1fc0f69af869a2462963b96ef8aeeb456b6)
- [x264](https://github.com/mirror/x264/tree/31e19f92f00c7003fa115047ce50978bc98c3a0d)

The distribution includes `Licenses/ffmpeg-license.txt` and
`Licenses/x264-license.txt` next to the recording executable. The matching
`FruitsAtelier-FFmpeg-source.zip` release asset contains the original source
archives, build script and instructions.

## Catch algorithms and display calculations

The Movement Indicator's `CatchNotePrecision` adapts trig0n's movement model at
[vernonlim/osu revision 6fb6847115b953a28044144611dbd6898cd4d458](https://github.com/vernonlim/osu/tree/6fb6847115b953a28044144611dbd6898cd4d458/osu.Game.Rulesets.Catch/Difficulty).
It uses the event filtering in `CatchDifficultyCalculator`, movement and precision
logic from `CatchDifficultyHitObject`, `CatchMovementPreprocessor`,
`CatchDifficultyPreprocessor`, `CatchPreprocessingUtils`, their default tuning
and the error function in `DifficultyCalculationUtils`. The MIT licence is retained
in [LICENSE.osu.txt](src/FruitsAtelier.Core/Gameplay/LICENSE.osu.txt).
The display follows the corrected `NotePrecision` value in
`ObjectDifficultyValuesContainer` from [vernonlim/osu-tools revision 25edbd43d84a71d32e1284313100a696c951c9c5](https://github.com/vernonlim/osu-tools/tree/25edbd43d84a71d32e1284313100a696c951c9c5).

Testplay opening preparation, Skip, pause/resume and background dim behavior references
`DrawableRuleset.cs`, `SkipOverlay.cs`, `MasterGameplayClockContainer.cs`, `PauseOverlay.cs`,
`GameplayMenuOverlay.cs`, `LegacyCursor.cs`, `LegacyCursorTrail.cs`,
`CursorTrail.cs`, `DialogButton.cs`, `BreakTracker.cs`,
`BreakOverlay.cs`, `BreakPeriod.cs`, `UserDimContainer.cs` and
`LegacySkinExtensions.cs` at ppy/osu commit
`48c4800e3ae4ee752452cdff83bd3787ccf3105f`. The MIT notice below and
`src/FruitsAtelier.Core/Gameplay/LICENSE.osu.txt` apply. Legacy skin artwork mapping
follows the [official interface specification](https://osu.ppy.sh/wiki/en/Skinning/Interface);
no osu! artwork or framework runtime is included by this adaptation.

Low-speed audio parameters reference `osu.Framework/Audio/Track/TrackBass.cs`
from osu!framework commit `94724b4385479b2e00bb347c9201ce9d9d13f594`. The Windows
implementation uses SoundTouch.Net; BASS and osu!framework are not bundled.

The AR/preempt and field geometry calculations refer to ppy/osu commit `48c4800e3ae4ee752452cdff83bd3787ccf3105f`: `osu.Game.Rulesets.Catch/Objects/CatchHitObject.cs`, `osu.Game/Beatmaps/IBeatmapDifficultyInfo.cs`, and `osu.Game.Rulesets.Catch/UI/CatchPlayfieldAdjustmentContainer.cs`. The original framework and UI classes are not bundled. See docs/CATCH_RENDERING.md for calculation boundaries.

All osu! references below use that same commit of [ppy/osu](https://github.com/ppy/osu/tree/48c4800e3ae4ee752452cdff83bd3787ccf3105f):

- `src/FruitsAtelier.Core/Formats/OsuBeatmapReader.cs`: v7–v14 timing and tick compatibility boundaries reference `osu.Game/Beatmaps/Formats/LegacyBeatmapDecoder.cs` and `osu.Game.Rulesets.Catch/Beatmaps/CatchBeatmapConverter.cs`; v128 coordinate and slider syntax boundaries reference `osu.Game/Rulesets/Objects/Legacy/ConvertHitObjectParser.cs`. The compatibility checks are independently implemented; the sources were consulted, not copied. Import boundaries are described in [the format contract](docs/STABLE_FORMAT.md).
- `src/FruitsAtelier.App/Editor/EditorView.NoteSnap.cs`: nearest beat subdivision recognition adapts `GetClosestBeatDivisor` and its grid calculation from `osu.Game/Beatmaps/ControlPoints/ControlPointInfo.cs`. Equal-distance comparisons use the `1e-7` double precision from osu!framework commit `e01524d1492885d8b00ac88b38e7963d76d7d454`, `osu.Framework/Utils/Precision.cs`. MIT texts are retained in `src/FruitsAtelier.Core/Conversion/LICENCE.osu.txt` and `LICENCE.osu-framework.txt`.
- `src/FruitsAtelier.Core/Conversion`: slider events, legacy RNG and Catch stream conversion adapted from `SliderEventGenerator.cs`, `JuiceStream.cs`, `JuiceStreamPath.cs`, `SliderPath.cs`, `LegacyRulesetExtensions.cs`, `LegacyRandom.cs`, `CatchBeatmapProcessor.cs` and `CatchBeatmap.cs`. Full source paths and boundaries: [UPSTREAM.md](src/FruitsAtelier.Core/Conversion/UPSTREAM.md); MIT text retained in `LICENCE.osu.txt`.
- `src/FruitsAtelier.Core/Gameplay`: Catch size, hyperdash, automatic preview movement and Hard Rock preview position rules from `osu.Game/Rulesets/Objects/Legacy/LegacyRulesetExtensions.cs`, `osu.Game.Rulesets.Catch/UI/Catcher.cs`, `osu.Game.Rulesets.Catch/Beatmaps/CatchBeatmapProcessor.cs` and `osu.Game/Utils/LegacyRandom.cs` and `osu.Game.Rulesets.Catch/Replays/CatchAutoGenerator.cs`; MIT text retained in `LICENSE.osu.txt`. Shared preview and testplay plate stacking and release trajectories also follow `Catcher.cs`, `CaughtObject.cs` and `CaughtDroplet.cs`; combo-end catch/miss release selection follows `CatchJudgement.cs`. Preview difficulty multipliers follow `ModEasy.cs`, `ModHardRock.cs` and `CatchModHardRock.cs` from the same revision.
- `src/FruitsAtelier.App/Skinning`: texture selection, density, crop and scale rules from legacy Catch skin pieces, `Fruit.cs`, `DrawableTinyDroplet.cs`, `LegacySkin.cs`, `LegacySkinExtensions.cs` and `LegacyCatcher.cs`. Catcher effect timing and colours also reference `Catcher.cs`, `CatcherArea.cs`, `CatcherTrail.cs` and `CatcherTrailDisplay.cs` in `osu.Game.Rulesets.Catch/UI`. Full source paths: [REFERENCE.md](src/FruitsAtelier.App/Skinning/REFERENCE.md).

The following MIT notice applies to the adapted osu! source portions, not to independently licensed skin artwork.

`CatchObjectVisual` adapts `osu.Game/Utils/StatelessRNG.cs` and
`osu.Game.Rulesets.Catch/Objects/Drawables/DrawableFruit.cs`, `DrawableDroplet.cs`,
`DrawableBanana.cs`, plus `Objects/Banana.cs` at the same pinned revision. Combo
colour indexing follows `Objects/CatchHitObject.cs`, `IHasComboInformation.cs` and
`LegacyBeatmapSkin.cs`; hyperdash texture blending follows `LegacyCatchHitObjectPiece.cs`.

Testplay movement, catch width, hyperdash activation and catcher facing also reference
`osu.Game.Rulesets.Catch/UI/Catcher.cs` and `CatcherArea.cs` at the pinned osu! revision.
Editor session entry/return was compared with
`osu.Game/Screens/Edit/GameplayTest/EditorPlayer.cs`; no osu! player runtime is bundled.
Miss fade timing references `osu.Game.Rulesets.Catch/Objects/Drawables/DrawableCatchHitObject.cs`;
continued falling references `osu.Game/Rulesets/UI/Scrolling/Algorithms/ConstantScrollAlgorithm.cs`.
Both use the same pinned osu! revision.

Testplay combo glyphs and animation reference
`osu.Game.Rulesets.Catch/Skinning/Legacy/LegacyCatchComboCounter.cs`,
`osu.Game.Rulesets.Catch/UI/CatchComboDisplay.cs`, `CatcherArea.cs`,
`osu.Game/Skinning/LegacySpriteText.cs`, `LegacyRollingCounter.cs`, and
`osu.Game/Graphics/UserInterface/RollingCounter.cs` at the same pinned revision.
Live dash trails follow `CatcherTrail.cs` and `CatcherTrailDisplay.cs`.

Testplay clock smoothing references `osu.Framework/Timing/InterpolatingFramedClock.cs`
at osu!framework commit `e01524d1492885d8b00ac88b38e7963d76d7d454`. Its MIT notice is
retained in `src/FruitsAtelier.Core/Conversion/LICENCE.osu-framework.txt`.

Imported Bezier, perfect-circle and Catmull path approximation also adapts `osu.Framework/Utils/PathApproximator.cs` and `CircularArcProperties.cs` from [ppy/osu-framework commit e01524d1492885d8b00ac88b38e7963d76d7d454](https://github.com/ppy/osu-framework/tree/e01524d1492885d8b00ac88b38e7963d76d7d454). Its separate MIT notice is retained in `src/FruitsAtelier.Core/Conversion/LICENCE.osu-framework.txt`. The framework runtime is not bundled.

Copyright (c) 2025 ppy Pty Ltd <contact@ppy.sh>.

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in
all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
THE SOFTWARE.

## Slider editing interaction references

The control-point placement progression, point selection/insertion semantics and curve-type
validation were checked against MIT-licensed [ppy/osu commit
429b1c028d1921b81e174ddbd7eff32550e75237](https://github.com/ppy/osu/tree/429b1c028d1921b81e174ddbd7eff32550e75237):
`SliderPlacementBlueprint.cs`, `SliderSelectionBlueprint.cs`,
`PathControlPointVisualiser.cs` and `PathControlPointPiece.cs`.
The MIT notice above and the retained `Conversion/LICENCE.osu.txt` apply to adapted
osu! behavior. The original UI classes are not bundled. FruitsAtelier's time–X
curve representation, AR reference geometry, pen conversion and shared-mode
transactions are implemented in Core and the shared editor.

## Experimental lazer editing references

Experimental editor controls, clock transitions, Catch canvas presentation and
hit lighting reference MIT-licensed
[ppy/osu revision 7318ef41b01bdc618d1bc1ec86de617223705077](https://github.com/ppy/osu/tree/7318ef41b01bdc618d1bc1ec86de617223705077):
`osu.Game/Screens/Edit/EditorClock.cs`,
`osu.Game/Input/Bindings/GlobalActionContainer.cs`,
`osu.Game/Screens/Edit/Compose/Components/EditorSelectionHandler.cs`,
`osu.Game/Screens/Edit/Compose/Components/Timeline/Timeline.cs`,
`osu.Game/Screens/Edit/Compose/Components/Timeline/ZoomableScrollContainer.cs`,
`osu.Game.Rulesets.Catch/Edit/CatchEditorPlayfield.cs`,
`CatchEditorPlayfieldAdjustmentContainer.cs`, `CatchDistanceSnapGrid.cs`,
`CatchDistanceSnapProvider.cs`, and
`osu.Game.Rulesets.Catch/Skinning/Legacy/LegacyHitExplosion.cs`.
The existing MIT notice above and retained
`src/FruitsAtelier.Core/Conversion/LICENCE.osu.txt` apply to adaptations from this
revision. No osu! host or framework runtime is bundled.

The unmodified classic hit-lighting textures
`osu.Game.Resources/Skins/Legacy/scoreboard-explosion-1@2x.png` and
`scoreboard-explosion-2@2x.png` come from ppy/osu-resources revision
`d8d01c29ce0f298159aea3644b947d8b4a1882a2`, copyright ppy Pty Ltd and
contributors, under CC BY-NC 4.0. Their attribution, hashes and retained licence
are in [assets/ui/catch](assets/ui/catch/README.md). These assets retain their
licence independently of the MIT-licensed implementation.

## User-supplied skin assets

No default skin archive is distributed in this repository. The built-in classic hit-lighting textures are documented separately above. `assets/skins/default.osk` is an optional, Git-ignored local archive; when present, it is copied to local build outputs. Artwork rights remain with their respective owners. Permission to use an archive locally is not a grant to publicly redistribute the artwork; confirm the applicable resource licence before distributing a build containing it. Without a skin, the editor uses geometric fallback rendering. Importing an `.osk` never executes its contents.

## Avalonia desktop host dependencies

The `FruitsAtelier.Mac` and `FruitsAtelier.Linux` projects use Avalonia 11.3.7 (MIT;
Copyright 2013–2025 The AvaloniaUI Project), MicroCom.Runtime 0.11.0 (MIT;
Copyright 2021 Nikita Tsukanov), SkiaSharp 2.88.9 and HarfBuzzSharp 8.3.1.1.
The complete dependency versions and integrity hashes are in each project’s `packages.lock.json`.
License texts and Skia/HarfBuzz third-party notices are in
`src/FruitsAtelier.Desktop/Licenses` and are copied into the application bundle.
Avalonia source version: `0834dbbbb9252406b08f2e74e8f328cc5ba502ee`.
No Avalonia source files were copied into the editor.

Tmds.DBus.Protocol is pinned to the 0.21.3 security backport (MIT;
https://github.com/tmds/Tmds.DBus, revision
`8cb04f66c330b64244e996ff68f685f27f7381a0`) for Avalonia's D-Bus integration.
Its license is retained in `src/FruitsAtelier.Desktop/Licenses/Tmds.DBus.Protocol.txt`.

The Linux host dynamically links the distribution's SDL2 (zlib), libsndfile
(LGPL-2.1-or-later), libsamplerate (BSD-2-Clause), GLib/GIO and GTK 3
(LGPL-2.1-or-later), Xlib (MIT) and WebKitGTK 4.1 (WebKit LGPL and BSD terms).
These system libraries are installed separately through the distribution package
manager. The Linux bridge and browser helper in `src/FruitsAtelier.Linux/Native`
are project code.

OGG decoding reuses NVorbis 0.10.4 under the existing license above.
`Native/Audio.m` is project-owned glue to the system AVFoundation framework.
The self-contained local bundle also includes Microsoft's .NET runtime and its
bundled license and third-party notices. Local ad-hoc signing is not Developer ID
signing or notarization.

## Catch difficulty and ruleset icon

No-mod Catch star calculation adapts the MIT-licensed `CatchDifficultyCalculator`,
`CatchDifficultyHitObject`, `MovementEvaluator`, `Movement`, `StrainSkill` and
`StrainDecaySkill` from ppy/osu commit `48c4800e3ae4ee752452cdff83bd3787ccf3105f`
(difficulty version 20260706). The MIT notice is retained in
`src/FruitsAtelier.Core/Gameplay/LICENSE.osu.txt`; see [calculation boundaries](docs/CATCH_DIFFICULTY.md).

The unmodified Catch icon is from ppy/osu-resources commit
`d8d01c29ce0f298159aea3644b947d8b4a1882a2`, under CC BY-NC 4.0.
Its source, attribution and full licence ship in [assets/icons/osu](assets/icons/osu/README.md).
The colour scale follows the published star-rating stops in osu!web
`resources/js/utils/beatmap-helper.ts` at commit `61b0a41431395f86ff68fa12744f3266448ec885`;
interpolation is independently implemented as gamma-2.2 RGB interpolation.

## Workspace database

- Microsoft.Data.Sqlite / Microsoft.Data.Sqlite.Core 8.0.32: MIT; https://github.com/dotnet/efcore.
- SQLitePCLRaw core, bundle_e_sqlite3, provider.e_sqlite3 and lib.e_sqlite3 2.1.13: Apache-2.0; https://github.com/ericsink/SQLitePCL.raw.
- SQLite native engine: public domain; https://sqlite.org/copyright.html.

Package versions are pinned in the project and lock files. License texts are included under `Core/Workspace/Licenses` and distributed with the desktop application.

Hitsound timing selection follows `LegacyBeatmapDecoder.applySamples` and
`JuiceStream.CreateNestedHitObjects` at the pinned ppy/osu revision
`48c4800e3ae4ee752452cdff83bd3787ccf3105f`: 5 ms edge sample tolerance and
slider-start samples for droplets. The upstream MIT licence is retained in
`src/FruitsAtelier.Core/Conversion/LICENCE.osu.txt`.

## Standard skin and editor timeline references

The osu! canvas's standard stacking, approach and editor fade behavior additionally
references MIT-licensed [ppy/osu revision
676f3b01f28841ebd97ab583e178f2d7b99fe48c](https://github.com/ppy/osu/tree/676f3b01f28841ebd97ab583e178f2d7b99fe48c):
`osu.Game.Rulesets.Osu/Beatmaps/OsuBeatmapProcessor.cs`,
`Objects/Drawables/DrawableHitCircle.cs`, `Objects/Drawables/DrawableSlider.cs`,
`Skinning/Legacy/LegacySliderBody.cs`, `LegacySliderBall.cs` and
`LegacySpinner.cs` within that ruleset. The existing retained
MIT licence in `src/FruitsAtelier.Core/Conversion/LICENCE.osu.txt` applies.
The editor supplies its own drawing implementation; no osu! host or framework
runtime or additional skin artwork is bundled.

Timeline ordering, standard circle composition, padding and HitCircle font scaling reference ppy/osu
revision `48c4800e3ae4ee752452cdff83bd3787ccf3105f` (ppy Pty Ltd, MIT).
Source files and the independently implemented editor behaviour are listed in
[osu!lazer references](docs/LAZER_REFERENCE.md#upper-object-timeline).
The retained upstream license is `src/FruitsAtelier.Core/Conversion/LICENCE.osu.txt`.
Break reconciliation also references `EditorBeatmapProcessor.cs` and
`Beatmaps/Timing/BreakPeriod.cs` at that same revision; the implementation is
independent and preserves authored break intervals.
No additional upstream artwork is bundled by this implementation.

## Default hitsound samples

The classic normal/soft/drum sample banks, Catch banana sample and interface/pause samples are unmodified
recordings from ppy/osu-resources commit `d8d01c29ce0f298159aea3644b947d8b4a1882a2`,
copyright ppy Pty Ltd and contributors, licensed under CC BY-NC 4.0. Source paths,
checksums, attribution, and the full license ship in
[assets/audio/osu](assets/audio/osu/README.md). These audio assets retain their own
license independently of the application code.

## SoundTouch.Net

Windows, macOS and Linux music tempo processing dynamically link **SoundTouch.Net 2.3.2**, licensed under LGPL-2.1-or-later.
Copyright (c) Olli Parviainen (SoundTouch) and Olaf Woudenberg (C# port, 2011–2019).
The unmodified package corresponds to [owoudenberg/soundtouch.net commit 98e5b8fd2f8efed0ddf7c8f66b435bfb231659dc](https://github.com/owoudenberg/soundtouch.net/tree/98e5b8fd2f8efed0ddf7c8f66b435bfb231659dc); its complete corresponding source is available there.
The library remains a separate, replaceable assembly. The license is shipped as `Audio/Licenses/SoundTouch.Net.txt`.
The macOS and Linux packages ship that license as `Licenses/SoundTouch.Net.txt`.

## Windows automatic updates

Velopack SDK and packaging CLI 1.2.0 ([source](https://github.com/velopack/velopack),
revision `f2edcbcafb81da5b3c884aaea330e225ad91d8b6`) provide the Windows portable
updater under the MIT license. The license is distributed in
`Updates/Licenses/Velopack.txt`.

## Setup welcome logo

The Discord logo in `assets/setup/discord.svg` comes from the official
[Discord brand assets](https://discord.com/branding), retrieved on 2026-10-05:
`https://cdn.prod.website-files.com/6257adef93867e50d84d30e2/66e3d74e9607e61eeec9c91b_Logo.svg`.
The pinned SVG SHA-256 is
`ec5cd5ea2a05405603bdb57a3cf12f1f004a3a3880d68c6bcc76770e0922a2e3`.
`discord.png` is a rasterization at 640 pixels wide, with the artwork unchanged.
Discord and its logo are trademarks of Discord Inc.; the asset remains subject
to its [brand guidelines](https://discord.com/branding), independently of the
application code license.

## Setup music

`assets/setup/campus-after-class.ogg` is an Ogg Vorbis encoding of the user-supplied
`01 BGM_CAMPUS_AFTER_CLASS_V1.wav`, used for the setup music audition.
The full recording is retained at 48 kHz stereo, encoded with libvorbis quality 6.
It is separate from the application code license.

## Media metadata

AiMod checks media readability and video dimensions using the unmodified TagLibSharp
2.3.0 NuGet assembly (copyright Brian Nickel and contributors), dynamically linked
as `TagLibSharp.dll`. Its [source release](https://github.com/mono/taglib-sharp/tree/b5ae84f2e84087bf160bb0471420200dd2b5d809)
is pinned to `b5ae84f2e84087bf160bb0471420200dd2b5d809` (TaglibSharp-2.3.0.0).
The LGPL 2.1 text in `src/FruitsAtelier.Core/Licenses/TagLibSharp.txt` is copied to
application outputs. Users may replace that library with a compatible modified
build; no media metadata is written by AiMod.

## Legacy osu! collections

`Core/Workspace/OsuCollections.cs` reads the documented stable `collection.db`
format, checked against `osu.Game/Database/LegacyCollectionImporter.cs` at
[ppy/osu revision 44819244af116e8ae08fe2cbd29c6e489b5c9d4e](https://github.com/ppy/osu/blob/44819244af116e8ae08fe2cbd29c6e489b5c9d4e/osu.Game/Database/LegacyCollectionImporter.cs).
The existing ppy Pty Ltd MIT notice above and retained
`src/FruitsAtelier.Core/Conversion/LICENCE.osu.txt` cover osu! source references.

## Discussion type and action icons

Discussion icons are Font Awesome Free 5.15.4 SVGs from Fonticons, Inc., commit
`7d3d774145ac38663f6d1effc6def0334b68ab7e` of
[FortAwesome/Font-Awesome](https://github.com/FortAwesome/Font-Awesome/tree/7d3d774145ac38663f6d1effc6def0334b68ab7e).
The icon artwork is licensed under CC BY 4.0. Original SVGs, white PNG renderings,
source attribution and the upstream licence notice ship in
[assets/icons/discussion](assets/icons/discussion/README.md).

## Legacy storyboards and Catch storyboard health

`src/FruitsAtelier.Core/Storyboards/StoryboardScene.cs` and shared editor playback
reference MIT-licensed [ppy/osu revision 48c4800e3ae4ee752452cdff83bd3787ccf3105f](https://github.com/ppy/osu/tree/48c4800e3ae4ee752452cdff83bd3787ccf3105f):
`Beatmaps/Formats/LegacyStoryboardDecoder.cs`, `Storyboards/Commands`,
`StoryboardSprite.cs`, `StoryboardExtensions.cs`, `StoryboardVideo.cs`,
`Storyboards/Drawables/DrawableStoryboard.cs`, `DrawableStoryboardSprite.cs`,
`DrawableStoryboardVideo.cs`, `StoryboardTriggerController.cs`,
`Screens/Play/DimmableStoryboard.cs` and `Graphics/Containers/UserDimContainer.cs`.
`CatchStoryboardPlayback.cs` adapts hit-sample trigger matching and Catch health
from `Rulesets.Catch/Scoring/CatchHealthProcessor.cs`,
`Rulesets/Scoring/LegacyDrainingHealthProcessor.cs` and `DrainingHealthProcessor.cs`.
The ppy copyright and MIT text remain in `Core/Gameplay/LICENSE.osu.txt` and
`Core/Conversion/LICENCE.osu.txt`.

`StoryboardEasing.cs` and `StoryboardEasingKind.cs` adapt
`Graphics/Transforms/DefaultEasingFunction.cs` and `Graphics/Easing.cs` from
[ppy/osu-framework revision e01524d1492885d8b00ac88b38e7963d76d7d454](https://github.com/ppy/osu-framework/tree/e01524d1492885d8b00ac88b38e7963d76d7d454),
copyright ppy Pty Ltd, MIT. Its license remains in
`Core/Conversion/LICENCE.osu-framework.txt`. No osu! gameplay/framework runtime
is needed by storyboard parsing or evaluation. Mapset media retain their authors'
licenses and are not bundled as test fixtures.

## Mapset Verifier engine

The separately bundled `mapset-verifier/` component hosts
[Naxesss/MapsetVerifier](https://github.com/Naxesss/MapsetVerifier) under GPL-3.0.
The authoritative release and archive SHA-256 are pinned in
`eng/mapset-verifier.json`. Its license is bundled as
`mapset-verifier/LICENSE.MapsetVerifier.txt`; corresponding upstream, adapter and
launcher source, dependency locks and build scripts are supplied in the separate
`FruitsAtelier-MapsetVerifier-TAG-source.zip` Release attachment identified by
`mapset-verifier/SOURCE.txt`.
Dependency license metadata/texts are under `mapset-verifier/licenses/`.
The adapter and launcher sources in `tools/MapsetVerifier.Host/` and
`tools/MapsetVerifier.Launcher/` are GPL-3.0. The editor uses
standalone file/JSON communication and retains its own source license.


## Catch Hidden and Flashlight

The shared Preview/Testplay Hidden fade timing and Flashlight radius, combo factors
and transition speed adapt `CatchModHidden.cs` and `CatchModFlashlight.cs` from
[ppy/osu revision 48c4800e3ae4ee752452cdff83bd3787ccf3105f](https://github.com/ppy/osu/tree/48c4800e3ae4ee752452cdff83bd3787ccf3105f).
The MIT notice is retained in `src/FruitsAtelier.Core/Gameplay/LICENSE.osu.txt`.
The Windows and Avalonia renderers implement the circular smoothstep mask using
native radial gradients. Mod artwork is read from the user's configured skins.
