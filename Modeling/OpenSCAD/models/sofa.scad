// sofa — 3.9 x 1.0 x 1.3. 3-seat sofa, back at +Y, arms at +-X, seat cushion top at 0.45.
include <../lib/rounded.scad>
part = "all";

W = 3.9; D = 1.3; armW = 0.3; legH = 0.08;
seatW = (W - 2 * armW) / 3;

P("fabricTeal") {
    translate([0, 0, legH]) soft(W - 0.04, D, 0.27, 0.06, 0.04);                       // base 0.08..0.35
    for (s = [-1, 1]) translate([s * (W / 2 - armW / 2), 0, legH]) soft(armW, D, 0.62, 0.1, 0.1); // arms to 0.70
    translate([0, D / 2 - 0.15, legH]) soft(W - 0.1, 0.3, 1.0 - legH, 0.1, 0.1);         // back to 1.0
    for (i = [-1 : 1]) {
        translate([i * seatW, -0.1, 0.32]) soft(seatW - 0.02, 1.08, 0.13, 0.06, 0.05);    // seat cushions top 0.45
        translate([i * seatW, 0.4, 0.44]) soft(seatW - 0.04, 0.22, 0.46, 0.07, 0.08);     // back cushions
    }
}
P("wood") for (x = [-1, 1], y = [-1, 1])
    translate([x * (W / 2 - 0.12), y * (D / 2 - 0.12), 0]) cylinder(r1 = 0.03, r2 = 0.04, h = legH + 0.01, $fn = 16);
