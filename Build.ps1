param([string]$Destination = (Join-Path $PSScriptRoot 'artifacts/package'))
$ErrorActionPreference = 'Stop'
$engine = Join-Path $PSScriptRoot '../KifuwarabeMahjongBakelite/KifuwarabeMahjongBakelite.csproj'
$gui = Join-Path $PSScriptRoot 'OasisMahjong.csproj'
$Destination = [IO.Path]::GetFullPath($Destination)
dotnet publish $engine -c Release -o (Join-Path $Destination 'engines/Bakelite') -p:NuGetAudit=false --disable-build-servers
if ($LASTEXITCODE) { throw 'Bakelite build failed' }
dotnet publish $gui -c Release -o $Destination -p:NuGetAudit=false --disable-build-servers
if ($LASTEXITCODE) { throw 'OasisMahjong build failed' }

Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'LICENSE'), (Join-Path $PSScriptRoot 'README.md'), (Join-Path $PSScriptRoot 'THIRD-PARTY-NOTICES.md') -Destination $Destination
New-Item -ItemType Directory -Force (Join-Path $Destination 'licenses') | Out-Null
Copy-Item -Path (Join-Path $PSScriptRoot 'licenses/*.txt') -Destination (Join-Path $Destination 'licenses') -Force
