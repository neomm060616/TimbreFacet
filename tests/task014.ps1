[CmdletBinding()]
param([string]$EvidenceDirectory='')
$ErrorActionPreference='Stop'
$projectRoot=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
. (Join-Path $PSScriptRoot '_portable.ps1')
if(!$EvidenceDirectory){$EvidenceDirectory=Join-Path $projectRoot 'docs\rc1\screenshots'}
$EvidenceDirectory=[IO.Path]::GetFullPath($EvidenceDirectory)
New-Item -ItemType Directory -Path $EvidenceDirectory -Force | Out-Null
$frameworkDirectory="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$previousEvidence=$env:TF_EVIDENCE014
try{
 Push-Location $projectRoot
 & "$frameworkDirectory\csc.exe" /nologo /utf8output /platform:x64 /codepage:65001 "/lib:$frameworkDirectory\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll "/out:build\task014_probe.exe" "tests\task014_probe.cs"
 if($LASTEXITCODE){throw 'Task probe compilation failed'}
 Copy-Item -LiteralPath "build\task014_probe.exe" -Destination $runtimeDirectory -Force
 $env:TF_EVIDENCE014=$EvidenceDirectory
 Push-Location $runtimeDirectory
 try{& .\task014_probe.exe; if($LASTEXITCODE){throw 'Task/menu probe failed'}}finally{Pop-Location}
 Write-Output "Evidence saved in $EvidenceDirectory"
}finally{
 $env:TF_EVIDENCE014=$previousEvidence
 Pop-Location
}
