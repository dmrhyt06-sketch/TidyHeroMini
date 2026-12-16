// armchair — 1.25 x 1.0 x 1.0. Matches the sofa, back at +Y.
include <../lib/rounded.scad>
part = "all";

W = 1.25; D = 1.0; armW = 0.24; legH = 0.08;
seatW = W - 2 * armW;

P("fabric") {
    translate([0, 0, legH]) soft(W - 0.04, D, 0.27, 0.06, 0.04);
    for (s = [-1, 1]) translate([s * (W / 2 - armW / 2), 0, legH]) soft(armW, D, 0.62, 0.09, 0.09);
    translate([0, D / 2 - 0.13, legH]) soft(W - 0.08, 0.26, 1.0 - legH, 0.09, 0.09);
    translate([0, -0.08, 0.32]) soft(seatW - 0.02, 0.82, 0.13, 0.06, 0.05);
    translate([0, 0.27, 0.44]) soft(seatW - 0.04, 0.2, 0.44, 0.07, 0.08);
}
P("wood") for (x = [-1, 1], y = [-1, 1])
    translate([x * (W / 2 - 0.1), y * (D / 2 - 0.1), 0]) cylinder(r1 = 0.03, r2 = 0.04, h = legH + 0.01, $fn = 16);
