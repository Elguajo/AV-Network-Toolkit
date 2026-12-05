# Codex prompt — Browser-style project tabs (UI-PROJECT-TABS-01)

> Draft prepared for the owner. Not yet authorized for implementation; Stage A (spec + mockup) only until the owner approves.

## Role and authorization

You are working on AV Network Toolkit in this fork, branch `main` (ADR-017). Follow `AGENTS.md` session bootstrap in full before any edit: read `PROJECT_CONTEXT.md`, `ROADMAP.md`, `STATUS.md`, `TASKS.md`, `decisions/DECISION_LOG.md` (especially ADR-030, ADR-067, ADR-071, ADR-072, ADR-078), `DESIGN.md`, `docs/spec/MAIN_WORKSPACE_CONTRACT.md`, `docs/spec/PROJECT_JSON_SPEC.md`, `docs/testing/NETSETMAN_COMPARISON_RU.md`. Inspect `git status` first: the working tree may contain uncommitted owner/agent work (for example UI-PROFILES-01); do not overwrite, revert or bundle it into your commits.

The owner authorizes **two stages with a review gate between them**:

- **Stage A — specification and mockup.** No product code. Produce the behavior contract, a visual mockup and an ADR draft, then stop and wait for the owner's decision.
- **Stage B — implementation.** Starts only after the owner explicitly approves Stage A (with any corrections).

## Problem

The main window can hold exactly one project at a time (`MainWindow.Project` is a single `ProjectViewModel`). The project bar shows `<project name> · <file name>` with New / Open / Save / "…" buttons. An AV integrator often works with several sites at once (e.g. comparing an old and a new site, copying addresses between them) and has to close one project to look at another.

## Goal

Turn the project bar into a **document tab strip, like a web browser**: each tab is one open project (a saved `.avnet.json` file or an unsaved new project); a "+" button at the end of the strip opens a new tab. Switching tabs switches which project's profiles and device interfaces are shown.

Reference: NetSetMan shows browser-like tabs (`#1 Ethernet`, `#2 Wi-Fi`, `+`). **Only the tab interaction pattern is borrowed.** In NetSetMan a tab is an adapter configuration inside one profile, and "+" asks for an adapter type. In this app a tab is a **project document**, and "+" creates a new empty project immediately, with no adapter picker. Do not copy NetSetMan code, text, icons or layout (behavior reference only, see `AGENTS.md`).

## Terminology

- **Project tab** — one open project document plus its in-memory state (profiles, devices, editor drafts, selection, unsaved flag).
- **Active tab** — the tab whose project feeds the main workspace.
- **Pristine tab** — an unsaved "New project" with no edits at all.
- **Workspace section tabs** — the existing Network profiles / Device interfaces row. Not the same thing as project tabs; it stays.

## Behavior contract (to be confirmed in Stage A)

### Tab strip

1. The strip replaces the `ProjectIdentity` text in `ProjectBar`. Open / Save / "…" stay right-aligned; the existing "New project" button becomes the "+" at the end of the strip (tooltip "New project (Ctrl+T)").
2. Each tab shows: an icon, the project name (trimmed with ellipsis, fixed max width), an unsaved marker, a close "×". Tooltip: the full file path, or "Not saved" for a new project.
3. Unsaved marker (**owner decision: dot**): reuse the existing Project.UnsavedChanges semantics. An unsaved tab shows a dot in place of "×"; on hover or keyboard focus the dot turns into "×". A saved tab shows "×" as usual. The unsaved state must be announced to screen readers.
4. There is always at least one tab. Closing the last tab leaves one pristine "New project" tab.
5. Overflow: when tabs don't fit, tabs shrink to a minimum width, then the strip scrolls horizontally and a "…/⌄" list button shows all open tabs. No wrapping onto a second row. **Owner decision: at most 10 open projects.** At the limit, "+" and Ctrl+T are disabled with a tooltip explaining why, and Open shows a non-blocking message asking to close a tab first. Opening a project that is already open still just activates its tab.
6. Middle-click on a tab closes it. **Owner decision: drag-to-reorder is in scope** for the first version if it can be done with WPF and the existing controls without a new third-party package. Requirements: mouse drag with a visible insertion indicator, keyboard alternative (Ctrl+Shift+PageUp / PageDown moves the active tab, verify no conflicts), the "+" button never moves, order persists in the restored session (item 22). If it turns out unreasonably costly, report that in Stage A with a reason instead of dropping it silently.

### Opening and creating

7. "+" or Ctrl+T: new pristine tab, becomes active.
8. Open (button, Ctrl+O, Recent projects, Import of a project file per ADR-078):
   - if that file (compare normalized full path, case-insensitive) is already open → activate that tab, do not open a duplicate;
   - else if the active tab is pristine → load the project into it (browser "new tab page" behavior);
   - else → open in a new tab to the right of the active one and activate it.
9. Opening a project or switching tabs **never changes network settings**. Applying stays a separate, confirmed action (`AGENTS.md`).

### Closing

10. Close via "×", middle-click, Ctrl+W, or context menu. If the project has unsaved changes, reuse the existing `ProjectDiscardDialog` / `CanDiscard()` flow (Save / Don't save / Cancel). Cancel keeps the tab open.
11. Context menu on a tab: Save, Save as…, Close, Close other tabs, Close tabs to the right, Copy file path, Show in folder (only for saved files). Bulk close asks for each unsaved project in turn; Cancel stops the whole operation.
12. Ctrl+Shift+T reopens the most recently closed **saved** project (in-memory list for the session; unsaved new projects cannot be reopened).
13. Closing the main window still hides to tray (unchanged). Real application exit (tray Exit, `ConfirmApplicationExit`) follows the session restore rule in item 22. **Owner decision: exit does not ask to save.** All open tabs, including unsaved changes, are written to the session and come back on the next start (Notepad++ style). This replaces the current unsaved-project prompt in `ConfirmApplicationExit` for project drafts and must be recorded in the ADR as a deliberate behavior change. If writing the session fails, exit must **not** proceed silently: fall back to the existing save prompt for the affected tabs. An apply in progress keeps blocking exit as today.

### Per-tab state

14. Each tab owns its `ProjectViewModel` instance: profiles, devices, editor/device-editor drafts, selected profile, selected device, file path, revision/overwrite protection, feedback text. Switching away and back restores them unchanged.
15. Global (not per tab): selected adapter, sidebar state, the active workspace section (Network profiles / Device interfaces), theme, local profiles of this computer, history, tray, hotkeys.
16. The profile list (ADR-078) shows this computer's profiles plus the **active tab's** project profiles. Add → "in the project" targets the active tab's project.
17. Windows and operations bound to a project keep the project they were started from, even if the user switches tabs: `ProjectApplyWindow` (Apply / Apply & Open), the project manager window (`ProjectWindow`), device dialogs. Their titles must name the project. **Owner decision:** while an apply for a tab's project is in progress, that tab cannot be closed (×, middle-click, Ctrl+W, context menu, bulk close). Show a short non-modal explanation ("Settings are being applied. Close the tab after it finishes."); the close button is visibly disabled. After the apply finishes, closing works normally, and if the project has unsaved changes the Save / Don't save / Cancel prompt appears (item 10). Bulk close skips blocked tabs and says so.
18. The left rail "Projects" button and "Manage project" act on the active tab.

### Keyboard and accessibility

19. Shortcuts: Ctrl+T new, Ctrl+W close, Ctrl+Tab / Ctrl+Shift+Tab next/previous, Ctrl+Shift+T reopen closed, Ctrl+O open, Ctrl+S save active. **Do not use Ctrl+1…9 for tabs** — Ctrl+1…5 already activate local profiles and must not change. Verify there are no other conflicts (e.g. Ctrl+B sidebar) and list all bindings in the spec.
20. The strip uses tab semantics for UI Automation (tab list / tab item / selected state), arrow-key navigation inside the strip, visible focus using the existing focus style, and accessible names that include the unsaved state. The close button is reachable by keyboard and has its own accessible name ("Close <project>").

### Persistence

21. No change to the project JSON format or to local profile storage. No migration of existing data.
22. **Owner decision: session restore is on, including unsaved work.** On the next start the app reopens every tab of the previous session in the same order with the same active tab:
    - a saved project with no changes → reopened from its file;
    - a saved project with unsaved changes → reopened from its file with the unsaved changes restored on top and still marked unsaved (dot);
    - a never-saved "New project" with content → restored as an unsaved tab; pristine empty tabs are not restored.
    Requirements for Stage A to specify:
    - **Storage:** a new session file plus per-tab draft snapshots in the app's user data folder (not next to the project file, never inside the user's project file). Follow `docs/spec/DATA_STORAGE_MIGRATION_CONTRACT.md`: versioned format, atomic write (temp + rename), a corrupt or unreadable session never blocks startup and is reported once without losing the original file.
    - **When drafts are written:** on application exit, and periodically/debounced while editing so a crash or power loss loses little. State the interval.
    - **Readable drafts (owner decision):** drafts are **not encrypted**, so the owner can open them in Notepad or VS Code. Each draft is a plain, indented UTF-8 JSON file in the same format as a project file (`PROJECT_JSON_SPEC.md`), with a readable file name (project name + short id), plus a small session index file listing tab order, active tab, source file path and draft file name. Show the drafts folder location in the spec, and add "Show drafts folder" to the "…" menu.
    - **Device passwords (ADR-024) — owner-accepted risk:** drafts may contain device passwords in plain text, exactly as a saved project file would. Record this in the ADR as an accepted risk. Mitigations that remain mandatory: store drafts under the current user's **local** (non-roaming) app data folder with default user-only permissions; never put draft contents or passwords in logs, history, crash output, telemetry, URLs or command arguments; delete a tab's draft when it is saved to its file or closed with Don't save; never commit drafts or test drafts with real credentials.
    - **Conflicts:** if the project file changed on disk since the draft was taken, do not silently overwrite either side; reuse the existing revision/overwrite protection and let the user choose. If the file is missing, restore the draft as an unsaved project and show where the file was.
    - **Discarding:** Don't save on tab close (item 10) deletes that tab's draft. Closing a tab is the only way to discard; nothing is discarded silently.
    - Restoring never applies network settings (item 9).

## Design constraints

- Read `DESIGN.md` first. Reuse existing brushes, typography, focus visual, `SubtleButton`, `Card`, icon set (`ui:SymbolIcon`) and spacing. No new palette, font or icon pack.
- **Known design risk:** ADR-030 removed a second tab row after owner feedback. Project tabs above the Network profiles / Device interfaces row reintroduce two tab-like rows. The mockup must make them clearly different in role: project tabs look like **document tabs** (raised card-style tabs with close buttons, part of the project bar); section tabs keep their **accent underline**. Show both rows together in the mockup and explain why they don't compete.
- Light, Dark and high-contrast themes; minimum window size; 100–200% scaling.
- Localization: all new strings go to `app/Strings/En.xaml` (Turkish is retired, ADR-011).

## Architecture expectations

- MVVM: introduce a small owner of open projects (e.g. `ProjectTabsViewModel` with `ObservableCollection<ProjectViewModel> Tabs`, `ActiveTab`, open/close/reopen commands). `MainWindow.Project` becomes the active tab or a forwarding property; minimize binding churn in `MainWindow.xaml`.
- Find **every** consumer of the single `Project` instance (bindings, `MainWindow*.cs`, `App.xaml.cs` exit flow, tray, `ProjectWindow`, apply coordinator, recent projects, import/export) and list them in the spec with how each changes. Do not leave a consumer silently pointing at a stale project after a tab switch.
- Deduplication, pristine-tab reuse, close-with-unsaved, bulk close and exit checks must be unit-testable without WPF (inject the existing `IProjectDialogs`).

## Stage A deliverables (stop after these)

1. `docs/spec/PROJECT_TABS_CONTRACT.md` — the behavior contract above, refined after reading the code, with a consumer impact table, keyboard map, edge-case table and the open questions below.
2. A mockup PNG in `docs/design/` showing: three tabs (one unsaved, one long trimmed name), the "+" button, overflow state, the tab context menu, and both tab rows together; Light and Dark.
3. ADR draft in `decisions/DECISION_LOG.md` marked PROPOSED, and task `UI-PROJECT-TABS-01` in `TASKS.md` marked OPEN.
4. Report per `AGENTS.md` review gate, ending with the owner questions.

### Owner decisions already made (2026-12-05)

- Unsaved marker: dot instead of "×", "×" on hover/focus (item 3).
- At most 10 open projects (item 5).
- Session restore on, including unsaved changes and never-saved projects (item 22).
- Drag-to-reorder in the first version if feasible (item 6).
- Closing a tab is blocked while its apply runs; afterwards closing asks Save / Don't save / Cancel (items 10, 17).

- Application exit does not ask to save; unsaved work is kept for the next start (item 13).
- Drafts are plain readable JSON, not encrypted, so they can be opened in Notepad / VS Code; device passwords in drafts are an accepted risk with the mitigations in item 22.

### Remaining questions for the owner in Stage A

None from the owner side. Raise only new questions that come out of reading the code.

## Stage B acceptance criteria (after approval)

- All Stage A contract items implemented as approved; anything deferred is listed as a follow-up task, not silently dropped.
- Unit tests cover: new tab, pristine-tab reuse, duplicate-path activation, close with Save / Don't save / Cancel, closing the last tab, bulk close cancel, exit with several unsaved tabs, reopen closed, per-tab state preserved across switches, apply window keeps its source project after a tab switch, tab limit, close blocked during apply then prompting after it, reorder (mouse logic and keyboard), session save/restore (saved, saved+dirty, never-saved, missing file, changed-on-disk conflict, corrupt session file, draft deleted on save and on Don't save, exit without prompt writes the session, session write failure falls back to the save prompt, draft is valid readable project JSON, draft contents never reach logs).
- Existing behavior unchanged: local profiles, Ctrl+1…5 hotkeys, tray, apply confirmation and session elevated worker (ADR-077), history/revert, scanner, ping, import/export (ADR-078), project file overwrite/revision protection, hide-to-tray on window close.
- Release build 0 warnings/errors; full unit suite PASS; ProjectUiSmoke `--workspace`, `--navigation`, `--apply-confirmation`, `--profile-switching` PASS with 0 binding errors, plus a new smoke mode for tabs (captures in Light/Dark, minimum width, overflow).
- No real network changes, UAC or elevation during tests. Native checks are NOT RUN unless the owner authorizes them.
- `STATUS.md`, `TASKS.md`, ADR updated with commit SHAs and exact test commands/results; session handoff appended from `templates/SESSION_HANDOFF.md`.

## Out of scope

Tear-off tabs into separate windows, split view of two projects, copying profiles/devices between tabs (candidate follow-up), any project format change, any change to adapter selection or local profile storage.
