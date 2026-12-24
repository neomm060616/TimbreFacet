$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot\.."
$env:TMP="$pwd\build";$env:TEMP=$env:TMP
$env:TF_PROBE_HOME="$pwd\build\probe-profile\0.1.3\Guest"
if((Get-FileHash release\免安装版\TimbreFacetCore.dll).Hash -ne (Get-FileHash release\0.1.3\免安装版\TimbreFacetCore.dll).Hash){throw 'Wrong QA core'}
Copy-Item release\0.1.3\免安装版\TimbreFacet.exe release\免安装版 -Force
python tests/prepare_speech.py
if($LASTEXITCODE){throw 'Missing QA speech'}
$failed=@()
foreach($t in 'test_base_filter','test_auto_index','test_config_migration','test_protect_steps','test_native_inference','test_f0_fallback','test_offline_cli'){
 if($t -eq 'test_protect_steps'){
  $folder="$pwd\build\protect-profile\0.1.3\Guest"
  New-Item -ItemType Directory -Force -Path $folder|Out-Null
  Copy-Item "$env:TF_PROBE_HOME\preferences.json" $folder -Force
 }
 $extra=@()
 if($t -eq 'test_native_inference'){$extra=@("$pwd\build\speech.wav","$pwd\build\ui.wav")}
 & pwsh -NoProfile -File ".\tests\$t.ps1" @extra *> "build\$t.log"
 if($LASTEXITCODE -ne 0 -or !(Select-String -Path "build\$t.log" -Pattern "PASS " -Quiet)){$failed+=$t}
 "$t exit=$LASTEXITCODE"
 Get-Content "build\$t.log" -Tail 3
}

if($failed.Count){throw ($failed -join ",")}
