# Improvement roadmap — 2026-12-07

Proposal only. Nothing here is authorized until the owner approves it. Each item becomes a task in `TASKS.md` with an ADR where AGENTS.md requires one. Work stays on `main` (ADR-017), one scoped commit per step. Phase 07 `AWAITING_REVIEW` and the live-test, publication and Phase 08 gates are unchanged.

**Priorities.** P0 = active data loss or security exposure for current users with no workaround (none found). P1 = fix before relying on the next build. P2 = schedule next. P3 = housekeeping or optional.
**Complexity.** S ≤ ½ day, M ≤ 2 days, L > 2 days (agent + owner review).
**BAWA skills** name the methods borrowed (see [BAWA-COMPATIBILITY.md](BAWA-COMPATIBILITY.md)). The locally installed skill that would carry the work is given in brackets.

---

## Milestone M1 — Stabilize and make failures visible (P1)

Goal: the next owner build can be trusted to (a) have a green CI on its exact commit, (b) never lose drafts to a second instance, (c) leave a record when it fails, and (d) not burn CPU while idle. Small diffs, no UI redesign, no format change except the new diagnostic log (ADR).

Order: **AUD-05 → AUD-03 (investigation can run in parallel) → AUD-01 → AUD-02.** AUD-05 comes first because it is the gate for everything else.

### AUD-05 — Restore CI as a working gate · P1 · S–M

- **Evidence:** last green `build` 2026-11-04 (`bd311e3`); last run 47504986666 (2026-12-05) failed on `ElevatedApplySessionTests.WorkerThatEndedWhileIdleIsReplacedWithoutAnUnknownResult` (runner only); 94 commits since green; STATUS.md says push events do not start runs.
- **Affected:** `test/ElevatedApplySessionTests.cs`, `app/Services/ElevatedApplySession.cs` (only if a real race is found), `.github/workflows/build.yml`, repository Actions settings.
- **Impact:** ten local owner builds (1.1.8–1.1.17) shipped without an independent build/test signal.
- **Solution:** reproduce the failure under load (`dotnet test --filter … ` in a loop with CPU stress). Make the test deterministic by injecting time and timeouts instead of real waits. Check with the owner why `on: push` does not fire (Actions disabled for pushes, branch protection, or settings; UNVERIFIED). Push the 16 local commits only with owner approval.
- **Alternatives:** quarantine the test with `[Trait]` and a tracking issue (weaker: it guards the ADR-077 session-worker invariant).
- **Regression risk:** low if only the test changes. If the race is real, the fix touches the elevated-session lifecycle and needs the ELEV-SESSION-01 checks.
- **Acceptance:** 3 consecutive green `build` runs on `main`; the test passes 200/200 locally under parallel load; a push to `main` starts a run, or the owner records that manual dispatch is intended.
- **BAWA:** `build-and-verify` (done rule), `test-windows-app` (fail-first). [`debugging`, `concurrency-review`, `testing`]
- **Verify:** `gh run list`, loop log attached to the task.

### AUD-03 — Idle CPU while the window is visible · P1 · S (attribute) + S–M (fix)

- **Evidence:** 8.4–10.9 % of one core visible-idle (installed 1.1.17 and fresh demo); 0.2 % minimized ([PERFORMANCE-BASELINE.md §3](PERFORMANCE-BASELINE.md#3-idle-cpu--aud-03-p1)).
- **Affected (candidates, UNVERIFIED):** `app/MainWindow.xaml:674` (indeterminate `ProgressRing` in the collapsed `IsLoading` overlay), `app/Helpers/MotionCue.cs`, `app/Helpers/SmoothWheelScrolling.cs`, WPF-UI templates.
- **Impact:** battery and fan cost for field engineers on laptops; the app is meant to stay open in the tray for hours.
- **Solution:** trace first (`dotnet-trace` CPU sampling or WPR GPU/DesktopComposition) on the Debug demo build, then the smallest change, for example `IsIndeterminate="{Binding IsLoading}"` or stopping a storyboard on hide. No visual change.
- **Alternatives:** if WPF-UI's control template is the cause, AUD-04 (4.3.0) may already fix it. Measure after AUD-04 before writing a workaround.
- **Regression risk:** low. The apply overlay must still animate while an apply is running (harness `--apply-confirmation`, `--visual-motion-fix`).
- **Acceptance:** Release build, window visible, 30 s after start, no input: CPU ≤ 1 % of one core averaged over 60 s; minimized ≤ 0.5 %; apply overlay still animates; before/after numbers in the commit message.
- **BAWA:** `performance` (measure → find line → fix → re-measure). [`performance-review`]
- **Verify:** the PowerShell sampling procedure in PERFORMANCE-BASELINE.md §7, plus the trace file summary (trace deleted after reading).

### AUD-01 — Single instance per user · P1 · M

- **Evidence:** no single-instance guard (`App.OnStartup`; the only mutex is held during storage open, `UserStorage.cs:138`). `ProjectSessionStore.Write` deletes unreferenced drafts (`ProjectSessionStore.cs:99-100`). Isolated reproduction: the other store's draft is deleted.
- **Affected:** `app/App.xaml.cs` (startup switch handling), `app/Services/ProjectSessionStore.cs` (optional hardening), new small helper (e.g. `Helpers/SingleInstance.cs`), tests.
- **Impact:** loss of never-saved project drafts, which may be the only copy; duplicate tray icons, balloons, elevated workers and UAC prompts.
- **Solution:** a per-user named mutex (`Local\AVNetworkToolkit_App_<sid-hash>`) acquired after the worker-mode switches, so `--project-apply`, update handoff and `--package-self-test` stay unaffected. A second normal launch signals the first instance to show and activate its main window, over a user-only named pipe or a registered window message, then exits 0. Demo mode keeps its own mutex name so screenshot runs do not collide with the owner's app. Optional hardening: `Write` deletes only drafts this process created or previously indexed.
- **Alternatives:** per-instance session subfolders (more moving parts; restores become ambiguous); a file lock on the session index (prevents loss but leaves the duplicate tray and worker issues).
- **Regression risk:** medium. Startup ordering, autostart with `--minimized`, the update handoff that starts a new process while the old one exits (it must not be blocked by the mutex: release the mutex before handoff and test it), and portable side-by-side versions (decide whether two different install folders may run at once; recommend no).
- **Acceptance:** unit tests for the guard (fake mutex/channel); a second launch focuses the first window and exits within 2 s; `--project-apply` and update-handoff modes start while the main app runs; tray shows one icon; harness default and `--project-tabs` PASS; a two-process test in a temp data root shows that a draft created in instance A survives any action in instance B.
- **BAWA:** `os-integrations` (one host owns tray and single instance). [`reliability-review`, `testing`]
- **Verify:** unit tests, a manual two-launch check on the demo build, and an owner check on the installed build.

### AUD-02 — Global exception handling and a redacted diagnostic log · P1 · M (needs ADR)

- **Evidence:** 0 handlers for `DispatcherUnhandledException` / `AppDomain.UnhandledException` / `TaskScheduler.UnobservedTaskException`; 0 logging calls; 26 async-void entry points; `RunNetshAsync` drops exit code and stderr (`ProjectApplyElevation.cs:200-217`).
- **Affected:** `app/App.xaml.cs`, new `Helpers/DiagnosticLog.cs`, `app/Services/ProjectApplyElevation.cs` (return a bounded, sanitized failure detail in `ApplyExecutionResult`, without changing existing stage values), Settings or tray "Copy diagnostics" (optional, existing styles), tests.
- **Impact:** crashes are silent; field failures cannot be diagnosed or reproduced.
- **Solution:**
  1. Handlers that write a redacted record, then show a Fluent notice (UI thread) or record and exit (non-UI fatal). Unobserved task exceptions are logged and marked observed.
  2. A local rolling text log in the existing data root (`logs/`, for example 5 × 256 KB). It records event names, stage, adapter GUID, exit codes and sanitized netsh text, and never passwords, full URLs with query, or project payloads (reuse the `ProjectJson` secret-key list).
  3. The elevated worker returns netsh exit code and first 512 chars of stderr in the result, size-limited by the existing 256 KiB wire cap.
- **Alternatives:** Windows Event Log (needs a registered source, i.e. admin at install); `Microsoft.Extensions.Logging` (new dependency, unnecessary for this size).
- **Regression risk:** low–medium. The wire contract change must stay backward-compatible within one app session (both ends are the same EXE). A logging failure must never block the UI or an apply.
- **Acceptance:** an exception injected from a test command is recorded and the app stays alive with a notice; a background-task exception is logged; the log never contains a password or secret from fixtures (automated test with a password and token fixture); log size stays bounded; netsh failure detail shows in the apply result UI; all existing tests and harness modes PASS.
- **BAWA:** `csharp-winui` (catch and log exceptions in background tasks). [`observability-review`, `privacy-review`, `security-review`]
- **Verify:** unit tests, fixture-based redaction test, manual crash-injection on the demo build.

**M1 exit criteria:** all four items accepted by the owner; CI green on the final commit; version bump and install only on owner request (owner rule); STATUS/TASKS updated with evidence.

---

## Milestone M2 — Dependencies and regression gates (P1–P2)

### AUD-04 — WPF-UI 4.2.0 → 4.3.0 · P1 · S–M

- **Evidence:** `dotnet list package --deprecated` → WPF-UI 4.2.0 `CriticalBugs`; 4.3.0 is MIT (NuGet, 2026-05-04).
- **Affected:** `app/NetworkProfileManager.csproj`, `DESIGN.md` (version mention), `docs/legal/THIRD_PARTY_NOTICES.md`.
- **Solution:** bump one package, read the 4.3.0 release notes, then run the full harness (all modes, Light/Dark normal/minimum) and diff the captures against the AUD baseline.
- **Regression risk:** medium (UI library). Watch title bar, Mica, ContentDialog, ProgressRing, folder tabs (ADR-082), theme switching (ADR-067).
- **Acceptance:** 0 build warnings; 1,202+ unit PASS; all harness modes PASS with 0 binding errors; no unexplained visual differences in captures; deprecated list empty.
- **BAWA:** `build-and-verify`. [`release-check`, `visual-qa`]

### AUD-06 — UI harness in CI · P1 · M

- **Evidence:** Views/shell 0 % unit coverage; harness not in CI ([TEST-COVERAGE.md §3](TEST-COVERAGE.md#3-findings)).
- **Solution:** first, a throwaway workflow run to prove the harness works on a hosted Windows runner (UNVERIFIED). Then a job running the stable subset (`--workspace`, `--tool-pages`, `--project-tabs`, `--confirmation-dialogs`, default) with one retry, uploading captures and failing on binding errors.
- **Alternative:** a self-hosted runner on the owner's machine (security implications for a public repository; not recommended).
- **Acceptance:** CI job green 3× in a row; a deliberately broken binding fails the job.
- **BAWA:** `test-windows-app`, `build-and-verify`. [`verification-harness`, `testing`]

### AUD-07 — Profile rows at minimum width · P2 · S

- **Evidence:** [workspace-project-Light-760.png](baseline-screenshots/workspace-project-Light-760.png).
- **Affected:** `app/Views/ProjectProfilesPanel.xaml` (row template), possibly `app/Converters/ToolbarNarrowConverter.cs` (an existing narrow-width converter).
- **Solution and acceptance:** see [UI-UX-REVIEW.md §3](UI-UX-REVIEW.md#3-findings). No change at ≥ 1,000 px; captures before and after.
- **BAWA:** `ux-design` (too-much state). [`responsive-design`, `visual-qa`]

### AUD-11 — Supply-chain hygiene · P2 · S

- **Solution:** NuGet lock files plus `--locked-mode` in CI; pin Actions to commit SHAs (with Dependabot for updates, owner approval); pin `runs-on` images; record a decision to stay on JsonSchema.Net MIT ≤ 8.x (9.x has custom binary terms); update the test stack (xunit 2.9.x, Test.Sdk, coverlet) in a separate commit.
- **Regression risk:** low; restore failures are loud.
- **Acceptance:** CI restores in locked mode; a workflow lint shows no tag-pinned third-party actions; tests unchanged.
- **BAWA:** `distribute`. [`security-review`, `release-check`]

### AUD-13 — Test infrastructure robustness · P2 · S

- **Solution:** replace the `.sln` walk with an MSBuild-provided repo root (`AssemblyMetadata`) or test content items; quarantine-free fix of `--navigation` timing (wait on a condition, not a delay); owner-approved cleanup of stale `app/bin/*`, `test/bin/*` and `test/TestResults/*.trx` (local only, ignored by git).
- **Acceptance:** 1,202/1,202 PASS with and without `--artifacts-path`; `--navigation` PASS 10/10 serial runs.
- **BAWA:** `test-windows-app`. [`testing`]

---

## Milestone M3 — Structure, scanner, accessibility, distribution (P2)

### AUD-08 — Shell logic out of code-behind, incrementally · P2 · L (in many S steps)

- **Evidence:** 1,221 lines in 6 `MainWindow` partials, 25 Click handlers against 9 commands; four view models over 400 lines ([ARCHITECTURE-REVIEW.md §3](ARCHITECTURE-REVIEW.md#3-size-and-churn-hot-spots-bawa-improve-architecture-thresholds)).
- **Solution:** survey → candidate cards → one move per commit. First candidates: (1) tab close, undo and session-debounce rules → `ProjectTabsViewModel` (unit-testable); (2) tool-page selection state → a small `ToolNavigationState`; (3) an `AsyncRelayCommand` with re-entrancy guard and exception routing to AUD-02's handler, adopted command by command. No visual or behavior change, and "leave as is" is an acceptable outcome per card.
- **Regression risk:** medium per step; mitigated by AUD-06 CI harness.
- **Acceptance per step:** behavior unchanged (harness captures identical, all tests PASS), code-behind lines reduced, the moved logic gets unit tests.
- **BAWA:** `improve-architecture`. [`refactor`, `change-impact-analysis`, `code-review`]

### AUD-10 — Scanner concurrency model · P2 · M

- **Solution:** measure first with fake probes (wall time, peak threads, UI-thread blocking for /24 and /16). If confirmed, replace dedicated threads with async ping + `SemaphoreSlim`, async DNS with timeout, and batched progress (for example every 100 ms). Capabilities, defaults and Windows routing stay as they are (ADR-070).
- **Acceptance:** same results on fixtures; /16 fake scan never blocks the UI thread > 50 ms; peak threads ≤ 32; coverage of `IpScannerService` ≥ 70 %.
- **BAWA:** `performance`. [`performance-review`, `concurrency-review`]

### AUD-14 — Accessibility verification pass · P2 · M

- **Solution:** Accessibility Insights FastPass + Narrator keyboard-only walk through five core tasks; fix only failures; add `AutomationProperties` where FastPass flags them.
- **Acceptance:** FastPass 0 failures on the main window, project window, scanner and device editor; Narrator script recorded in docs/testing.
- **BAWA:** `ux-design` (accessibility step). [`accessibility-review`]

### AUD-09 — Code signing decision · P2 · M (owner decision + cost)

- **Solution:** owner picks a signing option (for example Azure Trusted Signing or an OV certificate) and key custody; sign EXE, installer and ZIP contents in `build_packages.ps1` with a timestamp; `signtool verify /pa` in CI; add a portable-ZIP note to extract into a protected folder. Coordinate with UPD-04.
- **Acceptance:** `Get-AuthenticodeSignature` → `Valid` on installed EXE and setup; UAC shows the verified publisher.
- **BAWA:** `distribute`. [`release-check`, `security-review`]

### AUD-17 — Memory trend · P3 · S

- **Solution:** after AUD-03, sample WS/private at start, 1 h and 8 h, tray-hidden. Open an issue only on sustained growth.

---

## Milestone M4 — Governance and housekeeping (P2–P3, documentation-heavy)

### AUD-12 — Make the tracking files cheap to read again · P2 · S (owner decision)

- **Evidence:** `STATUS.md` 548 KB (prepend log; AGENTS.md requires reading it at every session start), `DECISION_LOG.md` 125 KB, `TASKS.md` 79 KB with 73 open checkboxes. Phase 01–07 task boxes remain unchecked although Phases 02–06 shipped in public releases. Phase 07 has been `AWAITING_REVIEW` since 2026-11-01 while 40+ ADRs landed outside the phase model.
- **Solution:** keep `STATUS.md` as the current snapshot (the AGENTS.md "Context retention" fields plus the last 3 handoffs) and move older handoffs verbatim to `docs/status-archive/STATUS-2026-*.md` (no deletion). Record an ADR on how phase checkboxes relate to shipped bounded work. Ask the owner to accept or close Phase 07.
- **Regression risk:** none to the product; risk of losing context is mitigated by verbatim archiving with links.
- **Acceptance:** `STATUS.md` ≤ 30 KB with all required fields; every archived section is reachable by link; `scripts/validate_plan.py` PASS.
- **BAWA:** none (project governance). [`project-state-change-adoption`, `roadmap-status`]

### AUD-15 — Code cleanup · P3 · S

Remove the 23 Turkish fallback strings (keys are enforced by `StringResourceTests`), the orphan comment and the unused `PrefixToMask` in `NetworkService.cs`. Fix the `HistoryRepository.Clear` silent failure so the "History cleared" notice is shown only on success. Fix the DESIGN.md stale reference to `AddProfileDialog.xaml`.

### AUD-16 — 4-px grid · P3 · informational, **no change recommended**

DESIGN.md prescribes the off-grid paddings; see BAWA-COMPATIBILITY.md §5.

### AUD-18 — Plaintext passwords · P3 · informational

The owner's accepted risk stands. Optional DPAPI for session drafts only if the owner revisits ADR-079/080.

### AUD-19 — Release workflow hard-codes 1.1.7 · P3 · S

`release.yml:33,52,56` hard-code version, title and notes file. Derive them from the csproj `<Version>` and `docs/releases/v<Version>.md`, keeping the manual-dispatch authorization gate and the existing tag-protection checks.

---

## Sequencing summary

| Milestone | Items | Prerequisite | Size |
|---|---|---|---|
| **M1** Stabilize and make failures visible | AUD-05, AUD-03, AUD-01, AUD-02 | Owner approval; ADR for diagnostic log | about 4–6 agent days + owner checks |
| **M2** Dependencies and gates | AUD-04, AUD-06, AUD-07, AUD-11, AUD-13 | M1 CI green | about 4–5 days |
| **M3** Structure, scanner, a11y, signing | AUD-08, AUD-10, AUD-14, AUD-09, AUD-17 | AUD-06 in CI (safety net for AUD-08) | ongoing, step-wise |
| **M4** Governance and housekeeping | AUD-12, AUD-15, AUD-16, AUD-18, AUD-19 | Owner decisions on AUD-12 | about 1–2 days; can run in parallel with any milestone (doc-only parts) |

Already-tracked items that fit into these milestones without duplication: APPLY-LATENCY-01 and PERF-02…07 (after AUD-03 instrumentation, M3); UI-DPI-01 (with AUD-14); UPD-04 (with AUD-09); UX-REVIEW-02 (independent); APPLY-MIXED-01 (independent, network policy).
