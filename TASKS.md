# Traceable task backlog

## Profile page without stacked sections — 2026-12-07

- [x] **UI-PROFILE-PAGE-01** — Replace the inline Network tests section with a **Test connection** button in the adapter header that opens the Network tests page with that adapter (and its only source) selected (ADR-085). **AC:** no inline tests section; nothing sent on open; running test untouched; rail page, separate window and activity mark unchanged; unit and focused WPF checks. **State:** VERIFIED_LOCAL in `45d8d42`. App and harness Release builds 0 warnings, 0 errors; 1208 unit tests PASS (6 new `TestConnectionRequestTests`); ProjectUiSmoke `--phase07` (reworked main-window check) plus 12 related modes PASS with 0 binding errors (`--navigation` passed on the third run; two earlier runs timed out on real-pointer hover steps). Not installed; owner review pending.
- [x] **UI-PROFILE-PAGE-02** — History and recovery becomes a "Last change" line with Review restore and History (N) opening the full log in a Fluent dialog (ADR-085). **State:** VERIFIED_LOCAL in `a6f8826`. App and harness Release builds 0 warnings, 0 errors; 1212 unit tests PASS (4 new `LastChangeLineTests`); new ProjectUiSmoke `--profile-page` PASS plus 13 related modes with 0 binding errors (`--phase07`, `--project-discard` passed on rerun; `--apply-confirmation` failed twice on initial dialog focus, then passed 2/2, base `7a532f0` passed 3/3). Not installed; owner review pending.
- [ ] **UI-PROFILE-PAGE-03** — Merge Manual network settings into the in-page profile editor behind **Set manually…**; remove the always-visible New profile section (ADR-085). **State:** OPEN.

## Fluent confirmations — 2026-12-06

- [x] **UI-DIALOGS-01** — Owner report: the profile delete confirmation is a system MessageBox that looks like old Windows. Every system MessageBox in the app UI (10 calls) now uses the Fluent `ConfirmationDialog` (UI-DISCARD-01 surface, explicit action verb, Cancel default). Kept: the update handoff worker's MessageBox (background-thread process with no window). **State:** VERIFIED_LOCAL in `6b4432d`. App Release build 0 warnings, 0 errors; 1202 unit tests PASS (1 new guard); ProjectUiSmoke `--confirmation-dialogs` PASS plus 9 related modes with 0 binding errors. Not installed. Installed as 1.1.17 (`4742fea`). NOT RUN: owner check on an installed build. [Details](STATUS.md#fluent-confirmations--ui-dialogs-01-2026-12-06).

## Smooth wheel scrolling — 2026-12-06

- [x] **UI-SMOOTH-SCROLL-01** — Owner report: scrolling up and down moves in steps. Mouse-wheel and touchpad scrolling eases to the stock per-notch distance in about 150 ms on pixel-scrolled panes; adapter, project-window profile and mDNS lists scroll by pixel. Stock behavior with Windows animation off, high contrast, modifier keys or item-based scrolling (scanner grid). **State:** VERIFIED_LOCAL in `48fca2a`. App Release build 0 warnings, 0 errors; 1201 unit tests PASS (12 new); ProjectUiSmoke `--smooth-scroll` PASS plus `--workspace`, `--adapter-visibility`, `--navigation-followup`, `--profile-followup` and default mode PASS with 0 binding errors. Installed as 1.1.16 (`ad093de`). NOT RUN: owner check of the feel on the installed build. [Details](STATUS.md#smooth-wheel-scrolling--ui-smooth-scroll-01-2026-12-06).

## Micro-animation system — 2026-12-06

- [ ] **UI-MOTION-01** — Owner request: professional micro-animations wherever they help. **AC:** owner approves the [proposal](docs/spec/MOTION_SYSTEM_PROPOSAL.md) and a new ADR replaces DESIGN.md "No new motion scheme"; one motion policy (Windows animation setting, high contrast, render tier, RDP); tokens 83/167/250 ms with Fluent curves; persistent chrome never fades; stage A (MO-01–04, 07, 11–15, 20) then stage B; unit tests for the helper, a new `--motion` ProjectUiSmoke mode and all existing modes PASS with 0 binding errors. **State:** PROPOSED, awaiting owner decision. No code changed.

## In-page profile editor — 2026-12-06

- [x] **UI-PROFILE-INLINE-01** — Owner review of 1.1.14: Add Profile should not open a popup. The editor should open inside the page like Manual network settings, with Edit and Save draft using it too (ADR-084). **AC:** in-page expander editor in the Manual layout; detached draft until Keep; discard prompts on replace, cancel, tab close and exit; no JSON or apply change; unit and focused WPF modes PASS. **State:** VERIFIED_LOCAL at `87d3ee1`. 1189 unit tests PASS; 7 ProjectUiSmoke modes PASS with 0 binding errors. NOT RUN: full harness, owner check and install. [Verification and limits](STATUS.md#in-page-profile-editor--ui-profile-inline-01--adr-084-2026-12-06).
- [x] **UI-PROFILE-INLINE-02** — Remove the unused `ProjectProfileDialog` and migrate its direct ProjectUiSmoke checks (`AuditFixesSmoke`, `ProfileFollowupSmoke`, `ProjectDiscardSmoke`, `UxWalkthrough`, `WorkspaceSmoke`) to the in-page editor. **State:** VERIFIED_LOCAL; the commit is recorded in git history as "ui: remove the unused profile dialog (UI-PROFILE-INLINE-02)". App and harness Release builds 0 warnings, 0 errors. 1189 unit tests PASS. 7 ProjectUiSmoke modes PASS with 0 binding errors. NOT RUN: full harness and `--ux-before`. [Verification and limits](STATUS.md#profile-dialog-removed--ui-profile-inline-02-2026-12-06).

## Full-width tool pages — 2026-12-06

- [x] **UI-TOOL-PAGES-01** — Complete the rail navigation for Link-Local, IP Scanner, mDNS Discovery and Network tests (ADR-083). **AC:** full-width pages with existing styles, independent scanner and test windows, preserved workspace and tool state on page switches, explicit starts and confirmations, safe draft and exit handling, Light/Dark normal/minimum WPF evidence. **State:** VERIFIED_LOCAL at `4a8bd7a`. Release application and harness builds 0 warnings/errors, 1180 unit PASS, 22 WPF modes PASS including 16 focused captures with 0 binding errors. [Verification and limits](STATUS.md#full-width-tool-pages--ui-tool-pages-01--adr-083-2026-12-06).

## Folder-style section tabs — 2026-12-06

- [x] **UI-SECTION-TABS-01** — Owner review of 1.1.11: the Network profiles / Device interfaces tabs "just stand there". Owner sketched the selected tab and its content as one shape (ADR-082): Card fill/stroke on the selected tab and a new section panel, top stroke open under the selected tab, square top-left corner for the first tab, counts in badges (accessible names keep the count), no accent underline. **AC:** no behavior/data/keyboard/automation change; existing styles only; Light/Dark normal/minimum captures inspected; unit + WPF modes PASS. **State:** VERIFIED_LOCAL at `262a27d`. Release build 0/0; **1180 unit PASS**; ProjectUiSmoke (EXE) 20 modes PASS, 0 binding errors (`--visual-motion-fix` and `--adapter-visibility` failed once in the 20-mode batch on timing checks and passed 2/2 when rerun alone; `--navigation` 200 % simulation NOT RUN: host window cap). NOT RUN: owner check on an installed build.

## One kind of profile — 2026-12-05

- [x] **UI-PROFILES-02** — Owner: two entities of the same thing. Profiles belong to projects (ADR-081, contract `docs/spec/PROFILES_CONTRACT.md`): one list per tab, local per-adapter store retired (files left untouched, still importable), short confirmation for all profiles, Ctrl+1–5 and tray on the active tab, device Apply & Open unchanged. **AC:** no project format change; apply/confirmation/history/revert/UAC unchanged; legacy files never deleted; unit + WPF modes PASS. **State:** VERIFIED_LOCAL at `954cc87`. Release build 0/0 (also Debug, for DemoMode); **1180 unit PASS** (was 1196: local-store/dialog tests removed, retargeted or replaced by project-profile tests incl. local↔project intent parity, already-matched, IsApplying guard, hotkeys on the active tab, refused /31 /32 / link-local DNS); ProjectUiSmoke (EXE) 20 modes PASS, 0 binding errors. Found: the project editor accepts /31, /32 and link-local secondary DNS which Apply refuses (pre-existing); Apply now refuses them before reading the adapter — editor rule change logged as a risk, not changed. NOT RUN: native apply on an installed build; empty-list card not captured visually.

## Tab alignment — 2026-12-05

- [x] **UI-TABS-ALIGN-01** — Owner screenshot: the first project tab started 8 px right of the page edge (bar margin 20, page 12). **AC:** first tab flush with the page; page top-left corner square only while the first tab is selected and the strip is not scrolled; ten tabs still fit at normal width. **State:** VERIFIED_LOCAL at `c1d52fb`. Also fixed: tab-width fit ignored layout rounding, so at 130 % scaling ten tabs overflowed by ~4 DIP once the bar widened; 1 DIP per tab is now reserved. New `--project-tabs` assertions: tab/page left edges equal, corner 0 for the first tab and 8 for a later one. Release build 0/0; 1196 unit PASS; ProjectUiSmoke `--project-tabs`, `--workspace`, `--navigation`, `--navigation-followup`, `--visual-motion-fix`, `--theme-palettes`, `--apply-confirmation`, `--profile-switching`, `--device-passwords`, `--ux-after`, `--audit-fixes-ui` PASS, 0 binding errors. NOT RUN: owner check on the installed app (not installed).

## Less helper text — 2026-12-05

- [x] **UI-TEXT-01** — Owner: "много мелького текста". Remove or move into tooltips the helper captions on the profiles and device pages (adapter link line, profile-list intro, group hints, apply hint, device Open/Edit/Copy hints, long empty states, static-fields hint). **AC:** no behavior change; full wording still available as tooltips; existing WPF modes PASS. **State:** VERIFIED_LOCAL at `d4413fd`. Release build 0 warnings/errors; 1196 unit PASS; ProjectUiSmoke `--workspace`, `--profile-switching`, `--profile-followup`, `--device-passwords`, `--navigation`, `--project-tabs`, `--apply-confirmation`, `--ux-after`, `--audit-fixes-ui`, `--visual-motion-fix` PASS, 0 binding errors. NOT RUN: owner visual review on the installed app.

## Local preset switching — 2026-11-21

- [x] **PRESET-LIMIT-01** — Allow 20 local profiles per adapter with Ctrl+1..5 for the first five. **State:** VERIFIED_LOCAL. `78d3ed0`, `b70917e`; 1114 unit, WPF `--workspace` 52 / `--profile-switching` 28 captures PASS. [Evidence](docs/testing/PRESET_SWITCH_REVIEW.md)
- [x] **APPLY-UAC-01** — Native UAC apply rejected its own elevated worker (WorkerTransport). **State:** VERIFIED_NATIVE. Fix `99e075c`; on installed `fb6b3b2` the owner approved UAC for Test A → Test B → DHCP on the unplugged Ethernet, all three `Complete`; adapter back to baseline. [Evidence](docs/testing/PRESET_SWITCH_REVIEW.md)
- [x] **APPLY-OFFLINE-01** — On an unplugged adapter Windows kept DHCP enabled after a static apply (manual address beside DHCP/APIPA; return to DHCP then failed with "DHCP is already enabled"). **State:** VERIFIED_NATIVE. `fb6b3b2` turns the adapter's stored `EnableDHCP` off only for that observed offline mixed state and requires a static read-back; 1124 unit PASS; native cycle PASS. Plugged-in behavior UNVERIFIED (no cable available). [Evidence](docs/testing/PRESET_SWITCH_REVIEW.md#apply-offline-01--windows-keeps-dhcp-enabled-on-the-unplugged-ethernet)
- [ ] **APPLY-MIXED-01** — An adapter already left in the mixed state by older builds or other tools (DHCP on + manual address) is refused by the conservative policy ("DHCP alternate address unsupported"), so the app cannot clean it up. **AC:** explicit, reviewed recovery to DHCP that removes only the observed manual address/gateway. OPEN.
- [ ] **APPLY-LATENCY-01** — Apply review appeared ~14 s after Apply on `78d3ed0`; on `b70917e` it appeared after ~6–9 s; the elevated apply plus observation takes 20–30 s. **AC:** measure read/observation time and reduce or show progress. Read path and saved-profile matching implemented in `c2760d0`, local warm preparation p95 247–257 ms on disconnected Ethernet. End-to-end switching on an isolated NIC and owner acceptance remain open. [Results](docs/testing/PROFILE_APPLY_LATENCY_RU.md)
- [ ] **ELEV-SESSION-01** — Keep one elevated apply worker per application session so only the first real IPv4 apply after start shows UAC (owner decision ADR-077). **AC:** later applies reuse the connected worker without UAC; each request still confirmed, expiring and revalidated; transport/protocol failure discards the worker and the next apply starts a new one; worker exits when the application exits; installer and portable both work; no change for UAC denial. Implemented in `eaebba0`: 8 session tests, 1161 unit PASS; native UAC reuse NOT RUN. OPEN until native check.
- [x] **UI-PROJECT-TABS-02** — Project tab follow-ups (owner: "Делай все", ADR-080): session saved 2 s after a change (max 10 s); Ctrl+Shift+T also reopens Don't-save closes with their changes (memory only, 20, unsaved copy when the file is open again); restore/reopen messages in a dismissible notice bar; double-click empty bar = new project; drop project files from Explorer; inline rename (double-click/F2/menu); narrow tabs show × only on the active tab; window title names the active project; Settings option "Keep device passwords in drafts" (on by default; off = passwords left out, restored from the saved file by device id or named for re-entry). **State:** VERIFIED_LOCAL. Release build 0 warnings/errors; 1196 unit PASS (8 new in `ProjectTabsTests`); ProjectUiSmoke `--project-tabs` 24 (title, narrow ×, file drop, F2 rename, reopen-as-copy notice), `--workspace` 60, `--navigation` 24, `--navigation-followup` 8, `--apply-confirmation` 44, `--profile-switching` 28, `--project-discard` 4, `--ux-after` 12, `--visual-motion-fix` 18, `--audit-fixes-ui` 20, `--theme-palettes` 10, `--device-passwords` 52, `--themes` 8, `--user-storage` 12 captures PASS, 0 binding errors. NOT RUN: real double-click on the empty bar and real Explorer drag (handler logic covered; synthetic events cannot set ClickCount or carry a shell drag), real pointer drag/hover, Narrator, per-monitor DPI, real logoff; owner review pending.
- [x] **UI-PROJECT-TABS-01** — Browser-style project tabs: each open project is a tab, "+" after the last tab, Open/Save in "…", the selected tab joins a page holding the whole project workspace (owner request, ADR-079, contract `docs/spec/PROJECT_TABS_CONTRACT.md`). **AC:** up to 10 tabs; unsaved dot; Save / Don't save / Cancel on close; close blocked while an apply runs; duplicate open activates the tab; reorder by drag and Ctrl+Shift+PageUp/PageDown; exit does not ask to save and restores tabs with readable plain-JSON drafts; changed-on-disk files keep revision protection; no project format change; opening/restoring never changes network settings. **State:** VERIFIED_LOCAL at `0908d4a`. Release build 0 warnings/errors; 1188 unit PASS (21 new `ProjectTabsTests`); WPF `--project-tabs` 16, `--workspace` 60, `--navigation` 24, `--navigation-followup` 8, `--apply-confirmation` 44, `--profile-switching` 28, `--project-discard` 4, `--ux-after` 12, `--visual-motion-fix` 18, `--audit-fixes-ui` 20, `--theme-palettes` 10, `--device-passwords` 52 captures PASS, 0 binding errors. NOT RUN: real mouse drag/hover, Narrator, per-monitor DPI, real Windows logoff. Owner visual review pending.
- [x] **UI-PROFILES-01** — One profile list with shared Import, Export and Add instead of the Profile source selector (owner choice, ADR-078). **AC:** both stores visible together with group labels; Import detects profile list vs project file and reuses existing validated paths; Export and Add offer both destinations; no store migration or format change; local limits, hotkeys and apply paths unchanged; unit tests and WPF smokes pass. **State:** VERIFIED_LOCAL. 1167 unit PASS (6 new `UnifiedImportTests`); WPF `--workspace` 60, `--navigation` 24, `--navigation-followup` 8, `--apply-confirmation` 44, `--profile-switching` 28, `--profile-followup` 40, `--project-discard` 4, `--audit-fixes-ui` 20, `--visual-motion-fix` 18 captures PASS, 0 binding errors. `--ux-after` had a stale UAC-refusal text check (pre-existing since `bd6c2f3`); fixed in the smoke, now PASS. Owner visual review pending.
- [x] **UI-SIDEBAR-01** — Move the sidebar hide button from the title bar into the Network Adapters header, left of Refresh (owner request with screenshot). **State:** VERIFIED_LOCAL. Rail Adapters button and Ctrl+B reveal the hidden sidebar; 1161 unit PASS, WPF `--navigation` 24, `--navigation-followup` 8, `--workspace` 52, `--apply-confirmation` 44, `--profile-switching` 28 captures PASS, 0 binding errors. Owner visual review pending.
- [ ] **SVC-01** — Optional installer-enabled Windows service that switches any saved local IPv4 preset of the registered user on the registered Ethernet without a UAC prompt per switch (owner decision ADR-076; deferred by ADR-077). **AC:** acceptance checks of the [service proposal](docs/spec/ETHERNET_PROFILE_SERVICE_PROPOSAL.md#проверки-для-приёмки): 0 writes for foreign SID/session/remote/wrong GUID/invalid IPv4, at most one write under concurrency with UAC workers, off by default, portable unchanged, 0 UAC prompts after setup on an isolated NIC. OPEN / not started.
- [ ] **PRESET-COPY-01** — Copy a local preset to another adapter (owner: future plan). **AC:** explicit action, unchanged storage format, per-adapter limit respected. OPEN / not scheduled.
- [ ] **UX-REVIEW-02** — Separate UX/UI review after switching is confirmed (owner request). Scope added 2026-12-05 by the owner: compare NetSetMan with this app in working logic and UI/UX (profile activation from tray/hotkeys, progress and result feedback, skip of unchanged settings, profile editing, privilege model) and list where each is better thought out. NetSetMan is a behavior reference only: official docs and owner-approved observation, no copied code, text, icons or layouts; installing it needs owner approval. NetSetMan comparison done from owner screenshots: [report](docs/testing/NETSETMAN_COMPARISON_RU.md), six proposals await owner choice. OPEN.

## Visual and motion corrections — 2026-11-08

- [x] **VMA-01–07** — Correct the seven visual and motion audit findings using the existing WPF components and Windows motion preferences. **State:** VERIFIED_LOCAL / OWNER_REVIEW_PENDING. Source `9d5b770`, 1109 unit tests, 474 WPF captures and local review executable checks PASS. [Per-finding evidence and limits](docs/testing/VISUAL_MOTION_FIXES_REVIEW.md).

## UX efficiency corrections — 2026-11-08

- [x] **UXS-01–12** — Implement the twelve approved UX findings with the existing UI and explicit network safeguards. **State:** VERIFIED_LOCAL / OWNER_REVIEW_PENDING. Source `d6443fd`, 1108 unit tests, 104 focused WPF captures and packaged checks PASS. [Per-finding outcomes and limits](docs/testing/UX_EFFICIENCY_FIXES_REVIEW.md).

## Visual and motion audit — 2026-11-08

- [x] **VMA-AUDIT-01** — Audit rendered WPF layouts, transition frames and motion preferences. **AC:** prioritized observations with reproducible conditions, measured evidence, primary-source research and a motion validation plan. **State:** AUDIT_COMPLETE / OWNER_REVIEW_PENDING, baseline `f751875`. VMA-01–06 are reproduced findings. VMA-07 remains conditional on the accent configuration. [Audit and evidence](docs/testing/VISUAL_MOTION_AUDIT_RU.md).

## UX efficiency audit — 2026-11-08

- [x] **UXS-AUDIT-01** — Audit user journeys across adapter configuration, profiles, projects/devices, discovery, diagnostics, recovery, tray and settings. **AC:** observed WPF behavior, traceable evidence, priorities, primary-source comparison and a practical validation plan. **State:** AUDIT_COMPLETE / OWNER_REVIEW_PENDING, baseline `01c6b11`, 12 standard WPF modes and 2 targeted reproductions. UXS-01–12 are proposed follow-ups. [Report and limits](docs/testing/UX_EFFICIENCY_AUDIT_RU.md).

## Professional audit corrections — 2026-11-08

- [x] **AUDIT-SCANNER-01** — Derive and preview bounded IPv4 ranges, explain Windows routing, make result actions follow selection, confirm and pin draft transfer, batch preference writes and keep the result grid readable. **State:** VERIFIED_LOCAL / OWNER_REVIEW_PENDING. Product source `5990d35`. [Evidence](docs/testing/PROFESSIONAL_AUDIT_FIXES_REVIEW.md).
- [x] **AUDIT-WORKSPACE-01** — Keep project and device access without adapter selection, require a target for Apply & Open, show manual Apply validation and diagnostic readiness at the action. **State:** VERIFIED_LOCAL / OWNER_REVIEW_PENDING. Product source `5990d35`. [Evidence](docs/testing/PROFESSIONAL_AUDIT_FIXES_REVIEW.md).

## Manual IPv4 input — 2026-11-08

- [x] **UI-IPV4-01** — Insert dots when typing manual IPv4 values in the main window. **AC:** all five fields continue a three-digit octet when the next digit is typed, allow explicit dots and ordinary editing, and preserve binding, validation and Apply eligibility. **State:** VERIFIED_LOCAL / OWNER_REVIEW_PENDING. Source `5883381`, 1083 unit tests and 40 focused + 136 standard WPF captures PASS with zero binding errors. [Handoff and limits](STATUS.md#session-handoff--manual-ipv4-input-2026-11-08).

## Windows Wi-Fi Direct adapter visibility — 2026-11-08

- [x] **ADAPTER-LIST-02** — Exclude Microsoft Wi-Fi Direct virtual adapters from user-facing lists and tray notifications. **AC:** match Windows driver descriptions, including numbered instances, across profile/tray, diagnostics and mDNS; preserve physical Wi-Fi, other virtual interfaces, saved data and existing Show all behavior for other entries. **State:** VERIFIED_LOCAL / OWNER_REVIEW_PENDING. Source `1e5f419`, 1083 unit PASS, 84 WPF captures and read-only host inventory PASS, verified local portable. [Evidence](docs/testing/ADAPTER_VISIBILITY_REVIEW.md#windows-wi-fi-direct-follow-up).

  Owner-requested local installation updated from `19a360a` to `1e5f419`. Eight installed payload and 31 user-data hashes verified. Installed WPF/JSON/source checks passed. [Local installation](docs/testing/ADAPTER_VISIBILITY_REVIEW.md#local-installation).

## Project toolbar and stable dark palettes — 2026-11-06

- [x] **UI-PROJECT-NEW-01** — Expose New project before Open/Save as approved in the supplied crop. **AC:** existing guarded command, existing style/localization/icon, accessible keyboard order and normal/minimum bounds without losing project identity. **State:** VERIFIED_LOCAL / OWNER_REVIEW_PENDING — [review](docs/testing/PROJECT_ACTION_AND_THEME_REVIEW.md); 52 focused workspace/136 default WPF captures, refusal/acceptance/store/target isolation PASS.
- [x] **UI-THEME-01** — Offer Black/Blue dark choices and preserve selected palette after minimize/restore. **AC:** existing Theme preference compatibility, opaque explicit dark backgrounds, fresh/nested windows and restoration, Light/System/high-contrast transitions, unit/native-HWND/render checks. **State:** VERIFIED_LOCAL / OWNER_REVIEW_PENDING — same review; source 19a360a, 1071 unit PASS, 10 palette/8 existing theme captures and native backdrop checks PASS. Same-source local installer/ZIP, eight extracted-file hashes and packaged WPF/JSON/runtime/source diagnostics PASS. Original owner-process restore defect/physical variants UNVERIFIED; System Mica inactive color remains Windows policy.

## Latest local build — 2026-11-06

- [x] **BUILD-LOCAL-01** — Build the latest committed source locally at the owner's request. **AC:** frozen source, full unit regression, same-source self-contained installer/portable ZIP, pinned compiler checks, extracted-file identities and packaged WPF/JSON/source/runtime diagnostics; record artifacts/limits/handoff. **State:** VERIFIED_LOCAL_PACKAGES — source 26a39601102439a7819fb7ccf6ad23359465ca91; 1063 unit PASS, compiler/ZIP/package checks PASS. Artifacts under `out/LatestLocal-26a3960/Packages`; version remains 1.1.7 Preview. No installation, live-network check, push/publication or phase acceptance.

## Local Ethernet access configuration — 2026-11-06

- [x] **LAN-01** — Verify existing static/Link-Local access paths and prepare a private local project with no Ethernet default gateway. **AC:** device versus computer addresses clarified, device /24 masks confirmed, explicit null gateways and preserved-DNS intent, actual application parser/round trip, focused fake-boundary regressions and handoff. **State:** VERIFIED_LOCAL_CONFIGURATION — source 667531f; 120 focused tests PASS, application parser/round trip PASS; ignored local artifact `out/DeviceAccess/ethernet-access.avnet.json` contains two saved static profiles and three device links. Link-Local remains a separate manual tool, not a saved profile. Suggested host availability/native reachability UNVERIFIED. No product/schema/phase/publication change; ADR-066.

## Integrated terminal / unified network workspace — 2026-11-04

[Proposed scope, dependencies and acceptance matrix](docs/spec/TERMINAL_IMPLEMENTATION_PLAN.md), [source research](docs/architecture/TERMINAL_RESEARCH.md). ADR-064 authorizes planning only; Phase 07 AWAITING_REVIEW and the original 49 numbered task IDs remain unchanged. Future checkpoints below are proposals, not implementation authorization.

- [x] **TERM-00** — Prepare a reviewable integrated-terminal plan informed by the current code and Tabby. **AC:** verified source references, unified-workspace scope, alternatives, security/lifecycle/data/delivery contract, ordered tasks and verification, independent bounded review, planning checks and handoff. **State:** PLAN_PREPARED / OWNER_REVIEW_PENDING — baseline b3b9b4d; one independent review/three P2 contract gaps reconciled; 1127 planning links/12 tooling/whitespace PASS. Containing commit: `git log -1 --format=%H -- docs/spec/TERMINAL_IMPLEMENTATION_PLAN.md`; product/schema/dependencies unchanged. Completes preparation only, not plan acceptance or implementation.
- [ ] **TERM-01** — Isolated renderer/transport feasibility and go/no-go. **State:** PROPOSED / NOT_STARTED; owner review first. Prove offline packaging, supported public SSH source-bind/trust/auth/cancel APIs, pinned dependencies, resource/focus baseline and Runtime size/support cost.
- [ ] **TERM-02** — Core sessions and secure renderer/bridge. **State:** PROPOSED / NOT_STARTED; fake-stream lifecycle, ACK/backpressure, limits, malicious output/messages, crash and cleanup acceptance.
- [ ] **TERM-03** — Raw TCP Quick Connect. **State:** PROPOSED / NOT_STARTED; text/HEX/line-ending semantics, partial IO, source identity and no fallback.
- [ ] **TERM-04** — Serial/COM Quick Connect. **State:** PROPOSED / NOT_STARTED; explicit port/settings, busy/unplug/flow control/overrun and disposal; no hardware action implied.
- [ ] **TERM-05** — SSH-2, local host trust and session-only manual auth. **State:** PROPOSED / NOT_STARTED; before-auth key verification, same-IP project isolation, corruption/conflicts, cancellation and source-bind proof.
- [ ] **TERM-06** — Telnet Quick Connect. **State:** PROPOSED / NOT_STARTED; incremental IAC/negotiation tests and explicit unencrypted warning; no silent Raw fallback.
- [ ] **TERM-07** — Review v3 and implement saved connections only after contract acceptance. **State:** PROPOSED / NOT_STARTED; terminal-only records, v1/v2 preservation/create-new transition, references/password consent/atomic-save regressions.
- [ ] **TERM-08** — Product entry points and tray/apply/update lifecycle integration. **State:** PROPOSED / NOT_STARTED; no implicit IO, immutable session context, all mutation-entry/race and close/exit/update checks.
- [ ] **TERM-09** — Safe regressions and separately authorized native acceptance. **State:** PROPOSED / NOT_STARTED; unit/build/tooling/WPF/security plus isolated network/COM/packet capture/Narrator/DPI with explicit authorization.
- [ ] **TERM-10** — Same-source offline installer/ZIP and release readiness. **State:** PROPOSED / NOT_STARTED; clean-client runtime/install/upgrade/retention/hash/notices evidence; publication remains separately authorized.

## Latest Preview corrected-package publication — 2026-11-04

- [x] **REL-10** — Push completed main and replace the latest 1.1.7 Preview packages/body/source at the owner's request. **AC:** verified original backup; exact-source local/hosted checks; guarded v1.1.7-only tag/four-asset/body replacement; public hashes/CI bytes/EXE; older releases/tags preserved; redownload notice. **State:** VERIFIED_PUBLISHED / ADR-063 — source bd311e3, workflow 41846691919 SUCCESS, 1017 local/hosted unit/12 tooling/192 WPF captures and all required hosted package gates PASS. Four public files independently verified; five older releases/tags unchanged. [Review](docs/testing/RELEASE_1.1.7_REUPLOAD_REVIEW.md), [structured evidence](docs/testing/evidence/republished-v1.1.7.json). No phase/native/production-trust advancement.

## Adjacent confirmation audit — 2026-11-04

- [x] **SWITCH-AUDIT-02** — Find additional practical confirmation/apply/result failures after SWITCH-08 without changing product behavior. **State:** FINDINGS_RECORDED — audited clean main 97e95cf; **6 isolated observed-behavior checks PASS**, comprising five defect cases across four new groups plus one successful control. [Report and reproducible source/project](docs/testing/CONFIRMATION_EDGE_AUDIT_2026-11-04.md). Audit only; normal unit/WPF suites not rerun, no native networking or phase advancement.
- [x] **SWITCH-09** — Preserve a known no-change expiry result during preflight/journal/elevation entry. **State:** VERIFIED_LOCAL / OWNER_REVIEW_PENDING — source 59cce74, post-read/post-journal checks plus typed validated expiry, accurate no-command result and new independent consent; journal-entry/write/final-warning and conservative unknown exception coverage. [Evidence for all four corrections](docs/testing/CONFIRMATION_EDGE_FIX_REVIEW.md): 1017 full unit PASS, 20 result + 44 compact + 128 existing WPF captures/0 bindings; frozen portable source/runtime/WPF/JSON diagnostic and eight extracted ZIP-file hashes PASS, native/owner acceptance pending.
- [x] **SWITCH-10** — Preserve distinct expiry feedback while waiting for UAC, before the first elevated command. **State:** VERIFIED_LOCAL / OWNER_REVIEW_PENDING — strict Failed/false/Expired worker reply and new explicit review; post-command expiry stays partial and never automatically retries. Request TTL/identity and negative controls retained; same evidence as SWITCH-09, native UAC NOT RUN.
- [x] **SWITCH-11** — Distinguish permanent worker-exit inhibition from transient active/update locks. **State:** VERIFIED_LOCAL / OWNER_REVIEW_PENDING — WorkerInhibited/OperationActive/UpdatePending and first-failure WorkerActive guidance; lock stays latched, no reset/kill/restart operation. Confirmed old-worker exit remains a restart prerequisite; same evidence as SWITCH-09.
- [x] **SWITCH-12** — Separate browser-only failure guidance from uncertain network mutation. **State:** VERIFIED_LOCAL / OWNER_REVIEW_PENDING — verified-network/Open-only copy preserved without partial-change warning; independent journal warning and actual partial/unknown warnings retained. Same evidence as SWITCH-09; real browser/native acceptance pending.

## Compact apply confirmation and field refusal — 2026-11-04

- [x] **UI-APPLY-01** — Simplify the pictured local apply confirmation to adapter/IP/mask/gateway/DNS, explicit Apply/Cancel and optional technical details. **State:** VERIFIED_LOCAL — source bd6c2f3, 995 full unit PASS, 32 focused + 128 existing WPF captures/0 binding errors; initial Cancel focus, opening Enter/Escape refusal, explicit Apply, offline/conflict/history warnings and unchanged mutation gates verified with fake boundaries. Exact-source portable source/runtime/WPF/JSON diagnostic and all 8 extracted ZIP-file hashes PASS. [Evidence and local artifact](docs/testing/APPLY_CONFIRMATION_REVIEW.md). Owner/native acceptance pending; no phase advancement.
- [x] **SWITCH-08** — Diagnose and handle the owner's pre-mutation refusal after confirming an offline static profile. **State:** VERIFIED_LOCAL / OWNER_REVIEW_PENDING — source b3f6f30; read-only inspection of the still-running app established Rejected / Expired / MayHaveChanged=false, all three operation-barrier flags zero. Expired consent now reads a fresh snapshot and requires a new explicit confirmation; other failures never automatically retry. Two pre-fix regressions failed as expected; **1001 full unit PASS, 44 focused + 128 existing WPF captures/0 bindings**. Exact-source local portable/runtime/source/WPF/JSON diagnostic and eight extracted ZIP-file hashes PASS. [Root-cause/evidence and local candidate](docs/testing/APPLY_CONFIRMATION_REVIEW.md). Two-minute identity/pre-state/UAC/journal/worker/verification controls retained. Native/owner acceptance pending, no real mutation or phase advancement; historical UNVERIFIED findings are superseded only for this observed refusal code.

## GitHub 1.1.7 Preview — 2026-11-04

- [x] **REL-09** — Publish owner-requested 1.1.7 Preview through the existing release workflow. **AC:** final-source unit/tooling/build, unchanged-product WPF evidence, exact-source hosted installer/ZIP/runtime/install/retention checks, independent public download/tag/body/source/hash/CI-byte validation and old-release preservation. **State:** VERIFIED_PUBLISHED — source 23f2d3a, workflow 41769507274 SUCCESS; 977 local/hosted unit/12 tooling and package/runtime/install/retention gates PASS; four public assets/digests/source/tag/notes/CI bytes/EXE independently verified, five old releases/tags preserved. [Release review and limits](docs/testing/RELEASE_1.1.7_REVIEW.md). No local install/migration/live networking, production updater trust, phase acceptance or Phase 08.

## Discard confirmation and local 1.1.7 — 2026-11-04

- [x] **UI-DISCARD-01** — Replace the pictured classic discard dialog with the existing Fluent style; preserve safe cancellation/drafts, nested owner/focus and explicit discard; commit/push main and build local 1.1.7 at the owner's request. **State:** VERIFIED_LOCAL_AND_PUSHED — source ca7d475, 977 unit PASS, builds 0 warnings/errors; 4 new + 52 device + 128 existing WPF captures/0 binding errors. Exact-source self-contained installer/ZIP, source/runtime/WPF/JSON diagnostic and 8 extracted ZIP-file hashes verified. [Evidence, paths and limits](docs/testing/PROJECT_DISCARD_REVIEW.md). No installation/live network/public Release or phase advancement; owner/native review remains pending.

## Device interface usability — 2026-11-02

- [x] **UI-DEVICE-01** — Implement the owner's approved Add/Edit modal and many-device selected-card concepts. **AC:** detached Cancel/validation/owner-exit safety, essential name/URL plus optional profile/password/details, multiple-device search/group/selection/deletion, explicit Open/Apply & Open and project-file-save semantics; preserve v1/v2/password/network contracts and verify both themes/minimum sizes. **State:** VERIFIED_LOCAL / OWNER_NATIVE_REVIEW_PENDING — 977 combined unit PASS, Release builds 0 warnings/errors, 52 focused + 128 existing WPF captures/0 binding errors; exact f39f341 self-contained portable/source/runtime/8 ZIP-file hashes verified. [Contract/targets](docs/spec/DEVICE_INTERFACE_UX_CONTRACT.md), [actual renders and retained failures](docs/testing/DEVICE_INTERFACE_UX_REVIEW.md). No real network/clipboard/browser/install/private-data migration, push/public release or phase advancement.


## Responsiveness follow-up — 2026-11-02

- [x] **PERF-AUDIT-01** — Search application startup, windows, reads/writes, wait calls, styles and close paths for similar readiness/UI defects. **Verified:** source inventory and ranked findings in [review](docs/testing/UI_RESPONSIVENESS_REVIEW.md); measured native/PowerShell comparison, other durations explicitly UNVERIFIED. No claim of exhaustive native acceptance.
- [ ] **NT-PERF-01** — Remove full inventory from Network tests readiness and fix disabled preset styling. **State:** EVIDENCE_RECORDED — native 49.7–76.4 ms versus 5114.6 ms PowerShell; 969 full unit PASS (23 new), 16 focused + 64 repeat existing WPF captures/0 binding errors; retained initial focus failure, owner/native acceptance separate. [Contract](docs/spec/PHASE07_IMPLEMENTATION_CONTRACT.md), [review](docs/testing/UI_RESPONSIVENESS_REVIEW.md).
- [ ] **PERF-02** — Main startup/Refresh: worker-owned reads, safe dispatcher publication and refresh deduplication; preserve profile/history/draft/apply semantics. **State:** OPEN, source-confirmed synchronous path, duration UNVERIFIED.
- [ ] **PERF-03** — Scanner settings: coalesce per-character writes with orderly flush and preserved atomic/revision/backup/error policy. **State:** OPEN, source-confirmed per-change storage transaction, duration UNVERIFIED.
- [ ] **PERF-04** — Apply/Link-Local: fast initial identity catalogue without deferring strict mutation preparation/verification. **State:** OPEN, PowerShell readiness dependency identified, timing UNVERIFIED.
- [ ] **PERF-05** — Project/legacy import-export/CSV: asynchronous owned file operations preserving validation, drafts, overwrite consent and revisions. **State:** OPEN, synchronous commands identified, slow-file timing UNVERIFIED.
- [ ] **PERF-06** — Storage startup: responsive preparation/consent/recovery while retaining verified root selection and migration safety. **State:** OPEN, synchronous pre-window inventory identified; no migration policy change.
- [ ] **PERF-07** — Measure/coalesce small settings/layout work without breaking external-revision protection. **State:** OPEN, repeated UI file reads/writes identified; actual duration UNVERIFIED.
- [ ] **PERF-08** — Reproduce the owner's Network tests caption→main-hide sequence on the actual Portable. **State:** OPEN / cause UNVERIFIED; owner confirms tray remains. Safe native-caption fixtures keep main visible. Real input was unavailable for the hidden window; owner stopped Computer Use with Escape. Do not claim fixed or change tray behavior speculatively.

The fixed nine-phase order and earlier acceptance/live-network/publication gates remain. Findings outside Phase 07 are recorded for scoped follow-ups, not silently implemented here.

## Field profile-switching correction — 2026-11-02

- [x] **SWITCH-03** — Permit ordinary IPv4/DHCP configuration with an unplugged cable; verify stored policy separately and prevent offline Apply & Open. **State:** IMPLEMENTED_LOCAL / FOCUSED_CHECKS_PASS — exact de02b22 source, 946 unit/23 observer fixtures per shell/28 focused renders and package/source/8 ZIP-file hashes PASS. Existing 128-render working-tree run passed; frozen full focus runs NOT PASS with competing UI harnesses (recorded), serial focus recheck/native/owner acceptance UNVERIFIED. [Contract, exact evidence and four OPEN adjacent findings](docs/testing/PROFILE_SWITCHING_AUDIT_2026-11-02.md). No native mutation, push/release or phase acceptance.
- [x] **SWITCH-AUDIT-01** — Review adjacent profile/apply/recovery refusals and messaging after the owner's field reports. **State:** FINDINGS_RECORDED — 8 isolated reproductions confirm SWITCH-04–07; [report and preserved reproduction source](docs/testing/PROFILE_SWITCHING_AUDIT_2026-11-02.md). Detection completed, repairs remain separate; native behavior not certified.
- [x] **SWITCH-04** — Allow a classified manual Link-Local source to switch directly to an ordinary static saved profile. **State:** VERIFIED_LOCAL / OWNER_NATIVE_REVIEW_PENDING — ADR-065, source 27470df; direct typed request/real worker algorithm with fake commands, exact temporary-journal original and explicit recovery/DNS/no-intermediate-DHCP checks. Unknown/unrestorable/custom/changed/cancelled states still block. [Evidence and older-reader compatibility](docs/testing/PROFILE_FOLLOWUP_REVIEW.md).
- [x] **SWITCH-05** — Align local Add/Edit semantic validation with typed apply: mask, host/subnet, gateway and DNS relationships. **State:** VERIFIED_LOCAL / OWNER_NATIVE_REVIEW_PENDING — source 27470df; actual typed intent validity, shared host/subnet feedback, cross-field WPF errors, retained editable originals and no validation-time writes. 1063 full unit/36 focused/128 serial existing WPF and local portable checks PASS; prior failures retained in the same review.
- [x] **SWITCH-06** — Validate primary/secondary DNS in main manual settings before enabling Apply. **State:** VERIFIED_LOCAL / OWNER_NATIVE_REVIEW_PENDING — source 27470df; malformed/duplicate/secondary-only DNS disables Apply and identifies fields, both dependencies/validity refresh, DHCP ignores static drafts. Existing empty-DNS preservation contract retained; same unit/WPF/package evidence.
- [x] **SWITCH-07** — Keep final-journal warnings visible after connected recovery in the project apply window. **State:** VERIFIED_LOCAL / OWNER_NATIVE_REVIEW_PENDING — source 27470df; append once after final outcome text, six connected/offline/no-lease × final-write-success/failure cases and rendered minimum recovery warning PASS. Original snapshots preserved; same review records native/owner/phase limits.

- [x] **SWITCH-02** — Complete the field correction for ordinary connected DHCP/APIPA or no-address → static profile with gateway and empty DNS; retain original policy/history and explicit DHCP-without-lease result without opening a browser. **State:** VERIFIED_LOCAL — exact source e299418, 922 unit PASS, 20 observer fixtures per shell/148 renders PASS, builds 0 warnings/errors; new self-contained portable source/runtime/WPF/JSON diagnostic and 8 ZIP-file hashes verified. [Contract/evidence and prior-source red reproduction](docs/testing/APIPA_PROFILE_SWITCHING_REVIEW.md). Native apply/UAC/recovery and owner acceptance UNVERIFIED; no real settings/profile edits, push/release or phase advancement.

- [x] **SWITCH-01** — Fix ordinary Windows adapter observation and empty-DNS/profile transitions after the owner's failure report. **AC:** reproduce empty persistent-store/null route protocol/empty policy-container defects; source-only duplicate/APIPA handling; reviewed DNS preservation/known-empty recovery; strict target verification, journal/consent/identity, fake-worker negative coverage, full unit/WPF/tooling checks and local portable artifact. **State:** VERIFIED_LOCAL — source e3315a2, 902 unit/18 observer fixtures per shell/12 tooling PASS, builds 0 warnings/errors, 128 existing + 12 focused WPF captures/0 binding errors; self-contained portable diagnostic/source/8 ZIP-file hashes verified. [Evidence/compatibility and retained failures](docs/testing/PROFILE_SWITCHING_REVIEW.md). Native apply/UAC/recovery and owner acceptance remain UNVERIFIED; no push/release or phase acceptance.

## Release-note overhaul — 2026-11-02

- [x] **DOC-04** — Audit and prepare standardized descriptions for every published release, with a reusable template and review packet. **AC:** current API inventory/full originals, per-version verified features/limits/history, actual assets/checksums, all included links/media/rendering, second editorial pass and protected-source/live-release preservation; stop before external publication. **State:** VALIDATED_DRAFTS / OWNER_REVIEW_PENDING — five drafts (1.1.1/1.1.2/1.1.3/1.1.5/1.1.6), 60 URLs/20 asset links/10 GFM viewport checks PASS; [report and pending approval/publication checklist](docs/testing/RELEASE_NOTES_OVERHAUL_REVIEW.md), [template](templates/RELEASE_NOTES.md). Existing live descriptions and 1.1.4 unchanged. Issues/Discussions disabled; no settings changed. This checkbox completes preparation only, not publication or Phase 07 acceptance.

## Combined new Preview — REL-08, 2026-11-02

- [x] **REL-08** — Wait for updater/password/DATA-01 sessions, review the completed combined source and publish a new Preview. **AC:** complete regression/build/tooling/WPF checks, same-source installer/ZIP, disposable hosted runtime/install/reinstall/uninstall/data-retention gates, exact source/tag/assets/download checks and handoff; retain old releases and phase/native limits. **State:** VERIFIED_PUBLISHED — [1.1.6 Preview](https://github.com/Elguajo/AV-Network-Toolkit/releases/tag/v1.1.6), exact source 5bf8ece, [workflow 41393820449](https://github.com/Elguajo/AV-Network-Toolkit/actions/runs/41393820449) SUCCESS; 887 local/hosted unit, 12 tooling and all package gates PASS. 286 WPF captures/0 binding errors on identical product code; public API/tag/checksums/CI bytes/downloaded EXE and previous releases verified. Corrected one stale UI hint and two harness defects without weakening checks. [Evidence and retained failures](docs/testing/RELEASE_1.1.6_REVIEW.md), [notes](docs/releases/v1.1.6.md). Production update trust/native/owner/phase acceptance remain separate; updates manual.

## Project/device opening invariant review — 2026-11-02

- [x] **OPEN-01** — Verify catalogue/device opening never applies network settings and explicit Apply & Open retains identity/consent/apply/observation/browser gates. **State:** VERIFIED_SAFE_ONLY at a75a3ac — no product defect or code change needed; 237 focused / 744 full unit PASS, 128 WPF captures / 0 binding errors, solution/harness builds 0 warnings/errors. [Evidence, main-versus-detached selection distinction and limits](docs/testing/OPENING_NETWORK_INVARIANT_REVIEW.md). No native acceptance, phase completion, DATA-01/Phase 08, updater or publication change.

## Application update investigation — 2026-11-02

- [x] **UPD-01** — Inspect current packaging, release identity, data preservation and exit lifecycle; prepare a minimal update proposal with source-integrity/Preview/consent/portable policy and acceptance checks. **State:** INVESTIGATION_RECORDED — clean main at 05cac3b, public v1.1.5 release/tag independently read as 9e06c48, official API/installer/crypto documentation consulted. [Proposal/evidence](docs/spec/APPLICATION_UPDATE_PROPOSAL.md). No updater implementation or native test claimed.
- [x] **UPD-02** — Resolve source-authenticity and portable update strategy; adopt the approved bounded implementation contract. **State:** OWNER_DECISIONS_RECORDED — owner selected signed manifests and fresh portable folders retaining the old copy. [Contract](docs/spec/APPLICATION_UPDATE_PROPOSAL.md). No production keys/secrets/push/release/install permission implied.
- [x] **UPD-03** — Implement and locally verify the selected application update flow. **State:** LOCAL_CHECKS_PASS / NOT_RELEASE_READY — 44 updater + 744 baseline = 788 isolated unit PASS; 20 focused/52 existing WPF captures, signing-tool and packaged public-key diagnostics PASS. [Evidence and limits](docs/testing/APPLICATION_UPDATE_REVIEW.md). Missing production trust fails closed; installer handoff/UAC is UNVERIFIED. Concurrent password/DATA-01 code excluded; no phase advancement.
- [ ] **UPD-04** — Prepare operational trust and native update acceptance before distribution. **State:** NOT_STARTED / SEPARATE_AUTHORIZATION_REQUIRED — concrete production-key custody/recovery and public-key bootstrap, signing/upload integration, isolated supported-Windows cross-source upgrade/UAC/second-instance/locking/data-retention evidence; then exact-source release gates and publication only if requested. Current v1.1.5 remains manual; no native outcome inferred from UPD-03.

## Owner-requested 1.1.5 re-upload — 2026-11-01

- [x] **REL-07** — Re-upload 1.1.5 with the completed tunnel notification fix. **AC:** verified original release backup, ordinary main commits/push, exact-source unit/tooling/build/package/runtime/install gates, guarded v1.1.5 tag/four-asset replacement and independent public-download verification; other releases unchanged. **State:** VERIFIED_PUBLISHED — ADR-052; source 9e06c48, workflow 41339102871 SUCCESS, local/hosted 744 unit/12 tooling and package gates PASS, four public API digests/manifest/checksums/CI bytes/downloaded EXE verified. Only owner-selected v1.1.5 tag/assets replaced; other releases unchanged. [Evidence](docs/testing/RELEASE_1.1.5_REUPLOAD_REVIEW.md).

## Tunnel notification correction — 2026-11-01

- [x] **NOTIFY-02** — Prepare a local corrected executable after the owner reported continuing Teredo Connection lost messages. **AC:** exact NOTIFY-01 source in a self-contained local EXE/ZIP, focused monitor regression and payload/ZIP diagnostics verified, explicit launch handoff without installing or publishing. **State:** VERIFIED_LOCAL — source c580604, 8 focused PASS, both package diagnostics PASS and 8 ZIP files hash-identical. [Evidence](docs/testing/TUNNEL_NOTIFICATION_REVIEW.md#local-corrected-build-after-continuing-notifications). Published 1.1.5 and installed files unchanged.

- [x] **NOTIFY-01** — Exclude tunnel lifecycle changes from tray connection notifications. **AC:** repeated Teredo/renamed-tunnel transitions stay silent; loopback exclusion and Ethernet/Wi-Fi/ordinary virtual up/down/IP notifications remain; fake-only regression reproduction and validation. **State:** VERIFIED_LOCAL — 8 focused / 744 full unit PASS, Release build 0 warnings/errors; removing only the tunnel exclusion reproduces 3 failures. [Evidence](docs/testing/TUNNEL_NOTIFICATION_REVIEW.md). Published 1.1.5 unchanged; native/phase gates remain.

## Release-note editorial follow-up — 2026-11-01

- [x] **DOC-03** — Present the latest published release as reader-oriented release notes. **AC:** outcome-led highlights, accurate changes relative to prior published version, package links/update instructions, preserved compatibility/data/recovery/Preview limits and observed verification; published body matches tracked notes without changing source/tag/assets. **State:** VERIFIED — [1.1.5 notes](docs/releases/v1.1.5.md) updated on GitHub, all four assets and exact tag source unchanged, local wide/narrow preview and documentation gates PASS. Earlier release notes and application behavior unchanged.

## Current publication — ADR-051, 2026-11-01

- [x] **REL-06** — Publish current navigation/layout/activity work as 1.1.5 Preview. **AC:** scoped commits and ordinary main push, exact-source build/unit/planning and disposable package/runtime/install/reinstall/uninstall gates, same-source installer/ZIP/checksums/manifest, independent public asset/source verification and accurate known limits. **State:** VERIFIED — [release](https://github.com/Elguajo/AV-Network-Toolkit/releases/tag/v1.1.5), source 2b78f67, [CI 41333770039](https://github.com/Elguajo/AV-Network-Toolkit/actions/runs/41333770039) PASS; 736 hosted/local unit, 12 tooling, 162 local WPF captures and all hosted package gates PASS. Public assets/tag/source/digests/checksums/CI bytes and downloaded EXE verified; older releases/local 1.1.4 retained. [Evidence](docs/testing/RELEASE_1.1.5_REVIEW.md). Native/DPI/phase acceptance remains separate.

## Navigation follow-up — ADR-050, 2026-11-01

- [x] **UI-PREF-01** — Remember main-window/sidebar layout across starts. **AC:** reviewed additive private versioned preference, atomic preservation/compatibility/conflict/retry, normal/max/min/tray/offscreen restoration without touching profiles. **State:** VERIFIED_LOCAL at 2356dec; 13 new storage/geometry unit cases and actual WPF restart/placement checks PASS. [Contract](docs/spec/NAVIGATION_FOLLOWUP_CONTRACT.md), [evidence](docs/testing/NAVIGATION_FOLLOWUP_REVIEW.md).
- [x] **UI-ACTIVITY-01** — Indicate actual tests/mDNS activity on the rail. **AC:** accessible marks, inline/peer aggregation, cancellation drain, mDNS start/stop/close, no automatic traffic and subscription cleanup. **State:** VERIFIED_LOCAL at 2356dec; fake-lifecycle/overlap/late-echo checks and Light/Dark captures PASS. [Evidence and limits](docs/testing/NAVIGATION_FOLLOWUP_REVIEW.md).
- [ ] **UI-DPI-01** — Verify actual 150%/200% and mixed-monitor interaction. **AC:** native HWND/WPF/monitor DPI agreement, work-area bounds and keyboard/resize/tray behavior on real target scales. **State:** PARTIALLY_VERIFIED — PerMonitorV2/96 DPI native agreement, monitor-relative 96/144/192 geometry and layout simulations PASS; actual 150%/200%/mixed-DPI transfer NOT RUN (one physical 2560x1080/96-DPI display). No global display changes. [Evidence](docs/testing/NAVIGATION_FOLLOWUP_REVIEW.md). Phase 07 and publication gates unchanged.

## Adapter-list options placement — 2026-11-01

- [x] **UI-ADAPTER-OPTIONS-01** — Move Show all adapters into the list header's More menu. **AC:** compact header, named keyboard-accessible menu/checkable item, existing filtering/drafts/selection behavior and refresh preserved; Light/Dark normal/minimum checks. **State:** VERIFIED_LOCAL — Release build 0 warnings/errors, 25 focused unit PASS, 20 focused + 128 full WPF captures/0 binding errors. [Review](docs/testing/ADAPTER_OPTIONS_REVIEW.md). Packages and Phase 07 acceptance unchanged.

## Profile-source placement — 2026-11-01

- [x] **UI-SOURCE-01** — Separate the profile-source selector from the saved-profile heading. **AC:** visibly labelled source row in both scopes; existing stores/actions/style preserved; Light/Dark normal/minimum renders, keyboard/source round trip and regression checks. **State:** VERIFIED_LOCAL — 44 focused + 128 full WPF captures/0 binding errors, 723 unit PASS, build 0 warnings/errors. [Evidence and retained failures](docs/testing/PROFILE_SOURCE_REVIEW.md). Concurrent navigation changes independent; packages unchanged, Phase 07 AWAITING_REVIEW.

## Local application for owner testing — 2026-11-01

- [x] **BUILD-01** — Bump to 1.1.4 and provide current self-contained application for owner manual testing. **AC:** synchronized version metadata/notes, pinned committed source, Release build/unit/planning checks, both local packages and extracted payload identity/WPF/JSON/self-test rejection evidence, exact executable path. **State:** VERIFIED_LOCAL — source 629c2ae, Release build 0 warnings/errors, 723 unit PASS, both packages generated, source/runtime/version and 8 extracted payload hashes plus positive/negative package checks PASS; [local review and EXE path](docs/testing/LOCAL_PREVIEW_1.1.4_REVIEW.md). No GitHub publication, installation, agent live-network test or phase advancement.

## Diagnostic hide smoke investigation — 2026-11-01

- [x] **DOC-R01** — Reproduce and resolve intermittent diagnostic hide/cancellation smoke failure. **AC:** Causal ordering evidence, deterministic main/separate-window cancellation checks, late-echo completion/no restart, negative controls with each actual handler removed, relevant regression results. **State:** VERIFIED — test synchronization defect; no product change. [Review and limits](docs/testing/DIAGNOSTIC_HIDE_REVIEW.md). Historical OPEN mentions below and in release evidence are superseded for this issue only. Owner performs manual acceptance; Phase 07 remains AWAITING_REVIEW, no live-network/publication/Phase 08 action.

## README product documentation — 2026-11-01

- [x] **DOC-02** — Rewrite the README as a product entry point with an actionable user guide. **AC:** clear AV use case, download choice/quick start, factual feature matrix, retained seven-image gallery, discoverable documentation/contribution links, existing compatibility/security/recovery/Preview limits retained. **State:** VERIFIED — local Markdig/browser preview checked at 1280x1000 and 390x844, images/anchors/tables checked; planning/schema/links and 12 tooling tests PASS. [User guide](docs/USER_GUIDE.md). Documentation only; source/release publication and Phase 07 acceptance unchanged.

## Tray menu placement — 2026-11-01

- [x] **UI-TRAY-01** — Open the tray menu above the clicked icon rather than at the primary screen corner. **AC:** capture click location, use its monitor, convert pixels/DIPs, clamp edges, preserve menu actions/style. **State:** VERIFIED locally — 9 focused unit PASS, 6 Light/Dark HWND-placement/action captures PASS/0 binding errors, 723 full unit PASS on the combined tree. [Evidence and native limits](docs/testing/TRAY_PLACEMENT_REVIEW.md). Phase 07 AWAITING_REVIEW; installed app/release unchanged.

## Adapter list filtering — 2026-11-01

- [x] **ADAPTER-LIST-01** — Hide confirmed system filters/idle built-in WAN/debug plumbing from the main/tray list by default, with Show all. **AC:** preserve working/virtual/disconnected/unknown interfaces, stored data and drafts; hiding/removing a selected target clears selection; no OS mutation/probes; regression and Light/Dark normal/minimum captures. **State:** VERIFIED locally — 714 scoped / 723 final combined unit PASS, 12 focused + 128 existing WPF captures/0 binding errors, focused repeat at actual 760x520 minimum PASS; read-only production enumeration 24 total/17 hidden/7 visible. [Evidence and limits](docs/testing/ADAPTER_VISIBILITY_REVIEW.md). Phase 07 AWAITING_REVIEW; no system removal/publication/native acceptance.

## Left navigation planning — 2026-11-01

- [x] **UI-NAV-01** — Add an icon rail and collapsible, resizable adapter sidebar. **AC:** [Brief](docs/spec/LEFT_NAVIGATION_BRIEF.md), [research/component contract](docs/spec/LEFT_NAVIGATION_RESEARCH.md) and ADR-049 hover-reveal refinement. **State:** VERIFIED_LOCAL / OWNER_REVIEW_PENDING — source 7d62a26, Release builds 0 warnings/errors, 723 unit PASS, 26 focused + 128 workspace + 20 adapter + 64 diagnostic WPF captures PASS/0 binding errors. Real hover, native caption behavior, automation/focus/tab order, resize/draft/scroll/operation preservation checked. [Evidence and limits](docs/testing/LEFT_NAVIGATION_REVIEW.md). Width is window-local; actual mixed-DPI/Narrator/native/phase acceptance remains separate. No package/publication/Phase 08 change.

## Current publication — ADR-048, 2026-11-01

- [x] **REL-05** — Commit/push all completed current project changes in scoped commits and publish the new Preview. **AC:** Preserve topical commits and old tags/assets; include audit/theme/tray/adapter fixes in one exact source, synchronized version/docs, full build/unit/planning and disposable Windows package workflow PASS, independently verified published source/tag/checksum/payload. **State:** VERIFIED — final [v1.1.3 Preview](https://github.com/Elguajo/AV-Network-Toolkit/releases/tag/v1.1.3), source 2847ff6, [CI 41300112524](https://github.com/Elguajo/AV-Network-Toolkit/actions/runs/41300112524): 723 unit/12 tooling PASS, build 0 warnings/errors, all hosted package gates PASS; local 146 WPF captures PASS, downloaded packages/EXE verified. Both prior releases preserved, caches excluded. [Full evidence](docs/testing/RELEASE_2026-11-01_REVIEW.md). Phase/native/clean-client acceptance and DOC-R01/other known issues remain open.

## Window appearance follow-up — 2026-11-01

- [x] **UI-THEME-01** — Fix light controls/text on a dark window background. **AC:** Existing/new and nested windows agree with Light/Dark, opaque fallback resets, native HWND agreement is checked separately from composited captures. **State:** VERIFIED locally — causal red control fails with the old ownership filter; fixed transitions PASS, 8 focused/128 existing/8 audit captures PASS, 687 unit PASS. [Evidence and limits](docs/testing/WINDOW_THEME_REVIEW.md). DOC-R01 diagnostics hide/cancellation still FAIL; no phase/native acceptance or published binary update.

## Audit remediation — ADR-047, 2026-11-01

Owner requested “Исправь все что нашел” and delegated the complex-state design choice. [Contract](docs/spec/AUDIT_FIXES_CONTRACT.md), [review](docs/testing/AUDIT_FIXES_REVIEW.md). A26-01–08 are LOCALLY_VERIFIED: atomic preservation/backup/conflict handling, independent paged recovery, typed local Apply/Revert with DNS snapshots, retired generic worker, failed-save draft retention, migration retry, shared tray DNS matching and .NET 10 migration. Release build 0 warnings/errors, 687 full unit PASS, 8 focused + 128 existing + 64 diagnostic WPF captures/0 binding errors. Package/final documentation evidence follows in STATUS. Native/owner acceptance pending; these are separate follow-up IDs, not completion of any of the 49 phase tasks. Phase 07 remains AWAITING_REVIEW, DATA-01/Phase 08 unchanged. Historical DOC-R01/UX-R01/P05-R01 remain open.

## README screenshot gallery — 2026-11-01

- [x] **DOC-01** — Add current application screenshots to README. **AC:** Actual WPF captures with synthetic fixtures, main overview and captioned feature gallery, Light/Dark examples, image provenance and valid local links. **State:** VERIFIED — seven unchanged PNG captures visually inspected; [provenance and observed harness limitation](docs/screenshots/readme/README.md). Documentation-only; Phase 07 remains AWAITING_REVIEW. Separate DOC-R01 diagnostic hide/cancellation assertion failed during capture; no product fix or native acceptance claimed.

## Repository audit / research — 2026-11-01

[A26-01–08 findings and proposed sequence](docs/testing/REPOSITORY_AUDIT_2026-11-01.md) recorded from current source and 9 isolated audit scenarios. Findings remain OPEN; no repair scope, roadmap reprioritization, runtime/storage/auth migration or new phase was approved by the audit request. Existing phase IDs/checkboxes and REL-02 native acceptance are unchanged. Prioritize owner review of data preservation/recovery availability and .NET 8 servicing before stable acceptance.

## Product mark — ADR-044, 2026-11-01

- [x] **BRAND-01** — Use the owner's supplied logo and convert it to the Windows application icon. **Verified:** original transparent PNG retained, 10 ICO sizes, existing EXE/window/title-bar/tray/installer bindings retained; Release build, 681 unit PASS and 128 WPF captures/0 binding errors. [Evidence and limits](docs/testing/BRANDING_REVIEW.md). Phase 07 remains AWAITING_REVIEW; no new package/publication/native acceptance claim.

## Network-test presets — ADR-041, 2026-11-01

Separate follow-up ID; preserve the existing 49 phase task IDs/order.

- [ ] **NT-01** — Implement the approved expanding Network tests section and ready-made diagnostic presets. **AC:** [contract](docs/spec/NETWORK_TEST_PRESETS_CONTRACT.md): explicit source/run, Ping four/continuous/single, one TCP port, descriptions, Stop/close, bounded results and independent peers; fake-boundary tests and actual Light/Dark normal/minimum WPF evidence. **State:** EVIDENCE_RECORDED — 681 full unit PASS, 50 added cases, Release builds and 64 focused + 128 existing WPF captures/0 binding errors; owner/native acceptance remains separate. [Review](docs/testing/NETWORK_TEST_PRESETS_REVIEW.md).

This diagnostic addition does not change independently authorized REL-03 (ADR-040) or start Phase 08. Phase 07 remains AWAITING_REVIEW; ADR-037 safe-only execution persists.

## Release preparation follow-ups — ADR-036, 2026-11-01

Separate from phase acceptance and the 49 phase tasks; execute in this order:

| ID | Follow-up | State |
|---|---|---|
| REL-01 | Investigate/fix UX-R01/P05-R01 with causal reproduction and meaningful regression coverage | FIXED / EVIDENCE_RECORDED and included in v1.1.1 Preview; [reproduction, cause, correction](docs/testing/JSON_VALIDATION_REVIEW.md); no historical phase/native acceptance inferred |
| REL-02 | Prepare isolated Windows profile → observed IP/prefix/gateway/DNS → device open → restore, UAC denial, NIC disconnect and partial failure | LOCAL_LAB_PREPARED / NATIVE_ACCEPTANCE_PENDING (ADR-046): SDK/Python installed, independent Windows 10 VMware clone/private disconnected NIC/checkpoint, boot/desktop observed, self-contained payload staged; [evidence and remaining payload/recovery/NIC/peer gates](docs/testing/LOCAL_WINDOWS_LAB.md). 681 unit PASS; native app/network tests NOT RUN. Earlier [156 fake tests + observer fixtures](docs/testing/ISOLATED_WINDOWS_PREPARATION.md) retained |
| REL-03 | Confirm GitHub CI and same-version installer + portable ZIP on clean Windows without preinstalled .NET (ADR-039) | HOSTED_EVIDENCE_RECORDED: [release CI](https://github.com/Elguajo/AV-Network-Toolkit/actions/runs/41273489475) PASS at 3fd7e77; 681 unit, both packages/main-window launch with global runtime unavailable, install/reinstall/uninstall/retention/lock/hash checks PASS. Hosted Windows Server is not pristine-client/native acceptance; [limits](docs/testing/PACKAGING_REVIEW.md) |
| REL-04 | Update first-release README/changelog/version/description/limits/checksum | PUBLISHED_PREVIEW / VERIFIED: [v1.1.1](https://github.com/Elguajo/AV-Network-Toolkit/releases/tag/v1.1.1), new logo, same-source installer/ZIP, SHA256SUMS/manifest, README/changelog/notes/limits. Version remains 1.1.1 by owner request (ADR-045); native/phase acceptance not claimed |

Phase 07 remains AWAITING_REVIEW. ADR-045 authorizes this v1.1.1 Preview publication only; earlier no-push/no-release snapshots are historical for that scope. No Phase 08, DHCP server or native network test authorized.

ADR-038 maintenance follow-up: owner confirmed CODEX_START.md deletion; retired redundant entry and enforced existing AGENTS/bootstrap/resume/handoff documents instead. Real-tree planning/schema/links PASS, 12 tooling regressions PASS; JSON scoped self-review found no new actionable defect, 60 focused PASS and 10 retained TRX hashes verified. Phase/task acceptance and native/deferred release gates unchanged.

ADR-039: owner accepted primary installer + additional portable ZIP with bundled .NET, same application version/features/UAC boundary. Requirements recorded in PROJECT_CONTEXT and RELEASE_CHECKLIST; neither package is claimed implemented/verified. No USB-local storage mode, automatic updates, new native permission or release publication implied.

**DATA-01 — ADR-042, after packaging:** owner approved the [complete home-only contract](docs/spec/DATA_STORAGE_MIGRATION_CONTRACT.md), including `%USERPROFILE%\.av-network-toolkit`, retained originals, independent snapshot, conflict/failure/retry/downgrade policy and bounded preference hardening. **VERIFIED_LOCAL / NOT_RELEASED.** [Exact-source review](docs/testing/DATA_STORAGE_MIGRATION_REVIEW.md): implementation 0da74c6 + fixes 8cbf88e/0905d89; final 0905d89 export Release solution/harness builds 0 warnings/errors, 886 full unit PASS including 50 DATA-01/root cases, 12 storage + 128 regression WPF captures/0 binding errors, 12 tooling/832 source links PASS. Runtime first-use consent still precedes personal-data copying. No personal data migrated; published packages retain LocalAppData. Hosted install/first-run/native acceptance NOT RUN; USB separate/unimplemented. Phase 07 AWAITING_REVIEW; no Phase 08/publication action.

**Current state:** Phase 07 AWAITING_REVIEW under ADR-034 (2026-11-01), directly on main, implementation `87d02ce7ba7eaaee18b45825270953081f4f69de`. 07-T01–07-T04 EVIDENCE_RECORDED: explicit diagnostic identities/types/facts/routes, opt-in saved Hyper-V uplink filter and shared adapter/source IPv4 Ping. [Review packet](docs/testing/PHASE07_REVIEW.md): 624 full unit PASS (48 added), 15 fake Windows-query fixtures, 32 focused + 128 existing WPF captures/0 binding errors. Acceptance checkboxes remain open; native OS/network acceptance NOT RUN. Earlier owner/native limits and OPEN UX-R01/P05-R01 remain; no push/release or Phase 08.

**Previous state:** Phase 06 AWAITING_REVIEW under ADR-023, directly on main (ADR-017). 06-T01–06-T04 have EVIDENCE_RECORDED: passive selected-NIC listener, bounded parser/cache/lifecycle, service UI/filter/CSV; 79 added cases, 542 total PASS and 84 WPF captures/0 binding errors. [Review packet](docs/testing/PHASE06_REVIEW.md). Acceptance checkboxes remain open; native multicast/isolated NIC tests NOT RUN. Phase 05/earlier manual limits, OPEN P05-R01 and separate IDEA-01–03 remain. No release/Phase 07/08/live tests or automatic publication of new Phase 06 changes.

**Prior state:** Phase 02 implemented and verified; AWAITING_REVIEW, not marked phase complete. 02-T02–02-T06 have EVIDENCE_RECORDED with exact commits/tests in docs/testing/PHASE02_REVIEW.md; acceptance checkboxes remain open pending owner review. 01-T06–01-T08 verified, 02-T01 approved. Owner refinements ADR-010/011 require existing design and English-only UI. Historical Phase 01 review items remain open. Stable IDs unchanged. ADR-013 adds the verified structural path refinement (`app/`, `test/`, `AVNetworkToolkit.sln`), with no new feature or phase advancement.

**Owner follow-up — ADR-018:** display/product branding corrected to AV Network Toolkit; VERIFIED by Release build, 308 isolated tests and resource/EXE/DLL metadata checks. Exact commands and containing-commit lookup in STATUS.md. Phase acceptance checkboxes and all stable IDs unchanged.

## Original-outcome follow-ups — 2026-10-31

These stable follow-up IDs are separate from the 49 phase tasks; no phase task is accepted, renumbered or removed. Evidence/criteria: [product-fit review](docs/PRODUCT_FIT_REVIEW_RU.md); owner-authorized IDEA-01/04 implementation: [workspace review](docs/testing/MAIN_WORKSPACE_REVIEW.md). IDEA-02/03 scheduling/design remain pending; Phase 06 acceptance and nine-phase order unchanged.

| ID | Follow-up | State |
|---|---|---|
| IDEA-01 | Apply a project profile without a device or browser URL; retain explicit NIC/review/UAC/verification/recovery | EVIDENCE_RECORDED (ADR-028); standalone typed apply with selected GUID, tests in MAIN_WORKSPACE_REVIEW; owner/native acceptance pending |
| IDEA-02 | Define/test the real DHCP → isolated Static workflow, including DNS/no-lease/APIPA boundaries; preserve conservative blocking until supported | GAP RECORDED; support refinement needs scoped design/review |
| IDEA-03 | FR-13: optional device-password storage in project JSON; version/compatibility, explicit UI, redaction and backups | VERIFIED_LOCAL / NATIVE_OWNER_REVIEW_PENDING — owner accepted [v2 contract](docs/spec/DEVICE_PASSWORD_PROPOSAL.md); [implementation/evidence](docs/testing/DEVICE_PASSWORD_REVIEW.md): 795 isolated unit PASS, 20 focused + 128 existing WPF captures/0 binding errors. V1 preserved, first v2 save separate, passwords masked/redacted, clipboard fake tests PASS. Final combined tree 876 unit PASS/0 failed/skipped; native clipboard/cross-PC/owner acceptance and publication remain separate |
| IDEA-04 | FR-14: coherent main-screen adapter → current state → profile/manual settings → explicit apply → observed result, with optional device Open/Apply & Open; reuse IDEA-01/02 and DESIGN.md | EVIDENCE_RECORDED (ADR-028–032); [reference actions/current state](docs/testing/PROFILE_VISUAL_STATES_REVIEW.md), 140 WPF captures/0 binding errors, 576 unit PASS. Current-state Selected confirmed by owner, full task/native acceptance pending. OPEN UX-R01/P05-R01 remains unresolved despite green run; IDEA-02/03 separate |

## Phase 01: Baseline audit (P0)

- [ ] **01-T01** — Record fork origin, exact commit, branch, license and build prerequisites. **AC:** Evidence with git commands, repo SHA and MIT notice recorded.
- [ ] **01-T02** — Map models, viewmodels, services, UAC/netsh, data paths, scanner and revert. **AC:** Source map with paths, entry points, call graph and risk notes.
- [ ] **01-T03** — Inventory all existing capabilities, supported data formats and compatibility. **AC:** Baseline preservation checklist signed off.
- [ ] **01-T04** — Run non-invasive baseline build/test/static checks where supported. **AC:** Exact commands/results/limitations; no device configuration.
- [ ] **01-T05** — Review risk surface and propose implementation boundaries for Phases 02–09. **AC:** Audited phase plan, security assumptions and open decisions documented.

- [x] **01-T06** — Prepare the SDK/build environment in a separately authorized checkpoint. **AC:** Record SDK 8 version, approved install/restore scope and baseline build command/result; no application launch, elevation or network probes.
- [x] **01-T07** — Isolate automated tests from network probes and real adapter enumeration. **AC:** Review exact safe test set; fake OS/probe boundaries or segregate integration cases; run the isolated baseline and report every exclusion as NOT RUN.
- [x] **01-T08** — Repair and verify the planning validator in a separate tooling task. **AC:** Support current plan states and task inventory; distinguish GitHub-relative links from filesystem links; retain meaningful checks and demonstrate expected valid/invalid cases.

## Phase 02: Project-scoped JSON profiles (P0)

- [x] **02-T01** — Approve independent versioned project schema and round-trip semantics. **AC:** Schema reviewed; includes project, profiles, adapter hints, device refs; no secrets.
- [ ] **02-T02** — Implement Open Project / Choose Folder / Save As with explicit path. **AC:** Open/save project JSON from arbitrary user-approved folders; never overwrite silently.
- [ ] **02-T03** — Import/export static + DHCP settings including gateway and DNS. **AC:** Round-trip preserves all specified fields and legacy profile compatibility.
- [ ] **02-T04** — Handle schema versions, corrupt files, atomic writes and backups. **AC:** Clear errors, original file preserved, missing/unknown fields handled per spec.
- [ ] **02-T05** — Add unit tests for parse/validate/export, path security and migration. **AC:** Automated test evidence; existing ProfileRepository unaffected.

- [ ] **02-T06** — Review legacy persistence remediation as a separate compatibility change. **AC:** Document direct-write and backup-failure/delete risks, recovery fixtures and proposed scoped PR; do not change legacy storage without reviewed authorization.

## Phase 03: Device Web Interfaces (P0)

- [ ] **03-T01** — Design device model with name/type/IP/URL/profile reference and group. **AC:** Explicit identity, profile association and full URL fields.
- [ ] **03-T02** — Add per-project Device Web Interfaces UI: create/edit/delete/search/group. **AC:** Manage multiple device links for one profile without UI redesign.
- [ ] **03-T03** — Launch full http/https deep URL with browser default and safe validation. **AC:** Path, query, fragment preserved; unsafe schemes and URL credentials rejected.
- [ ] **03-T04** — Handle HTTP warning, unreachable endpoints and stale profile refs. **AC:** No hidden credential handling or unsafe TLS suppression.
- [ ] **03-T05** — Automated tests for URL parsing/launch abstraction and JSON round-trip. **AC:** Tests include deep paths/fragments and malformed URLs.

## Phase 04: Apply & Open (P0)

- [ ] **04-T01** — Define explicit state machine and adapter-selection gate. **AC:** No implicit apply; user sees target adapter, requested old/new config.
- [ ] **04-T02** — Snapshot pre-change config, apply with UAC, verify actual post-state. **AC:** Settings re-read; failure clearly reported; best-effort recovery design.
- [ ] **04-T03** — Launch browser only after supported network-state verification. **AC:** Not tied to ping success; no browser launch on failed apply.
- [ ] **04-T04** — Add cancellation, error messaging, retry and manual recovery route. **AC:** All branches documented incl. UAC denied, adapter removed, partial netsh failure.
- [ ] **04-T05** — Unit tests for state machine and isolated Windows integration plan. **AC:** No real NIC changes in CI; manual NIC tests reported separately.

- [ ] **04-T06** — Review and harden the elevated request boundary for the new apply flow. **AC:** Bind typed validated request to stable NIC identity, recheck after UAC, review request/result paths and tampering, and cover rejection paths without elevation.
- [ ] **04-T07** — Review legacy history and revert limitations separately. **AC:** Define backward-compatible handling of missing DNS/policy/routes/additional-address snapshots; scope any legacy repair separately and never invent recoverable state.

## Phase 05: Link-Local addressing (P1)

- [ ] **05-T01** — Specify explicit 169.254/16 mode, selection and address constraints. **AC:** No gateway; previous config captured; DHCP mode not confused with manual link-local.
- [ ] **05-T02** — Add conflict check and controlled address choice/assignment. **AC:** Avoid claimed conflict-free guarantee from ping alone; use Windows APIs where justified.
- [ ] **05-T03** — Add restore/return-to-DHCP action and consistent UI states. **AC:** Existing profile semantics and IPv6 preserved.
- [ ] **05-T04** — Test on isolated adapter and cover failures in unit tests. **AC:** Test evidence with no live production network scanning.

- [ ] **05-T05** — Represent link-local state without hiding the selected address. **AC:** Account for current APIPA filtering in GetAdapters; distinguish automatic APIPA from manual link-local and verify display/snapshot/restore with fixtures.

## Phase 06: mDNS Discovery (P1)

- [ ] **06-T01** — Define service-discovery scope, interface binding and listener lifecycle. **AC:** Explicit start/stop; does not leak onto unintended interface.
- [ ] **06-T02** — Implement mDNS listener/discovery without copying AV Toolbag source. **AC:** Source provenance clean; bounded CPU/memory and packet parsing.
- [ ] **06-T03** — Display service type, hostname, IP, port, TTL; optional add-to-device. **AC:** Entries may be incomplete; no automatic config or trust of unverified hostnames.
- [ ] **06-T04** — Add safe export/filter, timeouts and negative tests. **AC:** CSV injection mitigated, invalid packets handled; tests via fixtures.

## Phase 07: Ethernet & Hyper-V diagnostics (P1)

- [ ] **07-T01** — Map physical, USB, Wi-Fi, virtual and Hyper-V adapters without false binding. **AC:** Unambiguous selection and stable hints; never choose adapter silently.
- [ ] **07-T02** — Add diagnostics: IPv4/DHCP/DNS/gateway/route/link status. **AC:** Clearly distinguish interface-derived vs probe-derived status.
  - Future Ping work (ADR-016): explicit Ethernet/Wi-Fi adapter and source IPv4 selection; show adapter identity, source IPv4 and route/next hop, distinguishing requested settings from observed routing. Cover both the inline Ping and the separate Ping window. Never silently fall back to another adapter or change network configuration.
- [ ] **07-T03** — Add opt-in Hyper-V uplink filtering and persistence. **AC:** Adapter hiding affects UI only, never silently disables interfaces.
- [ ] **07-T04** — Extend tests for enumeration/failures/performance. **AC:** Virtual and unplugged adapters included in fixtures; existing behavior preserved.
  - Future Ping coverage (ADR-016): simultaneous Ethernet and Wi-Fi, overlapping subnets, missing routes, multiple source addresses, adapter removal and selection changes during a request; fake all OS/probe boundaries. Live validation requires separate approval and an isolated environment.

## Phase 08: Temporary DHCP server (P2)

- [ ] **08-T01** — Threat-model and specify isolated service boundaries BEFORE implementation. **AC:** Written approval checkpoint for binding, relay, conflicts, firewall, cleanup.
- [ ] **08-T02** — Design pool, lease, router/DNS/NTP options with safe validation. **AC:** Pool excludes host/router/reserved and validates subnet/leases.
- [ ] **08-T03** — Implement explicit start/stop, adapter binding, visibility and audit logs. **AC:** No auto-start; active interface prominent; service cannot silently move NICs.
- [ ] **08-T04** — Detect existing DHCP where feasible; reliable cleanup of sockets/firewall. **AC:** Abort or warn for suspicious network; crash recovery and stop behavior tested.
- [ ] **08-T05** — Prove behavior only on isolated lab network with explicit permission. **AC:** Documented packet captures/leasing and negative tests; never use production LAN.

## Phase 09: Integration, QA & release (P0)

- [ ] **09-T01** — Run full unit, static-analysis and Windows build regression suite. **AC:** Commands, OS/build, exact commit and results documented.
- [ ] **09-T02** — Run isolated adapter tests across DHCP/static/gateway/DNS/revert/link-local. **AC:** Pass/fail matrix; never claim unperformed live tests passed.
- [ ] **09-T03** — Verify JSON compatibility, web deep-links, URL security, profiles + history. **AC:** Import/export round-trip and previous version fixtures covered.
- [ ] **09-T04** — Verify mDNS, Hyper-V diagnostics and DHCP isolated-network safety. **AC:** DHCP release blocked if service safety evidence absent.
- [ ] **09-T05** — Prepare changelog, MIT notices, tagged release and reproducible artifacts. **AC:** Release checklist approved; unsigned-binary risks documented.
