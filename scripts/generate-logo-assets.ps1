param(
    [string]$SourcePng = (Join-Path $PSScriptRoot "..\src\Assets\logo-source.png"),
    [string]$AssetsDir = (Join-Path $PSScriptRoot "..\src\Assets"),
    [switch]$RegenerateSource
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing

function New-RoundedRectPath {
    param([float]$X, [float]$Y, [float]$W, [float]$H, [float]$R)
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $R * 2
    $path.AddArc($X, $Y, $d, $d, 180, 90)
    $path.AddArc($X + $W - $d, $Y, $d, $d, 270, 90)
    $path.AddArc($X + $W - $d, $Y + $H - $d, $d, $d, 0, 90)
    $path.AddArc($X, $Y + $H - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

function New-LogoSource1024 {
    param([string]$OutPath)
    $size = 1024
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $pad = 48.0
    $w = $size - ($pad * 2)
    $bgPath = New-RoundedRectPath -X $pad -Y $pad -W $w -H $w -R 216.0
    $rect = New-Object System.Drawing.RectangleF($pad, $pad, $w, $w)
    $grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        $rect,
        [System.Drawing.Color]::FromArgb(255, 0, 120, 212), # #0078D4
        [System.Drawing.Color]::FromArgb(255, 0, 164, 239), # #00A4EF
        45.0
    )
    $g.FillPath($grad, $bgPath)

    # Crisp centered Fluent Shield silhouette
    $shield = New-Object System.Drawing.Drawing2D.GraphicsPath
    $pts = [System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF(512, 210)),
        (New-Object System.Drawing.PointF(762, 304)),
        (New-Object System.Drawing.PointF(762, 502)),
        (New-Object System.Drawing.PointF(666, 694)),
        (New-Object System.Drawing.PointF(512, 814)),
        (New-Object System.Drawing.PointF(358, 694)),
        (New-Object System.Drawing.PointF(262, 502)),
        (New-Object System.Drawing.PointF(262, 304))
    )
    $shield.AddClosedCurve($pts, 0.08)

    $shieldPen = New-Object System.Drawing.Pen([System.Drawing.Color]::White, 52.0)
    $shieldPen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
    $g.DrawPath($shieldPen, $shield)

    # Subtle inner pulse check
    $checkPen = New-Object System.Drawing.Pen([System.Drawing.Color]::White, 52.0)
    $checkPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $checkPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $checkPen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
    $checkPts = [System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF(406, 518)),
        (New-Object System.Drawing.PointF(484, 594)),
        (New-Object System.Drawing.PointF(624, 434))
    )
    $g.DrawLines($checkPen, $checkPts)

    $checkPen.Dispose()
    $shieldPen.Dispose()
    $shield.Dispose()
    $grad.Dispose()
    $bgPath.Dispose()
    $g.Dispose()

    $bmp.Save($OutPath, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
}

function Resize-Png {
    param([System.Drawing.Image]$SourceImage, [int]$Size, [string]$OutPath)
    $bmp = New-Object System.Drawing.Bitmap($Size, $Size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)
    $g.DrawImage($SourceImage, 0, 0, $Size, $Size)
    $g.Dispose()
    $bmp.Save($OutPath, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
}

function Export-MultiResIco {
    param([System.Drawing.Image]$SourceImage, [int[]]$Sizes, [string]$OutPath)
    $frames = @()
    foreach ($sz in $Sizes) {
        $bmp = New-Object System.Drawing.Bitmap($sz, $sz, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $g.Clear([System.Drawing.Color]::Transparent)
        $g.DrawImage($SourceImage, 0, 0, $sz, $sz)
        $g.Dispose()

        $ms = New-Object System.IO.MemoryStream
        $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        $frames += @{ Size = $sz; Bytes = $ms.ToArray() }
        $ms.Dispose()
        $bmp.Dispose()
    }

    $fs = [System.IO.File]::Create($OutPath)
    $bw = New-Object System.IO.BinaryWriter($fs)
    $bw.Write([uint16]0)
    $bw.Write([uint16]1)
    $bw.Write([uint16]$frames.Count)

    $offset = 6 + (16 * $frames.Count)
    foreach ($f in $frames) {
        $dim = if ($f.Size -ge 256) { [byte]0 } else { [byte]$f.Size }
        $bw.Write($dim)
        $bw.Write($dim)
        $bw.Write([byte]0)
        $bw.Write([byte]0)
        $bw.Write([uint16]1)
        $bw.Write([uint16]32)
        $bw.Write([uint32]$f.Bytes.Length)
        $bw.Write([uint32]$offset)
        $offset += $f.Bytes.Length
    }
    foreach ($f in $frames) {
        $bw.Write($f.Bytes)
    }
    $bw.Flush()
    $bw.Dispose()
    $fs.Dispose()
}

if ($RegenerateSource -or -not (Test-Path $SourcePng)) {
    New-LogoSource1024 -OutPath $SourcePng
    Write-Output "Created 1024x1024 logo source at $SourcePng"
}

$resolvedAssets = (Resolve-Path $AssetsDir).Path
$srcImg = [System.Drawing.Image]::FromFile((Resolve-Path $SourcePng).Path)
try {
    Resize-Png -SourceImage $srcImg -Size 44  -OutPath (Join-Path $resolvedAssets "Square44x44Logo.png")
    Resize-Png -SourceImage $srcImg -Size 88  -OutPath (Join-Path $resolvedAssets "Square44x44Logo.scale-200.png")
    Resize-Png -SourceImage $srcImg -Size 24  -OutPath (Join-Path $resolvedAssets "Square44x44Logo.targetsize-24_altform-unplated.png")
    Resize-Png -SourceImage $srcImg -Size 48  -OutPath (Join-Path $resolvedAssets "Square44x44Logo.targetsize-48_altform-lightunplated.png")
    Resize-Png -SourceImage $srcImg -Size 150 -OutPath (Join-Path $resolvedAssets "Square150x150Logo.png")
    Resize-Png -SourceImage $srcImg -Size 300 -OutPath (Join-Path $resolvedAssets "Square150x150Logo.scale-200.png")
    Resize-Png -SourceImage $srcImg -Size 50  -OutPath (Join-Path $resolvedAssets "StoreLogo.png")
    Resize-Png -SourceImage $srcImg -Size 24  -OutPath (Join-Path $resolvedAssets "LockScreenLogo.png")
    Resize-Png -SourceImage $srcImg -Size 48  -OutPath (Join-Path $resolvedAssets "LockScreenLogo.scale-200.png")
    Export-MultiResIco -SourceImage $srcImg -Sizes @(16, 32, 48, 256) -OutPath (Join-Path $resolvedAssets "AppIcon.ico")
}
finally {
    $srcImg.Dispose()
}

Write-Output "Exported full brand asset suite from $SourcePng into $resolvedAssets"
