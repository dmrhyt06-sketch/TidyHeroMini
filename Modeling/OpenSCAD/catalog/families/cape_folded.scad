// Family: cape_folded — folded hero capes with a team-emblem clasp, lying flat.
// Units: meters. Z up, front = -Y, origin = bottom-center.
// Parts: body (cape cloth), trim (lining / collar), gold (clasp) + optional extra.
include <../../lib/rounded.scad>
part = "all";
v = 0;

// --- team emblems, ~0.045 tall, centered ---
module flame2D() translate([0, -0.003]) union() {
    difference() {
        union() {
            hull() { translate([0.002, -0.009]) circle(0.014, $fn = 20); translate([0.007, 0.028]) circle(0.002, $fn = 8); }
            hull() { translate([-0.006, -0.01]) circle(0.009, $fn = 14); translate([-0.017, 0.012]) circle(0.002, $fn = 8); }
        }
        hull() { translate([0.002, -0.013]) circle(0.005, $fn = 12); translate([0.005, 0.006]) circle(0.0015, $fn = 6); }
    }
}
// three stacked sine-wave stripes
module waveBand(y0, t = 0.0075, a = 0.0045, w = 0.05) polygon(concat(
    [for (i = [0 : 12]) let(x = -w / 2 + w * i / 12) [x, y0 + a * sin(360 * i / 12) + t / 2]],
    [for (i = [12 : -1 : 0]) let(x = -w / 2 + w * i / 12) [x, y0 + a * sin(360 * i / 12) - t / 2]]));
module wave2D() for (y = [-0.015, 0, 0.015]) waveBand(y);
module leaf2D() rotate(-30) union() {
    intersection() { translate([-0.012, 0]) circle(0.022, $fn = 28); translate([0.012, 0]) circle(0.022, $fn = 28); }
    translate([-0.002, -0.026]) square([0.004, 0.01]);
}
module bolt2D() polygon([[-0.005, 0.024], [0.013, 0.024], [0.003, 0.005], [0.013, 0.005], [-0.009, -0.025], [-0.002, -0.004], [-0.012, -0.004]]);
module hex2D() difference() {
    rotate(30) circle(0.021, $fn = 6);
    polygon([[-0.011, -0.006], [0, 0.006], [0.011, -0.006], [0.011, -0.013], [0, -0.001], [-0.011, -0.013]]);
}
module emblem2D(k) {
    if (k == 0) flame2D();
    if (k == 1) wave2D();
    if (k == 2) leaf2D();
    if (k == 3) bolt2D();
    if (k == 4) hex2D();
}
// clasp brooch lying on a surface at height z
module clasp(k, x, y, z, s = 1.4) translate([x, y, z - 0.001]) linear_extrude(0.008) scale(s) emblem2D(k);

// folded stack: n layers, each slightly smaller/offset, returns top height n*LH
LH = 0.017;
module stack(w, d, n) for (i = [0 : n - 1])
    translate([(i % 2 == 0 ? 0 : 1) * 0.004, -i * 0.003, i * LH]) soft(w - i * 0.008, d - i * 0.006, LH + 0.001, 0.02, 0.008, 2, $fn = 12);
module liningEdge(w, d, z) translate([0.002, 0, z]) soft(w + 0.006, d + 0.004, 0.004, 0.02, 0.0015, 1, $fn = 12);

if (v == 0) {          // neat square fold, flame clasp
    P("body") stack(0.28, 0.2, 3);
    P("trim") { liningEdge(0.28, 0.2, LH - 0.002); liningEdge(0.272, 0.194, 2 * LH - 0.002); }
    P("gold") clasp(0, 0, -0.04, 3 * LH);
}
if (v == 1) {          // standing collar, wave clasp
    P("body") stack(0.26, 0.2, 3);
    P("trim") translate([0, 0.03, 3 * LH - 0.002]) intersection() {
        linear_extrude(0.045, scale = 1.12) difference() { scale([0.08, 0.06]) circle(1, $fn = 32); scale([0.064, 0.044]) circle(1, $fn = 32); }
        translate([-0.2, 0, 0]) cube([0.4, 0.2, 0.2]);
    }
    P("gold") clasp(1, 0, -0.035, 3 * LH);
}
if (v == 2) {          // rolled cape with straps, leaf clasp
    r = 0.045; L = 0.3;
    P("body") translate([-L / 2, 0, r]) rotate([0, 90, 0]) softcyl(r, L, 0.012, 2, 28);
    P("trim") for (s = [-1, 1]) translate([s * L / 2 - (s > 0 ? 0.002 : -0.002), 0, r]) rotate([0, 90, 0])
        cylinder(r = 0.022, h = 0.004, center = true, $fn = 20);
    P("leather") for (x = [-0.08, 0.08]) translate([x, 0, r]) rotate([0, 90, 0]) difference() {
        cylinder(r = r + 0.004, h = 0.022, center = true, $fn = 28);
        cylinder(r = r - 0.004, h = 0.03, center = true, $fn = 28);
    }
    P("gold") translate([0, -r - 0.002, r + 0.004]) rotate([90, 0, 0]) linear_extrude(0.008) scale(1.4) leaf2D();
}
if (v == 3) {          // folded in half with a rounded fold edge, bolt clasp
    P("body") hull() {
        translate([-0.02, 0, 0]) soft(0.24, 0.2, 0.05, 0.02, 0.01, 2, $fn = 12);
        translate([0.115, 0, 0.025]) yrod(0.2, 0.025, 20);
    }
    P("trim") translate([-0.035, 0, 0.05 - 0.001]) soft(0.2, 0.19, 0.004, 0.015, 0.0015, 1, $fn = 12);
    P("gold") clasp(3, -0.07, -0.05, 0.053);
}
if (v == 4) {          // triangle fold, hexagon clasp
    tri = [[-0.16, -0.1], [0.16, -0.1], [0, 0.12]];
    P("body") softshape(0.026, 0.008) offset(r = 0.012, $fn = 12) offset(delta = -0.012) polygon(tri);
    P("trim") translate([0, 0, 0.025]) softshape(0.016, 0.006) offset(r = 0.01, $fn = 12) offset(delta = -0.03) polygon(tri);
    P("gold") clasp(4, 0, -0.02, 0.041);
}
if (v == 5) {          // pointed hem fold, flame clasp
    P("body") {
        stack(0.27, 0.19, 2);
        translate([0, 0, 2 * LH - 0.002]) linear_extrude(0.012) polygon(concat(
            [[0.12, 0.085], [-0.12, 0.085]],
            [for (i = [0 : 8]) [-0.12 + i * 0.03, (i % 2 == 0) ? -0.075 : -0.115]]));
    }
    P("trim") translate([0, 0.075, 2 * LH - 0.002]) rotate([90, 0, 0]) linear_extrude(0.016, center = true)
        polygon([[-0.11, 0], [0.11, 0], [0.12, 0.05], [0.06, 0.03], [0, 0.045], [-0.06, 0.03], [-0.12, 0.05]]);
    P("gold") clasp(0, 0, -0.03, 2 * LH + 0.01);
}
if (v == 6) {          // folded with hood, wave clasp
    P("body") {
        stack(0.27, 0.2, 2);
        translate([0, 0.045, 2 * LH - 0.004]) intersection() {
            scale([0.085, 0.065, 0.055]) sphere(1, $fn = 18);
            translate([-0.2, -0.2, 0]) cube(0.4);
        }
    }
    P("trim") translate([0, 0.045 - 0.058, 2 * LH - 0.004]) intersection() {
        scale([0.07, 0.012, 0.042]) sphere(1, $fn = 20);
        translate([-0.2, -0.2, 0]) cube(0.4);
    }
    P("gold") clasp(1, 0, -0.06, 2 * LH);
}
if (v == 7) {          // capelet with two shoulder clasps and a chain, bolt emblems
    P("body") stack(0.3, 0.18, 2);
    P("trim") liningEdge(0.3, 0.18, LH - 0.002);
    P("gold") {
        for (s = [-1, 1]) clasp(3, s * 0.09, -0.035, 2 * LH, 1.2);
        for (i = [0 : 4]) translate([-0.052 + i * 0.026, -0.035, 2 * LH + 0.002]) rotate([i % 2 == 0 ? 0 : 90, 0, 0])
            scale([1.3, 1, 1]) torus(0.0085, 0.003, 12, 6);
    }
}
