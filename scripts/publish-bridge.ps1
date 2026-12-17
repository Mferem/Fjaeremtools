# Bygger bro-EXE-en og kopierer den til %LOCALAPPDATA%\Fjaeremtools\bridge.
# Lukk Claude Desktop først: den holder EXE-en åpen mens den kjører.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$target = Join-Path $env:LOCALAPPDATA 'Fjaeremtools\bridge'

dotnet publish (Join-Path $root 'src\Fjaeremtools.Bridge') -p:PublishProfile=win-x64
New-Item -ItemType Directory -Force -Path $target | Out-Null
Copy-Item (Join-Path $root 'artifacts\bridge\Fjaeremtools.Bridge.exe') $target -Force

$exe = Join-Path $target 'Fjaeremtools.Bridge.exe'
Write-Host ""
Write-Host "Broen ligger her: $exe"
Write-Host "Test uten Claude:  & '$exe' --status"
