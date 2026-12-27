"""Build the standalone, local-file-only recording helper and its matching source archive."""
import argparse
import hashlib
import os
import platform
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import urllib.request
import zipfile

ROOT = Path(__file__).resolve().parents[1]
SOURCES = {
    "ffmpeg": ("FFmpeg/FFmpeg", "b591b1fc0f69af869a2462963b96ef8aeeb456b6",
               "f34ccabe4e1b072145c5aedfc91cfa7df76b87c1ff43b0e1970eb373d0bde003"),
    "x264": ("mirror/x264", "31e19f92f00c7003fa115047ce50978bc98c3a0d",
             "d053c9d86988d6bc78237ca5205865c5ddf99c98ef4cd9927eec8f6d388f6dd9"),
}

BUILD = r"""
set -euo pipefail
prefix="$PWD/deps"
mkdir -p "$prefix"
if [[ "${MSYSTEM:-}" == UCRT64 ]]; then
    prefix=$(cygpath -m "$prefix")
    ldflags="-static -static-libgcc"
else
    if [[ "$(uname -s)" == Darwin ]]; then export MACOSX_DEPLOYMENT_TARGET=12.0; fi
    ldflags=""
fi
export PKG_CONFIG_LIBDIR="$prefix/lib/pkgconfig"
unset PKG_CONFIG_PATH
(cd x264 && ./configure --prefix="$prefix" --enable-static --disable-cli --disable-opencl --bit-depth=8 &&
 make -j "$JOBS" && make install)
cd ffmpeg
trap 'tail -60 ffbuild/config.log' ERR
./configure --disable-autodetect --disable-network --disable-doc --disable-debug --disable-ffplay \
    --disable-ffprobe --disable-avdevice --disable-everything --enable-ffmpeg --enable-gpl \
    --enable-libx264 --enable-encoder=libx264,aac,pcm_f32le \
    --enable-decoder=rawvideo,aac,vorbis,mp3,mp3float,flac,pcm_u8,pcm_s16le,pcm_s24le,pcm_s32le,pcm_f32le,pcm_f64le \
    --enable-demuxer=rawvideo,mp3,wav,ogg,flac,mov,aac,pcm_f32le --enable-muxer=mp4,null,pcm_f32le \
    --enable-parser=aac,mpegaudio,vorbis,flac --enable-protocol=file,pipe \
    --enable-filter=scale,format,aresample,aformat,amix,volume,apad,trim,atrim,null,anull \
    --pkg-config-flags=--static --extra-cflags="-I$prefix/include" --extra-ldflags="-L$prefix/lib $ldflags"
trap - ERR
make -j "$JOBS"
"""


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("runtime", choices=["win-x64", "osx-x64", "osx-arm64", "linux-x64"])
    args = parser.parse_args()
    root = ROOT / "artifacts/recording"
    sources = root / "sources"
    sources.mkdir(parents=True, exist_ok=True)
    for name, (repo, commit, checksum) in SOURCES.items():
        path = sources / (name + ".tar.gz")
        if not path.exists() or digest(path) != checksum:
            url = f"https://codeload.github.com/{repo}/tar.gz/{commit}"
            with urllib.request.urlopen(url, timeout=120) as remote, path.open("wb") as out:
                shutil.copyfileobj(remote, out)
            if digest(path) != checksum:
                raise ValueError(f"Invalid archive digest for {name}")
    windows = sys.platform == "win32"
    system = {"win32": "win", "darwin": "osx", "linux": "linux"}.get(sys.platform)
    arch = {"amd64": "x64", "x86_64": "x64", "arm64": "arm64", "aarch64": "arm64"}.get(platform.machine().lower())
    if f"{system}-{arch}" != args.runtime:
        raise ValueError("Build on the matching platform")
    target = root / args.runtime
    target.mkdir(exist_ok=True)
    exe = target / ("ffmpeg.exe" if windows else "ffmpeg")
    stamp = target / "build.sha256"
    version = hashlib.sha256((BUILD + repr(SOURCES)).encode()).hexdigest()
    if not exe.exists() or not stamp.exists() or stamp.read_text().split() != [version, digest(exe)]:
        with tempfile.TemporaryDirectory(dir=root) as folder:
            work = Path(folder)
            for name in SOURCES:
                (work / name).mkdir()
                subprocess.run(["tar", "-xf", sources / (name + ".tar.gz"), "--strip-components=1", "-C", work / name], check=True)
            env = dict(os.environ, JOBS=str(min(16, os.cpu_count() or 2)))
            if windows:
                shell = Path(env.get("FA_MSYS2", "C:/msys64")) / "usr/bin/bash.exe"
                env.update(MSYSTEM="UCRT64", CHERE_INVOKING="1")
                command = [shell, "-lc", BUILD]
            else:
                command = ["/bin/bash", "-c", BUILD]
            subprocess.run(command, cwd=work, env=env, check=True)
            shutil.copy2(work / "ffmpeg" / exe.name, exe)
            for name in SOURCES:
                license_file = "COPYING.GPLv2" if name == "ffmpeg" else "COPYING"
                shutil.copyfile(work / name / license_file, target / (name + "-license.txt"))
            stamp.write_text(f"{version}  {digest(exe)}\n", encoding="ascii")
    encoders = subprocess.check_output([exe, "-hide_banner", "-encoders"])
    for encoder in (b"libx264 ", b"aac "):
        if encoder not in encoders:
            raise ValueError(f"Recording encoder missing {encoder}")
    archive = root / "FruitsAtelier-FFmpeg-source.zip"
    with zipfile.ZipFile(archive, "w") as package:
        for name in SOURCES:
            path = sources / (name + ".tar.gz")
            package.write(path, "artifacts/recording/sources/" + path.name)
        package.write(__file__, "scripts/Build-RecordingEncoder.py")
        package.write(ROOT / "docs/RECORDING.md", "docs/RECORDING.md")
    archive.with_suffix(".zip.sha256").write_text(f"{digest(archive)}  {archive.name}\n", encoding="ascii")


if __name__ == "__main__":
    main()
