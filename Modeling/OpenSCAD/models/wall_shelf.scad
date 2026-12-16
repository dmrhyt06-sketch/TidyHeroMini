// wall_shelf - 1.2 x 0.47 x 0.26. Floating two-tier glass wall shelf on dark brackets, light line under
// each board. Board tops at 0.09 and 0.47 (relative to the mounting height); back against the wall (+Y).
include <../lib/rounded.scad>
part = "all";

W = 1.2; D = 0.26;
P("glassClear") for (z = [0.06, 0.44]) translate([0, 0, z]) soft(W, D, 0.03, 0.01, 0.004);
P("suitDark") for (x = [-0.45, 0.45], z = [0.0, 0.38]) translate([x, 0, z]) {
    translate([0, D / 2 - 0.01, 0]) cube([0.02, 0.02, 0.06]);
    hull() {
        translate([0, D / 2 - 0.02, 0.055]) cube([0.02, 0.02, 0.005]);
        translate([0, -D / 2 + 0.03, 0.055]) cube([0.02, 0.02, 0.005]);
        translate([0, D / 2 - 0.02, 0.0]) cube([0.02, 0.02, 0.005]);
    }
}
P("ledWhite") for (z = [0.06, 0.44]) translate([0, -(D / 2 - 0.02), z - 0.004]) cube([W - 0.06, 0.008, 0.006], center = true);