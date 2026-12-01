<#
.SYNOPSIS
  Fails if any Markdown file in the repository links to a file or folder that doesn't exist.

.DESCRIPTION
  Checks relative links of the form [text](path) and [text](path#anchor) in every *.md file outside .git, bin and obj.
  Web links (http, https, mailto) and same-page anchors (#...) are not checked. Run from anywhere:
    pwsh tools/dev/test-doc-links.ps1
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$skip = '[\\/](\.git|bin|obj|node_modules)[\\/]'
$files = @(Get-ChildItem $root -Recurse -File -Filter *.md | Where-Object { $_.FullName -notmatch $skip })
$broken = [System.Collections.Generic.List[string]]::new()
$checked = 0

foreach ($file in $files) {
    $text = Get-Content $file.FullName -Raw
    # Ignore code blocks and inline code, where brackets are not links.
    $text = [regex]::Replace($text, '(?s)```.*?```', '')
    $text = [regex]::Replace($text, '`[^`\r\n]*`', '')
    foreach ($m in [regex]::Matches($text, '\]\(([^)\s]+)(?:\s+"[^"]*")?\)')) {
        $target = $m.Groups[1].Value
        if ($target -match '^(https?:|mailto:|#)') { continue }
        $path = [Uri]::UnescapeDataString(($target -split '#', 2)[0])
        if (-not $path) { continue }
        $checked++
        $full = [IO.Path]::GetFullPath((Join-Path $file.DirectoryName $path))
        if (-not (Test-Path -LiteralPath $full)) {
            $broken.Add(("{0}: {1}" -f [IO.Path]::GetRelativePath($root, $file.FullName), $target))
        }
    }
}

if ($broken.Count) {
    $broken | ForEach-Object { Write-Host "::error::Broken link in $_" }
    throw "$($broken.Count) broken documentation link(s)."
}
Write-Host "PASS $checked relative link(s) in $($files.Count) Markdown file(s) all resolve"
