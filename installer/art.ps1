# Draws the installer's artwork (original: neon sunset, palms, skyline, the Duck logo) into art\.
#   side.png   left of the Welcome and Finish pages   back.png   behind every page   small.png   top right corner
param([string]$FontPath)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$here = $PSScriptRoot
$art = Join-Path $here 'art'
$src = Join-Path (Split-Path -Parent $here) 'launcher-src'
New-Item -ItemType Directory $art -Force | Out-Null
$fonts = New-Object Drawing.Text.PrivateFontCollection
if (!$FontPath) { $FontPath = Join-Path $src 'pricedown.ttf' }
$fonts.AddFontFile($FontPath)
$price = $fonts.Families[0]
$logo = [Drawing.Image]::FromFile((Join-Path $src 'logo.png'))
$rnd = New-Object Random 6

function C([int]$a, [string]$hex) { [Drawing.Color]::FromArgb($a, [Convert]::ToInt32($hex.Substring(0, 2), 16), [Convert]::ToInt32($hex.Substring(2, 2), 16), [Convert]::ToInt32($hex.Substring(4, 2), 16)) }
function Canvas([int]$w, [int]$h) {
    $b = New-Object Drawing.Bitmap $w, $h, ([Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [Drawing.Graphics]::FromImage($b)
    $g.SmoothingMode = 'AntiAlias'; $g.InterpolationMode = 'HighQualityBicubic'; $g.TextRenderingHint = 'AntiAliasGridFit'; $g.PixelOffsetMode = 'HighQuality'
    $b, $g
}
function Gradient($g, [Drawing.RectangleF]$r, [object[]]$stops) {
    # vertical multi-stop gradient: pairs of (position 0..1, colour)
    $br = New-Object Drawing.Drawing2D.LinearGradientBrush $r, ([Drawing.Color]::Black), ([Drawing.Color]::Black), 90.0
    $blend = New-Object Drawing.Drawing2D.ColorBlend ($stops.Count / 2)
    for ($i = 0; $i -lt $stops.Count; $i += 2) { $blend.Positions[$i / 2] = [single]$stops[$i]; $blend.Colors[$i / 2] = $stops[$i + 1] }
    $br.InterpolationColors = $blend
    $g.FillRectangle($br, $r); $br.Dispose()
}
function Glow($g, [single]$cx, [single]$cy, [single]$rx, [single]$ry, $color) {
    $p = New-Object Drawing.Drawing2D.GraphicsPath
    $p.AddEllipse($cx - $rx, $cy - $ry, 2 * $rx, 2 * $ry)
    $br = New-Object Drawing.Drawing2D.PathGradientBrush $p
    $br.CenterColor = $color; $br.SurroundColors = @([Drawing.Color]::FromArgb(0, $color))
    $g.FillPath($br, $p); $br.Dispose(); $p.Dispose()
}
function Grain($g, [int]$w, [int]$h, [int]$n, [int]$alpha) {
    $light = New-Object Drawing.SolidBrush (C $alpha 'FFFFFF'); $dark = New-Object Drawing.SolidBrush (C ($alpha * 2) '000000')
    for ($i = 0; $i -lt $n; $i++) { $g.FillRectangle($(if ($rnd.Next(2)) { $light } else { $dark }), $rnd.Next($w), $rnd.Next($h), 1 + $rnd.Next(2), 1) }
    $light.Dispose(); $dark.Dispose()
}
function Grid($g, [single]$x0, [single]$x1, [single]$top, [single]$bottom, $color, [single]$width) {
    # a floor in perspective: lines to a vanishing point, and rows that bunch up at the horizon
    $pen = New-Object Drawing.Pen $color, $width
    $mid = ($x0 + $x1) / 2; $span = ($x1 - $x0)
    for ($i = -14; $i -le 14; $i++) { $g.DrawLine($pen, $mid + $i * $span * 0.012, $top, $mid + $i * $span * 0.17, $bottom) }
    for ($i = 1; $i -le 11; $i++) { $y = $top + ($bottom - $top) * [Math]::Pow($i / 11.0, 2.2); $g.DrawLine($pen, $x0, $y, $x1, $y) }
    $pen.Dispose()
}
function Palm($g, [single]$x, [single]$y, [single]$size, [single]$lean, $color) {
    # trunk: a tapering curve from the ground at (x, y) up to the crown
    $br = New-Object Drawing.SolidBrush $color
    $cx = $x + $lean * $size; $cy = $y - $size
    $steps = 26
    for ($i = 0; $i -le $steps; $i++) {
        $t = $i / $steps
        $px = $x + ($cx - $x) * $t * $t; $py = $y + ($cy - $y) * $t
        $wd = $size * (0.050 - 0.026 * $t)
        $g.FillEllipse($br, $px - $wd / 2, $py - $wd / 2, $wd, $wd * 1.8)
    }
    # fronds: arcs that leave the crown and droop, with leaflets hanging from them
    foreach ($deg in -168, -140, -112, -84, -58, -30, -8, 22, 200) {
        $a = $deg * [Math]::PI / 180; $len = $size * (0.50 + 0.10 * $rnd.NextDouble())
        $pts = New-Object Collections.Generic.List[Drawing.PointF]
        for ($i = 0; $i -le 14; $i++) {
            $t = $i / 14.0
            $fx = $cx + [Math]::Cos($a) * $len * $t
            $fy = $cy + [Math]::Sin($a) * $len * $t + $len * 0.55 * $t * $t
            $pts.Add((New-Object Drawing.PointF $fx, $fy))
            if ($i -gt 1) {
                $drop = $len * 0.20 * [Math]::Sin([Math]::PI * $t) + $len * 0.03
                $leaf = New-Object Drawing.PointF[] 3
                $leaf[0] = New-Object Drawing.PointF ($fx - $len * 0.025), $fy
                $leaf[1] = New-Object Drawing.PointF ($fx + $len * 0.025), $fy
                $leaf[2] = New-Object Drawing.PointF ($fx + [Math]::Cos($a) * $len * 0.05), ($fy + $drop)
                $g.FillPolygon($br, $leaf)
            }
        }
        $pen = New-Object Drawing.Pen $color, ($size * 0.022)
        $pen.StartCap = 'Round'; $pen.EndCap = 'Round'
        $g.DrawCurve($pen, $pts.ToArray()); $pen.Dispose()
    }
    $g.FillEllipse($br, $cx - $size * 0.035, $cy - $size * 0.03, $size * 0.07, $size * 0.07)
    $br.Dispose()
}
function Skyline($g, [single]$x0, [single]$x1, [single]$base, [single]$maxH, $color, $window) {
    $br = New-Object Drawing.SolidBrush $color; $wb = New-Object Drawing.SolidBrush $window
    $x = $x0
    while ($x -lt $x1) {
        $w = $maxH * (0.16 + 0.22 * $rnd.NextDouble()); $h = $maxH * (0.25 + 0.75 * $rnd.NextDouble())
        $g.FillRectangle($br, $x, $base - $h, $w, $h + 2)
        if ($rnd.Next(3) -eq 0) { $g.FillRectangle($br, $x + $w * 0.42, $base - $h - $maxH * 0.16, $w * 0.08, $maxH * 0.16) }
        for ($wy = $base - $h + 5; $wy -lt $base - 4; $wy += 7) { for ($wx = $x + 4; $wx -lt $x + $w - 4; $wx += 6) { if ($rnd.Next(5) -eq 0) { $g.FillRectangle($wb, $wx, $wy, 2.4, 3) } } }
        $x += $w + $maxH * 0.02
    }
    $br.Dispose(); $wb.Dispose()
}
function Title($g, [string]$text, [single]$size, [single]$cx, [single]$y, $fill, $edge, [single]$edgeWidth) {
    $p = New-Object Drawing.Drawing2D.GraphicsPath
    $fmt = New-Object Drawing.StringFormat; $fmt.Alignment = 'Center'
    $p.AddString($text, $price, 0, $size, (New-Object Drawing.PointF $cx, $y), $fmt)
    $shadow = $p.Clone(); $m = New-Object Drawing.Drawing2D.Matrix; $m.Translate($size * 0.05, $size * 0.06); $shadow.Transform($m)
    $sb = New-Object Drawing.SolidBrush (C 200 '07030F'); $g.FillPath($sb, $shadow); $sb.Dispose()
    $pen = New-Object Drawing.Pen $edge, $edgeWidth; $pen.LineJoin = 'Round'; $g.DrawPath($pen, $p); $pen.Dispose()
    $fb = New-Object Drawing.SolidBrush $fill; $g.FillPath($fb, $p); $fb.Dispose()
    $p.Dispose(); $shadow.Dispose()
}

function LogoTile($g, [single]$x, [single]$y, [single]$s, [single]$edge) {
    # the logo in a rounded tile with a neon edge
    $r = $s * 0.16; $d = 2 * $r
    $p = New-Object Drawing.Drawing2D.GraphicsPath
    $p.AddArc($x, $y, $d, $d, 180, 90); $p.AddArc($x + $s - $d, $y, $d, $d, 270, 90); $p.AddArc($x + $s - $d, $y + $s - $d, $d, $d, 0, 90); $p.AddArc($x, $y + $s - $d, $d, $d, 90, 90); $p.CloseFigure()
    $state = $g.Save(); $g.SetClip($p); $g.DrawImage($logo, $x, $y, $s, $s); $g.Restore($state)
    $br = New-Object Drawing.Drawing2D.LinearGradientBrush (New-Object Drawing.RectangleF $x, $y, $s, $s), (C 255 'FF2E8B'), (C 255 'FFB13D'), 45.0
    $pen = New-Object Drawing.Pen $br, $edge; $g.DrawPath($pen, $p); $pen.Dispose(); $br.Dispose(); $p.Dispose()
}

# ---------------------------------------------------------------- side.png (164:314)
$W = 430; $H = 824
$b, $g = Canvas $W $H
$horizon = [single]($H * 0.665)
Gradient $g (New-Object Drawing.RectangleF 0, 0, $W, ($horizon + 2)) @(0.0, (C 255 '0B0618'), 0.30, (C 255 '2A0F4F'), 0.58, (C 255 '8A1F7C'), 0.80, (C 255 'F2457F'), 0.93, (C 255 'FF8A3D'), 1.0, (C 255 'FFC76A'))
# stars
$sb = New-Object Drawing.SolidBrush (C 150 'FFFFFF'); for ($i = 0; $i -lt 70; $i++) { $s = 1 + $rnd.NextDouble() * 1.4; $g.FillEllipse($sb, $rnd.Next($W), $rnd.Next([int]($H * 0.30)), $s, $s) }; $sb.Dispose()
# the sun, cut by horizontal bands
$sunR = [single]($W * 0.37); $sunX = [single]($W * 0.50); $sunY = [single]($horizon - $sunR * 0.30)
Glow $g $sunX $sunY ($sunR * 1.9) ($sunR * 1.9) (C 120 'FF5FA2')
$sun = New-Object Drawing.Drawing2D.GraphicsPath; $sun.AddEllipse($sunX - $sunR, $sunY - $sunR, 2 * $sunR, 2 * $sunR)
$state = $g.Save()
$clip = New-Object Drawing.Region $sun
for ($i = 0; $i -lt 7; $i++) { $by = $sunY - $sunR * 0.05 + $i * $sunR * 0.155; $clip.Exclude((New-Object Drawing.RectangleF 0, $by, $W, ($sunR * (0.022 + 0.014 * $i)))) }
$g.Clip = $clip
Gradient $g (New-Object Drawing.RectangleF ($sunX - $sunR), ($sunY - $sunR), (2 * $sunR), (2 * $sunR)) @(0.0, (C 255 'FFE27A'), 0.45, (C 255 'FF9A3C'), 1.0, (C 255 'FF2E8B'))
$g.Restore($state); $clip.Dispose(); $sun.Dispose()
# far skyline, then the ground
Skyline $g -10 ($W + 10) $horizon ($H * 0.125) (C 255 '2B0D45') (C 200 'FFC76A')
Skyline $g -20 ($W + 10) $horizon ($H * 0.070) (C 255 '14061F') (C 170 'FF6FB1')
Gradient $g (New-Object Drawing.RectangleF 0, $horizon, $W, ($H - $horizon)) @(0.0, (C 255 '2A0B3A'), 0.25, (C 255 '120620'), 1.0, (C 255 '07030F'))
Glow $g $sunX $horizon ($W * 0.75) ($H * 0.06) (C 150 'FF5FA2')
Grid $g (-$W * 0.6) ($W * 1.6) $horizon $H (C 150 'FF4FA3') 1.3
$pen = New-Object Drawing.Pen (C 230 'FFB86B'), 2; $g.DrawLine($pen, 0, $horizon, $W, $horizon); $pen.Dispose()
# palms in front
Palm $g ($W * 0.13) ($H * 0.80) ($H * 0.36) 0.10 (C 255 '08030F')
Palm $g ($W * 0.90) ($H * 0.86) ($H * 0.47) -0.12 (C 255 '08030F')
Palm $g ($W * 0.33) ($H * 0.75) ($H * 0.20) -0.06 (C 255 '12051C')
# logo and title
Glow $g ($W * 0.5) ($H * 0.125) ($W * 0.42) ($W * 0.42) (C 110 'B44DFF')
$ls = [single]($W * 0.44); LogoTile $g ([single](($W - $ls) / 2)) ([single]($H * 0.035)) $ls 4
Title $g 'DUCK' ($W * 0.33) ($W * 0.5) ($H * 0.262) (C 255 'FFFFFF') (C 255 'FF2E8B') 7
Title $g 'LAUNCHER' ($W * 0.168) ($W * 0.5) ($H * 0.405) (C 255 'FFC76A') (C 255 '5A1A8C') 6
# a strip of tape across the bottom
$state = $g.Save()
$g.TranslateTransform([single]($W / 2), [single]($H * 0.925)); $g.RotateTransform(-7)
$tb = New-Object Drawing.SolidBrush (C 255 'FFC400'); $g.FillRectangle($tb, - $W, -19, 2 * $W, 38); $tb.Dispose()
$kb = New-Object Drawing.SolidBrush (C 255 '0A0510')
for ($x = - $W; $x -lt $W; $x += 34) { $q = New-Object Drawing.PointF[] 4; $q[0] = New-Object Drawing.PointF $x, -19; $q[1] = New-Object Drawing.PointF ($x + 9), -19; $q[2] = New-Object Drawing.PointF ($x + 3), -12; $q[3] = New-Object Drawing.PointF ($x - 6), -12; $g.FillPolygon($kb, $q)
    $q[0] = New-Object Drawing.PointF $x, 12; $q[1] = New-Object Drawing.PointF ($x + 9), 12; $q[2] = New-Object Drawing.PointF ($x + 3), 19; $q[3] = New-Object Drawing.PointF ($x - 6), 19; $g.FillPolygon($kb, $q) }
$tf = New-Object Drawing.Font 'Segoe UI', 12, ([Drawing.FontStyle]::Bold), ([Drawing.GraphicsUnit]::Pixel)
$fmt = New-Object Drawing.StringFormat; $fmt.Alignment = 'Center'; $fmt.LineAlignment = 'Center'
$g.DrawString(' //   LARPCITY    +    VODKA    //    DUCK TRAINER    // ', $tf, $kb, 0, 0, $fmt)
$kb.Dispose(); $tf.Dispose(); $g.Restore($state)
Grain $g $W $H 9000 16
$g.Dispose(); $b.Save((Join-Path $art 'side.png'), [Drawing.Imaging.ImageFormat]::Png); $b.Dispose()

# ---------------------------------------------------------------- back.png (497:360): dark, so the text over it reads
$W = 1193; $H = 864
$b, $g = Canvas $W $H
Gradient $g (New-Object Drawing.RectangleF 0, 0, $W, $H) @(0.0, (C 255 '0B0714'), 0.62, (C 255 '130A22'), 1.0, (C 255 '1D0B2C'))
Glow $g ($W * 0.98) ($H * 1.02) ($W * 0.55) ($H * 0.50) (C 70 'FF3D8E')
Glow $g ($W * 0.62) ($H * 1.10) ($W * 0.45) ($H * 0.30) (C 50 'FF8A3D')
Glow $g ($W * 0.02) ($H * -0.05) ($W * 0.50) ($H * 0.45) (C 60 '6A2BD9')
Grid $g (-$W * 0.3) ($W * 1.3) ($H * 0.80) $H (C 46 'FF4FA3') 1.2
Palm $g ($W * 0.955) ($H * 1.02) ($H * 0.50) -0.10 (C 120 '05020A')
Palm $g ($W * 0.875) ($H * 1.04) ($H * 0.33) 0.08 (C 95 '05020A')
# faint diagonal hatching, top right
$pen = New-Object Drawing.Pen (C 14 'FFFFFF'), 2
for ($i = 0; $i -lt 16; $i++) { $x = $W * 0.80 + $i * 16; $g.DrawLine($pen, $x, 0, $x - 70, 70) }
$pen.Dispose()
Grain $g $W $H 16000 9
$g.Dispose(); $b.Save((Join-Path $art 'back.png'), [Drawing.Imaging.ImageFormat]::Png); $b.Dispose()

# ---------------------------------------------------------------- small.png: the logo, top right
$W = 159
$b, $g = Canvas $W $W
$g.Clear([Drawing.Color]::Transparent)
Glow $g ($W / 2) ($W / 2) ($W * 0.52) ($W * 0.52) (C 120 'B44DFF')
LogoTile $g ([single]($W * 0.07)) ([single]($W * 0.07)) ([single]($W * 0.86)) 5
$g.Dispose(); $b.Save((Join-Path $art 'small.png'), [Drawing.Imaging.ImageFormat]::Png); $b.Dispose()
$logo.Dispose()
'arte: ' + ((Get-ChildItem $art -Filter *.png | ForEach-Object { $_.Name + ' ' + [int]($_.Length / 1KB) + ' KB' }) -join ', ')
