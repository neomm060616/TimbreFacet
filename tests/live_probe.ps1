param([int]$Seconds=60,[int]$Algo=3,[int]$Device=2,[int]$Chunk=0,[int]$Reserve=0,[int]$Context=605)
$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot\.."
$projectRoot=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path; . (Join-Path $PSScriptRoot '_portable.ps1'); $port=$runtimeDirectory
$model=Get-ChildItem "$port\models\rvc" -Directory | Where-Object { (Test-Path "$($_.FullName)\voice.onnx") -and (Test-Path "$($_.FullName)\content.onnx") } | Select-Object -First 1
if(!$model){throw 'Missing model'}
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /utf8output /nologo /platform:x64 /codepage:65001 "/out:$port\LiveProbe.exe" tests\live_probe.cs
if($LASTEXITCODE){throw 'compile'}
try{& "$port\LiveProbe.exe" $Seconds $Algo $model.FullName $Device $Chunk $Reserve $Context; if($LASTEXITCODE){throw "Live probe failed $LASTEXITCODE"}}finally{Remove-Item -LiteralPath "$port\LiveProbe.exe" -Force}


