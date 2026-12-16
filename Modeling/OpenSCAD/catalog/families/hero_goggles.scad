// Family: hero_goggles — hero goggles lying flat: strap loop on the table, lens cups standing at the front (-Y).
// Units: meters. Z up, front = -Y, origin = bottom-center.
include <../../lib/rounded.scad>
part = "all";
v = 0;

// [lens center height, strap material, lens material]
V = [
    [0.032, "rubber", "glass"],      // 0 round
    [0.033, "trim",   "glowCyan"],   // 1 oval, tilted
    [0.031, "trim",   "glowGold"],   // 2 single wide lens
    [0.000, "rubber", "glass"],      // 3 wraparound shield lens
    [0.039, "leather","glass"],      // 4 aviator teardrops (gold rims)
    [0.034, "dark",   "glowCyan"],   // 5 hexagon lenses
    [0.030, "rubber", "glass"],      // 6 zoom lens (steel tube)
    [0.028, "trim",   "glowRed"],    // 7 sharp angled lenses
];
zc = V[v][0]; SM = V[v][1]; LM = V[v][2];
YF = -0.1;          // front plane of the lens cups
FW = 0.006;         // rim width

module ell(x, y, rx, ry, a = 0) translate([x, y]) rotate(a) scale([rx, ry]) circle(1, $fn = 22);
module lens2D() {
    if (v == 0) for (s = [-1, 1]) translate([s * 0.04, 0]) circle(0.026, $fn = 22);
    if (v == 1) for (s = [-1, 1]) ell(s * 0.043, 0, 0.033, 0.022, -s * 8);
    if (v == 2) rr2(0.16, 0.05, 0.022);
    if (v == 4) for (s = [-1, 1]) hull() { translate([s * 0.034, 0.012]) circle(0.018, $fn = 14); translate([s * 0.047, -0.006]) circle(0.027, $fn = 20); }
    if (v == 5) for (s = [-1, 1]) translate([s * 0.043, 0]) rotate(30) circle(0.028, $fn = 6);
    if (v == 6) for (s = [-1, 1]) translate([s * 0.04, 0]) circle(0.024, $fn = 22);
    if (v == 7) for (s = [-1, 1]) polygon([[s * 0.012, 0.012], [s * 0.072, 0.022], [s * 0.068, -0.004], [s * 0.032, -0.022], [s * 0.012, -0.012]]);
}
// 2D (x, z) shape -> slab between y0 and y1 (y0 < y1), placed at lens height
module slab(y0, y1) translate([0, y1, zc]) rotate([90, 0, 0]) linear_extrude(y1 - y0) children();

module ring(ax, ay, t, h, z0 = 0) translate([0, 0, z0]) linear_extrude(h) difference() {
    scale([ax, ay]) circle(1, $fn = 40); scale([ax - t, ay - t]) circle(1, $fn = 40);
}

// strap loop
P(SM) ring(0.074, 0.096, 0.006, 0.024);

if (v != 3) {
    P("body") {
        slab(YF, YF + 0.024) { offset(r = FW, $fn = 12) lens2D(); translate([0, 0.006]) square([0.04, 0.012], center = true); }
        if (v != 4) slab(YF - 0.005, YF) difference() { offset(r = FW, $fn = 12) lens2D(); lens2D(); }
    }
    P(LM) slab(YF - 0.002, YF + 0.001) lens2D();
    if (v == 4) P("gold") slab(YF - 0.005, YF) difference() { offset(r = FW, $fn = 12) lens2D(); lens2D(); }
    if (v == 6) P("steel") translate([0.04, YF, zc]) {
        translate([0, 0.002, 0]) rotate([90, 0, 0]) cylinder(r = 0.02, h = 0.026, $fn = 24);
        translate([0, -0.016, 0]) rotate([90, 0, 0]) cylinder(r = 0.024, h = 0.008, $fn = 24);
    }
}
// wraparound shield: same ellipse family as the strap, front part only
module front() intersection() { children(); translate([-0.2, -0.3, 0]) cube([0.4, 0.3 - 0.035, 0.2]); }
if (v == 3) {
    P("body") front() difference() {
        ring(0.088, 0.112, 0.014, 0.058);
        translate([-0.075, -0.3, 0.01]) cube([0.15, 0.3, 0.036]);
    }
    P("glass") front() ring(0.083, 0.107, 0.006, 0.048, 0.005);
}
