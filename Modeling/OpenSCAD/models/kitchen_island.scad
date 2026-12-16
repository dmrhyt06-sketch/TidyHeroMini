// kitchen_island - 3.3 x 0.95 x 1.1. Walnut island with a travertine top (Z 0.95), warm light under the
// overhang, a dark sink and a slim steel tap.
include <../lib/rounded.scad>
part = "all";

P("wood") translate([0, 0.05, 0.06]) soft(3.1, 0.9, 0.84, 0.02, 0.01);
P("dark") {
    translate([0, 0.05, 0]) soft(3.0, 0.8, 0.06, 0.01, 0.005);
    translate([0.75, 0.2, 0.9]) soft(0.55, 0.4, 0.052, 0.04, 0.005);
}
P("stoneLight") translate([0, 0, 0.9]) difference() {
    soft(3.3, 1.1, 0.05, 0.03, 0.01);
    translate([0.75, 0.2, -0.01]) soft(0.5, 0.35, 0.08, 0.04, 0.001);
}
P("ledWarm") translate([0, -0.4, 0.875]) cube([3.1, 0.02, 0.02], center = true);
P("metal") { translate([0.75, 0.45, 0.95]) cylinder(r = 0.018, h = 0.32, $fn = 12); rod([0.75, 0.45, 1.27], [0.75, 0.28, 1.2], 0.016); }