param(
    [switch]$SkipBuild,
    [string]$SwRoot = "C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS"
)

$ErrorActionPreference = "Stop"
$插件根 = Split-Path -Parent $PSScriptRoot
$dist = Join-Path $插件根 "dist"
$stage = Join-Path $PSScriptRoot "_stage"
$输出 = Join-Path $dist "HTSW工具箱_setup.exe"
$七压 = "C:\Program Files\7-Zip\7z.exe"
$七壳 = Join-Path $PSScriptRoot "tools\7zSD.sfx"
$启动壳 = Join-Path $PSScriptRoot "tools\launcher.exe"
$品牌图标 = Join-Path $PSScriptRoot "tools\HTSW品牌标.ico"
$图标修补脚本 = Join-Path $PSScriptRoot "tools\patch-sfx-icon.ps1"

if (-not $SkipBuild) {
    & (Join-Path $插件根 "build.ps1") -SwRoot $SwRoot
    if ($LASTEXITCODE -ne 0) { throw "插件编译失败。" }
}
if (-not (Test-Path -LiteralPath (Join-Path $dist "DpCostSw.dll"))) {
    throw "找不到 dist\DpCostSw.dll。"
}
if (-not (Test-Path -LiteralPath $七压)) { throw "找不到 7-Zip：$七压" }
if (-not (Test-Path -LiteralPath $七壳)) { throw "找不到 7zSD.sfx：$七壳" }
if (-not (Test-Path -LiteralPath $启动壳)) { throw "找不到 launcher.exe：$启动壳" }
if (-not (Test-Path -LiteralPath $品牌图标)) { throw "找不到安装包品牌图标：$品牌图标" }
if (-not (Test-Path -LiteralPath $图标修补脚本)) { throw "找不到 SFX 图标替换脚本：$图标修补脚本" }

# Windows PowerShell 5.1 读无 BOM 的 UTF-8 .ps1 会按 ANSI 解析，中文变量名会直接语法错误；
# cmd 用 LF 则 launcher 调 call 时会出现 9009。打包前强制检查，避免“退出码 0 但没装进去”。
$安装脚本 = Join-Path $PSScriptRoot "安装.ps1"
$脚本字节 = [System.IO.File]::ReadAllBytes($安装脚本)
if ($脚本字节.Length -lt 3 -or $脚本字节[0] -ne 0xEF -or $脚本字节[1] -ne 0xBB -or $脚本字节[2] -ne 0xBF) {
    throw "安装.ps1 必须是 UTF-8 with BOM，否则 Windows PowerShell 5.1 会把中文解析乱码。"
}
$安装命令 = Join-Path $PSScriptRoot "安装.cmd"
$命令文本 = [System.Text.Encoding]::ASCII.GetString([System.IO.File]::ReadAllBytes($安装命令))
if ($命令文本 -match "(?<!\r)\n") { throw "安装.cmd 必须是 CRLF，否则 launcher 调用会出现 9009。" }
$卸载命令 = Join-Path $PSScriptRoot "卸载.cmd"
if (-not (Test-Path -LiteralPath $卸载命令)) { throw "找不到卸载.cmd。" }
$卸载命令文本 = [System.Text.Encoding]::ASCII.GetString([System.IO.File]::ReadAllBytes($卸载命令))
if ($卸载命令文本 -match "(?<!\r)\n") { throw "卸载.cmd 必须是 CRLF，否则 launcher 调用会出现 9009。" }
$图标 = Join-Path $PSScriptRoot "HTSW工具箱.ico"
if (-not (Test-Path -LiteralPath $图标)) { throw "找不到 HTSW工具箱.ico。" }
$任务窗格图标目录 = Join-Path $PSScriptRoot "任务窗格图标"
if (-not (Test-Path -LiteralPath $任务窗格图标目录)) { throw "找不到 任务窗格图标 目录。" }

if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
New-Item -ItemType Directory -Path (Join-Path $stage "payload") -Force | Out-Null

Copy-Item -LiteralPath (Join-Path $PSScriptRoot "安装.cmd") -Destination $stage -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot "卸载.cmd") -Destination $stage -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot "HTSW工具箱.ico") -Destination $stage -Force
Copy-Item -LiteralPath $任务窗格图标目录 -Destination (Join-Path $stage "任务窗格图标") -Recurse -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot "安装.ps1") -Destination $stage -Force
# 包内 卸载.cmd 调 %~dp0卸载.ps1，安装包必须一起带
Copy-Item -LiteralPath (Join-Path $PSScriptRoot "安装.ps1") -Destination (Join-Path $stage "卸载.ps1") -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot "说明.txt") -Destination $stage -Force
Copy-Item -LiteralPath $启动壳 -Destination (Join-Path $stage "launcher.exe") -Force

Copy-Item -LiteralPath (Join-Path $dist "DpCostSw.dll") -Destination (Join-Path $stage "payload") -Force
$Reo依赖 = Join-Path $dist "unvell.ReoGrid.dll"
if (-not (Test-Path -LiteralPath $Reo依赖)) { throw "找不到 ReoGrid 依赖：$Reo依赖" }
Copy-Item -LiteralPath $Reo依赖 -Destination (Join-Path $stage "payload") -Force
$Reo许可 = Join-Path $插件根 "lib\ReoGrid-LICENSE.txt"
if (Test-Path -LiteralPath $Reo许可) { Copy-Item -LiteralPath $Reo许可 -Destination (Join-Path $stage "payload") -Force }
foreach ($名 in @("SolidWorks.Interop.sldworks.dll", "SolidWorks.Interop.swconst.dll", "SolidWorks.Interop.swpublished.dll")) {
    $源 = Join-Path $SwRoot "api\redist\$名"
    if (-not (Test-Path -LiteralPath $源)) { throw "找不到互操作程序集：$源" }
    Copy-Item -LiteralPath $源 -Destination (Join-Path $stage "payload") -Force
}

$归档 = Join-Path $stage "payload.7z"
Push-Location $stage
try {
    & $七压 a -t7z -mx=9 $归档 "." | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "7-Zip 打包失败，返回码 $LASTEXITCODE" }
}
finally { Pop-Location }

$配置 = Join-Path $stage "sfx.txt"
$配置文本 = @"
;!@Install@!UTF-8!
Title="HTSW工具箱 SolidWorks 插件安装"
RunProgram="launcher.exe"
Directory=""
Progress="no"
;!@InstallEnd@!
"@
[System.IO.File]::WriteAllText($配置, $配置文本, (New-Object System.Text.UTF8Encoding($false)))

# 把 7zSD.sfx 的图标资源替换为图标5品牌标（brand/app-icon.ico），使 setup.exe 在资源管理器显示 HTSW 品牌标。
$品牌壳 = Join-Path $env:TEMP ("HTSW_7zSD_brand_" + [Guid]::NewGuid().ToString("N") + ".sfx")
try {
    & $图标修补脚本 -SourceSfx $七壳 -IconFile $品牌图标 -OutputSfx $品牌壳 | Out-Null
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $品牌壳)) { throw "替换安装包图标失败。" }
    $壳字节 = [System.IO.File]::ReadAllBytes($品牌壳)
}
finally {
    if (Test-Path -LiteralPath $品牌壳) { Remove-Item -LiteralPath $品牌壳 -Force }
}
$配置字节 = [System.IO.File]::ReadAllBytes($配置)
$归档字节 = [System.IO.File]::ReadAllBytes($归档)
$总字节 = New-Object byte[] ($壳字节.Length + $配置字节.Length + $归档字节.Length)
[Array]::Copy($壳字节, 0, $总字节, 0, $壳字节.Length)
[Array]::Copy($配置字节, 0, $总字节, $壳字节.Length, $配置字节.Length)
[Array]::Copy($归档字节, 0, $总字节, ($壳字节.Length + $配置字节.Length), $归档字节.Length)
[System.IO.File]::WriteAllBytes($输出, $总字节)

$item = Get-Item -LiteralPath $输出
$hash = (Get-FileHash -LiteralPath $输出 -Algorithm SHA256).Hash
Write-Output ("SETUP {0} bytes {1}" -f $item.Length, $hash)