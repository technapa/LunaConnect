$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$root=Join-Path $PSScriptRoot '..\assets'
$images=@()
foreach ($n in 16,20,24,32,40,48,64,128,256,512) {
  $bitmap=[Drawing.Bitmap]::new($n,$n)
  $g=[Drawing.Graphics]::FromImage($bitmap)
  $g.SmoothingMode='AntiAlias'
  $g.ScaleTransform($n/512,$n/512)
  $path=[Drawing.Drawing2D.GraphicsPath]::new()
  foreach($arc in @(@(0,0,180),@(288,0,270),@(288,288,0),@(0,288,90))) {
    $path.AddArc($arc[0],$arc[1],224,224,$arc[2],90)
  }
  $path.CloseFigure()
  $blue=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#007AFF'))
  $g.FillPath($blue,$path)
  $white=[Drawing.Brushes]::White
  $g.FillEllipse($white,65,66,379,379)
  $g.FillEllipse($blue,160,29,335,335)
  $pen=[Drawing.Pen]::new([Drawing.Color]::White,38)
  foreach ($d in 150,260) { $g.DrawArc($pen,308-$d/2,300-$d/2,$d,$d,222,96) }
  $g.FillEllipse($white,278,266,60,60)
  $stream=[IO.MemoryStream]::new()
  $bitmap.Save($stream,[Drawing.Imaging.ImageFormat]::Png)
  if($n -eq 512){[IO.File]::WriteAllBytes("$root\LunaConnect.png",$stream.ToArray())}
  else { $images+=@{n=$n;data=$stream.ToArray()} }
  $g.Dispose();$path.Dispose();$bitmap.Dispose();$stream.Dispose();$pen.Dispose();$blue.Dispose()
}
$writer=[IO.BinaryWriter]::new([IO.File]::Create("$root\LunaConnect.ico"))
try {
  $writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]$images.Count)
  $offset=6+16*$images.Count
  foreach($im in $images){
    $writer.Write([byte]($im.n%256));$writer.Write([byte]($im.n%256));$writer.Write([uint16]0)
    $writer.Write([uint16]1);$writer.Write([uint16]32)
    $writer.Write([int]$im.data.Length);$writer.Write([int]$offset);$offset+=$im.data.Length
  }
  foreach($im in $images){$writer.Write($im.data)}
} finally {$writer.Dispose()}
