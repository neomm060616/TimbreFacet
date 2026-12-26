param([string]$Portable,[switch]$Before)
$ErrorActionPreference='Stop'
$project=(Resolve-Path "$PSScriptRoot\..").Path
if(!$Portable){$Portable="$project\build\rc2\app\免安装版"}
$run=Join-Path $project ('build\rc2\library-safety-'+[guid]::NewGuid().ToString("N").Substring(0,8))
New-Item -ItemType Directory -Path $run |Out-Null
foreach($name in 'TimbreFacet.exe','TimbreFacetCore.dll'){Copy-Item -LiteralPath "$Portable\$name" -Destination $run}
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$fx\csc.exe" /nologo /utf8output /platform:x64 /codepage:65001 "/lib:$fx\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll "/out:$run\check.exe" "$PSScriptRoot\library_safety014.cs"
if($LASTEXITCODE){throw 'check compilation'}
Write-Host "Isolated WPF fixture $run"
$option=if($Before){'--before'}else{'--after'}
$p=Start-Process "$run\check.exe" -WorkingDirectory $run -ArgumentList $option -WindowStyle Hidden -PassThru -RedirectStandardOutput "$run\result.log" -RedirectStandardError "$run\error.log"
$handle=$p.Handle
if(!$p.WaitForExit(45000)){$p.Kill();throw 'timeout'}
Get-Content "$run\result.log","$run\error.log"
if($p.ExitCode -ne 0 -or (Select-String -LiteralPath "$run\result.log" -Pattern 'FAIL')){throw "Library protection test failed $run"}
