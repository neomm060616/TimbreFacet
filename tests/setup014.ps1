param([string]$Evidence='')
$ErrorActionPreference='Stop'
$project=(Resolve-Path "$PSScriptRoot\..").Path
if(!$Evidence){$Evidence=Join-Path $project 'build\rc2\setup-tests'}
$case=Join-Path $Evidence ('run-'+[guid]::NewGuid().ToString('N').Substring(0,10))
New-Item -ItemType Directory -Path $case | Out-Null
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
Push-Location $case
try{
 $utf8=New-Object Text.UTF8Encoding($false)
 [IO.File]::WriteAllText("$case\probe.cs",'using System;using System.IO;class Startup{static int Main(string[] args){if(args.Length!=1||args[0]!="--verify-install")return 7;return File.Exists("fail.start")?42:0;}}',$utf8)
 & "$fx\csc.exe" /nologo /optimize+ /target:winexe /out:TimbreFacet.exe probe.cs
 if($LASTEXITCODE){throw 'fixture compilation'}
 [IO.File]::WriteAllText("$case\TimbreFacetCore.dll","Core managed payload",$utf8)
 [IO.File]::WriteAllText("$case\manual.md","Managed release notes",$utf8)
 $notes='CHANGELOG-'+(Get-Content -LiteralPath "$project\VERSION" -Raw).Trim()+'.md'
 Copy-Item -LiteralPath "$project\$notes" -Destination "$case\$notes"
 $paths=@('TimbreFacet.exe','TimbreFacetCore.dll','manual.md',$notes)
 [IO.File]::WriteAllLines("$case\embedded.txt",$paths,$utf8)
 Add-Type -AssemblyName System.IO.Compression.FileSystem
 Add-Type -AssemblyName System.IO.Compression
 $lengths=@();$unpacked=@();$hashes=@()
 foreach($zipname in 'runtime.zip','weights.zip'){
  $a=[IO.Compression.ZipFile]::Open("$case\$zipname",'Create')
  $sum=0L
  $names=if($zipname -eq 'runtime.zip'){@('runtime/python/python.exe','runtime/python/Lib/keep.py','runtime/python/lib2/skip.dll')}else{@('assets/pymss_weights/weight.ckpt','assets/pymss_weights/model.yaml')}
  try{foreach($name in $names){
   $f=Join-Path $case $name
   [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($f)) | Out-Null
   [IO.File]::WriteAllText($f,"payload-$name",$utf8)
   $sum+=(Get-Item -LiteralPath $f).Length
   [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($a,$f,$name) | Out-Null
  }}finally{$a.Dispose()}
  $lengths+=(Get-Item -LiteralPath "$case\$zipname").Length
  $unpacked+=$sum
  $hashes+='"'+(Get-FileHash -LiteralPath "$case\$zipname").Hash+'"'
 }
 $meta='static class Packs014 { public static string[] Names={"runtime.zip","weights.zip"}; public static long[] Lengths={'+($lengths -join ',')+'};public static long[] Uncompressed={'+($unpacked -join ',')+'};public static string[] Sha256={'+($hashes -join ',')+'}; }'
 [IO.File]::WriteAllText("$case\packs.cs",$meta,$utf8)
 & python -X utf8 "$project\tools\installer_catalog014.py" . embedded.txt runtime.zip weights.zip catalog.tsv
 if($LASTEXITCODE){throw 'fixture catalog'}
 $options=@('/nologo','/codepage:65001','/platform:x64',"/lib:$fx\WPF",'/r:PresentationFramework.dll,WindowsBase.dll,PresentationCore.dll,System.Xaml.dll,Microsoft.CSharp.dll,System.Security.dll,System.IO.Compression.dll,System.IO.Compression.FileSystem.dll,System.Windows.Forms.dll,System.Drawing.dll','/target:exe','/main:SetupTest','/out:TestSetup.exe','/resource:catalog.tsv,deployment014.tsv','packs.cs')
 $options+=@($paths|ForEach-Object{"/resource:$_,$_"} )
 $options+=@('Setup','SetupDeployment014','SetupTransaction014','LocalPaths014','BuildInfo.generated')|ForEach-Object{"$project\src\$_.cs"}
 & "$fx\csc.exe" @options "$project\tests\setup014_probe.cs"
 if($LASTEXITCODE){throw 'setup test compilation'}
 & .\TestSetup.exe | Tee-Object "$case\result.txt"
 if($LASTEXITCODE){throw "Setup fixture failure $case"}
 Write-Host "Evidence $case"
}finally{Pop-Location}
