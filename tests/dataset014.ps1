param([string]$TestRoot='C:\TFTest')
$ErrorActionPreference='Stop'
$project=(Resolve-Path "$PSScriptRoot\..").Path
$out=Join-Path $project ('build\rc2\copy-'+[guid]::NewGuid().ToString('N').Substring(0,8))
[IO.Directory]::CreateDirectory($out)|Out-Null
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /platform:x64 "/out:$out\copy.exe" "$project\src\DatasetCopy014.cs" "$project\src\LocalPaths014.cs" "$PSScriptRoot\dataset014_probe.cs"
if($LASTEXITCODE){throw 'probe compilation'}
$base=[IO.Path]::GetFullPath($TestRoot)
if(Test-Path -LiteralPath $base){$base=Join-Path $base ('TF-copy-'+[guid]::NewGuid().ToString('N'))}
$created=New-Item -ItemType Directory -Path $base
$base=$created.FullName
$junction=Join-Path $base 'junction-source\junction-loop'
$symbol=Join-Path $base 'symlink-source\link-out'
try{
 foreach($name in 'junction-source','symlink-source','outside'){New-Item -ItemType Directory -Path (Join-Path $base $name)|Out-Null}
 New-Item -ItemType Junction -Path $junction -Target "$base\junction-source" |Out-Null
 New-Item -ItemType SymbolicLink -Path $symbol -Target "$base\outside" |Out-Null
 & "$out\copy.exe" $base | Tee-Object "$out\result.txt"
 if($LASTEXITCODE){throw 'dataset tests'}
 Get-ChildItem -LiteralPath $base -Filter 'copy-incomplete-*.txt' | Copy-Item -Destination $out
 Write-Host "Evidence $out"
}finally{
 foreach($link in $junction,$symbol){
  if([IO.Directory]::Exists($link) -and ((Get-Item -LiteralPath $link -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)){
   [IO.Directory]::Delete($link,$false)
  }
 }
 $resolved=(Resolve-Path -LiteralPath $base).Path
 if($resolved -ne $created.FullName -or ($resolved -ne 'C:\TFTest' -and $created.Name -notmatch '^TF-copy-[a-f0-9]{32}$')){throw "Kept test directory $base"}
 if(Get-ChildItem -LiteralPath $resolved -Recurse -Force -Attributes ReparsePoint){throw 'Unexpected test link'}
 Remove-Item -LiteralPath $resolved -Recurse -Force
}
