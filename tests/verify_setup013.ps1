$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..").Path
$port="$root\release\0.1.3\免安装版"
$setup="$root\release\0.1.3\安装包\TimbreFacet-0.1.3-Setup-x64.exe"
$a=[Reflection.Assembly]::ReflectionOnlyLoadFrom($setup)
$files=$a.GetManifestResourceNames() | Where-Object {$_ -like 'webui\rvc_webui\*'}
if($files.Count -ne 283){throw "Source count $($files.Count)"}
foreach($name in $a.GetManifestResourceNames()){
 if($name -in 'brandicon','wizard'){continue}
 $s=$a.GetManifestResourceStream($name)
 try{if((Get-FileHash -InputStream $s).Hash -ne (Get-FileHash -LiteralPath "$port\$name").Hash){throw "resource hash $name"}}finally{$s.Dispose()}
}
"PASS Setup 283 source resources and all bundled files match portable"

