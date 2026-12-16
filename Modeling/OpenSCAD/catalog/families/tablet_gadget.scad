// Family: tablet_gadget — tablet, phone, walkie-talkie, game controller, remote, smartwatch on stand, comm earpiece case.
// Units: meters. Z up, front = -Y, origin = bottom-center. Parts: body (casing color), screen (display) + per variant.
include <../../lib/rounded.scad>
part = "all";
v = 0;

module pad2() {
    hull() for (s = [-1, 1]) translate([s * 0.04, 0.005]) circle(0.032, $fn = 24);
    for (s = [-1, 1]) hull() { translate([s * 0.04, 0.005]) circle(0.03, $fn = 24); translate([s * 0.058, -0.035]) circle(0.021, $fn = 20); }
}

if (v == 0) {                                   // Tablet
    P("body") soft(0.17, 0.25, 0.008, 0.014, 0.003, 2);
    P("screen") translate([0, -0.004, 0.0068]) linear_extrude(0.0015) rr2(0.148, 0.212, 0.006);
    P("dark") translate([0, 0.118, 0.0072]) cylinder(r = 0.003, h = 0.0012, $fn = 10);
}
if (v == 1) {                                   // Telefon
    P("body") soft(0.075, 0.155, 0.009, 0.011, 0.003, 2);
    P("screen") translate([0, 0, 0.0078]) linear_extrude(0.0015) rr2(0.067, 0.145, 0.008);
    P("dark") translate([0, 0.064, 0.0085]) linear_extrude(0.0012) rr2(0.02, 0.006, 0.003);
}
if (v == 2) {                                   // Telsiz
    w = 0.06; d = 0.036; h = 0.13;
    P("body") soft(w, d, h, 0.012, 0.008, 2);
    P("rubber") {
        translate([-0.016, 0.004, h - 0.004]) cylinder(r1 = 0.008, r2 = 0.0055, h = 0.075, $fn = 12);
        translate([-0.016, 0.004, h + 0.071]) sphere(0.0065, $fn = 12);
        translate([w / 2 - 0.001, 0, 0.07]) cube([0.006, 0.016, 0.03], center = true);
    }
    P("dark") {
        translate([0.015, 0.002, h - 0.004]) cylinder(r = 0.008, h = 0.016, $fn = 14);
        for (i = [0 : 3]) translate([0, -d / 2, 0.022 + i * 0.011]) cube([0.038, 0.003, 0.005], center = true);
    }
    P("screen") translate([0, -d / 2, 0.096]) cube([0.036, 0.002, 0.022], center = true);
}
if (v == 3) {                                   // Oyun Kumandası
    P("body") {
        linear_extrude(0.004) offset(delta = -0.004) pad2();
        translate([0, 0, 0.004]) linear_extrude(0.014) pad2();
        translate([0, 0, 0.018]) linear_extrude(0.005) offset(delta = -0.005) pad2();
    }
    P("dark") translate([-0.04, 0.006, 0.022]) {
        cube([0.024, 0.008, 0.008], center = true);
        cube([0.008, 0.024, 0.008], center = true);
    }
    P("trim") for (a = [0 : 90 : 270]) translate([0.04 + 0.01 * cos(a), 0.006 + 0.01 * sin(a), 0.02]) cylinder(r = 0.0055, h = 0.006, $fn = 12);
    P("rubber") for (s = [-1, 1]) translate([s * 0.019, -0.016, 0.02]) {
        cylinder(r = 0.005, h = 0.006, $fn = 12);
        translate([0, 0, 0.006]) cylinder(r = 0.009, h = 0.004, $fn = 16);
    }
}
if (v == 4) {                                   // TV Kumandası
    w = 0.05; d = 0.19; h = 0.02;
    P("body") soft(w, d, h, 0.014, 0.007, 2);
    P("trim") translate([0, 0.035, h - 0.002]) difference() {
        cylinder(r = 0.016, h = 0.004, $fn = 20);
        translate([0, 0, -0.001]) cylinder(r = 0.008, h = 0.01, $fn = 16);
    }
    P("glowRed") translate([0.012, 0.078, h - 0.002]) cylinder(r = 0.005, h = 0.004, $fn = 12);
    P("rubber") {
        translate([0, 0.035, h - 0.002]) cylinder(r = 0.0055, h = 0.004, $fn = 12);
        for (i = [0 : 2], j = [0 : 3]) translate([(i - 1) * 0.013, -0.01 - j * 0.017, h - 0.002]) translate([0, 0, 0.002]) cube([0.009, 0.007, 0.004], center = true);
    }
}
if (v == 5) {                                   // Akıllı Saat Standı
    zc = 0.05; rp = 0.02;
    P("trim") {
        soft(0.07, 0.06, 0.012, 0.012, 0.004, 2);
        hull() { translate([0, 0.006, 0.01]) cube([0.03, 0.03, 0.004], center = true); translate([0, 0.004, zc]) xrod(0.03, 0.01, 12); }
        translate([0, 0, zc]) xrod(0.05, rp, 24);
    }
    P("body") translate([0, 0, zc]) rotate([0, 90, 0]) difference() {
        cylinder(r = rp + 0.004, h = 0.022, center = true, $fn = 28);
        cylinder(r = rp - 0.001, h = 0.03, center = true, $fn = 28);
    }
    P("dark") translate([0, -rp - 0.009, zc]) cube([0.04, 0.012, 0.046], center = true);
    P("screen") translate([0, -rp - 0.0155, zc]) rotate([90, 0, 0]) linear_extrude(0.0015, center = true) rr2(0.034, 0.04, 0.006);
}
if (v == 6) {                                   // Kulaklık Kutusu (open comm earpiece case)
    w = 0.064; d = 0.032; hb = 0.034;
    P("body") difference() {
        soft(w, d, hb, 0.016, 0.006, 2, $fn = 16);
        for (s = [-1, 1]) translate([s * 0.015, 0, 0.012]) cylinder(r = 0.0105, h = 0.03, $fn = 16);
    }
    P("trim") translate([0, d / 2, hb]) rotate([-100, 0, 0]) translate([0, -d / 2, 0]) soft(w, d, 0.012, 0.016, 0.004, 1, $fn = 16);
    P("white") for (s = [-1, 1]) translate([s * 0.015, 0, 0]) {
        translate([0, 0, 0.012]) cylinder(r = 0.006, h = 0.02, $fn = 12);
        translate([0, 0, hb + 0.002]) sphere(0.01, $fn = 14);
    }
    P("glowCyan") {
        for (s = [-1, 1]) translate([s * 0.015, 0, hb + 0.0105]) cylinder(r = 0.004, h = 0.002, $fn = 10);
        translate([0, -d / 2, 0.016]) rotate([90, 0, 0]) cylinder(r = 0.003, h = 0.002, center = true, $fn = 10);
    }
}
