param([string]$Portable,[string]$Destination,[switch]$Force)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
Add-Type -AssemblyName System.IO.Compression
$root=Join-Path $Portable 'runtime'
if(!(Test-Path -LiteralPath (Join-Path $root 'python\python.exe'))){throw "Runtime not staged: $root\python\python.exe missing. Run tools\stage_runtime.py first."}
$entries=@([IO.Directory]::GetFiles($root,'*',[IO.SearchOption]::AllDirectories) | Where-Object {$_ -notmatch '\\__pycache__\\|\.pyc$'})
if($entries.Count -lt 1000){throw "Runtime staging unexpectedly small: $($entries.Count) files"}
if(!$Force -and (Test-Path -LiteralPath $Destination)){
 $archive=[System.IO.Compression.ZipFile]::OpenRead($Destination)
 try{
  $valid=$archive.Entries.Count -eq $entries.Count
  if($valid){
   foreach($f in $entries){
    $entry=$archive.GetEntry($f.Substring($Portable.Length+1).Replace('\','/'))
    if(!$entry -or $entry.Length -ne ([IO.FileInfo]$f).Length -or ([IO.FileInfo]$f).LastWriteTimeUtc -gt ([IO.FileInfo]$Destination).LastWriteTimeUtc){$valid=$false;break}
   }
  }
 }finally{$archive.Dispose()}
 if($valid){Write-Host "Runtime archive up to date: $Destination ($($entries.Count) entries)";return}
}
$tmp=$Destination+'.building'
if(Test-Path -LiteralPath $tmp){Remove-Item -LiteralPath $tmp -Force}
$archive=[System.IO.Compression.ZipFile]::Open($tmp,[System.IO.Compression.ZipArchiveMode]::Create)
try{
 foreach($f in $entries){
  [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$f,$f.Substring($Portable.Length+1).Replace('\','/')) | Out-Null
 }
}finally{$archive.Dispose()}
$check=[System.IO.Compression.ZipFile]::OpenRead($tmp)
try{
 if($check.Entries.Count -ne $entries.Count){throw "Runtime archive entry count mismatch: $($check.Entries.Count) != $($entries.Count)"}
}finally{$check.Dispose()}
Move-Item -LiteralPath $tmp -Destination $Destination -Force
Write-Host "Runtime archive written: $Destination ($($entries.Count) entries, $((Get-Item -LiteralPath $Destination).Length) bytes)"
