// Family: desk_clock — alarm clock with bells, digital clock, mantel clock, hourglass, lamp-clock, cube clock.
// Units: meters. Z up, front = -Y, origin = bottom-center. Parts: body (case color), trim (accents) + per variant.
include <../../lib/rounded.scad>
part = "all";
v = 0;

// Clock face facing -Y: centered at local origin (XZ), front face at y = y0.
module face(r, y0) {
    P("white") translate([0, y0 + 0.003, 0]) rotate([90, 0, 0]) cylinder(r = r, h = 0.003, $fn = 28);
    P("dark") translate([0, y0, 0]) rotate([90, 0, 0]) linear_extrude(0.0015) {
        circle(r * 0.1, $fn = 10);
        rotate(-55) translate([-r * 0.05, 0]) square([r * 0.1, r * 0.5]);
        rotate(170) translate([-r * 0.04, 0]) square([r * 0.08, r * 0.75]);
        for (a = [0 : 90 : 270]) rotate(a) translate([0, r * 0.82]) square([r * 0.08, r * 0.16], center = true);
    }
}

// 7-segment digit (h tall), segments: a b c d e f g
module seg7(n, h) {
    t = h * 0.16; w = h * 0.55;
    S = [[1,1,1,1,1,1,0],[0,1,1,0,0,0,0],[1,1,0,1,1,0,1],[1,1,1,1,0,0,1],[0,1,1,0,0,1,1],
         [1,0,1,1,0,1,1],[1,0,1,1,1,1,1],[1,1,1,0,0,0,0],[1,1,1,1,1,1,1],[1,1,1,1,0,1,1]][n];
    pos = [[0, h / 2, 1], [w / 2, h / 4, 0], [w / 2, -h / 4, 0], [0, -h / 2, 1], [-w / 2, -h / 4, 0], [-w / 2, h / 4, 0], [0, 0, 1]];
    for (i = [0 : 6]) if (S[i] == 1) translate([pos[i][0], pos[i][1]])
        if (pos[i][2] == 1) square([w - t * 0.6, t], center = true); else square([t, h / 2 - t * 0.6], center = true);
}

if (v == 0) {                                   // Çanlı Çalar Saat
    r = 0.05; d = 0.036; zc = 0.062;
    P("body") translate([0, 0, zc]) rotate([90, 0, 0]) cylinder(r = r, h = d, center = true, $fn = 32);
    translate([0, 0, zc]) face(r - 0.007, -d / 2 - 0.002);
    P("trim") {
        for (s = [-1, 1]) {
            translate([s * r * sin(38), 0, zc + r * cos(38)]) rotate([0, s * 38, 0]) {
                cylinder(r = 0.004, h = 0.012, $fn = 8);
                translate([0, 0, 0.008]) intersection() { sphere(0.022, $fn = 18); translate([0, 0, 0.015]) cube(0.044, center = true); }
            }
            rod([s * r * 0.55, 0, zc - r * 0.75], [s * r * 0.85, 0, 0.006], 0.006, 10);
        }
        translate([0, 0, zc + r - 0.004]) cylinder(r = 0.004, h = 0.03, $fn = 8);
        translate([0, 0, zc + r + 0.026]) xrod(0.02, 0.005, 8);
    }
}
if (v == 1) {                                   // Dijital Saat
    W = 0.13; ang = atan(0.012 / 0.065);
    P("body") rotate([90, 0, 90]) linear_extrude(W, center = true) offset(r = 0.004, $fn = 12) offset(delta = -0.004)
        polygon([[-0.03, 0], [0.03, 0], [0.03, 0.066], [-0.018, 0.066]]);
    translate([0, -0.03, 0]) rotate([-ang, 0, 0]) {
        P("dark") translate([0, 0, 0.034]) cube([0.112, 0.004, 0.046], center = true);
        P("glowRed") translate([0, -0.002, 0.034]) rotate([90, 0, 0]) linear_extrude(0.0015) {
            translate([-0.038, 0]) seg7(1, 0.028);
            translate([-0.016, 0]) seg7(2, 0.028);
            for (z = [-0.006, 0.006]) translate([0, z]) square(0.004, center = true);
            translate([0.016, 0]) seg7(3, 0.028);
            translate([0.038, 0]) seg7(0, 0.028);
        }
    }
    P("trim") translate([0.03, 0.006, 0.066]) cube([0.03, 0.016, 0.008], center = true);
}
if (v == 2) {                                   // Ahşap Masa Saati (arched mantel clock)
    w = 0.14; d = 0.06; hb = 0.012;
    P("trim") soft(w + 0.025, d + 0.015, hb, 0.006, 0.003, 1);
    P("body") translate([0, d / 2, hb]) rotate([90, 0, 0]) linear_extrude(d) {
        translate([-w / 2, 0]) square([w, 0.1]);
        translate([0, 0.1]) scale([1, 0.55]) circle(w / 2, $fn = 32);
    }
    translate([0, 0, hb + 0.1]) face(0.042, -d / 2 - 0.001);
}
if (v == 3) {                                   // Kum Saati
    R = 0.045; H = 0.17; pt = 0.012;
    P("body") { cylinder(r = R, h = pt, $fn = 24); translate([0, 0, H - pt]) cylinder(r = R, h = pt, $fn = 24); }
    P("trim") for (a = [90, 210, 330]) translate([0.037 * cos(a), 0.037 * sin(a), pt]) cylinder(r = 0.005, h = H - 2 * pt, $fn = 10);
    P("glass") rotate_extrude($fn = 20) polygon([[0, pt], [0.028, pt], [0.032, 0.04], [0.024, 0.068], [0.005, 0.085],
        [0.024, 0.102], [0.032, 0.13], [0.028, H - pt], [0, H - pt]]);
    P("cream") {
        translate([0, 0, pt]) cylinder(r1 = 0.029, r2 = 0.008, h = 0.035, $fn = 20);
        translate([0, 0, 0.088]) cylinder(r1 = 0.006, r2 = 0.026, h = 0.024, $fn = 20);
    }
}
if (v == 4) {                                   // Lambalı Saat
    w = 0.11; d = 0.08; h = 0.075;
    P("body") soft(w, d, h, 0.012, 0.008, 2);
    translate([0, 0, h / 2]) face(0.028, -d / 2 - 0.001);
    P("trim") {
        translate([0, 0.01, h - 0.002]) cylinder(r = 0.005, h = 0.07, $fn = 10);
        translate([0, 0.01, h + 0.06]) difference() {
            cylinder(r1 = 0.055, r2 = 0.032, h = 0.06, $fn = 28);
            translate([0, 0, -0.001]) cylinder(r1 = 0.05, r2 = 0.027, h = 0.062, $fn = 28);
        }
    }
}
if (v == 5) {                                   // Küp Saat
    s = 0.09;
    P("body") soft(s, s, s, 0.012, 0.012, 2);
    translate([0, 0, s / 2]) face(0.032, -s / 2 - 0.002);
    P("trim") translate([0, -s / 2 - 0.0005, s / 2]) rotate([90, 0, 0]) difference() {
        cylinder(r = 0.038, h = 0.004, center = true, $fn = 28);
        cylinder(r = 0.031, h = 0.01, center = true, $fn = 28);
    }
}
