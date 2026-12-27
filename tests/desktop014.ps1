[CmdletBinding()]
param([Parameter(Mandatory)][string]$Portable,[Parameter(Mandatory)][string]$Evidence)
$ErrorActionPreference='Stop'
$port=(Resolve-Path -LiteralPath $Portable).Path
$dir=[IO.Path]::GetFullPath($Evidence)
if(!(Test-Path -LiteralPath "$port\TimbreFacet.exe") -or !(Test-Path -LiteralPath "$port\models\rvc\QA_RC2\voice.onnx")){throw 'Use the dedicated QA portable with a QA_RC2 test voice'}
if(Test-Path -LiteralPath $dir){throw "Evidence path must be new: $dir"}
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$exe=Join-Path $port ('_tf_desktop_'+[guid]::NewGuid().ToString('N')+'.exe')
Push-Location $port
try{
 & "$fx\csc.exe" /nologo /utf8output /codepage:65001 /platform:x64 "/win32manifest:$PSScriptRoot\..\src\TimbreFacet.manifest" "/lib:$fx\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Windows.Forms.dll,System.Drawing.dll "/out:$exe" "$PSScriptRoot\desktop014_probe.cs"
 if($LASTEXITCODE){throw 'Desktop probe compilation failed'}
 $p=Start-Process -FilePath $exe -ArgumentList ('"'+$dir+'"') -WorkingDirectory $port -WindowStyle Hidden -PassThru -RedirectStandardOutput "$dir.log" -RedirectStandardError "$dir.err"
 $handle=$p.Handle
 if(!$p.WaitForExit(120000)){$p.Kill();throw 'Desktop probe timed out'}
 Get-Content -LiteralPath "$dir.log","$dir.err"
 if($p.ExitCode -ne 0){throw "Desktop probe failed: $($p.ExitCode)"}
}finally{
 Pop-Location
 if(Test-Path -LiteralPath $exe){Remove-Item -LiteralPath $exe -Force}
}
