[CmdletBinding()]
param(
    [string]$Compiler = 'ISCC.exe',
    [string]$Output = (Join-Path $PSScriptRoot '..\publish\installer'),
    [string]$Source,
    [string]$Runtime = '10.0.16'
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$payload = Join-Path $root ('publish\app-' + [guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Force -Path $Output
$dest = (Resolve-Path $Output).Path
$compilerPath = (Get-Command $Compiler -CommandType Application).Source
& (Join-Path $root 'Get-MiSans.ps1')
$restore = @()
if ($Source) { $restore = @('--source', (Resolve-Path $Source).Path) }
dotnet publish (Join-Path $root 'HaniyaLora.csproj') -c Release -r win-x64 --self-contained true --nologo -o $payload -p:RuntimeFrameworkVersion=$Runtime -p:SatelliteResourceLanguages=zh-Hans -p:DebugType=None -p:UseSharedCompilation=false @restore
if ($LASTEXITCODE) { throw 'dotnet publish failed' }

$packages = (Get-Content (Join-Path $root 'obj\project.assets.json') -Raw | ConvertFrom-Json).project.restore.packagesPath
$core = Join-Path $packages "microsoft.netcore.app.runtime.win-x64\$Runtime"
$desktop = Join-Path $packages "microsoft.windowsdesktop.app.runtime.win-x64\$Runtime"
Copy-Item "$core\LICENSE.TXT" "$payload\DOTNET-LICENSE.txt"
Copy-Item "$core\THIRD-PARTY-NOTICES.TXT" "$payload\DOTNET-NOTICES.txt"
Copy-Item "$desktop\LICENSE" "$payload\WPF-LICENSE.txt"
Copy-Item "$root\GUIDE.md" "$payload\使用说明.md"
& $compilerPath /Q "/DPayload=$payload" "/O$dest" (Join-Path $PSScriptRoot 'HaniyaLora.iss')
if ($LASTEXITCODE) { throw 'Installer compilation failed' }
$file = Get-Item (Join-Path $dest 'HaniyaLora-0.1-win-x64-Setup.exe')
$hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $file.FullName).Hash.ToLowerInvariant()
"$hash  $($file.Name)" | Set-Content -Encoding ASCII -Path (Join-Path $dest 'SHA256SUMS.txt')
Write-Host "Package $($file.FullName)  $hash"
