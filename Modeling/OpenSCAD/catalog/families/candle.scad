// Family: candle — pillar, jar candle, taper in holder, tealight trio, lantern, twisted candle, bowl candle.
// Units: meters. Z up, front = -Y, origin = bottom-center. Parts: body (wax), glowYellow (flame) + per variant.
include <../../lib/rounded.scad>
part = "all";
v = 0;

module flame(z, s = 1, wick = true) {
    P("glowYellow") translate([0, 0, z + 0.006 * s + 0.004]) hull() {
        sphere(0.0055 * s, $fn = 10);
        translate([0, 0, 0.016 * s]) sphere(0.0008, $fn = 6);
    }
    if (wick) P("dark") translate([0, 0, z - 0.002]) cylinder(r = 0.0025, h = 0.008, $fn = 6);
}

if (v == 0) {                                   // Kalın Mum
    r = 0.036; h = 0.1;
    P("body") difference() {
        cylinder(r = r, h = h, $fn = 28);
        translate([0, 0, h - 0.006]) cylinder(r1 = r - 0.012, r2 = r - 0.004, h = 0.0061, $fn = 28);
    }
    flame(h - 0.006);
}
if (v == 1) {                                   // Kavanoz Mum
    r = 0.04; h = 0.095;
    P("glass") difference() {
        cylinder(r = r, h = h, $fn = 28);
        translate([0, 0, 0.006]) cylinder(r = r - 0.004, h = h, $fn = 28);
    }
    P("body") translate([0, 0, 0.006]) cylinder(r = r - 0.0042, h = 0.058, $fn = 28);
    flame(0.064);
}
if (v == 2) {                                   // Şamdanlı İnce Mum
    P("metal") {
        cylinder(r1 = 0.05, r2 = 0.046, h = 0.008, $fn = 28);
        translate([0, 0, 0.006]) difference() {
            cylinder(r1 = 0.046, r2 = 0.052, h = 0.01, $fn = 28);
            translate([0, 0, 0.004]) cylinder(r1 = 0.042, r2 = 0.048, h = 0.01, $fn = 28);
        }
        translate([0, 0, 0.008]) cylinder(r1 = 0.016, r2 = 0.012, h = 0.03, $fn = 16);
        translate([0.058, 0, 0.012]) rotate([90, 0, 0]) torus(0.012, 0.004, 16, 6);
    }
    P("body") translate([0, 0, 0.036]) cylinder(r1 = 0.0105, r2 = 0.009, h = 0.17, $fn = 14);
    flame(0.206, 0.85);
}
if (v == 3) {                                   // Üçlü Tealight
    P("trim") soft(0.17, 0.07, 0.01, 0.03, 0.004, 2);
    for (x = [-0.052, 0, 0.052]) translate([x, 0, 0.01]) {
        P("metal") difference() {
            cylinder(r = 0.02, h = 0.016, $fn = 20);
            translate([0, 0, 0.012]) cylinder(r = 0.0185, h = 0.01, $fn = 20);
        }
        P("body") cylinder(r = 0.0186, h = 0.0142, $fn = 20);
        flame(0.0142, 0.8, false);
    }
}
if (v == 4) {                                   // Fener
    w = 0.1; h = 0.17; ft = 0.008;
    P("body") {
        soft(w + 0.012, w + 0.012, 0.016, 0.006, 0.003, 1);
        for (x = [-1, 1], y = [-1, 1]) translate([x * (w / 2 - ft / 2), y * (w / 2 - ft / 2), 0.016]) cylinder(r = ft / 2 + 0.001, h = h - 0.03, $fn = 8);
        translate([0, 0, h - 0.016]) hull() {
            linear_extrude(0.002) square(w + 0.008, center = true);
            translate([0, 0, 0.026]) cylinder(r = 0.012, h = 0.002, $fn = 12);
        }
        translate([0, 0, h + 0.022]) rotate([90, 0, 0]) torus(0.016, 0.004, 16, 6);
    }
    P("glass") translate([0, 0, 0.016]) difference() {
        linear_extrude(h - 0.032) square(w - 0.004, center = true);
        translate([0, 0, -0.001]) linear_extrude(h) square(w - 0.012, center = true);
    }
    P("cream") translate([0, 0, 0.016]) cylinder(r = 0.022, h = 0.06, $fn = 20);
    flame(0.076, 1, false);
}
if (v == 5) {                                   // Burgulu Mum
    P("trim") {
        cylinder(r1 = 0.038, r2 = 0.032, h = 0.012, $fn = 24);
        translate([0, 0, 0.01]) cylinder(r1 = 0.02, r2 = 0.017, h = 0.02, $fn = 16);
    }
    P("body") translate([0, 0, 0.03]) linear_extrude(0.15, twist = 360, slices = 16, scale = 0.8)
        { circle(0.009, $fn = 12); for (a = [0 : 90 : 270]) rotate(a) translate([0.009, 0]) circle(0.0065, $fn = 8); }
    flame(0.18, 0.85);
}
if (v == 6) {                                   // Kase Mum
    r = 0.075; h = 0.05;
    P("trim") difference() {
        intersection() { translate([0, 0, r]) sphere(r, $fn = 28); cylinder(r = r, h = h, $fn = 28); }
        translate([0, 0, r + 0.006]) sphere(r - 0.006, $fn = 28);
    }
    P("body") intersection() { translate([0, 0, r + 0.006]) sphere(r - 0.0062, $fn = 28); cylinder(r = r, h = h - 0.008, $fn = 28); }
    for (a = [90, 210, 330]) translate([0.03 * cos(a), 0.03 * sin(a), 0]) flame(h - 0.008, 0.9);
}
