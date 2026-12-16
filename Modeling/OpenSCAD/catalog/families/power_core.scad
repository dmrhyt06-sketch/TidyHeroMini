// Family: power_core = BATTERY (lab, Tech). The family id stays "power_core" (saves, album, SpotIds).
// Units: meters. Z up, front = -Y, origin = bottom-center. Every battery LIES along X, "+" end at +X; the lab
// panel (fx_core_panel, itemEuler -90) clips it horizontally and shows its top (+Z) face.
// Shared hook on every variant: an exaggerated steel "+" terminal, embossed "+" and "-" signs (trim) and a
// 3-bar cyan charge window on top. Sizes step down biggest first (fixtures.json groups [2, 0, 6, 1, 5]):
//   v2 Big Cell 0.20 (g0), v0 Hex Cell 0.18 (g1), v6 Power Brick 0.16 (g2, two terminals), v1 Twin Pack 0.14 (g3),
//   v5 Button Stack 0.09 (g4).
// Parts: body (casing, hero colour), trim (minus-end band, signs, window frame), steel (terminals, end caps),
//        glowCyan (charge bars).
include <../../lib/rounded.scad>
part = "all";
v = 0;

// ---- helpers ----
// profile along X: rotate_extrude of an (r, x) profile, two-facet (60/30 deg) chamfers of size c at both ends
module bt_can(R, x0, x1, c, fn = 24) rotate([0, 90, 0]) rotate(180 / fn) rotate_extrude($fn = fn)
    polygon([[0, x0], [R - c, x0], [R - 0.366 * c, x0 + 0.366 * c], [R, x0 + c],
             [R, x1 - c], [R - 0.366 * c, x1 - 0.366 * c], [R - c, x1], [0, x1]]);
// rotate([0, 90, 0]) maps the extrusion axis +z to +x: the can spans x0..x1.
// raised "+" and "-" signs (trim) on a surface at height zt
module bt_plus(x, zt, s = 0.026, y = 0) P("trim") translate([x, y, zt - 0.006]) {
    translate([-s / 2, -0.0045, 0]) cube([s, 0.009, 0.0095]);
    translate([-0.0045, -s / 2, 0]) cube([0.009, s, 0.0095]);
}
module bt_minus(x, zt, s = 0.024, y = 0) P("trim") translate([x - s / 2, y - 0.0045, zt - 0.006]) cube([s, 0.009, 0.0095]);
// charge window: trim frame plate + 3 cyan bars, on a surface at height zt
module bt_window(x, zt, w = 0.054, d = 0.030, y = 0) {
    P("trim") translate([x, y, zt - 0.008]) hull() {
        linear_extrude(0.0095) rr2(w, d, 0.006);
        linear_extrude(0.011) rr2(w - 0.004, d - 0.004, 0.004);
    }
    P("glowCyan") for (i = [-1 : 1]) translate([x + i * (w - 0.012) / 3, y, zt + 0.0025])
        linear_extrude(0.0025) rr2((w - 0.016) / 3 - 0.003, d - 0.011, 0.002);
}
// exaggerated "+" terminal: shoulder disc + big nub with a chamfered face, axis along +X at height zc
module bt_tip(x, zc, R, y = 0, fn = 24) P("steel") translate([x, y, zc]) {
    bt_can(R * 0.80, -0.002, 0.006, 0.002, fn);
    bt_can(R * 0.46, 0.004, 0.022, 0.005, fn - 4);
}
module bt_cap(x, zc, R, y = 0, fn = 24) P("steel") translate([x, y, zc]) bt_can(R * 0.86, -0.006, 0.002, 0.002, fn);

// ---- v2 Big Cell (0.20): round cell ----
module bat2() {
    R = 0.043; zc = R;
    P("body") translate([0, 0, zc]) bt_can(R, -0.095, 0.075, 0.006);
    P("trim") translate([0, 0, zc]) bt_can(R + 0.0025, -0.090, -0.058, 0.003);
    bt_cap(-0.095, zc, R); bt_tip(0.076, zc, R);
    bt_plus(0.050, 2 * R); bt_minus(-0.040, 2 * R); bt_window(0.004, 2 * R);
}

// ---- v0 Hex Cell (0.18): hexagonal cell, flat face down ----
// hexagonal can along X (flat faces top and bottom), circumradius Rc, two-facet end chamfers of size c
module hexcan(Rc, x0, x1, c) rotate([0, 90, 0]) rotate(30) hull() {
    translate([0, 0, x0 + c]) cylinder(r = Rc, h = x1 - x0 - 2 * c, $fn = 6);
    translate([0, 0, x0 + 0.366 * c]) cylinder(r = Rc - 0.366 * c, h = x1 - x0 - 0.732 * c, $fn = 6);
    translate([0, 0, x0]) cylinder(r = Rc - c, h = x1 - x0, $fn = 6);
}module bat0() {
    Rc = 0.046; ap = Rc * cos(30); zc = ap;
    P("body") translate([0, 0, zc]) hexcan(Rc, -0.085, 0.068, 0.006);
    P("trim") translate([0, 0, zc]) rotate([0, 90, 0]) rotate(30) translate([0, 0, -0.080]) cylinder(r = Rc + 0.003, h = 0.028, $fn = 6);
    bt_cap(-0.085, zc, ap * 0.95); bt_tip(0.068, zc, ap);
    bt_plus(0.036, 2 * ap); bt_minus(-0.050, 2 * ap); bt_window(-0.004, 2 * ap);
}

// ---- v6 Power Brick (0.16): box battery, two terminals on the + end ----
module bat6() {
    L = 0.140; W = 0.080; H = 0.056;
    P("body") translate([-0.010, 0, 0]) hull() {
        translate([0, 0, 0.004]) linear_extrude(H - 0.008) rr2(L, W, 0.010);
        linear_extrude(H) rr2(L - 0.0044, W - 0.0044, 0.008);
        translate([0, 0, 0.0015]) linear_extrude(H - 0.003) rr2(L - 0.0016, W - 0.0016, 0.009);
    }
    P("trim") translate([-0.064, 0, -0.0012 + 0.0012]) hull() {                 // minus-end band
        translate([0, 0, 0.004]) linear_extrude(H - 0.008) rr2(0.026, W + 0.005, 0.010);
        translate([0, 0, 0.0005]) linear_extrude(H - 0.001) rr2(0.024, W + 0.001, 0.008);
    }
    P("steel") {
        translate([0.060, -0.019, H / 2]) bt_can(0.016, -0.002, 0.020, 0.004, 20);         // big round "+"
        translate([0.062, 0.021, H / 2]) rotate([0, 90, 0]) rotate(30) translate([0, 0, -0.004]) cylinder(r = 0.012, h = 0.014, $fn = 6);  // hex "-"
    }
    bt_plus(0.040, H, 0.024, -0.019); bt_minus(0.040, H, 0.020, 0.022); bt_window(-0.014, H, 0.050, 0.032);
}

// ---- v1 Twin Pack (0.14): two round cells in a trim strap ----
module bat1() {
    R = 0.026; zc = R; dy = 0.0275;
    for (s = [-1, 1]) {
        P("body") translate([0, s * dy, zc]) bt_can(R, -0.058, 0.052, 0.004, 20);
        bt_cap(-0.058, zc, R, s * dy, 16); bt_tip(0.053, zc, R, s * dy, 18);
        bt_plus(0.034, 2 * R, 0.020, s * dy);
    }
    P("trim") translate([-0.026, 0, zc]) rotate([0, 90, 0]) linear_extrude(0.044, center = true)   // strap
        hull() for (s = [-1, 1]) translate([0, s * dy]) circle(r = R + 0.003, $fn = 20);
    bt_window(-0.026, 2 * R + 0.003, 0.038, 0.046);
    bt_minus(-0.026, 2 * R + 0.003, 0.016, 0.040);
}

// ---- v5 Button Stack (0.09): three coin cells in a row ----
module bat5() {
    R = 0.036; zc = R;
    P("body") for (i = [0 : 2]) translate([-0.042 + i * 0.024, 0, zc]) bt_can(R, 0, 0.021, 0.004);
    P("trim") {
        translate([0, 0, zc]) bt_can(R * 0.86, -0.043, 0.032, 0.002);           // spine between the coins
        translate([-0.006, 0, 0]) hull() {                                      // clip strap over the top
            translate([0, 0, 2 * R - 0.006]) linear_extrude(0.010) rr2(0.034, 0.034, 0.006);
        }
    }
    bt_tip(0.031, zc, R);
    P("glowCyan") for (i = [-1 : 1]) translate([-0.006 + i * 0.0095, 0, 2 * R + 0.0035]) linear_extrude(0.0025) rr2(0.0065, 0.022, 0.002);
    bt_plus(0.019, 2 * R + 0.0005, 0.016);
}

if (v == 0) bat0();
if (v == 1) bat1();
if (v == 2) bat2();
if (v == 5) bat5();
if (v == 6) bat6();
