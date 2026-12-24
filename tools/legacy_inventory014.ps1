# Extract hashes for the two previously shipped Setup programs, including Setup.exe itself.
# Run in separate powershell.exe processes so versions cannot share an assembly binding.
param([Parameter(Mandatory)][string]$Installer,[ValidateSet('013','rc1')][string]$Label,[Parameter(Mandatory)][string]$Output)
$ErrorActionPreference='Stop'
$path=(Resolve-Path -LiteralPath $Installer).Path
$expected=@{'013'='555897d3df38df2c61740cd1cc7d71c150823bb43f34402fa3a638e46cec5399';rc1='7b8da041ecc832399e433886aebf36045b2decba5d8533397480fc3b7ddc770a'}
if((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $expected[$Label]){throw 'Unexpected previous installer'}
$asm=[Reflection.Assembly]::LoadFrom($path)
$names=$asm.GetType('Installer').GetField('names','Static,NonPublic').GetValue($null)
$sha=[Security.Cryptography.SHA256]::Create()
try{
 $lines=foreach($item in ($names | Sort-Object)){
  $stream=if($item -eq 'Setup.exe'){[IO.File]::OpenRead($path)}else{$asm.GetManifestResourceStream($item)}
  try{
   $hash=[BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','').ToLowerInvariant()
   $Label+[char]9+$hash+[char]9+$stream.Length+[char]9+$item.Replace('\','/')
  }finally{$stream.Dispose()}
 }
 [IO.File]::WriteAllLines($Output,[string[]]$lines,(New-Object Text.UTF8Encoding($false)))
 Write-Host "Verified $Label $($lines.Count) files"
}finally{$sha.Dispose()}
