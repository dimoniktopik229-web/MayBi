# Native workspace and audio verification

Use a new output directory for every run. The real application and existing user
profile are not used. The helper executable must be published beneath that same
output directory; the diagnostic rejects other locations and executable names.

Example from the repository root (PowerShell):

```powershell
$run = Join-Path (Get-Location) 'outputs\native-workspace-audio-20261126'
& "$env:USERPROFILE\.dotnet\dotnet.exe" publish tools/WorkspaceRestoreFixture/WorkspaceRestoreFixture.csproj -c Release -r win-x64 --self-contained false -o "$run\fixture"
# Use the MayBi executable from the build under review:
& 'PATH-TO-BUILT-MAYBI\MayBi.exe' --isolated-diagnostics --diagnostics "$run" --workspace-audio-only --workspace-fixture-exe "$run\fixture\MayBi.WorkspaceRestoreFixture.exe" --allow-system-audio-fixture
```

For the explicitly requested microphone check, add
`--allow-microphone-fixture`. Close unrelated playback before recording, and say
only the synthetic phrase shown in the fixture:
«МайБи, проверка микрофона, один два три».
The system-only recording runs first; the combined recording then gives its own
five-second countdown. `recording-fixture-state.json` exposes `countdown`,
`recording-started`, `system-tone`, `system-tone-ended`,
`say-test-phrase-now`, `stopping` and `finished` with timestamps. The phrase phase
lasts 6.5 seconds, after the generated tone has stopped.

Automated checks:

- Persist one synthetic workspace in the isolated store, alter its external
  helper window, and call the real `WorkspaceService.Restore` loop.
- Verify executable and title matching, progress, normal bounds, missing-process
  launch and positioning, and maximized state. Close only helper processes with
  that exact image path; remove the synthetic saved entry afterward.
- Record only the generated cyan/magenta HWND with system audio, then optionally
  system audio plus microphone. Decode the resulting MP4 audio through Media
  Foundation, verify the generated 659.25 Hz tone against a control frequency,
  measure input-phase audio levels, and verify colors in a decoded video frame.

Review `integration-report.txt`, `checks-progress.txt`, `native-workspace-audio.json`,
`system-audio.mp4`, `combined-audio.mp4` (when opted in), and their decoded PNG
frames. Listen to both MP4 files: the generated tone should be audible, and the
combined file should include the exact short test phrase. Audio energy alone
does not prove speech meaning or perceptual quality. If input is unavailable or
silent, retain and report that failed result; do not describe the microphone
check as passed.

The recorder library mixes selected inputs into its MP4 audio stream; this check
does not claim separate encoded system and microphone tracks.
