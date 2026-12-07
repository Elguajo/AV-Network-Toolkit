# Changelog

All notable changes to this project are documented here.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Changed
- The Network tests section under the profiles is gone. **Test connection** beside the adapter name opens the Network tests page with that adapter selected, and its source IPv4 when the adapter has only one. Nothing is sent until Run test; a running test is left as it is. The rail page and the separate window are unchanged (ADR-085, UI-PROFILE-PAGE-01).
- The History and recovery section under the profiles is gone. When the app has changed the adapter, a **Last change** line under its settings shows the newest change with **Review restore…** (the usual review and confirmation) and **History (N)**, which opens the full log with details, restore, Network recovery and Clear history in a dialog (ADR-085, UI-PROFILE-PAGE-02).
- The left pane now lists **Projects** instead of network adapters: the open projects (with profile and device counts, the unsaved dot, × on hover, right-click menu, drag to reorder) and, below them, **Recent** project files that are not open. The row of project tabs above the page is gone; its place shows the project name, unsaved state, file path, **Save** and **…**. The adapter is chosen under **Network adapter** at the top of the page: click its name for the adapter list with Refresh and **Show all adapters**. Opening, switching or closing projects and choosing an adapter never change network settings (ADR-087, UI-PROJECT-SIDEBAR-01).
- The Manual network settings section is gone; **Add Profile** is the one form for typed settings. It now has the vendor presets, **Paste IP and prefix** and **Apply once to {adapter}**, which applies the values through the usual review, confirmation and Windows prompt without keeping a profile, then closes the form. IP Scanner **Use as computer IP…** opens this form with the device address instead of filling a hidden draft (ADR-085, UI-PROFILE-PAGE-03).
- The UI library WPF-UI is updated from 4.2.0 (marked as having critical bugs) to 4.3.0. The vendor preset buttons in the profile form are slightly narrower, matching their intended padding; nothing else changes visibly (ADR-088, AUD-04).
- IP Scanner updates its progress, counts and found devices a few times a second instead of once per address, so a large range no longer floods the window with updates. Results and the final summary are the same (ADR-088, AUD-10).

### Fixed
- At the minimum window width, network profile rows showed only the first letters of the profile name and broke the summary into one word per line. Below 600 px the row button now reads **Apply** (the adapter name stays in its tooltip and for screen readers) and the Ctrl+number hint is hidden, so the name and summary keep their width (ADR-088, AUD-07).
- Starting the app while it is already running now brings the running window forward instead of opening a second copy. Two copies could delete each other's unsaved project drafts and showed two tray icons. Autostart (`--minimized`) leaves the running copy alone (AUD-01, ADR-086).
- The open window no longer uses CPU while idle: the hidden "applying" spinner kept animating. Idle CPU with the window visible fell from roughly 2–11% of one core to 0% in a 60-second measurement; the spinner still turns while settings are applied (AUD-03).
- **Clear history** no longer reports "History cleared" when the history file could not be deleted; it shows the usual save-failed notice and keeps the list (AUD-15).
- The last Turkish text is gone from the code: fallback strings that could appear if an English string was ever missing, Turkish comments, and the special handling of a saved Turkish language choice (it now counts as the default language, which is English, as before). English remains the only UI language (ADR-011, AUD-15).
- An unexpected error in a button or page no longer closes the app silently. The app keeps running, shows a notice once and writes the details to a local diagnostic log (`logs` in the app's data folder, at most about 1.3 MB). Passwords, tokens and web-address credentials and queries are removed before anything is written, and nothing is sent anywhere (AUD-02, ADR-086).

## [1.1.17] — 2026-12-06 (local owner build, not published)

### Changed
- Confirmations and notices use the app's Fluent dialog instead of the old Windows message box: deleting a profile or device, replacing a project file, saving device passwords, opening a device web page, the final Apply/recovery confirmation, update install and the "cannot start" notices. Each has a named action such as "Delete profile" and Cancel as the default, so Enter or Escape on opening changes nothing (UI-DIALOGS-01).

## [1.1.16] — 2026-12-06 (local owner build, not published)

### Changed
- Mouse-wheel and touchpad scrolling glides smoothly instead of jumping in steps: the workspace page, adapter list, device list, project window and other scrolling panes ease to the same position as before over about 150 ms. Small touchpad movements scroll proportionally. Stock scrolling remains when Windows animations are off or high contrast is on (UI-SMOOTH-SCROLL-01).

## [1.1.15] — 2026-12-06 (local owner build, not published)

### Changed
- Add Profile, Edit and "Save draft as local profile…" open the profile editor inside the page instead of a separate window (ADR-084). The editor uses the Manual network settings layout: DHCP / Static IP radio buttons and three fields per row.

## [1.1.14] — 2026-12-06 (local owner build, not published)

### Changed
- Manual network settings and Network tests no longer draw a second card inside the expanded section; their content fills the section.

## [1.1.13] — 2026-12-06 (local owner build, not published)

### Changed
- Link-Local, IP Scanner, mDNS Discovery and Network tests open as full-width pages next to the navigation rail; Adapters returns to the project workspace (ADR-083).
- IP Scanner and Network tests can still open in a separate window from the page header.
- Scans, tests and listeners keep running when you return to Adapters.

## [1.1.12] — 2026-12-06 (local owner build, not published)

### Changed
- Network profiles / Device interfaces are folder tabs: the selected tab joins a panel that holds its section, and the counts are small badges.

## [1.1.11] — 2026-12-06 (local owner build, not published)

### Changed
- One kind of network profile: profiles belong to the open project, shown as one list (ADR-081). Apply, Ctrl+1–5 and the tray use the active project tab and the short confirmation; device Apply & Open keeps the detailed window.
- Import adds an older JSON profile list to the open project; Export saves the project file; Add and "Save as profile" open the project profile editor.

### Removed
- The separate per-adapter "On this computer" profile store. Its old files stay on disk and can be imported.

### Fixed
- The first project tab now lines up with the page edge.
- Ten tabs no longer overflow into the all-tabs list at 125–150 % display scaling.

## [1.1.10] — 2026-12-05 (local owner build, not published)

### Changed
- Less small helper text on the profiles and device pages; explanations moved into tooltips.

## [1.1.9] — 2026-12-05 (local owner build, not published)

### Added
- Ctrl+Shift+T also brings back a project closed with Don't save, with its changes (this run only).
- Restore and reopen messages in their own dismissible bar above the project.
- Double-click the empty tab bar for a new project; drop project files from Explorer to open them in tabs.
- Rename a project in its tab (double-click, F2 or the tab menu).
- The window title names the active project.
- Settings: "Keep device passwords in drafts" (on by default).

### Changed
- Open projects are remembered 2 s after a change instead of every 20 s.
- Narrow tabs show the close button only on the active tab.
- The darker frame around the project tabs and page is gone (1.1.8 review).

## [1.1.8] — 2026-12-05 (local owner build, not published)

Owner rule from 2026-12-05: every build taken out for installation raises the version. Changes since the published 1.1.7 (`23f2d3a`):

### Added
- Browser-style project tabs: up to 10 open projects, "+" after the last tab, unsaved dot, Save / Don't save / Cancel on close, drag and keyboard reorder, tabs and readable drafts restored after exit (ADR-079).
- One profile list for this computer and the open project, with shared Import, Export and Add (ADR-078).
- One elevated apply worker per application session, so UAC is asked once per run (ADR-077).
- Up to 20 local profiles per adapter; IPv4 separators inserted during manual entry; project creation and stable dark palettes; UX-audit workflow improvements.

### Changed
- Open and Save project moved into the "…" menu (Ctrl+O / Ctrl+S unchanged); Ctrl+Tab switches project tabs; exit no longer asks to save projects.
- Sidebar hide button moved into the Network Adapters header.
- Faster local profile checks: a matching saved profile returns without UAC or a write (ADR-075).

### Fixed
- Stored DHCP is turned off when a static preset is applied to an unplugged adapter; elevated worker accepted after UAC consent; Add Profile stays enabled until the limit; Wi-Fi Direct virtual adapters hidden; mDNS IPv4 transfer from dual-stack results; workspace visual stability; apply confirmation expiry and refusal messages; profile validation and recovery defects.

## [1.1.7] — 2026-11-04 (AV Network Toolkit Preview)

### Corrected-package re-upload

- The owner-requested replacement keeps version 1.1.7. Earlier 1.1.7 downloads must be downloaded again; installer/portable/manifest/checksums are replaced together after exact-source verification. [Replacement evidence](docs/testing/RELEASE_1.1.7_REUPLOAD_REVIEW.md).

### Fixed

- Compact local network-settings confirmation with current/requested IP, mask, gateway and DNS, optional technical details and safe initial Cancel focus.
- Read fresh settings and require new explicit consent when approval expires before the first network command, including preflight, journal and administrator-consent boundaries. Preserve partial/unknown failure recovery and never automatically replay network mutations.
- Distinguish permanent worker-exit inhibition from transient busy/update locks. Preserve verified-network/browser-only failure guidance and independent journal warnings. [Correction evidence](docs/testing/CONFIRMATION_EDGE_FIX_REVIEW.md).
- Replace the classic unsaved-change message box with a themed Fluent confirmation, explicit Discard changes/Cancel actions and safe initial focus/default. Cancel, Escape and close retain changes; nested editor ownership/focus is preserved. [Verification](docs/testing/PROJECT_DISCARD_REVIEW.md).

### Included from completed local work

- Ordinary DHCP/APIPA and disconnected adapter configuration follow-ups, responsive diagnostic source selection, and detached device editing/selected-device details. These were already implemented before this correction; native acceptance remains separate. [Version notes and compatibility](docs/releases/v1.1.7.md).

## [1.1.6] — 2026-11-02 (AV Network Toolkit Preview)

### Added

- Optional device passwords with masked input, explicit Show/Hide, Copy and Remove, plaintext/backup consent and conditional clipboard cleanup. First password save creates a separate project v2 file, preserving the v1 original. Older builds cannot open v2. [Evidence and limits](docs/testing/DEVICE_PASSWORD_REVIEW.md).
- Deliberate migration to the user's `.av-network-toolkit` folder, byte-verified independent backups, preserved originals/recovery and explicit conflict/error handling; app/scanner settings gain preserved atomic writes. Older builds keep their separate LocalAppData dataset. USB-local data remains separate. [Evidence and native limits](docs/testing/DATA_STORAGE_MIGRATION_REVIEW.md).
- Application-update UI and signed-manifest verification infrastructure. Production signing trust and native installer/UAC acceptance remain pending; this release disables automatic checks/download/installation and must be updated manually. [Evidence and limits](docs/testing/APPLICATION_UPDATE_REVIEW.md).

### Changed

- Prepare one installer and portable ZIP from the completed updater/password/storage source after the concurrent sessions finish; retain earlier releases. [Upgrade instructions and known limitations](docs/releases/v1.1.6.md).

### Fixed

- Correct the update window's data-location explanation after the home-storage migration; it no longer incorrectly promises that current user data stays in LocalAppData.
- Synchronize the malformed/foreign mDNS packet test with completed processing and cover cancellation before packet delivery; no change to product packet handling. Stop build servers after preparing storage fixtures so hosted runtime-isolation checks can move the .NET root without a Roslyn lock.

## [1.1.5] — 2026-11-01 (AV Network Toolkit Preview)

### Added

- Persistent tool rail, sidebar toggle/Ctrl+B and bounded mouse/keyboard sidebar resizing with hover-reveal divider/scrollbar.
- Safe private versioned window/sidebar layout persistence across starts, normal/maximized/minimized/tray restoration and connected-monitor fallback.
- Accessible activity marks for real inline/separate-window tests and mDNS listening, including cancellation-drain and overlapping-test handling.

### Changed

- Move Profile source above the saved-profile heading and Show all adapters into the adapter header's named More menu.
- Declare modern PerMonitorV2 DPI awareness and use the actual monitor/DPI for maximized bounds. Native 100% checked; actual 150%/200%/mixed-monitor acceptance remains pending.
- Publish the current completed work in a new Preview, distinct from the older local-only 1.1.4 candidate. [Changes, data compatibility and known limits](docs/releases/v1.1.5.md).

### Fixed

- Re-upload the owner-requested 1.1.5 packages with the tunnel notification correction: repeated Teredo up/down/IP changes stay silent while Ethernet/Wi-Fi/ordinary virtual Ethernet notifications remain. Display version and data formats/locations are unchanged; earlier 1.1.5 downloads must be downloaded again.
- Retain last maximized state when returning from the tray and preserve normal geometry while minimized/maximized.
- Resolve DOC-R01 as a smoke-test synchronization defect, with deterministic Hide/Show and late-echo regression checks; no hidden test suppression or native cancellation support claim.

## [1.1.4] — 2026-11-01 (local AV Network Toolkit Preview)

### Changed

- Bump application/file/assembly versions for an owner-requested local test build containing all completed main changes. Includes the 1.1.3 audit/theme/tray/adapter fixes, current documentation and diagnostic smoke correction. No new application behavior since 1.1.3.
- Synchronize the manually dispatched release workflow with the new version and [notes](docs/releases/v1.1.4.md); no GitHub publication executed by this local build.

### Fixed

- Synchronize diagnostic-hide smoke checks with a controllable delay and verify both real window handlers using negative controls. DOC-R01 was a test defect; native/manual acceptance remains pending.

## [1.1.3] — 2026-11-01 (AV Network Toolkit Preview)

### Fixed

- Position the tray menu above the clicked icon with monitor bounds, DPI conversion and edge clamping.
- Hide confirmed system filters/idle native plumbing by default, retain useful/unknown adapters and all saved data/drafts, and provide Show all.
- Retain adapter selection by GUID; clear a hidden/removed target without silently switching interfaces.

### Changed

- Include the completed concurrent tray/adapter fixes in a new exact-source package rather than rewriting v1.1.2. [Notes and remaining limits](docs/releases/v1.1.3.md).
- Retain per-process package-check exit codes and installer logs for diagnosing the first 1.1.2 reinstall CI failure; the instrumented rerun passed all original checks.

## [1.1.2] — 2026-11-01 (AV Network Toolkit Preview)

### Fixed

- Preserve damaged local profiles/history and existing backups; atomic replacement, conflict detection and retained drafts on save failure.
- Isolate damaged recovery journals, paginate large recovery directories and retry incomplete legacy copies.
- Route local/manual/hotkey/tray Apply and Revert through typed confirmation, pre-mutation journaling and observed verification; journal-backed new history restores supported DNS policy.
- Retire the generic mutable-file privileged command worker; align tray/main active-profile DNS matching.
- Refresh Light/Dark backgrounds in owned/nested windows and synchronize native/render theme state.

### Changed

- .NET 10 LTS runtime/SDK targets across application, tests, publishing and CI. Current packages bundle the runtime; OS edition/version support limits apply.
- Publish a new Preview, preserving 1.1.1 assets/tag. [Release notes](docs/releases/v1.1.2.md) document conservative local Apply compatibility, old-history limits, known DOC-R01 smoke failure and pending native/phase acceptance.

## [1.1.1] — 2026-11-01 (AV Network Toolkit Preview)

### Added

- Independent versioned AV project profiles, device web-interface catalogue, explicit Apply & Open and separately confirmed recovery with supported-state verification.
- Main local/project workspace, detached profile editor, manual Link-Local, passive selected-NIC mDNS and Ethernet/Hyper-V facts.
- Explicit source/adapter single, four-request and Continuous Ping plus one-port TCP checks, Run/Stop and separate test window.
- Same-version self-contained Windows x64 installer and portable ZIP, source/hash manifest and disposable hosted package/runtime verification.

### Changed

- Product branding to AV Network Toolkit with the owner-supplied cyan/blue ribbon PNG and multi-resolution Windows icon.
- English remains supported; retired Turkish preferences fall back to English without rewriting settings at startup.
- Fork build/release automation, pinned build-tool integrity checks and SDK 8 selection; see [release notes and limits](docs/releases/v1.1.1.md).

### Fixed

- Shared JSON schema evaluation race that could accept invalid DHCP-with-IPv4 and empty static-DNS documents under concurrent Parse/Serialize calls; meaningful red/green regression evidence retained.

### Preview boundaries

- Real isolated NIC/UAC/DAD/multicast/driver/network recovery and manual accessibility acceptance remain unverified. No DHCP server, device-password fields or future user-home data migration included. Existing LocalAppData/project data locations preserved; no phase marked complete by this publication.

### Upstream 1.1.1 history — 2026-10-14

The following upstream notes describe the original release, not the updated fork package counts or sizes.

### Changed

- **The release zip holds 6 files instead of 466.** The app is now a single
  `NetworkProfileManager.exe` plus five WPF DLLs that must stay beside it, and WPF's
  resource folders for 11 languages the UI doesn't offer are gone. The zip shrank from
  71.8 MB to 60.9 MB. (The v1.1.1 zip was rebuilt this way the day it came out; the
  first upload still held 466 files.)

  Extracting over an older version's folder still works — the new exe ignores the old
  files — but you can empty the folder first for a clean start. Profiles and history
  live in `%LOCALAPPDATA%\NetworkProfileManager\data\` and are not affected.

### Fixed

- The "running in the background" hint said to right-click the tray icon to exit, but
  right-click did nothing. Right-click now opens the tray menu, like left-click, and the
  hint names the **Exit** command.

### Removed

- The **Beckhoff** preset. Beckhoff controllers have no factory IP address — they take
  whatever address they are given — so a fixed "Beckhoff subnet" was misleading. Save a
  profile for each site instead.

## [1.1.0] — 2026-10-14

### Added

- **Multi-method network discovery.** The IP scanner no longer relies on ICMP alone.
  A host is reported as present if *any* probe succeeds:
  - **ARP** (`SendARP`) — authoritative on the local subnet and answered beneath the
    firewall, so it finds devices that silently drop ping.
  - **ICMP** — overlapped with the ARP call, and the only source of a real latency figure.
  - **TCP connect** — reaches hosts off the local subnet and reveals open ports.

  On a live /24, ICMP alone found 24 hosts; the new pipeline found 28, in 6.2 s,
  with a MAC address for every host.
- **Device type hints** from open ports (Modbus, S7/ISO-TSAP, EtherNet/IP, OPC UA,
  RTSP, JetDirect, SMB/RDP, SSH, HTTP). Reported as *protocol (port)* rather than a
  device verdict, because a single open port is weak evidence.
- **"Found by" and "open ports" columns** in the results grid and CSV export.
- **Monitoring mode** — re-scans on an interval and notifies when a device appears
  that was not in the previous sweep. Devices are keyed by MAC so a DHCP lease
  change is not mistaken for a new device.
- **Vendor presets** — one click fills the edit bar with the laptop-side address for
  a vendor's usual subnet (Siemens, Allen-Bradley, Mitsubishi, Beckhoff, camera, DHCP).
- **Profile import / export** as JSON, with imported entries validated exactly like
  hand-typed ones.
- **Ctrl+1 … Ctrl+5** apply the selected adapter's saved profiles.
- **Per-apply UAC elevation.** The app runs as `asInvoker` (so it can auto-start from
  the `Run` key, which Windows skips for `requireAdministrator` apps) and elevates a
  hidden worker for the netsh batch — one prompt per apply, not per command.
- **Confirmation dialogs** for deleting a profile and clearing history.
- **Tray hint** the first time the window is closed to the tray.
- **SHA256 checksums** on every release, plus dormant VirusTotal and SignPath steps
  that activate once their secrets are configured.

### Changed

- **Windows 11 look.** The custom navy/neon palette is gone; every window now uses
  the Fluent theme resources, the Mica backdrop and the Windows accent colour.
  Theme choices are *System* (default, follows Windows light/dark), *Light* and
  *Dark*; the old *Dark Blue* setting maps to *Dark*. On Windows 10 the windows fall
  back to a solid background.
- **Main window reorganised** around the selected adapter: its live IP, mask,
  gateway, DNS and DHCP/static state at the top, then profiles, ping and history.
  Manual configuration is pinned below them so it never scrolls away, and vendor
  presets are now one-click buttons there instead of a drop-down menu. The adapter
  list is a plain navigation list; panel header strips and the status bar are gone
  (messages go to the notification bar).
- Profiles are full-width rows showing a one-line summary (`192.168.0.100/24 · GW …`)
  and their Ctrl+1..5 shortcut. The active profile has an accent check before its
  name; edit and delete moved into a "…" menu.
- A profile counts as **active** only when the adapter's address, mask and gateway
  all match it (and DNS, when both sides report one). Previously a matching IP was
  enough, so a profile with a different gateway looked active.
- Dialogs (settings, add/edit profile, ping, scanner) use labelled fields and a
  footer action bar; settings use drop-downs instead of radio lists.
- Scanner: start and stop share one button slot, and the status column is localised.
- Scanner defaults favour completeness: timeout 500 ms → 1000 ms, parallelism 50 → 128.
- ARP resolution now uses the `SendARP` API instead of spawning `arp.exe` per host.
- The sweep runs on dedicated threads; blocking ARP calls on pool threads tripped the
  thread pool's slow-injection heuristic and serialized the scan.
- "Enable at startup" rewrites the `Run` entry from the running executable's path
  instead of leaving a stale one behind.

### Fixed

- **Copy buttons could crash the app** when another program (RDP clipboard sync, a
  clipboard manager) held the clipboard; they now report "could not copy" instead.
- **Wrong adapter could be configured.** Apply / apply-profile / revert re-read the
  selected adapter *inside* the background task, so changing the selection mid-apply
  could send the address to a different adapter or record the wrong history entry.
- **`netsh` timeout was ignored**, so a hung call surfaced as an opaque
  `InvalidOperationException` and left the process orphaned.
- **`NetworkMonitorService` never ran** despite being documented as a feature.
- **CSV formula injection** — hostnames come from attacker-influenceable reverse DNS
  and were written to CSV unescaped.
- **CSV export could crash the app** when the target file was unwritable.
- Scanner settings were written next to the executable, so they were silently lost
  under an ACL-protected install location.
- Unbounded scan ranges could exhaust memory; range and parallelism are now clamped.
- Light theme leaks: the busy overlay, ping colours and status dots were pinned to the
  dark palette.
- Turkish strings leaked into the English UI in the scanner.
- Accessibility: icon-only buttons had no accessible name, and dialogs ignored Esc.

### Security

- The elevated worker accepts only `interface ip set address`, `set dns` and `add dns`,
  rejecting every other command and any argument containing control characters or
  quotes. Covered by tests.

## [1.0.0] — 2026-05-18

Initial public release: adapter list, static/DHCP profiles, history with revert,
IP scanner, ping tool, system tray, Turkish/English UI, light/dark/blue themes.

[Unreleased]: https://github.com/Elguajo/AV-Network-Toolkit/compare/v1.1.1...HEAD
[1.1.1]: https://github.com/Elguajo/AV-Network-Toolkit/releases/tag/v1.1.1
[1.1.0]: https://github.com/rmzncakir/network-profile-changer/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/rmzncakir/network-profile-changer/releases/tag/v1.0.0
