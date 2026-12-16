// news_helicopter_rotor — 4-blade main rotor, 11 m diameter. Blades in the XY plane, spins about Z.
// Origin at the hub center. Extents: X/Y -5.5..5.5, Z -0.12..0.12.
include <../lib/rounded.scad>
part = "all";

R = 5.5;
P("dark") {
    cylinder(r = 0.32, h = 0.24, center = true, $fn = 20);
    for (a = [0, 90, 180, 270]) rotate([0, 0, a]) {
        translate([0.25, -0.13, -0.06]) cube([0.5, 0.26, 0.12]);           // blade grip
        hull() {                                                           // blade, tapered tip
            translate([0.6, -0.18, -0.035]) cube([0.01, 0.36, 0.07]);
            translate([R - 0.3, -0.18, -0.035]) cube([0.01, 0.36, 0.07]);
            translate([R - 0.01, -0.18, -0.025]) cube([0.01, 0.24, 0.05]);
        }
    }
}
