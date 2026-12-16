// bar_stool - 0.45 x 0.78 x 0.45. Leather seat on a slim metal stem with a foot ring.
include <../lib/rounded.scad>
part = "all";

P("metal") {
    softcyl(0.22, 0.03, 0.01, fn = 36);
    cylinder(r = 0.025, h = 0.7, $fn = 16);
    translate([0, 0, 0.28]) torus(0.17, 0.012, 36, 8);
    for (a = [0 : 120 : 359]) rotate(a) rod([0.02, 0, 0.3], [0.17, 0, 0.28], 0.008);
}
P("fabricTeal") translate([0, 0, 0.7]) softcyl(0.22, 0.08, 0.03, fn = 40);