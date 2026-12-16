// toilet — 0.5 x 0.9 x 0.9. Bowl at -Y, tank at +Y up to 0.9.
include <../lib/rounded.scad>
part = "all";

P("white") {
    hull() {                                                                    // bowl pedestal 0..0.38
        translate([0, -0.03, 0]) scale([0.15, 0.2, 1]) cylinder(r = 1, h = 0.01, $fn = 36);
        translate([0, -0.13, 0.3]) scale([0.23, 0.3, 1]) cylinder(r = 1, h = 0.08, $fn = 40);
    }
    translate([0, -0.13, 0.382]) softshape(0.03, 0.01) scale([0.24, 0.31]) circle(1, $fn = 40);   // seat
    translate([0, -0.12, 0.416]) softshape(0.032, 0.012) scale([0.235, 0.3]) circle(1, $fn = 40); // lid
    translate([0, 0.28, 0.25]) soft(0.24, 0.2, 0.2, 0.04, 0.02);               // tank neck
    translate([0, 0.34, 0.39]) soft(0.44, 0.2, 0.48, 0.05, 0.03);              // tank
    difference() {
        translate([0, 0.33, 0.86]) soft(0.48, 0.24, 0.04, 0.05, 0.012);       // tank lid top at 0.9
        translate([0, 0.33, 0.895]) cylinder(r = 0.03, h = 0.02, $fn = 20);   // recessed flush button
    }
    translate([0, 0.33, 0.885]) cylinder(r = 0.024, h = 0.01, $fn = 20);
}
