#!/usr/bin/env pwsh
param(
    [ValidateSet('Publish', 'Package', 'All')]$Stage = 'All',
    [ValidateSet('x64', 'arm64')]$Arch = 'x64'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

Set-Location (Join-Path $PSScriptRoot '..')

if ($Stage -ne 'Package') {
    dotnet publish CalcClassic.csproj -c Release -r win-$Arch -p:DebugType=None -p:DebugSymbols=false
    if ($LASTEXITCODE -ne 0) { throw 'Windows publish failed.' }
    if ($Stage -eq 'Publish') { return }
}

$version = dotnet msbuild CalcClassic.csproj -nologo -getProperty:Version
if ($LASTEXITCODE -ne 0) { throw 'Could not read the app version.' }

New-Item -ItemType Directory -Force -Path dist | Out-Null
$archive = "dist/CalcClassic-$version-Windows-$Arch.zip"
Compress-Archive -Path "bin/Release/net10.0/win-$Arch/publish/*" -DestinationPath $archive -Force
Write-Host "Created $archive"
