// Family: snack_pack — cereal box, snack bag, cookie jar, fruit bowl, energy bar box, soda 6-pack, popcorn bucket.
// Units: meters. Z up, front = -Y, origin = bottom-center. Parts: body (pack color) + per variant.
include <../../lib/rounded.scad>
part = "all";
v = 0;

module bolt2(s) polygon(s * [[0.1, 1], [-0.45, -0.05], [-0.02, -0.05], [-0.25, -1], [0.45, 0.15], [0.02, 0.15], [0.3, 1]]);
module zig(w, d, n) polygon(concat([[-w / 2, -d / 2], [w / 2, -d / 2]], [for (i = [0 : 2 * n]) [w / 2 - i * w / (2 * n), d / 2 + (i % 2) * 0.006]]));

if (v == 0) {                                   // Mısır Gevreği Kutusu
    w = 0.19; d = 0.07; h = 0.28;
    P("body") translate([0, 0, h / 2]) cube([w, d, h], center = true);
    P("trim") {
        translate([0, -d / 2 - 0.0005, h - 0.045]) cube([w - 0.02, 0.002, 0.05], center = true);
        translate([0, 0, h]) cube([w - 0.004, d - 0.004, 0.003], center = true);
    }
    P("white") translate([0, -d / 2 - 0.001, 0.1]) rotate([90, 0, 0]) linear_extrude(0.002, center = true) intersection() {
        circle(0.06, $fn = 28); translate([0, -0.05]) square([0.13, 0.1], center = true);
    }
    P("gemYellow") for (p = [[-0.03, 0.105], [0.0, 0.118], [0.032, 0.104], [-0.012, 0.13], [0.018, 0.134]])
        translate([p[0], -d / 2 - 0.004, p[1]]) rotate([90, 0, 0]) cylinder(r = 0.011, h = 0.004, center = true, $fn = 10);
}
if (v == 1) {                                   // Cips Paketi
    w = 0.16; L = 0.24; t = 0.055;
    P("body") hull() {
        translate([0, 0, t / 2]) scale([w / 2 * 0.95, L / 2 * 0.72, t / 2]) sphere(1, $fn = 18);
        for (s = [-1, 1]) translate([0, s * (L / 2 - 0.03), 0.014]) cube([w, 0.004, 0.006], center = true);
    }
    P("trim") for (s = [-1, 1]) translate([0, s * (L / 2 - 0.016), 0.011]) linear_extrude(0.006) rotate([0, 0, s > 0 ? 0 : 180]) zig(w, 0.026, 10);
    P("white") translate([0, 0, t - 0.006]) linear_extrude(0.007) scale([1, 0.7]) circle(0.045, $fn = 24);
}
if (v == 2) {                                   // Kurabiye Kavanozu
    r = 0.062; h = 0.15;
    P("glass") difference() {
        cylinder(r = r, h = h, $fn = 28);
        translate([0, 0, 0.006]) cylinder(r = r - 0.004, h = h, $fn = 28);
    }
    P("body") translate([0, 0, h - 0.004]) {
        cylinder(r = r + 0.005, h = 0.018, $fn = 28);
        translate([0, 0, 0.018]) cylinder(r1 = r * 0.8, r2 = r * 0.5, h = 0.014, $fn = 24);
        translate([0, 0, 0.04]) sphere(0.014, $fn = 14);
    }
    P("lightWood") for (i = [0 : 5]) translate([(i % 2 - 0.5) * 0.02, (i % 3 - 1) * 0.012, 0.016 + i * 0.019]) rotate([i * 9 - 20, i * 5 - 10, 0]) cylinder(r = 0.034, h = 0.011, $fn = 14);
}
if (v == 3) {                                   // Meyve Kasesi
    P("body") rotate_extrude($fn = 28) polygon([[0, 0], [0.05, 0], [0.052, 0.008], [0.11, 0.06], [0.104, 0.062], [0.046, 0.016], [0, 0.016]]);
    P("gemRed") for (p = [[-0.035, -0.02, 0.052], [0.03, 0.03, 0.058]]) translate(p) {
        sphere(0.034, $fn = 12);
    }
    P("gemYellow") {
        for (p = [[0.04, -0.035, 0.05], [-0.04, 0.04, 0.05]]) translate(p) scale([1, 1, 0.92]) sphere(0.031, $fn = 12);
        for (i = [0 : 2]) hull() for (j = [i, i + 1]) translate([0.07 * cos(200 + j * 30) + 0.0, 0.07 * sin(200 + j * 30), 0.085 + 0.012 * sin(j * 60)]) sphere(0.013, $fn = 8);
    }
    P("plant") for (p = [[-0.035, -0.02, 0.086], [0.03, 0.03, 0.092]]) translate(p) {
        cylinder(r = 0.003, h = 0.012, $fn = 6);
        translate([0.008, 0, 0.008]) rotate([0, 30, 0]) scale([1, 0.5, 0.2]) sphere(0.01, $fn = 8);
    }
}
if (v == 4) {                                   // Enerji Bar Kutusu
    w = 0.2; d = 0.08; h = 0.055;
    P("body") difference() {
        translate([0, 0, h / 2]) cube([w, d, h], center = true);
        translate([0, 0, h / 2 + 0.004]) cube([w - 0.006, d - 0.006, h], center = true);
        translate([0, -d / 2, h]) cube([w - 0.02, 0.02, 0.05], center = true);
    }
    P("trim") for (i = [0 : 6]) translate([-0.075 + i * 0.025, 0.004, 0.003]) {
        translate([0, 0, 0.04]) cube([0.021, 0.062, 0.08], center = true);
    }
    P("white") {
        for (i = [0 : 6]) translate([-0.075 + i * 0.025, 0.004, 0.083]) cube([0.022, 0.064, 0.006], center = true);
        translate([0, -d / 2 - 0.0005, 0.017]) rotate([90, 0, 0]) linear_extrude(0.0015, center = true) bolt2(0.014);
    }
}
if (v == 5) {                                   // Altılı Kutu İçecek
    r = 0.033; h = 0.122; sx = 0.068; sy = 0.068;
    for (i = [-1 : 1], j = [0 : 1]) translate([i * sx, (j - 0.5) * sy, 0]) {
        P("body") cylinder(r = r, h = h - 0.008, $fn = 16);
        P("metal") translate([0, 0, h - 0.008]) cylinder(r1 = r, r2 = r - 0.004, h = 0.008, $fn = 16);
    }
    P("trim") {
        difference() {
            translate([0, 0, 0.04]) cube([3 * sx + 0.008, 2 * sy + 0.008, 0.08], center = true);
            translate([0, 0, 0.045]) cube([3 * sx, 2 * sy, 0.09], center = true);
        }
        translate([0, 0, 0.085]) difference() {
            cube([3 * sx * 0.7, 0.006, 0.17], center = true);
            translate([0, 0, 0.055]) cube([0.08, 0.02, 0.024], center = true);
        }
    }
}
if (v == 6) {                                   // Patlamış Mısır Kovası
    r1 = 0.055; r2 = 0.075; h = 0.15;
    P("body") difference() {
        cylinder(r1 = r1, r2 = r2, h = h, $fn = 24);
        translate([0, 0, 0.006]) cylinder(r1 = r1 - 0.004, r2 = r2 - 0.004, h = h, $fn = 24);
    }
    P("white") linear_extrude(h, scale = r2 / r1) for (a = [0 : 60 : 300]) rotate(a) intersection() {
        difference() { circle(r1 + 0.0012, $fn = 24); circle(r1 - 0.002, $fn = 24); }
        polygon([[0, 0], [0.1 * cos(-11), 0.1 * sin(-11)], [0.1 * cos(11), 0.1 * sin(11)]]);
    }
    P("cream") translate([0, 0, h - 0.012]) {
        scale([1, 1, 0.45]) sphere(r2 - 0.006, $fn = 16);
        for (i = [0 : 8]) let(a = i * 137, rr = 0.012 + (i % 3) * 0.02)
            translate([rr * cos(a), rr * sin(a), 0.03 - rr * 0.35]) sphere(0.016, $fn = 8);
    }
}
