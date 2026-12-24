param([string]$Portable='',[string]$Speech='')
$ErrorActionPreference='Stop'
$project=(Resolve-Path "$PSScriptRoot\..").Path
if(!$Portable){$Portable=Join-Path $project 'build\rc2\app\免安装版'}
if(!$Speech){$Speech=Join-Path $project 'build\speech.wav'}
$test=Join-Path $project ('build\rc2\history-'+[guid]::NewGuid().ToString('N').Substring(0,8))
[IO.Directory]::CreateDirectory($test)|Out-Null
$framework="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$framework\csc.exe" /nologo /utf8output /platform:x64 /codepage:65001 "/lib:$framework\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll "/out:$test\history.exe" "$PSScriptRoot\history014_probe.cs"
if($LASTEXITCODE){throw 'history compilation'}
foreach($asset in 'TimbreFacet.exe','TimbreFacetCore.dll','onnxruntime.dll','DirectML.dll'){Copy-Item -LiteralPath (Join-Path $Portable $asset) -Destination $test}
Push-Location $test
try{
 foreach($op in 'initial','restart','final'){
  $p=Start-Process -FilePath "$test\history.exe" -WorkingDirectory $test -ArgumentList @('"'+$test+'" '+$op+' "'+$Speech+'"') -PassThru -WindowStyle Hidden -RedirectStandardOutput "$test\$op.log" -RedirectStandardError "$test\$op.err"
  if(!$p.WaitForExit(75000)){$p.Kill();throw "WPF probe hung $test"}
  Get-Content "$test\$op.log","$test\$op.err"
  if($p.ExitCode){throw "WPF probe failed $test $op"}
 }
 Write-Host "Evidence $test"
}finally{Pop-Location}
