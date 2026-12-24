[CmdletBinding()]
param([string]$EvidenceDirectory='')
$ErrorActionPreference='Stop'
$projectRoot=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$runtimeDirectory=Join-Path $projectRoot 'release\免安装版'
if(!$EvidenceDirectory){$EvidenceDirectory=Join-Path $projectRoot 'docs\alpha6\screenshots'}
$EvidenceDirectory=[IO.Path]::GetFullPath($EvidenceDirectory)
New-Item -ItemType Directory -Path $EvidenceDirectory -Force | Out-Null
$frameworkDirectory="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$previousEvidence=$env:TF_EVIDENCE014
try{
 Push-Location $projectRoot
 & "$frameworkDirectory\csc.exe" /nologo /utf8output /platform:x64 /codepage:65001 "/lib:$frameworkDirectory\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll "/out:build\creator014_probe.exe" "tests\creator014_probe.cs"
 if($LASTEXITCODE){throw 'Creator probe compilation failed'}
 Copy-Item -LiteralPath "build\creator014_probe.exe" -Destination $runtimeDirectory -Force
 $env:TF_EVIDENCE014=$EvidenceDirectory
 Push-Location $runtimeDirectory
 try{
  $psi=New-Object System.Diagnostics.ProcessStartInfo
  $psi.FileName=Join-Path (Get-Location).Path 'creator014_probe.exe'
  $psi.WorkingDirectory=(Get-Location).Path
  $psi.UseShellExecute=$false
  $psi.RedirectStandardOutput=$true
  $psi.RedirectStandardError=$true
  $psi.StandardOutputEncoding=[System.Text.Encoding]::UTF8
  $psi.StandardErrorEncoding=[System.Text.Encoding]::UTF8
  $psi.CreateNoWindow=$true
  $p=[System.Diagnostics.Process]::Start($psi)
  $stdout=$p.StandardOutput.ReadToEnd()
  $stderr=$p.StandardError.ReadToEnd()
  $p.WaitForExit()
  if($stdout){Write-Output $stdout}
  if($stderr){Write-Output $stderr}
  if($p.ExitCode){throw "Creator probe failed with exit code $($p.ExitCode)"}
  $p.Dispose()
 }finally{Pop-Location}
 Write-Output "Evidence saved in $EvidenceDirectory"
}finally{
 $env:TF_EVIDENCE014=$previousEvidence
 Pop-Location
}
