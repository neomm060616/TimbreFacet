$ErrorActionPreference='Continue'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$projectRoot=$root; . (Join-Path $PSScriptRoot '_portable.ps1'); $rt=$runtimeDirectory
$exe=Join-Path $rt 'TimbreFacet.exe'
if(!(Test-Path $exe)){throw "缺少已构建 EXE: $exe"}
$model=Get-ChildItem (Join-Path $rt 'models\rvc') -Directory -ErrorAction SilentlyContinue | Where-Object { (Test-Path (Join-Path $_.FullName 'voice.onnx')) -and (Test-Path (Join-Path $_.FullName 'content.onnx')) } | Select-Object -First 1
if(!$model){
 $qa=Join-Path (Split-Path $root -Parent) '_qa-runtime\models\rvc'
 if(Test-Path $qa){$model=Get-ChildItem $qa -Directory -ErrorAction SilentlyContinue | Where-Object { (Test-Path (Join-Path $_.FullName 'voice.onnx')) -and (Test-Path (Join-Path $_.FullName 'content.onnx')) } | Select-Object -First 1}
}
$input=Join-Path $root 'build\speech.wav'
if(!$model -or !(Test-Path $input)){
 Write-Host 'Pending offline CLI: 缺兼容模型或输入 WAV；参数校验另行执行'
 & $exe --rvc-offline 2>$null
 if($LASTEXITCODE -eq 0){throw '缺参数应返回非 0'}
 Write-Host 'PASS offline CLI parameter rejection (no model)'
 exit 0
}
$tmp=Join-Path $env:TEMP ('tf11-cli-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $tmp | Out-Null
try{
 $out0=Join-Path $tmp 'p0.wav';$out4=Join-Path $tmp 'p4.wav';$outn=Join-Path $tmp 'none.wav'
 & $exe --rvc-offline $model.FullName $input $out0 --pitch 0 --index auto --protect 0.33 --json 2>$null | Out-File -FilePath (Join-Path $tmp 'p0.json') -Encoding utf8
 if($LASTEXITCODE -ne 0 -or !(Test-Path $out0)){throw 'pitch=0 run failed'}
 & $exe --rvc-offline $model.FullName $input $out4 --pitch 4 --index none --json 2>$null | Out-File -FilePath (Join-Path $tmp 'p4.json') -Encoding utf8
 if($LASTEXITCODE -ne 0 -or !(Test-Path $out4)){throw 'pitch=4 run failed'}
 & $exe --rvc-offline $model.FullName $input $outn 2>$null | Out-Null
 if($LASTEXITCODE -ne 0 -or !(Test-Path $outn)){throw '5-arg compatibility failed'}
 $j0=Get-Content (Join-Path $tmp 'p0.json') -Raw -Encoding UTF8|ConvertFrom-Json
 $j4=Get-Content (Join-Path $tmp 'p4.json') -Raw -Encoding UTF8|ConvertFrom-Json
 if($j0.pitch -ne 0 -or $j0.f0Used -ne 'pm'){throw 'default pitch/f0 JSON incorrect'}
 if($j0.protect -ne 0.33){throw 'protect JSON incorrect'}
 if($j4.pitch -ne 4){throw 'pitch=4 JSON incorrect'}
 $a=(Get-FileHash (Join-Path $tmp 'p0.wav') -Algorithm SHA256).Hash
 $b=(Get-FileHash (Join-Path $tmp 'p4.wav') -Algorithm SHA256).Hash
 if($a -eq $b){throw 'pitch=0 与 pitch=4 输出相同，参数未生效'}
 "PASS offline CLI: pitch0=$($j0.pitch) pitch4=$($j4.pitch) f0Used=$($j0.f0Used) protect=$($j0.protect) size0=$((Get-Item $out0).Length) size4=$((Get-Item $out4).Length)"
} finally { Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue }
