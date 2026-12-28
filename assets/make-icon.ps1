# Draws icon.png and icon.ico: a terminal prompt on a rounded square.
Add-Type -AssemblyName System.Drawing
function New-IconPng([int]$n) {
  $b = New-Object Drawing.Bitmap $n,$n; $g = [Drawing.Graphics]::FromImage($b); $g.SmoothingMode = 'AntiAlias'; $u = $n/64.0
  $p = New-Object Drawing.Drawing2D.GraphicsPath; $d = [single](28*$u); $a = [single](2*$u); $e = [single](34*$u)
  $p.AddArc($a,$a,$d,$d,180,90); $p.AddArc($e,$a,$d,$d,270,90); $p.AddArc($e,$e,$d,$d,0,90); $p.AddArc($a,$e,$d,$d,90,90); $p.CloseFigure()
  $r = New-Object Drawing.RectangleF 0,0,$n,$n
  $g.FillPath((New-Object Drawing.Drawing2D.LinearGradientBrush $r,([Drawing.Color]::FromArgb(105,118,255)),([Drawing.Color]::FromArgb(62,70,190)),([single]60)),$p)
  $pen = New-Object Drawing.Pen ([Drawing.Color]::White),([single](6*$u)); $pen.StartCap = 'Round'; $pen.EndCap = 'Round'; $pen.LineJoin = 'Round'
  $g.DrawLines($pen,[Drawing.PointF[]]@((New-Object Drawing.PointF (18*$u),(21*$u)),(New-Object Drawing.PointF (29*$u),(32*$u)),(New-Object Drawing.PointF (18*$u),(43*$u))))
  $g.DrawLine($pen,[single](35*$u),[single](43*$u),[single](47*$u),[single](43*$u))
  $m = New-Object IO.MemoryStream; $b.Save($m,[Drawing.Imaging.ImageFormat]::Png); ,$m.ToArray()
}
$sizes = 16,20,24,32,40,48,64,128,256
$pngs = foreach ($n in $sizes) { ,(New-IconPng $n) }
[IO.File]::WriteAllBytes("$PSScriptRoot\icon.png", $pngs[-1])
$w = New-Object IO.BinaryWriter ([IO.File]::Create("$PSScriptRoot\icon.ico"))
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count); $o = 6+16*$sizes.Count
for ($i=0;$i -lt $sizes.Count;$i++) { $s=[byte]($sizes[$i] % 256); $w.Write($s);$w.Write($s);$w.Write([uint16]0);$w.Write([uint16]1);$w.Write([uint16]32);$w.Write([uint32]$pngs[$i].Length);$w.Write([uint32]$o); $o+=$pngs[$i].Length }
foreach ($x in $pngs) { $w.Write([byte[]]$x) }; $w.Close()
