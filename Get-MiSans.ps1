# Original, unmodified Xiaomi MiSans files. See https://hyperos.mi.com/font/download
[CmdletBinding()]
param(
    [string]$Archive,
    [string]$Destination = (Join-Path $PSScriptRoot 'Fonts')
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$hashes = [ordered]@{
    Regular  = '9C120F0A849BC0AA5048DAAE2A3C0F6EECD828B5B33FCE682A9622833F5FEEA6'
    Medium   = 'B03E98374E971594B0B7A9706D0704241F76E1B88556CDDA79C5039EF8A638D1'
    Semibold = '77C23F31AE124867778344970155A0C8D34A89897DEDAAB81AEEE82FF00A4CE6'
}
$folder = [IO.Directory]::CreateDirectory($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination))
function Test-MiSansFiles {
    foreach ($weight in $hashes.Keys) {
        $path = Join-Path $folder.FullName ("misans_" + $weight.ToLowerInvariant() + ".ttf")
        if (!(Test-Path -LiteralPath $path) -or (Get-FileHash -LiteralPath $path).Hash -ne $hashes[$weight]) { return $false }
    }
    return $true
}
if (Test-MiSansFiles) { Write-Host 'MiSans verified.'; return }
if (!$Archive) {
    Write-Host 'Downloading MiSans from Xiaomi. License: https://hyperos.mi.com/font/download'
    $Archive = Join-Path $PSScriptRoot 'MiSans.zip'
    if (!(Test-Path -LiteralPath $Archive)) {
        $ProgressPreference = 'SilentlyContinue'
        Invoke-WebRequest -UseBasicParsing -Uri 'https://hyperos.mi.com/font-download/MiSans.zip' -OutFile "$Archive.part"
        Move-Item -LiteralPath "$Archive.part" -Destination $Archive
    }
}
$zip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Archive).Path)
try {
    foreach ($weight in $hashes.Keys) {
        $entry = $zip.GetEntry("MiSans/ttf/MiSans-$weight.ttf")
        if (!$entry -or $entry.Length -gt 10000000) { throw "Unexpected MiSans archive for $weight" }
        $sha = [Security.Cryptography.SHA256]::Create()
        $stream = $entry.Open()
        try { $hash = [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','') }
        finally { $stream.Dispose(); $sha.Dispose() }
        if ($hash -ne $hashes[$weight]) { throw "MiSans $weight differs from the pinned release." }
    }
    foreach ($weight in $hashes.Keys) {
        $entry = $zip.GetEntry("MiSans/ttf/MiSans-$weight.ttf")
        $path = Join-Path $folder.FullName ("misans_" + $weight.ToLowerInvariant() + ".ttf")
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $path, $true)
    }
} finally { $zip.Dispose() }
if (!(Test-MiSansFiles)) { throw 'MiSans verification failed.' }
Write-Host "MiSans verified in $folder"
