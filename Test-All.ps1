param([string]$GeoArchive,[string]$Executable)
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
if(!$GeoArchive -and (Test-Path "$root/test.zip")){$GeoArchive="$root/test.zip"}
if($GeoArchive){$GeoArchive=(Resolve-Path -LiteralPath $GeoArchive).Path}
$logDir=Join-Path $root 'work/checks'
[void](New-Item -ItemType Directory -Force $logDir)
$summary=Join-Path $logDir 'summary.txt'
$exe=Join-Path $root 'bin/Release/net10.0-windows10.0.19041.0/win-x64/RosTrafficMonitor.exe'
Push-Location $root
try {
    if($Executable){
        $exe=(Resolve-Path -LiteralPath $Executable).Path
    }else{
    dotnet build -c Release -p:RestoreLockedMode=true -p:SelfContained=true *> "$logDir/build.log"
    if($LASTEXITCODE){throw "Ошибка сборки, подробности в $logDir/build.log"}
    }
    Set-Location $logDir
    if(Test-Path $summary){Remove-Item -LiteralPath $summary}
    if($GeoArchive){Copy-Item -LiteralPath $GeoArchive -Destination 'test.zip' -Force}
    $process=Start-Process -FilePath $exe -WorkingDirectory $logDir -ArgumentList '--test' -WindowStyle Hidden -Wait -PassThru
    if(!(Test-Path $summary)){throw 'Тесты завершились без сводки'}
    $line=Get-Content $summary -Raw -Encoding utf8
    if(!(Test-Path test.zip)){$line+=' (без 3 проверок GeoIP)'}
    Write-Output $line
    exit $process.ExitCode
} finally {Pop-Location}
