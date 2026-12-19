$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationCore,WindowsBase
$assets=Join-Path $PSScriptRoot '../src/Deck.Desktop/Assets'
New-Item -ItemType Directory -Force $assets | Out-Null
$sizes=16,20,24,32,40,48,64,96,128,256
$frames=foreach($size in $sizes){
    $visual=[Windows.Media.DrawingVisual]::new()
    $dc=$visual.RenderOpen()
    $dc.PushTransform([Windows.Media.ScaleTransform]::new($size/128,$size/128))
    $dc.DrawRoundedRectangle([Windows.Media.BrushConverter]::new().ConvertFromString('#12192F'),$null,[Windows.Rect]::new(2,2,124,124),30,30)
    $blade=[Windows.Media.Geometry]::Parse('M 20,60 L 56,24 Q 60,20 60,26 L 60,46 L 46,60 Z')
    foreach($color in '#55F2D3','#67B7FF','#A38BFF','#D1C3FF'){
        $dc.DrawGeometry([Windows.Media.BrushConverter]::new().ConvertFromString($color),$null,$blade)
        $dc.PushTransform([Windows.Media.RotateTransform]::new(90,64,64))
    }
    $dc.DrawGeometry([Windows.Media.Brushes]::White,$null,[Windows.Media.Geometry]::Parse('M64,52 L76,64 64,76 52,64 Z'))
    $dc.Close()
    $bmp=[Windows.Media.Imaging.RenderTargetBitmap]::new($size,$size,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bmp.Render($visual)
    $png=[Windows.Media.Imaging.PngBitmapEncoder]::new()
    $png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
    $stream=[IO.MemoryStream]::new()
    $png.Save($stream)
    [pscustomobject]@{Size=$size;Bytes=$stream.ToArray()}
    $stream.Dispose()
}
[IO.File]::WriteAllBytes((Join-Path $assets 'Nexo.png'),$frames[-1].Bytes)
$writer=[IO.BinaryWriter]::new([IO.File]::Create((Join-Path $assets 'Nexo.ico')))
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$frames.Count)
    $offset=6+16*$frames.Count
    foreach($frame in $frames){
        $n=$frame.Size%256
        $writer.Write([byte[]]@($n,$n,0,0,1,0,32,0))
        $writer.Write([int]$frame.Bytes.Length)
        $writer.Write([int]$offset)
        $offset+=$frame.Bytes.Length
    }
    foreach($frame in $frames){$writer.Write([byte[]]$frame.Bytes)}
}finally{$writer.Dispose()}
