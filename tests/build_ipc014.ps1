# Compile a test-only host around the exact production queue/Bridge code.
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..").Path
Push-Location $root
try{
 $tmp=Join-Path $root 'build\rc2\ipc-host'
 [IO.Directory]::CreateDirectory($tmp)|Out-Null
 $utf8=New-Object Text.UTF8Encoding($false)
 $source=[IO.File]::ReadAllText("$root\src\audio.cpp")
 $worker=[IO.File]::ReadAllText("$root\src\ai_worker.hpp")
 $tap='if(lastMs>hop/48.f)overBudget++;'
 if(([regex]::Matches($worker,[regex]::Escape($tap))).Count -ne 1){throw 'production worker timing statement changed'}
 $worker=$worker.Replace($tap,$tap+' observe014(lastMs.load(),actualF0.load());')
 $source=$source.Replace('#include "ai_worker.hpp"','#include "rc2_ai_worker.hpp"')
 [IO.File]::WriteAllText("$tmp\rc2_ai_worker.hpp",$worker,$utf8)
 [IO.File]::WriteAllText("$tmp\rc2_audio.cpp",$source,$utf8)
 $definitions=@('-DMA_ENABLE_ONLY_SPECIFIC_BACKENDS','-DMA_ENABLE_WASAPI','-DMA_NO_ENGINE','-DMA_NO_RESOURCE_MANAGER','-DMA_NO_NODE_GRAPH','-DMA_NO_ENCODING')
 & g++ -pipe @definitions -std=c++17 -O2 -static -municode -Ivendor/vst3 -Isrc -Ibuild/rc2/ipc-host tests\ipc014.cpp build\ma.o -o build\rc2\ipc-host\ipc014.exe -lole32 -luuid -lwinmm -ldxgi -lmfreadwrite -lmfplat -lmfuuid -lpsapi
 if($LASTEXITCODE){throw 'IPC replay compilation failed'}
 Get-FileHash -LiteralPath 'src\audio.cpp','src\ai_worker.hpp','src\bridge084.hpp','src\inference084.hpp','tests\ipc014.cpp',"$tmp\rc2_ai_worker.hpp","$tmp\rc2_audio.cpp","$tmp\ipc014.exe" | Export-Csv -NoTypeInformation -Encoding utf8 -LiteralPath "$tmp\build.csv"
}finally{Pop-Location}
