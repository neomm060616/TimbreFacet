[CmdletBinding()]
param([string]$EvidenceDirectory='')
$ErrorActionPreference='Stop'
$projectRoot=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$runtimeDirectory=Join-Path $projectRoot 'release\免安装版'
if(!$EvidenceDirectory){$EvidenceDirectory=Join-Path $projectRoot ('build\alpha1-run-'+[guid]::NewGuid().ToString('N'))}
$EvidenceDirectory=[IO.Path]::GetFullPath($EvidenceDirectory)
$frameworkDirectory="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$previousEvidence=$env:TF_EVIDENCE014
try{
 Push-Location $projectRoot
 foreach($probe in 'workspace014_probe','startup014_probe'){
  & "$frameworkDirectory\csc.exe" /nologo /utf8output /platform:x64 /codepage:65001 "/lib:$frameworkDirectory\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll "/out:build\$probe.exe" "tests\$probe.cs"
  if($LASTEXITCODE){throw "Probe compilation failed: $probe"}
  Copy-Item -LiteralPath "build\$probe.exe" -Destination $runtimeDirectory -Force
 }
 $env:TF_EVIDENCE014=$EvidenceDirectory
 Push-Location $runtimeDirectory
 try{
  & .\workspace014_probe.exe
  if($LASTEXITCODE){throw 'Workspace regression failed'}
  & .\startup014_probe.exe
  if($LASTEXITCODE){throw 'Animated startup failed'}
  & .\startup014_probe.exe --no-startup-animation
  if($LASTEXITCODE){throw 'Direct startup failed'}
 }finally{Pop-Location}
 Write-Output "Evidence saved in $EvidenceDirectory"
}finally{
 $env:TF_EVIDENCE014=$previousEvidence
 Pop-Location
}
