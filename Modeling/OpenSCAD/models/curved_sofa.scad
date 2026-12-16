// curved_sofa - 7.0 x 0.82 x 7.0 (origin = arc center). 220 degree leather sofa ring open to the front
// (-Y): seat r 2.5..3.2 (top Z 0.44), backrest r 3.2..3.5 (top Z 0.82), walnut plinth with a dark toe.
include <../lib/rounded.scad>
part = "all";

A = 220;
module arc(r0, r1, z0, h) rotate(270 + 180 - A / 2) rotate_extrude(angle = A, $fn = 96)
    translate([r0, z0]) offset(r = 0.02, $fn = 8) offset(delta = -0.02) square([r1 - r0, h]);
module ends(r0, r1, z0, h) for (s = [-1, 1]) rotate(90 + s * A / 2) translate([(r0 + r1) / 2, 0, z0])
    scale([(r1 - r0) / 2, (r1 - r0) / 2, 1]) cylinder(r = 1, h = h, $fn = 32);

P("fabricTeal") {
    arc(2.5, 3.22, 0.12, 0.32);     // seat cushion
    arc(3.2, 3.5, 0.12, 0.7);       // backrest
    ends(2.5, 3.5, 0.12, 0.5);      // rounded arm ends
}
P("wood") arc(2.55, 3.48, 0.04, 0.08);
P("dark") rotate(270 + 180 - A / 2) rotate_extrude(angle = A, $fn = 96) translate([2.65, 0]) square([0.75, 0.04]);