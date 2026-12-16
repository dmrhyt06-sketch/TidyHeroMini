// Family: baton_staff — hero training batons and staffs (heroGear: body = owner hero color).
// Units: meters. Z up, front = -Y, origin = bottom-center. Lying flat along X.
// Shafts are octagonal with a flat face down so they do not roll.
// Demo variants (0, 1, 2, 5, 6) are hand-shaped turned profiles (see below); 3 and 4 keep the simple build.
// Parts: body (owner hero color), steel / leather / dark, trim, glowCyan (v2, v6).
include <../../lib/rounded.scad>
part = "all";
v = 0;

// [kind, length, shaft radius]
// kinds: 0 baton, 1 escrima pair, 2 telescoping staff, 3 blunt training sword, 4 tonfa, 5 bo segment, 6 shock baton
V = [
    [0, 0.50, 0.016],   // 0 Kısa Cop
    [1, 0.62, 0.014],   // 1 Eskrima Çubuğu Çifti
    [2, 1.10, 0.020],   // 2 Teleskopik Asa
    [3, 0.86, 0.014],   // 3 Antrenman Kılıcı
    [4, 0.55, 0.017],   // 4 Tonfa
    [5, 0.60, 0.022],   // 5 Bo Asa Parçası
    [6, 0.55, 0.017],   // 6 Şok Copu
];
p = V[v];
k = p[0]; L = p[1]; R = p[2];

// octagonal rod along X, flat face down, axis at z = 0
module orod(len, r) rotate([22.5, 0, 0]) xrod(len, r, 8);
// ring band (slightly proud of an octagonal rod)
module band(x, w, r) translate([x, 0, 0]) orod(w, r + 0.002);
// small lightning bolt emblem, flat, extruded up by t
module bolt(s, t) linear_extrude(t) scale(s) polygon([[-0.3, 1], [0.35, 1], [0.05, 0.15], [0.5, 0.15], [-0.4, -1], [-0.1, -0.15], [-0.5, -0.15]]);

// ---- variants 3 and 4 (simple build) ----
if (k == 3) {   // blunt foam training sword: wide rounded blade, guard, grip, pommel
    cz = 0.018; bl = 0.6; bx = L / 2 - bl / 2;
    translate([0, 0, cz]) {
        P("trim") translate([bx, 0, -0.007]) hull() {
            translate([-bl / 2 + 0.01, 0, 0]) linear_extrude(0.014) square([0.02, 0.058], center = true);
            translate([bl / 2 - 0.03, 0, 0]) linear_extrude(0.014) circle(0.029, $fn = 20);
        }
        P("body") {
            // hero-color fuller stripe along the blade
            translate([bx - 0.02, 0, 0.006]) linear_extrude(0.003) hull() {
                translate([-bl / 2 + 0.02, 0]) square([0.01, 0.016], center = true);
                translate([bl / 2 - 0.08, 0]) circle(0.008, $fn = 12);
            }
            gx = L / 2 - bl - 0.012;
            translate([gx, 0, -0.012]) linear_extrude(0.024) hull() {
                square([0.026, 0.06], center = true);
                for (sy = [-1, 1]) translate([-0.01, sy * 0.075, 0]) circle(0.013, $fn = 12);
            }
            translate([-L / 2 + 0.018, 0, 0]) scale([1, 1, 1]) sphere(0.018, $fn = 14);
        }
        P("leather") translate([(L / 2 - bl - 0.02 + (-L / 2 + 0.03)) / 2, 0, 0]) orod(L - bl - 0.05, R);
        P("gold") translate([L / 2 - bl - 0.012, 0, 0.012]) bolt(0.012, 0.004);
    }
}
if (k == 4) {   // tonfa lying flat: shaft along X, side handle along +Y (re-centered in Y)
    cz = R * cos(22.5) + 0.001; hx = -L / 2 + 0.14; hl = 0.12;
    translate([0, -hl / 2 + 0.004, cz]) {
        P("body") {
            orod(L, R);
            translate([hx, hl / 2, 0]) rotate([0, 0, 90]) orod(hl * 0.55, R * 0.9);
        }
        P("leather") translate([hx, hl * 0.82, 0]) rotate([0, 0, 90]) orod(hl * 0.45, R * 0.95);
        P("metal") {
            translate([hx, hl + 0.008, 0]) rotate([0, 0, 90]) orod(0.016, R * 1.15);
            for (sx = [-1, 1]) band(sx * (L / 2 - 0.006), 0.012, R + 0.001);
        }
    }
}

// ---------------------------------------------------------------------------------------------
// Demo variants 0, 1, 2, 5, 6 (hand-shaped): every shaft is a turned profile (lathe) along X with
// 8- or 16-sided sections whose flat face lies down, so the sticks rest without rolling.
// ---------------------------------------------------------------------------------------------
// turned solid along X from a profile [[x, r], ...] (x ascending), flat face down
module lathe(pts, fn = 8) rotate([0, 90, 0]) rotate([0, 0, 180 / fn]) rotate_extrude($fn = fn)
    polygon(concat([[0, pts[0][0]]], [for (q = pts) [q[1], q[0]]], [[0, pts[len(pts) - 1][0]]]));
// simple chamfered ring on the X axis: x0..x1, radius r, chamfer c
module xring(x0, x1, r, c = 0.002, fn = 16) lathe([[x0, r - c], [x0 + c, r], [x1 - c, r], [x1, r - c]], fn);
// spiral leather wrap: tilted short rings from x0 to x1
module wrap(x0, x1, r, pitch, fn = 8) for (x = [x0 : pitch : x1]) translate([x, 0, 0]) rotate([14, 0, 0]) rotate([0, 90, 0])
    rotate([0, 0, 180 / fn]) cylinder(r1 = r, r2 = r + 0.0012, h = pitch * 0.62, center = true, $fn = fn);
// small emblem plate lying on top of a shaft at height zt (local up = +Z), chamfered
module topplate(zt, t, ch) translate([0, 0, zt]) { linear_extrude(t - ch) children(); linear_extrude(t) offset(delta = -ch) children(); }
module s_chevron() polygon([[-0.62, -0.22], [0, 0.36], [0.62, -0.22], [0.62, -0.58], [0, -0.02], [-0.62, -0.58]]);
module s_bolt() polygon([[0.2, 1.0], [-0.5, 0.0], [-0.08, 0.0], [-0.3, -1.0], [0.52, 0.16], [0.1, 0.16], [0.38, 1.0]]);

// v0 Short Baton: tapering body shaft with a rounded striking tip, spiral leather grip,
// faceted steel pommel and collar, trim bands + a team chevron on the collar plate.
module staff0() {
    c16 = cos(180 / 16);
    translate([0, 0, 0.0182 * c16]) {
        P("body") lathe([[-0.088, 0.0150], [0.0, 0.0148], [0.17, 0.0158], [0.205, 0.0170], [0.222, 0.0172],
                         [0.236, 0.0160], [0.244, 0.0128], [0.249, 0.0070], [0.250, 0.0]], 16);
        P("leather") {
            lathe([[-0.236, 0.0140], [-0.090, 0.0140]], 8);
            wrap(-0.226, -0.100, 0.0150, 0.0155);
        }
        P("steel") {
            lathe([[-0.250, 0.0], [-0.249, 0.0090], [-0.246, 0.0150], [-0.240, 0.0182], [-0.232, 0.0182],
                   [-0.228, 0.0160], [-0.224, 0.0150]], 16);                                     // pommel
            lathe([[-0.100, 0.0150], [-0.096, 0.0180], [-0.074, 0.0180], [-0.068, 0.0158]], 16);    // collar
        }
        P("trim") {
            for (x = [0.150, 0.178]) xring(x, x + 0.010, 0.0172, 0.002);                            // tip bands
            translate([-0.040, 0, 0]) rotate(-90) topplate(0.0138, 0.0042, 0.0012) scale(0.011) s_chevron();
        }
    }
}

// v6 Shock Baton: body handle with finger grooves and a flared guard, plum emitter shaft,
// three glowing coil rings, steel guard / pommel / twin prongs.
module staff6() {
    c16 = cos(180 / 16);
    translate([0, 0, 0.0205 * c16]) {
        P("body") lathe([[-0.268, 0.0150], [-0.262, 0.0178], [-0.246, 0.0182], [-0.228, 0.0160], [-0.212, 0.0182],
                         [-0.196, 0.0160], [-0.180, 0.0182], [-0.164, 0.0160], [-0.148, 0.0182], [-0.132, 0.0168],
                         [-0.098, 0.0172], [-0.086, 0.0205], [-0.080, 0.0205], [-0.076, 0.0150]], 16);
        P("steel") {
            lathe([[-0.276, 0.0], [-0.275, 0.0100], [-0.270, 0.0165], [-0.266, 0.0165], [-0.262, 0.0150]], 16);   // pommel
            lathe([[-0.078, 0.0172], [-0.074, 0.0172], [-0.060, 0.0145], [-0.056, 0.0135]], 16);                  // guard cone
            lathe([[0.214, 0.0130], [0.222, 0.0140], [0.236, 0.0140], [0.240, 0.0115], [0.242, 0.0]], 16);         // tip cap
            for (sy = [-1, 1]) hull() {                                                                            // prongs
                translate([0.236, sy * 0.0075, 0.002]) scale([1, 0.8, 1]) sphere(r = 0.0042, $fn = 8);
                translate([0.272, sy * 0.0068, 0.002]) scale([1, 0.8, 1]) sphere(r = 0.0030, $fn = 8);
            }
        }
        P("dark") lathe([[-0.058, 0.0128], [-0.050, 0.0136], [0.200, 0.0128], [0.216, 0.0118]], 8);
        P("glowCyan") for (x = [-0.012, 0.062, 0.136]) {
            xring(x, x + 0.010, 0.0158, 0.0025, 16);
            xring(x + 0.014, x + 0.018, 0.0146, 0.001, 16);
        }
        P("steel") translate([-0.120, 0, 0]) rotate(90) topplate(0.0160, 0.0038, 0.001) scale(0.0145) s_bolt();
    }
}

// v5 Bo Staff Section: slightly bellied body shaft, threaded steel couplings, two trim grip
// wraps with raised edges, a center collar with hex bosses (top and bottom).
module staff5() {
    c16 = cos(180 / 16);
    translate([0, 0, 0.0222 * c16]) {
        P("body") lathe([[-0.262, 0.0176], [-0.250, 0.0190], [-0.12, 0.0200], [0.0, 0.0204], [0.12, 0.0200],
                         [0.250, 0.0190], [0.262, 0.0176]], 8);
        P("steel") for (s = [-1, 1]) mirror([s < 0 ? 1 : 0, 0, 0]) {
            lathe([[0.258, 0.0185], [0.262, 0.0222], [0.276, 0.0222], [0.280, 0.0190]], 16);     // coupling collar
            lathe(concat([[0.278, 0.0125]], [for (i = [0 : 2]) each [[0.282 + i * 0.0055, 0.0138], [0.2847 + i * 0.0055, 0.0118]]],
                         [[0.298, 0.0112], [0.300, 0.0]]), 16);                                    // threaded pin
        }
        P("trim") {
            for (s = [-1, 1]) translate([s * 0.150, 0, 0]) {
                wrap(-0.030, 0.031, 0.0206, 0.015);
                for (e = [-1, 1]) xring(e * 0.040 - 0.004, e * 0.040 + 0.004, 0.0222, 0.0018, 8);
            }
            lathe([[-0.022, 0.0204], [-0.018, 0.0218], [0.018, 0.0218], [0.022, 0.0204]], 16);   // center collar
        }
        P("steel") for (a = [0, 90, -90]) rotate([a, 0, 0]) translate([0, 0, 0.0185]) hull() {
            rotate(30) cylinder(r = 0.0135, h = 0.002, $fn = 6);
            rotate(30) cylinder(r = 0.0105, h = 0.0045, $fn = 6);
        }
    }
}

// v1 Escrima Stick Pair: two rattan-style body sticks with node rings, spiral leather grips,
// trim end caps, a trim strap binding the pair.
module stick1() {
    P("body") lathe([[-0.176, 0.0128], [-0.12, 0.0128], [-0.116, 0.0142], [-0.110, 0.0128], [0.02, 0.0132],
                     [0.024, 0.0145], [0.030, 0.0132], [0.18, 0.0134], [0.184, 0.0146], [0.190, 0.0134], [0.296, 0.0136]], 8);
    P("leather") { lathe([[-0.300, 0.0130], [-0.174, 0.0130]], 8); wrap(-0.288, -0.182, 0.0141, 0.0125); }
    P("trim") {
        lathe([[-0.310, 0.0], [-0.309, 0.0095], [-0.305, 0.0142], [-0.296, 0.0145], [-0.292, 0.0130]], 16);
        lathe([[0.292, 0.0138], [0.296, 0.0145], [0.306, 0.0142], [0.309, 0.0095], [0.310, 0.0]], 16);
    }
}
module staff1() {
    c16 = cos(180 / 16); sy = 0.0215;
    translate([0, 0, 0.0145 * c16]) {
        for (s = [-1, 1]) translate([0, s * sy, 0]) stick1();
        P("trim") translate([-0.059, 0, 0]) rotate([90, 0, 90]) linear_extrude(0.018) difference() {   // strap around both
            translate([0, 0.0010]) rr2(2 * sy + 0.0330, 0.0306, 0.010, $fn = 16);
            rr2(2 * sy + 0.0262, 0.0262, 0.0125, $fn = 16);
        }
        P("trim") translate([-0.050, 0, 0])                                                   // strap buckle
            translate([0, 0, 0.0150]) hull() { cube([0.024, 0.016, 0.002], center = true); translate([0, 0, 0.0015]) cube([0.020, 0.012, 0.003], center = true); }
    }
}

// v2 Telescopic Staff: body grip tube with raised grip ribs and team plates, two telescoping
// steel stages per side with lipped collars, trim end caps with glowing emitter rings.
module staff2() {
    c16 = cos(180 / 16);
    translate([0, 0, 0.0222 * c16]) {
        P("body") lathe([[-0.150, 0.0190], [-0.140, 0.0200], [0.140, 0.0200], [0.150, 0.0190]], 8);
        P("trim") {
            for (s = [-1, 1]) lathe(s < 0 ? [[-0.170, 0.0170], [-0.164, 0.0222], [-0.146, 0.0222], [-0.140, 0.0200]]
                                          : [[0.140, 0.0200], [0.146, 0.0222], [0.164, 0.0222], [0.170, 0.0170]], 16);
            for (x = [-0.100, -0.065, 0.065, 0.100]) xring(x - 0.005, x + 0.005, 0.0212, 0.0018, 8);
            topplate(0.0188, 0.0035, 0.0012) rotate(30) circle(r = 0.012, $fn = 6);
        }
        P("steel") for (s = [-1, 1]) mirror([s < 0 ? 1 : 0, 0, 0]) {
            lathe([[0.168, 0.0150], [0.390, 0.0150]], 12);                                         // stage 1
            lathe([[0.386, 0.0148], [0.390, 0.0170], [0.402, 0.0170], [0.406, 0.0122]], 16);       // lip
            lathe([[0.404, 0.0118], [0.520, 0.0118]], 12);                                         // stage 2
        }
        P("body") for (s = [-1, 1]) mirror([s < 0 ? 1 : 0, 0, 0])
            lathe([[0.494, 0.0118], [0.500, 0.0175], [0.538, 0.0190], [0.545, 0.0170], [0.549, 0.0100], [0.549, 0.0]], 16);
        P("trim") for (s = [-1, 1]) mirror([s < 0 ? 1 : 0, 0, 0]) xring(0.506, 0.513, 0.0192, 0.0018);
        P("glowCyan") for (s = [-1, 1]) mirror([s < 0 ? 1 : 0, 0, 0]) {
            xring(0.526, 0.533, 0.0196, 0.0018, 12);
            xring(0.300, 0.308, 0.0160, 0.0012, 12);
        }
        P("trim") for (s = [-1, 1]) mirror([s < 0 ? 1 : 0, 0, 0]) xring(0.170, 0.182, 0.0168, 0.002);
    }
    P("body") translate([0, 0, 0.0222 * c16]) translate([0, 0, 0.0005])
        topplate(0.0213, 0.0018, 0.0006) scale(0.0085) s_chevron();
}

if (v == 0) staff0();
if (v == 1) staff1();
if (v == 2) staff2();
if (v == 5) staff5();
if (v == 6) staff6();
