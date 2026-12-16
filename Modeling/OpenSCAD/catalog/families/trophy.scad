// Family: trophy — handled cup, column trophy, bolt, globe, wings, medal on stand, plaque, flame.
// Units: meters. Z up, front = -Y, origin = bottom-center. Parts: body (award metal color), trim (plate/accents), dark (base) + per variant.
include <../../lib/rounded.scad>
part = "all";
v = 0;

module base(w, d, h, plate = true) {
    P("dark") soft(w, d, h, 0.006, 0.003, 1);
    if (plate) P("trim") translate([0, -d / 2 + 0.001, h / 2]) rotate([90, 0, 0]) linear_extrude(0.003) rr2(w * 0.6, h * 0.5, 0.003);
}
module bolt2(s) polygon(s * [[0.1, 1], [-0.45, -0.05], [-0.02, -0.05], [-0.25, -1], [0.45, 0.15], [0.02, 0.15], [0.3, 1]]);
module cup(s = 1) scale(s) {
    rotate_extrude($fn = 20) polygon([[0, 0], [0.026, 0], [0.026, 0.006], [0.009, 0.014], [0.007, 0.038], [0.016, 0.048],
        [0.036, 0.066], [0.045, 0.095], [0.048, 0.125], [0.043, 0.125], [0.040, 0.098], [0.032, 0.076], [0, 0.068]]);
}
module stem(h, r = 0.008) cylinder(r1 = r * 1.6, r2 = r, h = h, $fn = 16);

if (v == 0) {                                   // Kulplu Kupa
    base(0.085, 0.085, 0.035);
    translate([0, 0, 0.035]) {
        P("body") {
            cup(1.05);
            for (s = [-1, 1]) translate([s * 0.047, 0, 0.098]) intersection() {
                rotate([90, 0, 0]) scale([1, 1.3, 1]) torus(0.02, 0.0055, 20, 8);
                translate([s * 0.03, 0, 0]) cube([0.06, 0.02, 0.08], center = true);
            }
        }
    }
}
if (v == 1) {                                   // Sütunlu Kupa
    P("dark") { soft(0.15, 0.11, 0.03, 0.006, 0.003, 1); translate([0, 0, 0.115]) soft(0.13, 0.09, 0.016, 0.006, 0.003, 1); }
    P("trim") {
        for (x = [-1, 1], y = [-1, 1]) translate([x * 0.05, y * 0.03, 0.03]) cylinder(r = 0.007, h = 0.085, $fn = 12);
        translate([0, -0.055 + 0.001, 0.015]) rotate([90, 0, 0]) linear_extrude(0.003) rr2(0.09, 0.016, 0.003);
    }
    P("body") translate([0, 0, 0.131]) cup(0.85);
}
if (v == 2) {                                   // Yıldırım Kupası
    base(0.09, 0.07, 0.04);
    P("body") translate([0, 0.01, 0.04 + 0.08]) rotate([90, 0, 0]) linear_extrude(0.022) bolt2(0.08);
}
if (v == 3) {                                   // Küre Kupası
    base(0.09, 0.09, 0.035);
    P("trim") translate([0, 0, 0.035]) stem(0.04);
    translate([0, 0, 0.125]) {
        P("body") sphere(0.05, $fn = 20);
        P("trim") rotate([0, 23, 0]) torus(0.058, 0.0045, 24, 6);
    }
}
if (v == 4) {                                   // Kanat Kupası
    base(0.12, 0.07, 0.035);
    P("trim") translate([0, 0, 0.035]) stem(0.05);
    translate([0, 0.006, 0.072]) rotate([90, 0, 0]) {
        P("body") linear_extrude(0.012) for (s = [-1, 1]) scale([s, 1]) {
            for (i = [0 : 3]) hull() {
                translate([0.012, 0.02 + i * 0.006]) circle(0.008, $fn = 12);
                translate([0.03 + i * 0.022, 0.03 + i * 0.03]) circle(0.007 + i * 0.001, $fn = 12);
            }
        }
        P("trim") translate([0, 0.032, -0.003]) linear_extrude(0.018) circle(0.022, $fn = 6);
    }
}
if (v == 5) {                                   // Standlı Madalya
    P("dark") soft(0.11, 0.05, 0.02, 0.006, 0.003, 1);
    P("trim") {
        for (s = [-1, 1]) translate([s * 0.045, 0, 0.02]) cylinder(r = 0.005, h = 0.13, $fn = 12);
        translate([0, 0, 0.148]) xrod(0.1, 0.006, 12);
    }
    P("fabric") for (s = [-1, 1]) hull() {
        translate([s * 0.022, 0, 0.148]) cube([0.018, 0.004, 0.004], center = true);
        translate([s * 0.006, -0.002, 0.085]) cube([0.012, 0.004, 0.004], center = true);
    }
    translate([0, -0.004, 0.06]) rotate([90, 0, 0]) {
        P("body") { cylinder(r = 0.032, h = 0.008, center = true, $fn = 28); translate([0, 0.032, 0]) cube([0.022, 0.01, 0.008], center = true); }
        P("trim") translate([0, 0, 0.003]) linear_extrude(0.003) circle(0.021, $fn = 6);
    }
}
if (v == 6) {                                   // Plaket Ödülü
    base(0.17, 0.08, 0.03, false);
    translate([0, 0.006, 0.026]) rotate([-12, 0, 0]) {
        P("body") translate([0, 0.006, 0]) rotate([90, 0, 0]) linear_extrude(0.014) translate([0, 0.075]) rr2(0.15, 0.15, 0.02);
        P("trim") {
            translate([0, -0.008 + 0.0005, 0]) rotate([90, 0, 0]) linear_extrude(0.003) translate([0, 0.087]) rr2(0.11, 0.08, 0.008);
            translate([0, -0.008 + 0.0005, 0]) rotate([90, 0, 0]) linear_extrude(0.003) translate([0, 0.025]) rr2(0.09, 0.016, 0.004);
        }
    }
}
if (v == 7) {                                   // Alev Kupası
    P("dark") cylinder(r1 = 0.045, r2 = 0.04, h = 0.035, $fn = 28);
    P("trim") translate([0, 0, 0.035]) cylinder(r1 = 0.03, r2 = 0.02, h = 0.015, $fn = 28);
    P("body") translate([0, 0, 0.048]) for (a = [0, 90]) rotate([0, 0, a]) rotate([90, 0, 0]) linear_extrude(0.016, center = true) {
        hull() { translate([0, 0.032]) circle(0.03, $fn = 20); translate([0.005, 0.135]) circle(0.004, $fn = 8); }
        hull() { translate([0.02, 0.035]) circle(0.014, $fn = 12); translate([0.038, 0.095]) circle(0.004, $fn = 8); }
        hull() { translate([-0.02, 0.035]) circle(0.014, $fn = 12); translate([-0.035, 0.085]) circle(0.004, $fn = 8); }
    }
}
