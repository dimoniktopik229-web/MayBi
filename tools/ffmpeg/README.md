# Bundled FFmpeg for local media export

MayBi runs a separate FFmpeg executable over a local process. It does not link to
the GPL libraries. The runtime uses an embedded ZIP and does not need a network
download, PATH-installed FFmpeg, or a separately installed codec package.

The exact release/9.1 build, two native Windows architectures, distributor URLs,
source commits and SHA256 values are in `ffmpeg.lock.json`. Pin only a month-end
`autobuild-YYYY-MM-DD` release: the distributor deletes its daily releases after
about two weeks and keeps the last build of each month, so a daily pin stops
downloading and breaks CI. The distributor is
linked by <https://ffmpeg.org/download.html>. GPL shared was selected to provide
libx264 along with AAC, xfade and acrossfade while avoiding three copies of the
large libraries in a static ffmpeg/ffprobe/ffplay distribution. The payload keeps
ffmpeg.exe and its seven matching DLLs; it omits ffplay.exe and ffprobe.exe.

## Prepare and verify

```powershell
./tools/ffmpeg/Prepare-FFmpeg.ps1 -Runtime win-x64
./tools/ffmpeg/Prepare-FFmpeg.ps1 -Runtime win-arm64
./tools/ffmpeg/Test-FFmpegPayload.ps1 -Runtime win-x64 `
    -Payload ./outputs/dependencies/ffmpeg/win-x64/MayBi.FFmpeg.zip
./tools/ffmpeg/Test-FFmpegEncoder.ps1 `
    -Payload ./outputs/dependencies/ffmpeg/win-x64/MayBi.FFmpeg.zip
```

`-Offline` on Prepare requires the complete cache and performs no download. The
upstream binary archive and exact source/build-script archives are hash-checked
before extraction or execution. Every runtime PE is checked for the target
machine. The matching-host executable is checked for its expected version,
libx264 and GPL configuration. An ARM64 binary cannot be executed on an x64 host;
the ARM64 encoder smoke check must therefore run on an ARM64 Windows device.

The output is `outputs/dependencies/ffmpeg/{RID}/MayBi.FFmpeg.zip`. Each archive
has root `ffmpeg.exe`, DLLs, LICENSE.txt, FFmpeg-NOTICE.txt, licenses/, source
metadata, build configuration and `manifest.json` with SHA256 and length per file.
Archive entries are sorted and have a fixed timestamp. A sidecar contains its
SHA256; source ZIPs are retained under the sibling `source/` directory. Build
preparation does not install or update FFmpeg on the computer.

`build.ps1` prepares and validates the target package, embeds it with resource
name `MayBi.FFmpeg.zip` and preserves the notice. To use an already reviewed
package, supply `-BundledFFmpegPayload <absolute-path>`. Direct verification
publish commands can supply `-p:BundledFFmpegPayload=<absolute-path>` and
`-p:BundledFFmpegPayloadSha256=<sha256>`. The embedded notice resource is
`MayBi.FFmpeg-NOTICE.txt`. Ordinary developer compilation may omit the payload;
publish requires one. The app must report an absent package accurately.

## Corresponding source and public redistribution status

```powershell
./tools/ffmpeg/Get-CorrespondingSource.ps1
./tools/ffmpeg/Get-CorrespondingSource.ps1 -CollectDependencies
```

The first command retrieves and verifies exact FFmpeg source and distributor
scripts. The second invokes the pinned distributor `download.sh`, using its
documented Bash and Docker prerequisites, to retain dependency sources including
custom downloads and submodules. It writes checksums for the collected archives.
The archive scripts, patches and `scripts.d` dependency revisions, together with
the saved binary configuration, provide the build inputs and procedure. The
upstream build command is `./build.sh win64 gpl-shared 9.1` (or winarm64), with
FFmpeg checked out at the exact locked commit instead of the moving branch.
Container/toolchain tags used by upstream can move; no bit-for-bit rebuild is
claimed. Source recipe refs that are tags must also be resolved and retained
when assembling a public source delivery.

Only local D-drive deployment is in scope for this change. The FFmpeg source,
GPL/LGPL license texts, distributor MIT license, dependency source recipes and
hashes are retained. The complete dependency source collection and every linked
library's required notice have **not** yet been assembled and independently
reviewed. `sourceCollectionComplete` in SOURCES.json is false. Before publishing
this binary, collect and review the full corresponding source and notices and
make them available beside the same binary release. A link to a floating upstream
branch is not an adequate corresponding source delivery. No publish action is
performed by these scripts.

WpeBaker's previously downloaded encoder DLLs are not reused: their exact build
source and dependency notices were not established by this supply task.
