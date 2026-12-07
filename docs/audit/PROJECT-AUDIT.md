# Project audit — AV Network Toolkit (BAWA-adapted), 2026-12-07

Read-only audit of the existing application. This audit changed no production source, project, build or tracking file. New files are limited to `docs/audit/`. Nothing was committed or pushed.

| | |
|---|---|
| Fork | https://github.com/Elguajo/AV-Network-Toolkit |
| Branch / HEAD | `main` @ `16f939c1686bc1f61947dac56ef934031ec756fb` (16 commits ahead of `origin/main`) |
| Working tree at start | clean |
| Concurrent changes (not audited) | While this audit ran, another session committed `45d8d42` "ui: Test connection replaces inline Network tests (UI-PROFILE-PAGE-01)" and `7a532f0` (its status record), and left further uncommitted edits in `app/`, `scripts/ProjectUiSmoke/` and `test/`. All findings, measurements and screenshots refer to `16f939c`. The profile-page screenshots and AUD-07 should be rechecked against the newer source. |
| Active phase | Phase 07 `AWAITING_REVIEW` (per `STATUS.md`, `phases/07-*.md`) |
| Installed build observed | `C:\Program Files\AV Network Toolkit` = `1.1.17+4742fea` (read-only counters only) |
| Audit method | Installed `project-audit` orchestrator skill, BAWA methodology adapted per [BAWA-COMPATIBILITY.md](BAWA-COMPATIBILITY.md) |

## Documents

| Document | Content |
|---|---|
| [ARCHITECTURE-REVIEW.md](ARCHITECTURE-REVIEW.md) | Stack, modules, data flow, size/churn hot spots, MVVM drift, error handling, Windows integration |
| [SECURITY-REVIEW.md](SECURITY-REVIEW.md) | Trust boundaries, elevation, data integrity, dependencies, supply chain, signing |
| [UI-UX-REVIEW.md](UI-UX-REVIEW.md) | Design-system conformance, layout at minimum width, accessibility evidence, navigation |
| [PERFORMANCE-BASELINE.md](PERFORMANCE-BASELINE.md) | Measured build/test/startup/memory/idle-CPU numbers and method |
| [TEST-COVERAGE.md](TEST-COVERAGE.md) | Unit results, line/branch coverage by layer, UI harness, CI state, flakiness |
| [BAWA-COMPATIBILITY.md](BAWA-COMPATIBILITY.md) | What BAWA is, why it is not installed here, which parts apply to this WPF app |
| [IMPROVEMENT-ROADMAP.md](IMPROVEMENT-ROADMAP.md) | All findings with evidence, fix, alternatives, risk, acceptance criteria; milestones M1–M4 |
| [baseline-screenshots/](baseline-screenshots/) | 10 captures from the isolated UI harness (fixture data only, RFC 5737 addresses) |

## Discovery summary

- **Purpose.** A Windows tray utility for AV/field engineers: named IPv4 profiles applied to a chosen adapter (DHCP/static, gateway, DNS), project files that bundle profiles and device web-interface links, Apply & Open, Link-Local, IP scanner, mDNS discovery, network tests, history/recovery, updates. English UI only (ADR-011).
- **Stack.** .NET 10 (`net10.0-windows`, SDK pinned 10.0.403 in `global.json`), WPF + WinForms (tray `NotifyIcon`), WPF-UI 4.2.0 (Fluent), Newtonsoft.Json 13.0.3, JsonSchema.Net 7.4.0. xUnit 2.5.3 tests. Inno Setup 6.7.4 installer + self-contained single-file ZIP. GitHub Actions (`build.yml`, `release.yml`).
- **Size.** About 18,300 lines of C#/XAML in `app/` (106 files), about 15,900 lines of tests and harness. 1,202 unit tests. 28-mode isolated WPF harness (`scripts/ProjectUiSmoke`).
- **Architecture.** MVVM with partial-class `MainWindow` shell, view models per feature, services with Windows boundaries behind interfaces, and a hardened elevation path: the UI stays `asInvoker`; IPv4 changes go to a session-lived elevated worker over a user-only named pipe with typed, size-limited, duplicate-rejecting JSON, peer-image checks, pre-mutation journal and post-change verification (ADR-019/073/077).
- **History.** 247 commits since 2026-05-18. Highest churn: `app/Strings/En.xaml` (46), `scripts/ProjectUiSmoke/Program.cs` (44), `app/MainWindow.xaml` (30), `app/MainWindow.xaml.cs` (28). Since 2026-11-20 the change focus is the shell (`MainWindow.xaml` 13, `MainWindow.xaml.cs` 10). Tracking files change most: `STATUS.md` 169, `TASKS.md` 131, `DECISION_LOG.md` 95.
- **Governance.** Heavy, explicit gate system (AGENTS.md, 84 ADRs, phase files, `STATUS.md`, `TASKS.md`). Earlier audits exist and were remediated: [REPOSITORY_AUDIT_2026-11-01](../testing/REPOSITORY_AUDIT_2026-11-01.md) (A26-01…08), the 2026-11-08 professional, UX-efficiency and visual/motion audits (ADR-070/071/072). This audit does not reopen fixed items without new evidence and does not duplicate open items already tracked (PERF-02…08, APPLY-LATENCY-01, APPLY-MIXED-01, UPD-04, UI-DPI-01, UX-REVIEW-02, UI-MOTION-01).

## Executive health summary

The product core is in good shape. The network-mutation path, URL/browser boundary and project JSON validation are more defensive than typical tools in this class. Services and view models have 77–82 % line coverage, the Release build is at 0 warnings, and there are no known-vulnerable packages.

The risks are now around the edges of that core, not in it:

1. **Process lifecycle.** There is no single-instance guard, and a second instance's session save deletes the first instance's unsaved draft files (mechanism reproduced in isolation).
2. **Diagnosability.** There are no global exception handlers and no log. Twenty-six async-void entry points can end the process silently if an exception escapes, and elevated `netsh` failures lose their error text.
3. **Idle cost.** When the main window is visible and the user is idle, the app uses about 9–11 % of one CPU core, both in the owner's installed 1.1.17 and in a fresh demo instance. Minimized, it uses about 0.2 %.
4. **Verification drift.** The last green CI run was 94 commits ago, the last run (2026-12-05) failed, and the UI shell, where most recent work lands, has 0 % unit coverage and its harness does not run in CI.
5. **Dependencies.** WPF-UI 4.2.0 is marked deprecated on NuGet for "CriticalBugs". The JsonSchema.Net upgrade path changes license at 9.x.

**No P0 (ship-stopping) defect was found.** Six P1 items, eight P2 and five P3 are listed in the [roadmap](IMPROVEMENT-ROADMAP.md).

## Findings at a glance

| ID | P | Area | Finding | Evidence type |
|---|---|---|---|---|
| AUD-01 | P1 | Data integrity / OS integration | No single-instance guard; a second instance deletes the first instance's session drafts | Code + isolated repro |
| AUD-02 | P1 | Error handling / logging | No global exception handlers, no diagnostic log, 26 async-void entry points, netsh stderr discarded | Code |
| AUD-03 | P1 | Performance | About 9–11 % of one core while visible and idle; about 0.2 % minimized | Measured (installed + demo) |
| AUD-04 | P1 | Dependencies | WPF-UI 4.2.0 deprecated for "CriticalBugs"; 4.3.0 (MIT) available | `dotnet list package --deprecated`, NuGet API |
| AUD-05 | P1 | Build / release | CI last green 94 commits ago; last run failed (flaky elevated-session test); push events do not trigger runs | `gh run list`, STATUS.md |
| AUD-06 | P1 | Testing | Shell and views have 0 % unit coverage (about 4,500 coverable lines); the UI harness is manual-only | Coverage run, build.yml |
| AUD-07 | P2 | UI | At the 760-px minimum width, profile rows collapse: names truncate, summaries wrap to about 8 lines | Harness screenshot |
| AUD-08 | P2 | Architecture | Shell logic concentrates in `MainWindow` code-behind (1,221 lines, 25 Click handlers) and four view models over 400 lines | Code metrics |
| AUD-09 | P2 | Security / distribution | Installed EXE is not Authenticode-signed (SmartScreen block) | `Get-AuthenticodeSignature` |
| AUD-10 | P2 | Performance / reliability | Scanner uses up to 128 blocking threads with sync-over-async waits for up to 65,536 hosts; 35 % coverage | Code; timing UNVERIFIED |
| AUD-11 | P2 | Supply chain | No NuGet lock file, Actions pinned by tag, mixed runner images, two JSON stacks, JsonSchema.Net license change at 9.x | Repo + NuGet API |
| AUD-12 | P2 | Governance | `STATUS.md` 548 KB, `DECISION_LOG.md` 125 KB; phase checkboxes not reconciled with shipped work | File sizes, TASKS.md |
| AUD-13 | P2 | Testing | Test fixtures depend on the repo layout; two known flaky checks; about 1.5 GB of stale build output folders | Test run, `du` |
| AUD-14 | P2 | Accessibility | Narrator / Accessibility Insights never run; uneven automation names in scanner and device views | STATUS.md "NOT RUN", XAML counts |
| AUD-15 | P3 | Code quality | 23 retired-language (Turkish) fallback strings, an orphan doc comment and an unused method | Grep |
| AUD-16 | P3 | Design system | 56 of 1,240 margin/padding values are off the 4-px grid; DESIGN.md prescribes them, so no change is recommended | XAML lint |
| AUD-17 | P3 | Performance | Working set 190–212 MB fresh, 330–380 MB after 3.3 h; no trend data | Measured |
| AUD-18 | P3 | Security | Plaintext device passwords in project files and drafts are an owner-accepted risk; record an optional protected-storage alternative only | ADR-024/079/080 |
| AUD-19 | P3 | Release | `release.yml` hard-codes version 1.1.7, its title and its notes file | Workflow source |

## Checks that could not be executed

| Check | Status | Reason |
|---|---|---|
| Launch of the release app against real user data | NOT RUN | Would read/write the owner's production data root; AGENTS.md forbids state-changing tests on it. A Debug `--demo` build with a throwaway data folder was used instead. |
| Second-instance end-to-end data loss | NOT RUN | Requires two real instances on the owner's data. Mechanism reproduced on `ProjectSessionStore` in a temp folder. |
| Network mutation, UAC, elevated worker, DAD, recovery | NOT RUN | Live OS changes forbidden without an isolated test machine. |
| IP scan / mDNS / ping timing on a live network | NOT RUN | Live scanning forbidden; scanner performance is code-reasoned only. |
| Release (non-Debug) startup time | NOT RUN | Demo mode is compiled only into Debug; Release startup would require real data. |
| Narrator, Accessibility Insights, 150/200 % DPI, mixed monitors | NOT RUN | Requires interactive manual sessions; already tracked as UI-DPI-01 / NOT RUN in STATUS. |
| Installer build, signing, update handoff | NOT RUN | Out of scope for a read-only audit. |
| BAWA skills execution | NOT POSSIBLE | BAWA is not installed in Claude Code or Codex on this machine; its public SKILL.md files were read instead (see BAWA-COMPATIBILITY.md). |
| CI-hosted WPF harness feasibility | UNVERIFIED | Not attempted; requires a workflow change. |
| Root cause of idle CPU | UNVERIFIED | Measured and localized to the visible window; not traced. |

## Commands used (reproducible)

```powershell
$env:DOTNET_ROOT = 'D:\DEV\TOOLS\dotnet'
D:\DEV\TOOLS\dotnet\dotnet.exe build app/NetworkProfileManager.csproj -c Release --no-incremental --artifacts-path <scratch>\art
D:\DEV\TOOLS\dotnet\dotnet.exe test test/NetworkProfileManager.Tests.csproj -c Debug --collect:"XPlat Code Coverage" --results-directory <scratch>\tr2
D:\DEV\TOOLS\dotnet\dotnet.exe build scripts/ProjectUiSmoke/ProjectUiSmoke.csproj -c Release --artifacts-path <scratch>\smoke-art
<scratch>\smoke-art\bin\ProjectUiSmoke\release\ProjectUiSmoke.exe <out> --workspace   # also --tool-pages, --navigation, default
D:\DEV\TOOLS\dotnet\dotnet.exe list app/NetworkProfileManager.csproj package --vulnerable --include-transitive
D:\DEV\TOOLS\dotnet\dotnet.exe list AVNetworkToolkit.sln package --outdated
D:\DEV\TOOLS\dotnet\dotnet.exe list app/NetworkProfileManager.csproj package --deprecated
gh run list --repo Elguajo/AV-Network-Toolkit --limit 8
```

Git commands used a per-command `-c safe.directory=...` because the repository owner SID differs from the current user. No global git configuration was changed.

## Recommended next step

Review [IMPROVEMENT-ROADMAP.md](IMPROVEMENT-ROADMAP.md) milestone **M1 — Stabilize and make failures visible**, and approve, amend or reject it. Implementation has not started.
