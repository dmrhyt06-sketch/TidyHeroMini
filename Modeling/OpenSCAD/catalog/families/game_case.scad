// Family: game_case — game case, case stack, vinyl sleeve, board game box, card deck box, puzzle box, dice cup.
// Units: meters. Z up, front = -Y, origin = bottom-center. Parts: body (main color), trim (accent) + per variant.
include <../../lib/rounded.scad>
part = "all";
v = 0;

module bolt2(s) polygon(s * [[0.1, 1], [-0.45, -0.05], [-0.02, -0.05], [-0.25, -1], [0.45, 0.15], [0.02, 0.15], [0.3, 1]]);
module hexchev(r) {
    difference() { circle(r, $fn = 6); circle(r * 0.74, $fn = 6); }
    polygon(r * [[-0.55, 0.25], [0, -0.3], [0.55, 0.25], [0.55, -0.05], [0, -0.6], [-0.55, -0.05]]);
}
module piece(s) difference() {
    union() { square(s, center = true); translate([s / 2, 0]) circle(s * 0.2, $fn = 12); translate([0, s / 2]) circle(s * 0.2, $fn = 12); }
    translate([-s / 2, 0]) circle(s * 0.2, $fn = 12);
}
module gcase(cp = "body") {
    w = 0.135; d = 0.17; t = 0.014;
    P(cp) soft(w, d, t, 0.006, 0.002, 1, $fn = 12);
    P("paper") translate([0.004, 0, t - 0.0005]) linear_extrude(0.0015) square([w - 0.016, d - 0.01], center = true);
    P("trim") translate([0.004, 0.02, t + 0.0005]) linear_extrude(0.0015) { bolt2(0.04); translate([0, -0.065]) square([0.09, 0.016], center = true); }
}
module die(s) {
    P("white") translate([0, 0, 0]) soft(s, s, s, 0.004, 0.003, 1, $fn = 8);
    P("dark") {
        for (p = [[-1, -1], [1, 1], [0, 0], [-1, 1], [1, -1]]) translate([p[0] * s * 0.26, p[1] * s * 0.26, s - 0.0015]) cylinder(r = 0.0028, h = 0.002, $fn = 8);
        for (p = [[-1, 1], [1, -1]]) translate([p[0] * s * 0.26, -s / 2 + 0.0005, s / 2 + p[1] * s * 0.26]) rotate([90, 0, 0]) cylinder(r = 0.0028, h = 0.002, $fn = 8);
    }
}

if (v == 0) gcase();                            // Oyun Kutusu
if (v == 1) {                                   // Oyun Kutusu Yığını
    gcase();
    translate([0.006, 0.004, 0.0145]) rotate([0, 0, 7]) gcase("trim");
    translate([-0.004, -0.003, 0.029]) rotate([0, 0, -5]) gcase();
}
if (v == 2) {                                   // Plak Kılıfı
    s = 0.315;
    translate([-0.04, 0, 0]) {
        P("dark") translate([0.1, 0, 0.0015]) difference() { cylinder(r = 0.15, h = 0.003, $fn = 40); translate([0, 0, -0.001]) cylinder(r = 0.004, h = 0.01, $fn = 8); }
        P("trim") translate([0.1, 0, 0.0035]) difference() { cylinder(r = 0.05, h = 0.0015, $fn = 24); translate([0, 0, -0.001]) cylinder(r = 0.006, h = 0.01, $fn = 8); }
        P("body") translate([0, 0, 0]) difference() {
            linear_extrude(0.007) square(s, center = true);
            translate([0, 0, 0.0012]) linear_extrude(0.0045) translate([0.01, 0]) square([s, s - 0.01], center = true);
        }
        P("white") translate([-0.02, 0.02, 0.0065]) linear_extrude(0.0015) difference() { circle(0.09, $fn = 32); circle(0.065, $fn = 32); }
    }
}
if (v == 3) {                                   // Kutu Oyunu
    w = 0.30; d = 0.30; h = 0.07;
    P("trim") softtop(w - 0.006, d - 0.006, h - 0.01, 0.004, 0.001, 1, $fn = 8);
    P("body") translate([0, 0, 0.015]) soft(w, d, h - 0.015, 0.006, 0.003, 1, $fn = 12);
    P("paper") translate([0, 0, h - 0.0005]) linear_extrude(0.0015) {
        translate([0, 0.02]) hexchev(0.08);
        translate([0, -0.11]) square([0.2, 0.03], center = true);
    }
    P("white") translate([0.105, -0.105, h]) rotate([0, 0, 20]) translate([-0.0125, -0.0125, 0]) cube(0.025);
}
if (v == 4) {                                   // Kart Destesi Kutusu
    w = 0.068; d = 0.024; h = 0.094;
    P("body") difference() {
        translate([0, 0, h / 2]) cube([w, d, h], center = true);
        translate([0, 0, h]) cube([w - 0.004, d - 0.004, 0.02], center = true);
    }
    P("paper") translate([0, 0, h / 2 + 0.006]) cube([w - 0.006, d - 0.006, h], center = true);
    P("trim") {
        translate([0, d / 2 - 0.0015, h]) rotate([-35, 0, 0]) translate([0, 0, 0.012]) cube([w, 0.003, 0.024], center = true);
        translate([0, -d / 2 - 0.0005, h * 0.45]) rotate([90, 0, 0]) linear_extrude(0.0015) hexchev(0.022);
    }
}
if (v == 5) {                                   // Yapboz Kutusu
    w = 0.26; d = 0.19; h = 0.055;
    P("trim") softtop(w - 0.006, d - 0.006, h - 0.01, 0.004, 0.001, 1, $fn = 8);
    P("body") translate([0, 0, 0.02]) soft(w, d, h - 0.02, 0.006, 0.003, 1, $fn = 12);
    P("paper") translate([0, 0, h - 0.0005]) linear_extrude(0.0015) for (i = [0 : 1], j = [0 : 1]) translate([-0.03 + i * 0.062, -0.02 + j * 0.062]) piece(0.05);
    P("white") for (p = [[0.085, -0.055, 25], [0.095, 0.05, -40]]) translate([p[0], p[1], h]) rotate([0, 0, p[2]]) linear_extrude(0.004) piece(0.04);
}
if (v == 6) {                                   // Zar Kabı
    P("body") difference() {
        cylinder(r1 = 0.036, r2 = 0.042, h = 0.09, $fn = 24);
        translate([0, 0, 0.006]) cylinder(r1 = 0.032, r2 = 0.038, h = 0.09, $fn = 24);
    }
    P("trim") for (z = [0.008, 0.078]) translate([0, 0, z]) difference() {
        cylinder(r = 0.0365 + z * 0.067 + 0.002, h = 0.008, $fn = 24);
        translate([0, 0, -0.001]) cylinder(r = 0.034 + z * 0.067, h = 0.01, $fn = 24);
    }
    translate([0.066, -0.01, 0]) rotate([0, 0, 15]) die(0.024);
    translate([0.062, 0.026, 0]) rotate([0, 0, -20]) die(0.024);
}
