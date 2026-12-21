#define WIN32_LEAN_AND_MEAN

#include <windows.h>
#include <shellapi.h>
#include <shlobj.h>
#include <wintrust.h>
#include <softpub.h>
#include <strsafe.h>
#include <string.h>
#include "build-id.h"

#define APP L"张浩电脑助手"
#define LEN(x) (sizeof(x)/sizeof((x)[0]))
#define WAKE L"Local\\ZhangHaoAssistant.Wake"

static BOOL atLeast48(DWORD version) { return version >= 528040; }

static BOOL frameworkReady(void) {
    const REGSAM views[] = {KEY_WOW64_32KEY, KEY_WOW64_64KEY};
    for (int i=0; i<2; ++i) {
        HKEY key;
        if (RegOpenKeyExW(HKEY_LOCAL_MACHINE,
            L"SOFTWARE\\Microsoft\\NET Framework Setup\\NDP\\v4\\Full",
            0, KEY_QUERY_VALUE | views[i], &key) != ERROR_SUCCESS) continue;
        DWORD release=0, type=0, size=sizeof(release);
        LONG rc=RegQueryValueExW(key,L"Release",NULL,&type,(BYTE*)&release,&size);
        RegCloseKey(key);
        if (rc==ERROR_SUCCESS && type==REG_DWORD && size==4 && atLeast48(release)) return TRUE;
    }
    return FALSE;
}

static BOOL verifiedSetup(const wchar_t *path, HANDLE file) {
    WINTRUST_FILE_INFO input={0};
    input.cbStruct=sizeof(input);
    input.pcwszFilePath=path;
    input.hFile=file;
    WINTRUST_DATA check={0};
    check.cbStruct=sizeof(check);
    check.dwUIChoice=WTD_UI_NONE;
    check.dwUnionChoice=WTD_CHOICE_FILE;
    check.pFile=&input;
    check.dwStateAction=WTD_STATEACTION_VERIFY;
    GUID policy=WINTRUST_ACTION_GENERIC_VERIFY_V2;
    LONG status=WinVerifyTrust(NULL,&policy,&check);
    check.dwStateAction=WTD_STATEACTION_CLOSE;
    WinVerifyTrust(NULL,&policy,&check);
    return status==ERROR_SUCCESS;
}

// Reuse only an exact match. Never launch a pre-existing, unverified file.
static HANDLE materialize(int id, const wchar_t *path) {
    HRSRC resource=FindResourceW(NULL,MAKEINTRESOURCEW(id),MAKEINTRESOURCEW(10));
    if (!resource) return INVALID_HANDLE_VALUE;
    DWORD len=SizeofResource(NULL,resource);
    const BYTE *data=(const BYTE*)LockResource(LoadResource(NULL,resource));
    if (!data || !len) return INVALID_HANDLE_VALUE;
    HANDLE out=CreateFileW(path,GENERIC_WRITE,0,NULL,CREATE_NEW,FILE_ATTRIBUTE_NORMAL,NULL);
    if (out!=INVALID_HANDLE_VALUE) {
        DWORD written=0;
        BOOL ok=WriteFile(out,data,len,&written,NULL) && written==len;
        CloseHandle(out);
        if (!ok) { DeleteFileW(path); return INVALID_HANDLE_VALUE; }
    } else if (GetLastError()!=ERROR_FILE_EXISTS) return INVALID_HANDLE_VALUE;
    HANDLE in=CreateFileW(path,GENERIC_READ,FILE_SHARE_READ,NULL,OPEN_EXISTING,
                          FILE_FLAG_OPEN_REPARSE_POINT,NULL);
    if (in==INVALID_HANDLE_VALUE) return in;
    LARGE_INTEGER size;
    if (GetFileSizeEx(in,&size) && size.QuadPart==len) {
        BYTE buf[16384]; DWORD n=0, offset=0;
        while (offset<len && ReadFile(in,buf,sizeof(buf),&n,NULL) && n && n<=len-offset) {
            if (memcmp(buf,data+offset,n)) break;
            offset+=n;
        }
        if (offset==len) { SetFilePointer(in,0,NULL,FILE_BEGIN); return in; }
    }
    CloseHandle(in);
    return INVALID_HANDLE_VALUE;
}

enum Result {READY, CANCELLED, REBOOT, FAILED};
static enum Result decide(DWORD code,BOOL ready) {
    if (code==3010 || code==1641) return REBOOT;
    if (code==1602 || code==ERROR_CANCELLED) return CANCELLED;
    return ready ? READY : FAILED;
}

static void help(const wchar_t *reason) {
    wchar_t text[520];
    StringCchPrintfW(text,LEN(text),L"%s\n\n可稍后重新启动助手再试。是否打开微软官方下载页？",reason);
    if (MessageBoxW(NULL,text,APP,MB_YESNO|MB_ICONWARNING|MB_DEFBUTTON2)==IDYES)
        ShellExecuteW(NULL,L"open",L"https://dotnet.microsoft.com/zh-cn/download/dotnet-framework/net48",
                      NULL,NULL,SW_SHOWNORMAL);
}

// Only the signed Microsoft web installer requests elevation.
static BOOL installRuntime(const wchar_t *folder) {
    wchar_t path[MAX_PATH];
    if (FAILED(StringCchPrintfW(path,LEN(path),L"%s\\ndp48-web.exe",folder))) return FALSE;
    HANDLE file=materialize(3,path);
    if (file==INVALID_HANDLE_VALUE || !verifiedSetup(path,file)) {
        if (file!=INVALID_HANDLE_VALUE) CloseHandle(file);
        help(L"无法验证微软安装程序，已停止安装。");
        return FALSE;
    }
    SHELLEXECUTEINFOW info={0};
    info.cbSize=sizeof(info);
    info.fMask=SEE_MASK_NOCLOSEPROCESS|SEE_MASK_NOASYNC|SEE_MASK_FLAG_NO_UI;
    info.lpFile=path;
    info.lpDirectory=folder;
    info.lpParameters=L"/passive /norestart /showrmui /ChainingPackage ZhangHaoAssistant";
    info.nShow=SW_SHOWNORMAL;
    DWORD code=0;
    if (!ShellExecuteExW(&info)) code=GetLastError();
    else if (info.hProcess) {
        WaitForSingleObject(info.hProcess,INFINITE);
        if (!GetExitCodeProcess(info.hProcess,&code)) code=GetLastError();
        CloseHandle(info.hProcess);
    } else code=ERROR_INVALID_HANDLE;
    CloseHandle(file);
    DeleteFileW(path);
    switch (decide(code,frameworkReady())) {
    case READY: return TRUE;
    case CANCELLED: return FALSE;
    case REBOOT:
        MessageBoxW(NULL,L"安装程序要求重启。请保存工作，重启电脑后再打开助手。",APP,MB_ICONINFORMATION);
        return FALSE;
    default: {
        wchar_t text[180];
        StringCchPrintfW(text,LEN(text),
            L"未能安装 .NET Framework 4.8（返回码 %lu）。请检查网络、系统兼容性和管理员权限。",code);
        help(text);
        return FALSE;
    }}
}

static BOOL startAssistant(const wchar_t *folder) {
    wchar_t target[MAX_PATH],self[32768],args[32768];
    DWORD n=GetModuleFileNameW(NULL,self,LEN(self));
    if (!n || n>=LEN(self) ||
        FAILED(StringCchPrintfW(target,LEN(target),L"%s\\张浩电脑助手.exe",folder)) ||
        FAILED(StringCchPrintfW(args,LEN(args),L"\"%s\" --launcher \"%s\"",target,self))) return FALSE;
    HANDLE match=materialize(2,target);
    if (match==INVALID_HANDLE_VALUE) return FALSE;
    STARTUPINFOW si={0}; PROCESS_INFORMATION pi={0};
    si.cb=sizeof(si);
    BOOL ok=CreateProcessW(target,args,NULL,NULL,FALSE,0,NULL,folder,&si,&pi);
    CloseHandle(match);
    if (ok) { CloseHandle(pi.hThread); CloseHandle(pi.hProcess); }
    return ok;
}

static BOOL prepareRuntime(const wchar_t *folder,BOOL ready,BOOL (*setup)(const wchar_t *)) {
    return ready || setup(folder);
}

#ifndef TEST_BOOTSTRAP
int WINAPI wWinMain(HINSTANCE instance,HINSTANCE previous,LPWSTR cmd,int show) {
    (void)instance;(void)previous;(void)cmd;(void)show;
    HANDLE wake=OpenEventW(EVENT_MODIFY_STATE,FALSE,WAKE);
    if (wake) { SetEvent(wake); CloseHandle(wake); return 0; }
    HANDLE lock=CreateMutexW(NULL,TRUE,L"Local\\ZhangHaoAssistant.RuntimeSetup");
    if (!lock || GetLastError()==ERROR_ALREADY_EXISTS) return 0;
    wchar_t local[MAX_PATH],folder[MAX_PATH];
    if (FAILED(SHGetFolderPathW(NULL,CSIDL_LOCAL_APPDATA,NULL,SHGFP_TYPE_CURRENT,local)) ||
        FAILED(StringCchPrintfW(folder,LEN(folder),L"%s\\ZhangHaoAssistant\\app\\" BUILD_ID,local))) {
        MessageBoxW(NULL,L"无法定位用户应用目录。",APP,MB_ICONERROR);return 1;
    }
    int rc=SHCreateDirectoryExW(NULL,folder,NULL);
    if (rc!=ERROR_SUCCESS && rc!=ERROR_ALREADY_EXISTS) {
        MessageBoxW(NULL,L"无法创建助手运行目录，请检查磁盘空间和写入权限。",APP,MB_ICONERROR);return 1;
    }
    if (!prepareRuntime(folder,frameworkReady(),installRuntime)) return 2;
    if (!startAssistant(folder)) {
        MessageBoxW(NULL,L"无法启动助手。请检查用户目录写入权限或重新下载正式版本。",APP,MB_ICONERROR);return 3;
    }
    ReleaseMutex(lock);
    CloseHandle(lock);
    return 0;
}
#endif
