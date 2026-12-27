# Windows x64. Compile and package only. No tests, installations or downloads.
[CmdletBinding()]
param(
 [string]$OutputRoot='',
 [string]$RuntimeRoot='',
 [string]$CredentialRoot='',
 [string]$Version='',
 [ValidateSet('All','Native','App','Package','Core','Installer')][string]$Stage='All'
)
$ErrorActionPreference='Stop'
if(!$OutputRoot){$OutputRoot=Join-Path $PSScriptRoot 'release'}
if(!$RuntimeRoot){$RuntimeRoot=Join-Path $PSScriptRoot 'build'}
if(!$CredentialRoot){$CredentialRoot=Join-Path $PSScriptRoot 'vendor'}
$OutputRoot=[IO.Path]::GetFullPath($OutputRoot)
$RuntimeRoot=[IO.Path]::GetFullPath($RuntimeRoot)
$CredentialRoot=[IO.Path]::GetFullPath($CredentialRoot)
Set-Location -LiteralPath $PSScriptRoot
$requestedVersion=$Version
$Version=(Get-Content -LiteralPath VERSION -Raw).Trim()
if($Version -notmatch '^\d+\.\d+\.\d+$'){throw "Invalid VERSION: $Version"}
# A recorded release is immutable. Rebuild into a fresh directory.
if(Test-Path -LiteralPath (Join-Path $OutputRoot 'RELEASE-MANIFEST.md')){throw "Choose a new OutputRoot. Preserving release $OutputRoot"}
$asmVersion="$Version.0"
$milestone=''
if(Test-Path (Join-Path $PSScriptRoot 'RELEASE_STAGE')){$milestone=(Get-Content (Join-Path $PSScriptRoot 'RELEASE_STAGE') -Raw).Trim()}
if($milestone -and $milestone -notmatch '^(alpha|beta|rc)\.\d+$'){throw 'Invalid RELEASE_STAGE'}
$displayVersion=$Version
if($milestone){$displayVersion+="-$milestone"}
if($requestedVersion -and $requestedVersion -cne $Version -and $requestedVersion -cne $displayVersion){throw 'Version differs from VERSION / RELEASE_STAGE'}
$packageVersion=if($requestedVersion){$requestedVersion}else{$Version}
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
$setup=Join-Path $setupDir "TimbreFacet-$packageVersion-Setup-x64.exe"
$zip=Join-Path $OutputRoot "TimbreFacet-$packageVersion-Windows-x64.zip"
$runtimeZip=Join-Path $OutputRoot "TimbreFacet-$packageVersion-PythonRuntime-x64.zip"
$weightsZip=Join-Path $OutputRoot "TimbreFacet-$packageVersion-SeparateWeights-x64.zip"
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
 # Explicit source list (keep in sync with src\*.cs partial classes).
 $appFiles=@('Analysis014','App','Appearance','AudioPlayer014','Brand084','BuildInfo.generated','CompatTools','ConsolePage','ConsoleState','Creator014','DatasetCopy014','EngineState','Entry','EffectPresets084','External','Icon084','InferenceHost','InferencePage','Library014','LibrarySafety014','LocalPaths014','Locale084','ModelImportHost','Modules','Offline084','Pages','Plugin084','PreviewTools','Remote','Runtime084','Scenes','Separate014','Session','Shell084','Studio','Studio014','Task014','Train014','TrainHost','TrainPage','Tts014','Workbench','Workspace014')|ForEach-Object {"src\$_.cs"}
 $refs=@('/nologo','/utf8output','/codepage:65001','/platform:x64','/optimize+',"/lib:$fx\WPF",'/r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Security.dll,System.IO.Compression.dll,System.Drawing.dll,System.Speech.dll,System.Web.Extensions.dll,System.Management.dll,System.Windows.Forms.dll','/resource:src\skin.xaml,skin','/resource:src\TimbreFacet.ico,brandicon','/resource:src\TrayDark.ico,traydark','/resource:src\TrayLight.ico,traylight','/resource:src\TrayContrast.ico,traycontrast')
 if((Test-Path -LiteralPath "$CredentialRoot\username.txt") -and (Test-Path -LiteralPath "$CredentialRoot\account.dat")){
  $refs+=@("/resource:$CredentialRoot\username.txt,username","/resource:$CredentialRoot\account.dat,account")
 }else{Write-Host 'Guest build without account resources'}
 & "$fx\csc.exe" @refs /win32icon:src\TimbreFacet.ico /win32manifest:src\TimbreFacet.manifest /target:winexe "/out:$portable\TimbreFacet.exe" @appFiles
 if($LASTEXITCODE){throw 'WPF compilation failed'}
 Write-Host "Compiled $portable\TimbreFacet.exe"
}
if($Stage -in 'All','Package','Installer'){
 # Optional local space-saving paths. Only immutable package files can be
 # shared. The catalog verifies every entry and the complete staged file set.
 $reuse=$env:TF_REUSE_PACKS014
 if($reuse){$reuse=(Resolve-Path -LiteralPath $reuse).Path}
 function Copy-ImmutableResource014([string]$Source,[string]$Target){
  $src=(Resolve-Path -LiteralPath $Source).Path
  if($src -eq $Target){throw "Source and target are identical: $Target"}
  if(Test-Path -LiteralPath $Target){
   $entry=Get-Item -LiteralPath $Target -Force
   if($entry.PSIsContainer -or ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint)){throw "Unexpected staging path: $Target"}
   if((Get-FileHash -LiteralPath $src).Hash -eq (Get-FileHash -LiteralPath $Target).Hash){return}
   throw "Staged dependency differs. Choose an empty OutputRoot: $Target"
  }
  if($reuse -and [IO.Path]::GetPathRoot($src) -eq [IO.Path]::GetPathRoot($Target)){
   New-Item -ItemType HardLink -Path $Target -Target $src -ErrorAction Stop | Out-Null
  }else{[IO.File]::Copy($src,$Target,$false)}
 }
 Add-Type -AssemblyName System.IO.Compression.FileSystem
 Add-Type -AssemblyName System.IO.Compression
 foreach($asset in @('onnxruntime.dll','DirectML.dll')){
  if(Test-Path -LiteralPath (Join-Path $RuntimeRoot $asset)){Copy-ImmutableResource014 (Join-Path $RuntimeRoot $asset) (Join-Path $portable $asset)}
  elseif(!(Test-Path -LiteralPath (Join-Path $portable $asset))){throw "Missing runtime asset: $asset"}
 }
 $licenses=@('docs\native-notices\ffmpeg.txt','docs\native-notices\torchfcpe.txt','docs\native-notices\rvc-pitch.txt','vendor\vst3\pluginterfaces\LICENSE.txt','vendor\mobile-rvc\LICENSE','vendor\mobile-rvc\RVC-MIT.txt','vendor\mobile-rvc\LICENSE-ContentVec','vendor\mobile-rvc\Apache-2.0.txt','vendor\ort\LICENSE','vendor\ort\ThirdPartyNotices.txt','vendor\ort\DirectML-License.txt','vendor\ort\DirectML-ThirdParty.txt','vendor\RVC-Realtime\LICENSE')
 $licenses+='docs\native-notices\GPL-3.0.txt'
 Get-Content -Encoding UTF8 -LiteralPath $licenses | Set-Content -LiteralPath "$portable\LICENSE.txt" -Encoding utf8
 Get-Content vendor\miniaudio.h -Tail 48 -Encoding UTF8 | Add-Content -Encoding UTF8 -LiteralPath "$portable\LICENSE.txt"
 Get-Content -LiteralPath 'docs\native-notices\GCC-RUNTIME.txt','docs\native-notices\mingw-w64.txt','docs\native-notices\winpthreads.txt' -ErrorAction SilentlyContinue | Add-Content -LiteralPath "$portable\LICENSE.txt" -Encoding utf8
 New-Item -ItemType Directory -Force -Path "$portable\tools","$portable\webui","$portable\models\rvc" | Out-Null
 Copy-Item -LiteralPath tools\import_voice.py,tools\rvc_train_worker.py,tools\speaker_index.py,tools\separate.py,tools\f0_worker.py,tools\rvc_model_tools.py -Destination "$portable\tools" -Force
 Copy-Item -LiteralPath vendor\mobile-rvc\synth_modules.py -Destination "$portable\tools\synth_modules.py" -Force
 New-Item -ItemType Directory -Force -Path "$portable\tools\ffmpeg" | Out-Null
 Copy-ImmutableResource014 tools\ffmpeg\ffmpeg.exe "$portable\tools\ffmpeg\ffmpeg.exe"
 foreach($doc in @('MODEL_GUIDE.md','README.md','CHANGELOG.md',('CHANGELOG-'+$Version+'.md'),'README-FOR-GEMINI.md')){
  if(Test-Path -LiteralPath (Join-Path $PSScriptRoot $doc)){Copy-Item -LiteralPath (Join-Path $PSScriptRoot $doc) -Destination $portable -Force}
  else{throw "Missing release document: $doc"}
 }
 $files=@('TimbreFacet.exe','TimbreFacetCore.dll','onnxruntime.dll','DirectML.dll','LICENSE.txt','MODEL_GUIDE.md','README.md','CHANGELOG.md',('CHANGELOG-'+$Version+'.md'),'README-FOR-GEMINI.md','tools\import_voice.py','tools\speaker_index.py','tools\separate.py','tools\f0_worker.py','tools\rvc_model_tools.py','tools\synth_modules.py','tools\rvc_train_worker.py','tools\ffmpeg\ffmpeg.exe')
 # Release documents are embedded in Setup and included in the portable tree.
 $releaseDocs=@('UI-DESIGN-0.1.4.md','FEATURE-MATRIX-0.1.4.md','TEST-REPORT-0.1.4.md','PERFORMANCE-0.1.4.md','MIGRATION-0.1.4.md','KNOWN-ISSUES-0.1.4.md','RC2-LICENSE-AUDIT.md','RC2-PROGRESS.md')
 New-Item -ItemType Directory -Force -Path "$portable\docs"|Out-Null
 foreach($doc in $releaseDocs){
  $srcDoc=Join-Path $PSScriptRoot "docs\$doc"
  if(!(Test-Path -LiteralPath $srcDoc)){throw "Missing release document: docs\$doc"}
  Copy-Item -LiteralPath $srcDoc -Destination "$portable\docs\$doc" -Force
  $files+=('docs\'+$doc)
 }
 $weights=@('models\rvc\_base\content.onnx','models\rvc\_base\rmvpe.onnx','models\rvc\_base\fcpe.onnx')
 New-Item -ItemType Directory -Force -Path "$portable\models\rvc\_base"|Out-Null
 foreach($file in $weights){Copy-ImmutableResource014 $file (Join-Path $portable $file)}
 $files+=$weights
 # Pack the complete upstream RVC source tree (MIT, commit 81eed5e), without trimming: 283 files including 10 assets.
 $upstream=Join-Path $PSScriptRoot 'webui\rvc_webui'
 if(!(Test-Path -LiteralPath $upstream)){throw "Missing upstream RVC source tree: $upstream"}
 $dstRoot=Join-Path $portable 'webui\rvc_webui'
 if(Test-Path -LiteralPath $dstRoot){
  if((Get-Item -LiteralPath $dstRoot -Force).Attributes -band [IO.FileAttributes]::ReparsePoint){throw "Redirected WebUI output: $dstRoot"}
  if(Get-ChildItem -LiteralPath $dstRoot -Force -Recurse -Attributes ReparsePoint | Select-Object -First 1){throw "Unexpected reparse point under $dstRoot"}
 }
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
   if($parts[0] -eq 'assets' -or (Test-Path -LiteralPath $dst)){Copy-ImmutableResource014 $item.FullName $dst}
   else{[IO.File]::Copy($item.FullName,$dst,$false)}
   $sourceRel+=('webui\rvc_webui\'+$rel)
  }
 }
 $sourceRel=$sourceRel|Sort-Object
 if($sourceRel.Count -ne 283){throw "Upstream source pack must contain exactly 283 files, got $($sourceRel.Count)"}
 $stagedWebUI=@(Get-ChildItem -LiteralPath $dstRoot -Recurse -Force -File | ForEach-Object {$_.FullName.Substring($portable.Length+1)})
 if(Compare-Object -ReferenceObject $sourceRel -DifferenceObject $stagedWebUI -CaseSensitive){throw 'Unexpected files in WebUI staging. Use a clean package output.'}
 $files+=$sourceRel
 $manifestLines=@('static class SourceManifest {',' public static string[] Names = new string[] {')
 foreach($rel in $sourceRel){$manifestLines+=('  "'+$rel.Replace('\','\\')+'",')}
 $manifestLines+=@(' };','}')
 [IO.File]::WriteAllLines((Join-Path $PSScriptRoot 'src\SourceManifest.generated.cs'),$manifestLines,(New-Object Text.UTF8Encoding($false)))

 # 1) Stage relocatable Python runtime (hardlinked from .venv on the same NTFS volume) and pymss weights (hardlinked).
 & python tools\stage_runtime.py $portable --weights
 if($LASTEXITCODE){throw 'Python staging failed'}
 if(!(Test-Path -LiteralPath "$portable\runtime\python\python.exe")){throw 'Staged runtime python.exe missing'}
 $extra=@([IO.Directory]::GetFiles("$portable\assets\pymss_weights") | Where-Object {$_ -match '\.(ckpt|yaml)$'})
 if(($extra | Where-Object {$_ -like '*.ckpt'}).Count -ne 5){throw 'Missing separation weights'}
 if($reuse){
  foreach($part in @('PythonRuntime','SeparateWeights')){
   $existing=Join-Path $reuse "TimbreFacet-$Version-$part-x64.zip"
   $name=Join-Path $OutputRoot "TimbreFacet-$packageVersion-$part-x64.zip"
   Copy-ImmutableResource014 $existing $name
   Write-Host "Staged for full content verification: $name"
  }
 }else{
 # 2) Standalone runtime archive.
 & .\tools\runtime_archive.ps1 $portable $runtimeZip
 if(!(Test-Path -LiteralPath $runtimeZip)){throw 'Runtime archive missing'}
 # 3) Separate-weights archive so Setup can deploy assets automatically next to the runtime archive.
 if(Test-Path -LiteralPath $weightsZip){Remove-Item -LiteralPath $weightsZip -Force}
 $warchive=[System.IO.Compression.ZipFile]::Open($weightsZip,[System.IO.Compression.ZipArchiveMode]::Create)
 try{
  foreach($f in $extra){
   $relEntry=$f.Substring($portable.Length+1).Replace('\','/')
   [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($warchive,$f,$relEntry,[System.IO.Compression.CompressionLevel]::Fastest) | Out-Null
  }
 }finally{$warchive.Dispose()}
 if(!(Test-Path -LiteralPath $weightsZip)){throw 'Separation weights archive missing'}
 }
 # 4) Resource-pack metadata compiled into Setup (name / bytes / SHA256 / uncompressed bytes).
 function Get-ZipUncompressed([string]$zipPath){
  $a=[System.IO.Compression.ZipFile]::OpenRead($zipPath)
  try{$sum=0L;foreach($e in $a.Entries){$sum+=$e.Length};return $sum}finally{$a.Dispose()}
 }
 $rtHash=(Get-FileHash -Algorithm SHA256 -LiteralPath $runtimeZip).Hash.ToLowerInvariant()
 $wHash=(Get-FileHash -Algorithm SHA256 -LiteralPath $weightsZip).Hash.ToLowerInvariant()
 $rtRaw=Get-ZipUncompressed $runtimeZip
 $wRaw=Get-ZipUncompressed $weightsZip
 $packsCode=@"
// Generated from the packaged archives by build.ps1. Do not edit by hand.
static class Packs014 {
 public static readonly string[] Names=new string[]{"$([IO.Path]::GetFileName($runtimeZip))","$([IO.Path]::GetFileName($weightsZip))"};
 public static readonly long[] Lengths=new long[]{$((Get-Item -LiteralPath $runtimeZip).Length),$((Get-Item -LiteralPath $weightsZip).Length)};
 public static readonly string[] Sha256=new string[]{"$rtHash","$wHash"};
 public static readonly long[] Uncompressed=new long[]{$rtRaw,$wRaw};
}
"@
 [IO.File]::WriteAllText((Join-Path $PSScriptRoot 'src\Packs.generated.cs'),$packsCode,(New-Object Text.UTF8Encoding($false)))
 $embeddedList=Join-Path $RuntimeRoot 'installer-files.txt'
 $catalog=Join-Path $RuntimeRoot 'deployment014.tsv'
 [IO.File]::WriteAllLines($embeddedList,[string[]]$files,(New-Object Text.UTF8Encoding($false)))
 & python tools\installer_catalog014.py $portable $embeddedList $runtimeZip $weightsZip $catalog
 if($LASTEXITCODE){throw 'Invalid deployment inventory'}
 # 5) Compile Setup: embeds app, docs, tools, _base weights and full upstream source; runtime + pymss weights are deployed from the verified packs beside it.
 $wizard=@('/nologo','/utf8output','/codepage:65001','/platform:x64','/optimize+',"/lib:$fx\WPF",'/r:PresentationFramework.dll,WindowsBase.dll,PresentationCore.dll,System.Xaml.dll,Microsoft.CSharp.dll,System.Security.dll,System.IO.Compression.dll,System.IO.Compression.FileSystem.dll,System.Windows.Forms.dll,System.Drawing.dll',"/resource:$catalog,deployment014.tsv",'/resource:src\Installer.xaml,wizard' ,'/resource:src\TimbreFacet.ico,brandicon')+@($files|ForEach-Object {"/resource:$portable\$_,$_"} )+@('/win32icon:src\TimbreFacet.ico','/target:winexe',"/out:$setup",'src\BuildInfo.generated.cs','src\SourceManifest.generated.cs','src\Packs.generated.cs','src\LocalPaths014.cs','src\SetupDeployment014.cs','src\SetupTransaction014.cs','src\Setup.cs')
 $rsp=Join-Path $RuntimeRoot 'installer.rsp'
 $rspLines=@($wizard | ForEach-Object { if($_ -match '\s'){'"'+($_ -replace '"','\"')+'"'}else{$_} })
 [IO.File]::WriteAllLines($rsp,$rspLines,(New-Object Text.UTF8Encoding($true)))
 & "$fx\csc.exe" "@$rsp"
 if($LASTEXITCODE){throw 'Installer compilation failed'}
 Write-Host "Packaged $setup"
 if($Stage -eq 'Installer'){return}
 # 6) Complete portable archive: embedded files + pymss weights + runtime + full upstream source.
 $runtimeRel=@([IO.Directory]::GetFiles("$portable\runtime",'*',[IO.SearchOption]::AllDirectories) | Where-Object {$_ -notmatch '\\__pycache__\\|\.pyc$'} | ForEach-Object {$_.Substring($portable.Length+1)})
 $allFiles=@($files)+@($extra | ForEach-Object {$_.Substring($portable.Length+1)})+@($runtimeRel)
 $allFiles=$allFiles|Sort-Object -Unique
 if(Test-Path -LiteralPath $zip){throw "Refusing to replace $zip"}
 $archivePath=$zip
 if($env:TF_WINDOWS_ARCHIVE_DIR014){
  $storage=(Resolve-Path -LiteralPath $env:TF_WINDOWS_ARCHIVE_DIR014).Path
  $archivePath=Join-Path $storage ([IO.Path]::GetFileName($zip))
  if(Test-Path -LiteralPath $archivePath){throw "Refusing to replace $archivePath"}
 }
 $archive=[System.IO.Compression.ZipFile]::Open($archivePath,[System.IO.Compression.ZipArchiveMode]::Create)
 try{
  foreach($file in $allFiles){
   [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,(Join-Path $portable $file),$file.Replace('\','/')) | Out-Null
  }
 }finally{$archive.Dispose()}
 if($archivePath -ne $zip){
  New-Item -ItemType SymbolicLink -Path $zip -Target $archivePath -ErrorAction Stop | Out-Null
  Write-Host "Full portable ZIP stored at $archivePath"
 }
 if(!(Test-Path -LiteralPath $zip)){throw 'Portable zip packaging failed'}
 Write-Host "Packaged $zip ($($allFiles.Count) entries)"
 $hashLines=@()
 $hashItems=@($zip,$setup,$runtimeZip,$weightsZip)+@($files | ForEach-Object {Join-Path $portable $_})+@($extra)
 foreach($item in $hashItems){
  $hash=(Get-FileHash -Algorithm SHA256 -LiteralPath $item).Hash.ToLowerInvariant()
  $relative=$item.Substring($OutputRoot.TrimEnd('\').Length+1).Replace('\','/')
  $hashLines += "$hash  $relative"
 }
 [IO.File]::WriteAllLines((Join-Path $OutputRoot "SHA256-$packageVersion.txt"),[string[]]$hashLines,(New-Object Text.UTF8Encoding($false)))
}
