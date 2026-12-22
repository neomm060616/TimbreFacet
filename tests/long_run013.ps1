$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot\.."
$log="$pwd\build\stream-8h.log"
$report="$pwd\docs\STREAM-8H-0.1.3.md"
$start=Get-Date
if(Test-Path $log){Clear-Content -LiteralPath $log}
$checkpoint=$false
$last=''
@("# TimbreFacet 0.1.3 连续推理实测","","开始时间 $($start.ToString('s'))。FCPE、90 ms 分块，循环回放本地 QA 语音，未开启音频设备。每分钟记录累计处理量、单块耗时、超时块和子进程工作集。","") | Set-Content $report -Encoding UTF8
try{
 & .\build\stream_soak.exe "$pwd\build\verify-package\installed\onnxruntime.dll" "$pwd\release\免安装版\models\rvc\百灵女声" "$pwd\build\speech.wav" 28800 3 90 2>&1 | ForEach-Object {
  $line="$_"
  $line|Add-Content $log -Encoding UTF8
  if($line -match '^seconds=([0-9.]+) '){
   $last=$line
   if(!$checkpoint -and [double]::Parse($Matches[1],[Globalization.CultureInfo]::InvariantCulture) -ge 7200){
    @("## 2 小时检查点","",$line,"")|Add-Content $report -Encoding UTF8
    $checkpoint=$true
   }
  }
 }
 if($LASTEXITCODE -ne 0 -or !$checkpoint -or $last -notmatch '^seconds=2880[0-9]'){throw "Incomplete, exit $LASTEXITCODE"}
 @("## 8 小时结束","",$last,"","累计超时块见 late，工作集单位为字节。仅覆盖推理进程，未验证声卡和监听。")|Add-Content $report -Encoding UTF8
}catch{
 @("## 中断","","$_","",$last)|Add-Content $report -Encoding UTF8
 exit 1
}


