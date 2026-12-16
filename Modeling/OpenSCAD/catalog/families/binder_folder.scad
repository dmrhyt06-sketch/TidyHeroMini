// Family: binder_folder — ring binder, document folder, clipboard, file tray, mission dossier, envelope stack,
// expanding file, magazine holder. Units: meters. Z up, front = -Y, origin = bottom-center.
// Parts: body (main color), trim (accents), paper + per variant.
include <../../lib/rounded.scad>
part = "all";
v = 0;

module hexchev(r) {
    difference() { circle(r, $fn = 6); circle(r * 0.74, $fn = 6); }
    polygon(r * [[-0.55, 0.25], [0, -0.3], [0.55, 0.25], [0.55, -0.05], [0, -0.6], [-0.55, -0.05]]);
}

if (v == 0) {                                   // Halkalı Klasör (standing, spine to the front)
    W = 0.075; D = 0.29; H = 0.32; c = 0.004;
    P("body") {
        for (s = [-1, 1]) translate([s * (W / 2 - c / 2), 0, H / 2]) cube([c, D, H], center = true);
        translate([0, -D / 2 + c / 2, H / 2]) cube([W, c, H], center = true);
    }
    P("paper") {
        translate([0, 0.004, H / 2]) cube([W - 0.016, D - 0.02, H - 0.016], center = true);
        translate([0, -D / 2 - 0.0005, 0.2]) cube([W * 0.7, 0.002, 0.12], center = true);
    }
    P("trim") translate([0, -D / 2 - 0.0005, 0.065]) rotate([90, 0, 0]) difference() {
        cylinder(r = 0.019, h = 0.004, center = true, $fn = 24);
        cylinder(r = 0.012, h = 0.01, center = true, $fn = 24);
    }
    P("metal") for (z = [0.1, 0.22]) translate([-W / 2 + 0.012, 0, z]) rotate([0, 90, 0]) intersection() {
        torus(0.016, 0.0035, 20, 6);
        translate([0, 0, 0]) cube([0.05, 0.05, 0.02], center = true);
    }
}
if (v == 1) {                                   // Belge Dosyası (flat)
    w = 0.24; d = 0.32;
    P("body") { linear_extrude(0.003) square([w, d], center = true); translate([-0.004, -0.006, 0.009]) linear_extrude(0.003) square([w - 0.008, d - 0.012], center = true); }
    P("paper") for (i = [0 : 2]) translate([0.004 - i * 0.004, 0.012 + i * 0.008, 0.003 + i * 0.002]) linear_extrude(0.002) square([0.21, 0.297], center = true);
    P("trim") translate([w / 2, 0.07, 0.009]) linear_extrude(0.003) rr2(0.04, 0.06, 0.008);
}
if (v == 2) {                                   // Klipsli Pano
    w = 0.23; d = 0.32;
    P("body") soft(w, d, 0.006, 0.012, 0.002, 1);
    P("paper") translate([0, -0.012, 0.006]) linear_extrude(0.002) square([0.21, 0.28], center = true);
    P("metal") translate([0, d / 2 - 0.03, 0.006]) {
        translate([0, 0, 0]) linear_extrude(0.005) rr2(0.1, 0.032, 0.008);
        translate([0, 0.004, 0.011]) xrod(0.07, 0.007, 14);
        hull() { translate([0, 0.004, 0.011]) xrod(0.05, 0.003, 8); translate([0, -0.03, 0.003]) cube([0.05, 0.004, 0.003], center = true); }
    }
    P("trim") translate([0, -0.06, 0.007]) for (i = [0 : 4]) translate([-0.02, i * 0.035, 0]) linear_extrude(0.0015) square([0.14, 0.006], center = true);
}
if (v == 3) {                                   // Evrak Rafı
    w = 0.26; d = 0.34; h = 0.07;
    P("body") difference() {
        softtop(w, d, h, 0.01, 0.004, 2);
        translate([0, 0, 0.006]) linear_extrude(h) rr2(w - 0.012, d - 0.012, 0.006);
        translate([0, -d / 2, h + 0.01]) scale([1, 1, 0.8]) xrod(0.12, 0.05, 24);
    }
    P("paper") for (i = [0 : 2]) translate([i * 0.004 - 0.004, i * 0.003, 0.006 + i * 0.006]) rotate([0, 0, i * 3 - 3]) linear_extrude(0.006) square([0.21, 0.297], center = true);
}
if (v == 4) {                                   // Görev Dosyası (dossier with strap + clasp)
    w = 0.24; d = 0.31; t = 0.022;
    P("body") soft(w, d, t, 0.008, 0.003, 2);
    P("trim") translate([-0.01, 0.04, t - 0.0005]) linear_extrude(0.002) hexchev(0.05);
    P("leather") translate([0, -0.07, t / 2]) difference() {
        cube([w + 0.004, 0.03, t + 0.004], center = true);
        cube([w - 0.002, 0.04, t - 0.0005], center = true);
    }
    P("gold") translate([w / 2 + 0.002, -0.07, t / 2]) cube([0.008, 0.04, t + 0.008], center = true);
}
if (v == 5) {                                   // Zarf Destesi
    ew = 0.23; ed = 0.12; et = 0.005; n = 4;
    for (i = [0 : n - 1]) translate([0, 0, i * et]) rotate([0, 0, (i % 2 == 0 ? 1 : -1) * (2 + i * 1.5)])
        P("body") linear_extrude(et) square([ew, ed], center = true);
    rotate([0, 0, ((n - 1) % 2 == 0 ? 1 : -1) * (2 + (n - 1) * 1.5)]) {
        P("trim") translate([0, 0, n * et]) linear_extrude(0.0015) polygon([[-ew / 2, ed / 2], [ew / 2, ed / 2], [0, -ed * 0.08]]);
    }
    P("rubber") translate([0.06, 0, n * et / 2]) difference() {
        cube([0.008, ed + 0.03, n * et + 0.004], center = true);
        cube([0.02, ed + 0.022, n * et - 0.0005], center = true);
    }
}
if (v == 6) {                                   // Körüklü Dosya (standing)
    W = 0.30; D = 0.05; H = 0.23;
    P("body") {
        translate([0, 0, H / 2]) cube([W, D, H], center = true);
        hull() {
            translate([0, 0, H]) cube([W, D, 0.002], center = true);
            translate([0, -D / 2 - 0.002, H - 0.07]) cube([W, 0.004, 0.002], center = true);
        }
    }
    P("trim") {
        for (s = [-1, 1]) translate([s * W / 2, 0, 0.004]) linear_extrude(H - 0.008) polygon(
            [for (i = [0 : 6]) [s * (i % 2) * 0.008, -D / 2 + i * D / 6], [0, D / 2], [0, -D / 2]]);
        translate([0, -D / 2 - 0.004, H - 0.072]) rotate([90, 0, 0]) cylinder(r = 0.012, h = 0.006, center = true, $fn = 16);
    }
    P("dark") translate([0, 0, H]) intersection() {
        rotate([90, 0, 0]) scale([1.8, 1, 1]) torus(0.025, 0.005, 24, 8);
        translate([0, 0, 0.04]) cube([0.2, 0.02, 0.08], center = true);
    }
}
if (v == 7) {                                   // Dergi Kutusu
    W = 0.10; D = 0.25; H = 0.30; c = 0.005;
    P("body") difference() {
        translate([0, 0, H / 2]) cube([W, D, H], center = true);
        translate([0, 0, H / 2 + c]) cube([W - 2 * c, D - 2 * c, H], center = true);
        translate([0, -D / 2, 0.13]) rotate([atan(0.17 / (D - 0.07)), 0, 0]) translate([0, 0.2, 0.25]) cube([0.3, 0.6, 0.5], center = true);
        translate([0, D / 2, H - 0.04]) rotate([90, 0, 0]) cylinder(r = 0.018, h = 0.02, center = true, $fn = 20);
    }
    P("paper") for (i = [0 : 2]) translate([-0.028 + i * 0.026, 0.002, c]) rotate([0, -6 + i * 4, 0]) translate([0, 0, 0.12]) cube([0.018, D - 0.03, 0.24], center = true);
    P("trim") translate([0, -D / 2 - 0.001, 0.06]) cube([0.06, 0.002, 0.05], center = true);
}
