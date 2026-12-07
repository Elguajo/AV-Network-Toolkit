# Performance and resource baseline — 2026-12-07

Scope: audit area 4. All numbers were measured on the owner's workstation (Windows 11 Pro 10.0.26300, .NET SDK 10.0.403 from `D:\DEV\TOOLS\dotnet`) on 2026-12-07 between 00:29 and 00:45 local time. Single machine, small samples, not a lab benchmark: treat them as a **baseline to compare against**, not as absolute targets.

Safety: no real network change, scan or probe was run. The owner's running installed app was only *observed* through process counters, and nothing was sent to it. Startup measurements used the Debug-only `--demo` mode, which redirects all data to `%TEMP%\NetworkProfileManager-demo` and uses invented adapters (`app/Helpers/DemoMode.cs`).

## 1. Build and test

| Metric | Value | Command |
|---|---|---|
| Release build, app, `--no-incremental` | 10.5 s, **0 warnings, 0 errors** | `dotnet build app/NetworkProfileManager.csproj -c Release --no-incremental` |
| Debug build of app (incremental, warm) | 4.7 s | `dotnet build … -c Debug` |
| UI harness build (Release) | 8.4 s | `dotnet build scripts/ProjectUiSmoke/ProjectUiSmoke.csproj -c Release` |
| Unit tests, 1,202 tests, with coverage | 34 s test time, 47 s wall | `dotnet test test/NetworkProfileManager.Tests.csproj -c Debug --collect:"XPlat Code Coverage"` |
| UI harness `--workspace` | 17.5 s (PASS) | `ProjectUiSmoke.exe <out> --workspace` |
| UI harness `--tool-pages` | 6.8 s (PASS) | |
| UI harness `--navigation` | 15.4 s FAIL (timeout) → 7.4 s PASS on rerun | |
| UI harness default mode | 26.7 s (PASS) | |
| Installed footprint | 80 MB; single-file `NetworkProfileManager.exe` 70.2 MB + 5 native WPF DLLs | `du -sh "C:\Program Files\AV Network Toolkit"` |

## 2. Startup (Debug demo build, 3 runs)

| Run | Window handle | Responding + title | Working set | Private | Handles | Threads |
|---|---|---|---|---|---|---|
| 1 | 2,876 ms | 2,991 ms | 212.2 MB | 151.7 MB | 1,051 | 19 |
| 2 | 2,147 ms | 2,180 ms | 200.5 MB | 150.4 MB | 1,026 | 19 |
| 3 | 2,101 ms | 2,133 ms | 212.5 MB | 158.6 MB | 1,052 | 21 |

Caveats: Debug build (no optimizations, JIT), demo seeding, first run partly cold. A Release single-file build will be faster. Release startup was **NOT RUN** because it would read the owner's real data root. BAWA `performance` cites about 420 ms for a self-contained WinUI template. That is not comparable here, and no target is set until a Release harness exists (see AUD-03 acceptance criteria).

## 3. Idle CPU — AUD-03 (P1)

| Process | State | Sample | CPU | Share of one core |
|---|---|---|---|---|
| Installed 1.1.17 (owner instance, uptime 3.3 h) | Window visible, user idle 126+ s | 30 s | 2,531 ms | **8.4 %** |
| Same | Same, second sample | 20 s | 1,844 ms | **9.2 %** (1,391 ms on one thread, 469 ms on another) |
| Same | Lifetime average | 3.29 h | 221.1 s | 1.9 % |
| Fresh demo instance (Debug) | Visible, 8–23 s after start | 15 s ×3 | 1,188 / 1,484 / 4,938 ms | 7.9 / 9.9 / 32.9 % |
| Fresh demo instance (Debug) | Visible, idle after 30 s settle | 30 s | 3,281 ms | **10.9 %** |
| Same instance | **Minimized** | 30 s | 47 ms | **0.2 %** |

Interpretation: the cost appears only while the window is visible and disappears when minimized. That pattern points to continuous rendering (an active animation clock or a `CompositionTarget.Rendering` subscriber), not to background work. For a tray utility used on field laptops, about 10 % of one core while the window is merely open is a battery and fan cost.

Candidate causes from code (**UNVERIFIED**, to be confirmed with a trace before any change):

1. `MainWindow.xaml:674`, an indeterminate `ui:ProgressRing` inside the `IsLoading` overlay that is collapsed most of the time. A community report on dotnet/wpf ([issue #1509](https://github.com/dotnet/wpf/issues/1509)) describes indeterminate progress animations consuming CPU while collapsed. That issue was closed as fixed in 2022, and whether it applies to WPF-UI's `ProgressRing` on .NET 10 is unknown.
2. Animations in WPF-UI control templates or the app's motion cues (`Helpers/MotionCue.cs`) left running.
3. `SmoothWheelScrolling` subscribing to `CompositionTarget.Rendering` and not unsubscribing in some path (`Helpers/SmoothWheelScrolling.cs:78,133`). Less likely, because the idle sample had no wheel input.

Method to attribute: `dotnet-trace collect --profile cpu-sampling` or WPR with the GPU/DesktopComposition profile on the demo build while idle and visible. Then toggle candidates (for example bind `IsIndeterminate` to `IsLoading`) and re-measure. **Acceptance:** visible-idle CPU ≤ 1 % of one core averaged over 60 s, 30 s after startup, in Release; minimized stays ≤ 0.5 %; measured before and after in the commit message (BAWA `performance` loop).

## 4. Memory — AUD-17 (P3)

| Process | Working set | Peak WS | Private |
|---|---|---|---|
| Fresh demo (Debug), about 10–25 s after start | 190–212 MB | — | 150–159 MB |
| Installed 1.1.17 after 3.3 h | 330–364 MB | 383 MB | 238 MB |

There is not enough data to call this a leak, and no reference value for a comparable WPF-UI app was established (UNVERIFIED). Recommendation: after AUD-03, record WS/private bytes at start, at 1 h and at 8 h with the window hidden in the tray, and open an issue only if growth continues.

## 5. Known performance items already tracked (not duplicated)

| ID | Topic | State in TASKS.md |
|---|---|---|
| APPLY-LATENCY-01 | Apply review latency (6–14 s observed earlier; elevated apply + observation 20–30 s) | OPEN |
| PERF-02 | Startup/Refresh synchronous reads | OPEN, duration UNVERIFIED |
| PERF-03 | Scanner settings per-character writes | OPEN |
| PERF-04 | PowerShell readiness dependency in Apply/Link-Local | OPEN |
| PERF-05 | Synchronous import/export/CSV | OPEN |
| PERF-06 | Synchronous storage startup | OPEN |
| PERF-07 | Small settings/layout writes | OPEN |
| NT-PERF-01 | Network tests inventory (native 50–76 ms vs PowerShell 5.1 s) | EVIDENCE_RECORDED |

## 6. Scanner resource model — AUD-10 (P2, code-reasoned)

`IpScannerService.ScanRangeAsync` starts up to `MaxParallel` (default and max 128) dedicated `Thread`s for up to `MaxHosts` = 65,536 addresses. Each host does a blocking ICMP wait (`GetAwaiter().GetResult()`), an optional ARP (`SendARP`) and an optional TCP probe that starts one `Task.Run` per port and blocks on `Task.WaitAll(…, timeout + 700)`. The reverse DNS lookup also blocks (`task.Wait(700)`). Progress is reported once per host through `Progress<T>` plus a nested `Dispatcher.Invoke`, so a /16 sweep posts about 65k UI updates. No timing was measured because live scanning is forbidden. Recommended measurement on loopback/fake probes: wall time and peak thread count for /24 and /16 with TCP probing on, and UI-thread blocking (BAWA threshold: nothing on the UI thread longer than 50 ms).

## 7. Re-running this baseline

```powershell
$env:DOTNET_ROOT='D:\DEV\TOOLS\dotnet'
D:\DEV\TOOLS\dotnet\dotnet.exe build app/NetworkProfileManager.csproj -c Debug --artifacts-path <scratch>\dbg-art
# Start: NetworkProfileManager.exe --demo Dark; poll MainWindowHandle; sample TotalProcessorTime over 30 s visible, then minimized (ShowWindow 6).
```

The PowerShell sampling used `Get-Process`, `TotalProcessorTime`, `WorkingSet64`, `PrivateMemorySize64` and `GetLastInputInfo` to confirm the user was idle. All demo processes were stopped afterwards. The owner's instance (PID 46732) was not touched.
