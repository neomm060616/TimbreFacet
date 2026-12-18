# Windows x64. Compile and package only. No tests, installations or downloads.
[CmdletBinding()]
param(
 [string]$OutputRoot=(Join-Path $PSScriptRoot 'release'),
 [string]$RuntimeRoot=(Join-Path $PSScriptRoot 'build'),
 [string]$CredentialRoot=(Join-Path $PSScriptRoot 'vendor'),
 [ValidateSet('All','Native','App','Package','Core')][string]$Stage='All'
)
$ErrorActionPreference='Stop'
$OutputRoot=[IO.Path]::GetFullPath($OutputRoot)
$RuntimeRoot=[IO.Path]::GetFullPath($RuntimeRoot)
$CredentialRoot=[IO.Path]::GetFullPath($CredentialRoot)
Set-Location -LiteralPath $PSScriptRoot
$portable=Join-Path $OutputRoot '免安装版'
$setupDir=Join-Path $OutputRoot '安装包'
$setup=Join-Path $setupDir 'TimbreFacet-0.1.0-Setup-x64.exe'
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
foreach($path in @('build',$portable,$setupDir)){New-Item -ItemType Directory -Path $path -Force|Out-Null}
$definitions=@('-DMA_ENABLE_ONLY_SPECIFIC_BACKENDS','-DMA_ENABLE_WASAPI','-DMA_NO_ENGINE','-DMA_NO_RESOURCE_MANAGER','-DMA_NO_NODE_GRAPH','-DMA_NO_ENCODING')
if($Stage -in 'All','Native','Core'){
 if($Stage -ne 'Core'){
  gcc -O2 -c src\ma.c -o build\ma.o @definitions
  if($LASTEXITCODE){throw 'miniaudio compilation failed'}
 }
 g++ @definitions -std=c++17 -O2 -Ivendor/vst3 -c src\audio.cpp -o build\audio.o
 if($LASTEXITCODE){throw 'audio compilation failed'}
 g++ -shared -static -s "-Wl,-Map,build/TimbreFacetCore.map" build\audio.o build\ma.o -o build\TimbreFacetCore.dll -lole32 -luuid -lwinmm -ldxgi -lmfreadwrite -lmfplat -lmfuuid
 if($LASTEXITCODE){throw 'TimbreFacetCore compilation failed'}
 Copy-Item -LiteralPath build\TimbreFacetCore.dll -Destination $portable -Force
 Write-Host "Compiled $portable\TimbreFacetCore.dll"
}
if($Stage -in 'All','App'){
$appFiles=@('App','Appearance','Brand084','CompatTools','ConsolePage','ConsoleState','EngineState','Entry','EffectPresets084','External','Icon084','Locale084','Modules','Offline084','Pages','Plugin084','PreviewTools','Remote','Runtime084','Scenes','Session','Shell084','Studio','WebUiHost','WebUiPage')|ForEach-Object {"src\$_.cs"}
 $refs=@('/nologo','/utf8output','/codepage:65001','/platform:x64','/optimize+',"/lib:$fx\WPF",'/r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Security.dll,System.IO.Compression.dll,System.Drawing.dll,System.Web.Extensions.dll,System.Management.dll,System.Windows.Forms.dll','/resource:src\skin.xaml,skin','/resource:src\TimbreFacet.ico,brandicon','/resource:src\TrayDark.ico,traydark','/resource:src\TrayLight.ico,traylight','/resource:src\TrayContrast.ico,traycontrast')
 if((Test-Path -LiteralPath "$CredentialRoot\username.txt") -and (Test-Path -LiteralPath "$CredentialRoot\account.dat")){
   $refs+=@("/resource:$CredentialRoot\username.txt,username","/resource:$CredentialRoot\account.dat,account")
 }else{Write-Host 'Guest build without account resources'}
 & "$fx\csc.exe" @refs /win32icon:src\TimbreFacet.ico /win32manifest:src\TimbreFacet.manifest /target:winexe "/out:$portable\TimbreFacet.exe" @appFiles
 if($LASTEXITCODE){throw 'WPF compilation failed'}
 Write-Host "Compiled $portable\TimbreFacet.exe"
}
if($Stage -in 'All','Package'){
 foreach($asset in @('onnxruntime.dll','DirectML.dll')){
   if(Test-Path -LiteralPath (Join-Path $RuntimeRoot $asset)){Copy-Item -LiteralPath (Join-Path $RuntimeRoot $asset) -Destination $portable -Force}
   elseif(!(Test-Path -LiteralPath (Join-Path $portable $asset))){throw "Missing runtime asset: $asset"}
 }
 $licenses=@('vendor\vst3\pluginterfaces\LICENSE.txt','vendor\mobile-rvc\LICENSE','vendor\mobile-rvc\RVC-MIT.txt','vendor\mobile-rvc\LICENSE-ContentVec','vendor\mobile-rvc\Apache-2.0.txt','vendor\ort\LICENSE','vendor\ort\ThirdPartyNotices.txt','vendor\ort\DirectML-License.txt','vendor\ort\DirectML-ThirdParty.txt','vendor\RVC-Realtime\LICENSE')
 Get-Content -LiteralPath $licenses | Set-Content -LiteralPath "$portable\LICENSE.txt" -Encoding utf8
 Get-Content vendor\miniaudio.h -Tail 48 | Add-Content -LiteralPath "$portable\LICENSE.txt"
 Get-Content -LiteralPath 'docs\native-notices\GCC-RUNTIME.txt','docs\native-notices\mingw-w64.txt','docs\native-notices\winpthreads.txt' -ErrorAction SilentlyContinue | Add-Content -LiteralPath "$portable\LICENSE.txt" -Encoding utf8
 New-Item -ItemType Directory -Force -Path "$portable\tools","$portable\webui","$portable\models\rvc" | Out-Null
 Copy-Item -LiteralPath tools\import_voice.py,tools\workbench.py,tools\prepare-rvc-window.py,tools\requirements-rvc-window.txt -Destination "$portable\tools" -Force
 Copy-Item -LiteralPath vendor\mobile-rvc\synth_modules.py -Destination "$portable\tools\synth_modules.py" -Force
 Copy-Item -LiteralPath webui\workbench.py -Destination "$portable\webui\workbench.py" -Force
 Copy-Item -LiteralPath MODEL_GUIDE.md -Destination "$portable\MODEL_GUIDE.md" -Force
 Copy-Item -LiteralPath CHANGELOG.md,README.md -Destination $portable -Force -ErrorAction SilentlyContinue
 $files=@('TimbreFacet.exe','TimbreFacetCore.dll','onnxruntime.dll','DirectML.dll','LICENSE.txt','MODEL_GUIDE.md','README.md','CHANGELOG.md','tools\import_voice.py','tools\synth_modules.py','tools\workbench.py','tools\prepare-rvc-window.py','tools\requirements-rvc-window.txt','webui\workbench.py')
 $wizard=@('/nologo','/utf8output','/codepage:65001','/platform:x64','/optimize+',"/lib:$fx\WPF",'/r:PresentationFramework.dll,WindowsBase.dll,PresentationCore.dll,System.Xaml.dll,Microsoft.CSharp.dll,System.Windows.Forms.dll,System.Drawing.dll','/resource:src\Installer.xaml,wizard','/resource:src\TimbreFacet.ico,brandicon')+@($files|ForEach-Object {"/resource:$portable\$_,$_"} )
 & "$fx\csc.exe" @wizard /win32icon:src\TimbreFacet.ico /target:winexe "/out:$setup" src\Setup.cs
 if($LASTEXITCODE){throw 'Installer compilation failed'}
 Write-Host "Packaged $setup"
}

if($Stage -in 'All','Package'){
 $zip=Join-Path $OutputRoot 'TimbreFacet-0.1.0-Windows-x64.zip'
 if(Test-Path -LiteralPath $zip){Remove-Item -LiteralPath $zip -Force}
 Compress-Archive -Path (Join-Path $portable '*') -DestinationPath $zip -CompressionLevel Optimal
 if(!(Test-Path -LiteralPath $zip)){throw 'Portable zip packaging failed'}
 Write-Host "Packaged $zip"
 if($Stage -eq 'All' -or $Stage -eq 'Package'){
  $hashLines=@()
  foreach($item in @($zip,$setup,(Join-Path $portable 'CHANGELOG.md'))){
   if(Test-Path -LiteralPath $item){
    $hash=(Get-FileHash -Algorithm SHA256 -LiteralPath $item).Hash.ToLowerInvariant()
    $hashLines += "$hash  $([IO.Path]::GetFileName($item))"
   }
  }
  $hashLines | Set-Content -LiteralPath (Join-Path $OutputRoot 'SHA256-0.1.0.txt') -Encoding utf8
 }
}