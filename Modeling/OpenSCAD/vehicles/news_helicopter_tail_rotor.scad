// news_helicopter_tail_rotor — 2-blade tail rotor, 1.8 m diameter. Blades in the YZ plane, spins about X.
// Origin at the hub center. Extents: X -0.1..0.1, Y -0.1..0.1, Z -0.9..0.9.
include <../lib/rounded.scad>
part = "all";

R = 0.9;
P("dark") {
    rotate([0, 90, 0]) cylinder(r = 0.1, h = 0.2, center = true, $fn = 16);
    for (s = [-1, 1]) hull() {
        translate([-0.025, -0.09, s > 0 ? 0.05 : -0.06]) cube([0.05, 0.18, 0.01]);
        translate([-0.02, -0.07, s > 0 ? R - 0.01 : -R]) cube([0.04, 0.14, 0.01]);
    }
}
