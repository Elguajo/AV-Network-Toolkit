# Project tabs — behavior contract (UI-PROJECT-TABS-01 / ADR-079)

Owner request 2026-12-05: browser-style tabs, where each tab is one open project. Pattern reference: NetSetMan's tab strip and a web browser. In NetSetMan a tab is an adapter configuration; here a tab is a **project document**, and "+" creates an empty project with no adapter picker. Nothing is copied from NetSetMan (see [AGENTS.md](../../AGENTS.md)).

## Layout

- The project bar is a tab strip, as in a browser: project tabs, then "+" right after the last tab, then "…" at the right end. Open project, Save project, Save as and the other project actions live in "…" (owner request). Ctrl+O and Ctrl+S are unchanged.
- The selected tab is joined to a rounded **project page** below it, which holds that project's whole workspace (Network profiles / Device interfaces, profile list, manual settings, tests, history, feedback bar). The tab strip and the page sit directly on the window background, with no extra layer or frame around them (owner review 2026-12-05 removed the earlier `LayerFill` layer of the workspace column). Unselected tabs have no fill; hovering shows the subtle fill. The section tabs inside the page keep their accent underline, so the two tab rows look different.
- Tabs share the available width evenly between 200 and 72 units. Below 120 units the folder icon is hidden so the name stays readable. When even the minimum width does not fit, the strip scrolls horizontally (mouse wheel too) and a "⌄" button lists all open projects. Tabs never wrap onto a second row.
- Tab content: folder icon, project name with ellipsis, and a close "×". **Unsaved:** a dot in place of "×"; hovering or keyboard focus brings "×" back. Tooltip: the full file path or "Not saved". Accessible name: "<name>, unsaved changes" when unsaved; the close button is "Close <name>".
- **Narrow tabs** (below 120 units, browser behavior): "×" only on the active tab; inactive tabs show only the unsaved dot, so names keep their room. Close an inactive narrow tab with middle-click, Ctrl+W after selecting it, or the tab menu.
- **Window title** (title bar and taskbar): "<project name> — AV Network Toolkit" for the active project; an untouched new project shows only the app name.
- **Notice bar:** session restore and reopen messages (file missing, file changed on disk, draft unreadable, skipped tabs, damaged session, reopened as a copy, password notes) appear in one dismissible "Open projects" bar at the top of the page, each prefixed with the project name. They no longer go into the active project's error line.

## Opening, creating, closing

| Action | Result |
|---|---|
| "+", Ctrl+T, or New project from any project surface | New empty tab to the right of the active one, activated. |
| Open (Ctrl+O, "…" → Open project, Recent projects, Import of a project file, Manage project → Open) | File already open (full path, case-insensitive) → that tab is activated with "This project is already open." Active tab is an untouched new project → the file opens in it. Otherwise → new tab to the right of the active one. A file that fails validation leaves the tabs unchanged and shows the error on the active project. |
| Limit | At most **10** open projects. At the limit "+" and Ctrl+T are disabled (the tooltip stays available) and New/Open show "Up to 10 projects can be open. Close a project first." |
| Close ("×", middle-click, Ctrl+W, tab menu) | Unsaved changes → **Save / Don't save / Cancel**. Save that fails or is cancelled keeps the tab. An untouched new tab closes without a prompt. Closing the active tab activates its right neighbour, otherwise the left one. The last tab is replaced by one empty project. |
| Close other projects / Close projects to the right | Asks for each unsaved project in turn; Cancel stops the whole operation. Tabs with a running apply are skipped and reported. |
| Apply running | That tab cannot be closed: "×" disabled with the tooltip "Settings are being applied. Close the project after it finishes." After the apply finishes, closing asks Save / Don't save / Cancel as usual. |
| Ctrl+Shift+T / "…" → Reopen closed project | Reopens the most recently closed project, newest first (this run only, up to 20 remembered in memory). A saved project without changes reopens from its file; a project closed with **Don't save** comes back with those changes, still unsaved and with its original file revision, so Save keeps the existing conflict protection. If that file is open again in another tab, the changes come back as an unsaved copy in the same folder with a notice; two tabs never share one file. An untouched new active tab is replaced. |
| Double-click the empty part of the bar | New empty project tab (browser convention). |
| Drop project files from Explorer on the bar | Each `.json`/`.bak` file opens through the regular validated open (same as Open project): already open → that tab is activated; the limit applies. Other files are refused. Never changes network settings. |
| Rename: double-click a tab, F2 on a focused tab, or tab menu → Rename | Inline box with the current name selected. Enter or leaving the box keeps the trimmed name (the project becomes unsaved like any edit); Escape cancels; a blank name is ignored. |
| Drag a tab | Reorders it; an accent line shows the drop position. Keyboard: Ctrl+Shift+PageUp / PageDown. "+" never moves. |
| Ctrl+Tab / Ctrl+Shift+Tab | Next / previous project tab, also while focus is inside the workspace. **Change:** before this, WPF used Ctrl+Tab for the Network profiles / Device interfaces sections. |

Opening, restoring or switching tabs **never changes network settings** (unchanged rule).

Tab menu (right-click): Save project, Save as…, Rename (F2), Close, Close other projects, Close projects to the right, Copy file path, Show in folder. The last two are only enabled for a saved file. Explorer receives a single validated local path as one argument.

## State per tab and global state

- **Each tab owns** its project document, profiles, devices, editor drafts, selected profile and device, file path, revision protection and feedback text. Switching away and back restores them unchanged.
- **Global:** selected adapter, sidebar, active workspace section, theme, this computer's local profiles, history, tray and Ctrl+1…5 local-profile hotkeys (unchanged).
- The unified profile list (ADR-078) shows this computer's profiles plus the **active tab's** project profiles. Add → "in the project" targets the active tab.
- Apply / Apply & Open keep the project they were started from; the apply window title uses that project's name. Manage project always shows the active tab: a manager window left open on another tab is closed and reopened for the active tab (if it can close), and it closes when its tab is closed.

## Session and drafts (owner decisions)

- **Exit does not ask to save.** Tray Exit, update-exit and Windows logoff write the session; on the next start every tab comes back in the same order with the same active tab. Edits that only live in an open inline editor (not yet kept in the project) still ask Discard/Cancel, because they cannot be stored. If writing the session fails, exit falls back to the existing per-project discard prompt.
- What is restored: a saved project without changes is reopened from its file; a saved project with changes is reopened with the changes on top and still marked unsaved; a never-saved project with content is restored as unsaved. Untouched empty tabs are not remembered. Up to 10 tabs.
- **Storage:** `<storage root>\data\project-session\session.json` (version 1: tab order, active tab, file path, revision, unsaved flag, folder, name, draft file) and `drafts\<Project-name>-<8 hex>.avnet.json`. Both are written atomically (temporary file + replace). The storage root is the existing user-only folder (`%USERPROFILE%\.av-network-toolkit`), not a roaming folder. "…" → Show drafts folder opens it.
- **Readable drafts:** plain, indented UTF-8 project JSON in the regular project format, **not encrypted**, so they open in Notepad or VS Code (owner decision). A draft may contain device passwords exactly as a saved project file would; this is an owner-accepted risk. Drafts are never logged, never put in URLs or command arguments, and are deleted when the tab is saved to its file or closed with Don't save.
- **When written:** 2 s after the last change, and at most 10 s after the first unsaved one while edits continue; immediately after a tab is closed or saved, when the draft password setting changes, on exit and on Windows logoff.
- **Device passwords in drafts (Settings → "Keep device passwords in drafts", on by default):** on keeps the owner decision above. Off writes drafts without device passwords and records only the ids of the devices that had one in `session.json` (`withheldPasswords`). On restore, each such device takes the password from the saved project file's device with the same id; devices without one stay without a password and the notice names them for re-entry. A password is never invented. Turning the option off rewrites existing drafts at once.
- **Recovery:** if the file is missing, the draft is restored as an unsaved project in the same folder, with a message giving the path. If the file changed on disk since the draft, the draft is restored but keeps the old revision, so Save refuses to overwrite the newer file (existing conflict protection) and Save as keeps both. If a draft cannot be read, the saved file is opened with a message. A damaged `session.json` is renamed `session.damaged-<UTC>-<id>.json` (never deleted), startup continues with one empty project and a message. Session paths are validated like project paths. Draft file names must match the drafts-folder pattern, so a session entry cannot point outside the drafts folder.
- No change to the project JSON format, local profile storage, history or recovery journal.

## Verification

- `test/ProjectTabsTests.cs` (29 tests) covers, besides the list below, reopen after Don't save (including the unsaved-copy case), bounded closed-tab memory, rename, the debounced-save signal, drafts without passwords restored from the file or reported missing, default password keeping and index validation of withheld passwords. Original coverage: new tab/limit, command routing, pristine reuse and duplicate activation, failed open, Save / Don't save / Cancel, last tab, neighbour activation, apply guard and bulk skip, bulk cancel, reopen closed, per-tab state, reorder/cycle, session round trip, draft deletion on save and on discard, missing file, file changed on disk, damaged session, draft path escape, failed write fallback, exit without a session, readable draft names.
- WPF `ProjectUiSmoke --project-tabs` (Dark/Light × 1200×850 / 760×520).
- Not verified: real mouse drag and drop and real mouse hover (the smoke checks reorder by keyboard and state triggers, not pointer input), Narrator, per-monitor DPI, and the logoff hook on a real Windows sign-out.
