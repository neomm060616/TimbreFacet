param([string]$Portable,[string]$Destination)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
Add-Type -AssemblyName System.IO.Compression
$root=Join-Path $Portable 'runtime'
$entries=[IO.Directory]::GetFiles($root,'*',[IO.SearchOption]::AllDirectories) | Where-Object {$_ -notmatch '\\__pycache__\\|\.pyc$'}
if(Test-Path -LiteralPath $Destination){
 $archive=[System.IO.Compression.ZipFile]::OpenRead($Destination)
 try{
  $valid=$archive.Entries.Count -eq $entries.Count
  foreach($f in $entries){
   $entry=$archive.GetEntry($f.Substring($Portable.Length+1).Replace('\','/'))
   if(!$entry -or $entry.Length -ne ([IO.FileInfo]$f).Length -or ([IO.FileInfo]$f).LastWriteTimeUtc -gt ([IO.FileInfo]$Destination).LastWriteTimeUtc){$valid=$false;break}
  }
 }finally{$archive.Dispose()}
 if($valid){return}
}
$tmp=$Destination+'.building'
$archive=[System.IO.Compression.ZipFile]::Open($tmp,[System.IO.Compression.ZipArchiveMode]::Create)
try{
 foreach($f in $entries){
  [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$f,$f.Substring($Portable.Length+1).Replace('\','/')) | Out-Null
 }
}finally{$archive.Dispose()}
Move-Item -LiteralPath $tmp -Destination $Destination -Force
