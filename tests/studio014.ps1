[CmdletBinding()]
param([string]$EvidenceDirectory='')
$ErrorActionPreference='Stop'
$projectRoot=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$runtimeDirectory=Join-Path $projectRoot 'release\免安装版'
if(!$EvidenceDirectory){$EvidenceDirectory=Join-Path $projectRoot 'docs\alpha2\screenshots'}
$EvidenceDirectory=[IO.Path]::GetFullPath($EvidenceDirectory)
$frameworkDirectory="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$previousEvidence=$env:TF_EVIDENCE014
try{
 Push-Location $projectRoot
 & "$frameworkDirectory\csc.exe" /nologo /utf8output /platform:x64 /codepage:65001 "/lib:$frameworkDirectory\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll "/out:build\studio014_probe.exe" "tests\studio014_probe.cs"
 if($LASTEXITCODE){throw 'Studio probe compilation failed'}
 Copy-Item -LiteralPath "build\studio014_probe.exe" -Destination $runtimeDirectory -Force
 $env:TF_EVIDENCE014=$EvidenceDirectory
 Push-Location $runtimeDirectory
 try{& .\studio014_probe.exe; if($LASTEXITCODE){throw 'Studio regression failed'}}finally{Pop-Location}
 Write-Output "Evidence saved in $EvidenceDirectory"
}finally{
 $env:TF_EVIDENCE014=$previousEvidence
 Pop-Location
}
