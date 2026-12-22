$ErrorActionPreference='Continue'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$src=Join-Path $root 'release\免安装版'
if(!(Test-Path (Join-Path $src 'TimbreFacet.exe'))){throw '请先构建 release\免安装版'}
$tmp=Join-Path $env:TEMP ('tf11-host-'+[guid]::NewGuid().ToString('N'))
Copy-Item -LiteralPath $src -Destination $tmp -Recurse -Force
Remove-Item -LiteralPath (Join-Path $tmp 'webui') -Recurse -Force -ErrorAction SilentlyContinue
# Keep a fake port service at 7865 returning HTTP 200 "hello".
$fake=Join-Path $tmp 'fake_http.py'
@'
import http.server
class H(http.server.BaseHTTPRequestHandler):
    def do_GET(self):
        self.send_response(200); self.end_headers(); self.wfile.write(b'hello')
    def log_message(self,*a): pass
http.server.HTTPServer(('127.0.0.1',7865),H).serve_forever()
'@ | Set-Content -LiteralPath $fake -Encoding UTF8
$fakeProc=Start-Process -FilePath 'E:\python\python.exe' -ArgumentList "-I","-B",$fake -PassThru -WindowStyle Hidden
Start-Sleep -Milliseconds 800
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$fx\csc.exe" /nologo /platform:x64 /codepage:65001 "/lib:$fx\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Net.dll "/out:$(Join-Path $tmp 'probe.exe')" (Join-Path $PSScriptRoot 'webui_probe.cs') | Out-Null
if($LASTEXITCODE){throw 'probe compile failed'}
$probe=Start-Process -FilePath (Join-Path $tmp 'probe.exe') -WorkingDirectory $tmp -PassThru -WindowStyle Hidden -RedirectStandardOutput (Join-Path $tmp 'probe.out') -RedirectStandardError (Join-Path $tmp 'probe.err')
Start-Sleep -Seconds 8
$line=Get-Content (Join-Path $tmp 'probe.out') -ErrorAction SilentlyContinue | Select-Object -Last 1
"probe: $line"
if(!$line -or $line -notmatch 'url=http://127\.0\.0\.1:7866/'){ if(!$probe.HasExited){Stop-Process -Id $probe.Id -Force}; & $fakeProc | Stop-Process -Force -ErrorAction SilentlyContinue; throw 'fallback or fake-port skip failed' }
if(!$probe.HasExited){Stop-Process -Id $probe.Id -Force}
Start-Sleep -Seconds 2
$left=Get-CimInstance Win32_Process -Filter "Name='python.exe'" -ErrorAction SilentlyContinue | Where-Object { $_.CommandLine -match 'workbench\.py' -and $_.CommandLine -match 'tf11-host-' }
if($left){ throw 'python workbench child still alive after kill' }
if(!$fakeProc.HasExited){Stop-Process -Id $fakeProc.Id -Force}
Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue
Write-Host 'PASS webui host: webui/ missing fallback tools/workbench.py, fake port 7865 skipped, 7866 started, child cleaned'
exit 0
