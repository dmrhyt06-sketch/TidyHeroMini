// armor_stand — 0.7 x 1.13 x 0.7. Base plate + pole + shoulder bracket; flat seat at exactly Z 1.13
// for a 0.5 x 0.28 torso piece centered on top.
include <../lib/rounded.scad>
part = "all";

P("metal") {
    softcyl(0.35, 0.045, 0.015, fn = 40);                               // base plate
    translate([0, 0, 0.04]) cylinder(r1 = 0.08, r2 = 0.05, h = 0.05, $fn = 24);
    cylinder(r = 0.03, h = 1.1, $fn = 20);                              // pole
    translate([0, 0, 1.04]) soft(0.46, 0.06, 0.04, 0.02, 0.012);        // shoulder bracket
    for (s = [-1, 1]) translate([s * 0.23, 0, 1.06]) sphere(0.03, $fn = 16);
    translate([0, 0, 1.08]) soft(0.4, 0.22, 0.05, 0.05, 0.012);         // seat 1.08..1.13
}
