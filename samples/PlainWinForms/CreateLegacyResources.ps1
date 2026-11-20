# Run with Windows PowerShell (CLR 4), not pwsh: the fixture intentionally contains
# the original .NET Framework Bitmap/Icon serialization format.
if ($PSVersionTable.PSEdition -ne 'Desktop') {
    throw 'Generate this fixture with Windows PowerShell on .NET Framework.'
}
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Windows.Forms
$resourcePath = Join-Path $PSScriptRoot 'LegacyImages.resources'
$bitmap = New-Object System.Drawing.Bitmap 2,2
$bitmap.SetPixel(0,0,[System.Drawing.Color]::Red)
$bitmap.SetPixel(1,0,[System.Drawing.Color]::Lime)
$bitmap.SetPixel(0,1,[System.Drawing.Color]::Blue)
$bitmap.SetPixel(1,1,[System.Drawing.Color]::White)
# A tiny test icon, not an asset copied from an application or the OS.
$iconBytes = [Convert]::FromBase64String('AAABAAEAAgIAAAEAIABEAAAAFgAAACgAAAACAAAABAAAAAEAIAAAAAAAEAAAAAAAAAAAAAAAAAAAAAAAAAAAAP//AP8A/wD//wAA//////8AAAAAAAAAAAAAAAA=')
$iconStream = New-Object System.IO.MemoryStream -ArgumentList @(,$iconBytes)
$icon = New-Object System.Drawing.Icon -ArgumentList $iconStream
$writer = New-Object System.Resources.ResourceWriter $resourcePath
$font = New-Object System.Drawing.Font 'Segoe UI',9,([System.Drawing.FontStyle]::Bold)
try {
    $writer.AddResource('Sample.Image', $bitmap)
    $writer.AddResource('Sample.Icon', $icon)
    $writer.AddResource('Message', 'Legacy image resources loaded')
    $writer.AddResource('applyLabel.Text', 'Localized label')
    $writer.AddResource('applyLabel.Location', [System.Drawing.Point]::new(12,110))
    $writer.AddResource('applyLabel.Size', [System.Drawing.Size]::new(210,30))
    $writer.AddResource('applyLabel.Font', $font)
    $writer.AddResource('applyLabel.Padding', [System.Windows.Forms.Padding]::new(1,2,3,4))
    $writer.AddResource('applyLabel.TextAlign', [System.Drawing.ContentAlignment]::MiddleRight)
    $writer.AddResource('Sample.Scale', [System.Drawing.SizeF]::new(7,15))
    $writer.AddResource('Sample.ImeMode', [System.Windows.Forms.ImeMode]::Off)
    $writer.Generate()
} finally {
    $writer.Dispose()
    $bitmap.Dispose()
    $icon.Dispose()
    $iconStream.Dispose()
    $font.Dispose()
}

# Keep unsupported serialized objects in a separate set: ApplyResources enumerates
# the entire selected set, including entries for other controls.
$unsupported = New-Object System.Resources.ResourceWriter (Join-Path $PSScriptRoot 'Unsupported.resources')
try {
    $unsupported.AddResource('Version', [Version]::new(1,2,3,4))
    $unsupported.Generate()
} finally { $unsupported.Dispose() }
