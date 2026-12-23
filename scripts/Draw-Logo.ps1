$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$b=[Drawing.Bitmap]::new(512,512)
$g=[Drawing.Graphics]::FromImage($b)
$g.SmoothingMode='AntiAlias'
$blue=[Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Rectangle]::new(0,0,512,512),[Drawing.Color]::FromArgb(18,200,210),[Drawing.Color]::FromArgb(29,56,185),60)
$g.FillEllipse($blue,12,12,488,488)
$p=[Drawing.Pen]::new([Drawing.Color]::White,24)
$g.DrawEllipse($p,90,90,332,332)
$g.DrawEllipse($p,182,90,148,332)
$g.DrawLine($p,92,256,420,256)
$g.FillEllipse([Drawing.Brushes]::MidnightBlue,284,280,210,210)
$p.StartCap=$p.EndCap='Round'
$g.DrawLines($p,[Drawing.Point[]]@([Drawing.Point]::new(341,386),[Drawing.Point]::new(376,421),[Drawing.Point]::new(439,348)))
$b.Save("$PSScriptRoot/../Assets/AutoDNS.png",[Drawing.Imaging.ImageFormat]::Png)
$p.Dispose()
$blue.Dispose()
$g.Dispose()
$b.Dispose()
& "$PSScriptRoot/Build-Icon.ps1"
