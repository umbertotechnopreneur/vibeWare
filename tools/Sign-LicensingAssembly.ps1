# SPDX-License-Identifier: MIT
<#
.SYNOPSIS
Signs and verifies the managed licensing assembly with the owner's Certum certificate.
#>
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Path)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if (-not $IsWindows) { throw 'Authenticode signing requires Windows.' }

$binary = Get-Item -LiteralPath $Path
if ($binary.Name -cne 'VibeWare.Licensing.dll' -or $binary.LinkType) { throw 'Expected the built licensing assembly.' }
$configuredThumbprint = $env:VIBEWARE_RELEASE_CERTIFICATE_THUMBPRINT
$valid = @(Get-ChildItem -Path Cert:\CurrentUser\My -CodeSigningCert | Where-Object {
    $_.Subject -match '(?:^|,\s*)CN=Open Source Developer Umberto Giacobbi(?:,|$)' -and
    $_.Issuer -match 'Certum' -and $_.HasPrivateKey -and $_.NotBefore -le [datetime]::Now -and
    $_.NotAfter -ge [datetime]::Now -and (!$configuredThumbprint -or $_.Thumbprint -ieq $configuredThumbprint)
})
if ($valid.Count -ne 1) {
    throw 'Connect the official Certum certificate in SimplySign. If multiple certificates are available, configure VIBEWARE_RELEASE_CERTIFICATE_THUMBPRINT.'
}

$sdkRoot = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits/10/bin'
$sdkHost = if ([Runtime.InteropServices.RuntimeInformation]::OSArchitecture -eq 'Arm64') { 'arm64' } else { 'x64' }
$sdk = Get-ChildItem -LiteralPath $sdkRoot -Directory | Where-Object {
    $_.Name -match '^10\.0\.\d+\.0$' -and (Test-Path -LiteralPath (Join-Path $_.FullName "$sdkHost/SignTool.exe"))
} | Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
if (-not $sdk) { throw 'The Windows SDK SignTool was not found.' }

$signTool = Join-Path $sdk.FullName "$sdkHost/SignTool.exe"
$thumbprint = $valid[0].Thumbprint
& $signTool sign /s My /sha1 $thumbprint /fd SHA256 /tr http://time.certum.pl /td SHA256 $binary.FullName
if ($LASTEXITCODE -ne 0) { throw 'Signing the licensing DLL failed.' }
& $signTool verify /pa /all $binary.FullName
if ($LASTEXITCODE -ne 0) { throw 'Windows could not verify the licensing DLL signature.' }
$signature = Get-AuthenticodeSignature -LiteralPath $binary.FullName
if ($signature.Status -ne 'Valid' -or $signature.SignatureType -ne 'Authenticode' -or
    $signature.SignerCertificate.Thumbprint -ine $thumbprint -or -not $signature.TimeStamperCertificate) {
    throw 'Expected a valid timestamped Certum signature on the licensing DLL.'
}
