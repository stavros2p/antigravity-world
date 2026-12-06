Add-Type -AssemblyName System.Drawing
$dir = Split-Path -Parent $MyInvocation.MyCommand.Path
New-Item -ItemType Directory -Force -Path "$dir\data" | Out-Null

$bmp = New-Object System.Drawing.Bitmap 64, 64
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.Clear([System.Drawing.Color]::Transparent)

# Paper circle background
$bgBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 236, 233, 224))
$inkPen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255, 32, 28, 42), 3)
$g.FillEllipse($bgBrush, 3, 3, 58, 58)
$g.DrawEllipse($inkPen, 3, 3, 58, 58)

# Chibi dark indigo cloak/hood (Moopy-inspired)
$cloakBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 48, 40, 78))
$hoodPts = [System.Drawing.Point[]]@(
  (New-Object System.Drawing.Point 32, 11),
  (New-Object System.Drawing.Point 14, 28),
  (New-Object System.Drawing.Point 16, 52),
  (New-Object System.Drawing.Point 48, 52),
  (New-Object System.Drawing.Point 50, 28)
)
$g.FillPolygon($cloakBrush, $hoodPts)
$g.DrawPolygon($inkPen, $hoodPts)

# Shadowed face opening
$faceBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 24, 20, 38))
$g.FillEllipse($faceBrush, 20, 23, 24, 18)

# Glowing chibi eyes
$eyeBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 255, 248, 220))
$g.FillEllipse($eyeBrush, 24, 29, 5, 6)
$g.FillEllipse($eyeBrush, 35, 29, 5, 6)

$g.Dispose()

# Write valid .ico file wrapping PNG
$msPng = New-Object System.IO.MemoryStream
$bmp.Save($msPng, [System.Drawing.Imaging.ImageFormat]::Png)
$pngBytes = $msPng.ToArray()

$fs = [System.IO.File]::Create("$dir\world.ico")
$bw = New-Object System.IO.BinaryWriter($fs)
$bw.Write([uint16]0)      # Reserved
$bw.Write([uint16]1)      # Type 1 = ICO
$bw.Write([uint16]1)      # Count = 1
$bw.Write([byte]64)       # Width
$bw.Write([byte]64)       # Height
$bw.Write([byte]0)        # Color count
$bw.Write([byte]0)        # Reserved
$bw.Write([uint16]1)      # Planes
$bw.Write([uint16]32)     # BPP
$bw.Write([uint32]$pngBytes.Length)
$bw.Write([uint32]22)     # Offset (6 + 16)
$bw.Write($pngBytes)
$bw.Close()
$fs.Close()
$bmp.Dispose()
Write-Output "Icon generated: $((Get-Item "$dir\world.ico").Length) bytes"
