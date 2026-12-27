#pragma once
namespace vc {
struct PythonF0 {
 HANDLE proc=nullptr,tx=nullptr,rx=nullptr,ready=nullptr;
 bool failed=false;
 ~PythonF0(){
  if(tx)CloseHandle(tx);
  if(proc){if(WaitForSingleObject(proc,300)!=WAIT_OBJECT_0)TerminateProcess(proc,1);CloseHandle(proc);}
  if(rx)CloseHandle(rx);
  if(ready)CloseHandle(ready);
 }
 bool launch(){
  wchar_t path[32768]={};GetModuleFileNameW(nullptr,path,32768);
  std::wstring root(path);root.resize(root.find_last_of(L"\\/"));
  auto py=root+L"\\runtime\\python\\python.exe";
  if(GetFileAttributesW(py.c_str())==INVALID_FILE_ATTRIBUTES)py=root+L"\\webui\\rvc_webui\\.venv\\Scripts\\python.exe";
  std::wstring cmd=L"\""+py+L"\" -IBu \""+root+L"\\tools\\f0_worker.py\"";
  SECURITY_ATTRIBUTES sa{sizeof(sa),nullptr,TRUE};
  HANDLE in=nullptr,out=nullptr;
  if(!CreatePipe(&in,&tx,&sa,65536))return false;
  if(!CreatePipe(&rx,&out,&sa,4096)){CloseHandle(in);return false;}
  SetHandleInformation(tx,HANDLE_FLAG_INHERIT,0);SetHandleInformation(rx,HANDLE_FLAG_INHERIT,0);
  auto log=root+L"\\f0-worker.log";
  HANDLE err=CreateFileW(log.c_str(),FILE_APPEND_DATA,FILE_SHARE_WRITE|FILE_SHARE_READ,&sa,OPEN_ALWAYS,0,nullptr);
  STARTUPINFOW si{};si.cb=sizeof(si);si.dwFlags=STARTF_USESTDHANDLES;si.hStdInput=in;si.hStdOutput=out;si.hStdError=err;
  // Keep the original stdin/stdout framing. An optional auto-reset event
  // avoids waiting for the next scheduler tick after a full result arrives.
  ready=CreateEventW(&sa,FALSE,FALSE,nullptr);
  if(ready)cmd+=L" --notify-event "+std::to_wstring(reinterpret_cast<uintptr_t>(ready));
  PROCESS_INFORMATION pi{};
  BOOL ok=CreateProcessW(py.c_str(),&cmd[0],nullptr,nullptr,TRUE,CREATE_NO_WINDOW,nullptr,root.c_str(),&si,&pi);
  if(ready)SetHandleInformation(ready,HANDLE_FLAG_INHERIT,0);
  CloseHandle(in);CloseHandle(out);if(err!=INVALID_HANDLE_VALUE)CloseHandle(err);
  if(!ok)return false;
  proc=pi.hProcess;CloseHandle(pi.hThread);return true;
 }
 bool infer(int k,const float* x,float* hz){
  if(failed)return false;
  failed=true;
  if(!proc&&!launch())return false;
  DWORD n=0;
  if(!WriteFile(tx,&k,4,&n,nullptr)||n!=4||!WriteFile(tx,x,9680*4,&n,nullptr)||n!=9680*4)return false;
  auto start=GetTickCount64();
  while(true){
   if(!PeekNamedPipe(rx,nullptr,0,nullptr,&n,nullptr)||GetTickCount64()-start>45000)return false;
   if(n>=240)break;
   if(ready){
    HANDLE events[]={proc,ready};
    DWORD status=WaitForMultipleObjects(2,events,FALSE,16);
    if(status!=WAIT_OBJECT_0+1&&status!=WAIT_TIMEOUT)return false;
   }else if(WaitForSingleObject(proc,2)!=WAIT_TIMEOUT)return false;
  }
  if(!ReadFile(rx,hz,240,&n,nullptr)||n!=240)return false;
  failed=false;return true;
 }
};
}
