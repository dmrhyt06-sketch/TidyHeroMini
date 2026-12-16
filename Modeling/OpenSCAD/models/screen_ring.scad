// screen_ring - 8.4 x 2.7 x 4.3 (origin = arc center). Eight screens in two rows on dark posts along an
// arc of radius 4.2 (north half, +Y), all turned toward the center.
include <../lib/rounded.scad>
part = "all";

R = 4.2;
angles = [30, 50, 70, 90, 110, 130, 150];
module panelAt(a, z) rotate(a - 90) translate([0, R, 0]) children();

for (a = angles) {
    panelAt(a, 0) {
        P("suitDark") {
            translate([0, 0.1, 0]) cylinder(r = 0.05, h = 2.6, $fn = 16);
            translate([0, 0.1, 0]) cylinder(r = 0.18, h = 0.03, $fn = 24);
            for (z = [1.05, 1.9]) translate([0, 0.04, z]) rotate([90, 0, 0]) translate([0, 0.37, -0.03]) soft(1.36, 0.78, 0.06, 0.02, 0.01);
        }
        P("screen") for (z = [1.05, 1.9]) translate([0, 0.005, z + 0.04]) rotate([90, 0, 0]) translate([0, 0.33, 0]) soft(1.28, 0.68, 0.012, 0.01, 0.002);
    }
}