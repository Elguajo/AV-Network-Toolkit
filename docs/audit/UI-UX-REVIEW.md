# UI, UX and accessibility review — 2026-12-07

Scope: audit areas 5 (UI consistency and design system), 6 (UX and navigation) and 7 (accessibility). [DESIGN.md](../../DESIGN.md) is the source of truth. This review checks conformance and usability. It does **not** propose a redesign (AGENTS.md).

Evidence: static XAML review, and 4 isolated `ProjectUiSmoke` modes (`--workspace`, `--tool-pages`, `--navigation`, default), about 130 captures in Light/Dark at normal and minimum sizes, fixture data only. Ten representative captures are in [baseline-screenshots/](baseline-screenshots/). No live app with real data was driven.

## 1. Baseline screens

| Screen / state | Capture |
|---|---|
| Main workspace, project tab, profiles (Dark, 1200 px) | [workspace-project-Dark-1200.png](baseline-screenshots/workspace-project-Dark-1200.png) |
| Same at minimum width (Light, 760 px) | [workspace-project-Light-760.png](baseline-screenshots/workspace-project-Light-760.png) |
| Device interfaces at minimum width (Dark) | [workspace-devices-Dark-760.png](baseline-screenshots/workspace-devices-Dark-760.png) |
| In-page profile editor with validation error (Light) | [workspace-editor-error-Light-1200.png](baseline-screenshots/workspace-editor-error-Light-1200.png) |
| No adapter selected (Dark) | [workspace-no-adapter-Dark-1200.png](baseline-screenshots/workspace-no-adapter-Dark-1200.png) |
| IP Scanner tool page, minimum (Light) | [tool-scanner-Light-minimum.png](baseline-screenshots/tool-scanner-Light-minimum.png) |
| mDNS Discovery tool page (Dark) | [tool-mdns-Dark-normal.png](baseline-screenshots/tool-mdns-Dark-normal.png) |
| Network tests tool page (Dark) | [tool-tests-Dark-normal.png](baseline-screenshots/tool-tests-Dark-normal.png) |
| Link-Local tool page (Light) | [tool-link-local-Light-normal.png](baseline-screenshots/tool-link-local-Light-normal.png) |
| Project apply window, error state (Light, 760 px) | [apply-error-Light-760.png](baseline-screenshots/apply-error-Light-760.png) |

Harness results: `--workspace` PASS, `--tool-pages` PASS, default PASS, `--navigation` FAIL on first run ("Diagnostic fixture timed out"), PASS on rerun. The 200 % layout simulations were reported `NOT RUN` by the harness because the host capped the window at 1434×902.

## 2. Design-system conformance

| Check | Result |
|---|---|
| Hard-coded hex colors in views/main window | **0** (all colors through WPF-UI semantic brushes) |
| Font sizes in XAML | 12 (1), 13 (1), 14 (17), 15 (2), 16 (7), 20 (12), 24 (3), 26 (1); nothing below 12 |
| Margin/Padding values on the 4-px grid (0, 1, 2 or multiples of 4) | 1,184 of 1,240 (95.5 %); off-grid: 6 (×30), 10 (×18), others ×8 |
| Hard-coded visible strings in XAML | 1 (`Content="CSV"` in `IpScannerView.xaml:201`, a format name) |
| Icon library | WPF-UI `SymbolIcon` only, as required |
| Window chrome | `FluentWindow` + Mica throughout |

The off-grid 6 and 10 values are **prescribed by DESIGN.md** ("Text toolbar padding follows the existing `10,6` pattern; compact icon tools follow existing `4`/`6` padding"). BAWA's `layout-grid` rule conflicts with a documented project requirement here, so this audit **does not** recommend changing them (AUD-16, informational).

Documentation drift: DESIGN.md "Source of truth" still lists `app/Views/AddProfileDialog.xaml`, which no longer exists. DESIGN.md also names WPF-UI 4.2.0, which must change with AUD-04.

## 3. Findings

### AUD-07 — Profile rows collapse at minimum window width (P2, verified)

At the 760-px minimum width with the adapter sidebar open, the right-hand page leaves about 420 px per profile row. The fixed-width **Apply to {adapter}** button (about 195 px), the Ctrl+N hint and the "…" menu keep their size, so the name and summary column shrinks to about 60 px:

- profile names truncate to "DSP /…", "Office…", "Wox…";
- the one-line summary ("Computer IP: … · Gateway: … · DNS: …") wraps onto 6–8 lines, breaking inside IP addresses ("203.0.113.1 / 00/24");
- each row grows to about 190 px, so only about 1.5 profiles are visible.

Evidence: [workspace-project-Light-760.png](baseline-screenshots/workspace-project-Light-760.png). The adapter title "Network Ad…" also truncates in the sidebar header.

This is not a redesign issue: DESIGN.md requires "Keep long names trimmed with a tooltip and prevent horizontal overflow" and "essential footer actions reachable at minimum size". The harness passes because it asserts that actions are not clipped, not that content stays readable.

Smallest fixes, in order of preference:

1. Below a width threshold, let the Apply button size to content ("Apply") with the full target in its tooltip and accessible name.
2. Hide the Ctrl+N hint below the threshold (it is in the tooltip).
3. Wrap the summary at "·" separators only, with no breaks inside an address.

Alternative: auto-collapse the adapter sidebar below 900 px; it is already collapsible (ADR-083). Acceptance: at 760 px every row shows a full name of at least 16 characters, a summary of at most 2 lines and no intra-address breaks, in Light and Dark, checked by an extended `--workspace` harness assertion.

### AUD-14 — Accessibility verification gap (P2)

Static evidence is good: `AutomationProperties.Name` appears on most interactive controls in the main window (34 controls / 40 annotations), diagnostics (17/16) and editors (12/11, 10/9). Live regions announce apply progress (`MainWindow.xaml:675`). Text plus a checkmark carry selection, not color alone. Focus visuals are reused.

Gaps:

- **Never run with assistive technology.** STATUS.md records Narrator as NOT RUN repeatedly, and no Accessibility Insights FastPass exists in the repo.
- Lower explicit naming in `IpScannerView.xaml` (20 controls / 8 annotations), `DeviceDirectoryView.xaml` (14/5), `MdnsDiscoveryView.xaml` (13/7), `ApplicationUpdateWindow.xaml` (9/3), `ProfilePanel.xaml` (6/2). Controls with text content get a name automatically, so this is a *triage list*, not a defect count.
- Data grids (scanner results) need a check for row/column header announcements.
- The 200 % text-scale behavior is unverified. BAWA `ux-design` lists it, and UI-DPI-01 covers it in part.

Recommendation: one Accessibility Insights for Windows FastPass plus a Narrator keyboard-only walkthrough of five core tasks (select adapter → apply profile; add a profile; open a device interface; run a scan; restore from history). Fix only what fails.

## 4. UX and navigation observations

| Area | Observation | Action |
|---|---|---|
| Navigation model | Left rail (Adapters, Link-Local, IP Scanner, mDNS, Network tests, Settings) + project tabs + folder-style section tabs. Three tab/navigation levels on one screen | Keep. It is owner-approved (ADR-079/082/083). UX-REVIEW-02 already covers a broader comparison |
| Destructive actions | Fluent confirmations with Cancel as default (UI-DIALOGS-01) | Good |
| Undo | Ctrl+Shift+T reopens closed tabs (ADR-080) | Good. BAWA `windows-design` prefers undo over confirm, and the product follows that where it is safe |
| Status feedback | Footer status line repeats the last action ("Device kept in the project…") on unrelated pages | Minor; candidate for UX-REVIEW-02, not a new item |
| Network tests | The replies summary appears both above the results and in the pinned footer | Intentional per ADR-072 ("pin test status"); no action |
| Empty and loading states | No-adapter state, scanner "Ready", apply overlay with live text exist | Good |
| Idle CPU | The visible window keeps rendering while idle | AUD-03 (performance) |

## 5. Not verified

Real-mouse hover/drag, Explorer drop, 125–200 % DPI and mixed monitors (UI-DPI-01), Narrator, high-contrast themes on a live session, keyboard-only end-to-end on the installed build. All are NOT RUN in this audit.
