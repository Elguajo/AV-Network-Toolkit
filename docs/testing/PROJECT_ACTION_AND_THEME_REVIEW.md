# Visible New project and stable dark palettes

2026-11-06, Asia/Tashkent. Fork https://github.com/Elguajo/AV-Network-Toolkit, main, clean baseline `261fefcd81f3b12a6fdd9429843a90f1e188df01`. ADR-067; UI-PROJECT-NEW-01 and UI-THEME-01. Phase 07 remains AWAITING_REVIEW. Implementation commit: `git log -1 --format=%H -- app/Helpers/WindowThemeAppearance.cs`; package/outcome details follow in STATUS.md.

## Result and scope

Owner approved the [supplied toolbar crop](../design/project-create-target.png), SHA-256 `5ef81dc62ab3abbf34628b17b85828b234f3283bcd121a1a69eab0bce1199e06`. Add a default secondary WPF-UI **+ New project** immediately before subtle Open/Save and the existing overflow. Bind the existing localized label and `ProjectViewModel.NewCommand`, including its existing discard check and new-unsaved-document semantics. No new wizard or automatic file save. At project-bar widths below 620, Open/Save retain their icons, accessible names and tooltips while hiding their text, leaving room for project identity and a labelled New action. Normal widths restore localized text through resource references. This is the only responsive deviation from the supplied wide crop.

Owner also requested separate black/blue dark choices and clarified that the color changed after minimize/restore. Settings now exposes **Dark — Black** (`Dark`) and **Dark — Blue** (`DarkBlue`) alongside unchanged Light/System choices. Both explicit dark choices use opaque backgrounds and an effective native backdrop of None. Blue supplies a small surface-only token overlay; text, controls, accent, validation, focus and the approved profile palette remain WPF-UI resources. Black uses its existing neutral dark resources. System/Light retain Mica and renew their backdrop after restore. This does not promise an unchanging inactive Mica color in System mode.

## Evidence, cause and containment

Microsoft documents [Mica's neutral inactive/fallback color](https://learn.microsoft.com/en-us/windows/apps/design/style/mica). Pinned WPF-UI 4.2.0 [WindowBackgroundManager](https://github.com/lepoco/wpfui/blob/4.2.0/src/Wpf.Ui/Appearance/WindowBackgroundManager.cs), [WindowBackdrop](https://github.com/lepoco/wpfui/blob/4.2.0/src/Wpf.Ui/Controls/Window/WindowBackdrop.cs) and [FluentWindow](https://github.com/lepoco/wpfui/blob/4.2.0/src/Wpf.Ui/Controls/FluentWindow/FluentWindow.cs) explain native/fallback background changes and per-instance Loaded handlers. Original field failure in the owner's running binary was **not independently reproduced**. The new opaque policy eliminates dependence on that fallback for explicit dark choices; genuine fixture HWND minimize/restore and DWM backdrop attributes were verified.

Initial theme implementation changed WindowBackdropType during Loaded; a newly opened nested window reproduced a WindowChrome/Freezable inheritance crash. A later class-handler-only application was overwritten by the library's instance Loaded handlers. Final code preserves the XAML dependency property/chrome and applies the effective native backdrop via public HWND overloads, after the complete Loaded event route. The same deferred path reads the latest preference after restore, skips closed/hidden windows, and registers StateChanged once per window. It adds no per-restore Loaded handlers, timer, background task or dependency.

Risk **MEDIUM**: shared appearance reaches main, settings, nested editors, apply/recovery windows and resource consumers. Safety claim: only appearance changes; shared project/store/network commands remain identical. Source tracing plus executable settings, UI command, native HWND and existing safe regressions support this claim. App-wide theme changes still use the existing private flat-string `Theme` preference; no new format/key/root, startup conversion or user-file migration. Older readers fold `DarkBlue` into Dark. Unknown values still fall back to System; the storage writer's existing atomic/preservation controls remain. Palette resources are removed when leaving Blue or entering high contrast.

## Exact checks

`$sdk = "$env:LOCALAPPDATA/AVNetworkToolkit.BuildTools/dotnet10/dotnet.exe"`. UI modes use that directory as process-local DOTNET_ROOT and Start-Process WindowStyle Hidden; all ordinary app startup/network/elevation/browser boundaries remain fake. Preference writes go only to a test-owned override directory.

| Check | Result |
|---|---|
| `& $sdk test test/NetworkProfileManager.Tests.csproj -c Release --no-restore -p:OutputPath=bin/ThemeTint/ --filter 'FullyQualifiedName~ThemeRefreshTests\|FullyQualifiedName~ProjectViewModelTests' --logger 'trx;LogFileName=focused.trx' --results-directory TestResults/ThemeTint` | **46 PASS**, 1 s |
| `& $sdk test AVNetworkToolkit.sln -c Release --no-restore -p:OutputPath=bin/ThemeTint/ --logger 'trx;LogFileName=full.trx' --results-directory TestResults/ThemeTint` | **1071 PASS / 0 failed/skipped**, 23 s; TRX SHA-256 `9bc892e7ff8ec8336314b5d6603f544a955d1df6a15222d14c5a60c88ba0fcbb` |
| `& $sdk build scripts/ProjectUiSmoke/ProjectUiSmoke.csproj -c Release --no-restore -p:OutputPath=bin/ThemeTintUi/` | **0 warnings/errors** |
| Harness `TestResults/ThemeTint/Accepted-theme-palettes --theme-palettes` | **10 captures / 0 bindings**; actual settings control/persistence, Black/Blue/Light/System, current/fresh nested windows, genuine minimize/restore, effective native backdrop and high-contrast round trip PASS |
| Harness `TestResults/ThemeTint/Verified-workspace --workspace` | **52 captures / 0 bindings**, Light/Dark 1200x850 and 760x520; New/Open/Save accessibility/focus/order/bounds, visible project identity, New refusal/acceptance and retained adapter/local profiles/source/browser/apply context PASS |
| Harness `TestResults/ThemeTint/Verified-themes --themes` | **8 captures / 0 bindings**, existing nested-window light/dark/native-theme regressions PASS |
| Default harness `TestResults/ThemeTint/Accepted-all` | **136 captures / 0 bindings PASS**, existing project/device/apply/recovery/Link-Local/adapter/mDNS/workspace and draft/focus/exit guards, including eight added toolbar captures |

Retained intermediate failures: one harness compile error used Count on an integer fake-browser counter; corrected. New-action assertions initially assumed a clean document and zero previous fake-browser calls; corrected to existing new-unsaved semantics and before/after counters. A Source→Import→Export→Add focus-order run failed intermittently, as previously recorded on unchanged product source; final standalone/default serial runs pass with the same assertion. Row geometry now compares aligned centers with existing one-pixel tolerance, accommodating shorter icon-only actions. Native WindowChrome and Loaded-order failures above were corrected before final checks. No final guard or assertion was skipped.

Visual inspection of actual normal Blue main/settings and minimum Blue toolbar confirms existing Fluent hierarchy, readable tint, visible New and project identity, accessible compact file actions and fixed settings footer. This is rendered correspondence to the crop, not pixel identity or physical-DPI/accessibility certification. Self-review applied design-system, debugging, change-impact-analysis, testing, code-review and visual-qa; no independent-agent review claimed and no remaining material scoped defect found.

## Limits and next action

No native NIC/apply/UAC/probe, OS theme switch, production-store write, install/upgrade, public push/release or phase acceptance. Owner's original restore failure and physical wallpaper/DPI/Narrator/driver variants remain UNVERIFIED. System Mica can still change appearance while inactive by Windows policy; choose Dark — Blue for stable blue. Existing journal/data/updater/manual acceptance limits remain. No new phase or terminal implementation; next safe action is owner review of the separate updated local package.

## Same-source local packages

Implementation/package source **19a360a9a98a60ab3a27ef1728caa53d8f233e68**, committed locally on main. Frozen with git archive into `out/ProjectTheme-19a360a/source.zip`, expanded to Source. From that directory, existing `scripts/build_packages.ps1 -Dotnet $sdk -Compiler "$env:LOCALAPPDATA/AVNetworkToolkit.BuildTools/InnoSetup-6.7.4/ISCC.exe" -SourceCommit 19a360a9a98a60ab3a27ef1728caa53d8f233e68 -OutputDirectory '../Packages'` PASS; source/runtime/WPF/JSON payload self-test PASS. Version remains 1.1.7 Preview, no production update key. Both contain .NET 10.0.14 and MIT/third-party notices.

| Artifact | Size | SHA-256 |
|---|---:|---|
| `out/ProjectTheme-19a360a/Packages/AVNetworkToolkit-1.1.7-win-x64-setup.exe` | 67,894,726 bytes | `9d8228c44efc3780ee7459b5ff39fcb94a81d7f40fafb89362873c7f80136219` |
| `out/ProjectTheme-19a360a/Packages/AVNetworkToolkit-1.1.7-win-x64-portable.zip` | 68,445,137 bytes | `bcd47dcbc7f0a92d7c8c4b12494285cf610424e3a5225a7b694afa77a842ff3e` |

Root `scripts/test_packaging_tools.ps1` with the same compiler and `-ResultsDirectory out/ProjectTheme-19a360a/CompilerChecks` PASS: pinned files and four rejection controls. ZIP expanded to ZipVerified; all eight file names/counts/SHA-256 equal payload. Recomputed both package hashes equal package-manifest.json. Extracted `scripts/test_package_self_test.ps1 -Executable out/ProjectTheme-19a360a/ZipVerified/NetworkProfileManager.exe -ResultsDirectory out/ProjectTheme-19a360a/ExtractedChecks` PASS: packaged WPF/JSON load, create-only report, three malformed diagnostics and four retired-worker rejections. Report source **1.1.7+19a360a9a98a60ab3a27ef1728caa53d8f233e68**, runtime .NET 10.0.14, Preview, no production key; Success/JsonValidated/WpfRendered true.

Assessment: **SHIP WITH KNOWN RISKS for local owner review**, not public-release/native/installer acceptance. Neither package was installed or substituted into a running app. Hosted-only install/runtime-isolation tests NOT RUN on this computer. Exit the older tray app before using the updated package; portable requires extraction of all adjacent files. Final planning/tooling/whitespace verification is recorded in the STATUS handoff.
