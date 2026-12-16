// news_helicopter — civilian TV news helicopter body (rotors are separate models).
// Units: meters, Z up, nose = +Y. Origin: bottom-center of the skids, directly under the main mast.
// Extents: X -1.3..1.3 (2.6), Y -8.5..4.0 (12.5), Z 0..3.4.
// Anchors: mainRotor [0, 0, 3.4] (top of mast), tailRotor [0.32, -8.0, 2.55] (right side of fin).
include <../lib/rounded.scad>
part = "all";

FN = 28;

// Ellipsoid centered at c with semi-axes s (inflated by e).
module ell(c, s, e = 0, fn = FN) translate(c) scale(s + [e, e, e]) sphere(1, $fn = fn);

// Cabin: hull of a nose ellipsoid and a rear ellipsoid. Bottom flat at z 0.6, nose tip y 4.0.
module cabin(e = 0) hull() {
    ell([0, 2.2, 1.45], [1.0, 1.8, 0.85], e);
    ell([0, -1.0, 1.5], [1.0, 1.4, 0.9], e);
}
module engine(e = 0) ell([0, -0.6, 2.3], [0.75, 1.7, 0.55], e, 24);
module boom(e = 0) hull() {
    translate([0, -1.8, 1.95]) sphere(0.48 + e, $fn = 20);
    translate([0, -7.75, 2.2]) sphere(0.2 + e, $fn = 16);
}
// Swept vertical fin (YZ outline), thickness 0.14 + 2e
module fin(e = 0)
    translate([-(0.07 + e), 0, 0]) rotate([90, 0, 90]) linear_extrude(0.14 + 2 * e)
        offset(delta = e) polygon([[-7.0, 2.0], [-7.9, 3.3], [-8.5, 3.3], [-8.25, 1.6], [-7.6, 1.6]]);
module stab(e = 0)   // horizontal stabilizer with end plates, span 2.6
    translate([0, -6.9, 2.1]) {
        translate([0, 0, -0.04 - e]) linear_extrude(0.08 + 2 * e) offset(delta = e)
            polygon([[-1.22, 0.3], [1.22, 0.3], [1.22, -0.3], [-1.22, -0.3]]);
        for (s = [-1, 1]) translate([s * (1.26 - e / 2), 0, 0]) cube([0.08 + e, 0.6 + 2 * e, 0.5 + 2 * e], center = true);
    }

P("white") {
    cabin();
    engine();
    boom();
    fin();
    stab();
}

P("dark") {
    // windscreen (front, upper)
    intersection() {
        cabin(0.02);
        translate([-2, 2.35, 1.27]) cube([4, 3, 2]);
    }
    // side windows (two per side, door pillar between)
    for (s = [-1, 1]) for (yr = [[0.55, 2.05], [-0.95, 0.35]]) intersection() {
        cabin(0.02);
        translate([s > 0 ? 0.55 : -2.55, yr[0], 1.32]) cube([2, yr[1] - yr[0], 0.78]);
    }
    // nose camera: boxy pod + ball, under the nose
    translate([0, 3.0, 0.62]) cube([0.36, 0.36, 0.3], center = true);
    translate([0, 3.02, 0.45]) sphere(0.26, $fn = 20);
}

// Livery (our own generic station, no real network): a plum band round the lower cabin with "SKY 88 NEWS"
// knocked out of it in white (the letters are holes in the band, the white hull shows through 12 mm below),
// a violet pinstripe above it rising toward the tail, a violet boom stripe, and a big "88" on the fin.
// Text is geometry (OpenSCAD parts have no UVs). Each side reads left to right for a viewer on that side.
module stripeSlab(z0, h) rotate([-3, 0, 0]) translate([-3, -10, z0]) cube([6, 15, h]);
LIV_Z0 = 0.80; LIV_H = 0.40;                 // plum band (slab coordinates)
module livText(s) rotate([-3, 0, 0])         // letters prism through one side wall (s = +1 right, -1 left)
    translate([s > 0 ? 0.2 : -3, 0, LIV_Z0 + LIV_H / 2]) rotate([90, 0, 90]) linear_extrude(2.8)
        translate([-0.25, 0]) scale([s > 0 ? 1 : -1, 1])
            text("SKY 88 NEWS", size = 0.24, font = "Liberation Sans:style=Bold", halign = "center", valign = "center", $fn = 8);
P("dark") difference() {
    intersection() { cabin(0.012); stripeSlab(LIV_Z0, LIV_H); }
    for (s = [-1, 1]) livText(s);
}
P("rug") {
    intersection() { cabin(0.014); stripeSlab(LIV_Z0 + LIV_H + 0.03, 0.07); }
    intersection() { boom(0.012); translate([-1, -9, 1.92]) rotate([4, 0, 0]) cube([2, 7.4, 0.16]); }
    intersection() { fin(0.012); translate([-1, -9, 2.3]) cube([2, 3, 0.14]); }
}
// "88" on both fin faces ("8" is mirror-symmetric, so one prism through the fin reads right on both sides)
P("dark") intersection() {
    fin(0.012);
    translate([-1, -8.02, 2.82]) rotate([90, 0, 90]) linear_extrude(2)
        text("88", size = 0.3, font = "Liberation Sans:style=Bold", halign = "center", valign = "center", $fn = 8);
}

P("metal") {
    // skids with upturned toes
    for (s = [-1, 1]) {
        x = s * 1.24;
        rod([x, -1.9, 0.06], [x, 2.05, 0.06], 0.06, 10);
        rod([x, 2.05, 0.06], [x, 2.55, 0.32], 0.06, 10);
        for (y = [1.05, -0.95]) {   // cross tubes up into the cabin floor
            rod([x, y, 0.06], [s * 0.95, y, 0.55], 0.055, 10);
            rod([s * 0.95, y, 0.55], [s * 0.45, y, 0.85], 0.055, 10);
        }
    }
    // mast + swashplate
    translate([0, 0, 2.7]) cylinder(r = 0.12, h = 0.7, $fn = 16);
    translate([0, 0, 3.0]) cylinder(r = 0.28, h = 0.08, $fn = 20);
    // exhausts
    for (s = [-1, 1]) rod([s * 0.4, -1.5, 2.45], [s * 0.52, -2.45, 2.52], 0.13, 14);
    // tail-rotor gearbox stub on the right side of the fin
    translate([0.05, -8.0, 2.55]) rotate([0, 90, 0]) cylinder(r = 0.1, h = 0.17, $fn = 14);
}
