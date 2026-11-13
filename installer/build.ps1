param([switch]$SelfContained)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$iscc = "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
if (-not (Test-Path $iscc)) { $iscc = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" }
if (-not (Test-Path $iscc)) { throw 'Inno Setup 6 not found.' }

$version = ([xml](Get-Content "$root\AppKeys.csproj")).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1

$folder = if ($SelfContained) { 'app-selfcontained' } else { 'app' }
$suffix = if ($SelfContained) { '-selfcontained' } else { '' }

Remove-Item "$root\publish\$folder" -Recurse -Force -ErrorAction SilentlyContinue
dotnet publish "$root\AppKeys.csproj" -c Release -r win-x64 --self-contained $SelfContained.IsPresent -o "$root\publish\$folder"
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed.' }

$isccArgs = @("/DAppVersion=$version")
if ($SelfContained) { $isccArgs += '/DSelfContained' }
$isccArgs += "$PSScriptRoot\AppKeys.iss"
& $iscc $isccArgs
if ($LASTEXITCODE -ne 0) { throw 'ISCC failed.' }
Write-Host "Built $root\publish\AppKeys-Setup-$version$suffix.exe"
