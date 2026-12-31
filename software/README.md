# Control and firmware

Run the commands below in PowerShell 7 from this `software` directory on 64-bit Windows. Use the .NET 10 SDK to build the desktop app and the .NET 10 Desktop Runtime to run a published copy.

## Control for Windows

```powershell
dotnet publish Control432 -c Release -o App432
& '.\App432\OMMMOM Control.exe'
```

Keep the output folder together. Use **Thumb buttons** to change an assignment, **Macros** for sequences and **Performance** for sensitivity. **Save to mouse** persists the current settings.

[Control432](Control432) contains the WPF source, the mouse model and two unpaired UF2 resources. The Device pairing workflow creates a fresh matched pair. Save both exports outside the checkout and keep them private. The bundled templates have empty key fields. Do not flash them directly.

**Version detail** — Control 4.32 names its exports TX 4.7.4 and RX 4.5. The separate transmitter source here is 4.7.5. Building it does not update the embedded templates. The receiver with a drive is a separate build too.

## Tests

Install Python 3 and MSYS2 UCRT64 GCC in `C:\msys64`. After publishing Control, run the following from this directory.

```powershell
.\Check.ps1
```

Control's self-check renders sample screens and writes synthetic profiles for the C tests. The tests cover profile transfers, interrupted saves, wake and sleep, wheel mappings, battery state and receiver dispatch. They simulate hardware. The ignored test424 folder also contains a randomly generated test pair, so keep it local.

## Firmware

Both [TX](tx475) and the [drive receiver](Nano432/rx) target `promicro_nrf52840/nrf52840/uf2`. Their build scripts expect nRF Connect SDK 3.1.1 at `C:\ncs\v3.1.1` and toolchain `C:\ncs\toolchains\c1a76fddb2`. Adjust the paths in both scripts for your installation. The scripts stage a copy in a temporary directory without spaces.

Build the transmitter in its own shell process to isolate the SDK environment.

```powershell
pwsh -NoProfile -File .\tx475\Build.ps1
```

For the receiver, publish Control first as shown above. Then build the compact app, generate the read-only drive contents and compile the receiver in that order.

```powershell
Push-Location Nano432
try {
    .\generate.ps1
    python volume.py
    if ($LASTEXITCODE) { throw 'Drive generation failed' }
    pwsh -NoProfile -File .\rx\Build.ps1
} finally {
    Pop-Location
}
```

Each firmware build produces a local `template.uf2`. No step flashes a device. The compact app is generated from Control432, with an additional decoder in [Unpack.cs](Nano432/Control/Unpack.cs). Make shared UI changes in Control432 because generation overwrites the copied files.
