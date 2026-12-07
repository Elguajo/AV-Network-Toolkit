# Current implementation status — PHASE_07_AWAITING_REVIEW

## Snapshot — 2026-12-07

- Fork: https://github.com/Elguajo/AV-Network-Toolkit, branch `main` (ADR-017). HEAD: the docs commit containing this snapshot; last product commit `b3c2b11`. `origin/main` is at `723f3f9`; the 8 commits after it (2 Projects sidebar, 6 audit) and the docs commit are not pushed.
- Active phase: Phase 07 AWAITING_REVIEW (since 2026-11-01); bounded work since then runs under its own ADRs. Owner decision needed: accept or close Phase 07 (AUD-12).
- Completed (VERIFIED_LOCAL, not installed): audit M1 (ADR-086), Projects sidebar (ADR-087), audit M2–M4 items AUD-04, AUD-07, AUD-10, AUD-11, AUD-12, AUD-13, AUD-15, AUD-19 (ADR-088); AUD-16 and AUD-18 closed without change.
- In progress or open: AUD-05 (1 of 3 green CI runs, push trigger), AUD-06 (needs a push), AUD-08 (after AUD-06), AUD-02b, LEGAL-NOTICE-01. See [TASKS.md](TASKS.md).
- Blockers: push approval (AUD-05, AUD-06, the AUD-11 workflows); Accessibility Insights download approval (AUD-14); signing option and cost (AUD-09); an installed build for 8 hours (AUD-17).
- Tests last executed (2026-12-07, at `b3c2b11`): `dotnet build AVNetworkToolkit.sln -c Release` 0 warnings, 0 errors; unit 1258/1258 PASS in tree and with `--artifacts-path`; ProjectUiSmoke Release 25/25 modes PASS; `scripts/validate_plan.py` PASS (1413 links; jsonschema replaced by a stub, so schema checks NOT RUN). Live network, UAC apply, installed build: NOT RUN.
- Next action: owner reviews M2–M4 and decides on the push; then AUD-06 trial run on a hosted Windows runner.
- History: sections before 2026-12-07's M1 are in [the STATUS archive](docs/status-archive/STATUS-2026-10-31-to-2026-12-07.md) (verbatim). New sections go on top; when this file passes 30 KB, move the oldest sections to a new archive file.

## Audit milestones M2–M4 — ADR-088, 2026-12-07

- Fork https://github.com/Elguajo/AV-Network-Toolkit, branch `main`, commits `024a91d` (AUD-13), `8628ac1` (AUD-15 and Turkish removal), `b517667` (AUD-04), `b931a60` (AUD-10), `161efdb` (AUD-11, AUD-19), `b3c2b11` (AUD-07) and the docs commit with this section; not pushed, no version bump, not installed. Owner: "Можем сразу делать М2, М3 и М4", "Можешь полностью убрать турецкий язык".
- AUD-04: WPF-UI 4.3.0; `Helpers/NumberBoxLayoutFix` stops the new compact spin-button part from clipping NumberBox text (scanner "1000" showed as "10"); fail-first check in `--tool-pages`. 658 captures compared with two 4.2.0 runs: only the vendor preset buttons changed (now honor their padding). Licence notice added.
- AUD-07: profile rows at 760 px keep the name and a two-line summary; the row button reads **Apply** below 600 px of list width, target in tooltip and automation name. Harness asserts readability at every width.
- AUD-10: scanner progress batched every 100 ms instead of one dispatcher callback per address; worker threads unchanged (ADR-088).
- AUD-11 / AUD-19: NuGet lock files with locked restore in CI, actions pinned to SHAs, test stack updated within majors; `release.yml` takes the version from the project. Workflows NOT RUN (no push).
- AUD-13: test repository root from MSBuild; `--navigation` hover wait retries (8/10 → 10/10).
- AUD-15: Turkish text and the `"tr"` preference special case removed from code; `HistoryRepository.Clear` reports a failed delete instead of claiming success.
- AUD-12: this file reduced from 565 KB to a snapshot plus recent sections; old sections archived verbatim, 7 anchor links repointed.
- NOT RUN: AUD-06, AUD-08, AUD-14, AUD-17 (reasons in [TASKS.md](TASKS.md)); AUD-09 awaits an owner decision.
- Risks: `NumberBoxLayoutFix` depends on WPF-UI's template part name (`PART_CompactIncrementDecrementFlyout`), so a later WPF-UI update must be checked by `--tool-pages`; a release run stops until notes exist for 1.1.8–1.1.17; Newtonsoft.Json is missing from the third-party notices (LEGAL-NOTICE-01).
- Next action: owner review; push approval for the CI checks.

## Projects sidebar — UI-PROJECT-SIDEBAR-01 / ADR-087, 2026-12-07

- Fork https://github.com/Elguajo/AV-Network-Toolkit, branch `main`, base `723f3f9`, product commit `cdcb0c2`; not pushed, no version bump, not installed. Phase 07 AWAITING_REVIEW. Owner approved the mockup ("Да ок нравится"); ADR-087 records the decision.
- The left pane is now **Projects**: the open projects (the former tab strip as a vertical list, with every tab behavior kept: session restore, unsaved dot, × on hover or focus, F2 rename, drag and Ctrl+Shift+PageUp/Down reorder, item menu, Ctrl+Tab/Ctrl+W, limit 10, file drop) and a **Recent** group (the existing 5 recent paths minus open ones, missing files marked "File not found"). Header: Projects, hide, New project; footer: Open…. Rail button Projects replaces Adapters.
- The project tab row is gone; the page starts with a project header (name, unsaved state, path, Save, "…"). The adapter list moved into a **Network adapter** picker in the page header (same list, Refresh, Show all adapters), visible with no adapter selected. One adapter choice for the whole app, as before.
- Files: `app/MainWindow.xaml`, `MainWindow.ProjectTabs.cs`, `MainWindow.Navigation.cs`, `MainWindow.ToolPages.cs`, `MainWindow.xaml.cs`, new `MainWindow.AdapterPicker.cs`, `Views/AdapterListPanel.*`, new `ViewModels/RecentProjectItem.cs`, new `Converters/ProjectSidebarSummaryConverter.cs`, `App.xaml`, `Strings/En.xaml`; harness modes in `scripts/ProjectUiSmoke/`; docs `DESIGN.md`, `README.md`, `docs/USER_GUIDE.md`, `CHANGELOG.md`. No change to project JSON, apply, UAC, history, recovery, Ctrl+1–5 or tray.
- Tests (`TestResults/project-sidebar/run.log`, serial): `dotnet build app/NetworkProfileManager.csproj -c Release` and `dotnet build scripts/ProjectUiSmoke/ProjectUiSmoke.csproj -c Release` 0 warnings, 0 errors. `dotnet test test/NetworkProfileManager.Tests.csproj -c Release` PASS 1254, 0 failed or skipped (10 new `ProjectSidebarTests`). ProjectUiSmoke Release: all 25 modes PASS with 0 binding errors (`--project-tabs` and `--adapter-visibility` rewritten for the sidebar and picker; `--navigation`, `--navigation-followup`, `--workspace`, `--smooth-scroll`, `--ux-after`, `--tool-pages`, `--audit-fixes-ui`, `--phase07`, default and 14 more).
- First full run failed 4 modes, all fixed before the commit: `--navigation` and `--navigation-followup` (the sidebar's outer margin made it 16 px narrower than its column; now a padded Border), `--ux-after` (looked for the adapter list in the window; it now lives in the picker flyout), `--project-tabs` (stale fixture file from an earlier run in the reused output folder; the runner now clears each mode's folder).
- Deviations from the mockup: no search box and recent list stays at 5 (ADR-087 deferred); the footer New project button was dropped (clipped at the 200 px minimum width; New project stays in the header, Ctrl+N and double-click on empty list space); file drop now targets the sidebar only.
- NOT RUN: a real UAC apply, screen reader pass, and the owner's check on an installed build. Risk: the picker flyout is a Popup, so UI automation tools see its list only while it is open.
- Next action: owner reviews the sidebar in the app; an install needs a version bump first.

## Projects sidebar proposal — UI-PROJECT-SIDEBAR-01, 2026-12-07

- Fork https://github.com/Elguajo/AV-Network-Toolkit, branch `main`, base `b137a10`. Phase 07 AWAITING_REVIEW. No product code changed.
- Owner, with a screenshot of the mostly empty Network Adapters pane, proposed moving the left pane to Projects and asked for advice. Recommendation: Projects replaces the project tab row, not added beside it; the adapter becomes a picker in the page header. [Mockup](docs/design/project-sidebar/mockup.html) with five states: default, adapter picker, project menu, new project, sidebar hidden. Rendered headless with Microsoft Edge at 1760×960; all five states inspected.
- Open decisions for the owner: one adapter choice for the app (proposed) or per project; keep the 10-project limit; recent list length.
- Tests: NOT RUN (documentation only). Superseded by the implementation section above.

## Audit milestone M1 — AUD-05 / AUD-03 / AUD-01 / AUD-02, ADR-086, 2026-12-07

- Fork https://github.com/Elguajo/AV-Network-Toolkit, branch `main`, commits `1e4163b` (AUD-05 test) and `fa71b32` (AUD-01, AUD-02, ADR-086), committed with owner approval; not pushed, no version bump, not installed. Phase 07 AWAITING_REVIEW. Source: application audit `docs/audit/` (baseline `16f939c`, committed with this status), owner "Ок начнем с М1".
- Done locally: AUD-03 (in `88bb94c`, see below), AUD-01, AUD-02, and the test half of AUD-05. Open: AUD-05 CI runs and push trigger (needs a push, owner approval), AUD-02b (netsh detail through the elevated wire, separate review).
- AUD-05: `test/ElevatedApplySessionTests.cs` only. CI run 47504986666 failed because the fake `EndIdle()` disposed the worker's pipe mid-flush; the test now waits for the worker's next read. 40/40 class runs under full CPU load, then 160/160 runs of the test. After the owner-approved push (no push-triggered run; fork, UNVERIFIED cause) the dispatched run 47860146085 failed in `WorkerEndsWhenTheApplicationExitsOrClosesTheSession` (fake `Dispose()` closed the worker's end mid-flush); fixed in the test as well, 60/60 class runs under full load.
- AUD-03: the collapsed apply overlay's indeterminate `ProgressRing` animated forever; `IsIndeterminate` now binds to `IsLoading`. The concurrent UI-PROFILE-PAGE-03 session staged all of `app/MainWindow.xaml` and committed this line inside `88bb94c`; history was not rewritten. Demo A/B: 1.7/7.3/7.0% → 0.00/0.00/0.00% of one core; 60 s visible 0.00%, 30 s minimized 0.00%; overlay forced on: 60 frames/s on the ring's `Arc`.
- AUD-01: `app/Helpers/SingleInstance.cs`, `app/App.xaml.cs`. Second launch exits 0 in 460 ms and shows the hidden first window; `--minimized` exits without showing it.
- AUD-02: `app/Helpers/DiagnosticLog.cs`, fault handlers in `app/App.xaml.cs`, two log lines in `app/ViewModels/MainViewModel.cs`, `ProjectJson.SecretKeys` internal, one string in `app/Strings/En.xaml`. Crash injection on a scratch demo copy: both faults logged and redacted, app alive, notice shown.
- Tests: `dotnet build AVNetworkToolkit.sln -c Release` 0 warnings, 0 errors; `dotnet test AVNetworkToolkit.sln -c Release --no-build` PASS 1244, 0 failed or skipped (new: 5 `SingleInstanceTests`, 6 `DiagnosticLogTests`). ProjectUiSmoke Release (built out-of-tree): default, `--project-tabs`, `--workspace`, `--profile-page`, `--apply-confirmation`, `--confirmation-dialogs`, `--tool-pages` PASS in one serial batch; `--project-discard` failed in the batch on initial Cancel focus (known focus-timing flakiness, see UI-PROFILE-PAGE-02) and passed 2/2 alone. NOT RUN: the other harness modes, a real UAC apply, and the owner's check on an installed build.
- Live-network tests: NOT RUN (not needed; no network code changed). Measurements used the Debug `--demo` build and its throwaway data folder only.
- Risks: a UI fault is now marked handled, so the app continues after an unknown error (bounded at 20 per 10 s); foreground activation of the existing window is unconfirmed (owner check); two Windows sessions of one user can still run two copies. AUD-13 (tests that need the in-tree `.sln`) still applies.
- Next action: owner reviews M1; then a push for AUD-05's CI runs (owner approval), or M2.

## Session handoff — 2026-12-07, audit M2–M4

- Date and environment: 2026-12-07; Windows 11 Pro 10.0.26300; .NET SDK in `D:\DEV\TOOLS\dotnet`; PowerShell 5.1.
- Fork URL / branch / HEAD SHA: https://github.com/Elguajo/AV-Network-Toolkit / `main` / last product commit `b3c2b11`, then the docs commit containing this handoff.
- Current phase and task IDs: Phase 07 AWAITING_REVIEW; AUD-04, AUD-06–AUD-19 (ADR-088).
- What was actually completed: see the M2–M4 section above and [TASKS.md](TASKS.md); commits `024a91d`, `8628ac1`, `b517667`, `b931a60`, `161efdb`, `b3c2b11`.
- Files changed: 38 files in `52d88cb..b3c2b11` (app, tests and lock files, harness, `.github` workflows and PR template, `DESIGN.md`, `CHANGELOG.md`), then the docs commit (`DECISION_LOG.md`, `THIRD_PARTY_NOTICES.md`, `CHANGELOG.md`, `TASKS.md`, this file, the archive).
- Test commands and results: see the snapshot above. PASS: build, unit (both ways), harness 25/25, validator (schema stubbed). NOT RUN: CI workflows, live network, UAC apply, installed build, accessibility tools.
- Live-network tests: NOT RUN / not authorized.
- Known bugs, risk and workarounds: see the M2–M4 risks; LEGAL-NOTICE-01.
- Decisions requiring user approval: push; Phase 07 acceptance or closure; AUD-14 download; AUD-09 signing; Dependabot; cleanup of stale local build folders.
- Remaining tasks in active phase: Phase 07 owner acceptance.
- Next smallest safe action: owner reviews; on approval push and dispatch `build`.
- Can next session proceed without clarification? Local read-only work and AUD-08 survey yes; push, downloads, installs and live tests no.
