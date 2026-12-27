# Running on Linux

FruitsAtelier targets x86-64 Linux desktops with glibc, X11 or XWayland, and an SDL2 audio device. The x64 archive includes .NET, the pinned video decoder, the recording encoder and the separate Mapset Verifier engine.

## Run a packaged build

Download the [Linux x64 tarball](https://github.com/frankhjwx/FruitsAtelier/releases/latest/download/FruitsAtelier-linux-x64.tar.gz) and its [SHA-256 checksum](https://github.com/frankhjwx/FruitsAtelier/releases/latest/download/FruitsAtelier-linux-x64.tar.gz.sha256) into an empty directory. For a specific release, use the versioned archive and matching checksum from [GitHub Releases](https://github.com/frankhjwx/FruitsAtelier/releases). Verify the checksum before extracting the tarball. Keep the extracted folder together.

On Debian 13 or Ubuntu 24.04, install the desktop libraries and fonts through your package manager.

```bash
sudo apt install libsdl2-2.0-0 libsndfile1 libsamplerate0 libwebkit2gtk-4.1-0 \
    libx11-6 libice6 libsm6 libfontconfig1 fonts-liberation fonts-noto-cjk fonts-noto-core xdg-utils
sha256sum -c FruitsAtelier*-linux-x64.tar.gz.sha256
tar -xzf FruitsAtelier*-linux-x64.tar.gz
./FruitsAtelier/FruitsAtelier.Linux
```

Use a normal graphical login. Keep XWayland installed for Wayland sessions. Select your workspace and Songs directory in the first-run setup. Linux paths are case-sensitive, including filenames inside beatmap folders. The default settings directory is `~/.config/FruitsAtelier`. Logs, browser data and caches use the local application data directory, normally `~/.local/share/FruitsAtelier`. In a source checkout, diagnostics and smoke captures go to `artifacts/`.

The editor uses Ctrl shortcuts. GIO handles trash and osu! link associations. To send editor timestamps to FruitsAtelier, install a fallback application registered for `osu://`, then bind the scheme in Settings. Select the fallback for other osu! links. Clear the binding before moving a bound installation. The embedded browser uses a dedicated WebKitGTK profile.

## Build and test

Install the pinned .NET SDK from `global.json`, Python 3 and the build dependencies. Run the following from the repository root.

```bash
sudo apt install build-essential pkg-config nasm libsndfile1-dev libsamplerate0-dev \
    libsdl2-dev libwebkit2gtk-4.1-dev libx11-dev xvfb xauth dbus-x11 xdotool desktop-file-utils
python3 scripts/Build-MapsetVerifier.py --runtime linux-x64
bash Run-Editor-Linux.sh
```

The Linux project compiles its native components on Linux. The shared Avalonia test entry points under `macOS/tests` and `tests/FruitsAtelier.Mac.Tests` select the Linux project and Linux dependency locks on this platform.

```bash
bash scripts/Test-Linux.sh
bash scripts/Publish-Linux.sh
dbus-run-session -- xvfb-run -a -s '-screen 0 1600x1000x24' \
    bash scripts/Test-Linux.sh --package artifacts/linux/*-linux-x64.tar.gz
```

The suite checks the shared project model, editor, skinning, map formats and verifier. It checks trash, scheme registration and forwarding inside a temporary desktop profile. It uses SDL's dummy device by default. Set `SDL_AUDIODRIVER=pulseaudio` to exercise a PulseAudio or PipeWire-Pulse session with muted PCM. Tests inspect sample onset and frequency before muting. Check acoustic latency and display timing separately on physical hardware.

Package tests launch the extracted application with isolated settings. They exercise X11 keyboard input, editing, workspace recovery, real audio callbacks, recording and decoding a short clip, the bundled verifier, and an embedded browser loading a local page. Inspect screenshots under `artifacts/linux-check/`.

The package script writes the tarball, checksum and corresponding source archives to `artifacts/linux/`. Distribute the matching [recording encoder](RECORDING.md#building-the-encoder) and [Mapset Verifier](MAPSET_VERIFIER.md#local-preparation-and-ai-development) source archives alongside the binary.
