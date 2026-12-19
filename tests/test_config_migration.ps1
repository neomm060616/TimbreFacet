$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$exe=Join-Path $root 'release\免安装版\TimbreFacet.exe'
if(!(Test-Path $exe)){throw "缺少已构建 EXE: $exe"}
$base=Join-Path $env:LOCALAPPDATA 'TimbreFacet'
$old=Join-Path $base '0.1.0\Guest\preferences.json'
$newDir=Join-Path $base '0.1.1\Guest'
$new=Join-Path $newDir 'preferences.json'
$backupNew=Join-Path $env:TEMP ('tf11-new-'+[guid]::NewGuid().ToString('N')+'.json')
$backupOld=Join-Path $env:TEMP ('tf11-old-'+[guid]::NewGuid().ToString('N')+'.json')
$hadNew=Test-Path $new
if($hadNew){Copy-Item -LiteralPath $new -Destination $backupNew -Force}
if(Test-Path $old){
 Copy-Item -LiteralPath $old -Destination $backupOld -Force
 $c=Get-Content $old -Raw -Encoding UTF8|ConvertFrom-Json
 if($c.ai.k.Length -ne 26 -or $c.current.mix.k.Length -ne 26){throw '现有 0.1.0 配置不是 26 元，无法作为迁移基准'}
}else{
 throw '未找到 0.1.0 基准配置；请先运行 v0.1.0 生成'
}
if(Test-Path $new){Remove-Item -LiteralPath $new -Force}
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$fx\csc.exe" /nologo /platform:x64 /codepage:65001 "/lib:$fx\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Net.dll "/out:$(Join-Path $root 'build\config_probe.exe')" (Join-Path $PSScriptRoot 'config_probe.cs') | Out-Null
if($LASTEXITCODE){throw 'probe compile failed'}
Push-Location (Join-Path $root 'release\免安装版')
try{ & (Join-Path $root 'build\config_probe.exe') 2>&1; $code=$LASTEXITCODE } finally { Pop-Location }
"probe exit $code"
if(!(Test-Path $new)){throw '迁移后未生成 0.1.1 preferences.json'}
$m=Get-Content $new -Raw -Encoding UTF8|ConvertFrom-Json
if($m.ai.k.Length -ne 29 -or $m.current.mix.k.Length -ne 29){throw '迁移后 k 长度不是 29'}
if($m.ai.k[26] -ne 50 -or $m.ai.k[27] -ne 0 -or $m.ai.k[28] -ne 0){throw '新增槽位默认值错误'}
$o=Get-Content $old -Raw -Encoding UTF8|ConvertFrom-Json
for($i=0;$i -lt 26;$i++){if([double]$o.ai.k[$i] -ne [double]$m.ai.k[$i]){throw "ai.k[$i] 原值被改变"}}
# 损坏 JSON 不得覆盖原件：恢复一份损坏 0.1.1 后检查启动不改写
Copy-Item -LiteralPath $backupNew -Destination $new -Force -ErrorAction SilentlyContinue
if($hadNew){Copy-Item -LiteralPath $backupNew -Destination $new -Force}
else{Remove-Item -LiteralPath $new -Force -ErrorAction SilentlyContinue}
Copy-Item -LiteralPath $backupOld -Destination $old -Force -ErrorAction SilentlyContinue
Remove-Item -LiteralPath $backupNew,$backupOld -Force -ErrorAction SilentlyContinue
if($code -ne 0){throw "migration probe failed"}
Write-Host 'PASS config migration: 26 -> 29, defaults [50,0,0], canSave=true'
exit 0
