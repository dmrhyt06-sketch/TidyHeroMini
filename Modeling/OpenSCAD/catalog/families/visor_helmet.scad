// Family: visor_helmet — hero helmets, visors and headsets, standing on their rim.
// Units: meters. Z up, front = -Y, origin = bottom-center.
// Parts: body (owner color), trim (accent) + fixed materials per variant (see visor_helmet.json).
include <../../lib/rounded.scad>
part = "all";
v = 0;

F = 22;

// Helmet dome: ellipsoid (rx, ry, rz) centered at height zc, with straight sides down to z = 0.
module dome(rx, ry, rz, zc, f = F) intersection() {
    hull() {
        translate([0, 0, zc]) scale([rx, ry, rz]) sphere(1, $fn = f);
        scale([rx, ry, 1]) cylinder(r = 1, h = max(zc, 0.001), $fn = f);
    }
    translate([-1, -1, 0]) cube(2);
}
module shell(rx, ry, rz, zc, t = 0.009) difference() {
    dome(rx, ry, rz, zc);
    translate([0, 0, -0.012]) dome(rx - t, ry - t, rz - t, zc + 0.012, 16);
}
// arched face opening (front, -Y): half-width w, top height zt
module faceCut(w, zt) hull() {
    translate([-w, -0.3, -0.02]) cube([2 * w, 0.3, 0.01]);
    translate([0, -0.15, zt - w]) yrod(0.3, w, 20);
}
// thin band of a dome between z0 and z1 (hollow)
module domeBand(rx, ry, rz, zc, z0, z1, g = 0.004) difference() {
    intersection() { dome(rx + g, ry + g, rz + g, zc); translate([-1, -1, z0]) cube([2, 2, z1 - z0]); }
    translate([0, 0, -0.01]) dome(rx - 0.012, ry - 0.012, rz - 0.012, zc + 0.01, 16);
}

if (v == 0) {          // full helmet with visor slit
    rx = 0.105; ry = 0.125; rz = 0.13; zc = 0.12;
    P("body") shell(rx, ry, rz, zc);
    P("glowCyan") intersection() {
        dome(rx + 0.006, ry + 0.006, rz + 0.006, zc);
        translate([-0.2, -0.3, 0.112]) cube([0.4, 0.26, 0.04]);
    }
    P("trim") intersection() {
        dome(rx + 0.005, ry + 0.005, rz + 0.005, zc);
        translate([-0.012, -1, 0.165]) cube([0.024, 2, 1]);
    }
    P("dark") for (s = [-1, 1]) translate([s * (rx - 0.002), 0.01, 0.085]) xrod(0.016, 0.03, 20);
}
if (v == 1) {          // open-face helmet with swept fins
    rx = 0.105; ry = 0.125; rz = 0.12; zc = 0.10;
    P("body") difference() { shell(rx, ry, rz, zc); faceCut(0.062, 0.145); }
    P("trim") for (s = [-1, 1]) translate([s * 0.094, 0, 0]) rotate([90, 0, 90])
        linear_extrude(0.018, center = true) polygon([[-0.05, 0.07], [-0.01, 0.135], [0.16, 0.185], [0.11, 0.125], [0.03, 0.06]]);
    P("steel") for (s = [-1, 1]) translate([s * (rx - 0.001), 0.0, 0.065]) xrod(0.014, 0.026, 20);
}
module ring(ax, ay, t, h) linear_extrude(h) difference() {
    scale([ax, ay]) circle(1, $fn = 40); scale([ax - t, ay - t]) circle(1, $fn = 40);
}
if (v == 2) {          // single-band wraparound visor
    P("body") ring(0.098, 0.112, 0.012, 0.032);
    P("glowCyan") intersection() {
        ring(0.108, 0.122, 0.012, 0.062);
        translate([-0.2, -0.3, 0]) cube([0.4, 0.27, 0.1]);
    }
    P("trim") for (s = [-1, 1]) translate([s * 0.1, -0.005, 0.03]) xrod(0.02, 0.022, 20);
}
if (v == 3) {          // flight helmet with goggles on the forehead
    rx = 0.1; ry = 0.115; rz = 0.12; zc = 0.08;
    P("body") {
        difference() { shell(rx, ry, rz, zc); faceCut(0.058, 0.12); }
        for (s = [-1, 1]) translate([s * (rx - 0.002), -0.01, 0.045]) xrod(0.016, 0.042, 22);   // padded ear flaps
    }
    P("leather") domeBand(rx, ry, rz, zc, 0.13, 0.158);
    for (s = [-1, 1]) translate([s * 0.036, -0.088, 0.148]) rotate([-35, 0, 0]) {
        P("steel") yrod(0.016, 0.029, 22);
        P("glass") translate([0, -0.003, 0]) yrod(0.016, 0.022, 22);
    }
}
if (v == 4) {          // crested helmet with brow band
    rx = 0.1; ry = 0.12; rz = 0.13; zc = 0.1;
    P("body") difference() { shell(rx, ry, rz, zc); faceCut(0.052, 0.12); }
    P("trim") intersection() {
        translate([-0.013, -1, 0.1]) cube([0.026, 2, 1]);
        dome(rx, ry + 0.015, rz + 0.042, zc);
    }
    P("gold") difference() { domeBand(rx, ry, rz, zc, 0.122, 0.142); faceCut(0.052, 0.12); }
}
if (v == 5) {          // tech headset with flip visor
    zc = 0.038;
    P("body") {
        translate([0, 0, zc]) rotate([90, 0, 0]) rotate_extrude(angle = 180, $fn = 32)
            translate([0.094, -0.016]) square([0.012, 0.032]);
        for (s = [-1, 1]) translate([s * 0.104, 0, zc]) xrod(0.03, 0.038, 24);
    }
    P("dark") for (s = [-1, 1]) translate([s * 0.084, 0, zc]) xrod(0.012, 0.03, 20);
    P("glowCyan") intersection() {
        translate([0, 0, 0.032]) linear_extrude(0.042) difference() {
            scale([0.112, 0.118]) circle(1, $fn = 40); scale([0.102, 0.108]) circle(1, $fn = 40);
        }
        translate([-0.2, -0.3, 0]) cube([0.4, 0.3, 0.1]);
    }
    P("trim") {
        rod([-0.118, -0.01, 0.022], [-0.075, -0.075, 0.012], 0.006, 12);
        translate([-0.075, -0.075, 0.012]) sphere(0.01, $fn = 14);
    }
}
if (v == 6) {          // antenna helmet with chevron visor
    rx = 0.105; ry = 0.12; rz = 0.12; zc = 0.12;
    P("body") shell(rx, ry, rz, zc);
    P("dark") intersection() {
        dome(rx + 0.006, ry + 0.006, rz + 0.006, zc);
        translate([0, 0, 0]) rotate([90, 0, 0]) linear_extrude(0.3)
            polygon([[-0.12, 0.18], [0, 0.135], [0.12, 0.18], [0.12, 0.145], [0, 0.1], [-0.12, 0.145]]);
    }
    P("steel") for (s = [-1, 1]) rod([s * 0.05, 0.0, 0.215], [s * 0.085, 0.02, 0.3], 0.005, 10);
    P("glowYellow") for (s = [-1, 1]) translate([s * 0.085, 0.02, 0.3]) sphere(0.015, $fn = 16);
}
if (v == 7) {          // round bubble-window helmet
    rx = 0.12; ry = 0.12; rz = 0.12; zc = 0.12;
    P("body") shell(rx, ry, rz, zc);
    P("glass") intersection() {
        dome(rx + 0.005, ry + 0.005, rz + 0.005, zc);
        translate([0, 0, 0.13]) rotate([90, 0, 0]) cylinder(r = 0.078, h = 0.3, $fn = 28);
    }
    P("trim") translate([0, 0, 0.013]) torus(rx, 0.013, 32, 10);
}
