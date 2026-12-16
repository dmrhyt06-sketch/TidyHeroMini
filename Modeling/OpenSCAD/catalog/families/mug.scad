// Family: mug — reference example for the catalog contract.
// Units: meters. Z up, front = -Y, origin = bottom-center, resting pose as it sits on a shelf.
// v = geometry variant index (see mug.json). Parts: body (item color), trim (accent color).
include <../../lib/rounded.scad>
part = "all";
v = 0;

// [radius bottom, radius top, height, handle style (0 none, 1 round, 2 square), has rim band]
V = [
    [0.040, 0.040, 0.095, 1, 0],   // 0 Düz Kupa
    [0.036, 0.046, 0.105, 1, 1],   // 1 Geniş Ağızlı Kupa
    [0.045, 0.045, 0.075, 2, 0],   // 2 Alçak Kupa
    [0.034, 0.034, 0.140, 1, 1],   // 3 Uzun Kupa
    [0.042, 0.036, 0.090, 0, 1],   // 4 Kulpsuz Bardak
    [0.050, 0.055, 0.065, 2, 1],   // 5 Çorba Kasesi Kupa
];
p = V[v];
rb = p[0]; rt = p[1]; h = p[2];

P("body") difference() {
    cylinder(r1 = rb, r2 = rt, h = h, $fn = 32);
    translate([0, 0, 0.008]) cylinder(r1 = rb - 0.005, r2 = rt - 0.005, h = h, $fn = 32);
}
P("trim") {
    if (p[4] == 1) translate([0, 0, h - 0.014]) difference() {
        cylinder(r = rt + 0.002, h = 0.012, $fn = 32);
        translate([0, 0, -0.01]) cylinder(r = rt - 0.004, h = 0.04, $fn = 32);
    }
    // handle on the right (+X)
    if (p[3] == 1) translate([(rb + rt) / 2 + 0.012, 0, h * 0.5]) rotate([90, 0, 0]) torus(h * 0.22, 0.006, 20, 8);
    if (p[3] == 2) translate([(rb + rt) / 2 + 0.006, 0, h * 0.5]) difference() {
        cube([0.03, 0.012, h * 0.55], center = true);
        cube([0.016, 0.03, h * 0.35], center = true);
    }
}
