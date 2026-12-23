# AutoDNS

<img src="Assets/AutoDNS.png" width="96" height="96" alt="Blue globe with a check mark">

A Windows 11 x64 private DNS utility by [Danilo Stoletovic](https://danilostoletovic.com). MIT licensed. [Privacy](PRIVACY.md).

[Download the latest Windows release](https://github.com/danilostoletovic/AutoDNS/releases/latest). Use a machine you control. Record the current DNS settings before the first live test. Real adapter writes, UAC and uninstall recovery need acceptance testing.

## Install and use

Run AutoDNS-Setup-win-x64.exe for a per-user Start menu installation, or extract AutoDNS-win-x64.zip and open AutoDNS.exe. The self-contained build includes .NET. Keep the executable in a trusted directory. Local builds are unsigned.

1. Connect the physical Wi-Fi and Ethernet adapters to manage. Open AutoDNS normally. Choose a provider and press **Turn ON**. Approve Windows elevation to apply the settings immediately.
2. Use **Test connection** to request a Windows DNS lookup. Change provider with **Apply changes**. Reopen and apply once to include a newly connected adapter. Close the window to exit completely.
3. **Turn OFF** restores the original state. An originally automatic interface resumes network DNS. Manual settings return to their previous addresses and supported DoH properties. OFF means AutoDNS has no managed entries. It does not force DHCP over someone else's configuration.

Windows handles DNS over HTTPS (DoH), unlike Android's usual DNS over TLS. AutoDNS requests a manual HTTPS template without UDP fallback on each configured server. When a network blocks HTTPS to that resolver, DNS can fail. Turn OFF before signing in at a captive portal, then re-enable after login.

### Presets

|Provider|IPv4|IPv6|HTTPS template|
|---|---|---|---|
|[Cloudflare](https://developers.cloudflare.com/1.1.1.1/infrastructure/network-operators/) (default)|1.1.1.1, 1.0.1.1|2606:4700:4700::1111, 2606:4700:4700::1001|https://cloudflare-dns.com/dns-query|
|[Google Public DNS](https://developers.google.com/speed/public-dns/docs/doh)|8.8.8.8, 8.8.4.4|2001:4860:4860::8888, 2001:4860:4860::8844|https://dns.google/dns-query|
|[Quad9](https://docs.quad9.net/services/)|9.9.9.9, 149.112.112.112|2620:fe::fe, 2620:fe::9|https://dns.quad9.net/dns-query|
|[AdGuard DNS](https://adguard-dns.io/en/public-dns.html)|94.140.14.14, 94.140.15.15|2a10:50c0::ad1:ff, 2a10:50c0::ad2:ff|https://dns.adguard-dns.com/dns-query|

Custom accepts up to eight distinct IPs separated by commas or spaces. Supply each enabled address family and a public HTTPS hostname with a path on port 443. No credentials, fragments, query strings or URI variables. Use a provider you trust. AutoDNS cannot verify who operates an arbitrary endpoint.

## Design and limitations

A single .NET 10 WinForms executable uses [GetInterfaceDnsSettings](https://learn.microsoft.com/en-us/windows/win32/api/netioapi/nf-netioapi-getinterfacednssettings), SetInterfaceDnsSettings and [version 3 interface properties](https://learn.microsoft.com/en-us/windows/win32/api/netioapi/ns-netioapi-dns_interface_settings3). Each adapter GUID and IP family has a separate snapshot. The program reads back ordered addresses, templates and [DoH flags](https://learn.microsoft.com/en-us/windows/win32/api/netioapi/ns-netioapi-dns_doh_server_settings). A seven-second cache-bypassing system lookup checks availability. One successful lookup cannot prove the transport or reachability of every resolver. Windows policy, other adapters, browser settings or a VPN can change the actual resolution path.

[Static DNS is an interface setting](https://learn.microsoft.com/en-us/powershell/module/dnsclient/set-dnsclientserveraddress) overriding DHCP. The same adapter keeps it across different Wi-Fi networks. Reconnection, startup, logon and resume normally require no reapplication. Driver replacement, a new GUID, Windows reset or an outside tool can change coverage. Reopen to inspect current status. The window does not watch for changes.

We considered boot and logon triggers and [event subscriptions](https://learn.microsoft.com/en-us/windows/win32/taskschd/taskschedulerschema-eventtrigger-triggergroup-element) for NetworkProfile connection, device arrival and Power-Troubleshooter resume. These can fire before network readiness and do not convey consent for new hardware. No scheduler entry, service, tray process, recurring timer or --scheduled command exists. No AutoDNS code runs between executions.

The hardware filter uses GetIfEntry2, type and name checks. Domain membership, selected MDM and NRPT keys, profile DNS, unsupported server properties, local stub servers and suspected active VPNs can block changes. Detection is conservative and incomplete. Avoid managed PCs or DNS controlled by another application. A VPN added later is not monitored. Previously managed offline devices must still be visible to Windows. Provider changes require all managed families to be present.

The UI requests runas only for a change. The same executable accepts a validated provider or a restore request and serializes machine changes with a global mutex. It journals before writing and tries to reverse a failed operation. This is best effort across independent Windows calls. Interrupted work can require **Retry restore**. No privileged operation trusts the JSON mirror. A normal unelevated change writes it atomically to %LOCALAPPDATA%\AutoDNS\preferences.json. The authoritative machine-wide Recovery value is in HKLM\SOFTWARE\Danilo Stoletovic\AutoDNS. All installations and users share it. Another administrator can restore or switch providers. The local copy can become stale.

## Recovery

1. Disconnect a conflicting VPN, reconnect missing adapters and select **Turn OFF** or **Retry restore**. Alternatively run AutoDNS.exe --disable and accept UAC. An outside change to the same DNS fields blocks automatic overwrite. If the original settings are already back, retry to clear the entry.
2. If needed, inspect the protected snapshot in 64-bit PowerShell. Match Link.Id to InterfaceGuid and V6 to the address family. Keep recovery data private.

~~~powershell
Get-NetAdapter -IncludeHidden | Select-Object Name,InterfaceGuid
(Get-ItemPropertyValue 'HKLM:\SOFTWARE\Danilo Stoletovic\AutoDNS' Recovery | ConvertFrom-Json).Entries | ConvertTo-Json -Depth 10
~~~

3. Open Settings → Network & internet → Wi-Fi or Ethernet → Hardware properties → DNS server assignment → Edit. Empty Original.Servers means automatic for that family. For static settings restore each address in order and the corresponding encryption setting. Encryption.Index is zero-based. Flag 1 uses the Windows automatic template, 2 uses the saved manual Template, and 4 permits fallback. For mixed assignment, additional servers, complex flags or managed settings ask an administrator to restore the exact snapshot. Avoid resetting all adapters.
4. Verify resolution, reopen and retry restoration. Keep the record if an interface is missing or differs. The Inno uninstaller runs --disable and stops on failure. Restore before deleting a portable copy or removing the Store package. If already removed, reinstall a trusted copy or use the manual procedure.

## Build and validation

Use PowerShell 7, Windows 11 x64, a .NET 10 capable SDK and Windows SDK MakeAppx. Use a fresh output folder on repeated packaging runs. The icon is checked in. Regenerate with ./scripts/Draw-Logo.ps1.

~~~powershell
dotnet build AutoDNS.csproj -c Release -warnaserror
$dll = 'bin/Release/net10.0-windows/AutoDNS.dll'
dotnet $dll --self-test
dotnet $dll --status
dotnet $dll --test-dns
dotnet $dll --render-ui artifacts/preview
./scripts/Test-ReleaseTools.ps1
./scripts/Build-Portable.ps1 -Tag v1.0.1
./scripts/Install-InnoCompiler.ps1
$exe = 'artifacts/release/AutoDNS.exe'
./scripts/Build-Installer.ps1 -Tag v1.0.1 -Executable $exe -CompilerPath artifacts/inno-tools/compiler/ISCC.exe
./scripts/Build-Store.ps1 -Tag v1.0.1 -Executable $exe
./scripts/Write-Hashes.ps1 -Files $exe,artifacts/release/AutoDNS-win-x64.zip,artifacts/installer/AutoDNS-Setup-win-x64.exe,artifacts/store/AutoDNS-1.0.1.0-x64.msix -Output artifacts/SHA256SUMS.txt
~~~

If the SDK is outside its standard installation directory, pass -MakeAppxPath with the full path to the x64 MakeAppx.exe. The Inno script installs the hash-pinned compiler per user. Alternatively supply your own ISCC.exe. Check Inno licensing before commercial distribution. Use the EXE for changes. For WinExe diagnostic output pipe through Out-String or use the DLL as above. Exit 0 means success, 1 indicates cancellation or failure, 2 indicates invalid input.

The [AutoBright](https://github.com/danilostoletovic/AutoBright) release tooling was adapted for AutoDNS. GitHub Actions builds pushes and PRs. Stable vMAJOR.MINOR.PATCH tags produce downloadable artifacts with SHA-256 sums. GitHub Actions publishes the EXE, ZIP, installer and checksums after a successful stable tag build. When Store packaging is enabled, the release also includes the unsigned MSIX as a separate download for Partner Center submission. To resume an unpublished release, run Build and release on main with the successful tag run ID. No workflow creates tags.

## Manual acceptance checklist

- [ ] Record automatic, static and existing encrypted settings separately for IPv4 and IPv6. Cancel UAC and verify no change. Approve UAC and verify the provider applies without another prompt.
- [ ] Enable each preset and custom on a disposable network. Inspect Windows DNS settings and use a packet capture with a fresh lookup to verify HTTPS and no plaintext fallback. Block the endpoint and check rollback.
- [ ] Switch providers twice. Verify OFF restores the exact original addresses, template mode and fallback. Repeat after a simulated interruption, external edit and missing adapter.
- [ ] Test Wi-Fi, Ethernet, simultaneous connections, newly attached USB Ethernet, disabled address families, reconnect, reboot, sleep and resume. Check no AutoDNS processes or tasks remain after closing.
- [ ] Exercise captive portal recovery, VPN, split DNS, Group Policy, MDM and a non-admin account. Verify excluded adapters stay untouched.
- [ ] Check keyboard operation, high contrast, dark/light and 100–200% scaling. Test installer upgrades, failed cleanup and successful uninstall. Test Store behaviors above separately.
