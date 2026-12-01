<#
.SYNOPSIS
  Self-test of the signing code path WITHOUT a real certificate (CI). Proves two things:
    1. signing.ps1 really signs a file (signtool, by thumbprint, from the user store), and
    2. a signature from an untrusted certificate is never treated as "signed" for a release.

.DESCRIPTION
  Creates a throwaway self-signed code-signing certificate in the current user's store (not trusted anywhere), signs a
  COPY of the published ObsidianMM.exe in a temp folder, checks the result, then deletes the copy and the certificate.
  The release files are never touched, and nothing signed here is ever shipped.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $ReleaseDirectory
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'signing.ps1')

function Fail([string] $message) { Write-Host "::error::$message"; throw $message }
function Pass([string] $message) { Write-Host "PASS $message" }

# Without the owner's secrets there is no signing configuration, so packages are built "-unsigned".
$saved = $env:OBSIDIANMM_SIGN_PFX_BASE64
$env:OBSIDIANMM_SIGN_PFX_BASE64 = $null
try {
    if ($null -ne (Get-SigningConfig)) { Fail 'Get-SigningConfig returned a configuration without a certificate.' }
}
finally {
    $env:OBSIDIANMM_SIGN_PFX_BASE64 = $saved
}
Pass 'no certificate configured means no signing configuration'

$work = Join-Path ([IO.Path]::GetTempPath()) ('obsidianmm-signing-test-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
$cert = New-SelfSignedCertificate -Type CodeSigningCert -Subject 'CN=ObsidianMM signing self-test (NOT TRUSTED)' `
    -CertStoreLocation Cert:\CurrentUser\My -NotAfter (Get-Date).AddDays(1)
try {
    $copy = Join-Path $work 'ObsidianMM.exe'
    Copy-Item (Join-Path $ReleaseDirectory 'publish\ObsidianMM\ObsidianMM.exe') $copy
    if ((Get-SignatureState $copy).State -ne 'unsigned') { Fail 'The published exe already carries a signature in an unsigned build.' }

    Invoke-Sign ([pscustomobject]@{ Thumbprint = $cert.Thumbprint; TimestampUrl = $null; Test = $true }) @($copy)
    $state = Get-SignatureState $copy
    if ($state.Thumbprint -ne $cert.Thumbprint) { Fail "The copy was not signed by the test certificate (signer: $($state.Thumbprint))." }
    if ($state.State -eq 'signed') { Fail 'A signature from an untrusted test certificate was reported as signed.' }
    Pass "signing.ps1 signed a copy with the test certificate; Windows reports '$($state.State)', not signed"

    $refused = $false
    try { Assert-ReleaseSigned @($copy) } catch { $refused = $true; Write-Host "  refused as expected: $($_.Exception.Message)" }
    if (-not $refused) { Fail 'Assert-ReleaseSigned accepted an untrusted signature.' }
    Pass 'a test-certificate signature is refused as a release signature'
}
finally {
    Remove-Item "Cert:\CurrentUser\My\$($cert.Thumbprint)" -ErrorAction SilentlyContinue
    Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
}
if (Test-Path "Cert:\CurrentUser\My\$($cert.Thumbprint)") { Fail 'The test certificate was not removed.' }
Pass 'test certificate and signed copy removed'
