# Professional audit corrections

2026-11-08, Windows and private .NET SDK 10.0.403. Fork [Elguajo/AV-Network-Toolkit](https://github.com/Elguajo/AV-Network-Toolkit), branch main. Product source `5990d353ba435755b8623a4fb1e7ba078834de6f`, after the independent manual IPv4 typing changes at baseline `c500807`. Phase 07 AWAITING_REVIEW.

## Scanner

- Use the selected adapter's IPv4 mask for an initial suggestion when both fields are empty. Saved and custom ranges stay editable and **Use adapter range** resets both bounds together. The panel shows the range reference and actual address count. Invalid, reversed and oversize ranges fail before probes. A valid /31 includes both endpoints and /32 has one address. An invalid mask or subnet exceeding the existing 65,536-address limit needs a manual range. [RFC 3021](https://www.rfc-editor.org/rfc/rfc3021.html)
- The adapter provides a range reference. Windows still routes the ARP, ICMP and TCP operations. Show that boundary on the scanner surface and preserve its existing off-subnet support. [Windows SendARP](https://learn.microsoft.com/en-us/windows/win32/api/iphlpapi/nf-iphlpapi-sendarp) · [Windows GetBestRoute](https://learn.microsoft.com/en-us/windows/win32/api/iphlpapi/nf-iphlpapi-getbestroute)
- Publish selection changes to footer commands. Keep Copy details and CSV and make Copy device IP primary. **Fill draft** opens a Cancel-default Fluent review naming the adapter and detected IP. Refuse transfer if the selected row, original target or reviewed draft changes during review. On success, report the draft update and where to find it. Network application uses the existing separate Apply path. [WPF Selector source via Context7](https://github.com/dotnet/wpf/blob/main/src/Microsoft.DotNet.Wpf/src/PresentationFramework/System/Windows/Controls/Primitives/Selector.cs)
- Coalesce preference edits for 600 ms and flush on close. The existing atomic write, retained backup, conflict checks and unknown keys are preserved. This reduces transactions per edit sequence. A durable flush still runs on the dispatcher. [WPF DispatcherTimer source via Context7](https://github.com/dotnet/wpf/blob/main/src/Microsoft.DotNet.Wpf/src/WindowsBase/System/Windows/Threading/DispatcherTimer.cs)
- At the 720×460 minimum, maintain readable headers and hostname width, keep the IP column frozen and use horizontal scrolling for later columns. [WPF DataGrid sizing](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/controls/sizing-options-in-the-datagrid-control)

## Workspace and diagnostics

Project toolbar and Device interfaces remain accessible without a selected adapter. Device Open uses the existing browser path. The main workspace disables Apply & Open until the adapter has a valid identity and shows guidance. Manual Apply has a full-width row for the target and first field error. Separate and inline Network tests show the missing prerequisite near Run test. Existing templates, resource dictionary, profile safeguards and the explicit diagnostic source remain in use. [Windows tooltip guidance](https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/tooltips)

## Verification

Use `$sdk = "$env:LOCALAPPDATA/AVNetworkToolkit.BuildTools/dotnet10/dotnet.exe"` in PowerShell.

- `& $sdk test AVNetworkToolkit.sln -c Release --no-restore -p:OutputPath=bin/ProfessionalFixUnit/ --logger 'trx;LogFileName=verified.trx' --results-directory TestResults/ProfessionalFix` passed **1095 unit tests**, 0 failed/skipped.
- `& $sdk build scripts/ProjectUiSmoke/ProjectUiSmoke.csproj -c Release --no-restore -p:OutputPath=bin/ProfessionalFix/` succeeded with 0 warnings/errors.
- `& $sdk scripts/ProjectUiSmoke/bin/ProfessionalFix/ProjectUiSmoke.dll TestResults/ProfessionalFix/Verified/<mode> --<mode>` passed for `audit-fixes-ui` (12 captures), `phase07` (64), `profile-followup` (40), `workspace` (52), `device-passwords` (52), and `apply-confirmation` (44). Default mode (same command with output directory `Verified/default` and no mode flag) passed with 136 captures. All successful runs had zero binding errors.
- Focused checks covered actual WPF selection, command parameters, minimum table dimensions, Cancel focus, draft transfer and target changes during consent, one coalesced settings backup, and device Open with a fake browser while Apply & Open is disabled. Existing Network tests and manual profile runs cover the new readiness and validation text.
- Portable from a Git archive of the product source published locally with `dotnet publish -c Release -r win-x64 --self-contained true`, source metadata and Preview channel, with dependencies resolved from the local NuGet cache. `scripts/test_package_self_test.ps1 -Executable out/ProfessionalFix-5990d35/Portable/NetworkProfileManager.exe -ResultsDirectory out/ProfessionalFix-5990d35/PackageChecks` passed packaged WPF/JSON loading, source/runtime identity, create-only and malformed diagnostics, and retired-worker rejection. EXE SHA-256 `598F739692AAC52D3BB565B959312BFA28CCEA64FB1B7B8D9A0F9E4C8E7C0134`. The complete Portable folder is the review build.

Initial build attempts caught a C# 14 contextual keyword and an ambiguous DataGrid type in the harness. Both were corrected. The first minimum-width visual review found that growing the Hostname column squeezed adjacent columns. The final layout added minimum widths and compacted the parameter row, then passed the focused WPF run.

The optional legacy `--ux-after` walkthrough first failed at its expectation that Refresh automatically selects an adapter after selection was cleared. A Git archive of `c500807` reproduced that failure. The walkthrough now verifies one inventory read, preserved empty selection, and explicit selection through the list. It reached those checks successfully on both builds. The remaining **FAIL** is the later fake UAC-denied assertion in `ExerciseUxApplyStates`. It also reproduces on `c500807` with only the harness correction applied. The cause of that assertion is UNVERIFIED and outside this audit's remediation scope. Existing dedicated Apply confirmation and default fixture runs passed. [Walkthrough fixture](../../scripts/ProjectUiSmoke/UxWalkthrough.cs)

The planning validator passed for 9 phases, 49 stable phase tasks and 1170 links. Its 12 unit tests and `git diff --check` passed.

Native network traffic, system network settings, UAC, clipboard, Narrator, physical DPI and ordinary portable startup are NOT RUN. Owner acceptance remains pending.
