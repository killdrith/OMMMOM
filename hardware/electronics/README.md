# Electronics

Start with [Wiring.txt](Wiring.txt) for the assembled E-TH board. The individual board notes record earlier development and may refer to other revisions or fixtures.

| Board | Files and purpose |
| --- | --- |
| [Motherboard E-TH](1%20Motherboard%20E-TH) | [Pin coordinates](1%20Motherboard%20E-TH/Pin%20map.csv), [connections](1%20Motherboard%20E-TH/Connections.csv), KiCad layout and [historical fit review](1%20Motherboard%20E-TH/Review.md) |
| [Main clicks B](2%20Main%20clicks%20B) | Left and right switches, schematic and board |
| [Encoder D](3%20Encoder%20D) | Wheel rotation, PCB and copper-up drawing |
| [Middle click C](4%20Middle%20click%20C) | 7 mm dome, placement and harness notes |
| [Thumb keypad C](5%20Thumb%20keypad%20C) | PCA9555D, nine domes, [assembly drawing](5%20Thumb%20keypad%20C/Milled/Rev%20C%20assembly%20diagram.svg) and [parts notes](5%20Thumb%20keypad%20C/Milled/Build%20and%20wire.txt) |

## E-TH to Rev C keypad

Use this order for J6 on the motherboard to J1 on the keypad. The Rev B motherboard mapping in older fabrication notes does not apply.

| Pin | 1 | 2 | 3 | 4 | 5 |
| --- | --- | --- | --- | --- | --- |
| Signal | GND | SCL | SDA | 3.3 V | INT |

The prototype had an open SCL trace. Its jumper was a repair specific to that unit. With USB and battery disconnected, use the [continuity drawing](5%20Thumb%20keypad%20C/Keypad%20continuity%20-%20Rev%20C.png) to check your board first.

**Check J7 polarity before plugging in a battery.** The original plug was repinned. Use the Pro Micro's own USB connector for diagnostics.

The fabrication folders contain reference layouts and setup notes. Machine-specific jobs and the original design automation are omitted. Check board orientation, connector fit and cutter settings against your own setup.
