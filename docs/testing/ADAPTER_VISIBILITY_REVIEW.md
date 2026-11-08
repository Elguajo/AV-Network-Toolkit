# Adapter list filtering — ADAPTER-LIST-01

## Windows Wi-Fi Direct follow-up

ADAPTER-LIST-02 / ADR-068, 2026-11-08. Source `1e5f419602c63c7ac178787f3218d2b55ef13514` on main. The profile inventory and tray notifications skip the exact Microsoft Wi-Fi Direct virtual adapter driver description, including numbered instances. The tray shortcuts use the same profile list. Diagnostic selections apply the filter to both quick and enriched inventory. The mDNS catalog applies it before exposing scopes. The existing Show all switch still reveals the earlier NDIS/WAN/debug entries. Profile/history files, scanner local-subnet detection and native diagnostic binding checks remain available.

Using the existing private .NET SDK 10.0.403 in `$env:LOCALAPPDATA/AVNetworkToolkit.BuildTools/dotnet10/dotnet.exe`:

- `dotnet test AVNetworkToolkit.sln -c Release --no-restore -p:OutputPath=bin/WifiDirectVisibility/ --logger 'trx;LogFileName=full.trx' --results-directory TestResults/WifiDirectVisibility` passed, 1083 tests, 0 failed/skipped. Cases cover exact/numbered descriptions, matching independent of alias or APIPA, the production profile and mDNS projections, tray notification suppression, and quick/enriched diagnostics.
- `dotnet build scripts/ProjectUiSmoke/ProjectUiSmoke.csproj -c Release --no-restore -p:OutputPath=bin/WifiDirectVisibility/` passed with 0 warnings/errors. The resulting `ProjectUiSmoke.dll` ran with `TestResults/WifiDirectVisibility/AdapterUi --adapter-visibility` and `TestResults/WifiDirectVisibility/DiagnosticsUi --phase07`. Both passed with 20 and 64 captures respectively and 0 binding errors.
- `dotnet run --project out/WifiDirectInventory/Inventory.csproj -c Release -p:OutputPath=bin/WifiDirectVisibility/` passed. The temporary read-only harness confirmed that both reported interfaces were present in Windows inventory and absent from `NetworkService.GetAdapters()`, while physical Realtek Wi-Fi remained present.
- The local portable was published from a Git archive using `dotnet publish out/WifiDirectVisibility-1e5f419/Source/app/NetworkProfileManager.csproj -c Release -r win-x64 --self-contained true -p:DebugType=none -p:DebugSymbols=false -p:PublishReadyToRun=false -p:SourceRevisionId=1e5f419602c63c7ac178787f3218d2b55ef13514 -p:InformationalVersion=1.1.7-local.wifi-direct -p:ReleaseChannel=Preview -o out/WifiDirectVisibility-1e5f419/Portable`. `scripts/test_package_self_test.ps1 -Executable out/WifiDirectVisibility-1e5f419/Portable/NetworkProfileManager.exe -ResultsDirectory out/WifiDirectVisibility-1e5f419/PackageChecks` passed packaged WPF/JSON, source identity, create-only and negative checks. EXE SHA-256 `86a3c019f7c584b4bfe06a20a8f93595abd65a8f7e2805b4ca2e2c16e0dba005`.

Other Windows driver descriptions and localized variants are UNVERIFIED. Live network traffic, network mutation, application UAC and normal packaged startup are NOT RUN. Phase 07 remains AWAITING_REVIEW.

### Local installation

On 2026-11-08 the owner requested updating the existing local version. The installed EXE from source `19a360a` matched the earlier payload and its retained setup matched its manifest. The pinned Inno Setup 6.7.4 compiled the frozen source's `packaging/AVNetworkToolkit.iss` with the eight verified portable files. Installer SHA-256 `873a454ab1ece10f3a3a8edc04b170baf09b4ca340b3c4f33681a8a1a92ae59e`.

In-place setup through Windows UAC to the registered `C:\Program Files\AV Network Toolkit` path completed successfully with no Windows restart. All eight installed payload hashes matched the portable. The 31 files across the home and LocalAppData app data roots matched pre-install SHA-256. The installed EXE passed the packaged self-test and reported 1.1.7.0, source `1e5f419`, Preview and .NET 10.0.14. The visible version remains 1.1.7. Ordinary startup, live network and owner review were outside these checks.

## Original adapter-list filtering

2026-11-01, Asia/Tashkent. Fork https://github.com/Elguajo/AV-Network-Toolkit, main; inspected source base `f7720e9`. Resolve the scoped implementation SHA with `git log -1 --format=%H -- app/Services/WindowsAdapterVisibility.cs`. Phase 07 stays AWAITING_REVIEW. Concurrent release/navigation/tray work is preserved and excluded.

## Result and contract

UI-ADAPTER-OPTIONS-01 (2026-11-01) supersedes the permanent checkbox placement below: Show all adapters is now a checkable item in the named More menu beside Refresh in the list header. Filtering/session/selection semantics are unchanged. [Current placement and verification](ADAPTER_OPTIONS_REVIEW.md).

The owner requested keeping useful adapters and removing list clutter. Main navigation and tray profile shortcuts now use the same filtered view; the underlying collection, profiles/history and OS interfaces remain intact. A localized, keyboard-focusable **Show all adapters** checkbox restores the previously listed interfaces. It defaults off per application session and writes no preference. Existing loopback/tunnel exclusions remain: "all" means the complete existing profile-adapter list.

Classify WFP/QoS/other NDIS filters using Windows `MIB_IF_ROW2.InterfaceAndOperStatusFlags.FilterInterface` (bit 1). Convert GUID to LUID and verify the returned GUID; no display-name joins or reused-index matching. Reserve the full 1352-byte native row; read only LUID/GUID/flags. Unknown native metadata keeps ordinary interfaces visible. Fixed built-in descriptions identify idle `WAN Miniport (...)` and kernel-debug plumbing only without projected current/configured IPv4. A RAS interface with IPv4 remains visible; idle WAN remains available through Show all. No generic VPN, virtual, disconnected, no-IP or localized-alias exclusion.

Ethernet, USB Ethernet, Wi-Fi, Radmin VPN, Hyper-V, VMware, Bluetooth and unknown adapters remain visible, including disconnected ones. Toggling performs no OS query, preserves models/drafts/selection, and clears the selected row only if hidden. Refresh retains stable ID across renames; removal/hiding clears the target without replacement. Preserve original first-visible selection on initial load only. No apply/probe/disable/uninstall, driver/binding, IP/route/DNS, schema, storage-path or permission change.

Primary sources checked through Context7 and Microsoft docs: [MIB_IF_ROW2](https://learn.microsoft.com/en-us/windows/win32/api/netioapi/ns-netioapi-mib_if_row2), [GetIfEntry2](https://learn.microsoft.com/en-us/windows/win32/api/netioapi/nf-netioapi-getifentry2), [GUID to LUID](https://learn.microsoft.com/en-us/windows/win32/api/netioapi/nf-netioapi-convertinterfaceguidtoluid). Existing DESIGN.md checkbox/theme/navigation/localization reused.

## Observed checks

Windows 11 x64, private SDK 10.0.403/runtime 10.0.14. From repository root, `$sdk = "$env:LOCALAPPDATA/AVNetworkToolkit.BuildTools/dotnet10/dotnet.exe"`:

- `& $sdk test test/NetworkProfileManager.Tests.csproj -c Release --filter 'FullyQualifiedName~AdapterVisibilityTests|FullyQualifiedName~MainViewModelTests|FullyQualifiedName~LinkLocalDisplayTests' --logger 'trx;LogFileName=adapter-visibility-focused.trx' --results-directory TestResults/AdapterVisibility`: **33 PASS, 0 failed/skipped**. Classification/status-bit controls, fake projection, IPv4/identity, drafts, rename, removed/hidden selection, no-query toggling.
- `& $sdk build AVNetworkToolkit.sln -c Release --no-restore`: **0 warnings/errors**.
- `& $sdk test test/NetworkProfileManager.Tests.csproj -c Release --no-build --logger 'trx;LogFileName=adapter-visibility-full.trx' --results-directory TestResults/AdapterVisibility`: **714 PASS, 0 failed/skipped**, 27 added cases.
- `& $sdk build scripts/ProjectUiSmoke/ProjectUiSmoke.csproj -c Release`: **0 warnings/errors**.
- `& $sdk scripts/ProjectUiSmoke/bin/Release/net10.0-windows/ProjectUiSmoke.dll TestResults/AdapterVisibility/UI --adapter-visibility`: **12 captures PASS, 0 binding errors**, Light/Dark, 1200x900 and 920x700. Actual checkbox binding/focus, default/all/cleared states, preserved draft/selection, fake networking. Dark default and Light all at 920x700 visually inspected; final true-minimum checks follow below.
- `& $sdk scripts/ProjectUiSmoke/bin/Release/net10.0-windows/ProjectUiSmoke.dll TestResults/AdapterVisibility/ExistingUI`: **128 existing captures PASS, 0 binding errors**, fake NIC/socket/process/elevation/browser boundaries.
- Separate read-only host inventory calling actual Release `NetworkService.GetAdapters()` from a temporary console under ignored `TestResults/AdapterVisibility/Inventory`: **24 previously listed / 17 system / 7 default-visible**. Ethernet/Radmin retained; actual WFP marked. No IP/credentials/private adapter records committed. A separate native layout probe returned matching GUIDs and FilterInterface=0x02 for observed filters.

Initial global `dotnet test` could not find an SDK; used the installed private SDK without changing PATH/runtime/pins. First temporary inventory ProjectReference had one excess parent, failed compilation, and was corrected before successful inventory. These are tooling failures, not passing application checks.

Focused self-review with code-review found no additional actionable defect. Automated tests never enumerate/change host networking; the separate inventory is explicitly read-only. Other Windows versions/drivers/manual assistive technology and isolated network mutation acceptance remain UNVERIFIED/NOT RUN. Existing DOC-R01/UX-R01/P05-R01 remain open. No installed app/release replacement or publication. Unknown native metadata intentionally leaves clutter visible rather than hiding an unclassified adapter.

Documentation checks: private Python `scripts/validate_plan.py` PASS (9 phases/49 IDs/schema/formats/501 links), `scripts/test_validate_plan.py` 12 PASS; `git diff --check` PASS. Retained local TRX SHA-256: full `74009D4B648F142EA29379EC369DF345FFAFD98287A1BEA812DC5EB074A32341`; focused `FBFD4CAAC159C3DF30CEDB087767371FD3E3FD0CAA3F361CF231ED0A49E9D3C7`.

Final integration after independent CI/tray commits through `06d3728`: `& $sdk test test/NetworkProfileManager.Tests.csproj -c Release --logger 'trx;LogFileName=adapter-visibility-combined.trx' --results-directory TestResults/AdapterVisibility` **723 PASS/0 failed/skipped**. Same harness command through `& $sdk run --project scripts/ProjectUiSmoke/ProjectUiSmoke.csproj -c Release -- TestResults/AdapterVisibility/CombinedUI --adapter-visibility` **12 PASS/0 binding errors**. Repeated with corrected fixture dimensions equal to actual MainWindow MinWidth/MinHeight (760x520, normal 1200x900), output `TestResults/AdapterVisibility/MinimumUI`: **12 PASS/0 binding errors**; Dark minimum default visually inspected. Scoped source export independently passed **714 unit + 12 WPF** before the separate tray change, and its app/test/harness bytes were compared to the staged scope. A concurrent HEAD change was detected while preparing the scoped export; refreshed the scope without incorporating unrelated hunks. Final planning links **506 PASS**, existing 12 tooling tests unchanged.

Final combined TRX SHA-256 `4262F1EBDE7B4DFED3CD2C4F472373C40ECD9DB8E0BF5DD34DB9830B79F976CA`; independent scoped TRX `6E726AFB13B26209D61736825745B12C0180EF3985DF21D46B53839476FF273A`. Initial 920x700 fixture captures were not true minimum acceptance; the final 760x520 run supplies that evidence.
