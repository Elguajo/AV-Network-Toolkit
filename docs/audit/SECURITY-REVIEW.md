# Security and data-integrity review — 2026-12-07

Scope: audit area 3 (security and data integrity), plus the supply-chain parts of 11/12. Source state `16f939c`. Read-only static review. No exploit attempts, network mutation or elevation were performed. Builds on [THREAT_MODEL.md](../security/THREAT_MODEL.md) and the remediated [2026-11-01 repository audit](../testing/REPOSITORY_AUDIT_2026-11-01.md) (A26-01…08). Those findings are not reopened.

## 1. Trust boundaries reviewed

| Boundary | Controls observed in code | Verdict |
|---|---|---|
| UI → elevated worker (named pipe) | Random pipe name; `NamedPipeServerStreamAcl` with protected DACL, owner = user SID, Network SID denied, user-only allow; single instance per pipe (`FirstPipeInstance`); client and server PIDs verified with `GetNamedPipeClientProcessId`/`GetNamedPipeServerProcessId`; peer image path compared with `QueryFullProcessImageName` (`ProjectApplyElevation.cs:33-175`) | Strong |
| Wire protocol | 4-byte length frame, 256 KiB cap, strict UTF-8, `JsonDocument` depth 16, duplicate-key rejection, `UnmappedMemberHandling.Disallow`, request version/expiry ≤ 2 min, policy re-validation inside the worker (`ProjectApplyWire.cs`) | Strong |
| Worker → OS | `netsh.exe` from `System32` via `ArgumentList` (no shell), 10 s timeout and kill; registry write limited to the adapter's own `EnableDHCP` DWORD after a read-back gate (ADR-074) | Strong; error detail is lost (AUD-02) |
| Project JSON (untrusted file) | Embedded JSON Schema plus semantic validation, depth 64, host-address range checks, password length/control-character checks (`ProjectJson.cs`) | Strong |
| Device URL → browser | `http`/`https` only, no whitespace/control/backslash, no user-info or `@` in authority, iterative percent-decoding with secret-key parameter rejection, re-checked at the `ShellExecute` boundary (`ProjectJson.ValidateUrl`, `BrowserLauncher.cs`) | Strong |
| Explorer "show in folder" | `explorer.exe` with `ArgumentList`, path from the validated store (`MainWindow.ProjectTabs.cs:297`) | OK |
| Diagnostics PowerShell | Fixed script passed as `-EncodedCommand`; no user input interpolated (`WindowsAdapterDiagnostics.cs:72`, `WindowsApplyObservationProcess.cs:71`) | OK |
| Update channel | Signed-manifest design; production trust key absent, so automatic install is disabled (ADR-053; UPD-04 open) | OK as designed; tracked |
| Discovery data (mDNS/ARP/hostname) | Treated as untrusted; CSV export escaped (Phase 06 evidence) | Not re-verified here |

No injection path from project data or discovery data into a process command line was found.

## 2. Findings

### AUD-01 — Session drafts deleted across instances (P1, data integrity)

See [ARCHITECTURE-REVIEW.md §5](ARCHITECTURE-REVIEW.md#5-windows-os-integration-area-8). `ProjectSessionStore.Write` deletes every draft file that its own index does not reference. A never-saved project exists *only* as a draft (ADR-079), so a second instance can delete the only copy.

- **Evidence:** isolated reproduction in a temp folder: draft present before the second store's `Write`, absent after. End-to-end two-instance loss on real data NOT RUN (would touch production data).
- **Fix:** single-instance guard (per-user named mutex; a second launch signals the first to show its window, then exits). Exempt the `--project-apply`, update-handoff and `--package-self-test` worker modes, which must keep running as separate processes.
- **Defense in depth (optional):** `Write` deletes only drafts that this process created or previously indexed, never unknown files.

### AUD-02 — Silent failure and no audit trail (P1, integrity of evidence)

No global exception handlers and no log (see architecture review §6). For a tool that changes adapter settings with elevation, the lack of a local, redacted record of *what was attempted and why it failed* is a support and forensics gap. The journal and history cover successful and recognised-failure paths only.

- **Constraint:** any log must never contain device passwords, URL secrets, or full project payloads, and stays in the user-only data root. This needs an ADR (new persisted data; AGENTS.md data rules).

### AUD-09 — Unsigned executables (P2, distribution)

`Get-AuthenticodeSignature 'C:\Program Files\AV Network Toolkit\NetworkProfileManager.exe'` → `NotSigned` (1.1.17). Microsoft documents that files without established reputation get a SmartScreen warning, that unsigned distribution gets a strong SmartScreen block, and that signing consecutive releases with one identity lets reputation accumulate ([SmartScreen overview](https://learn.microsoft.com/en-us/windows/security/operating-system-security/virus-and-threat-protection/microsoft-defender-smartscreen/), [code-signing options](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options)). The threat model already documents the SmartScreen warning as the mitigation.

Additional point not found in the threat model: the **portable ZIP** elevates the EXE from wherever it was extracted, usually a user-writable folder such as Downloads. Peer checks compare *paths*, not content, so code already running as the user could replace the EXE before the next UAC prompt. Because the binary is unsigned, the UAC prompt shows "Unknown publisher" both times. This is low likelihood (it requires prior same-user code execution) and partly accepted by ADR-077, but signing would let UAC show a verified publisher. A note in the portable README advising a protected folder is a zero-cost partial mitigation.

- **Decision needed from owner:** certificate type/cost (OV, Azure Trusted Signing, etc.) and key custody. Overlaps UPD-04 (update trust).

### AUD-11 — Supply-chain hardening (P2)

| Gap | Evidence | Recommendation |
|---|---|---|
| No NuGet lock files | no `packages.lock.json` | `RestorePackagesWithLockFile=true` and `--locked-mode` in CI ([NuGet docs](https://learn.microsoft.com/en-us/nuget/consume-packages/package-references-in-project-files)) |
| Actions pinned by tag (`actions/checkout@v4`, `setup-dotnet@v4`, `upload-artifact@v4`, `download-artifact@v4`, `setup-python@v5`) | `.github/workflows/*.yml` | Pin to full commit SHA ([GitHub hardening guide](https://docs.github.com/en/actions/security-for-github-actions/security-guides/security-hardening-for-github-actions)); Dependabot can keep pins current |
| Mixed runner images (`windows-latest` for tests, `windows-2022` for packages) | `build.yml` | Pin both to an explicit image |
| JsonSchema.Net 9.x binary license is a custom maintenance-fee agreement (7.4.0 and 8.0.0 are MIT) | NuGet registration API | Stay on MIT ≤ 8.x unless the owner reviews 9.x terms; record in `docs/legal/` |
| Deprecated UI library (WPF-UI 4.2.0, `CriticalBugs`) | `dotnet list package --deprecated` | AUD-04: move to 4.3.0 (MIT) |

Positive: workflow `permissions: contents: read` by default; pinned and integrity-checked Inno Setup download (`install_inno_setup.ps1`, `test_packaging_tools.ps1`); public-key-only check for the update key at build time (csproj `ValidateUpdatePublicKey`); self-contained runtime keeps native DLLs out of `%TEMP%`.

### AUD-18 — Plaintext device passwords (P3, accepted risk)

Project files and session drafts may contain device passwords in plain text. The owner explicitly accepted this (ADR-024, ADR-079) and added the "Keep device passwords in drafts" switch (ADR-080). This audit does **not** recommend changing that decision. If the owner revisits it, the least disruptive option is DPAPI (`ProtectedData`, CurrentUser scope) for **session drafts only**. Drafts never leave the machine, so the project file format stays unchanged. This would need an ADR and a compatibility check with older builds.

## 3. Data integrity checks (positive evidence)

- Atomic write pattern (temp + replace, temp cleanup in `finally`) in `ProjectStore`, `ProjectApplyJournal`, `ProjectSessionStore`, `PreservedObjectFile`, `LegacyJsonFile`, `AppPaths`.
- Damaged session index is renamed aside, never deleted (`ProjectSessionStore.Read`).
- Storage root selection holds a per-user mutex during open and refuses on contention (`UserStorage.cs:138`). This protection does **not** extend to the rest of the process lifetime (see AUD-01).
- Revision checks protect project files against external overwrite (ADR-071 settings, project save).
- Legacy per-adapter profile files are retained read-only after ADR-081 (no deletion).

## 4. Not verified

- Behavior of the elevated worker under real UAC, DAD conflicts and adapter removal: NOT RUN (needs an isolated Windows machine; AGENTS.md).
- Update manifest signature verification with a production key: not possible (no production key, by design).
- mDNS parser fuzzing beyond existing fixture tests: NOT RUN.
- Privacy review of what the proposed diagnostic log would contain: design-time item for AUD-02.
