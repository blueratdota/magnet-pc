param(
    [Parameter(Mandatory = $true)]
    [string]$SourceImage
)

$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.Drawing

$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$assetsDir = Join-Path $root 'assets'
if (-not (Test-Path $assetsDir)) {
    New-Item -ItemType Directory -Path $assetsDir | Out-Null
}

$outPng = Join-Path $assetsDir 'MagnetPC.png'
$outIco = Join-Path $assetsDir 'MagnetPC.ico'

if (-not (Test-Path $SourceImage)) {
    throw "Source image not found: $SourceImage"
}

function New-RoundedPath {
    param(
        [float]$X,
        [float]$Y,
        [float]$Width,
        [float]$Height,
        [float]$Radius
    )
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $Radius * 2.0
    $path.AddArc($X, $Y, $d, $d, 180, 90)
    $path.AddArc($X + $Width - $d, $Y, $d, $d, 270, 90)
    $path.AddArc($X + $Width - $d, $Y + $Height - $d, $d, $d, 0, 90)
    $path.AddArc($X, $Y + $Height - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

function New-RoundedBitmap {
    param(
        [System.Drawing.Image]$Src,
        [int]$Size
    )
    $bmp = New-Object System.Drawing.Bitmap($Size, $Size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    try {
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
        $g.Clear([System.Drawing.Color]::Transparent)

        $margin = [Math]::Max(1.0, $Size * 0.02)
        $drawSize = $Size - ($margin * 2.0)
        $radius = $drawSize * 0.22

        $clipPath = New-RoundedPath -X $margin -Y $margin -Width $drawSize -Height $drawSize -Radius $radius
        try {
            $g.SetClip($clipPath)
            # Crop slightly inward (3%) so source edge compression never bleeds into the rounded frame
            $cropX = [int]([Math]::Round($Src.Width * 0.03))
            $cropY = [int]([Math]::Round($Src.Height * 0.03))
            $cropW = $Src.Width - ($cropX * 2)
            $cropH = $Src.Height - ($cropY * 2)
            $destRect = New-Object System.Drawing.RectangleF($margin, $margin, $drawSize, $drawSize)
            $g.DrawImage($Src, $destRect, (New-Object System.Drawing.RectangleF($cropX, $cropY, $cropW, $cropH)), [System.Drawing.GraphicsUnit]::Pixel)
            $g.ResetClip()

            $borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(75, 145, 200, 255), [Math]::Max(1.0, $Size * 0.015))
            try {
                $g.DrawPath($borderPen, $clipPath)
            }
            finally {
                $borderPen.Dispose()
            }
        }
        finally {
            $clipPath.Dispose()
        }
    }
    finally {
        $g.Dispose()
    }
    return $bmp
}

function Convert-BitmapToDibEntry {
    param(
        [System.Drawing.Bitmap]$Bmp
    )
    $w = $Bmp.Width
    $h = $Bmp.Height
    $rect = New-Object System.Drawing.Rectangle(0, 0, $w, $h)
    $data = $Bmp.LockBits($rect, [System.Drawing.Imaging.ImageLockMode]::ReadOnly, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    try {
        $stride = $data.Stride
        $srcBytes = New-Object byte[]($stride * $h)
        [System.Runtime.InteropServices.Marshal]::Copy($data.Scan0, $srcBytes, 0, $srcBytes.Length)
    }
    finally {
        $Bmp.UnlockBits($data)
    }

    $andStride = ([int][Math]::Floor(($w + 31) / 32)) * 4
    $andSize = $andStride * $h
    $xorSize = $w * $h * 4

    $ms = New-Object System.IO.MemoryStream
    $bw = New-Object System.IO.BinaryWriter($ms)
    try {
        # BITMAPINFOHEADER (40 bytes)
        $bw.Write([uint32]40)
        $bw.Write([int32]$w)
        $bw.Write([int32]($h * 2))
        $bw.Write([uint16]1)
        $bw.Write([uint16]32)
        $bw.Write([uint32]0)
        $bw.Write([uint32]$xorSize)
        $bw.Write([int32]0)
        $bw.Write([int32]0)
        $bw.Write([uint32]0)
        $bw.Write([uint32]0)

        # Bottom-up BGRA pixels
        $rowStride = $w * 4
        for ($y = $h - 1; $y -ge 0; $y--) {
            $offset = $y * $stride
            $bw.Write($srcBytes, $offset, $rowStride)
        }

        # Zeroed AND mask
        $andBytes = New-Object byte[]($andSize)
        $bw.Write($andBytes, 0, $andBytes.Length)
        $bw.Flush()
        return ,$ms.ToArray()
    }
    finally {
        $bw.Dispose()
        $ms.Dispose()
    }
}

$srcImg = [System.Drawing.Image]::FromFile($SourceImage)
try {
    # Save 512x512 rounded PNG asset
    $png512 = New-RoundedBitmap -Src $srcImg -Size 512
    try {
        $png512.Save($outPng, [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally {
        $png512.Dispose()
    }

    # Build multi-resolution ICO (16, 24, 32, 48, 64 DIB + 256 PNG)
    $sizes = @(16, 24, 32, 48, 64, 256)
    $entries = @()

    foreach ($sz in $sizes) {
        $bmp = New-RoundedBitmap -Src $srcImg -Size $sz
        try {
            [byte[]]$bytes = $null
            if ($sz -eq 256) {
                $pms = New-Object System.IO.MemoryStream
                try {
                    $bmp.Save($pms, [System.Drawing.Imaging.ImageFormat]::Png)
                    $bytes = $pms.ToArray()
                }
                finally {
                    $pms.Dispose()
                }
            }
            else {
                $bytes = [byte[]](Convert-BitmapToDibEntry -Bmp $bmp)
            }

            $entries += [PSCustomObject]@{
                Size  = $sz
                Bytes = $bytes
            }
        }
        finally {
            $bmp.Dispose()
        }
    }

    $fs = New-Object System.IO.FileStream($outIco, [System.IO.FileMode]::Create, [System.IO.FileAccess]::Write)
    $writer = New-Object System.IO.BinaryWriter($fs)
    try {
        # ICONDIR
        $writer.Write([uint16]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]$entries.Count)

        $offset = 6 + (16 * $entries.Count)
        foreach ($entry in $entries) {
            $dim = if ($entry.Size -ge 256) { [byte]0 } else { [byte]$entry.Size }
            $writer.Write($dim)
            $writer.Write($dim)
            $writer.Write([byte]0)
            $writer.Write([byte]0)
            $writer.Write([uint16]1)
            $writer.Write([uint16]32)
            $writer.Write([uint32]$entry.Bytes.Length)
            $writer.Write([uint32]$offset)
            $offset += $entry.Bytes.Length
        }

        foreach ($entry in $entries) {
            $writer.Write([byte[]]$entry.Bytes)
        }
        $writer.Flush()
    }
    finally {
        $writer.Dispose()
        $fs.Dispose()
    }
}
finally {
    $srcImg.Dispose()
}

Write-Host "Generated PNG: $outPng"
Write-Host "Generated ICO: $outIco"
