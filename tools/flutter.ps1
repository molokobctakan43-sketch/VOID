$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot -Parent)
function Invoke-VoidFlutter {
    & flutter @args
    if ($LASTEXITCODE -ne 0) { throw 'Flutter failed' }
}
Invoke-VoidFlutter --version
if (-not (Test-Path -LiteralPath 'windows') -or -not (Test-Path -LiteralPath 'android')) {
    $tempProject = Join-Path $env:TEMP ('void_platforms_' + [guid]::NewGuid().ToString('N'))
    Invoke-VoidFlutter create --no-pub --project-name void_tracker --platforms=windows,android $tempProject
    foreach ($folder in 'windows','android','.metadata') {
        if (-not (Test-Path -LiteralPath $folder)) {
            Copy-Item -LiteralPath (Join-Path $tempProject $folder) -Destination . -Recurse
        }
    }
}
Invoke-VoidFlutter pub get
& dart format lib test/store_test.dart
if ($LASTEXITCODE -ne 0) { throw 'Dart format failed' }
Invoke-VoidFlutter analyze
Invoke-VoidFlutter test
Invoke-VoidFlutter build windows
Invoke-VoidFlutter build apk --debug