// Family: toolkit — plain workshop tools for the armory / tech lab.
// Units: meters. Z up, front = -Y, origin = bottom-center, lying flat or standing on a base.
// Parts: body (item color: grips, cases), trim (accent), metal / dark / screen / rubber where noted.
include <../../lib/rounded.scad>
part = "all";
v = 0;

// [kind, length / size]
// kinds: 0 wrench, 1 screwdriver, 2 hammer, 3 toolbox, 4 multimeter, 5 soldering iron on stand, 6 tape roll
V = [
    [0, 0.22],   // 0 İngiliz Anahtarı
    [1, 0.21],   // 1 Tornavida
    [2, 0.30],   // 2 Çekiç
    [3, 0.38],   // 3 Alet Çantası
    [4, 0.17],   // 4 Multimetre
    [5, 0.14],   // 5 Havya Standı
    [6, 0.10],   // 6 Bant Rulosu
];
k = V[v][0]; L = V[v][1];

if (k == 0) {   // wrench lying flat: open jaw at +X, ring at -X, grip sleeve
    t = 0.009; hx = L / 2 - 0.024;
    P("metal") linear_extrude(t) difference() {
        union() {
            hull() { translate([-hx, 0]) circle(0.009, $fn = 12); translate([hx, 0]) circle(0.011, $fn = 12); }
            translate([hx, 0]) circle(0.024, $fn = 24);
            translate([-hx, 0]) circle(0.02, $fn = 24);
        }
        translate([hx + 0.008, 0]) rotate(15) square([0.04, 0.018], center = true);
        translate([hx, 0]) circle(0.009, $fn = 6);
        translate([-hx, 0]) circle(0.011, $fn = 6);
    }
    P("body") translate([-0.01, 0, -0.0]) hull() {
        translate([-0.045, 0, 0]) cylinder(r = 0.013, h = t + 0.004, $fn = 16);
        translate([0.04, 0, 0]) cylinder(r = 0.014, h = t + 0.004, $fn = 16);
    }
}
if (k == 1) {   // screwdriver along X: hex handle (flat face down), shaft, flat tip
    R = 0.017; cz = R * cos(30); hl = 0.1;
    translate([0, 0, cz]) {
        P("body") translate([-L / 2 + hl / 2, 0, 0]) rotate([30, 0, 0]) xrod(hl, R, 6);
        P("trim") {
            translate([-L / 2 + 0.006, 0, 0]) rotate([30, 0, 0]) xrod(0.012, R + 0.002, 6);
            translate([-L / 2 + hl + 0.006, 0, 0]) rotate([0, 90, 0]) cylinder(r1 = R * 0.8, r2 = 0.006, h = 0.016, center = true, $fn = 12);
        }
        P("metal") {
            translate([-L / 2 + hl + (L - hl) / 2 - 0.006, 0, 0]) xrod(L - hl - 0.012, 0.0045, 10);
            hull() { translate([L / 2 - 0.016, 0, 0]) xrod(0.004, 0.0045, 10);
                     translate([L / 2 - 0.002, 0, 0]) cube([0.004, 0.012, 0.003], center = true); }
        }
    }
}
if (k == 2) {   // hammer lying flat: head along Y at -X end, handle along +X
    hz = 0.014; hx = -L / 2 + 0.02;
    translate([0, 0, hz]) {
        P("metal") translate([hx, 0, 0]) {
            cube([0.036, 0.032, 0.028], center = true);
            translate([0, -0.016, 0]) yrod(0.04, 0.0145, 16);
            translate([0, -0.038, 0]) yrod(0.006, 0.0165, 16);
            difference() {
                hull() { translate([0, 0.014, 0]) cube([0.03, 0.004, 0.026], center = true);
                         translate([-0.004, 0.06, -0.008]) cube([0.022, 0.004, 0.008], center = true); }
                hull() { translate([0, 0.03, 0]) cube([0.006, 0.001, 0.04], center = true);
                         translate([0, 0.07, 0]) cube([0.012, 0.001, 0.04], center = true); }
            }
        }
        P("body") translate([hx + 0.016 + (L - 0.04) * 0.3, 0, 0]) xrod((L - 0.04) * 0.6, 0.0125, 14);
        P("rubber") translate([L / 2 - (L - 0.04) * 0.2 - 0.004, 0, 0]) hull() {
            xrod((L - 0.04) * 0.4 - 0.006, 0.014, 14);
            translate([(L - 0.04) * 0.2, 0, 0]) xrod(0.004, 0.012, 14);
        }
    }
}
if (k == 3) {   // toolbox: box, lid band, carry handle, latches
    w = L; d = 0.18; h = 0.15;
    P("body") soft(w, d, h, 0.02, 0.012, 2);
    P("trim") translate([0, 0, h * 0.68]) linear_extrude(0.02) rr2(w + 0.006, d + 0.006, 0.022);
    P("metal") {
        for (sx = [-1, 1]) translate([sx * w * 0.22, 0, h - 0.002]) cylinder(r = 0.008, h = 0.04, $fn = 12);
        translate([0, 0, h + 0.04]) xrod(w * 0.44 + 0.016, 0.011, 12);
        for (sx = [-1, 1]) translate([sx * w * 0.3, -d / 2 - 0.002, h * 0.68 - 0.006]) cube([0.03, 0.01, 0.032], center = true);
    }
}
if (k == 4) {   // multimeter lying on its back: holster, face, screen, dial
    w = 0.09; d = L; h = 0.036;
    P("body") soft(w, d, h, 0.016, 0.01, 2);
    P("dark") translate([0, 0, h - 0.004]) linear_extrude(0.006) rr2(w - 0.016, d - 0.016, 0.01);
    P("screen") translate([0, d * 0.22, h]) linear_extrude(0.004) rr2(w - 0.03, 0.04, 0.004);
    P("trim") {
        translate([0, -d * 0.06, h]) cylinder(r = 0.022, h = 0.008, $fn = 24);
        translate([0, -d * 0.06, h + 0.008]) cube([0.006, 0.034, 0.008], center = true);
        for (sx = [-1, 0, 1]) translate([sx * 0.024, -d * 0.36, h]) cylinder(r = 0.0055, h = 0.006, $fn = 12);
    }
}
if (k == 5) {   // soldering iron resting in a coil holder on a base with a sponge
    a = 25; dvec = [-cos(a), 0, sin(a)]; p0 = [0.03, 0, 0.042];
    P("dark") soft(L, 0.09, 0.018, 0.015, 0.006, 2);
    P("trim") translate([-0.035, -0.012, 0.016]) soft(0.05, 0.05, 0.012, 0.008, 0.003, 1);
    P("metal") {
        translate([p0[0], 0, 0.016]) cylinder(r = 0.007, h = p0[2] - 0.016 - 0.012, $fn = 12);
        for (i = [0 : 3]) translate(p0 + dvec * (i * 0.018)) rotate([0, -90 + a, 0]) torus(0.016, 0.0028, 14, 5);
        translate(p0 + dvec * -0.012) rotate([0, -90 + a, 0]) cylinder(r1 = 0.0035, r2 = 0.0015, h = 0.03, $fn = 8, center = true);
        translate(p0 + dvec * 0.03) rotate([0, -90 + a, 0]) cylinder(r = 0.0035, h = 0.06, center = true, $fn = 8);
    }
    P("body") hull() {
        translate(p0 + dvec * 0.06) rotate([0, -90 + a, 0]) cylinder(r = 0.009, h = 0.004, center = true, $fn = 14);
        translate(p0 + dvec * 0.085) rotate([0, -90 + a, 0]) cylinder(r = 0.012, h = 0.004, center = true, $fn = 14);
        translate(p0 + dvec * 0.17) rotate([0, -90 + a, 0]) cylinder(r = 0.011, h = 0.004, center = true, $fn = 14);
    }
}
if (k == 6) {   // roll of tape lying flat: tape + cardboard core + loose tail
    ro = L / 2; ri = 0.036; h = 0.048;
    P("body") difference() { cylinder(r = ro, h = h, $fn = 32); translate([0, 0, -0.01]) cylinder(r = ri, h = 0.1, $fn = 32); }
    P("trim") difference() { cylinder(r = ri + 0.001, h = h, $fn = 28); translate([0, 0, -0.01]) cylinder(r = ri - 0.006, h = 0.1, $fn = 28); }
}
