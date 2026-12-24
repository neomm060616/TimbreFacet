$ErrorActionPreference='Continue'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$projectRoot=$root; . (Join-Path $PSScriptRoot '_portable.ps1'); $rt=$runtimeDirectory
$exe=Join-Path $rt 'TimbreFacet.exe'
if(!(Test-Path $exe)){throw '请先构建 release\免安装版'}
$qa=Join-Path (Split-Path $root -Parent) '_qa-runtime\models\rvc'
$model=$null
foreach($base in @((Join-Path $rt 'models\rvc'),$qa)){
 if(!(Test-Path $base)){continue}
 $model=Get-ChildItem $base -Directory -ErrorAction SilentlyContinue | Where-Object { (Test-Path (Join-Path $_.FullName 'voice.onnx')) -and (Test-Path (Join-Path $_.FullName 'content.onnx')) } | Select-Object -First 1
 if($model){break}
}
if(!$model){Write-Host 'Pending F0 fallback: no compatible model'; exit 0}
$input=Join-Path $root 'build\speech.wav'
if(!(Test-Path $input)){Write-Host 'Pending F0 fallback: no input wav'; exit 0}
$tmp=Join-Path $env:TEMP ('tf12-f0-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $tmp | Out-Null
foreach($f in 'voice.onnx','content.onnx'){Copy-Item -LiteralPath (Join-Path $model.FullName $f) -Destination $tmp}
$model=Get-Item $tmp
$rmvpe=Join-Path $tmp 'rmvpe.onnx'
$had=Test-Path $rmvpe
$backup=Join-Path $tmp 'rmvpe.backup'
if($had){Copy-Item -LiteralPath $rmvpe -Destination $backup -Force}
try{
 [IO.File]::WriteAllBytes($rmvpe,(New-Object byte[] 2048))
 $out=Join-Path $tmp 'out.wav';$json=Join-Path $tmp 'out.json'
 & $exe --rvc-offline $model.FullName $input $out --f0 rmvpe --json 2>$null | Out-File -FilePath $json -Encoding utf8
 if($LASTEXITCODE -ne 0 -or !(Test-Path $out)){throw 'corrupt rmvpe.onnx caused crash/failure'}
 $j=Get-Content $json -Raw -Encoding UTF8|ConvertFrom-Json
 if($j.f0Used -ne 'pm' -or $j.f0Fallback -ne $true){throw 'f0Used/f0Fallback mismatch'}
 Write-Host "PASS F0 fallback: corrupt/missing weight -> f0Used=$($j.f0Used), fallback=$($j.f0Fallback), output=$((Get-Item $out).Length) bytes"
}finally{
 if($had){Copy-Item -LiteralPath $backup -Destination $rmvpe -Force}else{Remove-Item -LiteralPath $rmvpe -Force -ErrorAction SilentlyContinue}
 Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue
}
exit 0
