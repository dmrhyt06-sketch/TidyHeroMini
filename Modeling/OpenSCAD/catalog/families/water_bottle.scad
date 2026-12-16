// Family: water_bottle — drink bottles of the training room.
// Units: meters. Z up, front = -Y, origin = bottom-center, standing upright.
// Parts: body (item color), trim (caps / lids / sleeves), plus steel, glass or light wood where noted.
// Demo variants (0, 1, 2, 4, 6) are hand-shaped below; 3 and 5 keep the simple build.
include <../../lib/rounded.scad>
part = "all";
v = 0;

// [kind, radius, height]
// kinds: 0 sport bottle, 1 flask, 2 shaker, 3 tumbler, 4 squeeze, 5 gallon jug, 6 glass bottle w/ sleeve
V = [
    [0, 0.036, 0.200],   // 0 Spor Matarası
    [1, 0.034, 0.240],   // 1 Termos
    [2, 0.044, 0.185],   // 2 Shaker
    [3, 0.046, 0.180],   // 3 Termos Bardak
    [4, 0.034, 0.190],   // 4 Sıkmalı Matara
    [5, 0.080, 0.260],   // 5 Galon Bidon
    [6, 0.035, 0.210],   // 6 Cam Matara
];
p = V[v];
k = p[0]; r = p[1]; h = p[2];

// ---- variants 3 and 5 (simple build) ----
if (k == 3) {   // tumbler: wide top cone, lid with straw, handle
    hb = h * 0.80;
    P("body") {
        cylinder(r1 = r * 0.68, r2 = r, h = hb, $fn = 28);
        translate([r * 0.92, 0, hb * 0.45]) difference() {
            hull() { translate([0.012, 0, 0]) cube([0.024, 0.014, hb * 0.55], center = true);
                     cube([0.006, 0.014, hb * 0.6], center = true); }
            translate([0.013, 0, 0]) cube([0.012, 0.03, hb * 0.38], center = true);
        }
    }
    P("trim") {
        translate([0, 0, hb]) softcyl(r + 0.002, 0.018, 0.005, 2, 28);
        translate([r * 0.3, 0, hb + 0.01]) rotate([0, 10, 0]) cylinder(r = 0.0055, h = h - hb + 0.01, $fn = 10);
    }
}
if (k == 5) {   // gallon jug: rounded square jug, top grip handle, cap
    w = r * 2; hb = h * 0.85;
    P("body") difference() {
        union() {
            soft(w, w, hb, 0.025, 0.02, 2);
            translate([0, 0, hb - 0.01]) hull() {
                translate([0, 0, 0]) cube([w * 0.7, w * 0.4, 0.002], center = true);
                translate([w * 0.18, 0, h - hb - 0.004]) cube([w * 0.3, w * 0.3, 0.002], center = true);
            }
            // handle bar
            translate([-w * 0.12, 0, hb + 0.025]) rotate([0, 90, 0]) cylinder(r = 0.009, h = w * 0.35, center = true, $fn = 12);
            translate([-w * 0.32, 0, hb - 0.01]) cylinder(r = 0.009, h = 0.035, $fn = 12);
        }
    }
    P("trim") translate([w * 0.18, 0, h - 0.016]) cylinder(r = 0.02, h = 0.016, $fn = 20);
}

// ---------------------------------------------------------------------------------------------
// Demo variants 0, 1, 2, 4, 6 (hand-shaped): turned profiles with bevelled rims, sculpted grips,
// layered caps and one emblem plate on the front (-Y) each. Body / trim recolor per owner.
// ---------------------------------------------------------------------------------------------
BFN = 32;
// turned solid around Z from a profile [[r, z], ...] (z ascending)
module lv(pts, fn = BFN) rotate_extrude($fn = fn)
    polygon(concat([[0, pts[0][1]]], pts, [[0, pts[len(pts) - 1][1]]]));
// thin plate on the front of a round surface: radius r at height z, local X = across, Y = up
module front_plate(r, z, t, ch) translate([0, -r, z]) rotate([90, 0, 0]) {
    linear_extrude(t - ch) children(); linear_extrude(t) offset(delta = -ch) children(); }
module b_flame() polygon([[0.05, 1.0], [0.24, 0.62], [0.30, 0.36], [0.50, 0.64], [0.64, 0.08], [0.58, -0.46], [0.32, -0.84], [0, -0.95],
    [-0.32, -0.84], [-0.58, -0.46], [-0.64, 0.02], [-0.50, 0.44], [-0.36, 0.16], [-0.22, 0.50], [-0.06, 0.74]]);
module b_wave() for (o = [0.36, -0.36]) translate([0, o]) polygon(concat(
    [for (i = [0 : 10]) let(x = -0.9 + 1.8 * i / 10) [x, 0.22 * sin(x * 280) + 0.13]],
    [for (i = [10 : -1 : 0]) let(x = -0.9 + 1.8 * i / 10) [x, 0.22 * sin(x * 280) - 0.13]]));
module b_leaf() rotate(-30) difference() {
    union() {
        intersection() { translate([0.62, 0]) circle(r = 1.0, $fn = 20); translate([-0.62, 0]) circle(r = 1.0, $fn = 20); }
        translate([-0.06, -1.0]) square([0.12, 0.3]);
    }
    translate([-0.04, -0.55]) square([0.08, 1.0]);
}
module b_bolt() polygon([[0.2, 1.0], [-0.5, 0.0], [-0.08, 0.0], [-0.3, -1.0], [0.52, 0.16], [0.1, 0.16], [0.38, 1.0]]);
module b_chevron() polygon([[-0.62, -0.22], [0, 0.36], [0.62, -0.22], [0.62, -0.58], [0, -0.02], [-0.62, -0.58]]);
// vertical grip ribs around a radius between z0 and z1
module ribs(n, r, z0, z1, w = 0.004, d = 0.0025) for (i = [0 : n - 1]) rotate(i * 360 / n + 180 / n) hull() {
    translate([r - 0.003, -w / 2, z0]) cube([0.003, w, z1 - z0]);
    translate([r - 0.003, -w * 0.3, z0 + 0.0015]) cube([0.003 + d, w * 0.6, z1 - z0 - 0.003]);
}

// v0 Sports Bottle: waisted body, ribbed trim grip sleeve with a body flame, trim cap with a
// carry loop, steel pull spout.
module bottle0() {
    P("body") lv([[0.033, 0], [0.0355, 0.003], [0.036, 0.010], [0.036, 0.060], [0.0335, 0.070], [0.0325, 0.084],
                  [0.0335, 0.098], [0.036, 0.108], [0.036, 0.150], [0.034, 0.157], [0.029, 0.160]]);
    P("trim") {
        lv([[0.0322, 0.067], [0.0352, 0.070], [0.0345, 0.084], [0.0352, 0.098], [0.0322, 0.101]]);       // grip sleeve
        ribs(10, 0.0345, 0.071, 0.097, 0.0040, 0.002);
        lv([[0.0300, 0.156], [0.0335, 0.159], [0.0340, 0.163], [0.0340, 0.178], [0.0315, 0.183], [0.0160, 0.184]]); // cap
        lv([[0.0342, 0.165], [0.0352, 0.166], [0.0352, 0.170], [0.0342, 0.171]]);                       // cap ring
        translate([0, 0.019, 0.181]) rotate([0, 90, 0]) rotate_extrude($fn = 16)                         // carry loop
            translate([0.012, 0]) scale([0.8, 1]) circle(r = 0.0040, $fn = 8);
    }
    P("steel") lv([[0.0135, 0.182], [0.0135, 0.188], [0.0105, 0.194], [0.0090, 0.200], [0.0040, 0.200]], 16);
    P("body") front_plate(0.0345, 0.084, 0.0048, 0.0012) scale(0.0125) b_flame();
}

// v1 Thermos: slim body flask with a soft waist, steel base and shoulder rings, trim cup lid with
// two grip rings, trim emblem plate with a body leaf.
module bottle1() {
    P("body") lv([[0.0330, 0.012], [0.0352, 0.016], [0.0355, 0.030], [0.0342, 0.090], [0.0355, 0.155], [0.0355, 0.166], [0.0310, 0.174]]);
    P("steel") {
        lv([[0.0330, 0], [0.0355, 0.002], [0.0360, 0.012], [0.0345, 0.016]]);
        lv([[0.0300, 0.168], [0.0345, 0.172], [0.0345, 0.180], [0.0300, 0.183]]);
    }
    P("trim") {
        lv([[0.0330, 0.181], [0.0345, 0.184], [0.0345, 0.228], [0.0330, 0.235], [0.0270, 0.2395], [0.0200, 0.2400]]);
        for (z = [0.192, 0.214]) lv([[0.0345, z], [0.0358, z + 0.002], [0.0358, z + 0.008], [0.0345, z + 0.010]]);
        front_plate(0.0338, 0.100, 0.0030, 0.0010) rr2(0.034, 0.046, 0.012, $fn = 8);
    }
    P("body") front_plate(0.0338, 0.100, 0.0052, 0.0012) scale(0.0165) b_leaf();
}

// v2 Shaker: tapered glass cup with trim measuring ticks and a body bolt, trim foot, body screw lid
// with grip ribs, trim flip cap with hinge and tab.
module bottle2() {
    function cr(z) = 0.0386 + (z - 0.012) * 0.0044 / 0.106;
    P("glass") lv([[0.0372, 0.010], [0.0386, 0.012], [0.0430, 0.118], [0.0432, 0.124]]);
    P("trim") {
        lv([[0.0362, 0], [0.0386, 0.002], [0.0392, 0.012], [0.0378, 0.016]]);                             // foot
        for (i = [0 : 4]) let(z = 0.036 + i * 0.016) rotate(-40) translate([0, -cr(z) + 0.001, z])     // ticks
            cube([i % 2 == 0 ? 0.016 : 0.010, 0.003, 0.0035], center = true);
        // flip cap (closed): dome, hinge block at the back, lift tab at the front
        lv([[0.0215, 0.160], [0.0225, 0.163], [0.0225, 0.174], [0.0190, 0.180], [0.0100, 0.182]], 24);
        translate([0, 0.021, 0.166]) rotate([0, 90, 0]) cylinder(r = 0.0045, h = 0.016, center = true, $fn = 10);
        translate([0, -0.0215, 0.172]) hull() { cube([0.014, 0.004, 0.004], center = true); translate([0, -0.004, -0.001]) cube([0.010, 0.002, 0.002], center = true); }
    }
    P("body") {
        lv([[0.0425, 0.118], [0.0470, 0.121], [0.0478, 0.124], [0.0478, 0.150], [0.0462, 0.154], [0.0340, 0.160], [0.0230, 0.162]]);
        ribs(16, 0.0478, 0.126, 0.149, 0.0045, 0.0018);
        front_plate(cr(0.070) - 0.0015, 0.070, 0.0040, 0.0010) scale(0.016) b_bolt();
    }
}

// v4 Squeeze Bottle: soft body with a pinched grip waist, trim label band with a body wave,
// trim push-pull cap with ribs and a nozzle with a ring.
module bottle4() {
    P("body") lv([[0.0310, 0], [0.0335, 0.003], [0.0340, 0.012], [0.0340, 0.052], [0.0300, 0.070], [0.0280, 0.084],
                  [0.0300, 0.098], [0.0340, 0.116], [0.0340, 0.136], [0.0310, 0.146], [0.0230, 0.150]]);
    P("trim") {
        lv([[0.0335, 0.016], [0.0345, 0.018], [0.0345, 0.046], [0.0335, 0.048]]);                       // label band
        lv([[0.0230, 0.146], [0.0255, 0.149], [0.0255, 0.163], [0.0225, 0.166], [0.0110, 0.167]], 24);   // cap
        ribs(12, 0.0255, 0.149, 0.162, 0.0035, 0.0015);
        lv([[0.0105, 0.166], [0.0100, 0.172], [0.0060, 0.184], [0.0040, 0.189], [0.0020, 0.190]], 16);   // nozzle
        lv([[0.0085, 0.174], [0.0098, 0.175], [0.0098, 0.178], [0.0078, 0.179]], 16);
    }
    P("body") front_plate(0.0340, 0.032, 0.0022, 0.0008) scale(0.016) b_wave();
}

// v6 Glass Bottle: glass bottle in a body silicone sleeve with two windows, steel neck ring and
// loop, light wood (bamboo) cap.
module bottle6() {
    P("glass") lv([[0.0320, 0], [0.0345, 0.003], [0.0350, 0.010], [0.0350, 0.148], [0.0330, 0.158], [0.0200, 0.170],
                   [0.0155, 0.174], [0.0155, 0.180]]);
    P("body") difference() {
        rotate_extrude($fn = BFN) polygon([[0.0340, 0.016], [0.0350, 0.016], [0.0375, 0.020], [0.0378, 0.116], [0.0352, 0.122], [0.0340, 0.122]]);
        for (sy = [-1, 1]) translate([0, sy * 0.03, 0]) hull() for (z = [0.040, 0.094])
            translate([0, 0, z]) rotate([90, 0, 0]) cylinder(r = 0.011, h = 0.03, center = true, $fn = 16);
    }
    P("body") for (sx = [-1, 1]) for (z = [0.042 : 0.0125 : 0.095]) translate([sx * 0.0372, 0, z])           // side grip bumps
        scale([0.6, 1, 0.6]) sphere(r = 0.0040, $fn = 8);
    P("steel") {
        lv([[0.0170, 0.172], [0.0190, 0.174], [0.0190, 0.180], [0.0170, 0.182]], 24);
        translate([0, 0, 0.2085]) rotate([90, 0, 0]) rotate_extrude($fn = 14) translate([0.0075, 0]) circle(r = 0.0022, $fn = 6);
    }
    P("lightWood") lv([[0.0175, 0.178], [0.0225, 0.181], [0.0235, 0.185], [0.0235, 0.203], [0.0215, 0.207], [0.0080, 0.208]], 24);
}

if (v == 0) scale([1.06, 1.06, 1]) bottle0();   // a bit wider than the shared profile helpers give (keeps the old 0.078 x 0.082 footprint)
if (v == 1) bottle1();
if (v == 2) bottle2();
if (v == 4) bottle4();
if (v == 6) bottle6();
