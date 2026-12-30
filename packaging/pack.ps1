$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
Add-Type -AssemblyName System.IO.Compression.FileSystem
$version = ([xml](Get-Content RosTrafficMonitor.csproj -Raw)).Project.PropertyGroup.Version
$output = Join-Path $PWD "out\$version"
$folder = (Resolve-Path "$output\RosTrafficMonitor").Path
$zip = Join-Path $PWD "out\$version\RosTrafficMonitor-win-x64.zip"
if (Test-Path $zip) { throw 'Use an empty output directory for each release.' }
Copy-Item README.md,PRIVACY.md -Destination $folder
$docs=New-Item -ItemType Directory -Force -Path (Join-Path $folder 'docs')
Copy-Item docs/THIRD-PARTY.md,docs/PLAN.md -Destination $docs.FullName
$licenses = New-Item -ItemType Directory -Force -Path (Join-Path $folder 'licenses')
Copy-Item docs/*-LICENSE.txt -Destination $licenses.FullName
$cache = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path $HOME '.nuget\packages' }
$lock = Get-Content packages.lock.json -Raw | ConvertFrom-Json
foreach ($target in $lock.dependencies.PSObject.Properties) {
    foreach ($package in $target.Value.PSObject.Properties) {
        $base = Join-Path (Join-Path $cache $package.Name) $package.Value.resolved
        if (Test-Path $base) {
            Get-ChildItem -LiteralPath $base -File | Where-Object { $_.Name -match '^(LICENSE|NOTICE|THIRD-PARTY-NOTICES)' } | ForEach-Object {
                Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $licenses.FullName ($package.Name + '-' + $_.Name))
            }
        }
    }
}
$compiler = @(
    $env:ISCC
    "$PWD\work\inno\ISCC.exe"
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
    "$([Environment]::GetFolderPath('ProgramFilesX86'))\Inno Setup 6\ISCC.exe"
    (Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source
) | Where-Object { $_ -and (Test-Path -LiteralPath $_ -PathType Leaf) } | Select-Object -First 1
if (!$compiler) { throw 'Install Inno Setup 6.7 or set ISCC to the compiler path.' }
if (Test-Path "$folder\Uninstall.exe") { throw 'Publish to a clean directory without the old uninstaller.' }
& $compiler /Q "/DVersion=$version" packaging\RosTrafficMonitor.iss
if ($LASTEXITCODE) { throw 'Inno Setup compilation failed' }
[System.IO.Compression.ZipFile]::CreateFromDirectory($folder,$zip)
Get-FileHash "$output\RosTrafficMonitor-Setup.exe",$zip | ForEach-Object { $_.Hash + '  ' + (Split-Path $_.Path -Leaf) } | Set-Content "$output\SHA256SUMS.txt" -Encoding Ascii