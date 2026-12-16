// credenza — 1.8 x 0.75 x 0.45. Low sideboard: two drawer openings on top (credenza_drawer),
// two closed doors below. Top surface at 0.75. Drawer openings: x centers +-0.44, 0.86 wide,
// bottoms at 0.53, 0.16 high.
include <../lib/rounded.scad>
part = "all";

W = 1.8; D = 0.45; H = 0.75;
P("wood") {
    translate([0, 0, H - 0.04]) soft(W, D + 0.01, 0.04, 0.02, 0.01);                  // top
    for (s = [-1, 1]) translate([s * (W / 2 - 0.015), 0, 0.06]) soft(0.03, D, H - 0.1, 0.006, 0.004);
    translate([0, 0, 0.06]) soft(W - 0.03, D - 0.01, 0.02, 0.004, 0.002);             // bottom board
    translate([0, 0, 0.51]) soft(W - 0.03, D - 0.01, 0.02, 0.004, 0.002);             // drawer floor rail
    translate([0, 0, 0.06]) soft(0.02, D - 0.01, 0.65, 0.004, 0.002);                 // center divider
    translate([0, D / 2 - 0.01, 0.06]) wallbox(W - 0.03, 0.65, 0.02, 0.002, 0);       // back
    // closed doors (lower part)
    for (s = [-1, 1]) translate([s * 0.44, -D / 2 + 0.01, 0.08]) wallbox(0.85, 0.425, 0.02, 0.008, 0.004);
}
P("dark") for (x = [-0.82, 0.82], y = [-0.17, 0.17]) translate([x, y, 0]) cylinder(r1 = 0.012, r2 = 0.018, h = 0.06, $fn = 12); // legs
P("metal") for (s = [-1, 1]) translate([s * 0.06, -D / 2 - 0.01, 0.4]) rotate([90, 0, 0]) cylinder(r = 0.01, h = 0.02, center = true, $fn = 14);
