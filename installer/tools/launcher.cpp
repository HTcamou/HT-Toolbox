#include <windows.h>
#include <stdio.h>

int WINAPI wWinMain(HINSTANCE hInstance, HINSTANCE hPrev, PWSTR lpCmdLine, int nCmdShow)
{
    WCHAR exePath[MAX_PATH];
    if (!GetModuleFileNameW(NULL, exePath, MAX_PATH)) {
        MessageBoxW(NULL, L"无法获取安装器路径。", L"文件归档", MB_OK | MB_ICONERROR);
        return 1;
    }

    WCHAR* slash = wcsrchr(exePath, L'\\');
    if (slash == NULL) {
        MessageBoxW(NULL, L"无法解析安装器目录。", L"文件归档", MB_OK | MB_ICONERROR);
        return 1;
    }
    *slash = L'\0';

    WCHAR comspec[MAX_PATH];
    WCHAR windir[MAX_PATH];
    if (!GetWindowsDirectoryW(windir, MAX_PATH)) {
        wcscpy_s(windir, MAX_PATH, L"C:\\Windows");
    }
    swprintf_s(comspec, MAX_PATH, L"%s\\Sysnative\\cmd.exe", windir);
    if (GetFileAttributesW(comspec) == INVALID_FILE_ATTRIBUTES) {
        if (!GetEnvironmentVariableW(L"COMSPEC", comspec, MAX_PATH)) {
            wcscpy_s(comspec, MAX_PATH, L"C:\\Windows\\System32\\cmd.exe");
        }
    }

    WCHAR extra[1024];
    extra[0] = L'\0';
    if (lpCmdLine != NULL && *lpCmdLine != L'\0') {
        swprintf_s(extra, 1024, L" %s", lpCmdLine);
    }

    WCHAR cmdLine[2048];
    swprintf_s(cmdLine, 2048, L"\"%s\" /c call \"%s\\安装.cmd\"%s", comspec, exePath, extra);

    STARTUPINFOW si;
    PROCESS_INFORMATION pi;
    ZeroMemory(&si, sizeof(si));
    si.cb = sizeof(si);
    si.dwFlags = STARTF_USESHOWWINDOW;
    si.wShowWindow = SW_SHOWNORMAL;
    ZeroMemory(&pi, sizeof(pi));

    if (!CreateProcessW(comspec, cmdLine, NULL, NULL, FALSE, CREATE_NEW_CONSOLE, NULL, exePath, &si, &pi)) {
        WCHAR msg[512];
        swprintf_s(msg, 512, L"启动安装脚本失败，错误码 %lu。", GetLastError());
        MessageBoxW(NULL, msg, L"文件归档", MB_OK | MB_ICONERROR);
        return 1;
    }

    WaitForSingleObject(pi.hProcess, INFINITE);
    DWORD code = 1;
    GetExitCodeProcess(pi.hProcess, &code);
    CloseHandle(pi.hProcess);
    CloseHandle(pi.hThread);
    return (int)code;
}
