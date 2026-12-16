// sink_counter — 2.0 x 0.9 x 0.7. Vanity, top at 0.9 flat except basin (|X| <= 0.25) and a small
// faucet at the back (+Y). Items at X +0.5 and X -0.4 stay flat.
// NOTE: the faucet rises above 0.9 (to ~1.05) — the only part above the top surface.
include <../lib/rounded.scad>
part = "all";

W = 2.0; D = 0.7;
module basin() translate([0, -0.03, 0.9]) scale([0.24, 0.19, 0.17]) sphere(1, $fn = 36);

P("white") {
    difference() {
        union() {
            translate([0, 0, 0.85]) soft(W, D, 0.05, 0.03, 0.012);                // countertop 0.85..0.9
            translate([0, 0.02, 0.07]) soft(W - 0.06, D - 0.1, 0.79, 0.02, 0.008); // cabinet, front -0.29
        }
        basin();
    }
    soft(W - 0.14, D - 0.18, 0.08, 0.02, 0.006);                                    // plinth
    for (i = [-1 : 1]) translate([i * 0.64, -0.29, 0.1]) wallbox(0.62, 0.72, 0.02, 0.015, 0.005); // doors
}
P("metal") {
    translate([0, -0.03, 0.73]) cylinder(r = 0.025, h = 0.005, $fn = 20);          // drain
    for (i = [-1 : 1]) translate([i * 0.64 + 0.25, -0.30, 0.72]) rotate([90, 0, 0])
        hull() { cylinder(r = 0.01, h = 0.01, $fn = 10); translate([0, -0.14, 0]) cylinder(r = 0.01, h = 0.01, $fn = 10); }
    // faucet
    translate([0, 0.25, 0.9]) cylinder(r1 = 0.035, r2 = 0.025, h = 0.13, $fn = 20);
    rod([0, 0.25, 1.02], [0, 0.11, 1.02], 0.016, 14);
    translate([0, 0.11, 0.98]) cylinder(r = 0.016, h = 0.04, $fn = 14);
    rod([0, 0.25, 1.03], [0.07, 0.28, 1.05], 0.008, 8);                            // lever
}
