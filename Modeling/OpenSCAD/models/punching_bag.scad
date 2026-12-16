// punching_bag — 0.6 x 4.0 x 0.6. Bag dia 0.6 from Z 0.5 to 2.0, chain up to a ceiling mount at Z 4.0.
include <../lib/rounded.scad>
part = "all";

P("fabricTeal") translate([0, 0, 0.5]) softcyl(0.3, 1.5, 0.09, steps = 4, fn = 36);

module link() scale([1, 1, 1.6]) rotate([90, 0, 0]) torus(0.022, 0.0065, 10, 6);

P("metal") {
    translate([0, 0, 1.97]) cylinder(r = 0.15, h = 0.04, $fn = 32);    // top cap
    translate([0, 0, 0.62]) difference() {                              // lower band
        cylinder(r = 0.302, h = 0.03, $fn = 36);
        translate([0, 0, -0.01]) cylinder(r = 0.28, h = 0.05, $fn = 36);
    }
    // straps to swivel ring
    for (a = [45 : 90 : 315]) rod([0.12 * cos(a), 0.12 * sin(a), 2.0], [0, 0, 2.32], 0.008, 8);
    translate([0, 0, 2.34]) torus(0.03, 0.008, 16, 8);
    // chain links from 2.38 to ~3.92
    n = 22; step = (3.92 - 2.39) / n;
    for (i = [0 : n - 1]) translate([0, 0, 2.39 + step * (i + 0.5)]) rotate([0, 0, (i % 2) * 90]) link();
    // ceiling mount
    translate([0, 0, 3.97]) cylinder(r = 0.09, h = 0.03, $fn = 28);
    translate([0, 0, 3.92]) cylinder(r = 0.025, h = 0.06, $fn = 16);
}
