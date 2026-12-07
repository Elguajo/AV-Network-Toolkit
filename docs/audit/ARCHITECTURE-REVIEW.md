# Architecture review — 2026-12-07

Scope: audit areas 1 (architecture/modularity), 2 (code quality), 8 (Windows OS integration), 9 (error handling/logging) and 11 (dependencies). Source state `16f939c`. Read-only.

## 1. Stack and build

| Item | Value | Source |
|---|---|---|
| Runtime | .NET 10, `net10.0-windows`; SDK 10.0.403 pinned (`rollForward: latestPatch`) | `global.json`, csproj |
| Support window | .NET 10 is LTS, end of support 2028-11-14 | [.NET support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core) |
| UI | WPF + WPF-UI 4.2.0 (Fluent, Mica); WinForms only for the tray `NotifyIcon` | `app/NetworkProfileManager.csproj` |
| JSON | System.Text.Json (project files, wire, session) **and** Newtonsoft.Json 13.0.3 (legacy profile import, settings, update manifest) | grep of `JsonSerializer` / `JsonConvert` |
| Schema | JsonSchema.Net 7.4.0, embedded `project.avnet*.schema.json` | csproj |
| Manifest | `asInvoker`, PerMonitorV2 DPI | `app/app.manifest` |
| Packaging | Self-contained single-file EXE + 5 native WPF DLLs kept beside it on purpose (DLL-planting rationale in csproj); Inno Setup 6.7.4 installer; portable ZIP | csproj, `packaging/`, `scripts/build_packages.ps1` |
| Tests | xUnit 2.5.3, Microsoft.NET.Test.Sdk 17.8.0, coverlet 6.0.0; 1,202 tests | `test/*.csproj` |
| UI harness | `scripts/ProjectUiSmoke` (28 modes, isolated data roots, fake OS boundaries), not in the solution and not in CI | `scripts/ProjectUiSmoke/*.cs` |
| Repo-wide build config | None: no `Directory.Build.props`, `.editorconfig`, analyzers, `TreatWarningsAsErrors` or NuGet lock files | repo root |

## 2. Module map

```text
App (App.xaml.cs, App.Updates.cs)
 ├─ startup switches: --package-self-test | update handoff worker | --project-apply (elevated worker) | retired worker (fails closed)
 ├─ StorageStartup → AppPaths (verified data root, %USERPROFILE%\.av-network-toolkit)
 ├─ tray NotifyIcon, NetworkMonitorService, update timer
 └─ MainWindow (6 partial files, code-behind shell)
      ├─ MainViewModel ── AdapterViewModel, AdapterDiagnosticsViewModel, history/revert
      ├─ ProjectTabsViewModel ── ProjectViewModel (+ .Devices, .ProfileDraft) ── ProjectStore / ProjectJson / ProjectSessionStore
      ├─ tool pages: IpScannerViewModel, MdnsDiscoveryViewModel, Link-Local, Network tests
      └─ apply: LocalProfileApplyService / ProjectApplyCoordinator → ProjectApplyPolicy → ElevatedApplySession
                                                                          └─ pipe → elevated worker: ProjectApplyWorker → netsh.exe / registry (EnableDHCP) / observation (powershell.exe)
```

Strengths observed in code:

- **Mutation boundary is well isolated.** `ProjectApplyPolicy` (pure validation), `ProjectApplyWire` (256 KiB cap, depth 16, duplicate-key rejection, unknown-member rejection), `ProjectApplyElevation` (user-only pipe ACL with Network SID denied, `GetNamedPipeClientProcessId`/`ServerProcessId` and `QueryFullProcessImageName` peer checks), `ProjectApplyJournal` (pre-mutation record) and post-apply observation. `netsh.exe` is resolved from `System32` and called with `ArgumentList` (no shell).
- **Interfaces at OS boundaries** (18 interfaces: `IBrowserLauncher`, `IProjectApplyBoundary`, `IElevatedWorkerChannel`, dialog abstractions) make the core testable without touching the NIC, which the 77–82 % service/view-model coverage reflects.
- **Atomic writes** with temp-file + replace and revision checks are used for project files, journals, session and settings.

## 3. Size and churn hot spots (BAWA `improve-architecture` thresholds)

BAWA flags a C# file over 600 lines (act at 1,000), a class over 400 lines and code-behind over 300 lines. These are heuristics, not project rules. They are used here only to rank where structure costs the most.

| Unit | Lines | Threshold hit | Churn (commits) |
|---|---|---|---|
| `MainWindow` code-behind, 6 partials (`.xaml.cs`, `.ProjectTabs`, `.ToolPages`, `.Activity`, `.Navigation`, `.Layout`) | 1,221 | code-behind > 300 (×4) | `.xaml.cs` 28, `.xaml` 30 |
| `ProjectViewModel` (3 partials) | 897 | class > 400 | 12 |
| `MainViewModel` | 528 | class > 400 | 17 |
| `ProjectTabsViewModel` | 494 | class > 400 | — |
| `IpScannerViewModel` | 481 | class > 400 | — |
| `UserStorage` | 432 | class > 400 | — |
| `IpScannerService` | 410 | class > 400 | — |
| `Strings/En.xaml` | 821 | file > 600 (XAML) | 46 (highest in repo) |
| `MainWindow.xaml` | 684 | file > 600 (XAML) | 30 |

**AUD-08 (P2).** The shell has 25 `Click=` handlers against 9 bound commands in `MainWindow.xaml`, and keyboard bindings, tab session timers, Explorer launch, drag/drop and tool-page hosting live in code-behind. Every recent owner-visible change (ADR-079…084) landed here. These partials have 0 % unit coverage (see [TEST-COVERAGE.md](TEST-COVERAGE.md)) and are exercised only by the manual harness. This is the main maintainability risk. It is not a reason to rewrite. Use small seams: move decision logic (tab close and undo rules, session debounce, tool-page selection) into `ProjectTabsViewModel` or small testable services, and leave pure view plumbing in code-behind. One move per commit, behind the existing harness modes.

## 4. Code quality notes

| Observation | Location | Impact |
|---|---|---|
| 26 fire-and-forget async entry points: 16 `new RelayCommand(async p => …)`, 5 `async void` methods, 5 `+= async` event lambdas | e.g. `ViewModels/MainViewModel.cs:166`, `Views/AdapterListPanel.xaml.cs:16`, `App.Updates.cs:34`, `Views/PingWindow.xaml.cs:16` | An escaping exception ends the process; see §6 |
| `RelayCommand` has no async variant, no re-entrancy guard and relies on `CommandManager.RequerySuggested` | `Commands/RelayCommand.cs` | Double-activation is prevented ad hoc (e.g. `IsLoading`), not structurally |
| Sync-over-async in the scanner: `Task.WaitAll`, `task.Wait(700)`, `GetAwaiter().GetResult()` on up to 128 dedicated threads | `Services/IpScannerService.cs:155-346` | See AUD-10 |
| 21 empty `catch { }` blocks; most are deliberate best-effort cleanup (temp-file delete, process kill) | `HistoryRepository.Clear`, `NetworkService.GetAdapters`, `App.xaml.cs:365,375` | Acceptable for cleanup; `HistoryRepository.Clear` hides a failed delete after the UI says "History cleared" |
| Retired Turkish fallback text in 23 `Loc.Get/Format` defaults | e.g. `Services/NetworkService.cs:153`, `ViewModels/MainViewModel.cs:511` | Dead text (keys exist, enforced by `StringResourceTests`); P3 cleanup (AUD-15) |
| Orphan doc comment "Applies a static IP configuration" with no method, and unused private `PrefixToMask` | `Services/NetworkService.cs:105,219` | P3 cleanup |
| Two JSON libraries | see §1 | Two serializer behaviors to keep consistent; consolidation is optional and must not change file formats |

Positive: nullable reference types on, 0 build warnings in Release, consistent naming, comments explain *why* (e.g. the DLL-planting note in the csproj and the `QueryFullProcessImageName` rationale).

## 5. Windows OS integration (area 8)

| Capability | Implementation | Assessment |
|---|---|---|
| Elevation | `asInvoker`; UAC `runas` of the same EXE as a hidden session-lived worker (ADR-077) | Sound; matches BAWA `os-integrations` rule "never `requireAdministrator`" |
| Tray | WinForms `NotifyIcon`, closing hides to tray | OK |
| **Single instance** | **None.** A named mutex is held only during storage open (`UserStorage.cs:138`) | **AUD-01 (P1)**; see below |
| Startup | `HKCU\…\Run` with self-heal of the path, never re-enables a disabled entry | OK |
| Hotkeys | Window-scoped `KeyBinding`s (Ctrl+1…5, Ctrl+Tab …), not global `RegisterHotKey` | OK; no system-wide conflicts |
| Session end | `OnSessionEnding` saves project session | OK |
| Theme | Light/Dark/DarkBlue/System, high-contrast handling, Mica | OK |
| DPI | PerMonitorV2 declared; real 150/200 % unverified (UI-DPI-01) | Tracked |
| Adapter reads | `NetworkInterface`, registry fallback for offline static config, PowerShell `Get-CimInstance` for diagnostics | OK; PowerShell start latency already tracked (PERF-04, NT-PERF-01) |
| Code signing | Not signed | AUD-09 |

**AUD-01 detail.** `ProjectSessionStore.Write` (`app/Services/ProjectSessionStore.cs:82-101`) writes this instance's drafts and index, then deletes every `*.avnet.json` draft in `project-session/drafts` that its own index does not reference. With two instances on one data root, which is common for tray apps when the user launches from the Start menu while the first copy sits in the tray, each save removes the other instance's never-saved drafts. The last instance to exit decides what is restored, so drafts that exist only in the other instance are lost. Reproduced in isolation (temp folder, two `ProjectSessionStore` objects): an existing draft is deleted when the second store writes its session. Other effects: two tray icons, two `NetworkMonitorService` balloon streams, two elevated workers and two UAC prompts.

## 6. Error handling and logging (area 9)

- **No global handlers.** `App` subscribes to none of `Application.DispatcherUnhandledException`, `AppDomain.CurrentDomain.UnhandledException` or `TaskScheduler.UnobservedTaskException` (grep: 0 hits). Per [Microsoft docs](https://learn.microsoft.com/en-us/dotnet/api/system.windows.application.dispatcherunhandledexception), an unhandled UI-thread exception otherwise leads to WPF's default processing and shutdown. For a tray utility, that means the icon disappears with no message and no record.
- **No logging at all.** There is no `ILogger`, `Trace`, `EventLog` or file log (grep: 0 hits). User-facing errors go to snackbars/notifications and history; nothing survives for support.
- **Elevated command failures lose detail.** `RunNetshAsync` (`ProjectApplyElevation.cs:200-217`) reads stdout/stderr and then throws `IOException("Command failed.")` without the exit code or text. The worker's outer `catch { return 1; }` also drops the reason.
- Positive: the mutation path uses typed result stages (`Validation`, `Address`, `DnsPrimary`, …) and a journal, so *what* failed is visible to the user even if *why* is not.

**AUD-02 (P1)** recommends handlers plus a small local rolling diagnostic log under the existing data root. It must redact passwords and URLs with secrets (reuse `ProjectJson.ValidateUrl`'s secret-key list) and needs an ADR, because it is new persisted data.

## 7. Dependencies (area 11)

| Package | In use | Latest | License | Note |
|---|---|---|---|---|
| WPF-UI | 4.2.0 | 4.3.0 | MIT | **4.2.0 deprecated on NuGet, reason `CriticalBugs`** (`dotnet list package --deprecated`; NuGet catalog 2026-04-23). AUD-04 |
| Newtonsoft.Json | 13.0.3 | 13.0.4 | MIT | Patch |
| JsonSchema.Net | 7.4.0 | 9.7.1 | 7.4.0/8.0.0 MIT; **9.x custom "Open Source Maintenance Fee" binary terms** | Upgrade within 8.x unless the owner reviews 9.x terms. AUD-11 |
| xunit / runner | 2.5.3 | 2.9.3 / 4.0.2 | Apache-2.0 | Test-only |
| Microsoft.NET.Test.Sdk | 17.8.0 | 18.12.0 | MIT | Test-only |
| coverlet.collector | 6.0.0 | 10.1.1 | MIT | Test-only |

`dotnet list package --vulnerable --include-transitive`: no vulnerable packages for either project. Transitive set is small (Humanizer.Core, Json.More.Net, JsonPointer.Net, WPF-UI.Abstractions).

## 8. Recommendations (summary)

See [IMPROVEMENT-ROADMAP.md](IMPROVEMENT-ROADMAP.md) for acceptance criteria. Architecture-related items: AUD-01, AUD-02, AUD-04, AUD-08, AUD-10, AUD-11, AUD-15. None requires a stack change, rewrite or redesign.
