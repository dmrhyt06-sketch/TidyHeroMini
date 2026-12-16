// bar_column - 4.9 x 3.42 x 4.02 (origin = column center). Free-standing fluted stone column under a
// round travertine canopy (gold edge, light ring underneath), wrapped by a curved walnut bar
// (200 degrees, open at the back +Y) with a travertine top at Z 1.08, a light line under the top's
// lip, and lit shelves with bottles on the column.
include <../lib/rounded.scad>
part = "all";

A = 200;
H = 3.25;          // column height = canopy underside
module ring(r0, r1, z0, h, a = A) rotate(270 - a / 2) rotate_extrude(angle = a, $fn = 128) translate([r0, z0]) square([r1 - r0, h]);

P("stoneLight") {
    linear_extrude(H) union() { circle(1.05, $fn = 96); for (i = [0 : 39]) rotate(i * 9) translate([1.05, 0]) circle(0.055, $fn = 12); }
    ring(1.95, 2.45, 1.03, 0.05);                          // bar top
    translate([0, 0, H]) cylinder(r = 1.55, h = 0.15, $fn = 128);   // canopy
}
P("wood") { ring(2.05, 2.35, 0.06, 0.97); ring(2.12, 2.3, 0.0, 0.06); }
P("ledWhite") {
    ring(2.4, 2.42, 1.0, 0.02);                            // under the top's lip
    for (z = [1.45, 1.85, 2.25]) ring(1.12, 1.4, z - 0.012, 0.012, 150);   // shelf undersides
    translate([0, 0, H - 0.015]) difference() { cylinder(r = 1.49, h = 0.015, $fn = 128); translate([0, 0, -1]) cylinder(r = 1.44, h = 3, $fn = 128); }
}
P("metal") for (z = [1.45, 1.85, 2.25]) ring(1.12, 1.4, z, 0.02, 150);
P("glassClear") for (z = [1.47, 1.87, 2.27]) for (a = [-60 : 15 : 60]) rotate(270 + a + (z * 10)) translate([1.27, 0, z]) cylinder(r = 0.035, h = 0.24, $fn = 12);
P("gold") {
    for (z = [1.47, 1.87, 2.27]) for (a = [-52 : 30 : 52]) rotate(270 + a) translate([1.3, 0, z]) cylinder(r = 0.04, h = 0.16, $fn = 12);
    translate([0, 0, H - 0.005]) difference() { cylinder(r = 1.57, h = 0.17, $fn = 128); translate([0, 0, -1]) cylinder(r = 1.545, h = 3, $fn = 128); }   // canopy edge band
}
