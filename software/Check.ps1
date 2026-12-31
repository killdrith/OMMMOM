$ErrorActionPreference = 'Stop'
$oldPath = $env:Path
Push-Location $PSScriptRoot
try {
    $env:Path = "C:\msys64\ucrt64\bin;$oldPath"
    if (!(Test-Path 'App432/OMMMOM Control.dll')) { throw 'Publish Control to App432 first.' }
    New-Item -ItemType Directory -Force test424 | Out-Null
    Push-Location test424
    try {
        dotnet '../App432/OMMMOM Control.dll' --check
        if ($LASTEXITCODE -or !(Test-Path passed.txt)) { throw 'Control self-check failed' }
    } finally {
        Pop-Location
    }
    python test_wake475.py
    if ($LASTEXITCODE) { throw 'Firmware tests failed' }
} finally {
    $env:Path = $oldPath
    Pop-Location
}
