# Rules for coding agents

This repository is often tested on the owner's own PC while they use it or sleep.

## No error windows

A .NET program that crashes inside the Codex sandbox opens a Windows dialog on the owner's screen and blocks the run until it is closed. `tools/QuietErrors` turns that dialog off: the crash then ends with an exit code and a stack trace in stderr.

The built copy on the owner's PC is `D:/Coder/Tools/quiet-errors/QuietErrors.dll`. If it is missing, build it: `dotnet build tools/QuietErrors/QuietErrors.csproj -c Release -o D:/Coder/Tools/quiet-errors`. A hook path that does not exist stops every .NET program from starting.

- Starting Codex: add `-c 'shell_environment_policy.set.DOTNET_STARTUP_HOOKS="D:/Coder/Tools/quiet-errors/QuietErrors.dll"'`.
- Inside Codex, when `$env:DOTNET_STARTUP_HOOKS` is empty: set it to that path at the start of every command that runs `MayBi.exe`, `dotnet` or a program you built. Each command is a new shell. Other ways, such as `SetErrorMode` from PowerShell, are blocked in the sandbox.
- In a throwaway probe, put the whole body of `Main` inside `try`, print the exception and return 1.
- Run MayBi only with `--self-test` or `--isolated-diagnostics`. Do not stop or replace the copy the owner is running.

## Code graph

Before searching the code, build the graph once (`python tools/code-map/build.py`, about 40 s, no model) and ask it: `graphify def|callers|affected|explain NAME`, or `graphify query "…"`. See `tools/code-map/README.md`. Add decisions the code does not show to `docs/code-map/NOTES.md`, one line each.
