// Family: utility_belt — hero utility belts lying flat as a closed loop (or coiled up).
// Units: meters. Z up, front = -Y (buckle side), origin = bottom-center.
include <../../lib/rounded.scad>
part = "all";
v = 0;

// --- team emblems (~0.045 tall, centered) ---
module flame2D() translate([0, -0.003]) union() {
    difference() {
        union() {
            hull() { translate([0.002, -0.009]) circle(0.014, $fn = 20); translate([0.007, 0.028]) circle(0.002, $fn = 8); }
            hull() { translate([-0.006, -0.01]) circle(0.009, $fn = 14); translate([-0.017, 0.012]) circle(0.002, $fn = 8); }
        }
        hull() { translate([0.002, -0.013]) circle(0.005, $fn = 12); translate([0.005, 0.006]) circle(0.0015, $fn = 6); }
    }
}
module leaf2D() rotate(-30) union() {
    intersection() { translate([-0.012, 0]) circle(0.022, $fn = 28); translate([0.012, 0]) circle(0.022, $fn = 28); }
    translate([-0.002, -0.026]) square([0.004, 0.01]);
}
module bolt2D() polygon([[-0.005, 0.024], [0.013, 0.024], [0.003, 0.005], [0.013, 0.005], [-0.009, -0.025], [-0.002, -0.004], [-0.012, -0.004]]);
module chevron2D() polygon([[-0.022, -0.008], [0, 0.014], [0.022, -0.008], [0.022, -0.02], [0, 0.002], [-0.022, -0.02]]);

// [inner rx, inner ry, strap thickness, strap height]
V = [
    [0.15, 0.11, 0.012, 0.05],    // 0 capsule pouches
    [0.15, 0.11, 0.012, 0.048],   // 1 box pouches
    [0.15, 0.11, 0.012, 0.045],   // 2 holster belt
    [0.15, 0.11, 0.008, 0.03],    // 3 slim belt, big emblem buckle
    [0.15, 0.11, 0.010, 0.025],   // 4 double belt
    [0.0,  0.0,  0.010, 0.04],    // 5 coiled up
    [0.15, 0.11, 0.012, 0.04],    // 6 vial belt
    [0.15, 0.11, 0.010, 0.04],    // 7 armored plate belt
];
RX = V[v][0]; RY = V[v][1]; TH = V[v][2]; BH = V[v][3];

module ell(rx, ry) scale([rx, ry]) circle(1, $fn = 40);
module strap(h = BH, z0 = 0) translate([0, 0, z0]) linear_extrude(h) difference() { ell(RX + TH, RY + TH); ell(RX, RY); }
// local frame on the outer surface at angle a: +X along the belt, +Y outward
module at(a, off = 0) translate([(RX + TH + off) * cos(a), (RY + TH + off) * sin(a), 0]) rotate([0, 0, a - 90]) children();
// upright plate at the front (world coords), 2D y -> z, occupying y in [yf - t, yf]
module frontPlate(yf, t, z) translate([0, yf, z]) rotate([90, 0, 0]) linear_extrude(t) children();
YF = -(RY + TH);

if (v == 0) {
    P("body") strap();
    P("trim") for (a = [25, 65, 115, 155, 205, 240, 300, 335]) at(a, -0.002) translate([0, 0.015, 0.002]) hull() {
        translate([0, 0, 0.048]) scale([1, 0.7, 0.6]) sphere(0.02, $fn = 10);
        translate([0, 0, 0.012]) scale([1, 0.7, 0.6]) sphere(0.02, $fn = 10);
    }
    P("steel") translate([0, YF + 0.002, 0.03]) rotate([90, 0, 0]) cylinder(r = 0.03, h = 0.01, $fn = 24);
    P("gold") frontPlate(YF - 0.007, 0.005, 0.03) scale(1.05) flame2D();
}
if (v == 1) {
    P("leather") strap();
    for (a = [20, 58, 122, 160, 205, 335]) at(a, -0.003) {
        P("body") translate([0, 0.016, 0]) soft(0.054, 0.032, 0.056, 0.008, 0.005, 1, $fn = 4);
        P("trim") translate([0, 0.018, 0.04]) soft(0.058, 0.036, 0.018, 0.008, 0.004, 1, $fn = 4);
    }
    P("steel") frontPlate(YF + 0.002, 0.01, BH / 2) difference() { rr2(0.06, 0.044, 0.008); rr2(0.036, 0.022, 0.004); }
}
if (v == 2) {
    P("body") strap();
    P("leather") at(205, -0.004) {
        translate([0, 0.065, 0]) hull() {
            soft(0.07, 0.13, 0.04, 0.025, 0.008, 2, $fn = 10);
            translate([0, -0.03, 0]) soft(0.06, 0.06, 0.05, 0.02, 0.01, 2, $fn = 10);
        }
    }
    P("trim") {
        at(205, -0.004) translate([0, 0.118, 0.025]) soft(0.036, 0.05, 0.035, 0.008, 0.006, 1, $fn = 4);  // gadget grip
        for (a = [330, 25, 60]) at(a, -0.002) translate([0, 0.014, 0.004]) soft(0.04, 0.028, 0.042, 0.01, 0.006, 1, $fn = 8);
    }
    P("gold") frontPlate(YF + 0.002, 0.01, BH / 2) difference() { rr2(0.05, 0.042, 0.006); rr2(0.03, 0.022, 0.003); }
}
if (v == 3) {
    P("body") strap();
    P("gold") translate([0, YF + 0.003, 0.036]) rotate([90, 0, 0]) cylinder(r = 0.036, h = 0.01, $fn = 32);
    P("trim") {
        frontPlate(YF - 0.007, 0.005, 0.036) scale(1.15) bolt2D();
        for (s = [-1, 1]) at(270 + s * 22, -0.003) translate([0, 0.003, -0.003 + 0.003]) difference() {
            translate([-0.008, -0.002, 0]) cube([0.016, 0.008, BH]);
            translate([-0.01, -0.0005, -0.01]) cube([0.02, 0.0045, BH + 0.02]);
        }
    }
}
if (v == 4) {
    P("body") { strap(); strap(BH, BH + 0.008); }
    P("steel") {
        for (z = [0, BH + 0.008]) frontPlate(YF + 0.002, 0.009, z + BH / 2) difference() { rr2(0.046, 0.034, 0.006); rr2(0.026, 0.016, 0.003); }
        for (a = [0 : 40 : 359]) if (abs(a - 270) > 30) at(a, -0.002) translate([0, 0.003, 0]) cylinder(r = 0.006, h = 2 * BH + 0.008, $fn = 6);
    }
    P("trim") for (a = [40, 140]) at(a, 0.003) translate([0, 0.016, 0.006]) soft(0.05, 0.03, 0.05, 0.01, 0.006, 1, $fn = 4);
}
N = 52; turns = 2.4;
function pt(i) = let(t = i / N, a = -90 - t * 360 * turns, r = 0.03 + 0.068 * t) [r * cos(a), r * sin(a)];
if (v == 5) {
    P("body") for (i = [0 : N - 1]) hull() {
        translate(pt(i)) cylinder(r = TH / 2, h = BH, $fn = 6);
        translate(pt(i + 1)) cylinder(r = TH / 2, h = BH, $fn = 6);
    }
    // buckle on the outer end
    e = pt(N);
    ae = -90 - 360 * turns;
    translate([e[0], e[1], 0]) rotate([0, 0, ae - 90]) {
        P("steel") translate([-0.02, 0.01, BH / 2]) rotate([90, 0, 0]) linear_extrude(0.012) rr2(0.05, 0.046, 0.008);
        P("gold") translate([-0.02, 0.014, BH / 2]) rotate([90, 0, 0]) linear_extrude(0.006) scale(0.8) leaf2D();
    }
}
if (v == 6) {
    P("body") strap();
    for (a = [22, 58, 95, 132, 168, 210, 320]) at(a, -0.002) translate([0, 0.012, 0]) {
        P("glowGreen") translate([0, 0, 0.004]) cylinder(r = 0.0095, h = 0.072, $fn = 10);
        P("steel") { cylinder(r = 0.013, h = 0.012, $fn = 10); translate([0, 0, 0.03]) cylinder(r = 0.012, h = 0.008, $fn = 10); }
    }
    P("steel") frontPlate(YF + 0.002, 0.01, BH / 2) difference() { rr2(0.05, 0.04, 0.008); rr2(0.03, 0.02, 0.004); }
}
if (v == 7) {
    P("dark") strap();
    P("body") for (a = [0 : 28 : 359]) if (abs(a - 270) > 25) at(a, -0.002) translate([0, 0.006, 0])
        softtop(0.05, 0.012, 0.058, 0.004, 0.004, 1, $fn = 8);
    P("trim") translate([0, YF + 0.002, 0.04]) rotate([90, 0, 0]) rotate([0, 0, 30]) cylinder(r = 0.04, h = 0.012, $fn = 6);
    P("gold") frontPlate(YF - 0.01, 0.006, 0.04) scale(1.15) chevron2D();
}
