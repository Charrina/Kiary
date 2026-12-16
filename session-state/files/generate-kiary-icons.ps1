Add-Type -AssemblyName System.Drawing

$root = 'C:\Users\fs00037850\source\repos\Kiary'
$resourceRoot = Join-Path $root 'Kiary\Resources'
$masterSize = 1024

function New-Graphics([int]$size) {
	$bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
	$g = [System.Drawing.Graphics]::FromImage($bmp)
	$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
	$g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
	$g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
	$g.Clear([System.Drawing.Color]::Transparent)
	return @{ Bitmap = $bmp; Graphics = $g }
}

function Draw-RoundedRect($g, $rect, $radius, $brush) {
	$d = $radius * 2
	$path = New-Object System.Drawing.Drawing2D.GraphicsPath
	$path.AddArc($rect.X, $rect.Y, $d, $d, 180, 90)
	$path.AddArc($rect.Right - $d, $rect.Y, $d, $d, 270, 90)
	$path.AddArc($rect.Right - $d, $rect.Bottom - $d, $d, $d, 0, 90)
	$path.AddArc($rect.X, $rect.Bottom - $d, $d, $d, 180, 90)
	$path.CloseFigure()
	$g.FillPath($brush, $path)
	$path.Dispose()
}

function Draw-Background($g, [int]$size) {
	$rect = [System.Drawing.Rectangle]::new(0, 0, $size, $size)
	$brush = [System.Drawing.Drawing2D.LinearGradientBrush]::new($rect, [System.Drawing.Color]::FromArgb(255,97,87,231), [System.Drawing.Color]::FromArgb(255,154,99,229), [System.Drawing.Drawing2D.LinearGradientMode]::ForwardDiagonal)
	$g.FillRectangle($brush, $rect)
	$brush.Dispose()

	$c1 = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(18,255,255,255))
	$g.FillEllipse($c1, [int]($size*0.04), [int]($size*0.05), [int]($size*0.34), [int]($size*0.34))
	$c1.Dispose()

	$c2 = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(13,255,255,255))
	$g.FillEllipse($c2, [int]($size*0.72), [int]($size*0.70), [int]($size*0.34), [int]($size*0.34))
	$c2.Dispose()
}

function Draw-Legacy([int]$size) {
	$ctx = New-Graphics $size
	$bmp = $ctx.Bitmap
	$g = $ctx.Graphics

	$margin = [int]($size * 0.02)
	$corner = [int]($size * 0.22)
	$bgRect = [System.Drawing.Rectangle]::new($margin, $margin, $size - 2*$margin, $size - 2*$margin)
	$bgBrush = [System.Drawing.Drawing2D.LinearGradientBrush]::new($bgRect, [System.Drawing.Color]::FromArgb(255,97,87,231), [System.Drawing.Color]::FromArgb(255,154,99,229), [System.Drawing.Drawing2D.LinearGradientMode]::ForwardDiagonal)
	Draw-RoundedRect $g $bgRect $corner $bgBrush
	$bgBrush.Dispose()

	$white = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(18,255,255,255))
	$g.FillEllipse($white, [int]($size*0.10), [int]($size*0.07), [int]($size*0.30), [int]($size*0.30))
	$white.Dispose()

	Draw-ForegroundAt $g $size 0.74
	$g.Dispose()
	return $bmp
}

function Draw-ForegroundAt($g, [int]$size, [double]$scale) {
	$s = $size / 1024.0

	$shadowColor = [System.Drawing.Color]::FromArgb(70,50,33,109)
	$shadow = New-Object System.Drawing.SolidBrush($shadowColor)
	$g.FillEllipse($shadow, [int](182*$s*$scale/0.74), [int](708*$s*$scale/0.74), [int](660*$s*$scale/0.74), [int](164*$s*$scale/0.74))
	$shadow.Dispose()

	$pageBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255,248,246,255))
	$spineBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255,221,213,247))

	$base = $size * (1-$scale) * 0.5
	$m = $s * $scale

	$left = New-Object System.Drawing.Drawing2D.GraphicsPath
	$left.StartFigure()
	$left.AddBezier([int](512*$m+$base), [int](470*$m+$base), [int](420*$m+$base), [int](392*$m+$base), [int](280*$m+$base), [int](402*$m+$base), [int](190*$m+$base), [int](458*$m+$base))
	$left.AddLine([int](190*$m+$base), [int](735*$m+$base), [int](190*$m+$base), [int](735*$m+$base))
	$left.AddBezier([int](190*$m+$base), [int](735*$m+$base), [int](300*$m+$base), [int](680*$m+$base), [int](425*$m+$base), [int](704*$m+$base), [int](512*$m+$base), [int](790*$m+$base))
	$left.CloseFigure()
	$g.FillPath($pageBrush, $left)

	$right = New-Object System.Drawing.Drawing2D.GraphicsPath
	$right.StartFigure()
	$right.AddBezier([int](512*$m+$base), [int](470*$m+$base), [int](604*$m+$base), [int](392*$m+$base), [int](744*$m+$base), [int](402*$m+$base), [int](834*$m+$base), [int](458*$m+$base))
	$right.AddLine([int](834*$m+$base), [int](735*$m+$base), [int](834*$m+$base), [int](735*$m+$base))
	$right.AddBezier([int](834*$m+$base), [int](735*$m+$base), [int](724*$m+$base), [int](680*$m+$base), [int](599*$m+$base), [int](704*$m+$base), [int](512*$m+$base), [int](790*$m+$base))
	$right.CloseFigure()
	$g.FillPath($pageBrush, $right)

	$spine = New-Object System.Drawing.Drawing2D.GraphicsPath
	$spine.StartFigure()
	$spine.AddBezier([int](512*$m+$base), [int](470*$m+$base), [int](488*$m+$base), [int](520*$m+$base), [int](488*$m+$base), [int](718*$m+$base), [int](512*$m+$base), [int](790*$m+$base))
	$spine.AddBezier([int](512*$m+$base), [int](790*$m+$base), [int](536*$m+$base), [int](718*$m+$base), [int](536*$m+$base), [int](520*$m+$base), [int](512*$m+$base), [int](470*$m+$base))
	$spine.CloseFigure()
	$g.FillPath($spineBrush, $spine)

	$pen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255,185,172,234), [int](18*$m))
	$pen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
	$pen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
	$g.DrawBezier($pen,[int](250*$m+$base),[int](520*$m+$base),[int](330*$m+$base),[int](505*$m+$base),[int](410*$m+$base),[int](525*$m+$base),[int](455*$m+$base),[int](560*$m+$base))
	$g.DrawBezier($pen,[int](250*$m+$base),[int](584*$m+$base),[int](330*$m+$base),[int](569*$m+$base),[int](398*$m+$base),[int](588*$m+$base),[int](449*$m+$base),[int](618*$m+$base))
	$g.DrawBezier($pen,[int](250*$m+$base),[int](648*$m+$base),[int](320*$m+$base),[int](635*$m+$base),[int](382*$m+$base),[int](650*$m+$base),[int](430*$m+$base),[int](676*$m+$base))
	$g.DrawBezier($pen,[int](774*$m+$base),[int](520*$m+$base),[int](694*$m+$base),[int](505*$m+$base),[int](614*$m+$base),[int](525*$m+$base),[int](569*$m+$base),[int](560*$m+$base))
	$g.DrawBezier($pen,[int](774*$m+$base),[int](584*$m+$base),[int](694*$m+$base),[int](569*$m+$base),[int](626*$m+$base),[int](588*$m+$base),[int](575*$m+$base),[int](618*$m+$base))
	$pen.Dispose()

	$spark = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255,255,209,102))

	$sparkPath = New-Object System.Drawing.Drawing2D.GraphicsPath
	$sparkPath.StartFigure()
	$sparkPath.AddBezier([int](708*$m+$base),[int](218*$m+$base),[int](708*$m+$base),[int](260*$m+$base),[int](748*$m+$base),[int](297*$m+$base),[int](787*$m+$base),[int](297*$m+$base))
	$sparkPath.AddBezier([int](787*$m+$base),[int](297*$m+$base),[int](748*$m+$base),[int](297*$m+$base),[int](708*$m+$base),[int](334*$m+$base),[int](708*$m+$base),[int](376*$m+$base))
	$sparkPath.AddBezier([int](708*$m+$base),[int](376*$m+$base),[int](708*$m+$base),[int](334*$m+$base),[int](668*$m+$base),[int](297*$m+$base),[int](629*$m+$base),[int](297*$m+$base))
	$sparkPath.AddBezier([int](629*$m+$base),[int](297*$m+$base),[int](668*$m+$base),[int](297*$m+$base),[int](708*$m+$base),[int](260*$m+$base),[int](708*$m+$base),[int](218*$m+$base))
	$sparkPath.CloseFigure()
	$g.FillPath($spark, $sparkPath)
	$sparkPath.Dispose()

	$smallSpark = New-Object System.Drawing.Drawing2D.GraphicsPath
	$smallSpark.StartFigure()
	$smallSpark.AddBezier([int](798*$m+$base),[int](176*$m+$base),[int](798*$m+$base),[int](198*$m+$base),[int](816*$m+$base),[int](218*$m+$base),[int](838*$m+$base),[int](218*$m+$base))
	$smallSpark.AddBezier([int](838*$m+$base),[int](218*$m+$base),[int](816*$m+$base),[int](218*$m+$base),[int](798*$m+$base),[int](238*$m+$base),[int](798*$m+$base),[int](260*$m+$base))
	$smallSpark.AddBezier([int](798*$m+$base),[int](260*$m+$base),[int](798*$m+$base),[int](238*$m+$base),[int](780*$m+$base),[int](218*$m+$base),[int](758*$m+$base),[int](218*$m+$base))
	$smallSpark.AddBezier([int](758*$m+$base),[int](218*$m+$base),[int](780*$m+$base),[int](218*$m+$base),[int](798*$m+$base),[int](198*$m+$base),[int](798*$m+$base),[int](176*$m+$base))
	$smallSpark.CloseFigure()
	$g.FillPath($spark, $smallSpark)
	$smallSpark.Dispose()
	$spark.Dispose()

	$left.Dispose(); $right.Dispose(); $spine.Dispose(); $pageBrush.Dispose(); $spineBrush.Dispose()
}

function Draw-AdaptiveForeground([int]$size) {
	$ctx = New-Graphics $size
	$g = $ctx.Graphics
	Draw-ForegroundAt $g $size 0.70
	$g.Dispose()
	return $ctx.Bitmap
}

$master = Draw-Legacy $masterSize
$master.Save((Join-Path $resourceRoot 'kiary-appicon-1024.png'), [System.Drawing.Imaging.ImageFormat]::Png)
$master.Dispose()

$dimensions = @{
	'mipmap-mdpi'=48
	'mipmap-hdpi'=72
	'mipmap-xhdpi'=96
	'mipmap-xxhdpi'=144
	'mipmap-xxxhdpi'=192
}

foreach ($entry in $dimensions.GetEnumerator()) {
	$dir = Join-Path $resourceRoot $entry.Key
	New-Item -ItemType Directory -Force -Path $dir | Out-Null

	$legacy = Draw-Legacy ([int]$entry.Value)
	$legacy.Save((Join-Path $dir 'appicon.png'), [System.Drawing.Imaging.ImageFormat]::Png)
	$legacy.Dispose()

	$bgSize = [int]([double]$entry.Value * 2.25)
	$bgCtx = New-Graphics $bgSize
	Draw-Background $bgCtx.Graphics $bgSize
	$bgCtx.Graphics.Dispose()
	$bgCtx.Bitmap.Save((Join-Path $dir 'appicon_background.png'), [System.Drawing.Imaging.ImageFormat]::Png)
	$bgCtx.Bitmap.Dispose()

	$fgCtx = New-Graphics $bgSize
	Draw-ForegroundAt $fgCtx.Graphics $bgSize 0.70
	$fgCtx.Graphics.Dispose()
	$fgCtx.Bitmap.Save((Join-Path $dir 'appicon_foreground.png'), [System.Drawing.Imaging.ImageFormat]::Png)
	$fgCtx.Bitmap.Dispose()
}

Write-Output 'Kiary icons generated'
