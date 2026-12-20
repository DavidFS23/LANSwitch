$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.Drawing

$outDir = Join-Path $PSScriptRoot '..\src\LANSwitch\Assets'
New-Item -ItemType Directory -Path $outDir -Force | Out-Null

function New-RoundedRectPath {
    param([float]$x, [float]$y, [float]$w, [float]$h, [float]$r)
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

function Render-YSwitchFrame {
    param(
        [int]$Size,
        [ValidateSet('app', 'eth', 'wifi', 'switching', 'off')]
        [string]$Variant,
        [bool]$LightTaskbar = $false
    )

    $bmp = New-Object System.Drawing.Bitmap($Size, $Size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = $Size / 64.0
    $isApp = ($Variant -eq 'app')
    $isSmall = ($Size -le 24)

    # Colors matched to Concept #06 (Conmutador en Y)
    $sky = [System.Drawing.Color]::FromArgb(255, 56, 189, 248)        # #38bdf8 (Ethernet)
    $green = [System.Drawing.Color]::FromArgb(255, 74, 222, 128)      # #4ade80 (Wi-Fi)
    $amber = [System.Drawing.Color]::FromArgb(255, 250, 204, 21)      # #facc15 (Switching)
    $red = [System.Drawing.Color]::FromArgb(255, 239, 68, 68)         # #ef4444 (Offline slash)

    if ($isApp) {
        $trunkColor = [System.Drawing.Color]::FromArgb(255, 248, 250, 252)
        $mutedColor = [System.Drawing.Color]::FromArgb(140, 148, 163, 184)
        $rect = New-Object System.Drawing.RectangleF((4 * $s), (4 * $s), (56 * $s), (56 * $s))
        $bgPath = New-RoundedRectPath -x $rect.X -y $rect.Y -w $rect.Width -h $rect.Height -r (15 * $s)
        $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
            $rect,
            [System.Drawing.Color]::FromArgb(255, 30, 41, 59),
            [System.Drawing.Color]::FromArgb(255, 11, 18, 32),
            45.0
        )
        $g.FillPath($bgBrush, $bgPath)

        # Subtle top glow sheen
        $sheenBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
            (New-Object System.Drawing.RectangleF((4 * $s), (4 * $s), (56 * $s), (28 * $s))),
            [System.Drawing.Color]::FromArgb(42, 255, 255, 255),
            [System.Drawing.Color]::FromArgb(0, 255, 255, 255),
            90.0
        )
        $g.SetClip($bgPath)
        $g.FillRectangle($sheenBrush, (4 * $s), (4 * $s), (56 * $s), (28 * $s))
        $g.ResetClip()

        $borderWidth = [Math]::Max(1.0, (2.2 * $s))
        $borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(135, 56, 189, 248), $borderWidth)
        $g.DrawPath($borderPen, $bgPath)

        $bgBrush.Dispose()
        $sheenBrush.Dispose()
        $borderPen.Dispose()
        $bgPath.Dispose()
    }
    else {
        $trunkColor = if ($LightTaskbar) {
            [System.Drawing.Color]::FromArgb(255, 15, 23, 42)
        } else {
            [System.Drawing.Color]::FromArgb(255, 248, 250, 252)
        }
        $mutedColor = if ($LightTaskbar) {
            [System.Drawing.Color]::FromArgb(135, 100, 116, 139)
        } else {
            [System.Drawing.Color]::FromArgb(115, 148, 163, 184)
        }
    }

    $leftActive = ($Variant -eq 'app' -or $Variant -eq 'eth' -or $Variant -eq 'switching')
    $rightActive = ($Variant -eq 'app' -or $Variant -eq 'wifi' -or $Variant -eq 'switching')

    $strokeW = if ($isApp) {
        [Math]::Max(1.6, 5.2 * $s)
    } elseif ($isSmall) {
        [Math]::Max(1.8, 7.0 * $s)
    } else {
        [Math]::Max(2.2, 6.2 * $s)
    }

    $pTrunk = New-Object System.Drawing.Pen($trunkColor, $strokeW)
    $pTrunk.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $pTrunk.EndCap = [System.Drawing.Drawing2D.LineCap]::Round

    $leftColor = if ($leftActive) { if ($LightTaskbar -and -not $isApp) { [System.Drawing.Color]::FromArgb(255, 2, 132, 199) } else { $sky } } else { $mutedColor }
    $rightColor = if ($rightActive) { if ($LightTaskbar -and -not $isApp) { [System.Drawing.Color]::FromArgb(255, 22, 163, 74) } else { $green } } else { $mutedColor }

    $pLeft = New-Object System.Drawing.Pen($leftColor, $strokeW)
    $pLeft.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $pLeft.EndCap = [System.Drawing.Drawing2D.LineCap]::Round

    $pRight = New-Object System.Drawing.Pen($rightColor, $strokeW)
    $pRight.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $pRight.EndCap = [System.Drawing.Drawing2D.LineCap]::Round

    # Slight vertical scaling inside app badge so margins feel generous
    $jx = 32 * $s
    $jy = if ($isApp) { 35 * $s } else { 37 * $s }
    $ty = if ($isApp) { 50 * $s } else { 56 * $s }
    $lx = if ($isApp) { 18 * $s } else { 14 * $s }
    $rx = if ($isApp) { 46 * $s } else { 50 * $s }
    $ny = if ($isApp) { 21 * $s } else { 17 * $s }

    # Draw branches then trunk
    $g.DrawLine($pLeft, $jx, $jy, $lx, $ny)
    $g.DrawLine($pRight, $jx, $jy, $rx, $ny)
    $g.DrawLine($pTrunk, $jx, $ty, $jx, $jy)

    # Nodes
    $lr = if ($leftActive) { if ($isSmall) { 8.0 * $s } else { 6.6 * $s } } else { 4.8 * $s }
    $rr = if ($rightActive) { if ($isSmall) { 8.0 * $s } else { 6.6 * $s } } else { 4.8 * $s }
    $jr = if ($isSmall) { 5.4 * $s } else { 4.9 * $s }

    $bLeft = New-Object System.Drawing.SolidBrush($leftColor)
    $bRight = New-Object System.Drawing.SolidBrush($rightColor)
    $hubColor = if ($Variant -eq 'switching') { $amber } else { $trunkColor }
    $bHub = New-Object System.Drawing.SolidBrush($hubColor)

    $g.FillEllipse($bLeft, $lx - $lr, $ny - $lr, $lr * 2, $lr * 2)
    $g.FillEllipse($bRight, $rx - $rr, $ny - $rr, $rr * 2, $rr * 2)
    $g.FillEllipse($bHub, $jx - $jr, $jy - $jr, $jr * 2, $jr * 2)

    if ($Variant -eq 'off') {
        $slashW = [Math]::Max(1.8, 6.2 * $s)
        $pSlash = New-Object System.Drawing.Pen($red, $slashW)
        $pSlash.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
        $pSlash.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
        $g.DrawLine($pSlash, 11 * $s, 53 * $s, 53 * $s, 11 * $s)
        $pSlash.Dispose()
    }

    $bLeft.Dispose(); $bRight.Dispose(); $bHub.Dispose()
    $pTrunk.Dispose(); $pLeft.Dispose(); $pRight.Dispose()
    $g.Dispose()
    return $bmp
}

function ConvertTo-DibFrameBytes {
    param([System.Drawing.Bitmap]$Bitmap)

    $w = $Bitmap.Width
    $h = $Bitmap.Height
    $ms = New-Object System.IO.MemoryStream
    $bw = New-Object System.IO.BinaryWriter($ms)

    # BITMAPINFOHEADER (40 bytes); height is doubled (XOR + AND masks)
    $bw.Write([uint32]40)
    $bw.Write([int32]$w)
    $bw.Write([int32]($h * 2))
    $bw.Write([uint16]1)     # planes
    $bw.Write([uint16]32)    # bit count
    $bw.Write([uint32]0)     # BI_RGB
    $xorStride = $w * 4
    $andStride = [int]([Math]::Ceiling($w / 32.0) * 4)
    $bw.Write([uint32](($xorStride + $andStride) * $h))
    $bw.Write([int32]0)      # x ppm
    $bw.Write([int32]0)      # y ppm
    $bw.Write([uint32]0)     # clr used
    $bw.Write([uint32]0)     # clr important

    # Lock bits once and write bottom-up BGRA pixels
    $rect = New-Object System.Drawing.Rectangle(0, 0, $w, $h)
    $data = $Bitmap.LockBits($rect, [System.Drawing.Imaging.ImageLockMode]::ReadOnly, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    try {
        $src = New-Object byte[] ($data.Stride * $h)
        [System.Runtime.InteropServices.Marshal]::Copy($data.Scan0, $src, 0, $src.Length)
        for ($y = $h - 1; $y -ge 0; $y--) {
            $bw.Write($src, $y * $data.Stride, $xorStride)
        }
    }
    finally {
        $Bitmap.UnlockBits($data)
    }

    # 1-bpp AND mask bottom-up (bit = 1 where fully transparent)
    for ($y = $h - 1; $y -ge 0; $y--) {
        $row = New-Object byte[] $andStride
        for ($x = 0; $x -lt $w; $x++) {
            $px = $Bitmap.GetPixel($x, $y)
            if ($px.A -eq 0) {
                $byteIdx = $x -shr 3
                $bitIdx = 7 - ($x -band 7)
                $row[$byteIdx] = $row[$byteIdx] -bor (1 -shl $bitIdx)
            }
        }
        $bw.Write($row)
    }

    $bw.Flush()
    [byte[]]$bytes = $ms.ToArray()
    $bw.Dispose()
    $ms.Dispose()
    return ,$bytes
}

function Write-IcoFile {
    param(
        [string]$Path,
        [int[]]$Sizes,
        [string]$Variant,
        [bool]$LightTaskbar = $false
    )

    $frames = @()
    foreach ($sz in $Sizes) {
        $bmp = Render-YSwitchFrame -Size $sz -Variant $Variant -LightTaskbar $LightTaskbar
        if ($sz -ge 256) {
            # Windows Vista+ spec uses PNG compression for 256x256 icon frames
            $ms = New-Object System.IO.MemoryStream
            $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
            [byte[]]$bytes = $ms.ToArray()
            $ms.Dispose()
        } else {
            # Standard 32-bpp ARGB DIB ensures compatibility with WinForms/GDI+ DrawIcon
            [byte[]]$bytes = ConvertTo-DibFrameBytes -Bitmap $bmp
        }
        $bmp.Dispose()
        $frames += [pscustomobject]@{ Size = $sz; Bytes = $bytes }
    }

    $fs = [System.IO.File]::Create($Path)
    $bw = New-Object System.IO.BinaryWriter($fs)
    try {
        # ICONDIR header
        $bw.Write([uint16]0)                  # reserved
        $bw.Write([uint16]1)                  # type = icon
        $bw.Write([uint16]$frames.Count)      # image count

        $offset = 6 + (16 * $frames.Count)
        foreach ($f in $frames) {
            $dim = if ($f.Size -ge 256) { [byte]0 } else { [byte]$f.Size }
            $bw.Write($dim)                   # width
            $bw.Write($dim)                   # height
            $bw.Write([byte]0)                # palette
            $bw.Write([byte]0)                # reserved
            $bw.Write([uint16]1)              # color planes
            $bw.Write([uint16]32)             # bpp
            $bw.Write([uint32]$f.Bytes.Length)# data size
            $bw.Write([uint32]$offset)        # data offset
            $offset += $f.Bytes.Length
        }
        foreach ($f in $frames) {
            $bw.Write($f.Bytes)
        }
    }
    finally {
        $bw.Dispose()
        $fs.Dispose()
    }
}

Write-IcoFile -Path (Join-Path $outDir 'app.ico') -Sizes @(16, 24, 32, 48, 64, 128, 256) -Variant 'app'

foreach ($variant in @('eth', 'wifi', 'switching', 'off')) {
    Write-IcoFile -Path (Join-Path $outDir "tray-$variant-dark.ico") -Sizes @(16, 20, 24, 32, 48) -Variant $variant -LightTaskbar $false
    Write-IcoFile -Path (Join-Path $outDir "tray-$variant-light.ico") -Sizes @(16, 20, 24, 32, 48) -Variant $variant -LightTaskbar $true
}

# Verify every generated .ico loads cleanly via System.Drawing.Icon
Get-ChildItem -Path $outDir -Filter '*.ico' | Sort-Object Name | ForEach-Object {
    $ico = New-Object System.Drawing.Icon($_.FullName)
    Write-Output ("OK {0} ({1} bytes, default {2}x{3})" -f $_.Name, $_.Length, $ico.Width, $ico.Height)
    $ico.Dispose()
}
