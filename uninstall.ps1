param(
    [switch]$保留配置
)

$ErrorActionPreference = "Stop"
$标识 = "{B43914BF-D9D8-49AE-BC57-C39EBC709C62}"
$产品目录 = "C:\Program Files\HTSW工具箱"
$安装目录 = Join-Path $产品目录 "SolidWorks插件"
$卸载键 = "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\HTSW工具箱SolidWorks插件"
$开始菜单根 = [Environment]::GetFolderPath("Programs")
if ([string]::IsNullOrWhiteSpace($开始菜单根)) { $开始菜单根 = Join-Path $env:ProgramData "Microsoft\Windows\Start Menu\Programs" }
$开始菜单目录 = Join-Path $开始菜单根 "HTSW工具箱"
$开始菜单快捷方式 = Join-Path $开始菜单目录 "卸载 HTSW工具箱 SolidWorks 插件.lnk"

$旧产品目录 = @("C:\Program Files\HT工具箱", "C:\Program Files\车制件成本计算")
$旧卸载键 = @(
    "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\HT工具箱SolidWorks插件",
    "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\车制件成本计算SolidWorks插件"
)
$旧开始菜单目录 = @((Join-Path $开始菜单根 "HT工具箱"), (Join-Path $开始菜单根 "车制件成本计算"))

$身份 = [Security.Principal.WindowsIdentity]::GetCurrent()
$主体 = New-Object Security.Principal.WindowsPrincipal($身份)
if (-not $主体.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw "卸载 SolidWorks 插件需要管理员权限。请右键 PowerShell「以管理员身份运行」后再执行。"
}

$sw进程 = Get-Process sldworks -ErrorAction SilentlyContinue | Where-Object { -not $_.HasExited }
if ($sw进程) {
    throw "SolidWorks 正在运行（PID $($sw进程.Id -join ',')）。请先关闭 SolidWorks，再卸载插件。"
}

$目标Dll = Join-Path $安装目录 "DpCostSw.dll"
if (Test-Path -LiteralPath $目标Dll) {
    $regasm = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\regasm.exe"
    if (Test-Path -LiteralPath $regasm) {
        try { & $regasm /unregister /nologo $目标Dll | Out-Null } catch { }
    }
}

foreach ($键 in @(
    "HKLM:\SOFTWARE\SolidWorks\Addins\$标识",
    "HKLM:\SOFTWARE\Classes\CLSID\$标识",
    "HKLM:\SOFTWARE\Classes\DpCostSw.Addin",
    "HKCU:\Software\SolidWorks\AddInsStartup\$标识"
)) {
    if (Test-Path -LiteralPath $键) {
        Remove-Item -LiteralPath $键 -Recurse -Force
        Write-Host "已删除注册表：$键"
    }
}

if (Test-Path -LiteralPath $卸载键) {
    Remove-Item -LiteralPath $卸载键 -Recurse -Force
    Write-Host "已删除控制面板卸载项"
}
if (Test-Path -LiteralPath $开始菜单快捷方式) {
    Remove-Item -LiteralPath $开始菜单快捷方式 -Force
    Write-Host "已删除开始菜单卸载入口"
}
if (Test-Path -LiteralPath $开始菜单目录) {
    $剩余 = @(Get-ChildItem -LiteralPath $开始菜单目录 -Force -ErrorAction SilentlyContinue)
    if ($剩余.Count -eq 0) { Remove-Item -LiteralPath $开始菜单目录 -Force }
}

if (Test-Path -LiteralPath $安装目录) {
    Remove-Item -LiteralPath $安装目录 -Recurse -Force
    Write-Host "已删除插件目录：$安装目录"
}
foreach ($名 in @("卸载.cmd", "卸载.ps1", "HTSW工具箱.ico")) {
    $路径 = Join-Path $产品目录 $名
    if (Test-Path -LiteralPath $路径) { Remove-Item -LiteralPath $路径 -Force }
}
if (Test-Path -LiteralPath $产品目录) {
    $剩余 = @(Get-ChildItem -LiteralPath $产品目录 -Force -ErrorAction SilentlyContinue)
    if ($剩余.Count -eq 0) { Remove-Item -LiteralPath $产品目录 -Force }
}

# 顺手清理旧版安装残留（不动旧配置目录，留在原地供回退/迁移）。
foreach ($旧键 in $旧卸载键) { try { if (Test-Path -LiteralPath $旧键) { Remove-Item -LiteralPath $旧键 -Recurse -Force } } catch { } }
foreach ($旧目录 in $旧开始菜单目录) { try { if (Test-Path -LiteralPath $旧目录) { Remove-Item -LiteralPath $旧目录 -Recurse -Force } } catch { } }
foreach ($旧目录 in $旧产品目录) { try { if (Test-Path -LiteralPath $旧目录) { Remove-Item -LiteralPath $旧目录 -Recurse -Force } } catch { } }

if (-not $保留配置) {
    $配置目录 = Join-Path $env:LOCALAPPDATA "HTSW工具箱"
    if (Test-Path -LiteralPath $配置目录) {
        Write-Host "配置和日志保留在：$配置目录" -ForegroundColor DarkGray
    }
    $旧配置目录 = Join-Path $env:LOCALAPPDATA "HT工具箱"
    if (Test-Path -LiteralPath $旧配置目录) {
        Write-Host "旧版配置保留在：$旧配置目录" -ForegroundColor DarkGray
    }
    $最早配置目录 = Join-Path $env:LOCALAPPDATA "车制件成本计算"
    if (Test-Path -LiteralPath $最早配置目录) {
        Write-Host "更早版本配置保留在：$最早配置目录" -ForegroundColor DarkGray
    }
}

Write-Host "卸载完成。" -ForegroundColor Green