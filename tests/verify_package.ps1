$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot\.."
$out="$pwd\release\0.1.3"
$setup="$out\安装包\TimbreFacet-0.1.3-Setup-x64.exe"
$probe="$pwd\build\verify-package"
New-Item -ItemType Directory -Force $probe | Out-Null
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 "/out:$probe\check.exe" tests\installer_probe.cs
if($LASTEXITCODE){throw 'compile'}
& "$probe\check.exe" $setup "$probe\installed"
if($LASTEXITCODE){throw 'extract'}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip=[IO.Compression.ZipFile]::OpenRead("$out\TimbreFacet-0.1.3-Windows-x64.zip")
try{
 if($zip.Entries.Count -ne 15){throw 'file count'}
 foreach($entry in $zip.Entries){
  $n=$entry.FullName
  $s=$entry.Open()
  try{$h=(Get-FileHash -InputStream $s -Algorithm SHA256).Hash}finally{$s.Dispose()}
  if((Get-FileHash -LiteralPath "$probe\installed\$n").Hash -ne $h -or (Get-FileHash -LiteralPath "$out\免安装版\$n").Hash -ne $h){throw $n}
 }
}finally{$zip.Dispose()}
foreach($f in $setup,"$out\免安装版\TimbreFacet.exe","$out\免安装版\TimbreFacetCore.dll"){
 $ver=(Get-Item $f).VersionInfo.FileVersion
 Write-Output "$f $ver"
 if($ver -ne '0.1.3.0'){throw 'version'}
}
'PASS 15 payloads identical'
