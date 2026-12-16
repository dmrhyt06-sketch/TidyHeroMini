// Family: serum_vial — toy-like lab glassware and serum containers.
// Units: meters. Z up, front = -Y, origin = bottom-center.
// Parts: glass (light blue), body (liquid / caps color), trim (racks, stoppers, handles), metal / rubber where noted.
// Demo variants 7..11 = "Bubbling Flask" (lab, Chem; see the bottom of this file).
include <../../lib/rounded.scad>
part = "all";
v = 0;

// [kind, size]
// kinds: 0 test-tube rack, 1 vial, 2 flask, 3 petri stack, 4 sample case, 5 injector pen, 6 dropper bottle
V = [
    [0, 0.15],   // 0 Tüp Rafı
    [1, 0.08],   // 1 Serum Şişesi
    [2, 0.13],   // 2 Deney Şişesi
    [3, 0.045],  // 3 Petri Kabı Yığını
    [4, 0.24],   // 4 Numune Çantası
    [5, 0.16],   // 5 Enjektör Kalem
    [6, 0.10],   // 6 Damlalıklı Şişe
    // demo series: Bubbling Flasks (fx_vial_rack groups g0..g4 = v8, v7, v9, v10, v11)
    [7, 0],      // 7 Round-Bottom Flask (g1)
    [8, 0],      // 8 Volumetric Flask   (g0)
    [9, 0],      // 9 Erlenmeyer Flask   (g2)
    [10, 0],     // 10 Spouted Beaker    (g3)
    [11, 0],     // 11 Side-Arm Flask    (g4)
];
k = V[v][0]; S = V[v][1];

// revolve a 2D half-profile (x = radius, y = height) split at height zl: below = liquid (body), above = glass
module filled(zl, fn = 24) {
    P("body") rotate_extrude($fn = fn) intersection() { children(); square([1, zl]); }
    P("glass") rotate_extrude($fn = fn) intersection() { children(); translate([0, zl]) square([1, 1]); }
}

if (k == 0) {   // rack with four test tubes
    w = S; d = 0.045; n = 4; pitch = (w - 0.03) / (n - 1); tr = 0.009;
    P("trim") {
        soft(w, d, 0.01, 0.006, 0.003, 1, $fn = 8);
        translate([0, 0, 0.06]) difference() {
            soft(w, d, 0.01, 0.006, 0.003, 1, $fn = 8);
            for (i = [0 : n - 1]) translate([-w / 2 + 0.015 + i * pitch, 0, -0.01]) cylinder(r = tr + 0.002, h = 0.04, $fn = 12);
        }
        for (sx = [-1, 1]) translate([sx * (w / 2 - 0.005) - 0.005, -d * 0.35, 0.005]) cube([0.01, d * 0.7, 0.06]);
    }
    for (i = [0 : n - 1]) translate([-w / 2 + 0.015 + i * pitch, 0, 0.01]) {
        hgt = 0.1 - (i % 2) * 0.012;
        translate([0, 0, 0]) filled(0.045 - (i % 3) * 0.008, 12) polygon([[0, 0], [tr * 0.7, 0], [tr, 0.004], [tr, hgt], [0, hgt]]);
        P("trim") translate([0, 0, hgt - 0.004]) cylinder(r = tr + 0.002, h = 0.016, $fn = 12);
    }
}
if (k == 1) {   // single serum vial: liquid lower part, glass top, cap
    r = 0.018; h = S;
    filled(h * 0.5) polygon([[0, 0], [r, 0], [r, h * 0.72], [r * 0.55, h * 0.8], [0, h * 0.8]]);
    P("trim") translate([0, 0, h * 0.8 - 0.002]) softcyl(r * 0.7, h * 0.2 + 0.002, 0.004, 2, 20);
}
if (k == 2) {   // conical lab flask with stopper
    rb = 0.05; h = S; nh = 0.03;
    filled(0.04, 28) polygon([[0, 0], [rb, 0], [0.014, h - nh], [0.014, h - 0.012], [0, h - 0.012]]);
    P("glass") translate([0, 0, h - nh - 0.002]) cylinder(r = 0.017, h = 0.005, $fn = 18);
    P("trim") translate([0, 0, h - 0.014]) cylinder(r1 = 0.012, r2 = 0.016, h = 0.022, $fn = 16);
}
if (k == 3) {   // three petri dishes, slightly offset
    r = S;
    for (i = [0 : 2]) translate([(i - 1) * 0.004, (i % 2) * 0.004, i * 0.016]) {
        P("body") cylinder(r = r, h = 0.009, $fn = 28);
        P("glass") translate([0, 0, 0.0085]) cylinder(r = r + 0.002, h = 0.008, $fn = 28);
    }
}
if (k == 4) {   // sample case lying flat: shell, glass top window, handle, latches
    w = S; d = 0.16; h = 0.07;
    P("body") soft(w, d, h, 0.018, 0.012, 2);
    P("glass") translate([0, 0.01, h - 0.003]) linear_extrude(0.006) rr2(w * 0.6, d * 0.5, 0.012);
    P("trim") translate([0, -d / 2, h * 0.5]) difference() {
        hull() { for (sx = [-1, 1]) translate([sx * 0.045, -0.006, 0]) rotate([90, 0, 0]) cylinder(r = 0.012, h = 0.018, center = true, $fn = 14); }
        hull() { for (sx = [-1, 1]) translate([sx * 0.036, -0.006, 0]) rotate([90, 0, 0]) cylinder(r = 0.005, h = 0.03, center = true, $fn = 10); }
        translate([0, 0.02, 0]) cube([0.2, 0.04, 0.1], center = true);
    }
    P("metal") for (sx = [-1, 1]) translate([sx * w * 0.36, -d / 2 - 0.002, h * 0.5]) cube([0.024, 0.008, 0.028], center = true);
}
if (k == 5) {   // injector pen lying along X: octagonal body, glass window, cap + clip
    R = 0.012; L = S; cz = R * cos(22.5);
    translate([0, 0, cz]) {
        P("body") {
            translate([-L * 0.08, 0, 0]) rotate([22.5, 0, 0]) xrod(L * 0.64, R, 8);
            translate([-L / 2 + 0.012, 0, 0]) rotate([22.5, 0, 0]) xrod(0.024, R * 1.2, 8);
        }
        P("glass") translate([L * 0.25, 0, 0]) rotate([22.5, 0, 0]) xrod(L * 0.06, R * 0.95, 8);
        P("trim") {
            translate([L * 0.38, 0, 0]) rotate([22.5, 0, 0]) xrod(L * 0.22, R * 1.06, 8);
            translate([L * 0.36, 0, R]) cube([L * 0.14, 0.006, 0.006], center = true);
        }
    }
}
if (k == 6) {   // dropper bottle: liquid / glass body, collar, rubber bulb
    r = 0.022; h = S;
    filled(h * 0.3) polygon([[0, 0], [r, 0], [r, h * 0.45], [r * 0.5, h * 0.55], [0, h * 0.55]]);
    P("trim") translate([0, 0, h * 0.54]) cylinder(r = r * 0.62, h = h * 0.14, $fn = 20);
    P("rubber") hull() {
        translate([0, 0, h * 0.67]) cylinder(r = r * 0.5, h = 0.004, $fn = 16);
        translate([0, 0, h - r * 0.55]) sphere(r * 0.55, $fn = 16);
    }
}

// ---- demo series (kinds 7..11): Bubbling Flasks ----
// ONE object: a clear glass lab flask (glassClear, ComicGlass round mode; ItemFactory adds its shadow proxy) with the
// liquid in the owner's hero colour (body, 1.5 mm inside the glass), bubbling over: big cream foam balls spill over
// the neck (cream) and a cork (lightWood) is popped up, tipped, on top of the foam. Hook on every variant: the foam
// crown + tipped cork over a glass vessel. Real sizes (no scale), heights incl. the cork:
//   v8 Volumetric 0.21 (ball bulb, long neck) / v7 Round-Bottom 0.19 (ball on a cork ring stand) / v9 Erlenmeyer 0.17
//   / v10 Spouted Beaker 0.14 (foam heaped over the rim) / v11 Side-Arm Flask 0.12.
// Parts: glassClear, body (liquid), cream (foam), lightWood (cork, ring stand).
GL = 0.0015;    // glass wall: liquid inset

function ctop(r, z, c) = [[r, z - c], [r - 0.366 * c, z - 0.366 * c], [r - c, z]];
function arcp(cx, cz, r, a0, a1, n) = [for (i = [0 : n]) let(a = a0 + (a1 - a0) * i / n) [cx + r * cos(a), cz + r * sin(a)]];
function dd(p) = [for (i = [0 : len(p) - 1]) if (i == 0 || norm(p[i] - p[i - 1]) > 1e-6) p[i]];

// glass from a half-profile (closed to the axis), liquid = the same profile shrunk by GL, cut at fill height zl
module vessel(prof, zl, fn = 24) {
    P("glassClear") rotate_extrude($fn = fn) polygon(dd(prof));
    P("body") rotate_extrude($fn = fn) intersection() {
        offset(delta = -GL) union() { polygon(dd(prof)); mirror([1, 0]) polygon(dd(prof)); }   // mirrored, so the liquid stays closed on the axis
        translate([0, -1]) square([1, 1 + zl]);
    }
}
// foam crown over a neck of radius rn whose lip is at z0; s = ball size. drips run down the outside of the neck.
// Cork (radius rc, height hc) pushed up and tipped on top of it.
module foam(z0, rn, s, rc, hc, tilt = 16, drips = [[-35, 0.9], [150, 0.6]]) {
    P("cream") {
        translate([0, 0, z0 + 0.25 * s]) sphere(s, $fn = 12);
        for (a = [20, 140, 260]) rotate(a) translate([rn + 0.35 * s, 0, z0 - 0.05 * s]) sphere(0.78 * s, $fn = 12);
        for (d = drips) rotate(d[0] - 90) translate([rn + 0.15 * s, 0, z0 - d[1] * 1.6 * s]) scale([0.8, 0.8, 1.15]) sphere(0.55 * s, $fn = 12);
    }
    P("lightWood") translate([0.15 * s, 0, z0 + 0.75 * s]) rotate([tilt, -tilt * 0.6, 0])
        rotate_extrude($fn = 16) polygon(concat([[0, 0], [rc * 0.82, 0]], ctop(rc, hc, 0.0035), [[0, hc]]));
}

if (k == 8) {   // Volumetric: ball bulb with a flat foot, long thin neck
    Rb = 0.050; cz = 0.047; rn = 0.0115; zn = 0.165;
    prof = concat([[0, 0]], arcp(0, cz, Rb, -70, 78, 8), [[rn, cz + Rb * sin(78) + 0.004], [rn, zn], [rn + 0.0025, zn + 0.002], [rn + 0.0025, zn + 0.006], [0, zn + 0.006]]);
    vessel(prof, 0.058);
    P("body") translate([0, -0.0, 0]) rotate_extrude($fn = 24) polygon([[rn + 0.0006, 0.135], [rn + 0.0022, 0.135], [rn + 0.0022, 0.139], [rn + 0.0006, 0.139]]);   // fill mark ring
    foam(zn + 0.006, rn + 0.0025, 0.0165, 0.0135, 0.022);
}
if (k == 7) {   // Round-bottom: ball flask sitting on a cork ring
    Rb = 0.050; cz = 0.056; rn = 0.0135; zn = 0.143;
    prof = concat(arcp(0, cz, Rb, -90, 74, 9), [[rn, cz + Rb * sin(74) + 0.003], [rn, zn], [rn + 0.0028, zn + 0.002], [rn + 0.0028, zn + 0.006], [0, zn + 0.006]]);
    vessel(prof, 0.064);
    P("lightWood") rotate_extrude($fn = 16) polygon([[0.021, 0.001], [0.024, 0], [0.034, 0], [0.037, 0.001], [0.038, 0.004], [0.038, 0.011], [0.036, 0.0145], [0.027, 0.0145], [0.024, 0.0125], [0.021, 0.008]]);   // cork ring stand
    foam(zn + 0.006, rn + 0.0028, 0.0165, 0.015, 0.023, 14, [[-40, 0.9], [130, 0.7]]);
}
if (k == 9) {   // Erlenmeyer: wide cone, short neck
    rb = 0.055; rn = 0.0125; zs = 0.100; zn = 0.128;
    prof = concat([[0, 0], [rb - 0.006, 0]], arcp(rb - 0.006, 0.006, 0.006, -90, -14, 2),
                  [[rn + 0.002, zs], [rn, zs + 0.006], [rn, zn], [rn + 0.0025, zn + 0.002], [rn + 0.0025, zn + 0.006], [0, zn + 0.006]]);
    vessel(prof, 0.042);
    foam(zn + 0.006, rn + 0.0025, 0.0155, 0.0135, 0.021, 18, [[-30, 0.9], [160, 0.8]]);
}
if (k == 10) {   // Spouted beaker: straight cylinder, rolled rim, pinched spout; foam heaped over the whole rim
    rb = 0.040; hb = 0.094;
    prof = [[0, 0], [rb - 0.004, 0], [rb - 0.0012, 0.0012], [rb, 0.004], [rb, hb], [rb + 0.0025, hb + 0.002], [rb + 0.0025, hb + 0.005], [0, hb + 0.005]];
    vessel(prof, 0.050);
    P("glassClear") translate([0, -rb, hb - 0.006]) rotate([20, 0, 0]) hull() {                       // spout
        translate([0, 0.006, 0]) cylinder(r = 0.012, h = 0.010, $fn = 12);
        translate([0, -0.006, 0.006]) cylinder(r = 0.006, h = 0.004, $fn = 12);
    }
    P("cream") for (a = [60, 180, 300]) rotate(a) translate([rb * 0.60, 0, hb + 0.004]) sphere(0.0175, $fn = 12);   // foam ring over the rim
    foam(hb + 0.010, 0.010, 0.0165, 0.0125, 0.020, 22, [[-30, 0.9], [-150, 1.1]]);
}
if (k == 11) {   // Side-arm flask: small cone with a glass side arm out of the neck
    rb = 0.038; rn = 0.0105; zs = 0.064; zn = 0.084;
    prof = concat([[0, 0], [rb - 0.005, 0]], arcp(rb - 0.005, 0.005, 0.005, -90, -14, 2),
                  [[rn + 0.002, zs], [rn, zs + 0.005], [rn, zn], [rn + 0.0022, zn + 0.002], [rn + 0.0022, zn + 0.005], [0, zn + 0.005]]);
    vessel(prof, 0.028);
    P("glassClear") translate([0, 0, zs + 0.010]) rotate([0, 100, 0]) cylinder(r = 0.0050, h = 0.040, $fn = 12);     // side arm
    foam(zn + 0.005, rn + 0.0022, 0.0130, 0.0115, 0.018, 16, [[-40, 0.8], [200, 0.6]]);
}
