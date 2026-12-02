# Experimental live Workshop scene companion

This is a separate GPL-2.0-only native executable, linked with the GPL WPE Baker
scene engine. It is not linked into MayBi. Upstream engine, dependency sources,
licenses and matching build inputs must accompany any distributed native build.

CLI: `maybi-scene-live --scene <scene.pkg> --assets <directory> --width 640 --height 360 --fps 30`.
Standard output contains only consecutive top-down BGRA32 frames, exactly
width*height*4 bytes each. The first full frame means initialization succeeded.
The host must drain stderr separately. Initialization, renderer and script
errors terminate the process; engine logging is limited to 100 records.

Playback uses ongoing engine simulation at fixed 1/fps steps, paced with a
monotonic clock, starting at the current system epoch. No video is precomputed.
Pausing reads at a whole-frame boundary pauses production by pipe backpressure.
Stop by terminating the companion process. No stdin commands are implemented.
Audio output, cursor input and live property editing are not connected yet.

Build in the matching WPE Baker 2.1.2 full source archive. Extract into a path
without spaces: FFmpeg's configure rejects whitespace. Follow upstream
REBUILD.md for pinned project-local LLVM-MinGW22, CMake, Ninja, pkgconf, FFmpeg
and dependencies. A local PortableGit can supply Bash/patch when system Git is
unavailable; adapt the build script paths locally. Add this directory with
`add_subdirectory("<absolute path to this directory>" maybi-live)` at the end
of engine/CMakeLists.txt, then build `maybi-scene-live` instead of `wpe-render`.
Keep the FFmpeg decoder DLLs, libc++.dll and libunwind.dll next to the EXE.
The test build root is `D:/Coder/MayBiSceneLiveBuild-20261202`.

The successful local build used these commands after the decoder prefix was
prepared (PowerShell PATH included `.tools/llvm-mingw-22/bin`):

```powershell
.tools/cmake/bin/cmake.exe -S engine --preset release -B build/third-party-live -DWPE_THIRD_PARTY_ONLY=ON
.tools/cmake/bin/cmake.exe --build build/third-party-live --target wpe-third-party -j 12
.tools/llvm-mingw-22/bin/llvm-dlltool.exe -m i386:x86-64 -d .deps/vulkan-loader/loader/vulkan-1.def -l .deps/install/lib/vulkan-1.dll.a
.tools/cmake/bin/cmake.exe -S engine --preset release -B build/maybi-live -DWPE_THIRD_PARTY_DIR=D:/Coder/MayBiSceneLiveBuild-20261202/build/third-party-live
.tools/cmake/bin/cmake.exe --build build/maybi-live --target maybi-scene-live -j 12
```

The build completed on 2026-12-02. Native probes at 480x320 received 35 synthetic
frames (30 distinct) and 45 Lost Landscape frames (45 distinct), paced at 30 FPS,
with zero error logs. Copied user-provided built-in assets were used for the final
Lost Landscape probe. Unicode source paths and 478x322 output were checked.
Missing built-in assets exited 1 before emitting any frame. The evidence JSON,
PNG and stderr files and `probe-live.py` remain in the isolated build root.

Workshop scene resources and Wallpaper Engine built-in assets are user-provided
read-only inputs and are not redistributed with this source.
