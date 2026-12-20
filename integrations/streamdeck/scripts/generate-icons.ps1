$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.Drawing

$imgsDir = Join-Path $PSScriptRoot '..\io.github.davidfs23.lanswitch.sdPlugin\imgs'
$actionImgsDir = Join-Path $imgsDir 'actions\switch'
New-Item -ItemType Directory -Path $actionImgsDir -Force | Out-Null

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

function Render-BadgeIcon {
    param(
        [int]$Size,
        [ValidateSet('plugin', 'eth', 'wifi', 'switching', 'off', 'disconnected')]
        [string]$Variant
    )

    $bmp = New-Object System.Drawing.Bitmap($Size, $Size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = $Size / 144.0

    # Palette matched to LANSwitch scripts/generate-icons.ps1 (Concept #06)
    $sky = [System.Drawing.Color]::FromArgb(255, 56, 189, 248)        # #38bdf8 (Ethernet)
    $green = [System.Drawing.Color]::FromArgb(255, 74, 222, 128)      # #4ade80 (Wi-Fi)
    $amber = [System.Drawing.Color]::FromArgb(255, 250, 204, 21)      # #facc15 (Switching)
    $red = [System.Drawing.Color]::FromArgb(255, 239, 68, 68)         # #ef4444 (Offline slash)
    $slateLight = [System.Drawing.Color]::FromArgb(255, 248, 250, 252)
    $muted = [System.Drawing.Color]::FromArgb(255, 86, 101, 122)
    $mutedDim = [System.Drawing.Color]::FromArgb(255, 64, 75, 92)

    $isPlugin = ($Variant -eq 'plugin')
    if ($isPlugin) {
        $rect = New-Object System.Drawing.RectangleF((9 * $s), (9 * $s), (126 * $s), (126 * $s))
        $cornerR = 34 * $s
    } else {
        # Stream Deck key canvas fills edge-to-edge nicely with subtle dark frame
        $rect = New-Object System.Drawing.RectangleF(0, 0, $Size, $Size)
        $cornerR = 0
    }

    $bgTop = switch ($Variant) {
        'eth' { [System.Drawing.Color]::FromArgb(255, 15, 38, 61) }
        'wifi' { [System.Drawing.Color]::FromArgb(255, 14, 42, 34) }
        'switching' { [System.Drawing.Color]::FromArgb(255, 45, 36, 14) }
        'off' { [System.Drawing.Color]::FromArgb(255, 44, 20, 24) }
        'disconnected' { [System.Drawing.Color]::FromArgb(255, 20, 24, 34) }
        default { [System.Drawing.Color]::FromArgb(255, 30, 41, 59) }
    }
    $bgBot = [System.Drawing.Color]::FromArgb(255, 9, 13, 22)

    $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush($rect, $bgTop, $bgBot, 90.0)
    if ($isPlugin) {
        $bgPath = New-RoundedRectPath -x $rect.X -y $rect.Y -w $rect.Width -h $rect.Height -r $cornerR
        $g.FillPath($bgBrush, $bgPath)

        $sheenBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
            (New-Object System.Drawing.RectangleF($rect.X, $rect.Y, $rect.Width, ($rect.Height * 0.5))),
            [System.Drawing.Color]::FromArgb(40, 255, 255, 255),
            [System.Drawing.Color]::FromArgb(0, 255, 255, 255),
            90.0
        )
        $g.SetClip($bgPath)
        $g.FillRectangle($sheenBrush, $rect.X, $rect.Y, $rect.Width, ($rect.Height * 0.5))
        $g.ResetClip()

        $borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(140, 56, 189, 248), [Math]::Max(1.5, 4.5 * $s))
        $g.DrawPath($borderPen, $bgPath)
        $sheenBrush.Dispose()
        $borderPen.Dispose()
        $bgPath.Dispose()
    } else {
        $g.FillRectangle($bgBrush, $rect)

        # Subtle inner accent border to make state instantly readable on physical keys
        $borderColor = switch ($Variant) {
            'eth' { [System.Drawing.Color]::FromArgb(120, 56, 189, 248) }
            'wifi' { [System.Drawing.Color]::FromArgb(120, 74, 222, 128) }
            'switching' { [System.Drawing.Color]::FromArgb(135, 250, 204, 21) }
            'off' { [System.Drawing.Color]::FromArgb(120, 239, 68, 68) }
            default { [System.Drawing.Color]::FromArgb(55, 148, 163, 184) }
        }
        $inset = [Math]::Max(2.0, 4.0 * $s)
        $innerRect = New-Object System.Drawing.RectangleF($inset, $inset, ($Size - 2 * $inset), ($Size - 2 * $inset))
        $innerPath = New-RoundedRectPath -x $innerRect.X -y $innerRect.Y -w $innerRect.Width -h $innerRect.Height -r (18 * $s)
        $innerPen = New-Object System.Drawing.Pen($borderColor, [Math]::Max(1.5, 3.0 * $s))
        $g.DrawPath($innerPen, $innerPath)
        $innerPen.Dispose()
        $innerPath.Dispose()
    }
    $bgBrush.Dispose()

    $leftActive = ($Variant -eq 'plugin' -or $Variant -eq 'eth' -or $Variant -eq 'switching')
    $rightActive = ($Variant -eq 'plugin' -or $Variant -eq 'wifi' -or $Variant -eq 'switching')

    $trunkColor = if ($Variant -eq 'disconnected') { $mutedDim } else { $slateLight }
    $leftColor = if ($leftActive) { $sky } elseif ($Variant -eq 'disconnected') { $mutedDim } else { $muted }
    $rightColor = if ($rightActive) { $green } elseif ($Variant -eq 'disconnected') { $mutedDim } else { $muted }
    $hubColor = if ($Variant -eq 'switching') { $amber } elseif ($Variant -eq 'disconnected') { $mutedDim } else { $slateLight }

    # Subtle ambient glow behind active branch node on key icons
    if (-not $isPlugin -and ($Variant -eq 'eth' -or $Variant -eq 'wifi' -or $Variant -eq 'switching')) {
        $glowColor = switch ($Variant) {
            'eth' { [System.Drawing.Color]::FromArgb(52, 56, 189, 248) }
            'wifi' { [System.Drawing.Color]::FromArgb(52, 74, 222, 128) }
            default { [System.Drawing.Color]::FromArgb(56, 250, 204, 21) }
        }
        $gx = if ($Variant -eq 'eth') { 38 * $s } elseif ($Variant -eq 'wifi') { 106 * $s } else { 72 * $s }
        $gy = if ($Variant -eq 'switching') { 79 * $s } else { 44 * $s }
        $gr = 40 * $s
        $glowPath = New-Object System.Drawing.Drawing2D.GraphicsPath
        $glowPath.AddEllipse($gx - $gr, $gy - $gr, $gr * 2, $gr * 2)
        $glowBrush = New-Object System.Drawing.Drawing2D.PathGradientBrush($glowPath)
        $glowBrush.CenterColor = $glowColor
        $glowBrush.SurroundColors = @([System.Drawing.Color]::FromArgb(0, $glowColor.R, $glowColor.G, $glowColor.B))
        $g.FillPath($glowBrush, $glowPath)
        $glowBrush.Dispose()
        $glowPath.Dispose()
    }

    $strokeW = [Math]::Max(2.0, 12.0 * $s)
    $pTrunk = New-Object System.Drawing.Pen($trunkColor, $strokeW)
    $pTrunk.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $pTrunk.EndCap = [System.Drawing.Drawing2D.LineCap]::Round

    $pLeft = New-Object System.Drawing.Pen($leftColor, $strokeW)
    $pLeft.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $pLeft.EndCap = [System.Drawing.Drawing2D.LineCap]::Round

    $pRight = New-Object System.Drawing.Pen($rightColor, $strokeW)
    $pRight.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $pRight.EndCap = [System.Drawing.Drawing2D.LineCap]::Round

    $jx = 72 * $s
    $jy = 79 * $s
    $ty = if ($isPlugin) { 112 * $s } else { 114 * $s }
    $lx = if ($isPlugin) { 40 * $s } else { 38 * $s }
    $rx = if ($isPlugin) { 104 * $s } else { 106 * $s }
    $ny = if ($isPlugin) { 47 * $s } else { 44 * $s }

    # Draw branches then trunk
    $g.DrawLine($pLeft, $jx, $jy, $lx, $ny)
    $g.DrawLine($pRight, $jx, $jy, $rx, $ny)
    $g.DrawLine($pTrunk, $jx, $ty, $jx, $jy)

    # Nodes
    $lr = if ($leftActive) { 15.0 * $s } else { 10.5 * $s }
    $rr = if ($rightActive) { 15.0 * $s } else { 10.5 * $s }
    $jr = if ($Variant -eq 'switching') { 12.5 * $s } else { 10.8 * $s }

    $bLeft = New-Object System.Drawing.SolidBrush($leftColor)
    $bRight = New-Object System.Drawing.SolidBrush($rightColor)
    $bHub = New-Object System.Drawing.SolidBrush($hubColor)

    $g.FillEllipse($bLeft, $lx - $lr, $ny - $lr, $lr * 2, $lr * 2)
    $g.FillEllipse($bRight, $rx - $rr, $ny - $rr, $rr * 2, $rr * 2)
    $g.FillEllipse($bHub, $jx - $jr, $jy - $jr, $jr * 2, $jr * 2)

    if ($Variant -eq 'off') {
        $pSlash = New-Object System.Drawing.Pen($red, [Math]::Max(2.0, 12.0 * $s))
        $pSlash.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
        $pSlash.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
        $g.DrawLine($pSlash, 28 * $s, 114 * $s, 116 * $s, 26 * $s)
        $pSlash.Dispose()
    }

    $bLeft.Dispose(); $bRight.Dispose(); $bHub.Dispose()
    $pTrunk.Dispose(); $pLeft.Dispose(); $pRight.Dispose()
    $g.Dispose()
    return $bmp
}

function Render-MonochromeYIcon {
    param([int]$Size)

    $bmp = New-Object System.Drawing.Bitmap($Size, $Size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = $Size / 28.0
    $white = [System.Drawing.Color]::FromArgb(255, 255, 255, 255)
    $pen = New-Object System.Drawing.Pen($white, [Math]::Max(1.6, 2.6 * $s))
    $pen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $pen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $brush = New-Object System.Drawing.SolidBrush($white)

    $jx = 14 * $s
    $jy = 15.5 * $s
    $ty = 23.5 * $s
    $lx = 6.5 * $s
    $rx = 21.5 * $s
    $ny = 7.5 * $s

    $g.DrawLine($pen, $jx, $jy, $lx, $ny)
    $g.DrawLine($pen, $jx, $jy, $rx, $ny)
    $g.DrawLine($pen, $jx, $ty, $jx, $jy)

    $r = 3.0 * $s
    $jr = 2.4 * $s
    $g.FillEllipse($brush, $lx - $r, $ny - $r, $r * 2, $r * 2)
    $g.FillEllipse($brush, $rx - $r, $ny - $r, $r * 2, $r * 2)
    $g.FillEllipse($brush, $jx - $jr, $jy - $jr, $jr * 2, $jr * 2)

    $brush.Dispose()
    $pen.Dispose()
    $g.Dispose()
    return $bmp
}

function Save-Png {
    param([System.Drawing.Bitmap]$Bitmap, [string]$Path)
    $Bitmap.Save($Path, [System.Drawing.Imaging.ImageFormat]::Png)
    $Bitmap.Dispose()
    Write-Output ("OK {0}" -f $Path)
}

# Plugin icon (256x256 / 512x512)
Save-Png -Bitmap (Render-BadgeIcon -Size 256 -Variant 'plugin') -Path (Join-Path $imgsDir 'plugin.png')
Save-Png -Bitmap (Render-BadgeIcon -Size 512 -Variant 'plugin') -Path (Join-Path $imgsDir 'plugin@2x.png')

# Category icon (28x28 / 56x56 monochrome)
Save-Png -Bitmap (Render-MonochromeYIcon -Size 28) -Path (Join-Path $imgsDir 'category.png')
Save-Png -Bitmap (Render-MonochromeYIcon -Size 56) -Path (Join-Path $imgsDir 'category@2x.png')

# Action list icon (20x20 / 40x40 monochrome)
Save-Png -Bitmap (Render-MonochromeYIcon -Size 20) -Path (Join-Path $actionImgsDir 'icon.png')
Save-Png -Bitmap (Render-MonochromeYIcon -Size 40) -Path (Join-Path $actionImgsDir 'icon@2x.png')

# Live key state icons (72x72 / 144x144)
foreach ($variant in @('eth', 'wifi', 'switching', 'off', 'disconnected')) {
    Save-Png -Bitmap (Render-BadgeIcon -Size 72 -Variant $variant) -Path (Join-Path $actionImgsDir "state-$variant.png")
    Save-Png -Bitmap (Render-BadgeIcon -Size 144 -Variant $variant) -Path (Join-Path $actionImgsDir "state-$variant@2x.png")
}
