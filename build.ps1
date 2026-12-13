[CmdletBinding()]
param([switch] $Test, [switch] $DesktopTest, [switch] $Stage)

$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (-not (Test-Path -LiteralPath $framework)) { $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319' }
$compiler = Join-Path $framework 'csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { throw 'Install .NET Framework 4.8 to build SnapKey.' }

function New-SnapKeyIcon([string]$Path) {
    Add-Type -AssemblyName System.Drawing
    $file = [System.IO.BinaryWriter]::new([System.IO.File]::Create($Path))
    try {
        $sizes = @(16, 24, 32, 48, 64, 128)
        $file.Write([uint16]0)
        $file.Write([uint16]1)
        $file.Write([uint16]$sizes.Count)
        $offset = 6 + 16 * $sizes.Count
        $images = [System.Collections.Generic.List[byte[]]]::new()
        foreach ($size in $sizes) {
            $bmp = [System.Drawing.Bitmap]::new($size,$size)
            $g = [System.Drawing.Graphics]::FromImage($bmp)
            $memory = [System.IO.MemoryStream]::new()
            $bg = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(40,94,223))
            $tile = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(164,195,255))
            try {
                $g.SmoothingMode = 'AntiAlias'
                $g.ScaleTransform($size/64.0, $size/64.0)
                $g.FillRectangle($bg,16,0,32,64)
                $g.FillRectangle($bg,0,16,64,32)
                foreach ($x in 0,32) { foreach ($y in 0,32) { $g.FillEllipse($bg,$x,$y,32,32) } }
                $g.FillRectangle([System.Drawing.Brushes]::White,12,12,18,18)
                $g.FillRectangle($tile,34,12,18,18)
                $g.FillRectangle($tile,12,34,18,18)
                $g.FillRectangle($tile,34,34,18,18)
                $bmp.Save($memory, [System.Drawing.Imaging.ImageFormat]::Png)
                $bytes = $memory.ToArray()
                $images.Add($bytes)
                $file.Write([byte]$size)
                $file.Write([byte]$size)
                $file.Write([uint16]0)
                $file.Write([uint16]1)
                $file.Write([uint16]32)
                $file.Write([int]$bytes.Length)
                $file.Write([int]$offset)
                $offset += $bytes.Length
            } finally {
                $bg.Dispose()
                $tile.Dispose()
                $g.Dispose()
                $bmp.Dispose()
                $memory.Dispose()
            }
        }
        foreach ($bytes in $images) { $file.Write([byte[]]$bytes) }
    } finally { $file.Dispose() }
}

Push-Location -LiteralPath $PSScriptRoot
try {
    [void][IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot 'bin'))
    [void][IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot 'obj'))
    New-SnapKeyIcon (Join-Path $PSScriptRoot 'obj\SnapKey.ico')
    $common = @('/nologo', '/codepage:65001', '/optimize+', '/platform:anycpu', '/warn:4',
        '/win32manifest:src\app.manifest', '/win32icon:obj\SnapKey.ico',
        '/resource:src\Main.xaml,SnapKey.Main.xaml', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll',
        '/r:System.Xaml.dll', "/r:$framework\WPF\PresentationFramework.dll",
        "/r:$framework\WPF\WindowsBase.dll", "/r:$framework\WPF\PresentationCore.dll")
    $files = @(Get-ChildItem -Path '.\src\*.cs' -File | ForEach-Object { $_.FullName })
    $output = if ($Stage) { 'obj\SnapKey-v0.2.0.exe' } else { 'bin\SnapKey-v0.2.0.exe' }
    & $compiler @common '/target:winexe' "/out:$output" @files
    if ($LASTEXITCODE -ne 0) { throw 'SnapKey build failed.' }
    Write-Output "Built $PSScriptRoot\$output"
    if ($Test -or $DesktopTest) {
        & $compiler @common '/target:exe' '/out:obj\Tests.exe' '/main:SnapKey.Tests' @files 'tests\Tests.cs'
        if ($LASTEXITCODE -ne 0) { throw 'Test build failed.' }
        if ($DesktopTest) { & '.\obj\Tests.exe' '--desktop' } else { & '.\obj\Tests.exe' }
        if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
    }
} finally {
    Pop-Location
}
