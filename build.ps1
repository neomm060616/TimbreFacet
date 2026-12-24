# Windows x64. Compile and package only. No tests, installations or downloads.
[CmdletBinding()]
param(
 [string]$OutputRoot='',
 [string]$RuntimeRoot='',
 [string]$CredentialRoot='',
 [string]$Version='',
 [ValidateSet('All','Native','App','Package','Core')][string]$Stage='All'
)
$ErrorActionPreference='Stop'
if(!$OutputRoot){$OutputRoot=Join-Path $PSScriptRoot 'release'}
if(!$RuntimeRoot){$RuntimeRoot=Join-Path $PSScriptRoot 'build'}
if(!$CredentialRoot){$CredentialRoot=Join-Path $PSScriptRoot 'vendor'}
$OutputRoot=[IO.Path]::GetFullPath($OutputRoot)
$RuntimeRoot=[IO.Path]::GetFullPath($RuntimeRoot)
$CredentialRoot=[IO.Path]::GetFullPath($CredentialRoot)
Set-Location -LiteralPath $PSScriptRoot
if(!$Version){$Version=(Get-Content -LiteralPath (Join-Path $PSScriptRoot 'VERSION') -Raw).Trim()}
if($Version -ne (Get-Content -LiteralPath VERSION -Raw).Trim()){throw "Version differs from VERSION"}
if($Version -notmatch '^\d+\.\d+\.\d+$'){throw "Invalid VERSION: $Version"}
$asmVersion="$Version.0"
$milestone=''
if(Test-Path (Join-Path $PSScriptRoot 'RELEASE_STAGE')){$milestone=(Get-Content (Join-Path $PSScriptRoot 'RELEASE_STAGE') -Raw).Trim()}
if($milestone -and $milestone -notmatch '^(alpha|beta|rc)\.\d+$'){throw 'Invalid RELEASE_STAGE'}
$displayVersion=$Version
if($milestone){$displayVersion+="-$milestone"}
# Single source of truth: VERSION -> generated constants used by EXE, tray and Setup.
$buildInfo=@"
// Generated from VERSION by build.ps1. Do not edit by hand.
static class BuildInfo {
 public const string Version="$Version";
 public const string AssemblyVersion="$asmVersion";
 public const string DisplayVersion="$displayVersion";
 public const string Title="音棱 TimbreFacet $displayVersion";
}
"@
[IO.File]::WriteAllText((Join-Path $PSScriptRoot 'src\BuildInfo.generated.cs'),$buildInfo,(New-Object Text.UTF8Encoding($false)))
$portable=Join-Path $OutputRoot '免安装版'
$setupDir=Join-Path $OutputRoot '安装包'
$setup=Join-Path $setupDir "TimbreFacet-$Version-Setup-x64.exe"
$zip=Join-Path $OutputRoot "TimbreFacet-$Version-Windows-x64.zip"
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
foreach($path in @('build',$portable,$setupDir)){New-Item -ItemType Directory -Path $path -Force|Out-Null}
$definitions=@('-DMA_ENABLE_ONLY_SPECIFIC_BACKENDS','-DMA_ENABLE_WASAPI','-DMA_NO_ENGINE','-DMA_NO_RESOURCE_MANAGER','-DMA_NO_NODE_GRAPH','-DMA_NO_ENCODING')
if($Stage -in 'All','Native','Core'){
 if($Stage -ne 'Core'){
  gcc -pipe -O2 -c src\ma.c -o build\ma.o @definitions
  if($LASTEXITCODE){throw 'miniaudio compilation failed'}
 }
 g++ -pipe @definitions -std=c++17 -O2 -Ivendor/vst3 -c src\audio.cpp -o build\audio.o
 if($LASTEXITCODE){throw 'audio compilation failed'}
 $numbers=$asmVersion.Replace('.',',')
 @"
1 VERSIONINFO
FILEVERSION $numbers
PRODUCTVERSION $numbers
FILEOS 0x40004
FILETYPE 2
BEGIN
 BLOCK "StringFileInfo"
 BEGIN
  BLOCK "040904b0"
  BEGIN
   VALUE "FileVersion", "$asmVersion\0"
   VALUE "ProductVersion", "$Version\0"
   VALUE "ProductName", "TimbreFacet\0"
  END
 END
 BLOCK "VarFileInfo"
 BEGIN
  VALUE "Translation", 0x409,1200
 END
END
"@ | Set-Content build\core.rc -Encoding ascii
 windres build\core.rc -O coff -o build\core-version.o
 if($LASTEXITCODE){throw 'Core version resource failed'}
 g++ -shared -static -s "-Wl,-Map,build/TimbreFacetCore.map" build\audio.o build\ma.o build\core-version.o -o build\TimbreFacetCore.dll -lole32 -luuid -lwinmm -ldxgi -lmfreadwrite -lmfplat -lmfuuid
 if($LASTEXITCODE){throw 'TimbreFacetCore compilation failed'}
 Copy-Item -LiteralPath build\TimbreFacetCore.dll -Destination $portable -Force
 Write-Host "Compiled $portable\TimbreFacetCore.dll"
}
if($Stage -in 'All','App'){
 $appFiles=@('Analysis014','App','Appearance','AudioPlayer014','Brand084','BuildInfo.generated','CompatTools','ConsolePage','ConsoleState','Creator014','EngineState','Entry','EffectPresets084','External','Icon084','InferenceHost','InferencePage','Library014','Locale084','ModelImportHost','Modules','Offline084','Pages','Plugin084','PreviewTools','Remote','Runtime084','Scenes','Separate014','Session','Shell084','Studio','Studio014','Task014','Train014','TrainHost','TrainPage','Tts014','Workbench','Workspace014')|ForEach-Object {"src\$_.cs"}
 $refs=@('/nologo','/utf8output','/codepage:65001','/platform:x64','/optimize+',"/lib:$fx\WPF",'/r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Security.dll,System.IO.Compression.dll,System.Drawing.dll,System.Speech.dll,System.Web.Extensions.dll,System.Management.dll,System.Windows.Forms.dll','/resource:src\skin.xaml,skin','/resource:src\TimbreFacet.ico,brandicon','/resource:src\TrayDark.ico,traydark','/resource:src\TrayLight.ico,traylight','/resource:src\TrayContrast.ico,traycontrast')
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
 $licenses=@('docs\native-notices\ffmpeg.txt','docs\native-notices\torchfcpe.txt','docs\native-notices\rvc-pitch.txt','vendor\vst3\pluginterfaces\LICENSE.txt','vendor\mobile-rvc\LICENSE','vendor\mobile-rvc\RVC-MIT.txt','vendor\mobile-rvc\LICENSE-ContentVec','vendor\mobile-rvc\Apache-2.0.txt','vendor\ort\LICENSE','vendor\ort\ThirdPartyNotices.txt','vendor\ort\DirectML-License.txt','vendor\ort\DirectML-ThirdParty.txt','vendor\RVC-Realtime\LICENSE')
 Get-Content -LiteralPath $licenses | Set-Content -LiteralPath "$portable\LICENSE.txt" -Encoding utf8
 Get-Content vendor\miniaudio.h -Tail 48 | Add-Content -LiteralPath "$portable\LICENSE.txt"
 Get-Content -LiteralPath 'docs\native-notices\GCC-RUNTIME.txt','docs\native-notices\mingw-w64.txt','docs\native-notices\winpthreads.txt' -ErrorAction SilentlyContinue | Add-Content -LiteralPath "$portable\LICENSE.txt" -Encoding utf8
 New-Item -ItemType Directory -Force -Path "$portable\tools","$portable\webui","$portable\models\rvc" | Out-Null
 Copy-Item -LiteralPath tools\import_voice.py,tools\rvc_train_worker.py,tools\speaker_index.py,tools\separate.py,tools\f0_worker.py,tools\rvc_model_tools.py -Destination "$portable\tools" -Force
 Copy-Item -LiteralPath vendor\mobile-rvc\synth_modules.py -Destination "$portable\tools\synth_modules.py" -Force
 New-Item -ItemType Directory -Force -Path "$portable\tools\ffmpeg" | Out-Null
 Copy-Item -LiteralPath tools\ffmpeg\ffmpeg.exe -Destination "$portable\tools\ffmpeg\ffmpeg.exe" -Force
 foreach($doc in @('MODEL_GUIDE.md','README.md','CHANGELOG.md',('CHANGELOG-'+$Version+'.md'),'README-FOR-GEMINI.md')){
  if(Test-Path -LiteralPath (Join-Path $PSScriptRoot $doc)){Copy-Item -LiteralPath (Join-Path $PSScriptRoot $doc) -Destination $portable -Force}
  else{throw "Missing release document: $doc"}
 }
 $files=@('TimbreFacet.exe','TimbreFacetCore.dll','onnxruntime.dll','DirectML.dll','LICENSE.txt','MODEL_GUIDE.md','README.md','CHANGELOG.md',('CHANGELOG-'+$Version+'.md'),'README-FOR-GEMINI.md','tools\import_voice.py','tools\speaker_index.py','tools\separate.py','tools\f0_worker.py','tools\rvc_model_tools.py','tools\synth_modules.py','tools\rvc_train_worker.py','tools\ffmpeg\ffmpeg.exe')
 $weights=@('models\rvc\_base\content.onnx','models\rvc\_base\rmvpe.onnx','models\rvc\_base\fcpe.onnx')
 New-Item -ItemType Directory -Force -Path "$portable\models\rvc\_base"|Out-Null
 foreach($file in $weights){Copy-Item -LiteralPath $file -Destination (Join-Path $portable $file) -Force}
 $files+=$weights
 # Pack the complete upstream RVC source tree (MIT, commit 81eed5e), without trimming.
 $upstream=Join-Path $PSScriptRoot 'webui\rvc_webui'
 if(!(Test-Path -LiteralPath $upstream)){throw "Missing upstream RVC source tree: $upstream"}
 $dstRoot=Join-Path $portable 'webui\rvc_webui'
 if(Test-Path -LiteralPath $dstRoot){Remove-Item -LiteralPath $dstRoot -Recurse -Force}
 New-Item -ItemType Directory -Force -Path $dstRoot | Out-Null
 $excludeSegments=@('.venv','__pycache__','logs','TEMP','.git')
 $sourceRel=@()
 foreach($item in (Get-ChildItem -LiteralPath $upstream -Recurse -Force)){
  $rel=$item.FullName.Substring($upstream.Length).TrimStart('\')
  $parts=$rel.Split('\')
  $skip=$false
  foreach($seg in $parts){if($excludeSegments -contains $seg){$skip=$true;break}}
  if($skip){continue}
  if(!$item.PSIsContainer -and $item.Extension -ieq '.pyc'){continue}
  $dst=Join-Path $dstRoot $rel
  if($item.PSIsContainer){New-Item -ItemType Directory -Force -Path $dst | Out-Null}
  else{
   New-Item -ItemType Directory -Force -Path ([IO.Path]::GetDirectoryName($dst)) | Out-Null
   Copy-Item -LiteralPath $item.FullName -Destination $dst -Force
   $sourceRel+=('webui\rvc_webui\'+$rel)
  }
 }
 $sourceRel=$sourceRel|Sort-Object
 if($sourceRel.Count -lt 10){throw 'Upstream source pack is unexpectedly small'}
 $files+=$sourceRel
 $manifestLines=@('static class SourceManifest {',' public static string[] Names = new string[] {')
 foreach($rel in $sourceRel){$manifestLines+=('  "'+$rel.Replace('\','\\')+'",')}
 $manifestLines+=@(' };','}')
 [IO.File]::WriteAllLines((Join-Path $PSScriptRoot 'src\SourceManifest.generated.cs'),$manifestLines,(New-Object Text.UTF8Encoding($false)))
 $wizard=@('/nologo','/utf8output','/codepage:65001','/platform:x64','/optimize+',"/lib:$fx\WPF",'/r:PresentationFramework.dll,WindowsBase.dll,PresentationCore.dll,System.Xaml.dll,Microsoft.CSharp.dll,System.Windows.Forms.dll,System.Drawing.dll','/resource:src\Installer.xaml,wizard','/resource:src\TimbreFacet.ico,brandicon')+@($files|ForEach-Object {"/resource:$portable\$_,$_"} )+@('/win32icon:src\TimbreFacet.ico','/target:winexe',"/out:$setup",'src\BuildInfo.generated.cs','src\SourceManifest.generated.cs','src\Setup.cs')
 $rsp=Join-Path $RuntimeRoot 'installer.rsp'
 $rspLines=@($wizard | ForEach-Object { if($_ -match '\s'){'"'+($_ -replace '"','\"')+'"'}else{$_} })
 [IO.File]::WriteAllLines($rsp,$rspLines,(New-Object Text.UTF8Encoding($true)))
 & "$fx\csc.exe" "@$rsp"
 if($LASTEXITCODE){throw 'Installer compilation failed'}
 Write-Host "Packaged $setup"
}
if($Stage -in 'All','Package'){
 $runtimeZip=Join-Path $OutputRoot "TimbreFacet-$Version-PythonRuntime-x64.zip"
 & python tools\stage_runtime.py $portable --weights
 if($LASTEXITCODE){throw 'Python staging failed'}
 & .\tools\runtime_archive.ps1 $portable $runtimeZip
 if(!(Test-Path -LiteralPath $runtimeZip)){throw 'Runtime archive missing'}
 $extra=@([IO.Directory]::GetFiles("$portable\assets\pymss_weights") | Where-Object {$_ -match '\.(ckpt|yaml)$'})
 if(($extra | Where-Object {$_ -like '*.ckpt'}).Count -ne 5){throw 'Missing separation weights'}
 $files+=@($extra | ForEach-Object {$_.Substring($portable.Length+1)})
 $files+=@([IO.Directory]::GetFiles("$portable\runtime",'*',[IO.SearchOption]::AllDirectories) | Where-Object {$_ -notmatch '\\__pycache__\\|\.pyc$'} | ForEach-Object {$_.Substring($portable.Length+1)})
 if(Test-Path -LiteralPath $zip){Remove-Item -LiteralPath $zip -Force}
 Add-Type -AssemblyName System.IO.Compression.FileSystem
 Add-Type -AssemblyName System.IO.Compression
 $archive=[System.IO.Compression.ZipFile]::Open($zip,[System.IO.Compression.ZipArchiveMode]::Create)
 try{
  foreach($file in $files){
   [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,(Join-Path $portable $file),$file.Replace('\','/')) | Out-Null
  }
 }finally{$archive.Dispose()}
 if(!(Test-Path -LiteralPath $zip)){throw 'Portable zip packaging failed'}
 Write-Host "Packaged $zip"
 $hashLines=@()
 foreach($item in @($zip,$setup,$runtimeZip,(Join-Path $portable 'CHANGELOG.md'),(Join-Path $portable ('CHANGELOG-'+$Version+'.md')))){
  if(Test-Path -LiteralPath $item){$hash=(Get-FileHash -Algorithm SHA256 -LiteralPath $item).Hash.ToLowerInvariant();$hashLines += "$hash  $([IO.Path]::GetFileName($item))"}
 }
 $hashLines | Set-Content -LiteralPath (Join-Path $OutputRoot "SHA256-$Version.txt") -Encoding utf8
}
