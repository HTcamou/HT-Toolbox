param(
    [switch]$SkipBuild,
    [string]$SwRoot = "C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS"
)

$ErrorActionPreference = "Stop"
$插件根 = Split-Path -Parent $MyInvocation.MyCommand.Path
$标识 = "{B43914BF-D9D8-49AE-BC57-C39EBC709C62}"
$产品名 = "HTSW工具箱"
$产品目录 = "C:\Program Files\HTSW工具箱"
$安装目录 = Join-Path $产品目录 "SolidWorks插件"
$源Dll = Join-Path $插件根 "dist\DpCostSw.dll"
$旧产品目录 = @("C:\Program Files\HT工具箱", "C:\Program Files\车制件成本计算")
$旧卸载键 = @(
    "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\HT工具箱SolidWorks插件",
    "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\车制件成本计算SolidWorks插件"
)

$身份 = [Security.Principal.WindowsIdentity]::GetCurrent()
$主体 = New-Object Security.Principal.WindowsPrincipal($身份)
if (-not $主体.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw "安装 SolidWorks 插件需要管理员权限。请右键 PowerShell「以管理员身份运行」后再执行。"
}

$sw进程 = Get-Process sldworks -ErrorAction SilentlyContinue | Where-Object { -not $_.HasExited }
if ($sw进程) {
    throw "SolidWorks 正在运行（PID $($sw进程.Id -join ',')）。请先保存并关闭 SolidWorks，再安装/更新插件。"
}

if (-not $SkipBuild) {
    & (Join-Path $插件根 "build.ps1") -SwRoot $SwRoot
    if ($LASTEXITCODE -ne 0) { throw "编译失败。" }
}
if (-not (Test-Path -LiteralPath $源Dll)) { throw "找不到插件 DLL：$源Dll" }

New-Item -ItemType Directory -Path $安装目录 -Force | Out-Null
$目标Dll = Join-Path $安装目录 "DpCostSw.dll"
Copy-Item -LiteralPath $源Dll -Destination $目标Dll -Force
$Reo源 = Join-Path $插件根 "lib\unvell.ReoGrid.dll"
if (-not (Test-Path -LiteralPath $Reo源)) { throw "找不到 ReoGrid 依赖：$Reo源" }
Copy-Item -LiteralPath $Reo源 -Destination (Join-Path $安装目录 "unvell.ReoGrid.dll") -Force
$Reo许可 = Join-Path $插件根 "lib\ReoGrid-LICENSE.txt"
if (Test-Path -LiteralPath $Reo许可) { Copy-Item -LiteralPath $Reo许可 -Destination (Join-Path $安装目录 "ReoGrid-LICENSE.txt") -Force }

# 把 SolidWorks 互操作程序集放到插件同目录，mscoree 才能按 CodeBase 找到依赖。
$引用目录 = Join-Path $SwRoot "api\redist"
foreach ($名 in @("SolidWorks.Interop.sldworks.dll", "SolidWorks.Interop.swconst.dll", "SolidWorks.Interop.swpublished.dll")) {
    $源 = Join-Path $引用目录 $名
    if (-not (Test-Path -LiteralPath $源)) { throw "找不到 SolidWorks 互操作程序集：$源" }
    Copy-Item -LiteralPath $源 -Destination (Join-Path $安装目录 $名) -Force
}

# 任务窗格图标：CreateTaskpaneView2/3 只认磁盘上的 ico / bmp。
$图标源 = Join-Path $插件根 "installer\HTSW工具箱.ico"
if (Test-Path -LiteralPath $图标源) { Copy-Item -LiteralPath $图标源 -Destination (Join-Path $安装目录 "HTSW工具箱.ico") -Force }
$任务窗格图标目录 = Join-Path $插件根 "installer\任务窗格图标"
if (Test-Path -LiteralPath $任务窗格图标目录) {
    Get-ChildItem -LiteralPath $任务窗格图标目录 -Filter "*.bmp" | ForEach-Object {
        Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $安装目录 $_.Name) -Force
    }
}

$程序集 = [Reflection.AssemblyName]::GetAssemblyName($目标Dll).FullName

# 1) COM 类注册。用 regasm 写 CodeBase（它对中文/空格路径处理正确），
#    手工拼 file:/// 的百分号编码会让 mscoree 找不到 DLL。
$regasm = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\regasm.exe"
if (-not (Test-Path -LiteralPath $regasm)) { throw "找不到 regasm.exe：$regasm" }
& $regasm /codebase /nologo $目标Dll
if ($LASTEXITCODE -ne 0) { throw "regasm 注册 COM 失败，退出码 $LASTEXITCODE" }

$类键 = "HKLM:\SOFTWARE\Classes\CLSID\$标识"
$进程内 = Join-Path $类键 "InprocServer32"
if (-not (Test-Path -LiteralPath $进程内)) { throw "regasm 没有生成 CLSID 注册：$进程内" }
$代码基 = (Get-ItemProperty -Path $进程内 -Name "CodeBase").CodeBase

# 2) SolidWorks 插件清单
$插件键 = "HKLM:\SOFTWARE\SolidWorks\Addins\$标识"
New-Item -Path $插件键 -Force | Out-Null
Set-Item -Path $插件键 -Value 1
New-ItemProperty -Path $插件键 -Name "Title" -Value $产品名 -PropertyType String -Force | Out-Null
New-ItemProperty -Path $插件键 -Name "Description" -Value "HTSW工具箱：车制零件成本测算、电镀成本、行情走势、装配体零件自动排序与配置改名" -PropertyType String -Force | Out-Null

# 3) 当前用户启动时加载
$启动键 = "HKCU:\Software\SolidWorks\AddInsStartup\$标识"
New-Item -Path $启动键 -Force | Out-Null
New-ItemProperty -Path $启动键 -Name "(default)" -Value 1 -PropertyType DWord -Force | Out-Null

# 4) 清理旧版安装目录与卸载项（同 CLSID 已覆盖注册，不保留重复入口）。
foreach ($旧键 in $旧卸载键) { try { if (Test-Path -LiteralPath $旧键) { Remove-Item -LiteralPath $旧键 -Recurse -Force } } catch { } }
foreach ($旧目录 in $旧产品目录) {
    try {
        if (Test-Path -LiteralPath $旧目录) {
            Remove-Item -LiteralPath $旧目录 -Recurse -Force
            Write-Host "已清理旧版安装目录：$旧目录" -ForegroundColor DarkGray
        }
    } catch { Write-Host "旧版安装目录未清理（可手动删除）：$旧目录" -ForegroundColor Yellow }
}

Write-Host ""
Write-Host "安装完成。" -ForegroundColor Green
Write-Host "  插件 DLL : $目标Dll"
Write-Host "  CLSID    : $标识"
Write-Host "  程序集   : $程序集"
Write-Host "  CodeBase : $代码基"
Write-Host ""
Write-Host "启动 SolidWorks 后，在顶部「HTSW工具箱」选项卡或「工具 > HTSW工具箱」菜单使用；右侧任务窗格「HTSW工具箱」为分组入口（成本核算 / 配置辅助 / 装配辅助 / 其他）。" -ForegroundColor Cyan
Write-Host "配置目录：$env:LOCALAPPDATA\HTSW工具箱（首次启动自动迁移旧版参数）" -ForegroundColor DarkGray