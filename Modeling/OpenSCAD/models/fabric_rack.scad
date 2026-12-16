// fabric_rack - 2.4 x 2.2 x 0.45. Tailor's wall rack: dark frame with three rows of fabric bolts in the
// heroes' colors (spiral ends facing the room), a light line under the top.
include <../lib/rounded.scad>
part = "all";

W = 2.4; H = 2.2; D = 0.45;
cols = ["paintEmber", "paintTide", "paintGrove", "paintSpark", "paintTeam"];
P("suitDark") {
    for (x = [-1, 1]) translate([x * (W / 2 - 0.02), 0, 0]) soft(0.04, D, H, 0.006, 0.003);
    translate([0, 0, H - 0.04]) soft(W, D, 0.04, 0.01, 0.005);
    translate([0, D / 2 - 0.01, 0.02]) wallbox(W - 0.04, H - 0.06, 0.015, 0.002, 0);
    for (z = [0.3, 0.95, 1.6]) translate([0, 0, z - 0.03]) soft(W - 0.06, D - 0.04, 0.03, 0.006, 0.003);
}
module bolt(r) rotate([90, 0, 0]) cylinder(r = r, h = D - 0.08, center = true, $fn = 28);
for (row = [0 : 2]) for (i = [0 : 4]) {
    c = cols[(i + row * 2) % 5];
    r = 0.1 + ((i * 7 + row * 3) % 4) * 0.012;
    P(c) translate([-0.92 + i * 0.46, -0.02, 0.3 + row * 0.65 + r]) bolt(r);
}
P("ledWhite") translate([0, -(D / 2 - 0.03), H - 0.046]) cube([W - 0.1, 0.01, 0.008], center = true);