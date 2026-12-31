$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$tc='C:/ncs/toolchains/c1a76fddb2'
foreach ($entry in (Get-Content "$tc/environment.json" -Raw | ConvertFrom-Json).env_vars) {
    $value=if ($entry.type -eq 'relative_paths') { ($entry.values | ForEach-Object { "$tc/$_" }) -join ';' } else { $entry.value }
    if ($entry.key -eq 'PATH') { $value += ";$env:PATH" }
    Set-Item "Env:$($entry.key)" $value
}
$env:ZEPHYR_BASE='C:/ncs/v3.1.1/zephyr'
$env:ZEPHYR_USER_CACHE_DIR="$PSScriptRoot/.cache"
$env:PYTHONNOUSERSITE='1'
# Zephyr 4.1 devicetree preprocessing breaks on spaces in the source path.
$src=(New-Item -ItemType Directory -Path (Join-Path $env:TEMP ("thumb_"+[guid]::NewGuid().ToString("N")))).FullName
Write-Output "Staging $src"
Copy-Item -LiteralPath 'src','Kconfig','prj.conf','app.overlay','CMakeLists.txt' -Destination $src -Recurse
Set-Location C:/ncs/v3.1.1
python -m west build --no-sysbuild -b promicro_nrf52840/nrf52840/uf2 -d "$src/build" "$src" -- "-DUSER_CACHE_DIR=$src/.cache"
if ($LASTEXITCODE) { throw 'Build failed' }
Copy-Item -LiteralPath "$src/build/zephyr/zephyr.uf2" -Destination "$PSScriptRoot/template.uf2"











