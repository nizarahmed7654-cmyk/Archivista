$ErrorActionPreference = 'Stop'
$assetDir = Join-Path $PSScriptRoot 'My3DApp\Archivista3_Data'
$target = Join-Path $assetDir 'sharedassets0.assets.resS'
$parts = Get-ChildItem -LiteralPath $assetDir -File -Filter 'sharedassets0.assets.resS.part*' | Sort-Object Name
if (-not $parts) { throw "No build chunks found in $assetDir. Run git lfs pull and try again." }
$out = [System.IO.File]::Open($target, [System.IO.FileMode]::Create, [System.IO.FileAccess]::Write, [System.IO.FileShare]::None)
try {
    $buffer = New-Object byte[] (8MB)
    foreach ($part in $parts) {
        $input = [System.IO.File]::OpenRead($part.FullName)
        try {
            while (($read = $input.Read($buffer, 0, $buffer.Length)) -gt 0) {
                $out.Write($buffer, 0, $read)
            }
        }
        finally { $input.Dispose() }
    }
}
finally { $out.Dispose() }
Write-Host "Reassembled $target from $($parts.Count) chunks."
