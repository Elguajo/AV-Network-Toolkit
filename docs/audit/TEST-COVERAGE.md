# Test and regression coverage — 2026-12-07

Scope: audit areas 10 (testing and regression coverage) and 12 (build and release infrastructure). Source state `16f939c`.

## 1. Results this audit

| Run | Command | Result |
|---|---|---|
| Release build | `dotnet build app/NetworkProfileManager.csproj -c Release --no-incremental` | PASS, 0 warnings, 0 errors |
| Unit tests (repo layout) | `dotnet test test/NetworkProfileManager.Tests.csproj -c Debug --collect:"XPlat Code Coverage"` | **1,202 passed, 0 failed, 0 skipped** (34 s) |
| Unit tests (out-of-tree `--artifacts-path`) | same with `--artifacts-path <scratch>` | 1,196 passed, **6 failed**: tests walk up from the output folder to find `AVNetworkToolkit.sln` (`NativeDialogGuardTests`, `StringResourceTests` ×3, `ProjectJsonTests`, `DevicePasswordTests`) |
| UI harness `--workspace`, `--tool-pages`, default | `ProjectUiSmoke.exe <out> <mode>` | PASS, 0 binding errors |
| UI harness `--navigation` | same | FAIL first ("Diagnostic fixture timed out"), PASS on rerun |
| Vulnerable packages | `dotnet list … package --vulnerable --include-transitive` | none |

1,202 test cases come from 603 `[Fact]`/`[Theory]` methods in 63 test files.

## 2. Line and branch coverage (coverlet, Debug, unit tests only)

Overall: **58.3 % lines (5,642 / 9,680), 56.5 % branches (4,520 / 8,002).**

| Layer | Covered / coverable lines | Line coverage |
|---|---|---|
| Models | 384 / 418 | 91.9 % |
| ViewModels | 4,322 / 5,304 | 81.5 % |
| Services | 5,874 / 7,580 | 77.5 % |
| Commands | 14 / 20 | 70.0 % |
| Helpers | 634 / 1,398 | 45.4 % |
| Converters | 18 / 100 | 18.0 % |
| **Views (code-behind)** | 0 / 1,960 | **0 %** |
| **App + MainWindow partials** | 38 / 2,540 | **1.5 %** |

Coverlet counts are per-class line hits, so the layer totals are larger than the raw file line counts. Use them for relative comparison only.

Lowest-covered services and view models (≥ 40 coverable lines):

| File | Coverage | Note |
|---|---|---|
| `Services/PackageSelfTest.cs` | 0 % | Exercised by packaging scripts, not unit tests |
| `Services/ApplicationUpdateHandoff.cs` | 5.6 % | Process/installer handoff; native acceptance pending (UPD-04) |
| `Services/WindowsDiagnosticPingPlatform.cs` | 13.2 % | OS boundary |
| `Services/StorageStartup.cs` | 17.0 % | Startup consent/migration UI path |
| `Services/WindowsAdapterDiagnostics.cs` | 32.7 % | PowerShell boundary |
| `Services/DevicePasswordClipboard.cs` | 34.5 % | Clipboard ownership/cleanup |
| `Services/IpScannerService.cs` | 35.2 % | AUD-10 |
| `ViewModels/IpScannerViewModel.cs` | 36.4 % | AUD-10 |
| `ViewModels/ApplicationUpdateViewModel.cs` | 42.7 % | |
| `Services/ProjectApplyElevation.cs` | 44.2 % | Worker and pipe paths need real elevation |

The low numbers at OS boundaries are expected and acceptable: those are thin adapters behind interfaces, and the logic they call is covered. The real gap is the shell.

## 3. Findings

### AUD-06 — Shell has no automated regression gate (P1)

The UI shell (`MainWindow` partials, `Views/*.xaml.cs`), about 4,500 coverable lines, has no unit coverage. It is where ADR-079…084 and UI-DIALOGS-01 landed (project tabs, session restore, folder tabs, tool pages, in-page editor, confirmations). The 28-mode `ProjectUiSmoke` harness covers this area well, but:

- it is not part of the solution and is **not run in CI** (`build.yml` runs only the unit project and plan validation);
- it is run manually and selectively. STATUS.md for UI-DIALOGS-01 records "NOT RUN: the full 22-mode harness";
- some modes are timing-sensitive (`--navigation` failed then passed in this audit; STATUS.md records earlier one-off failures of `--visual-motion-fix`, `--adapter-visibility` and `--profile-followup`).

Recommendation: a CI job that builds the harness and runs a curated *stable* subset (`--workspace`, `--tool-pages`, `--project-tabs`, `--confirmation-dialogs`, default) with one automatic retry, uploads the PNGs as artifacts and fails on binding errors. Feasibility on GitHub-hosted Windows runners is **UNVERIFIED** and must be proven first with a throwaway workflow run, because the harness creates and renders real windows. In parallel, move shell decision logic into view models as AUD-08 proceeds, so it becomes unit-testable.

### AUD-05 — CI is not a working gate (P1)

| Evidence | Source |
|---|---|
| Last successful `build` run: 41846691919 on 2026-11-04 (`bd311e3`) | `gh run list` |
| Last run: 47504986666 on 2026-12-05, **failure**: 1,195/1,196, `ElevatedApplySessionTests.WorkerThatEndedWhileIdleIsReplacedWithoutAnUnknownResult` fails on the runner, passes locally | `gh run list`, STATUS.md line 93 |
| 94 commits (41 touching `app/`) since the last green run; 39 since the failed run | `git rev-list --count bd311e3..main` |
| `build.yml` declares `on: push`, but STATUS.md states push events do not start runs in this repository; runs are dispatched manually | STATUS.md |
| 16 local commits not pushed | `git rev-list --count origin/main..main` |

Effect: every local install since 1.1.8 (ten owner builds, 1.1.8–1.1.17) relied on local runs only. Recommendation: make the flaky test deterministic (inject the clock/timeouts instead of real waits), find why push events do not trigger (repository Actions settings, or the `workflow_call` reuse; UNVERIFIED), and treat a green run on the exact commit as a precondition for an owner install.

### AUD-13 — Test infrastructure fragility (P2)

- **Repository-layout coupling.** Four test files locate the repo by walking up to `AVNetworkToolkit.sln` (`test/NativeDialogGuardTests.cs:18`, `test/DevicePasswordTests.cs:149`, `ProjectJsonTests`, `StringResourceTests`). They fail with `--artifacts-path` or any out-of-tree output. Fix: pass the repo root through an MSBuild property (`AssemblyMetadata`) or copy the needed files as test content.
- **Known flaky checks.** `ElevatedApplySessionTests` (CI), harness `--navigation` hover/diagnostic timeout.
- **Stale build output.** About 70 named output folders under `app/bin` (982 MB) and 36 under `test/bin` (508 MB), plus 17 `.trx` files under `test/TestResults`. Ignored by git, but they slow searches and confuse tooling. Housekeeping only, and only with owner approval.

## 4. Build and release infrastructure (area 12)

| Item | State | Note |
|---|---|---|
| `build.yml` | Restore → Release build → unit tests (TRX artifact) → plan validation (Python) → self-contained installer/ZIP → pinned Inno verification → packages verified on a runner without global .NET → artifacts | Thorough when it runs |
| `release.yml` | Calls `build.yml`, then publishes after source/version checks. **Version, title and notes file are hard-coded to 1.1.7** (`release.yml:33,52,56`) | Deliberate per-release edit, but no 1.1.8–1.1.17 build can be published without editing the workflow. AUD-19 (P3): derive the version from the csproj and keep the manual-dispatch gate |
| Local install | PS 5.1 equivalent of `build_packages.ps1` (the script needs PowerShell 7, absent on this machine), pinned Inno 6.7.4, UAC install, payload hash and self-test | Documented in memory/STATUS; reproducibility depends on a scratchpad script that is not in the repo |
| Version policy | Patch bump per local install (owner rule) | 10 versions consumed by unpublished local builds; fine, but release notes/CHANGELOG must keep "not published" markers (they do) |
| Static analysis | None configured (no analyzers package, no `.editorconfig`, no `TreatWarningsAsErrors`) | 0 warnings today is by discipline, not enforced. Optional P3 |
| Signing | None | AUD-09 |

## 5. Not run

Installer build, packaged self-test, release workflow, full 28-mode harness, native network/UAC tests, Narrator. Reasons are in [PROJECT-AUDIT.md](PROJECT-AUDIT.md#checks-that-could-not-be-executed).
