param(
    [string]$SwRoot = "C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS",
    [string]$OutDir = "",
    [switch]$Test,
    [switch]$Debug
)

$ErrorActionPreference = "Stop"
$插件根 = Split-Path -Parent $MyInvocation.MyCommand.Path
if ([string]::IsNullOrWhiteSpace($OutDir)) { $OutDir = Join-Path $插件根 "dist" }
if (-not (Test-Path -LiteralPath $OutDir)) { New-Item -ItemType Directory -Path $OutDir | Out-Null }

$csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path -LiteralPath $csc)) { throw "找不到 .NET Framework 4.x csc.exe：$csc" }

$引用目录 = Join-Path $SwRoot "api\redist"
$必需 = @(
    "SolidWorks.Interop.sldworks.dll",
    "SolidWorks.Interop.swconst.dll",
    "SolidWorks.Interop.swpublished.dll"
)
foreach ($名 in $必需) {
    $路径 = Join-Path $引用目录 $名
    if (-not (Test-Path -LiteralPath $路径)) { throw "找不到 SolidWorks 互操作程序集：$路径" }
}

$框架引用 = @(
    "System.dll",
    "System.Core.dll",
    "System.Drawing.dll",
    "System.Windows.Forms.dll",
    "System.Security.dll",
    "System.Data.dll",
    "System.Xml.dll"
)
$wpf目录 = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\WPF"
$wpf引用 = @(
    (Join-Path $wpf目录 "WindowsBase.dll"),
    (Join-Path $wpf目录 "PresentationCore.dll"),
    (Join-Path $wpf目录 "PresentationFramework.dll"),
    (Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\System.Xaml.dll")
)
foreach ($路径 in $wpf引用) {
    if (-not (Test-Path -LiteralPath $路径)) { throw "找不到 WPF 程序集：$路径" }
}
$sw引用 = $必需 | ForEach-Object { Join-Path $引用目录 $_ }
$reogridDll = Join-Path $插件根 "lib\unvell.ReoGrid.dll"
if (-not (Test-Path -LiteralPath $reogridDll)) { throw "找不到 ReoGrid 程序集：$reogridDll" }
$引用 = @()
foreach ($名 in $框架引用) { $引用 += "/reference:$名" }
foreach ($路径 in $wpf引用) { $引用 += "/reference:$路径" }
foreach ($路径 in $sw引用) { $引用 += "/reference:$路径" }
$引用 += "/reference:$reogridDll"

$主界面资源 = Join-Path $插件根 "src\core\WpfCostWindow.xaml"
if (-not (Test-Path -LiteralPath $主界面资源)) { throw "找不到 WPF 主界面资源：$主界面资源" }
$设置界面资源 = Join-Path $插件根 "src\core\WpfCostSettingsWindow.xaml"
if (-not (Test-Path -LiteralPath $设置界面资源)) { throw "找不到 WPF 参数界面资源：$设置界面资源" }
$走势界面资源 = Join-Path $插件根 "src\core\WpfCostTrendWindow.xaml"
if (-not (Test-Path -LiteralPath $走势界面资源)) { throw "找不到 WPF 走势界面资源：$走势界面资源" }
$注塑界面资源 = Join-Path $插件根 "src\core\WpfInjectionWindow.xaml"
if (-not (Test-Path -LiteralPath $注塑界面资源)) { throw "找不到 WPF 注塑界面资源：$注塑界面资源" }
$注塑参数界面资源 = Join-Path $插件根 "src\core\WpfInjectionSettingsWindow.xaml"
if (-not (Test-Path -LiteralPath $注塑参数界面资源)) { throw "找不到 WPF 注塑参数界面资源：$注塑参数界面资源" }
$配置改名界面资源 = Join-Path $插件根 "src\core\WpfConfigRenameWindow.xaml"
if (-not (Test-Path -LiteralPath $配置改名界面资源)) { throw "找不到 WPF 配置改名界面资源：$配置改名界面资源" }
$更新界面资源 = Join-Path $插件根 "src\core\WpfUpdateWindow.xaml"
if (-not (Test-Path -LiteralPath $更新界面资源)) { throw "找不到 WPF 检查更新界面资源：$更新界面资源" }
$表格界面资源 = Join-Path $插件根 "src\core\WpfTableWindow.xaml"
if (-not (Test-Path -LiteralPath $表格界面资源)) { throw "找不到 WPF 工程图表格界面资源：$表格界面资源" }
$Reo表格界面资源 = Join-Path $插件根 "src\core\WpfReoTableWindow.xaml"
if (-not (Test-Path -LiteralPath $Reo表格界面资源)) { throw "找不到 WPF ReoGrid 表格界面资源：$Reo表格界面资源" }
$原生表格界面资源 = Join-Path $插件根 "src\core\WpfNativeTableWindow.xaml"
if (-not (Test-Path -LiteralPath $原生表格界面资源)) { throw "找不到 WPF 原生表格面板界面资源：$原生表格界面资源" }
$应用图标资源 = Join-Path $插件根 "src\core\appicon.png"
if (-not (Test-Path -LiteralPath $应用图标资源)) { throw "找不到窗口品牌图标：$应用图标资源" }

# 只嵌入界面实际引用的图标：
#   功能区条带 16/24/64/96/128（cost/injection/params/sort/rename/update/about/split/table）+ 选项卡主图标 64/96/128（toolbox）
#   任务窗格按钮 40（cost/injection/params/sort/rename/update/about/split/table）+ 参数窗/走势窗/注塑窗/配置改名窗/检查更新窗/表格窗 Window.Icon 64（params/trend/injection/rename/update/table）
$图标嵌入表 = @(
    @(16, "cost"), @(16, "injection"), @(16, "params"), @(16, "sort"), @(16, "rename"), @(16, "update"), @(16, "about"), @(16, "split"), @(16, "table"),
    @(24, "cost"), @(24, "injection"), @(24, "params"), @(24, "sort"), @(24, "rename"), @(24, "update"), @(24, "about"), @(24, "split"), @(24, "table"),
    @(40, "cost"), @(40, "injection"), @(40, "params"), @(40, "sort"), @(40, "rename"), @(40, "update"), @(40, "about"), @(40, "split"), @(40, "table"),
    @(64, "cost"), @(64, "injection"), @(64, "params"), @(64, "sort"), @(64, "rename"), @(64, "update"), @(64, "about"), @(64, "split"), @(64, "table"), @(64, "trend"), @(64, "toolbox"),
    @(96, "cost"), @(96, "injection"), @(96, "params"), @(96, "sort"), @(96, "rename"), @(96, "update"), @(96, "about"), @(96, "split"), @(96, "table"), @(96, "toolbox"),
    @(128, "cost"), @(128, "injection"), @(128, "params"), @(128, "sort"), @(128, "rename"), @(128, "update"), @(128, "about"), @(128, "split"), @(128, "table"), @(128, "toolbox")
)
$图标根 = Join-Path $插件根 "src\sw\icons"
$图标资源 = @()
foreach ($项 in $图标嵌入表) {
    $尺寸 = $项[0]
    $名 = $项[1]
    $路径 = Join-Path $图标根 "$尺寸\$名.png"
    if (-not (Test-Path -LiteralPath $路径)) { throw "找不到图标：$路径" }
    $图标资源 += "/resource:$路径,DpCostSw.icons.$尺寸.$名.png"
}

$核心源 = Get-ChildItem -LiteralPath (Join-Path $插件根 "src\core") -Filter *.cs |
    Sort-Object Name | ForEach-Object { $_.FullName }
$宿主源 = Get-ChildItem -LiteralPath (Join-Path $插件根 "src\sw") -Filter *.cs |
    Sort-Object Name | ForEach-Object { $_.FullName }
$全部源 = @($核心源) + @($宿主源)
if ($全部源.Count -eq 0) { throw "没有找到源文件。" }

$界面嵌入 = @(
    "/resource:$主界面资源,WpfCostWindow.xaml",
    "/resource:$设置界面资源,WpfCostSettingsWindow.xaml",
    "/resource:$走势界面资源,WpfCostTrendWindow.xaml",
    "/resource:$注塑界面资源,WpfInjectionWindow.xaml",
    "/resource:$注塑参数界面资源,WpfInjectionSettingsWindow.xaml",
    "/resource:$配置改名界面资源,WpfConfigRenameWindow.xaml",
    "/resource:$更新界面资源,WpfUpdateWindow.xaml",
    "/resource:$表格界面资源,WpfTableWindow.xaml",
    "/resource:$Reo表格界面资源,WpfReoTableWindow.xaml",
    "/resource:$原生表格界面资源,WpfNativeTableWindow.xaml",
    "/resource:$应用图标资源,DpCostSw.appicon.png"
)

$输出 = Join-Path $OutDir "DpCostSw.dll"
$参数 = @(
    "/nologo",
    "/target:library",
    "/platform:x64",
    "/codepage:65001",
    "/utf8output",
    "/warn:4",
    "/out:$输出"
) + $界面嵌入 + $图标资源 + $引用 + $全部源
if ($Debug) { $参数 = @("/debug:full", "/define:DEBUG") + $参数 }
else { $参数 = @("/optimize+") + $参数 }

Write-Host "编译 SolidWorks x64 HTSW工具箱：" -ForegroundColor Cyan
Write-Host "  csc  : $csc"
Write-Host "  互操作: $引用目录"
Write-Host "  输出  : $输出"
& $csc $参数
if ($LASTEXITCODE -ne 0) { throw "编译失败，退出码 $LASTEXITCODE" }

Copy-Item -LiteralPath $reogridDll -Destination (Join-Path $OutDir "unvell.ReoGrid.dll") -Force
$reogridLicense = Join-Path $插件根 "lib\ReoGrid-LICENSE.txt"
if (Test-Path -LiteralPath $reogridLicense) { Copy-Item -LiteralPath $reogridLicense -Destination (Join-Path $OutDir "ReoGrid-LICENSE.txt") -Force }
$哈希 = (Get-FileHash -LiteralPath $输出 -Algorithm SHA256).Hash.ToLowerInvariant()
$大小 = (Get-Item -LiteralPath $输出).Length
Write-Host ("编译成功：{0} 字节，SHA256={1}" -f $大小, $哈希) -ForegroundColor Green

if ($Test) {
    $测试输出 = Join-Path $OutDir "TestApi.exe"
    $测试源 = Join-Path $插件根 "tests\TestApi.cs"
    $测试参数 = @(
        "/nologo",
        "/target:exe",
        "/platform:x64",
        "/codepage:65001",
        "/utf8output",
        "/main:DpCostSw.TestApi",
        "/out:$测试输出"
    ) + $界面嵌入 + $引用 + $核心源 + @($测试源)
    if ($Debug) { $测试参数 = @("/debug:full", "/define:DEBUG") + $测试参数 }
    else { $测试参数 = @("/optimize+") + $测试参数 }
    & $csc $测试参数
    if ($LASTEXITCODE -ne 0) { throw "TestApi 编译失败，退出码 $LASTEXITCODE" }
    Write-Host "测试程序：$测试输出" -ForegroundColor Green

    $烟测输出 = Join-Path $OutDir "WpfCostSmoke.exe"
    $烟测源 = Join-Path $插件根 "tests\WpfCostSmoke.cs"
    $烟测参数 = @(
        "/nologo",
        "/target:exe",
        "/platform:x64",
        "/codepage:65001",
        "/utf8output",
        "/main:DpCostSw.WpfCostSmoke",
        "/out:$烟测输出"
    ) + $界面嵌入 + $引用 + $核心源 + @($烟测源)
    if ($Debug) { $烟测参数 = @("/debug:full", "/define:DEBUG") + $烟测参数 }
    else { $烟测参数 = @("/optimize+") + $烟测参数 }
    & $csc $烟测参数
    if ($LASTEXITCODE -ne 0) { throw "WpfCostSmoke 编译失败，退出码 $LASTEXITCODE" }
    Write-Host "烟测程序：$烟测输出" -ForegroundColor Green
}

Write-Host ""
Write-Host "产物：" -ForegroundColor Cyan
Get-ChildItem -LiteralPath $OutDir -File | Select-Object Name, Length, LastWriteTime |
    Format-Table -AutoSize