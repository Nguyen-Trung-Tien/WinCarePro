param(
    [string]$AssetsDir = (Join-Path $PSScriptRoot "..\..\src\Assets")
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing

function New-WinCareLogoBitmap {
    param([int]$Size)

    $bmp = New-Object System.Drawing.Bitmap($Size, $Size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = $Size / 64.0

    # Shield outer path (scaled from 64x64 viewBox)
    $shield = New-Object System.Drawing.Drawing2D.GraphicsPath
    $pts = [System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF((32 * $s), (4 * $s))),
        (New-Object System.Drawing.PointF((55 * $s), (13.5 * $s))),
        (New-Object System.Drawing.PointF((55 * $s), (31 * $s))),
        (New-Object System.Drawing.PointF((45.8 * $s), (49 * $s))),
        (New-Object System.Drawing.PointF((32 * $s), (60 * $s))),
        (New-Object System.Drawing.PointF((18.2 * $s), (49 * $s))),
        (New-Object System.Drawing.PointF((9 * $s), (31 * $s))),
        (New-Object System.Drawing.PointF((9 * $s), (13.5 * $s)))
    )
    $shield.AddClosedCurve($pts, 0.12)

    $rect = New-Object System.Drawing.RectangleF(0, 0, $Size, $Size)
    $grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        $rect,
        [System.Drawing.Color]::FromArgb(255, 0, 114, 255),
        [System.Drawing.Color]::FromArgb(255, 0, 198, 255),
        45.0
    )
    $g.FillPath($grad, $shield)

    # Inner subtle rim
    if ($Size -ge 24) {
        $rimPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(65, 255, 255, 255), [Math]::Max(1.0, 1.5 * $s))
        $g.DrawPath($rimPen, $shield)
        $rimPen.Dispose()
    }

    # Crisp white pulse waveform
    $pulsePen = New-Object System.Drawing.Pen([System.Drawing.Color]::White, [Math]::Max(1.6, 4.2 * $s))
    $pulsePen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $pulsePen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $pulsePen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round

    $pulsePts = [System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF((16 * $s), (33 * $s))),
        (New-Object System.Drawing.PointF((23.5 * $s), (33 * $s))),
        (New-Object System.Drawing.PointF((27.5 * $s), (22 * $s))),
        (New-Object System.Drawing.PointF((33.5 * $s), (42 * $s))),
        (New-Object System.Drawing.PointF((38 * $s), (28.5 * $s))),
        (New-Object System.Drawing.PointF((41.5 * $s), (33 * $s))),
        (New-Object System.Drawing.PointF((48 * $s), (33 * $s)))
    )
    $g.DrawLines($pulsePen, $pulsePts)

    $pulsePen.Dispose()
    $grad.Dispose()
    $shield.Dispose()
    $g.Dispose()
    return $bmp
}

function Save-Png {
    param([int]$Size, [string]$Path)
    $bmp = New-WinCareLogoBitmap -Size $Size
    $bmp.Save($Path, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
}

function Save-MultiResIco {
    param([int[]]$Sizes, [string]$Path)
    $frames = @()
    foreach ($sz in $Sizes) {
        $bmp = New-WinCareLogoBitmap -Size $sz
        $ms = New-Object System.IO.MemoryStream
        $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        $frames += @{ Size = $sz; Bytes = $ms.ToArray() }
        $ms.Dispose()
        $bmp.Dispose()
    }

    $fs = [System.IO.File]::Create($Path)
    $bw = New-Object System.IO.BinaryWriter($fs)
    # ICONDIR header: reserved=0, type=1 (ico), count
    $bw.Write([uint16]0)
    $bw.Write([uint16]1)
    $bw.Write([uint16]$frames.Count)

    $offset = 6 + (16 * $frames.Count)
    foreach ($f in $frames) {
        $dim = if ($f.Size -ge 256) { [byte]0 } else { [byte]$f.Size }
        $bw.Write($dim) # width
        $bw.Write($dim) # height
        $bw.Write([byte]0) # color count
        $bw.Write([byte]0) # reserved
        $bw.Write([uint16]1) # planes
        $bw.Write([uint16]32) # bpp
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

$resolvedDir = (Resolve-Path $AssetsDir).Path
Save-Png -Size 44  -Path (Join-Path $resolvedDir "Square44x44Logo.png")
Save-Png -Size 88  -Path (Join-Path $resolvedDir "Square44x44Logo.scale-200.png")
Save-Png -Size 24  -Path (Join-Path $resolvedDir "Square44x44Logo.targetsize-24_altform-unplated.png")
Save-Png -Size 48  -Path (Join-Path $resolvedDir "Square44x44Logo.targetsize-48_altform-lightunplated.png")
Save-Png -Size 150 -Path (Join-Path $resolvedDir "Square150x150Logo.png")
Save-Png -Size 300 -Path (Join-Path $resolvedDir "Square150x150Logo.scale-200.png")
Save-Png -Size 50  -Path (Join-Path $resolvedDir "StoreLogo.png")
Save-Png -Size 24  -Path (Join-Path $resolvedDir "LockScreenLogo.png")
Save-Png -Size 48  -Path (Join-Path $resolvedDir "LockScreenLogo.scale-200.png")
Save-MultiResIco -Sizes @(16, 32, 48, 256) -Path (Join-Path $resolvedDir "AppIcon.ico")

Write-Output "Generated all WinCare Pro brand assets in $resolvedDir"
