# MayBi

MayBi is the user's personal Windows desktop application based on BillyNabil/nabyscape.

## User preferences

- Use GPT-6.2 Sol with very high reasoning (`xhigh`) for application code and implementation in the main chat.
- Use GPT-6.2 Sol with high reasoning (`high`) for coding subagents.
- Use GPT-6.1 Terra with high reasoning for design review, screenshots, and layout verification.
- These are model routing preferences, not a claim that writing this file changes the current chat model. Be truthful about the model and routing capabilities actually available.
- Communicate with the user in Russian, using plain language.

## Source and development

- Original repository: https://github.com/BillyNabil/nabyscape (Git remote: upstream).
- Starting revision: 0453ae533860d0885e8df54405167e9aef5ded30, release 2.26.1.
- Keep the original MIT copyright and license, and third-party notices.
- The current application uses C#, WPF, and .NET 10. Keep this stack for the initial fork.
- Application source: src/MayBi/MayBi.csproj; solution: MayBi.slnx.
- MayBi uses its own data folder, credentials, process signals, installer identity, and startup entry. Do not import or modify NabyScape/LumaIsland profiles automatically.
- Upstream update checks, downloads, installation and recovery entry points are disabled. Preserve this behavior until the user requests a separate MayBi update system.
- The .NET 10.0.403 SDK is installed for this Windows user under C:\Users\maybe\.dotnet. The project SDK is pinned in global.json.
- Build entry point: ./build.ps1; requires the .NET 10 SDK with Windows desktop support.
- Use the existing tests appropriate to each change. Visual diagnostics must use --isolated-diagnostics and synthetic content.
- Do not claim a build, test, model switch, or visual review succeeded unless it was actually performed.


- The user requested removal of all added ChatGPT/Codex integrations. Do not reintroduce the embedded browser, CLI chat, desktop bridge or pet controls. The native ChatGPT pet is used independently. Preserve the original optional provider-based assistant.
- Russian UI translations are embedded in UI/Shared/Russian.json. Keep language switching in Application settings; language changes apply after restarting. Translate authored captions, help and statuses, while preserving user content, internal option IDs, protocol identifiers and numeric input parsing.

- MayBi Start is an independent corner launcher (Features/Start), with its own StartMenu settings category (corner, monitor, enabled and playful preferences). Pinned apps remain under Shortcuts. Preserve finite hover/wink and drop reveal animations, reduced-motion support, shaped click-through hit testing, and independent monitor selection. When `StartMenuEnabled` and `StartMenuWinKey` are enabled and the hook is active, pressing Win on its own toggles MayBi Start, Ctrl+Win invokes Windows Start, and other Windows shortcuts such as Win+E pass through.

## MayFiles

MayFiles is a separate C# WinUI 3 file manager based on Files. Scope the fork's WinUI, packaging, and interop rules to MayFiles. These rules adapt the upstream Files `AGENTS.md`, which `CLAUDE.md` references.

- Preserve the applicable MIT and MPL 2.0 licenses, original copyright and source notices, and third-party notices. Use MayFiles's own package, activation, protocol, process, settings, and update identities so it can run alongside an installed copy of Files.
- Offer MayFiles, installed Files, and Windows File Explorer as selectable handlers for MayBi file-manager actions. Optional Windows integration must route Win+E and external open-folder and reveal/select requests to the chosen handler. Preserve the requested path and item selection. Provide an Explorer fallback if the chosen handler cannot service a request.
- Prefer supported per-user Windows integration. Acquire shell ownership on explicit opt-in, record the previous values of affected registrations, and make disable and uninstall restore only entries that MayFiles still owns. Preserve later changes made by Windows or another app. Verify routing, fallback, and rollback in an isolated Windows user profile or VM.
- Treat file operations, drag and drop, archive actions, previews, and settings writes as high-risk. Reuse the fork's storage and Shell helpers. Preserve cancellation, conflict handling, error reporting, and undo where available. Exercise file changes and failures in temporary folders with synthetic fixtures.
- Follow the fork's `.editorconfig` and keep changed text files in CRLF. Reuse WinUI XAML resources, MVVM commands, and localization. Keep automation IDs stable. Drive a running app through UI Automation and verify the actual state change before capturing screenshots with synthetic content.
- Reuse interop wrappers in the owning project, starting with the fork's equivalent of `src/Files.Storage`. Add CsWin32 APIs through that project's `NativeMethods.txt` and regenerate bindings from source. Prefer CsWin32 or `GeneratedComInterface` for COM and use `LibraryImport` only when CsWin32 cannot safely express the API. Use `DirectPInvoke` for required modules only when the entry point is guaranteed on supported Windows versions.
- Defer the start of COM or RPC from protected WinUI callbacks through the existing dispatcher queue. Use the owning COM apartment or supported marshalling, keep wrappers alive through the last native use, and release owned references exactly once. Preserve `ServerAsync` completion delivery, request-scoped cancellation, and cleanup after client disconnects.
- Prefer generated bindings and statically registered types for Native AOT. Keep WinRT activation, packaged metadata, concrete type exposure, and both iterator and iterable proxy registrations for custom collections in sync. Verify cross-process enumeration and null, empty, and ABI layout semantics when changing a contract.
- Build the affected fork project with explicit configuration and architecture in Visual Studio Developer PowerShell, running builds sequentially. For shell or activation changes, verify the packaged app from a separate caller, including open-folder and reveal/select for each handler where applicable. Record the observed checks and any gaps.
