// lounge_dais - 9.2 x 0.3 x 9.2. Two-step round travertine platform for the hall's lounge, with a
// glowing light line tucked under each step nose. Top at Z 0.30.
include <../lib/rounded.scad>
part = "all";

module tier(r, z0, h) {
    // recessed toe (3 cm) so the light line sits in shadow under the nose
    translate([0, 0, z0 + 0.03]) cylinder(r = r, h = h - 0.03, $fn = 128);
    translate([0, 0, z0]) cylinder(r = r - 0.08, h = 0.03, $fn = 128);
}
P("stoneLight") { tier(4.6, 0, 0.15); tier(4.0, 0.15, 0.15); }
P("ledWhite") for (t = [[4.6, 0], [4.0, 0.15]])
    translate([0, 0, t[1] + 0.004]) difference() { cylinder(r = t[0] - 0.06, h = 0.02, $fn = 128); translate([0, 0, -0.01]) cylinder(r = t[0] - 0.075, h = 0.05, $fn = 128); }