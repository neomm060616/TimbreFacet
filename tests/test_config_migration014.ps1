$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$projectRoot=$root; . (Join-Path $PSScriptRoot '_portable.ps1'); $rt=$runtimeDirectory
if(!(Test-Path (Join-Path $rt 'TimbreFacet.exe'))){throw '请先构建 release\0.1.4\免安装版'}
$base=Join-Path $root ('build\rc1-config-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $base | Out-Null
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$probe=Join-Path $root 'build\config014_probe.exe'
& "$fx\csc.exe" /nologo /platform:x64 /codepage:65001 "/lib:$fx\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Net.dll "/out:$probe" (Join-Path $PSScriptRoot 'config014_probe.cs') | Out-Null
if($LASTEXITCODE){throw 'config014 probe compile failed'}
$seed=Join-Path $root 'build\probe-profile\0.1.3\Guest\preferences.json'
if(!(Test-Path -LiteralPath $seed)){throw "缺少 0.1.3 配置 seed: $seed"}
function Invoke-ConfigProbe([string]$homeDir){
 $env:TF_PROBE_HOME=$homeDir
 Push-Location $rt
 try{ $out=@(& $probe 2>&1 | ForEach-Object { "$_" }); $code=$LASTEXITCODE } finally { Pop-Location; Remove-Item Env:\TF_PROBE_HOME -ErrorAction SilentlyContinue }
 if($code -ne 0){ Write-Host ($out -join "`n"); throw "config probe failed code=$code home=$homeDir" }
 $kv=@{}
 foreach($line in $out){ if($line -match '^([A-Za-z0-9_]+)=(.*)$'){ $kv[$Matches[1]]=$Matches[2] } }
 if(!$kv.ContainsKey('canSave')){ Write-Host ($out -join "`n"); throw 'config probe produced no key=value output' }
 return $kv
}
function Assert-Eq($kv,$key,$expected,$label){
 if("$($kv[$key])" -ne "$expected"){ throw "$label : $key expected [$expected] got [$($kv[$key])]" }
 Write-Host "PASS $label : $key=$($kv[$key])"
}
try{
 # A. No config: defaults are usable and new rc.1 fields exist with safe defaults.
 $fresh=Join-Path $base 'fresh\0.1.4\Guest'
 $kv=Invoke-ConfigProbe $fresh
 Assert-Eq $kv 'canSave' 'True' 'A no-config'
 Assert-Eq $kv 'aiLen' '29' 'A no-config'
 Assert-Eq $kv 'palette' '0' 'A no-config'
 Assert-Eq $kv 'dark' 'False' 'A no-config'
 Assert-Eq $kv 'inferShare' 'False' 'A no-config'
 Assert-Eq $kv 'inferMixNull' 'True' 'A no-config'
 Assert-Eq $kv 'taskHist' '0' 'A no-config'
 Assert-Eq $kv 'logged' 'True' 'A no-config'

 # B. 0.1.3 preferences + theme images + preset/voice/import entries are copied read-only.
 $legacyRoot=Join-Path $base 'legacy'
 $oldDir=Join-Path $legacyRoot '0.1.3\Guest'; New-Item -ItemType Directory -Force -Path $oldDir | Out-Null
 $j=Get-Content -LiteralPath $seed -Raw -Encoding UTF8|ConvertFrom-Json
 $j.palette=2; $j.dark=$true; $j.aiName='旧音色A'
 $aiCopy=$j.ai|ConvertTo-Json -Depth 20|ConvertFrom-Json
 $j.voices|Add-Member -NotePropertyName '旧音色A' -NotePropertyValue $aiCopy
 $j.presets|Add-Member -NotePropertyName 'QA旧预设' -NotePropertyValue ([pscustomobject]@{ values=@(-3,-2,90,1,1,0,1); mix=$aiCopy; schemaVersion=1 })
 $j.imports|Add-Member -NotePropertyName 'qa-model' -NotePropertyValue 'C:\旧 路径\模型.onnx'
 $oldPrefs=Join-Path $oldDir 'preferences.json'
 $j|ConvertTo-Json -Depth 60|Set-Content -LiteralPath $oldPrefs -Encoding UTF8
 New-Item -ItemType Directory -Force -Path (Join-Path $oldDir 'ThemeImages') | Out-Null
 Set-Content -LiteralPath (Join-Path $oldDir 'ThemeImages\old-theme.txt') -Value 'theme' -Encoding UTF8
 $oldHash=(Get-FileHash -Algorithm SHA256 -LiteralPath $oldPrefs).Hash
 $newDir=Join-Path $legacyRoot '0.1.4\Guest'
 $kv=Invoke-ConfigProbe $newDir
 Assert-Eq $kv 'canSave' 'True' 'B 0.1.3 -> 0.1.4'
 Assert-Eq $kv 'aiLen' '29' 'B 0.1.3 -> 0.1.4'
 Assert-Eq $kv 'palette' '2' 'B 0.1.3 -> 0.1.4'
 Assert-Eq $kv 'dark' 'True' 'B 0.1.3 -> 0.1.4'
 Assert-Eq $kv 'aiName' '旧音色A' 'B 0.1.3 -> 0.1.4'
 if("$($kv['voiceKeys'])" -notlike '*旧音色A*'){throw 'B voice preset lost'}
 Write-Host "PASS B voice preset preserved: $($kv['voiceKeys'])"
 if("$($kv['presetKeys'])" -notlike '*QA旧预设*'){throw 'B preset lost'}
 Write-Host "PASS B preset preserved: $($kv['presetKeys'])"
 if("$($kv['importKeys'])" -notlike '*qa-model*'){throw 'B import/recent entry lost'}
 Write-Host "PASS B import entry preserved: $($kv['importKeys'])"
 Assert-Eq $kv 'inferShare' 'False' 'B 0.1.3 -> 0.1.4'
 Assert-Eq $kv 'inferMixNull' 'True' 'B 0.1.3 -> 0.1.4'
 Assert-Eq $kv 'taskHist' '0' 'B 0.1.3 -> 0.1.4'
 Assert-Eq $kv 'themeImages' '1' 'B 0.1.3 -> 0.1.4'
 Assert-Eq $kv 'preferencesExists' 'True' 'B 0.1.3 -> 0.1.4'
 if((Get-FileHash -Algorithm SHA256 -LiteralPath $oldPrefs).Hash -ne $oldHash){throw 'B 0.1.3 preferences was modified'}
 Write-Host 'PASS B 0.1.3 preferences readonly (hash unchanged)'
 $bak=Join-Path $newDir 'preferences.json.before-0.1.3.bak'
 if(!(Test-Path -LiteralPath $bak)){throw 'B migration backup missing'}
 if((Get-FileHash -Algorithm SHA256 -LiteralPath $bak).Hash -ne $oldHash){throw 'B migration backup differs from old preferences'}
 Write-Host 'PASS B migration backup byte-equal to 0.1.3 preferences'

 # C. Corrupted config: original kept, bad backup written, auto-save paused.
 $corruptDir=Join-Path $base 'corrupt\0.1.4\Guest'; New-Item -ItemType Directory -Force -Path $corruptDir | Out-Null
 $corrupt=Join-Path $corruptDir 'preferences.json'
 [IO.File]::WriteAllText($corrupt,'{ "ai": [ broken',(New-Object Text.UTF8Encoding($false)))
 $corruptHash=(Get-FileHash -Algorithm SHA256 -LiteralPath $corrupt).Hash
 $kv=Invoke-ConfigProbe $corruptDir
 Assert-Eq $kv 'canSave' 'False' 'C corrupt config'
 Assert-Eq $kv 'logged' 'True' 'C corrupt config'
 if((Get-FileHash -Algorithm SHA256 -LiteralPath $corrupt).Hash -ne $corruptHash){throw 'C corrupted original was overwritten'}
 Write-Host 'PASS C corrupted original preserved byte-for-byte'
 if(@(Get-ChildItem -LiteralPath $corruptDir -Filter 'preferences.json.bad-*' -ErrorAction SilentlyContinue).Count -lt 1){throw 'C bad backup missing'}
 Write-Host 'PASS C corrupted backup written (.bad-*)'

 # D. 26-slot Mix auto-migration on the normal load path (migrateMix appends [50,0,0]).
 $repairDir=Join-Path $base 'repair\0.1.4\Guest'; New-Item -ItemType Directory -Force -Path $repairDir | Out-Null
 $r=Get-Content -LiteralPath $seed -Raw -Encoding UTF8|ConvertFrom-Json
 $r.ai.k=@($r.ai.k[0..25]); $r.current.mix.k=@($r.current.mix.k[0..25])
 $r|ConvertTo-Json -Depth 60|Set-Content -LiteralPath (Join-Path $repairDir 'preferences.json') -Encoding UTF8
 $kv=Invoke-ConfigProbe $repairDir
 Assert-Eq $kv 'canSave' 'True' 'D 26-slot migration'
 Assert-Eq $kv 'aiLen' '29' 'D 26-slot migration'
 Assert-Eq $kv 'preferencesExists' 'True' 'D 26-slot migration'
 Write-Host 'PASS D 26-slot Mix auto-migrated to 29 slots and saved'

 # E. Chinese + spaces in the profile path (legacy migration and save).
 $cnRoot=Join-Path $base '中文 路径 测试'
 $cnOld=Join-Path $cnRoot '0.1.3\Guest'; New-Item -ItemType Directory -Force -Path $cnOld | Out-Null
 Copy-Item -LiteralPath $seed -Destination (Join-Path $cnOld 'preferences.json') -Force
 $cnNew=Join-Path $cnRoot '0.1.4\Guest'
 $kv=Invoke-ConfigProbe $cnNew
 Assert-Eq $kv 'canSave' 'True' 'E Chinese/space path'
 Assert-Eq $kv 'aiLen' '29' 'E Chinese/space path'
 Assert-Eq $kv 'preferencesExists' 'True' 'E Chinese/space path'
 if(!(Test-Path -LiteralPath (Join-Path $cnNew 'preferences.json.before-0.1.3.bak'))){throw 'E migration backup missing in Chinese/space path'}
 Write-Host 'PASS E Chinese/space path migration + backup + save'
 Write-Host 'PASS config compatibility 0.1.4: fresh, 0.1.3 migration, corrupt, repair, Chinese/space'
} finally {
 Remove-Item -LiteralPath $base -Recurse -Force -ErrorAction SilentlyContinue
 Remove-Item Env:\TF_PROBE_HOME -ErrorAction SilentlyContinue
}
exit 0
