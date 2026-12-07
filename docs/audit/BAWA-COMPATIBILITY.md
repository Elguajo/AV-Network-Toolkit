# BAWA compatibility — 2026-12-07

## 1. What BAWA is

[BAWA](https://github.com/daveebbelaar/bawa) ("Build Any Windows App", MIT) is a set of 22 agent skills that take a **new** native Windows app from idea to shipped build in **C# 14 + WinUI 3** (unpackaged, self-contained, SQLite). The skills are grouped Start → Plan → Code → Design → Ship, with a `/bawa` router. The README's default path is greenfield: `new-windows-app` scaffolds from a template, and the template's tools (`build.ps1`, `tools/selftest.ps1`, `tools/snap.ps1`, `--selftest`, snapshot mode) are assumed by later skills. Sources read on 2026-12-07: the README and the `SKILL.md` files for `bawa`, `improve-architecture`, `performance`, `os-integrations`, `test-windows-app`, `build-and-verify`, `windows-design`, `ux-design`, `design-system`, `layout-grid`, `distribute` and `csharp-winui`. Linked sub-files such as `existing-app.md` and `design-rules.md` were **not** read.

## 2. Installation status on this machine

**BAWA is not installed.** The skills present in `~/.claude/skills` and `~/.codex/skills` (`project-audit`, `security-review`, `testing`, `design-review`, …) come from a different pack. Their `SOURCE.md` names "ai-agent-skills-pack-v0.1" via an "Agents-DevKits-skills-migration-v0.2" overlay, and no skill file mentions BAWA. This audit therefore:

- used the installed `project-audit` orchestrator for the audit procedure;
- used BAWA's **published methods and thresholds** as the yardstick where they fit;
- did **not** install BAWA. Installing it (`/plugin marketplace add daveebbelaar/bawa`) would add tooling and needs owner approval. Its value is limited here because most of its executable tooling targets the WinUI template.

## 3. Stack fit

| BAWA assumption | This project | Fit |
|---|---|---|
| WinUI 3, Windows App SDK, `x:Bind`, `DispatcherQueue` | WPF + WPF-UI (Fluent), `{Binding}`, `Dispatcher` | **Mismatch.** WinUI-specific guidance does not apply; changing the stack is out of scope (AGENTS.md, user constraint) |
| .NET 10, C# latest, self-contained | .NET 10, `LangVersion latest`, self-contained single-file | Match |
| SQLite storage | JSON files with atomic writes, revisions, journals, versioned schemas | Mismatch. Do not adopt SQLite; the formats are owner-approved contracts (ADR-012, ADR-042, ADR-081) |
| CommunityToolkit.Mvvm | Hand-written `INotifyPropertyChanged` + `RelayCommand` | Different. Adopting the toolkit would be a new dependency; not recommended now |
| Template self-test `--selftest`, snapshot mode | `--package-self-test` (packaging), `ProjectUiSmoke` harness (28 isolated modes), Debug `--demo` | **Functional equivalents exist** |
| Greenfield, one story per commit | Brownfield with 84 ADRs, phase gates, owner review per change | Use BAWA's loop discipline, not its planning artifacts |

## 4. Skill-by-skill applicability

| BAWA skill | Applies? | How it was adapted in this audit | Related finding |
|---|---|---|---|
| `bawa` (router) | No | Routing is by user situation; the project already has its own governance (AGENTS.md) | — |
| `app-brief`, `research`, `clone`, `user-stories`, `new-windows-app` | **No** | Greenfield/cloning. `clone`/`design-from-app` would also conflict with AGENTS.md (no copying of other products' UX assets) | — |
| `improve-architecture` | **Yes (method)** | Thresholds (file > 600 / 1,000, class > 400, code-behind > 300), git hot-spot survey, the "the code is fine" outcome allowed, one refactor per commit with behavior proven unchanged | AUD-08 |
| `performance` | **Yes** | Measure-then-fix loop; UI thread blocked ≤ 50 ms; first frame after input < 100 ms; .NET diagnostic tools (`dotnet-trace`, `dotnet-counters`, WPR) are framework-agnostic. NativeAOT advice is not adopted: WPF is not trim-compatible, which Native AOT requires (known .NET limitation; the doc page was not re-checked in this audit) | AUD-03, AUD-10, AUD-17 |
| `os-integrations` | **Partly** | Win32 parts apply: never `requireAdministrator` (already followed), one host owning tray and **single instance**, tests must not register OS state | AUD-01 |
| `test-windows-app` | **Yes (levels)** | Cheapest-first layers (unit → in-app self-test → UI Automation → bridge), fail-first bug fixes, self-tests never touch the user's PC. The harness already isolates data; UI Automation works for WPF | AUD-06, AUD-13 |
| `build-and-verify` | **Yes (done rule)** | "Done" = clean build with 0 warnings + Light/Dark captures of touched pages reviewed + matches the request. The project already does this with the harness; BAWA adds "every touched page, every time" and a CI gate | AUD-05, AUD-06 |
| `windows-design` | **Partly** | Fluent principles, type ramp (nothing under 12: met), undo over confirm (met for tab close). WinUI control names (NavigationView, TeachingTip, InfoBar) do not apply | AUD-07 |
| `ux-design` | **Partly** | State coverage (empty/loading/error/too-much/done), loading indicator only beyond 0.5 s, Narrator + Accessibility Insights FastPass + 200 % text | AUD-07, AUD-14 |
| `design-system` | **Partly** | Tokens in resources, no raw hex outside the token files (met: 0 hex), motion durations through a helper that returns zero when animations are off (the project has `MotionCue`; UI-MOTION-01 proposal open). **DESIGN.md remains the source of truth** | — |
| `layout-grid` | **Rejected for adoption** | 4-px rule measured (95.5 % on grid), but DESIGN.md explicitly prescribes `10,6` and `4/6` paddings. Project requirement wins | AUD-16 |
| `design-kit`, `design-from-app`, `app-icon` | No | Redesign/branding is out of scope; the icon is already approved (ADR-044) | — |
| `distribute` | **Partly** | Signing with `signtool` + timestamp, SHA256 in releases, no certificate secrets in scripts, WinGet optional. Velopack/MSIX not recommended (Inno Setup is approved, ADR-039) | AUD-09, AUD-11 |
| `agent-cli` | Not now | Would add a command/MCP surface to a tool that changes network settings. It conflicts with the explicit-consent model unless strictly read-only. Possible future read-only diagnostics idea, not a recommendation | — |
| `improve-loop` | **Yes (discipline)** | One story per commit until a milestone is done, matching AGENTS.md "commit scoped changes" | Roadmap execution |
| `csharp-winui` | Partly | Portable rules only: UI work on the UI thread, CPU work off it, **catch and log exceptions in background tasks** | AUD-02 |

## 5. BAWA recommendations deliberately not followed

| BAWA guidance | Why not |
|---|---|
| Migrate to WinUI 3 / Windows App SDK | Stack change forbidden; WPF-UI already provides the Fluent look |
| SQLite for local data | Owner-approved JSON contracts with migration history; no benefit that outweighs format risk |
| 4-px grid lint for all margins | Conflicts with DESIGN.md's documented `10,6` / `4,6` paddings |
| NativeAOT publish | WPF is not trim-compatible (not re-checked in this audit); the current self-contained single-file build is approved (ADR-039) |
| Agent CLI / MCP control of the app | Would bypass the explicit, per-action network consent model |
| `clone` / `design-from-app` | AGENTS.md forbids copying another product's code, assets or UX |
| CommunityToolkit.Mvvm | New dependency without a demonstrated defect it would fix |

## 6. If the owner wants BAWA installed later

Install only as an advisory skill set for `performance`, `improve-architecture`, `test-windows-app` and `ux-design`. Record in an ADR that DESIGN.md, AGENTS.md and the phase gates override BAWA wherever they conflict. Do not run `new-windows-app`, `clone` or the template scripts against this repository.
