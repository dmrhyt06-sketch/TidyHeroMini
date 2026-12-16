// Family: plant_small — small potted plants: succulent, cactus, round shrub, tall leaf plant, trailing plant, bonsai, tulips.
// Units: meters. Z up, front = -Y, origin = bottom-center. Parts: pot, plant, body (painted pot band / flowers) + dark soil / wood.
include <../../lib/rounded.scad>
part = "all";
v = 0;

// Round tapered pot with rim, painted band and soil. Returns geometry only.
module pot(rb, rt, h, band = true, soil = true) {
    rz = function(z) rb + (rt - rb) * z / h;
    P("pot") {
        cylinder(r1 = rb, r2 = rt, h = h - 0.012, $fn = 18);
        translate([0, 0, h - 0.014]) difference() {
            cylinder(r = rt + 0.005, h = 0.014, $fn = 18);
            translate([0, 0, 0.004]) cylinder(r = rt - 0.002, h = 0.02, $fn = 18);
        }
    }
    if (band) P("body") translate([0, 0, h * 0.35]) cylinder(r1 = rz(h * 0.33) + 0.003, r2 = rz(h * 0.63) + 0.003, h = h * 0.3, $fn = 18);
    if (soil) P("dark") translate([0, 0, h - 0.012]) cylinder(r = rt - 0.001, h = 0.004, $fn = 18);
}
module leaf2(len, wid) polygon([[-wid / 2, 0], [wid / 2, 0], [wid * 0.42, len * 0.6], [0, len], [-wid * 0.42, len * 0.6]]);

if (v == 0) {                                   // Sukulent
    h = 0.05;
    pot(0.042, 0.052, h);
    P("plant") translate([0, 0, h - 0.008]) {
        for (k = [0 : 2]) {
            n = [7, 6, 4][k]; tilt = [70, 50, 25][k]; L = [0.03, 0.026, 0.02][k];
            for (i = [0 : n - 1]) rotate([0, 0, i * 360 / n + k * 25]) rotate([tilt, 0, 0])
                translate([0, 0, L]) scale([0.011, 0.007, L]) sphere(1, $fn = 8);
        }
        sphere(0.012, $fn = 10);
    }
}
if (v == 1) {                                   // Kaktüs
    h = 0.06;
    pot(0.036, 0.044, h);
    P("plant") translate([0, 0, h - 0.01]) {
        cylinder(r = 0.022, h = 0.11, $fn = 14);
        translate([0, 0, 0.11]) scale([1, 1, 0.8]) sphere(0.022, $fn = 14);
        rod([0.015, 0, 0.05], [0.045, 0, 0.05], 0.011, 10);
        rod([0.045, 0, 0.05], [0.045, 0, 0.085], 0.011, 10);
        rod([-0.015, 0, 0.075], [-0.04, 0, 0.075], 0.01, 10);
        rod([-0.04, 0, 0.075], [-0.04, 0, 0.1], 0.01, 10);
    }
}
if (v == 2) {                                   // Yuvarlak Çalı
    h = 0.07;
    pot(0.045, 0.055, h);
    P("plant") translate([0, 0, h + 0.05]) {
        sphere(0.055, $fn = 16);
        for (a = [0 : 72 : 288]) rotate([0, 0, a]) translate([0.04, 0, 0.012]) sphere(0.028, $fn = 12);
        translate([0, 0, 0.045]) sphere(0.025, $fn = 12);
    }
}
if (v == 3) {                                   // Uzun Yapraklı Bitki
    h = 0.08;
    pot(0.045, 0.052, h);
    P("plant") translate([0, 0, h - 0.012]) for (i = [0 : 5]) rotate([0, 0, i * 60 + 10]) translate([0.012, 0, 0])
        rotate([0, 6 + (i % 2) * 8, 0]) rotate([90, 0, 0]) linear_extrude(0.006, center = true)
        leaf2([0.2, 0.15, 0.22, 0.17, 0.19, 0.14][i], 0.034);
}
if (v == 4) {                                   // Sarkan Bitki
    h = 0.075; rt = 0.055;
    pot(0.045, rt, h);
    P("plant") {
        translate([0, 0, h - 0.01]) scale([1, 1, 0.45]) sphere(rt, $fn = 12);
        for (i = [0 : 4]) rotate([0, 0, i * 72 + 20]) {
            L = [0.012, 0.03, 0.018, 0.04, 0.024][i];
            pts = [[rt - 0.004, 0, h + 0.006], [rt + 0.012, 0, h - 0.01], [rt + 0.012, 0, h * 0.55 - L / 2], [rt + 0.016 - L / 6, 0, max(0.012, 0.03 - L)]];
            for (j = [0 : 2]) rod(pts[j], pts[j + 1], 0.0035, 4);
            for (j = [1 : 3]) translate(pts[j] + [0.004, 0, 0]) scale([0.6, 1, 1]) sphere(0.011, $fn = 6);
        }
    }
}
if (v == 5) {                                   // Bonsai
    w = 0.17; d = 0.11; ph = 0.036;
    P("pot") {
        for (x = [-1, 1], y = [-1, 1]) translate([x * (w / 2 - 0.02), y * (d / 2 - 0.016), 0]) cube([0.022, 0.016, 0.01], center = true);
        translate([0, 0, 0.005]) difference() {
            soft(w, d, ph - 0.005, 0.01, 0.003, 1, $fn = 12);
            translate([0, 0, ph - 0.012]) linear_extrude(0.02) rr2(w - 0.012, d - 0.012, 0.006, $fn = 12);
        }
    }
    P("body") translate([0, 0, ph - 0.004]) difference() {
        linear_extrude(0.006) rr2(w + 0.006, d + 0.006, 0.012, $fn = 12);
        translate([0, 0, -0.001]) linear_extrude(0.01) rr2(w - 0.012, d - 0.012, 0.006, $fn = 12);
    }
    P("wood") {
        rod([0, 0, ph - 0.006], [0.022, 0, 0.08], 0.011, 10);
        rod([0.022, 0, 0.08], [-0.012, 0, 0.12], 0.009, 10);
        rod([-0.012, 0, 0.12], [0.008, 0, 0.15], 0.007, 10);
        rod([0.018, 0, 0.09], [0.055, 0, 0.11], 0.005, 8);
        rod([-0.01, 0, 0.118], [-0.05, 0, 0.11], 0.005, 8);
    }
    P("plant") {
        translate([0, 0, ph - 0.008]) scale([1, 0.8, 0.25]) sphere(0.045, $fn = 10);
        for (c = [[-0.052, 0.002, 0.118, 0.034], [0.058, -0.004, 0.118, 0.032], [0.006, 0.004, 0.158, 0.038]])
            translate([c[0], c[1], c[2]]) scale([1, 0.75, 0.42]) sphere(c[3], $fn = 12);
    }
}
if (v == 6) {                                   // Laleli Saksı
    h = 0.07;
    pot(0.04, 0.05, h, false);
    P("plant") translate([0, 0, h - 0.01]) {
        for (i = [0 : 2]) rotate([0, 0, i * 120]) {
            rod([0.006, 0, 0], [0.014, 0, [0.12, 0.1, 0.14][i]], 0.003, 6);
            rotate([0, 0, 50]) rotate([0, 18, 0]) rotate([90, 0, 0]) linear_extrude(0.005, center = true) leaf2(0.075, 0.028);
        }
    }
    P("body") translate([0, 0, h - 0.01]) for (i = [0 : 2]) rotate([0, 0, i * 120]) translate([0.014, 0, [0.12, 0.1, 0.14][i]]) difference() {
        scale([1, 1, 1.35]) sphere(0.016, $fn = 12);
        translate([0, 0, 0.034]) cube(0.04, center = true);
        for (a = [0, 120, 240]) rotate([0, 0, a]) translate([0.016, 0, 0.022]) rotate([0, 30, 0]) cube([0.02, 0.012, 0.03], center = true);
    }
}
