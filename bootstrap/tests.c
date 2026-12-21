#define TEST_BOOTSTRAP
#include "launcher.c"
#include <stdio.h>
#define CHECK(x) do { if (!(x)) { printf("FAIL %d: %s\n",__LINE__,#x); return 1; } } while(0)
static int calls=0;
static BOOL simulateInstall(const wchar_t *folder) {
    (void)folder;
    ++calls;
    return TRUE;
}
int wmain(void) {
    CHECK(!atLeast48(0) && !atLeast48(461814) && !atLeast48(528039));
    CHECK(atLeast48(528040) && atLeast48(533510));
    CHECK(prepareRuntime(L".",TRUE,simulateInstall) && calls==0);
    CHECK(prepareRuntime(L".",FALSE,simulateInstall) && calls==1);
    CHECK(decide(0,TRUE)==READY && decide(0,FALSE)==FAILED);
    CHECK(decide(3010,TRUE)==REBOOT && decide(1641,FALSE)==REBOOT);
    CHECK(decide(1602,FALSE)==CANCELLED && decide(ERROR_CANCELLED,FALSE)==CANCELLED);
    CHECK(decide(1603,FALSE)==FAILED && decide(5100,FALSE)==FAILED);
    wchar_t folder[MAX_PATH],path[MAX_PATH];
    CHECK(GetCurrentDirectoryW(LEN(folder),folder)<LEN(folder));
    CHECK(SUCCEEDED(StringCchPrintfW(path,LEN(path),L"%s\\ndp48-web.exe",folder)));
    HANDLE installer=materialize(3,path);
    CHECK(installer!=INVALID_HANDLE_VALUE);
    CHECK(verifiedSetup(path,installer));
    CloseHandle(installer);
    CHECK(materialize(2,path)==INVALID_HANDLE_VALUE);
    HANDLE payload=materialize(2,L"Assistant.exe");
    CHECK(payload!=INVALID_HANDLE_VALUE);
    CloseHandle(payload);
    printf("PASS: version check, missing-runtime simulation, return codes, embedded setup trust and payload verification. Runtime ready: %d\n",(int)frameworkReady());
    return 0;
}
