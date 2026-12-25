param([string]$OutputPath)

$ErrorActionPreference = 'Stop'
if (-not $OutputPath) {
    $OutputPath = Join-Path $PSScriptRoot 'app.ico'
}

Add-Type -AssemblyName System.Drawing

function New-IconPngBytes([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    try {
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.Clear([System.Drawing.Color]::Transparent)

        $pad = [float]($size * 0.06)
        $box = [float]($size - $pad * 2)
        $radius = [float]($size * 0.24)
        $d = $radius * 2

        $path = New-Object System.Drawing.Drawing2D.GraphicsPath
        $path.AddArc($pad, $pad, $d, $d, 180, 90)
        $path.AddArc($pad + $box - $d, $pad, $d, $d, 270, 90)
        $path.AddArc($pad + $box - $d, $pad + $box - $d, $d, $d, 0, 90)
        $path.AddArc($pad, $pad + $box - $d, $d, $d, 90, 90)
        $path.CloseFigure()

        $rect = New-Object System.Drawing.RectangleF($pad, $pad, $box, $box)
        $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
            $rect,
            [System.Drawing.Color]::FromArgb(255, 24, 30, 46),
            [System.Drawing.Color]::FromArgb(255, 13, 16, 26),
            [System.Drawing.Drawing2D.LinearGradientMode]::ForwardDiagonal
        )
        $g.FillPath($bgBrush, $path)
        $bgBrush.Dispose()

        $borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(140, 77, 255, 179), [Math]::Max(1.0, $size * 0.03))
        $g.DrawPath($borderPen, $path)
        $borderPen.Dispose()
        $path.Dispose()

        # Outer cyan/green accelerator arc
        $arcMargin = [float]($size * 0.19)
        $arcBox = [float]($size - $arcMargin * 2)
        $arcPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 86, 226, 255), [Math]::Max(1.6, $size * 0.078))
        $arcPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
        $arcPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
        $g.DrawArc($arcPen, $arcMargin, $arcMargin, $arcBox, $arcBox, -135, 230)
        $arcPen.Dispose()

        # Subtle coral-red bottom arc accent
        $redPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(230, 255, 106, 85), [Math]::Max(1.4, $size * 0.068))
        $redPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
        $redPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
        $g.DrawArc($redPen, $arcMargin, $arcMargin, $arcBox, $arcBox, 118, 70)
        $redPen.Dispose()

        # Center coral-red pause bars (#FF6A55)
        $barW = [float]($size * 0.115)
        $barH = [float]($size * 0.34)
        $gap = [float]($size * 0.095)
        $startX = [float](($size - ($barW * 2 + $gap)) / 2.0)
        $startY = [float](($size - $barH) / 2.0)
        $barBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 255, 106, 85))

        if ($size -ge 24) {
            $br = [Math]::Max(1.0, $barW * 0.38)
            foreach ($bx in @($startX, ($startX + $barW + $gap))) {
                $bp = New-Object System.Drawing.Drawing2D.GraphicsPath
                $bd = $br * 2
                $bp.AddArc($bx, $startY, $bd, $bd, 180, 90)
                $bp.AddArc($bx + $barW - $bd, $startY, $bd, $bd, 270, 90)
                $bp.AddArc($bx + $barW - $bd, $startY + $barH - $bd, $bd, $bd, 0, 90)
                $bp.AddArc($bx, $startY + $barH - $bd, $bd, $bd, 90, 90)
                $bp.CloseFigure()
                $g.FillPath($barBrush, $bp)
                $bp.Dispose()
            }
        } else {
            $g.FillRectangle($barBrush, $startX, $startY, $barW, $barH)
            $g.FillRectangle($barBrush, $startX + $barW + $gap, $startY, $barW, $barH)
        }
        $barBrush.Dispose()

        $ms = New-Object System.IO.MemoryStream
        try {
            $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
            return $ms.ToArray()
        }
        finally {
            $ms.Dispose()
        }
    }
    finally {
        $g.Dispose()
        $bmp.Dispose()
    }
}

$sizes = @(16, 32, 48, 256)
$images = @()
foreach ($s in $sizes) {
    $images += ,@($s, (New-IconPngBytes $s))
}

$fs = [System.IO.File]::Create($OutputPath)
$bw = New-Object System.IO.BinaryWriter($fs)
try {
    # ICONDIR header
    $bw.Write([uint16]0)
    $bw.Write([uint16]1)
    $bw.Write([uint16]$images.Count)

    $offset = 6 + (16 * $images.Count)
    foreach ($entry in $images) {
        $sz = [int]$entry[0]
        $bytes = [byte[]]$entry[1]
        $wByte = if ($sz -ge 256) { [byte]0 } else { [byte]$sz }
        $hByte = if ($sz -ge 256) { [byte]0 } else { [byte]$sz }
        $bw.Write($wByte)
        $bw.Write($hByte)
        $bw.Write([byte]0)
        $bw.Write([byte]0)
        $bw.Write([uint16]1)
        $bw.Write([uint16]32)
        $bw.Write([uint32]$bytes.Length)
        $bw.Write([uint32]$offset)
        $offset += $bytes.Length
    }

    foreach ($entry in $images) {
        $bytes = [byte[]]$entry[1]
        $bw.Write($bytes)
    }
}
finally {
    $bw.Dispose()
    $fs.Dispose()
}

Write-Host "Generated icon: $OutputPath"
