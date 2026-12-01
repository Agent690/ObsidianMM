<#
.SYNOPSIS
  Authenticode signing helpers for release packaging (dot-source this file). Signing happens ONLY with a certificate
  the owner provides; nothing is ever called "signed" unless Windows reports the signature as Valid.

.DESCRIPTION
  Configuration comes from environment variables, set from GitHub Actions secrets by the owner:
    OBSIDIANMM_SIGN_PFX_BASE64     the code-signing certificate (.pfx), base64
    OBSIDIANMM_SIGN_PFX_PASSWORD   its password
    OBSIDIANMM_SIGN_TIMESTAMP_URL  RFC 3161 timestamp server of the certificate's issuer (required with a real certificate)
  Without them, Get-SigningConfig returns $null and every package is built and named "-unsigned".
  The certificate is imported into the current user's store and used by thumbprint, so the password never appears on a
  command line. Remove-SigningCertificate removes it again.
#>

Set-StrictMode -Version Latest

function Find-SignTool {
    $kits = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
    $tool = Get-ChildItem $kits -Recurse -Filter signtool.exe -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -match '\\x64\\' } | Sort-Object FullName -Descending | Select-Object -First 1
    if (-not $tool) { throw 'signtool.exe (Windows SDK) was not found.' }
    return $tool.FullName
}

function Get-SigningConfig {
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSAvoidUsingConvertToSecureStringWithPlainText', '',
        Justification = 'The password arrives from a CI secret in an environment variable; it is only converted for Import-PfxCertificate and never stored or printed.')]
    [CmdletBinding()]
    param()
    if (-not $env:OBSIDIANMM_SIGN_PFX_BASE64) { return $null }
    if (-not $env:OBSIDIANMM_SIGN_TIMESTAMP_URL) {
        throw 'OBSIDIANMM_SIGN_TIMESTAMP_URL must be set when signing with a real certificate (signatures must outlive the certificate).'
    }
    $pfx = Join-Path ([IO.Path]::GetTempPath()) ('obsidianmm-sign-' + [guid]::NewGuid().ToString('N') + '.pfx')
    try {
        [IO.File]::WriteAllBytes($pfx, [Convert]::FromBase64String($env:OBSIDIANMM_SIGN_PFX_BASE64))
        $password = ConvertTo-SecureString $env:OBSIDIANMM_SIGN_PFX_PASSWORD -AsPlainText -Force
        $cert = Import-PfxCertificate -FilePath $pfx -CertStoreLocation Cert:\CurrentUser\My -Password $password
    }
    finally {
        Remove-Item $pfx -Force -ErrorAction SilentlyContinue
    }
    return [pscustomobject]@{ Thumbprint = $cert.Thumbprint; TimestampUrl = $env:OBSIDIANMM_SIGN_TIMESTAMP_URL; Test = $false }
}

function Invoke-Sign([object] $Config, [string[]] $Files) {
    $signtool = Find-SignTool
    $arguments = @('sign', '/fd', 'SHA256', '/sha1', $Config.Thumbprint, '/s', 'My')
    if ($Config.TimestampUrl) { $arguments += @('/tr', $Config.TimestampUrl, '/td', 'SHA256') }
    & $signtool @arguments @Files
    if ($LASTEXITCODE -ne 0) { throw "signtool failed with exit code $LASTEXITCODE." }
}

<#
  "Valid" from Windows is the only status that counts as signed for a release. A signature from an untrusted or test
  certificate is reported separately and never makes a package "signed".
#>
function Get-SignatureState([string] $File) {
    $sig = Get-AuthenticodeSignature -FilePath $File
    $state = switch ($sig.Status) {
        'Valid' { 'signed' }
        'NotSigned' { 'unsigned' }
        default { if ($sig.SignerCertificate) { "signature-not-trusted ($($sig.Status))" } else { "unsigned ($($sig.Status))" } }
    }
    return [pscustomobject]@{ State = $state; Thumbprint = $(if ($sig.SignerCertificate) { $sig.SignerCertificate.Thumbprint } else { $null }) }
}

function Assert-ReleaseSigned([string[]] $Files) {
    foreach ($f in $Files) {
        $s = Get-SignatureState $f
        if ($s.State -ne 'signed') { throw "$(Split-Path $f -Leaf) is not validly signed ($($s.State)); refusing to call this build signed." }
    }
}

function Remove-SigningCertificate([object] $Config) {
    if ($Config -and $Config.Thumbprint) {
        Remove-Item "Cert:\CurrentUser\My\$($Config.Thumbprint)" -ErrorAction SilentlyContinue
    }
}

<# Command for Inno Setup's SignTool directive ($f is replaced by Inno with the file to sign). #>
function Get-InnoSignCommand([object] $Config) {
    $signtool = Find-SignTool
    $command = "`"$signtool`" sign /fd SHA256 /sha1 $($Config.Thumbprint) /s My"
    if ($Config.TimestampUrl) { $command += " /tr $($Config.TimestampUrl) /td SHA256" }
    return "$command `$f"
}
