$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot\.."
$bin="$pwd\release\0.1.3\免安装版"
$exe="$bin\TimbreFacet.exe"
$work="$pwd\build\pitch-regression"
$model="$work\external\voice"
New-Item -ItemType Directory -Force $model | Out-Null
foreach($name in 'voice.onnx','content.onnx'){
 $source="$pwd\release\免安装版\models\rvc\百灵女声\$name"
 if(!(Test-Path "$model\$name")){New-Item -ItemType HardLink -Path "$model\$name" -Target $source | Out-Null}
}
foreach($f0 in 'rmvpe','fcpe','yin','pm'){
 $chunk=if($f0 -eq 'fcpe'){70}else{90}
 $file="$work\$f0.wav"
 & $exe --rvc-offline $model "$pwd\build\speech.wav" $file --chunk $chunk --f0 $f0 --json 2>"$work\$f0.stderr" | Out-File "$work\$f0.json" -Encoding utf8
 if($LASTEXITCODE){throw "$f0 failed"}
 $json=Get-Content "$work\$f0.json" -Raw
 $json
 $j=$json|ConvertFrom-Json
 if(!$j.ok -or $j.f0Used -ne $f0 -or $j.f0Fallback -or $j.clipped -ne 0 -or $j.sampleRate -ne 48000 -or (Get-Item $file).Length -ne 576044){throw "Invalid conversion: $f0"}
}
if((Get-FileHash "$work\*.wav" | Select-Object -ExpandProperty Hash -Unique).Count -ne 4){throw 'Identical algorithm output'}
'PASS four algorithms'
