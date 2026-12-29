$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
Add-Type -AssemblyName System.IO.Compression.FileSystem
$folder = (Resolve-Path .\out\0.12.1\RosTrafficMonitor).Path
$zip = Join-Path $PWD 'out\0.12.1\RosTrafficMonitor-win-x64.zip'
if (Test-Path $zip) { throw 'Use an empty output directory for each release.' }
Copy-Item README.md,THIRD-PARTY.md -Destination $folder
$licenses = New-Item -ItemType Directory -Force -Path (Join-Path $folder 'licenses')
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
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$manifest = Join-Path (Split-Path $folder -Parent) 'files.txt'
Get-ChildItem -LiteralPath $folder -File -Recurse | Where-Object { $_.FullName -ne (Join-Path $folder 'Uninstall.exe') } | ForEach-Object {
    $_.FullName.Substring($folder.Length + 1)
} | Set-Content -LiteralPath $manifest -Encoding UTF8
& $compiler /nologo /target:winexe /platform:x64 /codepage:65001 /optimize+ /win32icon:logo.ico "/out:$folder\Uninstall.exe" "/resource:$manifest,Files" packaging\Uninstall.cs.source
if ($LASTEXITCODE -ne 0) { throw 'Uninstaller compiler failed' }
[System.IO.Compression.ZipFile]::CreateFromDirectory($folder,$zip)
& $compiler /nologo /target:winexe /platform:x64 /codepage:65001 /optimize+ /win32icon:logo.ico /out:out\0.12.1\RosTrafficMonitor-Setup.exe /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /resource:out\0.12.1\RosTrafficMonitor-win-x64.zip,Payload packaging\Setup.cs.source
if ($LASTEXITCODE -ne 0) { throw 'Compiler failed' }
Get-FileHash out\0.12.1\RosTrafficMonitor-Setup.exe,$zip | ForEach-Object { $_.Hash + '  ' + (Split-Path $_.Path -Leaf) } | Set-Content out\0.12.1\SHA256SUMS.txt -Encoding Ascii

