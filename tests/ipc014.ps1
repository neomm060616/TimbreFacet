[CmdletBinding()]
param([Parameter(Mandatory)][string]$Portable,[Parameter(Mandatory)][string]$Output,[Parameter(Mandatory)][string]$Speech,
 [string]$Model='QA_RC2',[ValidateRange(1,86400)][int]$Seconds=60,
 [ValidateSet(0,1,2,3,4,5)][int]$Algorithm=3,[ValidateSet(70,90,110,140)][int]$Chunk=90)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..").Path
$port=(Resolve-Path -LiteralPath $Portable).Path
$wav=(Resolve-Path -LiteralPath $Speech).Path
$voice=(Resolve-Path -LiteralPath (Join-Path $port "models\rvc\$Model")).Path
$driver=(Resolve-Path -LiteralPath "$root\build\rc2\ipc-host\ipc014.exe").Path
$log=[IO.Path]::GetFullPath($Output)
if(Test-Path -LiteralPath $log){throw "Output must be new: $log"}
[IO.Directory]::CreateDirectory($log)|Out-Null
$env:PYTHONDONTWRITEBYTECODE='1'
$env:HF_HUB_OFFLINE='1'
$env:TRANSFORMERS_OFFLINE='1'
$env:PYTHONUTF8='1'
if((Get-FileHash -LiteralPath $wav).Hash -ne 'FA0BF1DE5F528DA8ABD93EF0559A31DC01573B34B9A06EA473FB1E693E5FA534'){throw 'Unexpected PCM source'}
$files=@($driver,$wav,"$port\TimbreFacet.exe","$port\TimbreFacetCore.dll","$port\onnxruntime.dll","$port\DirectML.dll","$voice\content.onnx","$voice\voice.onnx","$port\models\rvc\_base\fcpe.onnx","$port\models\rvc\_base\rmvpe.onnx")
if($Algorithm -ge 4){$files+=@("$port\tools\f0_worker.py","$port\runtime\python\python.exe")}
$hashes=Get-FileHash -LiteralPath $files -Algorithm SHA256
$hashes | Export-Csv -LiteralPath "$log\inputs.csv" -NoTypeInformation -Encoding UTF8
$envInfo=[ordered]@{
 startedUtc=[datetime]::UtcNow.ToString('o'); algorithm=@('PM','YIN','RMVPE','FCPE','Harvest','CREPE')[$Algorithm];seconds=$Seconds;chunk_ms=$Chunk
 source='Hashed 6 s local SAPI voice PCM, continuous real-time IPC replay';sample_rate=48000;input_packet=240;output='AiWorker.process -> measured local memory sink, no physical device'
 os=(Get-CimInstance Win32_OperatingSystem|Select-Object Caption,Version,BuildNumber,OSArchitecture,TotalVisibleMemorySize)
 cpu=(Get-CimInstance Win32_Processor|Select-Object Name,NumberOfCores,NumberOfLogicalProcessors)
 ram=(Get-CimInstance Win32_ComputerSystem).TotalPhysicalMemory
 audio=@(Get-CimInstance Win32_SoundDevice|Select-Object Name,Status)
 gpu=(& nvidia-smi --query-gpu=name,driver_version,memory.total --format=csv,noheader)
 model=$voice
}
$envInfo|ConvertTo-Json -Depth 6|Set-Content -LiteralPath "$log\environment.json" -Encoding UTF8
$arguments='"'+$port+'\onnxruntime.dll" "'+$voice+'" "'+$wav+'" '+$Seconds+' '+$Algorithm+' '+$Chunk
$p=Start-Process -FilePath $driver -WorkingDirectory $log -ArgumentList $arguments -WindowStyle Hidden -PassThru -RedirectStandardOutput "$log\report.log" -RedirectStandardError "$log\errors.log"
$handle=$p.Handle
$p.Id|Set-Content -LiteralPath "$log\parent.pid"
"UTC,device_index,gpu_percent,vram_used_MiB,vram_total_MiB,temperature_C,power_W"|Set-Content -LiteralPath "$log\gpu.csv" -Encoding ascii
Write-Host "Started pid=$($p.Id) $($envInfo.algorithm) $log"
$sample=if($Seconds -ge 3600){30000}else{5000}
do {
 try{
  $time=[DateTime]::UtcNow.ToString('o')
  $stats=(& nvidia-smi --query-gpu=index,utilization.gpu,memory.used,memory.total,temperature.gpu,power.draw --format=csv,noheader,nounits)
  if($LASTEXITCODE -ne 0){throw "GPU query $LASTEXITCODE"}
  foreach($line in $stats){($time+','+$line.Replace(', ',','))|Add-Content -LiteralPath "$log\gpu.csv" -Encoding ascii}
 }catch{($_.Exception.Message+" "+[datetime]::UtcNow.ToString('o')) |Add-Content -LiteralPath "$log\gpu-errors.log" -Encoding UTF8}
}while(!$p.WaitForExit($sample))
$p.WaitForExit()
$exit=$p.ExitCode
[IO.File]::WriteAllText("$log\exit.txt",([DateTime]::UtcNow.ToString('o')+' exit='+$exit))
Get-Content -LiteralPath "$log\report.log" -Tail 6
Get-Content -LiteralPath "$log\errors.log" -Tail 6
$after=Get-FileHash -LiteralPath $files -Algorithm SHA256
$after | Export-Csv -LiteralPath "$log\after.csv" -NoTypeInformation -Encoding UTF8
if(Compare-Object $hashes $after -Property Path,Hash){throw 'Inputs changed during replay'}
if($null -eq $exit){throw 'No process status'}
exit $exit
