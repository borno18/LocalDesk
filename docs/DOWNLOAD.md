# Install LocalDesk v1.0.0 on Windows

LocalDesk runs on Windows 11 x64. Use Safari on an iPad connected to the same
trusted LAN. The ZIP includes the x64 .NET runtime and the web app. Initial
setup downloads dependencies. Streaming and remote input run over your LAN.

## 1. Extract the ZIP and install dependencies

Extract the full archive to a folder you can write to. Open PowerShell there
and run these commands as your regular Windows user:

```powershell
.\scripts\install-release-dependencies.ps1
winget install --id BtbN.FFmpeg.GPL.Shared.8.0 --exact
```

The script retrieves the managed DLLs from NuGet and checks each assembly
against the SHA-256 digest from the release build. WinGet installs the FFmpeg
shared libraries separately. Reopen PowerShell after installing FFmpeg.

## 2. Configure HTTPS

Use a server certificate with the PC's LAN address in its Subject Alternative
Name and an issuing CA that the iPad trusts. If you already have a certificate,
skip to the launch commands in step 3.

To create a dedicated local CA and a server certificate, set `$lanIp` to the PC's
actual LAN address and run the following in PowerShell. Run this setup once per
certificate. The files are saved in your local app data.

```powershell
$lanIp = '<PC-LAN-IP>'
$certDir = New-Item -ItemType Directory -Force -Path (Join-Path $env:LOCALAPPDATA 'LocalDesk/TLS')
$certificateStore = 'Cert:\CurrentUser\My'
$ca = New-SelfSignedCertificate -Type Custom -Subject 'CN=LocalDesk LAN Root' `
    -CertStoreLocation $certificateStore -KeyExportPolicy NonExportable `
    -KeyUsage CertSign, CRLSign -TextExtension '2.5.29.19={critical}{text}CA=1&pathlength=0' `
    -NotAfter (Get-Date).AddYears(2)
$server = New-SelfSignedCertificate -Type Custom -Subject "CN=$lanIp" `
    -CertStoreLocation $certificateStore -Signer $ca -KeyExportPolicy Exportable `
    -KeyUsage DigitalSignature, KeyEncipherment `
    -TextExtension @("2.5.29.17={text}IPAddress=$lanIp", '2.5.29.37={text}1.3.6.1.5.5.7.3.1') `
    -NotAfter (Get-Date).AddDays(365)
$pfxPassword = Read-Host 'Choose a password for the server certificate' -AsSecureString
Export-PfxCertificate -Cert $server -FilePath (Join-Path $certDir.FullName 'localdesk.pfx') -Password $pfxPassword
Export-Certificate -Cert $ca -FilePath (Join-Path $certDir.FullName 'localdesk-root.cer')
```

Transfer only `localdesk-root.cer` to your iPad using a trusted method. Install the
certificate profile and enable full trust for it under **Settings → General →
About → Certificate Trust Settings**. Keep the PFX and its password on the
Windows host. If the PC's LAN address changes, the server certificate must match
the new address. [Apple's certificate trust instructions](https://support.apple.com/en-us/102390)

## 3. Start and pair

1. From an administrator PowerShell session in the extracted folder, run
   `.\scripts\setup-firewall.ps1` once. Use the trusted LAN and leave router port
   forwarding disabled.
2. From regular PowerShell in the extracted folder, set the certificate path and
   enter its password when prompted:

   ```powershell
   $env:ASPNETCORE_Kestrel__Certificates__Default__Path = Join-Path $env:LOCALAPPDATA 'LocalDesk/TLS/localdesk.pfx'
   $certPassword = Read-Host 'Certificate password' -AsSecureString
   $env:ASPNETCORE_Kestrel__Certificates__Default__Password = [Net.NetworkCredential]::new('', $certPassword).Password
   try { .\Start-LocalDesk.cmd } finally { Remove-Item Env:ASPNETCORE_Kestrel__Certificates__Default__Password }
   ```

3. Open the HTTPS LAN address printed by the host in Safari, enter the pairing
   code, and tap **Pair & Connect**. To install the web app, tap **Share →
   Add to Home Screen**.

The optional external display and native touch features still need
physical-device testing. See the [iPad guide](https://github.com/borno18/LocalDesk/blob/v1.0.0/docs/IPAD_DISPLAY.md) for driver
setup and the acceptance checklist.
