param()
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing

$插件根 = Split-Path -Parent $PSScriptRoot
$图标根 = Join-Path $插件根 "src\sw\icons"
New-Item -ItemType Directory -Path $图标根 -Force | Out-Null

function New-RoundRectPath([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

$画布 = New-Object System.Drawing.Bitmap 512, 512, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g = [System.Drawing.Graphics]::FromImage($画布)
try {
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $path = New-RoundRectPath 34 34 444 444 104
    $rect = New-Object System.Drawing.RectangleF 34, 34, 444, 444
    $brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, ([System.Drawing.Color]::FromArgb(255,86,177,242)), ([System.Drawing.Color]::FromArgb(255,17,74,169)), 90.0
    $g.FillPath($brush, $path)
    $brush.Dispose()
    $path.Dispose()

    # 白色双箭头：左向下、右向上，表示排序。
    $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255,255,255,255)), 40
    $pen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $pen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $pen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round

    # 左：向下箭头
    $g.DrawLine($pen, 188, 148, 188, 344)
    $g.DrawLine($pen, 188, 352, 128, 292)
    $g.DrawLine($pen, 188, 352, 248, 292)
    # 右：向上箭头
    $g.DrawLine($pen, 324, 364, 324, 168)
    $g.DrawLine($pen, 324, 160, 264, 220)
    $g.DrawLine($pen, 324, 160, 384, 220)
    $pen.Dispose()
}
finally { $g.Dispose() }

$尺寸列表 = @(16, 20, 24, 32, 40, 64, 96, 128)
foreach ($尺寸 in $尺寸列表) {
    $目录 = Join-Path $图标根 "$尺寸"
    if (-not (Test-Path -LiteralPath $目录)) { New-Item -ItemType Directory -Path $目录 | Out-Null }
    $bmp = New-Object System.Drawing.Bitmap $尺寸, $尺寸, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $gg = [System.Drawing.Graphics]::FromImage($bmp)
    try {
        $gg.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
        $gg.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $gg.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $gg.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
        $gg.Clear([System.Drawing.Color]::Transparent)
        $gg.DrawImage($画布, 0, 0, $尺寸, $尺寸)
    }
    finally { $gg.Dispose() }
    $目标 = Join-Path $图标根 "$尺寸\sort.png"
    $bmp.Save($目标, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
}
$画布.Dispose()
Write-Host "排序图标已生成：8 个尺寸 -> $图标根" -ForegroundColor Green