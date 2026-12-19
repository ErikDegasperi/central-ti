# Gera o icone do executavel do app (src\CentralTI.Desktop\Recursos\centralti.ico) com o mesmo desenho que o app usa
# na bandeja e nas janelas (Windows\Icones.cs): circulo azul #1F5FBF com "TI" em branco. So ASCII (PowerShell 5.1).
# Uso: powershell -NoProfile -ExecutionPolicy Bypass -File deploy\ferramentas\gerar-icone.ps1
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$destino = Join-Path $PSScriptRoot '..\..\src\CentralTI.Desktop\Recursos\centralti.ico'
$tamanhos = 16, 24, 32, 48, 64, 128, 256
$imagens = foreach ($t in $tamanhos) {
    $bmp = New-Object System.Drawing.Bitmap($t, $t)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.TextRenderingHint = 'AntiAliasGridFit'
    $g.Clear([System.Drawing.Color]::Transparent)
    $azul = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(0x1F, 0x5F, 0xBF))
    $g.FillEllipse($azul, 0.5, 0.5, $t - 1, $t - 1)
    $fonte = New-Object System.Drawing.Font('Segoe UI', [single]($t * 0.44), [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
    $formato = New-Object System.Drawing.StringFormat
    $formato.Alignment = 'Center'
    $formato.LineAlignment = 'Center'
    $g.DrawString('TI', $fonte, [System.Drawing.Brushes]::White, (New-Object System.Drawing.RectangleF(0, ($t / 32), $t, $t)), $formato)
    $g.Dispose(); $azul.Dispose(); $fonte.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    , $ms.ToArray()
}
# Arquivo .ico com as imagens em PNG (aceito pelo Windows desde o Vista)
$saida = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter($saida)
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$tamanhos.Count)
$deslocamento = 6 + 16 * $tamanhos.Count
for ($i = 0; $i -lt $tamanhos.Count; $i++) {
    $t = $tamanhos[$i]
    $lado = if ($t -ge 256) { 0 } else { $t }
    $w.Write([byte]$lado); $w.Write([byte]$lado); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$imagens[$i].Length); $w.Write([uint32]$deslocamento)
    $deslocamento += $imagens[$i].Length
}
foreach ($img in $imagens) { $w.Write($img) }
$w.Flush()
[IO.File]::WriteAllBytes([IO.Path]::GetFullPath($destino), $saida.ToArray())
"icone gerado: $([IO.Path]::GetFullPath($destino)) ($($saida.Length) bytes)"
