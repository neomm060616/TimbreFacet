$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$projectRoot=$root; . (Join-Path $PSScriptRoot '_portable.ps1'); $rt=$runtimeDirectory
if(!(Test-Path (Join-Path $rt 'TimbreFacet.exe'))){throw '请先构建 release\免安装版'}
$base=Join-Path $root ('build\migration-'+[guid]::NewGuid().ToString('N'))
$env:TF_PROBE_HOME=Join-Path $base '0.1.3\Guest'
foreach($version in '0.1.2','0.1.0'){
 $folder=Join-Path $base "$version\Guest"
 New-Item -ItemType Directory -Force -Path $folder|Out-Null
 $seed=Join-Path $root 'build\probe-profile\0.1.3\Guest\preferences.json'
 if(!(Test-Path $seed)){throw 'Generate the isolated probe profile first'}
 $prefs=Get-Content $seed -Raw -Encoding UTF8|ConvertFrom-Json
 if($version -eq '0.1.0'){$prefs.ai.k=$prefs.ai.k[0..25];$prefs.current.mix.k=$prefs.current.mix.k[0..25]}
 $prefs|ConvertTo-Json -Depth 60|Set-Content (Join-Path $folder 'preferences.json') -Encoding utf8
}
$newDir=Join-Path $base '0.1.3\Guest';$new=Join-Path $newDir 'preferences.json'
$old11Dir=Join-Path $base '0.1.2\Guest';$old11=Join-Path $old11Dir 'preferences.json'
$old10=Join-Path $base '0.1.0\Guest\preferences.json'
$tmp=Join-Path $env:TEMP ('tf12-mig-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $tmp | Out-Null
$hadNew=Test-Path $new;if($hadNew){Copy-Item -LiteralPath $new -Destination (Join-Path $tmp 'new.json') -Force}
$had11=Test-Path $old11;if($had11){Copy-Item -LiteralPath $old11 -Destination (Join-Path $tmp 'old11.json') -Force}
$theme11=Join-Path $old11Dir 'ThemeImages';$hadTheme=Test-Path $theme11
if($hadTheme){Copy-Item -LiteralPath $theme11 -Destination (Join-Path $tmp 'themes11') -Recurse -Force}
$had10=Test-Path $old10;if($had10){Copy-Item -LiteralPath $old10 -Destination (Join-Path $tmp 'old10.json') -Force}
if(!$had11 -and !$had10){throw '没有可用的 0.1.2/0.1.0 基准配置'}
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$fx\csc.exe" /nologo /platform:x64 /codepage:65001 "/lib:$fx\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Net.dll "/out:$(Join-Path $root 'build\config_probe.exe')" (Join-Path $PSScriptRoot 'config_probe.cs') | Out-Null
if($LASTEXITCODE){throw 'probe compile failed'}
function RunProbe {
 Push-Location $rt
 try{ & (Join-Path $root 'build\config_probe.exe') 2>&1; $script:code=$LASTEXITCODE } finally { Pop-Location }
}
try{
 if($had11){
  New-Item -ItemType Directory -Force -Path $theme11 | Out-Null
  Set-Content -LiteralPath (Join-Path $theme11 'tf12-test.txt') -Value 'theme' -Encoding UTF8
  $h11=(Get-FileHash -Algorithm SHA256 -LiteralPath $old11).Hash
  if(Test-Path $new){Remove-Item -LiteralPath $new -Force}
  RunProbe
  if($code -ne 0){throw '0.1.2 -> 0.1.3 probe failed'}
  $h11b=(Get-FileHash -Algorithm SHA256 -LiteralPath $old11).Hash
  if($h11 -ne $h11b){throw '0.1.2 preferences was modified'}
  if(!(Test-Path $new)){throw '0.1.3 preferences not created'}
  $m=Get-Content $new -Raw -Encoding UTF8|ConvertFrom-Json
  if($m.ai.k.Length -ne 29 -or $m.current.mix.k.Length -ne 29){throw 'migrated k length not 29'}
  if(!(Test-Path (Join-Path $newDir 'ThemeImages\tf12-test.txt'))){throw 'ThemeImages not migrated'}
 }else{Write-Host '0.1.2 基准不存在，跳过 0.1.2 分支'}
 if($had10){
  $h10=(Get-FileHash -Algorithm SHA256 -LiteralPath $old10).Hash
  if($had11){Rename-Item -LiteralPath $old11 -NewName 'preferences.json.tf12-hidden'}
  if(Test-Path $new){Remove-Item -LiteralPath $new -Force}
  RunProbe
  if($code -ne 0){throw '0.1.0 -> 0.1.3 probe failed'}
  $h10b=(Get-FileHash -Algorithm SHA256 -LiteralPath $old10).Hash
  if($h10 -ne $h10b){throw '0.1.0 preferences was modified'}
  $m10=Get-Content $new -Raw -Encoding UTF8|ConvertFrom-Json
  if($m10.ai.k.Length -ne 29){throw '0.1.0 26->29 migration failed'}
  if($had11){Rename-Item -LiteralPath (Join-Path $old11Dir 'preferences.json.tf12-hidden') -NewName 'preferences.json'}
 }
} finally {
 if($had11){Copy-Item -LiteralPath (Join-Path $tmp 'old11.json') -Destination $old11 -Force -ErrorAction SilentlyContinue}
 if($had10){Copy-Item -LiteralPath (Join-Path $tmp 'old10.json') -Destination $old10 -Force -ErrorAction SilentlyContinue}
 if($hadNew){Copy-Item -LiteralPath (Join-Path $tmp 'new.json') -Destination $new -Force -ErrorAction SilentlyContinue}else{Remove-Item -LiteralPath $new -Force -ErrorAction SilentlyContinue}
 Remove-Item -LiteralPath $theme11 -Recurse -Force -ErrorAction SilentlyContinue
 if($hadTheme){Copy-Item -LiteralPath (Join-Path $tmp 'themes11') -Destination $theme11 -Recurse -Force -ErrorAction SilentlyContinue}
 Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue
}
Write-Host 'PASS chain migration: 0.1.2/0.1.0 -> 0.1.3 read-only copy, ThemeImages, 26/29 -> 29'
exit 0
