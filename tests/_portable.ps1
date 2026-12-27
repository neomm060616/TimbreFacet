# Shared portable-directory resolver for 0.1.4 tests (dot-source after $projectRoot/$root is set).
# Priority: $env:TF_PORTABLE -> release\0.1.4-rc.2\免安装版 -> release\0.1.4\免安装版 -> release\免安装版
$runtimeDirectory=$null
if($env:TF_PORTABLE -and (Test-Path -LiteralPath (Join-Path $env:TF_PORTABLE 'TimbreFacet.exe'))){
 $runtimeDirectory=(Resolve-Path -LiteralPath $env:TF_PORTABLE).Path
}elseif($projectRoot -and (Test-Path -LiteralPath (Join-Path $projectRoot 'release\0.1.4-rc.2\免安装版\TimbreFacet.exe'))){
 $runtimeDirectory=Join-Path $projectRoot 'release\0.1.4-rc.2\免安装版'
}elseif($projectRoot -and (Test-Path -LiteralPath (Join-Path $projectRoot 'release\0.1.4\免安装版\TimbreFacet.exe'))){
 $runtimeDirectory=Join-Path $projectRoot 'release\0.1.4\免安装版'
}elseif($projectRoot){
 $runtimeDirectory=Join-Path $projectRoot 'release\免安装版'
}
if(!$runtimeDirectory -or !(Test-Path -LiteralPath (Join-Path $runtimeDirectory 'TimbreFacet.exe'))){
 throw '未找到已构建的免安装版目录（TF_PORTABLE 或 release\0.1.4-rc.2\免安装版 / release\0.1.4\免安装版）'
}
