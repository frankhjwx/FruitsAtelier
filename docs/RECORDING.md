# Recording Panel

Open **View → Recording Panel** below **Timing Setup** on the active difficulty.
The centered window keeps the editor visible. Drag the scrubber or
step one frame with Left and Right. Space plays or pauses. Home and End jump
to the trim boundaries. Esc cancels a running export or closes the panel.
Use **Set start** and
**Set end** at the playhead to trim the output. Reset restores the whole timeline.
Preview and export use the current skin and a normal-speed, unmodded autoplay
snapshot. Close and reopen the panel to pick up source changes.

The editor remembers the right-hand controls across maps and restarts. The
trim range belongs to the current session. Click the video bitrate or background
dim number to type a value. Press Enter to confirm or Esc to revert. Bitrate
accepts 0.5–100 Mbps with up to three decimal places. Dim accepts 0–100%.

The default MP4 uses H.264 at 1920 × 1080, 60 fps and 12 Mbps with two
encoding passes. Choose a resolution, frame rate and bitrate, or turn off
the second pass for faster exports. The desktop distribution includes FFmpeg.

Gameplay opens with the background, video, storyboard and 90% dim. Toggle
the catcher, combo, hit lighting, fruit stack and dash trail independently.
Preview and export use the beam colour set in **Settings → Appearance** when
the panel opens.
**Break indicators** is off by default. It controls the flashing warning
arrows and both section-pass and section-fail skin images together. Gameplay
brightens during breaks by up to 30 percentage points, following Testplay
timing even when the indicators are off. Scrubbing and trimmed exports use
the same fades.

**SB only** keeps the background, video and storyboard, hides gameplay and sets
background dim to zero. Music, hitsounds and storyboard samples start enabled
and can each be muted independently of picture layers.
When any audio channel is enabled, the size estimate includes the AAC target
of 192 kb/s. Container overhead and encoder rate control can change the final
size. The 44.1 kHz stereo mix preserves left and right channels and centers mono
samples. If peaks exceed −1 dBFS, both channels are attenuated equally for the
whole clip to leave headroom before AAC encoding.

The audio progress bar estimates preparation time from distinct samples decoded
and the duration mixed. The video progress bar then tracks both passes at the
output frame rate, estimating time left from the current pass. Cancel keeps any
existing file.

## Building the encoder

Run `python scripts/Build-RecordingEncoder.py win-x64` from Windows, or
`python3 scripts/Build-RecordingEncoder.py osx-arm64` or `osx-x64` on the
matching Mac. This is also part of desktop packaging. Windows builds use
MSYS2 UCRT64 at `C:\msys64` or `FA_MSYS2`, with `make diffutils perl` and
`mingw-w64-ucrt-x86_64-` packages for gcc, nasm and pkgconf.
macOS uses Xcode command line tools, pkg-config and NASM for Intel.
On Linux x64, install GCC, Make, pkg-config and NASM and run
`python3 scripts/Build-RecordingEncoder.py linux-x64`. See [Linux](LINUX.md) for package tests.

The helper uses FFmpeg 8.1.4 with x264 as a separate executable.
The script pins source revisions and SHA-256 digests and includes its build
settings and the original archives in `FruitsAtelier-FFmpeg-source.zip`.
Distribute the matching source ZIP and checksum with each desktop release.
See [third-party notices](../THIRD_PARTY_NOTICES.md).
