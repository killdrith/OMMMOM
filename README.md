# OMMMOM · Old Man MMO Mouse

A wireless vertical mouse with nine programmable thumb buttons, a clickable scroll wheel and an adjustable hand strap. The strap lets you move the mouse with a relaxed thumb, so you can reach the keypad without squeezing it to hold on.

<img src="docs/strap-study.png" width="420" alt="Vertical mouse with upper and lower strap anchors and a flat buckle">

*Earlier flat-buckle design study. The [Mk II S print set](hardware/prints) includes a revised USB-C opening and a choice of flat or angled buckles.*

## Start here

| I want to… | Where to go |
| --- | --- |
| Print the mouse or receiver | [Print checklist and fit guide](hardware/prints) |
| Change the shape | [Editable Blender models](hardware/models) |
| Understand the five boards | [Electronics and wiring](hardware/electronics) |
| Configure buttons, macros and DPI | [Build Control 4.32 for Windows](software#control-for-windows) |
| Work on the wireless link | [Firmware builds and tests](software#firmware) |

## How it works

The mouse reads a PAW3395 motion sensor, two main switches, the wheel and a 3 × 3 keypad. A Pro Micro nRF52840 sends input over Nordic ESB to a second controller plugged into the computer. The receiver presents USB HID input and a read-only drive containing a compact version of Control.

Control lets you try a mapping, save it to the mouse and keep different profiles on the PC. The default thumb assignments run from F13 to F21.

![Control showing nine thumb assignments and wheel settings using simulated data](docs/control.png)

## Build status

This is a prototype snapshot. The mechanical files cover Tray S, Shell N, Resin R caps and Receiver A. The angled buckle has had CAD fit checks, and the receiver case still needs a physical fit check against your board. There is no complete purchasing list or end-to-end assembly test for this combination.

Read the [as-built wiring notes](hardware/electronics/Wiring.txt) before connecting power. The prototype used a repinned battery plug. The front USB-C port is for charging only.

## Sharing changes

For a fit report, include the part revision, material, print settings and the measured gap or interference. For a software issue, include the Control, transmitter and receiver versions and steps to reproduce it. Keep paired firmware, profiles and device backups private.

No project-wide license has been selected. Existing third-party notices are preserved, including the [Nordic license](software/Nano432/rx/LICENSE-Nordic.txt).
