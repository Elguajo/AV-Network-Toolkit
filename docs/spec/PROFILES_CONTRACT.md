# Network profiles contract — UI-PROFILES-02 / ADR-081

One kind of network profile. A profile belongs to a project; each project tab shows one list.

## Model and storage

| Item | Rule |
|---|---|
| Profile | `ProjectProfile` (project JSON v1/v2, unchanged). |
| Where it lives | The open project. A never-saved tab keeps its profiles in the session draft (ADR-079). |
| Legacy local store | `profiles_<adapter>.json` in the storage root is no longer read or written. Files are never deleted or modified. Storage inspection still validates them read-only. |
| Legacy import | Import of a JSON array of the old local format: existing preview rules, then the valid entries are added to the active project (unsaved until Save). |

Conversion from the old local shape / manual draft (`ProjectProfileConversion.ToEditor` for the editor seed, `TryFromIpProfile` for import). Import keeps an entry only if it passes the same final check Apply runs (`ProjectApplyPolicy.ValidateIntent`); unit tests assert the converted profile yields exactly the intent the old local mapping produced:

| Local field | Project profile |
|---|---|
| `IsDhcp = true` | `mode: dhcp` (DNS automatic on apply) |
| static IP + mask | `mode: static`, `ipv4.address`, `prefixLength` from the mask (contiguous, 1–30) |
| empty gateway | no gateway (removes the default gateway on apply, as before) |
| empty DNS | `dns.mode: leave-unchanged` |
| primary (+ secondary) DNS | `dns.mode: static`, servers in order |

## Apply

| Action | Path |
|---|---|
| Row Apply, Apply again, Ctrl+1–5, tray | Short path: `ProjectApplyPolicy.FromProfile` → `LocalProfileApplyService` → compact confirmation; already-applied fast path (not for Apply again); history entry; session elevated worker. Target is the adapter selected on the left. |
| Device Apply & Open | Detailed project apply window (unchanged). |
| Manual settings Apply, history revert | Unchanged. |

Before reading the adapter, the profile is checked with `ProjectApplyPolicy.ValidateIntent`; a profile Apply cannot use (for example prefix /31 or /32, or a link-local DNS server, which the project editor still accepts) is refused with "Apply.Unsupported" and nothing is read or changed. The tab that started an apply cannot be closed until it finishes. Switching or opening tabs never changes network settings.

## Hotkeys and tray

- Ctrl+1…Ctrl+5 apply the first five profiles of the **active tab** to the selected adapter. The first five rows show their shortcut.
- The tray lists the active tab's profiles under "<project> → <adapter>" with a check on the profile that matches the adapter now.

## UI

- Heading "Profiles" with Import · Export · Add Profile.
- Add Profile → project profile editor. Export → Save project as. Import: JSON object → open project (validated, unsaved-changes prompt); JSON array → preview → add to the active project.
- Manual settings "Save as profile" → project profile editor filled from the draft.
- One empty state: "No profiles yet."

## Removed

The "On this computer" list and its store, 20-per-adapter limit, per-adapter Ctrl+1–5, the local profile dialog, local export of a profile list, and the Add/Export store menus.
