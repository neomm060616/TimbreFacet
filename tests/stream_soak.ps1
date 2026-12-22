param([ValidateRange(1,86400)][int]$Seconds=60,[int]$Algo=3,[int]$Chunk=90)
$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot\.."
python tests/prepare_speech.py
if($LASTEXITCODE){throw 'QA speech'}
g++ -pipe -std=c++17 -O2 -static -municode tests\stream_soak.cpp -o build\stream_soak.exe -lpsapi
if($LASTEXITCODE){throw 'compile'}
& .\build\stream_soak.exe "$pwd\release\0.1.3\免安装版\onnxruntime.dll" "$pwd\release\免安装版\models\rvc\百灵女声" "$pwd\build\speech.wav" $Seconds $Algo $Chunk
if($LASTEXITCODE){throw "soak exit $LASTEXITCODE"}
