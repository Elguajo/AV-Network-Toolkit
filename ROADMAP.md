# Roadmap — fixed phase order

ADR-067, 2026-11-06: owner-requested [visible project creation and stable Black/Blue palettes](docs/testing/PROJECT_ACTION_AND_THEME_REVIEW.md) are bounded local UI follow-ups, not new numbered phases. Existing commands/styles and Theme storage remain compatible; 1071 unit/136 default WPF captures PASS. Phase 07 AWAITING_REVIEW, native/owner/terminal/Phase 08/publication gates remain.

ADR-065, 2026-11-05: owner prioritized SWITCH-04–07 before terminal implementation. [Four local corrections/evidence](docs/testing/PROFILE_FOLLOWUP_REVIEW.md) at **27470df** have 1063 unit, 36 focused/128 serial existing WPF and same-source local portable checks PASS; native/owner acceptance is pending and an earlier intermittent focus failure is retained. No numbered-phase reordering/completion, Phase 08, terminal implementation, push or public release. TERM-01–10 remain proposals; the next safe checkpoint is owner review of these corrections.

TERM-00 / ADR-064, 2026-11-04: owner requested a [plan for an integrated terminal and unified network workspace](docs/spec/TERMINAL_IMPLEMENTATION_PLAN.md), informed by [Tabby source research](docs/architecture/TERMINAL_RESEARCH.md). TERM-01–10 are proposed follow-up checkpoints, not numbered phases or approved execution. No existing task IDs/order are changed; Phase 07 remains AWAITING_REVIEW and Phase 08/live-network/publication gates remain. Owner's unified-toolkit goal is recorded; architecture, delivery and format decisions await review.

REL-10 / ADR-063, 2026-11-04: **[1.1.7 Preview corrected packages published](https://github.com/Elguajo/AV-Network-Toolkit/releases/tag/v1.1.7)** from **bd311e3e38b3c8063f41427bf237dcd06ff7f0ed**, [build workflow 41846691919 SUCCESS](https://github.com/Elguajo/AV-Network-Toolkit/actions/runs/41846691919). Includes compact confirmation, safe expired-consent renewal and accurate outcome guidance. 1017 local/hosted unit, 12 tooling, 192 exact-source WPF captures/0 bindings and hosted compiler/runtime/package/install/retention gates PASS. Four unauthenticated public downloads/source/tag/notes/API hashes/candidate bytes and extracted EXE checks verified; five older releases/tags preserved. Earlier 1.1.7 users must exit the tray app and download again. [Evidence and limits](docs/testing/RELEASE_1.1.7_REUPLOAD_REVIEW.md). Preview/manual updates, plaintext/data compatibility, OPEN SWITCH-04–07 and native/owner/Phase 07 AWAITING_REVIEW/Phase 08 gates remain.

REL-09 / ADR-059, 2026-11-04: owner-requested **[1.1.7 Preview published](https://github.com/Elguajo/AV-Network-Toolkit/releases/tag/v1.1.7)** at 23f2d3a, [workflow 41769507274 SUCCESS](https://github.com/Elguajo/AV-Network-Toolkit/actions/runs/41769507274). 977 local/hosted unit/12 tooling, hosted package/runtime/install/retention and independent four-public-download/source/hash/CI-byte checks PASS; old releases/tags preserved. [Evidence and known risks](docs/testing/RELEASE_1.1.7_REVIEW.md). No numbered-phase completion/reordering, live acceptance or Phase 08; updater trust remains absent/manual and SWITCH-04–07 remain OPEN.

REL-08 / ADR-054, 2026-11-02: after all concurrent sessions completed, **1.1.6 Preview published** at 5bf8ece, workflow 41393820449 SUCCESS; 887 unit/12 tooling and package/runtime/install/retention/download gates verified. Includes optional v2 device passwords and confirmed home-data migration; updater remains disabled without production trust. [Evidence and limitations](docs/testing/RELEASE_1.1.6_REVIEW.md). No numbered phase completion/reordering or Phase 08/native acceptance; old releases preserved.

DATA-01 (ADR-042, 2026-11-02): owner approved home-only copy/snapshot/explicit cutover; [local implementation and acceptance limits](docs/testing/DATA_STORAGE_MIGRATION_REVIEW.md). Separate from the nine phases: no Phase 07 acceptance, Phase 08, personal-data migration, USB-local mode or publication implied. Current published packages retain LocalAppData.

Bounded update follow-up (ADR-053, 2026-11-02): owner selected signed manifests and fresh-folder portable updates. [Local contract](docs/spec/APPLICATION_UPDATE_PROPOSAL.md) and [review](docs/testing/APPLICATION_UPDATE_REVIEW.md) record opt-in daily checks, explicit verified download and guarded installer/new-folder actions with 788 isolated unit tests. Production trust/release integration and native installer/UAC acceptance remain pending; current releases are unchanged. No new numbered phase or change to Phase 07 AWAITING_REVIEW, DATA-01/Phase 08/publication gates.

ADR-052 / REL-07, 2026-11-02: owner-requested **1.1.5 re-upload** includes the completed tunnel notification fix, exact source 9e06c48, with [verified corrected installer/ZIP and public-download evidence](docs/testing/RELEASE_1.1.5_REUPLOAD_REVIEW.md). Version remains 1.1.5; source tag/four assets replaced with verified originals backed up. Other releases and all phase/native/owner gates unchanged.

Initial ADR-051 publication (historical): source 2b78f67 shipped the completed navigation/layout/activity follow-ups with [verified original same-source installer/ZIP](docs/testing/RELEASE_1.1.5_REVIEW.md). Prior releases retained. This is a bounded Preview publication milestone; the nine-phase order, Phase 07 AWAITING_REVIEW, native/DPI/owner acceptance and separate DATA-01/Phase 08 gates remain.

ADR-047 authorizes the bounded [A26 remediation](docs/testing/AUDIT_FIXES_REVIEW.md) as a local follow-up, without changing the nine phases or 49 stable IDs. Locally verified fixes do not complete Phase 07/native acceptance or start DATA-01/Phase 08.

## Bounded diagnostics addition — ADR-041, 2026-11-01

Owner approved the expanding Network tests concept and explicitly requested implementation. Separate follow-up NT-01 adds described Ping four/continuous/single and one-port TCP presets inline and in the existing separate window; [contract](docs/spec/NETWORK_TEST_PRESETS_CONTRACT.md), [local review/evidence](docs/testing/NETWORK_TEST_PRESETS_REVIEW.md). This is a Phase 07 diagnostic follow-up, not a new numbered phase. Independent REL-03 authorization belongs to ADR-040; this addition does not change it. Phase 07 AWAITING_REVIEW, native/owner acceptance, ADR-037 safe-only execution and no automatic push/release/Phase 08 remain.

| Phase | Title | Priority | Depends on | Primary deliverable |
|---|---|---|---|---|
| 01 | Baseline audit | P0 | fork available | Read-only audit + separately authorized documentation adoption; preparation checkpoint before Phase 02 |
| 02 | Project-scoped JSON profiles | P0 | 01 approved + preparation checkpoint | Versioned project import/export, folder selection |
| 03 | Device Web Interfaces | P0 | 02 | Device directory + safe browser launch |
| 04 | Apply & Open | P0 | 02,03 | Explicit apply → verify → open flow |
| 05 | Link-Local | P1 | 01,04 | Safe 169.254/16 address workflow |
| 06 | mDNS discovery | P1 | 01,03 | Bound listener, searchable results, safe exports |
| 07 | Ethernet/Hyper-V diagnostics | P1 | 01,04 | Adapter diagnostics without breaking switching |
| 08 | Temporary DHCP server | P2 | 05,07 | Explicit, isolated DHCP workflow + cleanup |
| 09 | Integration tests and release | P0 | 02–08 | Full regression report, release checklist, Windows build |

**Rule:** each phase has acceptance gates; tests run *throughout*, not first introduced in Phase 09. User can reprioritize only through a logged decision. Phase 08 is not enabled for live networks until safety requirements pass.

## Stable deliverables

- ADR-039: primary installer and additional portable ZIP of the same version, both including .NET runtime. Clean-Windows/no-preinstalled-.NET verification required for each; packaging and release gates remain separate.

ADR-045 publication milestone: [v1.1.1 Preview](https://github.com/Elguajo/AV-Network-Toolkit/releases/tag/v1.1.1) ships current implemented fork features/new logo with both same-source self-contained packages. [Hosted verification](https://github.com/Elguajo/AV-Network-Toolkit/actions/runs/41273489475) passed at 3fd7e77; this does not complete the nine-phase roadmap or real NIC/native/client acceptance. DATA-01 user-home migration and Phase 08 DHCP remain unimplemented/separately gated.

Original-outcome review: [product fit and pending IDEA-01–03](docs/PRODUCT_FIT_REVIEW_RU.md). ADR-024 permits optional device passwords in project JSON; owner accepted the FR-13 v2 contract and [local implementation/evidence](docs/testing/DEVICE_PASSWORD_REVIEW.md) is recorded, with native/owner/shared-tree/publication limits. Standalone project Apply Profile and practical isolated-network transitions need separate follow-up scope. This records gaps/permission without changing the nine-phase order or expanding the concurrent Phase 06 implementation.

- A versioned project JSON schema and migrator/reader in addition to current profile stores.
- A project-scoped Device Web Interfaces catalogue linked by stable `profileId`; same-file versus separate-file layout remains a Phase 02 decision, independent of legacy AppData.
- Explicit network adapter selection and re-verification after Windows UAC.
- Safe link opening (full URL preserved; browser default; allowed `http(s)` only).
- A dedicated AV discovery/diagnostics toolkit with no unapproved side effects.
- Documentation showing what was tested, on which Windows machine, and against which commit.

## Audit adoption and preparation checkpoint (ADR-006)

Phase order and priorities remain unchanged. Audit evidence is recorded, not phase acceptance. Phase 02 is NOT AUTHORIZED by documentation adoption.

Before Phase 02 implementation: close 01-T06 (SDK/build evidence), 01-T07 (isolated test boundary and safe baseline run), and 01-T08 (planning validator compatibility) through separately authorized work. These preparation tasks may change tests/tooling only in their own reviewed scope, never during read-only audit. Excluded integration cases must be listed as NOT RUN; unit green does not replace isolated Windows acceptance.

Phase 02 must settle 02-T01 decisions before changing the draft schema. Phase 04 must establish snapshot/identity/verification/recovery guarantees before enabling Apply & Open. Legacy persistence and history fixes remain separately scoped reviews (02-T06, 04-T07), not silent feature-phase repairs. Findings and dispositions live in docs/architecture/BASELINE_AND_SOURCE_MAP.md; runtime evidence lives in docs/testing/TEST_MATRIX.md.

## Current authorization — 2026-10-31

ADR-008 supersedes the earlier pending-start snapshot: the owner explicitly authorized Phase 02 and its prerequisite preparation in a new chat. ADR-009 approves the concrete format package in docs/spec/PHASE02_FORMAT_REVIEW.md. 01-T06–01-T08 have verified preparation evidence; historical Phase 01 acceptance is not fabricated. No authorization for live tests, future phases, merge or push.

## Phase 02 integration authorization — ADR-012

On 2026-10-31 the owner explicitly authorized committing the integration handoff, merging the verified Phase 02 branch into main and pushing main to origin. This supersedes earlier lack of publication authorization for this change only. No Phase 03, live-test, tag/release or force-push authorization is implied. Exact anchors and execution plan: STATUS.md / ADR-012.

## Naming-refactor integration authorization — ADR-014

On 2026-10-31 the owner requested commit, merge to main and push of the verified lowercase-path refactor, after confirming the obsolete 00_READ_FIRST_RU.md deletion. ADR-014 authorizes that integration/deletion and supersedes the earlier pending-publication snapshot for this follow-up. Phase 03/live-test/release gates remain unchanged.

## Phase 03 authorization — ADR-015

On 2026-10-31 the owner explicitly requested Phase 03 in a new chat. 03-T01–03-T05 execution is authorized, preserving JSON v1 and DESIGN.md. Supersedes stale no-Phase-03-authorization snapshots only. No live tests, merge/push, release or Phase 04 authorization.

## Current integration and branch rule — ADR-017

Owner authorized merging/committing/pushing the current Phase 03 work to main on 2026-10-31. Approved deferred Ping planning (ADR-016) is preserved. Future work in this repository runs directly on main without creating separate branches, as now required by AGENTS.md. Phase order, manual/live-test/release gates and Phase 04 start authorization remain unchanged.

## Phase 04 authorization and review — ADR-019

Owner explicitly started Phase 04 and approved conservative blocking of complex/unknown/unrestorable state before mutation. 04-T01–04-T07 have implementation evidence in [Phase 04 review](docs/testing/PHASE04_REVIEW.md), awaiting owner acceptance. Prior manual limitations remain historical. Phase order is unchanged; proposed Phase 05 needs a new owner decision. No new publication, release or live tests authorized.

## Current publication follow-up — ADR-020

Owner authorized committing/pushing current main including branding and Phase 04. Ordinary push only; phase order and manual/live-test/release gates remain. This supersedes stale no-publication statements for the current changes, without marking Phase 04 complete or starting Phase 05.

## Phase 05 start — ADR-021/022

Owner explicitly authorized 05-T01–05-T05 in a new chat and approved explicit static DNS replacement for automatic DNS. Current work: manual Link-Local using Phase 04 infrastructure, strict JSON v1 unchanged. [Contract](docs/spec/PHASE05_IMPLEMENTATION_CONTRACT.md) defines supported states and DAD/recovery limits. Prior acceptance gaps remain historical; Phase 06, live tests and publication of new work require separate owner decisions.

## Publication and next phase authorized — ADR-023

Owner requested current commit/push and next-phase execution in a new chat. Publish Phase 05 ordinarily and start Phase 06 mDNS (06-T01–06-T04) in a new local project chat, directly on main. No fabricated Phase 05/manual completion, no live tests/release/Phase 07/08 or automatic push of new Phase 06 work. P05-R01 remains OPEN and release-blocking; phase order unchanged.

## Phase 06 evidence — review gate

Bounded owner-authorized follow-up ADR-028 implements IDEA-01/04 using the selected second-concept workspace; [review packet](docs/testing/MAIN_WORKSPACE_REVIEW.md). This is a scoped follow-up to existing profile/device/apply work, not Phase 07 or a reordering of the nine phases. Project/legacy storage stays separate; IDEA-02/03 remain pending. Phase 06 owner/native review and later-phase/live-test/release gates remain.

06-T01–06-T04 now have [local implementation evidence](docs/testing/PHASE06_REVIEW.md), AWAITING_REVIEW. Passive IPv4 only; IPv6 advertisements displayed when received over IPv4, optional Add-to-device omitted. No schema, password or legacy mutation changes. Native isolated acceptance and owner review remain pending. Proposed next phase is 07 (including ADR-016 Ping), requiring a new owner decision; IDEA-01–03 scheduling remains separate and the fixed order is unchanged.

## Phase 07 execution — ADR-034, 2026-11-01

Owner explicitly started 07-T01–07-T04 directly on main, including ADR-016 Ping. [Contract](docs/spec/PHASE07_IMPLEMENTATION_CONTRACT.md). This supersedes prior Phase 07 pending-start snapshots only; earlier owner/native acceptance and OPEN UX-R01/P05-R01 remain. No live tests, new publication/release or Phase 08 implied.

Phase 07 now has [implementation/evidence](docs/testing/PHASE07_REVIEW.md), AWAITING_REVIEW: 624 full unit PASS, 15 fake query fixtures and 160 WPF captures across focused/existing checks. Native/owner acceptance remains pending; no phase completed, live test, publication/release or Phase 08 implied.
