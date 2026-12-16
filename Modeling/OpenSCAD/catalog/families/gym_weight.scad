// Family: gym_weight — training room weights.
// Units: meters. Z up, front = -Y, origin = bottom-center, resting on the floor/rack.
// Parts: body (item color), trim (accent), metal / rubber where noted.
include <../../lib/rounded.scad>
part = "all";
v = 0;

// [kind, main radius / size]
// kinds: 0 round dumbbell, 1 kettlebell, 2 weight plate, 3 hex dumbbell, 4 ankle weight, 5 medicine ball w/ handles
V = [
    [0, 0.055],   // 0 Dambıl
    [1, 0.085],   // 1 Kettlebell
    [2, 0.150],   // 2 Ağırlık Plakası
    [3, 0.060],   // 3 Altıgen Dambıl
    [4, 0.060],   // 4 Ayak Ağırlığı
    [5, 0.120],   // 5 Tutmalı Sağlık Topu
];
k = V[v][0]; R = V[v][1];

if (k == 0) {   // round dumbbell lying along X
    translate([0, 0, R]) {
        P("body") for (sx = [-1, 1]) {
            translate([sx * 0.105, 0, 0]) xrod(0.04, R, 28);
            translate([sx * 0.07, 0, 0]) xrod(0.026, R * 0.8, 28);
        }
        P("metal") {
            xrod(0.29, 0.012, 14);
            for (sx = [-1, 1]) translate([sx * 0.0505, 0, 0]) xrod(0.014, 0.02, 16);
        }
        P("rubber") xrod(0.085, 0.0155, 16);
    }
}
if (k == 1) {   // kettlebell: flattened ball + arched handle
    cut = 0.014;
    P("body") {
        intersection() {
            translate([0, 0, R - cut]) sphere(R, $fn = 24);
            translate([0, 0, 0.2]) cube(0.4, center = true);
        }
        for (sx = [-1, 1]) rod([sx * 0.045, 0, R + 0.03], [sx * 0.05, 0, R + 0.1], 0.014, 16);
        rod([-0.05, 0, R + 0.1], [0.05, 0, R + 0.1], 0.014, 16);
    }
    P("trim") translate([0, -R + 0.008, R - cut]) rotate([90, 0, 0]) cylinder(r = 0.03, h = 0.012, $fn = 20);   // label disc
}
if (k == 2) {   // weight plate lying flat
    h = 0.03;
    P("body") difference() {
        cylinder(r = R, h = h, $fn = 40);
        translate([0, 0, -0.01]) cylinder(r = 0.028, h = 0.1, $fn = 20);
        translate([0, 0, h - 0.007]) difference() { cylinder(r = R - 0.022, h = 0.02, $fn = 40); cylinder(r = 0.055, h = 0.05, $fn = 28); }
        for (a = [90, 210, 330]) rotate([0, 0, a]) translate([0.098, 0, -0.01]) hull() {
            rotate([0, 0, 90]) translate([-0.022, 0, 0]) cylinder(r = 0.013, h = 0.1, $fn = 14);
            rotate([0, 0, 90]) translate([0.022, 0, 0]) cylinder(r = 0.013, h = 0.1, $fn = 14);
        }
    }
    P("metal") difference() {
        cylinder(r = 0.038, h = h + 0.003, $fn = 24);
        translate([0, 0, -0.01]) cylinder(r = 0.026, h = 0.1, $fn = 20);
    }
}
if (k == 3) {   // hex dumbbell: hex heads with a flat face down
    fz = R * cos(30);
    translate([0, 0, fz]) {
        P("body") for (sx = [-1, 1]) translate([sx * 0.1, 0, 0]) rotate([30, 0, 0]) xrod(0.07, R, 6);
        P("metal") xrod(0.14, 0.016, 16);
        P("trim") for (sx = [-1, 1]) translate([sx * 0.137, 0, 0]) rotate([30, 0, 0]) xrod(0.006, R * 0.55, 6);
    }
}
if (k == 4) {   // ankle weight lying flat: row of sand pods, strap tab + D-ring
    n = 5; pw = 0.058;
    P("body") for (i = [0 : n - 1]) translate([(i - (n - 1) / 2) * pw, 0, 0]) soft(pw + 0.006, 0.09, 0.034, 0.016, 0.012, 1, $fn = 16);
    P("trim") {
        translate([n * pw / 2 + 0.035, 0, 0]) soft(0.08, 0.07, 0.01, 0.015, 0.003, 1);
        translate([0, 0, 0.034]) cube([n * pw * 0.85, 0.028, 0.008], center = true);
    }
    P("metal") translate([-n * pw / 2 - 0.016, 0, 0.007]) scale([0.9, 1.2, 1]) difference() {
        cylinder(r = 0.022, h = 0.007, $fn = 18);
        translate([0.006, 0, -0.01]) cylinder(r = 0.014, h = 0.03, $fn = 18);
    }
}
if (k == 5) {   // medicine ball with two side handles
    cut = 0.016;
    P("body") intersection() {
        translate([0, 0, R - cut]) sphere(R, $fn = 24);
        translate([0, 0, 0.25]) cube(0.5, center = true);
    }
    P("trim") for (sx = [-1, 1]) translate([sx * (R - 0.01), 0, R - cut]) difference() {
        hull() {
            translate([sx * 0.025, 0, 0]) rotate([90, 0, 0]) cylinder(r = 0.032, h = 0.09, center = true, $fn = 16);
            translate([-sx * 0.01, 0, 0]) cube([0.01, 0.1, 0.07], center = true);
        }
        translate([sx * 0.026, 0, 0]) cube([0.022, 0.07, 0.2], center = true);
    }
}
