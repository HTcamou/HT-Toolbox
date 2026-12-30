param([string]$源目录 = "")

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing

$插件根 = Split-Path -Parent $PSScriptRoot
$图标根 = Join-Path $插件根 "src\sw\icons"
$核心目录 = Join-Path $插件根 "src\core"
$安装器目录 = Join-Path $插件根 "installer"
$窗格目录 = Join-Path $安装器目录 "任务窗格图标"
if ([string]::IsNullOrWhiteSpace($源目录)) {
    $源目录 = Join-Path (Split-Path -Parent $插件根) "文件管理系统\项目图标\图标5\源图\HTSW工具箱"
}
if (-not (Test-Path -LiteralPath $源目录)) {
    throw "找不到新图标源目录：$源目录；请先确认 图标5\源图\HTSW工具箱 下 8 张透明 PNG 设计稿（或通过 -源目录 指定）。"
}
foreach ($目录 in @($图标根, $核心目录, $安装器目录, $窗格目录)) {
    if (-not (Test-Path -LiteralPath $目录)) { New-Item -ItemType Directory -Path $目录 | Out-Null }
}

# 设计稿（1536×1536 PNG） -> 插件内部图标 id
# 图标5（官方风）出了 toolbox/cost/injection/params/sort/rename/split/update/about/table 共 10 枚；
# 其余 7 枚（read/stock/scrap/turning/steps/plating/trend）仍取图标2 的旧设计稿，待图标5补齐后再替换。
$旧源目录 = Join-Path (Split-Path -Parent $插件根) "文件管理系统\项目图标\图标2\源图\HTSW工具箱"
$映射 = [ordered]@{
    "toolbox"   = "主图标.png"
    "cost"      = "成本计算.png"
    "injection" = "注塑成本.png"
    "params"    = "材料与参数.png"
    "sort"      = "零件自动排序.png"
    "rename"    = "配置改名.png"
    "split"     = "图号分离.png"
    "table"     = "表格工具.png"
    "update"    = "检查更新.png"
    "about"     = "关于.png"
    "read"      = "图纸读取.png"
    "stock"     = "批量与料棒.png"
    "scrap"     = "废料回收.png"
    "turning"   = "车削加工.png"
    "steps"     = "二道工序.png"
    "plating"   = "电镀.png"
    "trend"     = "大盘走势.png"
}
$旧名集 = @("read", "stock", "scrap", "turning", "steps", "plating", "trend")
foreach ($项 in $映射.GetEnumerator()) {
    $目录 = if ($旧名集 -contains $项.Key) { $旧源目录 } else { $源目录 }
    $路径 = Join-Path $目录 $项.Value
    if (-not (Test-Path -LiteralPath $路径)) { throw "缺少图标设计稿：$路径" }
}

function Save-Resized([System.Drawing.Image]$图, [int]$尺寸, [string]$目标路径, [string]$格式 = "Png") {
    $bmp = New-Object System.Drawing.Bitmap $尺寸, $尺寸, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    try {
        $g.CompositingMode = [System.Drawing.Drawing2D.CompositingMode]::SourceOver
        $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
        $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
        $g.Clear([System.Drawing.Color]::Transparent)
        $g.DrawImage($图, 0, 0, $尺寸, $尺寸)
    }
    finally { $g.Dispose() }
    try {
        if ($格式 -eq "Bmp") { $bmp.Save($目标路径, [System.Drawing.Imaging.ImageFormat]::Bmp) }
        else { $bmp.Save($目标路径, [System.Drawing.Imaging.ImageFormat]::Png) }
    }
    finally { $bmp.Dispose() }
}

$尺寸列表 = @(16, 20, 24, 32, 40, 64, 96, 128)
foreach ($尺寸 in $尺寸列表) {
    $目录 = Join-Path $图标根 "$尺寸"
    if (-not (Test-Path -LiteralPath $目录)) { New-Item -ItemType Directory -Path $目录 | Out-Null }
    # 旧手工图标名（settings/info）已被新 params/about 替代，清理避免误引用。
    foreach ($旧名 in @("settings", "info")) {
        $旧路径 = Join-Path $目录 "$旧名.png"
        if (Test-Path -LiteralPath $旧路径) { Remove-Item -LiteralPath $旧路径 -Force }
    }
}

foreach ($项 in $映射.GetEnumerator()) {
    $目录 = if ($旧名集 -contains $项.Key) { $旧源目录 } else { $源目录 }
    $源路径 = Join-Path $目录 $项.Value
    $图 = [System.Drawing.Image]::FromFile($源路径)
    try {
        foreach ($尺寸 in $尺寸列表) {
            $目录 = Join-Path $图标根 "$尺寸"
            $路径 = Join-Path $目录 ($项.Key + ".png")
            Save-Resized $图 $尺寸 $路径 "Png"
        }
    }
    finally { $图.Dispose() }
}

# 窗口品牌图标（标题栏/任务栏）——使用工具箱主图标 toolbox
$主图 = [System.Drawing.Image]::FromFile((Join-Path $源目录 $映射["toolbox"]))
try {
    Save-Resized $主图 128 (Join-Path $核心目录 "appicon.png") "Png"
    Save-Resized $主图 128 (Join-Path $安装器目录 "appicon.png") "Png"

    # 任务窗格六尺寸 BMP（20/32/40/64/96/128）
    foreach ($尺寸 in @(20, 32, 40, 64, 96, 128)) {
        $路径 = Join-Path $窗格目录 ("HTSW工具箱_{0}.bmp" -f $尺寸)
        Save-Resized $主图 $尺寸 $路径 "Bmp"
    }

    # 多尺寸 ICO（PNG 帧：16/24/32/48/64/96/128）
    $帧列表 = @()
    foreach ($尺寸 in @(16, 24, 32, 48, 64, 96, 128)) {
        $bmp = New-Object System.Drawing.Bitmap $尺寸, $尺寸, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        try {
            $g.CompositingMode = [System.Drawing.Drawing2D.CompositingMode]::SourceOver
            $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
            $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
            $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
            $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
            $g.Clear([System.Drawing.Color]::Transparent)
            $g.DrawImage($主图, 0, 0, $尺寸, $尺寸)
        }
        finally { $g.Dispose() }
        $ms = New-Object System.IO.MemoryStream
        $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        $bmp.Dispose()
        $帧列表 += ,@($尺寸, $ms.ToArray())
        $ms.Dispose()
    }
    $ico路径 = Join-Path $安装器目录 "HTSW工具箱.ico"
    $fs = [System.IO.File]::Create($ico路径)
    $bw = New-Object System.IO.BinaryWriter $fs
    $bw.Write([UInt16]0)
    $bw.Write([UInt16]1)
    $bw.Write([UInt16]$帧列表.Count)
    $偏移 = 6 + 16 * $帧列表.Count
    foreach ($帧 in $帧列表) {
        $尺寸 = [int]$帧[0]
        $数据 = [byte[]]$帧[1]
        $bw.Write([byte]$尺寸)
        $bw.Write([byte]$尺寸)
        $bw.Write([byte]0)
        $bw.Write([byte]0)
        $bw.Write([UInt16]1)
        $bw.Write([UInt16]32)
        $bw.Write([UInt32]$数据.Length)
        $bw.Write([UInt32]$偏移)
        $偏移 += $数据.Length
    }
    foreach ($帧 in $帧列表) { $bw.Write([byte[]]$帧[1]) }
    $bw.Flush()
    $bw.Close()
    $fs.Close()
}
finally { $主图.Dispose() }

Write-Host "图标已生成（图标5 新图标 9 枚 + 旧图标 7 枚 = 16 枚）：" -ForegroundColor Green
Write-Host "  源目录 -> $源目录"
Write-Host ("  按钮/步骤图标 {0} 尺寸 × {1} 枚 -> {2}" -f $尺寸列表.Count, $映射.Count, $图标根)
Write-Host "  窗口图标 -> $(Join-Path $核心目录 'appicon.png')"
Write-Host "  任务窗格 BMP 6 张 -> $窗格目录"
Write-Host "  安装包 ICO -> $(Join-Path $安装器目录 'HTSW工具箱.ico')"