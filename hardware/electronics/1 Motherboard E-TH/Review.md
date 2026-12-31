# OMMMOM motherboard E-TH | Fit review

**Hold milling until the front connector, shell and harness are verified.** The existing Rev G carriage, H4 shell, thumb PCB, controller firmware and working mouse are unchanged. Use the [routing drawing](Routing%20overview.png) with the [top-view pin coordinates](Pin%20map.csv) and [connections](Connections.csv).

## Perimeter revision

[Compare the profiles](Perimeter%20comparison.png) at the same scale. The comparison shows round holes only. Use the KiCad board for the provisional connector slots. All pad locations, drills, nets, trace coordinates and four posts match D-TH.

- Removed the unused projection above the encoder header. A single sloped shoulder blends into the thumb-side relief. The short recess below J4 clears the older carrier. Filling it straight across caused a collision in that model.
- Rounded the rear mounting corners and tapered the right shoulder. Opened the ground-pin notch on the J5 side to remove the thin outer lip. The spare ground position at (14, 10) has a nominal 1.10 mm radial clearance to the board edge from its centre.
- Smoothed the front arm and nose with tangent arcs. The front connector remains provisional. The two 6.3 × 2.5 mm resistor bodies have 0.30 mm nominal spacing. Verify the lead bends at 10.16 mm pitch.
- KiCad uses true arcs. The STL and mesh checks sample these curves at intervals up to 5 degrees. Front is +Y. The 44 × 80 mm bounding box and 1.4 mm thickness are unchanged. The C-TH baseline in the insertion results is labeled old board.

- The rear USB lead bend now fits inside X −2 to +13, Y −46.5 to −40.5, Z 16.79 to 21.79 mm. The return leg stays between X 10 and 13. The old bend reached Y −51 and hit the shell. This is a space allowance for a short two-wire lead. Check it with a real plug, insulation, strain relief and bend radius.
- Keep all four existing frame seats. Hole diameters are 2.30 mm. Centres from the top, in mm, are (−18.70, −23), (18.70, −23), (−11.65, −7.65), and (14.64, −6.20). PCB underside Z 14.25, top Z 15.65. Front is +Y. KiCad X = 100 + X, Y = 100 − Y.

## Optional physical check now

The following historical check used a flat gauge omitted from this repository. It replaces the old flat 03 gauge on the existing frame. Check 44 × 80 × 1.40 mm. The print has 4 mounts, 19 controller and 9 sensor holes. It omits other component holes. Turn it over from its bed orientation, long arm toward the front and six sensor holes on the left. Unpowered, check that all four posts support it without screw tension, and that the spare forward sensor ground clears the notch. Check the relief against the installed thumb board. Keep the shell off for the full-length gauge. The unmodified nose obstructs insertion. Do not force pins into printed holes or use them to judge socket retention.

## Population and routing

Count each U1 row from the rear USB end toward the antenna. With components up and the nose forward, populate the left R row at 1, 3, 5–10 and the right L row at 1–3, 5–12. Omit both halves of the other seven positions. Controller openings face up on the bare face. Sensor openings face down on copper. Use the tested 1.50 mm drill and check full-row alignment and withdrawal before committing the headers. The coupon passed individual joints and a three-pin controller strip. It did not test full rows or the routed pads.

| Motherboard | Starting at pin 1 |
|---|---|
| J1 | Right, dedicated return to U1.L5 GND, left |
| J2 | Common GND, encoder A, encoder B |
| J3 | Middle, GND |
| J4 | Motion, clock, MOSI, MISO, select, reset |
| J5 | Supply on 1 and 3, GND on 4. Pin 2 clears the notch |
| J6 | GND, SCL, SDA, VCC, interrupt |

J1/J2/J3/J6 assume straight 2.00 mm PH headers on this motherboard. Check cable ends by continuity, including the right-angle daughterboard connections. The dedicated click return joins ground inside the controller. The 4.4 GPIO mapping is retained. No firmware update is needed for the layout.

## Release checks

- [KiCad DRC](DRC.json) checks the board nets, without schematic parity. There are 22 nets, 180 underside segments, no vias, 0.36 mm minimum trace and gap, and 0.35 mm minimum copper-to-edge clearance. At 0.05 mm depth the nominal engraving cut is 0.327 mm, leaving 0.033 mm total width margin. Verify on scrap. Remove isolated copper under the antenna. The drawing is a top view, not a CAM file.
- [Insertion results](Insertion.json) compare both outlines and rear bends. The Rev G path starts with the base shifted +2.03 mm laterally and +0.55 mm toward the nose relative to the shell. Ease the nose offset out from 5.05 to 4.35 mm remaining and the lateral offset over the last 4.9 mm. Sampled 0–60 mm at 0.25 mm intervals. Caps and rocker fit after insertion. The motherboard plugs have conservative vertical access boxes up to Z 31.65. Real wire loops, printed tolerances and connector latch geometry require a bench check. [Static and rocker checks](Mechanical%20checks.json) include 25 rocker poses.
- H4 still intersects the board from 7.25 to 15.25 mm remaining and the port from 0 to 14 mm. A temporary open-bottom relief on a copy cleared this path. Its test bounds X −13.25 to 4, Y 44 to 64, Z −2 to 16.4 are for simulation only. No shell cut is released. Confirm J8 shell, contacts, tabs, insertion depth, external cable clearance and support with the replacement connector. J8 and the two axial 5.1 kΩ parts remain provisional.
- J9 is an isolated charge-only pair to the controller USB plug. J7 assumes an underside SH3 with negative on 1, isolated centre and positive on 3. Verify fit, polarity, third wire, protection, charger and sensor rails before any battery test. The wireless bench test does not verify charging.
