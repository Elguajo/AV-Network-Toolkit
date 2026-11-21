# Local preset switching — native defect and limit change (ADR-073)

Date: 2026-11-21. Fork https://github.com/Elguajo/AV-Network-Toolkit, branch `main`. Owner priority: add IP presets and switch the **Ethernet** adapter between them, including while the cable is unplugged, so the laptop can join equipment networks that need a static address.

## What changed

| ID | Commit | Change |
|---|---|---|
| PRESET-LIMIT-01 | `78d3ed0` | Local profiles per adapter: 5 → 20 (`MainViewModel.MaxProfilesPerAdapter`, repository guard, strings). Ctrl+1..Ctrl+5 and slot labels keep addressing the first five (`HotkeyProfileCount`). Storage format unchanged. |
| PRESET-LIMIT-01 | `b70917e` | The Add Profile button style disabled itself at a hard-coded `Count == 5`; it now binds `MaxProfilesPerAdapter`. |
| APPLY-UAC-01 | `99e075c` | Native apply through UAC always failed with `Stage=WorkerTransport`. Root cause and fix below. |

## APPLY-UAC-01 — every UAC apply was rejected

Reproduced on the owner's Windows 11 machine with installed build `1.1.7+78d3ed0`:

1. Added local profiles *Test A* (192.168.241.7/24, gateway 192.168.241.1) and *Test B* (192.168.0.200/24) to the disconnected Ethernet adapter — both saved.
2. Apply to Ethernet → review dialog showed DHCP → static and "Cable disconnected. Settings can be saved now" → Apply → owner approved UAC.
3. Result: error toast "Apply failed or its outcome is uncertain". Journal `apply-recovery/3327557f….outcome.json`: `Stage=WorkerTransport`, observed state identical to the pre-state (DHCP, APIPA 169.254.58.160). `netsh` confirmed nothing changed.

Cause: after UAC, the medium-integrity parent verified its elevated worker with `Process.MainModule`, which requires `PROCESS_VM_READ`. Windows never grants that from medium to high integrity, so `SameExecutable` was always `false`, the parent threw "Peer rejected", closed the pipe and reported `WorkerTransport` before any command ran. Earlier reviews recorded native UAC as NOT RUN, so this path had never executed on real Windows.

Read-only evidence on the same machine: `MainModule`/`Path` is empty for elevated same-user processes, while `OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION)` + `QueryFullProcessImageName` returns their paths (`cmd.exe`, `conhost.exe`) and is denied for other users' processes (`dwm`, `csrss`).

Fix: both peer checks (parent → worker and worker → parent) compare `QueryFullProcessImageName` paths obtained with `PROCESS_QUERY_LIMITED_INFORMATION`. Pipe ACL, PID binding, request expiry, journal and policy gates are unchanged.

## Verification

| Check | Result |
|---|---|
| `dotnet build AVNetworkToolkit.sln -c Release` (SDK 10.0.403) | PASS, 0 warnings/errors |
| `dotnet test test/NetworkProfileManager.Tests.csproj -c Release` | **1114 PASS**, 0 failed/skipped (baseline before changes: 1109) |
| New tests | `ApplyWorkerPeerTests` (3), repository 6/20/21 profiles, five-hotkey labels, import capacity at 20 |
| WPF harness `--workspace` | PASS, 52 captures, Add enabled at 5 and disabled at 20, 0 binding errors |
| WPF harness `--profile-switching` | PASS, 28 captures, 0 binding errors |
| `scripts/build_packages.ps1` (pinned Inno Setup 6.7.4, hash-verified) | PASS for `78d3ed0`, `99e075c`, `b70917e`; package WPF/JSON self-test PASS |
| Installed `78d3ed0` over owner's 1.1.7-local `1e5f419` | PASS (UAC approved); user data untouched |
| Native apply on `78d3ed0` (before fix) | **FAIL — reproduced APPLY-UAC-01** |
| Installed `b70917e` (19:42, UAC approved) | PASS — `C:\Program Files\AV Network Toolkit\NetworkProfileManager.exe` reports `1.1.7+b70917e5…` |
| Native apply on `b70917e`: review dialog | PASS — Ctrl+1 showed "Applying IP, please wait…", then the review (DHCP → 192.168.241.7 / 255.255.255.0 / 192.168.241.1, "Cable disconnected…") after ~6–9 s |
| Native apply on `b70917e`: UAC declined/timed out | PASS (twice, 19:47 and 19:49) — the UAC prompt was shown for ~2 min with no answer; the app reported "Administrator permission was declined. No network settings were changed."; `netsh`/`Get-NetIPAddress` confirmed Ethernet stayed DHCP/APIPA; no journal outcome was written |
| Native apply on `b70917e`: UAC approved (19:55, owner) | **PASS for APPLY-UAC-01** (worker accepted, both commands ran) / **FAIL for the offline result** — see APPLY-OFFLINE-01 below. Journal `3292f2e7…`: `State=Unverified`, `Stage=Verification` |

## APPLY-OFFLINE-01 — Windows keeps DHCP enabled on the unplugged Ethernet

With the UAC fix the elevated worker ran exactly the planned commands (Windows Configuration-Change-Monitor events, 19:55:13 and 19:55:17):

1. `netsh interface ipv4 set address name=7 source=static address=192.168.241.7 mask=255.255.255.0 gateway=192.168.241.1 gwmetric=1 store=persistent`
2. `netsh interface ipv4 set dnsservers name=7 source=static address=none register=primary validate=no`

Both exited 0, but the adapter ended in a mixed state: `EnableDHCP=1`, the manual address 192.168.241.7/24 and the 192.168.241.1 default route present in both stores, and the APIPA address back after ~8 s. The app correctly refused to call this verified ("Observed settings do not verify the request").

Three elevated experiments on the same unplugged adapter (logs in `out/PresetSwitch-b70917e/offline-dhcp-experiments/`, adapter returned to the recorded baseline afterwards):

| Method | Result while the cable is unplugged |
|---|---|
| `netsh … set address source=static` (with/without gateway, with/without `store=persistent`, before/after the DNS command) | exit 0; address replaced; **DHCP stays enabled**; APIPA returns after ~8 s |
| `Set-NetIPInterface -Dhcp Disabled`, then `New-NetIPAddress` | cmdlet reports success, **DHCP stays enabled**; `New-NetIPAddress` then fails for the persistent store ("Inconsistent parameters PolicyStore PersistentStore and Dhcp Enabled") |
| WMI `Win32_NetworkAdapterConfiguration.EnableStatic` | returns 0; **DHCP stays enabled** |
| `netsh … set address source=dhcp` from the mixed state (the app's "back to DHCP" command) | exit 1, "DHCP is already enabled on this interface"; the manual address and gateway **remain** |

`DHCP/Static IP coexistence` is `disabled` on the interface. Windows 11 build 26300 (26H2). The DNS command is not the cause. Whether the same happens with the cable plugged in, and whether the manual address survives link-up, is **UNVERIFIED** (only the Wi-Fi adapter is connected, and it is out of scope).

A fourth run (`restart-experiment.log`) tried the documented workaround of disabling and re-enabling the adapter: a restart before or after `netsh … source=static` did not turn DHCP off, and `netsh` against a disabled adapter fails with "Element not found". The adapter was returned to the baseline (DHCP, APIPA only).

How other switchers handle this (read 2026-11-21; behavior only, no code reused):

- Simple IP Config (GPLv3, AutoIt): plain `netsh … set address static|dhcp` then `set dns`, no state check, no verification, nothing special for unplugged adapters. Open issue [#213](https://github.com/KurtisLiggett/Simple-IP-Config/issues/213) reports an adapter that does not go back to automatic after being static.
- NetShift ([source](https://github.com/BakBeat-Labs/NetShift/blob/main/NetShiftServiceCpp/IPManager.cpp)): `netsh` when the adapter is operational; when it is not, it writes `EnableDHCP`, `IPAddress`, `SubnetMask`, `DefaultGateway` and `NameServer` under `Tcpip\Parameters\Interfaces\{GUID}` directly and then disables/enables the adapter. No read-back verification.
- NetSetMan (closed source): its developer says the default method restarts the adapter and was chosen as "the most reliable" after many iterations; the WMI method is deprecated because the IP change often did not work ([thread](https://netsetman.com/support/viewtopic.php?id=1376)).

The registry-plus-restart path is the only shipped precedent for unplugged adapters; it is **not yet tested** on this machine.

Consequences for the owner's workflow (before `fb6b3b2`): a static preset applied while unplugged was only partly stored, and returning to DHCP from that state failed and left the manual address/gateway behind.

### Verified method and fix (ADR-074, `fb6b3b2`)

A fifth owner-approved run (`registry-experiment.log`) on the unplugged adapter:

| Step | Result |
|---|---|
| `netsh … source=static` then `EnableDHCP=0` for the adapter's GUID, **no restart** | DHCP disabled immediately (`netsh`: "DHCP enabled: No"), manual address and gateway in both stores |
| Switch to another static address with `netsh` | works, gateway removed when the preset has none |
| The app's `netsh … source=dhcp` + DNS from DHCP | exit 0; manual address, gateway and stored values removed |
| NetShift-style registry-only write + adapter restart, and back | also works, but needs a restart and writes more values |

Fix: after the address command the elevated worker re-reads the adapter. Only when the intent is static, the adapter is known offline and DHCP is still enabled, it writes `EnableDHCP=0` (one DWORD, existing value required) under that adapter's `Tcpip\Parameters\Interfaces\{GUID}` and requires the next read-back to show DHCP disabled before the DNS command; otherwise it stops with `Stage=Address` and mutation uncertainty. Tests: `test/OfflineDhcpPolicyTests.cs` (10).

### Native acceptance on installed `1.1.7+fb6b3b2` (20:27–20:29)

| Step (owner approved UAC each time) | Outcome journal | Windows after |
|---|---|---|
| Test A, Ctrl+1 | `Complete`, `OfflinePolicyVerified`, ~30 s after Apply | DHCP enabled: No; 192.168.241.7/24; gateway 192.168.241.1; DNS none |
| Test B, Ctrl+2 | `Complete`, `OfflinePolicyVerified`, ~20 s | DHCP enabled: No; 192.168.0.200/24; no gateway |
| DHCP via Manual network settings | `Complete`, `OfflinePolicyVerified`, ~20 s | DHCP enabled: Yes; no manual address, no gateway; registry `IPAddress`/`DefaultGateway` empty |

Final Ethernet state equals `out/PresetSwitch-78d3ed0/ethernet-before.txt`; Wi-Fi stayed DHCP 192.168.1.4. The two test profiles were removed afterwards (the profile file contained only them). Behavior with the cable plugged in is **UNVERIFIED**; an adapter already left in the mixed state is still refused by policy (APPLY-MIXED-01).

Test-harness note: on this machine, synthetic mouse clicks from the desktop-automation tool landed at ~0.58× the screenshot coordinates, so profile buttons were driven with the Ctrl+1 hotkey and the dialog's Apply button through UI Automation (`AutomationId=PrimaryButton`). This is a tool limitation, not an app defect. The profile cards' own buttons are not exposed in the UI Automation tree (only the shell, rail and dialog buttons are) — logged for UX-REVIEW-02 accessibility.

Packages for the owner: `out/PresetSwitch-b70917e/packages/AVNetworkToolkit-1.1.7-win-x64-setup.exe` (and portable ZIP).

## Remaining

- Native acceptance on the fixed build: Test A → Test B → DHCP on the disconnected Ethernet, each with UAC; then delete the two test profiles. Ethernet baseline recorded in `out/PresetSwitch-78d3ed0/ethernet-before.txt` (DHCP, no address, no DNS).
- Observed friction: the apply review appeared ~14 s after Apply on the installed build. Not yet measured or fixed.
- Risk: `ApplicationUpdateHandoff` also reads `parent.MainModule`; it runs elevated against a medium parent (readable direction) but has the same pattern. Not changed here.
- Owner-requested future plan: copy a preset to another adapter (PRESET-COPY-01).
- Owner-requested: a separate UX/UI review after switching is confirmed.
