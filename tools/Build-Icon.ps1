# The same WPF drawing feeds the window, hover panel, README and executable.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore,PresentationFramework,WindowsBase
$root = Split-Path -Parent $PSScriptRoot
$source = Get-Content -LiteralPath (Join-Path $root 'src\SoritgilMark.xaml') -Raw -Encoding UTF8
function New-SoritgilFrame([int] $size) {
    $xaml = $source
    if ($size -le 24) {
        $xaml = $source.Replace('Thickness="5.2"', 'Thickness="6"').Replace('RadiusX="5.5" RadiusY="5.5"', 'RadiusX="6" RadiusY="6"')
    }
    $drawing = [Windows.Markup.XamlReader]::Parse($xaml)
    $visual = [Windows.Media.DrawingVisual]::new()
    $context = $visual.RenderOpen()
    $context.DrawImage($drawing,[Windows.Rect]::new(0,0,$size,$size))
    $context.Close()
    $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new($size,$size,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($visual)
    $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $memory = [IO.MemoryStream]::new()
    try {
        $encoder.Save($memory)
        return ,$memory.ToArray()
    } finally { $memory.Dispose() }
}
$sizes = @(16,20,24,32,40,48,64,96,128,256)
$frames = @{}
$ico = [IO.MemoryStream]::new()
$writer = [IO.BinaryWriter]::new($ico)
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    foreach ($size in $sizes) {
        $frames[$size] = New-SoritgilFrame $size
        $writer.Write([byte]($size % 256))
        $writer.Write([byte]($size % 256))
        $writer.Write([uint16]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([uint32]$frames[$size].Length)
        $writer.Write([uint32]$offset)
        $offset += $frames[$size].Length
    }
    foreach ($size in $sizes) { $writer.Write([byte[]]$frames[$size]) }
    [IO.File]::WriteAllBytes((Join-Path $root 'src\soritgil.ico'),$ico.ToArray())
    [IO.File]::WriteAllBytes((Join-Path $root 'docs\soritgil.png'),$frames[256])
} finally { $writer.Dispose(); $ico.Dispose() }
