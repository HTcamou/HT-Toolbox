param(
    [switch]$Uninstall,
    [switch]$Yes
)

$ErrorActionPreference = "Stop"
$标识 = "{B43914BF-D9D8-49AE-BC57-C39EBC709C62}"
$产品名 = "HTSW工具箱"
$产品目录 = "C:\Program Files\HTSW工具箱"
$安装目录 = Join-Path $产品目录 "SolidWorks插件"
$载荷目录 = Join-Path $PSScriptRoot "payload"
$卸载脚本 = Join-Path $产品目录 "卸载.ps1"
$卸载命令 = Join-Path $产品目录 "卸载.cmd"
$图标 = Join-Path $产品目录 "HTSW工具箱.ico"
$卸载键 = "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\HTSW工具箱SolidWorks插件"
$开始菜单根 = [Environment]::GetFolderPath("Programs")
if ([string]::IsNullOrWhiteSpace($开始菜单根)) { $开始菜单根 = Join-Path $env:ProgramData "Microsoft\Windows\Start Menu\Programs" }
$开始菜单目录 = Join-Path $开始菜单根 "HTSW工具箱"
$开始菜单快捷方式 = Join-Path $开始菜单目录 "卸载 HTSW工具箱 SolidWorks 插件.lnk"

# 旧版（HT工具箱 / 车制件成本计算）残留路径：升级安装后清理安装目录/卸载项，配置目录保留供自动迁移。
$旧产品目录 = @("C:\Program Files\HT工具箱", "C:\Program Files\车制件成本计算")
$旧卸载键 = @(
    "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\HT工具箱SolidWorks插件",
    "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\车制件成本计算SolidWorks插件"
)
$旧开始菜单目录 = @((Join-Path $开始菜单根 "HT工具箱"), (Join-Path $开始菜单根 "车制件成本计算"))
$旧开始菜单快捷方式 = @(
    (Join-Path $开始菜单根 "HT工具箱\卸载 HT工具箱 SolidWorks 插件.lnk"),
    (Join-Path $开始菜单根 "车制件成本计算\卸载 车制件成本计算 SolidWorks 插件.lnk")
)

function 断言管理员 {
    $身份 = [Security.Principal.WindowsIdentity]::GetCurrent()
    $主体 = New-Object Security.Principal.WindowsPrincipal($身份)
    if (-not $主体.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        throw "安装 SolidWorks 插件需要管理员权限。请右键 setup.exe，选择 [以管理员身份运行]。"
    }
}

function 断言SolidWorks已关闭 {
    $进程 = Get-Process sldworks -ErrorAction SilentlyContinue | Where-Object { -not $_.HasExited }
    if ($进程) {
        throw "SolidWorks 正在运行（PID $($进程.Id -join ',')）。请先保存并关闭 SolidWorks，再安装、更新或卸载插件。"
    }
}

function 取RegAsm {
    $路径 = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\regasm.exe"
    if (-not (Test-Path -LiteralPath $路径)) { throw "找不到 regasm.exe：$路径" }
    return $路径
}

function 清理旧版残留 {
    foreach ($旧键 in $旧卸载键) {
        try {
            if (Test-Path -LiteralPath $旧键) {
                Remove-Item -LiteralPath $旧键 -Recurse -Force
                Write-Host "已移除旧版控制面板卸载项：$旧键"
            }
        } catch { Write-Host "旧版卸载项未清理：$($_.Exception.Message)" -ForegroundColor Yellow }
    }
    for ($i = 0; $i -lt $旧开始菜单目录.Count; $i++) {
        try {
            $旧目录 = $旧开始菜单目录[$i]
            $旧快捷 = $旧开始菜单快捷方式[$i]
            if (Test-Path -LiteralPath $旧快捷) { Remove-Item -LiteralPath $旧快捷 -Force }
            if (Test-Path -LiteralPath $旧目录) {
                $旧剩余 = @(Get-ChildItem -LiteralPath $旧目录 -Force -ErrorAction SilentlyContinue)
                if ($旧剩余.Count -eq 0) { Remove-Item -LiteralPath $旧目录 -Force }
            }
        } catch { Write-Host "旧版开始菜单入口未清理：$($_.Exception.Message)" -ForegroundColor Yellow }
    }
    foreach ($旧目录 in $旧产品目录) {
        try {
            if (Test-Path -LiteralPath $旧目录) {
                Remove-Item -LiteralPath $旧目录 -Recurse -Force
                Write-Host "已清理旧版安装目录：$旧目录"
            }
        } catch { Write-Host "旧版安装目录未清理（可手动删除）：$旧目录" -ForegroundColor Yellow }
    }
}

断言管理员

# 交互式安装/卸载先要一句确认；脚本化调用走 -Yes 不弹
if (-not $Yes) {
    Write-Host ""
    if ($Uninstall) {
        Write-Host "即将卸载「HTSW工具箱」SolidWorks 插件，功能区里的成本测算与零件自动排序入口会消失。" -ForegroundColor Cyan
        $答 = Read-Host "输入 Y 确认卸载，直接回车取消"
    }
    else {
        Write-Host "即将安装「HTSW工具箱」SolidWorks 插件。" -ForegroundColor Cyan
        $答 = Read-Host "输入 Y 继续安装，直接回车取消"
    }
    if ($答.Trim().ToUpperInvariant() -ne "Y") {
        Write-Host "已取消。" -ForegroundColor Yellow
        exit 2
    }
}

if ($Uninstall) {
    断言SolidWorks已关闭
    $目标Dll = Join-Path $安装目录 "DpCostSw.dll"
    if (Test-Path -LiteralPath $目标Dll) {
        try {
            & (取RegAsm) /unregister /nologo $目标Dll | Out-Null
        }
        catch {
            Write-Host "跳过 COM 反注册：$($_.Exception.Message)" -ForegroundColor Yellow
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
    清理旧版残留
    $配置目录 = Join-Path $env:LOCALAPPDATA "HTSW工具箱"
    if (Test-Path -LiteralPath $配置目录) {
        Write-Host "配置和日志保留在：$配置目录" -ForegroundColor DarkGray
    }
    Write-Host "卸载完成。" -ForegroundColor Green
    exit 0
}

断言SolidWorks已关闭
if (-not (Test-Path -LiteralPath (Join-Path $载荷目录 "DpCostSw.dll"))) {
    throw "安装包缺少 payload\DpCostSw.dll。"
}
New-Item -ItemType Directory -Path $安装目录 -Force | Out-Null
Get-ChildItem -LiteralPath $载荷目录 -Filter "*.dll" | ForEach-Object {
    Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $安装目录 $_.Name) -Force
}
$Reo许可 = Join-Path $载荷目录 "ReoGrid-LICENSE.txt"
if (Test-Path -LiteralPath $Reo许可) { Copy-Item -LiteralPath $Reo许可 -Destination (Join-Path $安装目录 "ReoGrid-LICENSE.txt") -Force }
$任务窗格图标 = Join-Path $PSScriptRoot "HTSW工具箱.ico"
if (Test-Path -LiteralPath $任务窗格图标) {
    Copy-Item -LiteralPath $任务窗格图标 -Destination (Join-Path $安装目录 "HTSW工具箱.ico") -Force
}
$任务窗格图标目录 = Join-Path $PSScriptRoot "任务窗格图标"
if (Test-Path -LiteralPath $任务窗格图标目录) {
    Get-ChildItem -LiteralPath $任务窗格图标目录 -Filter "*.bmp" | ForEach-Object {
        Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $安装目录 $_.Name) -Force
    }
}

$卸载源 = Join-Path $PSScriptRoot "卸载.cmd"
if (-not (Test-Path -LiteralPath $卸载源)) { throw "安装包缺少 卸载.cmd。" }
$图标源 = Join-Path $PSScriptRoot "HTSW工具箱.ico"
if (-not (Test-Path -LiteralPath $图标源)) { throw "安装包缺少 HTSW工具箱.ico。" }
New-Item -ItemType Directory -Path $产品目录 -Force | Out-Null
Copy-Item -LiteralPath $卸载源 -Destination $卸载命令 -Force
Copy-Item -LiteralPath $图标源 -Destination $图标 -Force
Copy-Item -LiteralPath $PSCommandPath -Destination $卸载脚本 -Force

$目标Dll = Join-Path $安装目录 "DpCostSw.dll"
& (取RegAsm) /codebase /nologo $目标Dll
if ($LASTEXITCODE -ne 0) { throw "regasm 注册 COM 失败，退出码 $LASTEXITCODE" }

$插件键 = "HKLM:\SOFTWARE\SolidWorks\Addins\$标识"
New-Item -Path $插件键 -Force | Out-Null
Set-Item -Path $插件键 -Value 1
New-ItemProperty -Path $插件键 -Name "Title" -Value "HTSW工具箱" -PropertyType String -Force | Out-Null
New-ItemProperty -Path $插件键 -Name "Description" -Value "HTSW工具箱：车制零件成本测算、电镀成本、行情走势、装配体零件自动排序与配置改名" -PropertyType String -Force | Out-Null

$启动键 = "HKCU:\Software\SolidWorks\AddInsStartup\$标识"
New-Item -Path $启动键 -Force | Out-Null
New-ItemProperty -Path $启动键 -Name "(default)" -Value 1 -PropertyType DWord -Force | Out-Null

$版本 = (Get-Item -LiteralPath $目标Dll).VersionInfo.FileVersion
if ([string]::IsNullOrWhiteSpace($版本)) { $版本 = "0.0.0.0" }
$版本段 = @($版本 -split "\.")
if ($版本段.Count -ge 4 -and $版本段[3] -eq "0") { $版本 = ($版本段[0..2] -join ".") }
$图标值 = if (Test-Path -LiteralPath $图标) { $图标 } else { "$目标Dll,0" }
$卸载键值 = ('"{0}" /c ""{1}""' -f (Join-Path $env:WINDIR "System32\cmd.exe"), $卸载命令)
$大小 = [int](((Get-ChildItem -LiteralPath $产品目录 -Recurse -File | Measure-Object -Property Length -Sum).Sum) / 1KB)
New-Item -Path $卸载键 -Force | Out-Null
New-ItemProperty -Path $卸载键 -Name "DisplayName" -Value "HTSW工具箱 SolidWorks 插件" -PropertyType String -Force | Out-Null
New-ItemProperty -Path $卸载键 -Name "DisplayVersion" -Value $版本 -PropertyType String -Force | Out-Null
New-ItemProperty -Path $卸载键 -Name "Publisher" -Value "石家庄东普电子有限公司" -PropertyType String -Force | Out-Null
New-ItemProperty -Path $卸载键 -Name "InstallLocation" -Value $安装目录 -PropertyType String -Force | Out-Null
New-ItemProperty -Path $卸载键 -Name "DisplayIcon" -Value $图标值 -PropertyType String -Force | Out-Null
New-ItemProperty -Path $卸载键 -Name "UninstallString" -Value $卸载键值 -PropertyType String -Force | Out-Null
New-ItemProperty -Path $卸载键 -Name "InstallDate" -Value (Get-Date -Format "yyyyMMdd") -PropertyType String -Force | Out-Null
New-ItemProperty -Path $卸载键 -Name "EstimatedSize" -Value $大小 -PropertyType DWord -Force | Out-Null
New-ItemProperty -Path $卸载键 -Name "NoModify" -Value 1 -PropertyType DWord -Force | Out-Null
New-ItemProperty -Path $卸载键 -Name "NoRepair" -Value 1 -PropertyType DWord -Force | Out-Null

try {
    New-Item -ItemType Directory -Path $开始菜单目录 -Force | Out-Null
    $wsh = New-Object -ComObject WScript.Shell
    $快捷方式 = $wsh.CreateShortcut($开始菜单快捷方式)
    $快捷方式.TargetPath = $卸载命令
    $快捷方式.WorkingDirectory = $产品目录
    $快捷方式.IconLocation = $图标值
    $快捷方式.Description = "卸载 HTSW工具箱 SolidWorks 插件"
    $快捷方式.Save()
    [void][Runtime.InteropServices.Marshal]::ReleaseComObject($wsh)
}
catch {
    Write-Host "创建开始菜单卸载入口失败：$($_.Exception.Message)" -ForegroundColor Yellow
}

清理旧版残留

Write-Host ""
Write-Host "安装完成。" -ForegroundColor Green
Write-Host "  插件 DLL : $目标Dll"
Write-Host "  CLSID    : $标识"
Write-Host "  卸载入口 : 开始菜单「HTSW工具箱」或 Windows 设置 > 应用" -ForegroundColor DarkGray
Write-Host "  配置目录 : $env:LOCALAPPDATA\HTSW工具箱（首次启动自动迁移旧版参数）" -ForegroundColor DarkGray
Write-Host ""
Write-Host "启动 SolidWorks 后，在顶部「HTSW工具箱」选项卡或「工具 > HTSW工具箱」菜单使用；右侧任务窗格「HTSW工具箱」为分组入口（成本核算 / 配置辅助 / 装配辅助 / 其他）。" -ForegroundColor Cyan
exit 0