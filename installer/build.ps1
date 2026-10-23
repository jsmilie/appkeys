$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$iscc = "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
if (-not (Test-Path $iscc)) { $iscc = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" }
if (-not (Test-Path $iscc)) { throw 'Inno Setup 6 not found.' }

$version = ([xml](Get-Content "$root\AppKeys.csproj")).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1

Remove-Item "$root\publish\app" -Recurse -Force -ErrorAction SilentlyContinue
dotnet publish "$root\AppKeys.csproj" -c Release -r win-x64 --self-contained false -o "$root\publish\app"
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed.' }

& $iscc "/DAppVersion=$version" "$PSScriptRoot\AppKeys.iss"
if ($LASTEXITCODE -ne 0) { throw 'ISCC failed.' }
Write-Host "Built $root\publish\AppKeys-Setup-$version.exe"
