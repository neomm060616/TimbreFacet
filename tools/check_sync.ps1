# Single-source guard for TimbreFacet release builds.
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$ver=(Get-Content -LiteralPath (Join-Path $root 'VERSION') -Raw).Trim()
if($ver -notmatch '^\d+\.\d+\.\d+$'){Write-Error "VERSION invalid: $ver";exit 1}
$web=Join-Path $root 'webui\workbench.py'
$fallback=Join-Path $root 'tools\workbench.py'
if(!(Test-Path -LiteralPath $web) -or !(Test-Path -LiteralPath $fallback)){Write-Error 'workbench.py missing';exit 1}
$h1=(Get-FileHash -Algorithm SHA256 -LiteralPath $web).Hash.ToLowerInvariant()
$h2=(Get-FileHash -Algorithm SHA256 -LiteralPath $fallback).Hash.ToLowerInvariant()
if($h1 -ne $h2){Write-Error "workbench.py drift: webui=$h1 tools=$h2";exit 1}
$checks=@(
 @{Path='CHANGELOG.md';Needle="[$ver]"},
 @{Path="CHANGELOG-$ver.md";Needle="[$ver]"},
 @{Path='README.md';Needle=$ver},
 @{Path='MODEL_GUIDE.md';Needle='rvc_webui'}
)
foreach($c in $checks){
 $p=Join-Path $root $c.Path
 if(!(Test-Path -LiteralPath $p)){Write-Error "missing $($c.Path)";exit 1}
 $text=Get-Content -LiteralPath $p -Raw -Encoding UTF8
 if($text.IndexOf($c.Needle,[StringComparison]::OrdinalIgnoreCase) -lt 0){Write-Error "$($c.Path) does not contain $($c.Needle)";exit 1}
}
if(Test-Path -LiteralPath (Join-Path $root 'docs\MODEL_GUIDE.md')){Write-Error 'duplicate docs/MODEL_GUIDE.md must not exist';exit 1}
Write-Host "check_sync OK: VERSION=$ver workbench sha256=$h1"
exit 0
