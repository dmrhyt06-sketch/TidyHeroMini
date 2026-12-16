// Family: polearm — the armory's "Blades & Spears" (hero gear), lying flat along X, blade / head at +X.
// Units: meters. Z up, front = -Y, origin = bottom-center.
// Demo variants (round 26, owner: "the spears look like toys, make them sharp; swords take three of the spear places"):
//   v1 Leaf-Blade Spear, v7 Flame-Tip Spear  (sharp ground heads, needle points, faceted shafts, butt spikes)
//   v6 Faultline Greatsword  (stone chevron segments on a glowing rail, piston guard; the segments float, see FloatingChunks)
//   v0 Circuit Katana        (curved cyber blade with a glowing edge and a twin-rail channel, hexagon frame guard)
//   v2 Fangback Saber        (curved blade in the hero colour with a forward-raking saw back, glowing fuller windows)
// Every blade is a loft of real cross-sections (diamond / single-edge with a shinogi line) down to a ~1 mm edge and a point.
// Variants 3, 4, 5 are the old non-demo blockout heads (unused).
include <../../lib/rounded.scad>
part = "all";
v = 0;

// [type, total length, shaft radius, head part, wrap part, glow part ("" none)]
// type: 0 trident, 1 leaf spear, 2 glaive, 3 forked staff + orb, 4 harpoon, 5 double-ended spear, 6 crescent spear, 7 flame spear
V = [
    [0, 1.50, 0.016, "gold",  "leather", "glowCyan"],   // 0 (now the Circuit Katana)
    [1, 1.60, 0.015, "steel", "leather", ""],           // 1 (now the Leaf-Blade Spear)
    [2, 1.45, 0.017, "steel", "trim",    ""],           // 2 (now the Fangback Saber)
    [3, 1.35, 0.017, "gold",  "leather", "glowYellow"], // 3 Çatallı Küre Asası
    [4, 1.30, 0.015, "steel", "fabric",  ""],           // 4 İpli Zıpkın
    [5, 1.70, 0.016, "steel", "leather", ""],           // 5 Çift Uçlu Mızrak
    [6, 1.55, 0.016, "gold",  "leather", ""],           // 6 (now the Faultline Greatsword)
    [7, 1.40, 0.016, "gold",  "dark",    "glowRed"],    // 7 (now the Flame-Tip Spear)
];
p = V[v];
TY = p[0]; LT = p[1]; RS = p[2]; HP = p[3]; WP = p[4]; GP = p[5];
HLEN = [0.32, 0.31, 0.40, 0.30, 0.20, 0.23, 0.30, 0.34][TY];
ZC = TY == 3 ? 0.045 : TY == 4 ? 0.038 : 0.027;     // shaft axis height (lowest part touches z = 0)
TH = 0.016;                                          // head plate thickness
XH = LT / 2 - HLEN;                                  // head base x

module mirY() { children(); mirror([0, 1, 0]) children(); }
module blunt(a = 0.004) offset(r = a) offset(delta = -a) children();

module trident2d() blunt() {
    polygon([[0, -0.013], [0.25, -0.013], [0.25, -0.032], [0.32, 0], [0.25, 0.032], [0.25, 0.013], [0, 0.013]]);
    mirY() {
        polygon([[0, 0.0], [0.035, 0.105], [0.075, 0.105], [0.05, 0.0]]);
        polygon([[0.05, 0.083], [0.21, 0.083], [0.21, 0.07], [0.27, 0.095], [0.21, 0.122], [0.21, 0.105], [0.05, 0.105]]);
    }
}
module leaf2d() let(u = [[0, 0.018], [0.06, 0.022], [0.12, 0.056], [0.2, 0.05], [0.27, 0.026], [0.31, 0]])
    blunt() polygon(concat(u, [for (i = [len(u) - 2 : -1 : 0]) [u[i][0], -u[i][1]]]));
module glaive2d() blunt() {
    polygon([[0, -0.022], [0.30, -0.02], [0.40, 0.02], [0.37, 0.06], [0.28, 0.088], [0.15, 0.08], [0.06, 0.042], [0, 0.022]]);
    polygon([[0.08, -0.015], [0.10, -0.055], [0.14, -0.06], [0.13, -0.015]]);
}
module fork2d() blunt() {
    difference() {
        hull() { translate([0, -0.03]) square([0.03, 0.06]); translate([0.19, 0]) circle(r = 0.095, $fn = 28); }
        translate([0.19, 0]) circle(r = 0.068, $fn = 28);
        translate([0.24, -0.045]) square([0.2, 0.09]);
    }
    translate([0, -0.01]) square([0.13, 0.02]);
}
module harpoon2d() blunt(0.003) {
    translate([0, -0.012]) square([0.1, 0.024]);
    polygon([[0.08, -0.042], [0.2, 0], [0.08, 0.042]]);
    polygon([[0.09, 0.03], [0.02, 0.062], [0.05, 0.01]]);
    polygon([[0.09, -0.03], [0.045, -0.05], [0.06, -0.01]]);
}
module crescent2d() blunt() {
    scale([0.95, 0.7]) leaf2d();
    intersection() {
        translate([0.1, 0]) difference() { translate([0, -0.02]) circle(r = 0.1, $fn = 32); translate([0, -0.062]) circle(r = 0.095, $fn = 32); }
        translate([0, 0.005]) square([0.3, 0.2]);
    }
}
module flame2d() blunt(0.003) polygon([[0, 0.02], [0.05, 0.05], [0.09, 0.033], [0.135, 0.072], [0.18, 0.042], [0.23, 0.062],
    [0.27, 0.025], [0.34, 0], [0.29, -0.03], [0.24, -0.052], [0.19, -0.028], [0.14, -0.062], [0.09, -0.034], [0.05, -0.056], [0, -0.02]]);

module head2d() {
    if (TY == 0) trident2d();
    if (TY == 1) leaf2d();
    if (TY == 2) glaive2d();
    if (TY == 3) fork2d();
    if (TY == 4) harpoon2d();
    if (TY == 5) scale(0.75) leaf2d();
    if (TY == 6) crescent2d();
    if (TY == 7) flame2d();
}
module plate(t) translate([0, 0, -t / 2]) linear_extrude(t) children();

NEW = v == 7 || v == 2 || v == 0 || v == 6 || v == 1;

if (!NEW) translate([0, 0, ZC]) {
    xs0 = TY == 5 ? -XH : -LT / 2 + 0.015;
    // Shaft
    P("body") translate([(xs0 + XH) / 2, 0, 0]) xrod(XH - xs0 + 0.02, RS, 12);
    // Heads, collars, butt cap
    for (m = TY == 5 ? [0, 1] : [0]) mirror([m, 0, 0]) {
        P(HP) {
            translate([XH, 0, 0]) plate(TH) head2d();
            translate([XH - 0.01, 0, 0]) xrod(0.05, RS + 0.009, 12);
            translate([XH - 0.05, 0, 0]) xrod(0.012, RS + 0.006, 12);
        }
        if (GP != "") P(GP) translate([XH, 0, 0]) {
            if (TY == 0) translate([0.03, 0, 0]) scale([1, 1, 0.75]) sphere(r = 0.022, $fn = 12);
            if (TY == 3) translate([0.19, 0, 0]) sphere(r = 0.045, $fn = 16);
            if (TY == 7) plate(TH + 0.006) offset(delta = -0.014) flame2d();
        }
    }
    if (TY != 5) P(HP) translate([-LT / 2 + 0.024, 0, 0]) {
        scale([1, 1, 1]) sphere(r = RS + 0.008, $fn = 12);
        translate([0.025, 0, 0]) xrod(0.04, RS + 0.004, 12);
    }
    // Grip wraps
    P(WP) {
        if (TY == 5) xrod(0.34, RS + 0.004, 12);
        else translate([-LT * 0.08, 0, 0]) xrod(0.3, RS + 0.004, 12);
        for (s = TY == 5 ? [-1, 1] : [1]) translate([s * (XH - 0.11), 0, 0]) xrod(0.05, RS + 0.004, 12);
        if (TY == 4) for (i = [0 : 2]) translate([XH - 0.16 - i * 0.022, 0, 0]) rotate([0, 90, 0]) torus(0.03, 0.008, 14, 6);
    }
}

// ---------------------------------------------------------------------------------------------
// Chamfered primitives (flats on the axes)
// ---------------------------------------------------------------------------------------------
module a_ring(r, fn) rotate(180 / fn) cylinder(r = max(0.0005, r), h = 0.0002, center = true, $fn = fn);
module a_xo(x0, x1, r0, r1, ch = 0.003, fn = 8) hull() for (s = [[x0, r0 - ch], [x0 + ch, r0], [x1 - ch, r1], [x1, r1 - ch]])
    translate([s[0], 0, 0]) rotate([0, 90, 0]) a_ring(s[1], fn);
module xr(x, r, fn = 8) translate([x, 0, 0]) rotate([0, 90, 0]) a_ring(r, fn);
// convex plate (XY outline) with a 30-degree facet round its top and bottom edges (never a single 45-degree chamfer)
module a_plate(pts, t, c) hull() {
    linear_extrude(t - 2 * c, center = true) polygon(pts);
    linear_extrude(t, center = true) offset(delta = -1.7 * c) polygon(pts);
}
// tilted wrap bands round the X axis (grips)
module wraps(x0, x1, r, pitch, tilt, alt = false, fn = 8) for (i = [0 : floor((x1 - x0) / pitch)])
    translate([x0 + i * pitch, 0, 0]) rotate([alt && i % 2 == 1 ? -tilt : tilt, 0, 0]) rotate([0, 90, 0]) rotate(180 / fn)
        cylinder(r1 = r * 0.985, r2 = r, h = pitch * 0.62, center = true, $fn = fn);

// ---------------------------------------------------------------------------------------------
// Lofted blades. A loft joins rings (same point count) into one closed solid; each ring runs counter-clockwise
// seen from the end the loft runs to (u = right = Z x direction, v = up).
// ---------------------------------------------------------------------------------------------
function lerp(a, b, t) = a + (b - a) * t;
function cl01(t) = max(0, min(1, t));
function sstep(t) = let(c = cl01(t)) c * c * (3 - 2 * c);
function stations(n, pw = 1.4) = [for (i = [0 : n]) 1 - pow(1 - i / n, pw)];   // denser toward u = 1 (the point)
module loft(R) {
    n = len(R); m = len(R[0]);
    polyhedron(points = [for (r = R) each r],
        faces = concat([[for (j = [0 : m - 1]) j]],
            [for (i = [0 : n - 2], j = [0 : m - 1]) [i * m + j, (i + 1) * m + j, (i + 1) * m + (j + 1) % m, i * m + (j + 1) % m]],
            [[for (j = [m - 1 : -1 : 0]) (n - 1) * m + j]]), convexity = 8);
}
function xring(x, sec) = [for (q = sec) [x, q[0], q[1]]];
// ring at c (XY) running along d (XY), section in (u, v)
function dring(c, d, sec) = let(l = norm([d[0], d[1]]), R = [-d[1] / l, d[0] / l]) [for (q = sec) [c[0] + q[0] * R[0], c[1] + q[0] * R[1], q[1]]];
// double-edged diamond section: centre y0, half width w, thickness tc at the midrib (flat half-width fm), te at the edges
function sdia(y0, w, tc, te, fm = 0.0015) = let(f = min(fm, w * 0.3))
    [[y0 + w, -te / 2], [y0 + w, te / 2], [y0 + f, tc / 2], [y0 - f, tc / 2], [y0 - w, te / 2], [y0 - w, -te / 2], [y0 - f, -tc / 2], [y0 + f, -tc / 2]];
function rect(y0, hw, hz) = [[y0 + hw, -hz], [y0 + hw, hz], [y0 - hw, hz], [y0 - hw, -hz]];
// single-edged section, back at yb (face thickness tbk, chamfer cb to tb), flat to the ridge ys = yb - sf (yb - ye) (ts),
// ground to te at the edge ye. sback = back .. yg, sedge = yg .. edge (the edge strip is its own part).
function tat(y, ys, ye, ts, te) = te + (ts - te) * (y - ye) / max(1e-6, ys - ye);
function ys_of(yb, ye, sf) = yb - sf * (yb - ye);
function yg_of(yb, ye, sf, gw) = ye + min(gw, 0.4 * (ys_of(yb, ye, sf) - ye));
function sback(yb, ye, tbk, tb, ts, te, sf, gw) = let(ys = ys_of(yb, ye, sf), cb = min(0.0018, (yb - ys) * 0.35), yg = yg_of(yb, ye, sf, gw), tg = tat(yg, ys, ye, ts, te))
    [[yb, -tbk / 2], [yb, tbk / 2], [yb - cb, tb / 2], [ys, ts / 2], [yg, tg / 2], [yg, -tg / 2], [ys, -ts / 2], [yb - cb, -tb / 2]];
function sedge(yb, ye, ts, te, sf, gw) = let(ys = ys_of(yb, ye, sf), yg = yg_of(yb, ye, sf, gw), tg = tat(yg, ys, ye, ts, te))
    [[yg, -tg / 2], [yg, tg / 2], [ye, te / 2], [ye, -te / 2]];

// ---------------------------------------------------------------------------------------------
// Spears (v1, v7): octagonal body-colour shaft r 14 mm, butt spike (own part "steel_2" so the head's hull stays
// on the head), wrapped grip, socket with langets, a lofted diamond head with a flat midrib, 1 mm edges, needle point.
// ---------------------------------------------------------------------------------------------
SR = 0.0140;
module butt_spike() {
    hull() { xr(0, 0.0010); xr(0.056, 0.0146); }
    a_xo(0.052, 0.084, 0.0172, 0.0182, 0.003);
}
module langets(x0, x1, ri) for (s = [-1, 1]) hull() {
    translate([x1 - 0.006, s > 0 ? ri : -ri - 0.0034, -0.004]) cube([0.006, 0.0034, 0.008]);
    translate([x0, s > 0 ? ri : -ri - 0.0034, -0.001]) cube([0.002, 0.0034, 0.002]);
}

module leaf_spear() {
    L = 1.60; X0 = 1.30; HLn = L - X0;
    function w(u) = u < 0.24 ? lerp(0.0105, 0.034, sin(90 * u / 0.24)) : max(0.0004, 0.034 * pow(1 - (u - 0.24) / 0.76, 1.3));
    function tc(u) = 0.0016 + 0.0148 * pow(1 - u, 0.85);
    translate([-L / 2, 0, 0.0182]) {
        P("steel_2") butt_spike();
        P("body") a_xo(0.080, 1.215, SR, SR, 0.0015);
        P("trim") {
            a_xo(0.084, 0.097, 0.0166, 0.0166, 0.002);
            a_xo(0.505, 0.518, 0.0174, 0.0174, 0.002);
            a_xo(0.842, 0.855, 0.0174, 0.0174, 0.002);
            a_xo(1.148, 1.164, 0.0189, 0.0189, 0.002);
            a_xo(1.198, 1.210, 0.0196, 0.0196, 0.002);
            a_xo(1.246, 1.256, 0.0198, 0.0198, 0.002);
        }
        P("leather") wraps(0.527, 0.833, 0.0160, 0.0165, 18);
        P("steel") {
            a_xo(1.166, 1.282, 0.0160, 0.0184, 0.002);
            a_xo(1.280, 1.304, 0.0184, 0.0112, 0.002);
            langets(1.085, 1.170, 0.0125);
            loft([for (u = stations(30)) xring(X0 + HLn * u, sdia(0, w(u), tc(u), 0.0011 - 0.0005 * u, 0.0016))]);
        }
    }
}

module flame_spear() {
    L = 1.45; X0 = 1.13; HLn = L - X0;
    function w(u) = u < 0.18 ? lerp(0.0105, 0.020, sin(90 * u / 0.18)) : u < 0.40 ? lerp(0.020, 0.0215, (u - 0.18) / 0.22)
                  : max(0.0004, 0.0215 * pow(1 - (u - 0.40) / 0.60, 1.45));
    function tc(u) = 0.0017 + 0.0125 * pow(1 - u, 0.9);
    // flame edge: three waves per side, each rising slowly toward the point and dropping sharply, so every crest is a
    // thin forward-pointing flame tip (the edge stays a ground 1 mm edge all along)
    FW = [[0.05, 0.22, 0.020], [0.234, 0.40, 0.016], [0.414, 0.56, 0.011]];
    function fx(u) = len([for (q = FW) if (u >= q[0] && u <= q[1]) 1]) == 0 ? 0 : [for (q = FW) if (u >= q[0] && u <= q[1]) q[2] * pow((u - q[0]) / (q[1] - q[0]), 1.4)][0];
    function fw(u) = w(u) + fx(u);
    FUS = concat([0, 0.0167, 0.0333], [for (q = FW, i = [0 : 8]) lerp(q[0], q[1], i / 8)], [for (i = [0 : 16]) lerp(0.574, 1, 1 - pow(1 - i / 16, 1.4))]);
    WU0 = 0.10; WU1 = 0.62;
    function wt(u) = (u - WU0) / (WU1 - WU0);
    function whw(u) = 0.0004 + 0.0029 * min(1, 5 * wt(u), 2.5 * (1 - wt(u)));
    translate([-L / 2, 0, 0.0182]) {
        P("steel_2") butt_spike();
        P("body") a_xo(0.080, 1.050, SR, SR, 0.0015);
        P("gold") {
            a_xo(0.084, 0.097, 0.0166, 0.0166, 0.002);
            a_xo(0.425, 0.438, 0.0174, 0.0174, 0.002);
            a_xo(0.742, 0.755, 0.0174, 0.0174, 0.002);
            a_xo(1.012, 1.026, 0.0170, 0.0170, 0.002);
            a_xo(1.030, 1.112, 0.0160, 0.0186, 0.002);
            a_xo(1.108, 1.134, 0.0196, 0.0112, 0.002);
            langets(0.955, 1.032, 0.0125);
        }
        P("leather") wraps(0.447, 0.733, 0.0160, 0.0165, -18);
        P("steel") difference() {
            loft([for (u = FUS) xring(X0 + HLn * u, sdia(0, fw(u), tc(u), 0.0011 - 0.0005 * u, 0.0016))]);
            loft([for (i = [0 : 16]) let(u = lerp(WU0, WU1, i / 16)) xring(X0 + HLn * u, rect(0, whw(u), 0.012))]);
        }
        P("bodyGlow") loft([for (i = [0 : 16]) let(u = lerp(WU0, WU1, i / 16))
            xring(X0 + HLn * u, rect(0, whw(u) - 0.0004, max(0.0009, tc(u) / 2 - 0.0013)))]);
    }
}

// ---------------------------------------------------------------------------------------------
// Three-band single-edged section (katana): body colour from the back to the ridge line (shinogi), steel ground bevel
// from the ridge to yg, glowing edge strip yg .. ye (sedge). Rings counter-clockwise like sback.
// ---------------------------------------------------------------------------------------------
function sband(yb, ye, tbk, tb, ts, sf) = let(ys = ys_of(yb, ye, sf), cb = min(0.0018, (yb - ys) * 0.35))
    [[yb, -tbk / 2], [yb, tbk / 2], [yb - cb, tb / 2], [ys, ts / 2], [ys, -ts / 2], [yb - cb, -tb / 2]];
function sgrind(yb, ye, ts, te, sf, gw) = let(ys = ys_of(yb, ye, sf), yg = yg_of(yb, ye, sf, gw), tg = tat(yg, ys, ye, ts, te))
    [[ys, -ts / 2], [ys, ts / 2], [yg, tg / 2], [yg, -tg / 2]];
module yzx(x0, len) translate([x0, 0, 0]) rotate([90, 0, 90]) linear_extrude(len) children();
module quad4() for (sy = [1, -1], sz = [1, -1]) mirror([0, sy < 0 ? 1 : 0, 0]) mirror([0, 0, sz < 0 ? 1 : 0]) children();
module zhex(r, z0, z1) translate([0, 0, z0]) rotate(30) cylinder(r = r, h = z1 - z0, $fn = 6);

// ---------------------------------------------------------------------------------------------
// v0 Circuit Katana (1.12 m, round 26 pass 2): a 44 mm curved blade in three bands - body colour from the back to a
// raised ridge line, a steel ground bevel, a 6.5 mm glowing cutting edge - with a 7 mm through-channel in the body band
// holding a glowing bar (twin-rail look), notched dark spine armour near the guard, a vented collar, a big hexagon frame
// guard with four body-colour plates on pins and trim end caps, an armoured grip whose body segments carry light slits
// onto a glowing core, and a large glowing pommel crystal in a dark cap with a trim ring.
// ---------------------------------------------------------------------------------------------
module circuit_katana() {
    L = 1.12; XB = 0.385; BL = L - XB;
    function yc(u) = 0.030 * u * u - 0.014 * u;
    function bw(u) = lerp(0.044, 0.037, u);
    function ypt() = yc(1) + bw(1) / 2 - 0.011;
    function yb(u) = let(t = cl01((u - 0.90) / 0.10)) yc(u) + bw(u) / 2 - 0.011 * t * t;
    function ye(u) = let(t = cl01((u - 0.86) / 0.14)) lerp(yc(u) - bw(u) / 2, ypt() - 0.0005, pow(t, 1.7));
    function ks(u) = 1 - 0.8 * cl01((u - 0.88) / 0.12);
    function tb(u) = 0.0088 * (1 - 0.3 * u) * ks(u);
    SF = 0.38; GW = 0.0065; TE = 0.0008;
    US = stations(40, 1.35);
    UE = US[len(US) - 3];
    UB = [for (u = US) if (u >= UE) u];
    CU0 = 0.04; CU1 = 0.66;
    function ct(u) = (u - CU0) / (CU1 - CU0);
    function chw(u) = 0.0003 + 0.0032 * min(1, 6 * ct(u), 6 * (1 - ct(u)));
    function cy(u) = yb(u) - 0.0090;
    CUS = [for (i = [0 : 24]) lerp(CU0, CU1, i / 24)];
    HX = [[0.070, 0], [0.036, 0.040], [-0.036, 0.040], [-0.070, 0], [-0.036, -0.040], [0.036, -0.040]];
    EA = [0.036, 0.040]; EB = [0.070, 0]; EN = [0.040, 0.034] / norm([0.040, 0.034]);
    function ep(t, o) = EA + t * (EB - EA) + o * EN;
    // spine armour: three notched steps, each ramping down toward the point
    SP = [[0.00, 0.075, 0.0030], [0.085, 0.150, 0.0024], [0.160, 0.215, 0.0018]];
    SEG = [for (k = [0 : 5]) 0.052 + k * 0.0405];

    translate([-L / 2, 0, 0.040]) {
        P("body") difference() {
            loft([for (u = US) if (u <= UE) xring(XB + BL * u, sband(yb(u), ye(u), tb(u) * 0.62, tb(u), tb(u) * 1.30, SF))]);
            loft([for (u = CUS) xring(XB + BL * u, rect(cy(u), chw(u), 0.014))]);
        }
        P("steel") {
            loft([for (u = US) if (u <= UE) xring(XB + BL * u, sgrind(yb(u), ye(u), tb(u) * 1.30, TE, SF, GW))]);
            loft([for (u = UB) xring(XB + BL * u, sback(yb(u), ye(u), tb(u) * 0.62, tb(u), tb(u) * 1.30, TE, SF, 0))]);
        }
        P("bodyGlow") {
            loft([for (u = US) if (u <= UE) xring(XB + BL * u, sedge(yb(u), ye(u), tb(u) * 1.30, TE, SF, GW))]);
            loft([for (u = CUS) xring(XB + BL * u, rect(cy(u), chw(u) - 0.0004, 0.0027))]);
        }
        P("suitDark") {
            for (s = SP) let(u0 = s[0], u1 = s[1], t0 = tb(u0) / 2 + s[2], t1 = tb(u1) / 2 + s[2] * 0.75)
                loft([for (q = [[u0, t0, 0.0026], [u1, t1, 0.0016]]) let(u = q[0], t = q[1])
                    xring(XB + BL * u, [[yb(u) + q[2], -t * 0.55], [yb(u) + q[2], t * 0.55], [yb(u) + 0.0002, t], [yb(u) - 0.0045, t], [yb(u) - 0.0045, -t], [yb(u) + 0.0002, -t]])]);
            // collar with four vent slits per face
            difference() {
                hull() { translate([0.354, 0, 0]) cube([0.066, 0.052, 0.024], center = true); translate([0.354, 0, 0]) cube([0.060, 0.056, 0.018], center = true); }
                for (x = [0.334, 0.347, 0.360, 0.373], sz = [-1, 1]) translate([x, 0, sz * 0.0150]) cube([0.0050, 0.042, 0.0126], center = true);
            }
            // frame, spokes, centre block, plate pins
            yzx(0.302, 0.018) difference() { polygon(HX); offset(delta = -0.0100) polygon(HX); }
            translate([0.311, 0, 0]) cube([0.018, 0.050, 0.026], center = true);
            for (s = [-1, 1]) translate([0.311, s * 0.0420, 0]) cube([0.016, 0.040, 0.010], center = true);
            quad4() for (t = [0.33, 0.67]) yzx(0.306, 0.010) polygon([ep(t - 0.035, -0.0015), ep(t + 0.035, -0.0015), ep(t + 0.035, 0.0055), ep(t - 0.035, 0.0055)]);
            // grip core, guard ferrule, pommel cap
            a_xo(0.040, 0.302, 0.0116, 0.0120, 0.002);
            a_xo(0.293, 0.303, 0.0180, 0.0196, 0.002);
            a_xo(0.014, 0.050, 0.0205, 0.0220, 0.004, 6);
        }
        P("trim") {
            for (s = [-1, 1]) translate([0.311, s * 0.0710, 0]) cube([0.022, 0.010, 0.014], center = true);
            a_xo(0.046, 0.054, 0.0240, 0.0240, 0.002, 6);
            a_xo(0.2885, 0.2935, 0.0200, 0.0200, 0.0015);
        }
        P("bodyGlow_2") {
            translate([0.350, 0, 0]) cube([0.050, 0.040, 0.0196], center = true);
            a_xo(0.052, 0.292, 0.0156, 0.0156, 0.001);
        }
        P("body") {
            for (x0 = SEG) difference() {
                a_xo(x0, x0 + 0.0335, 0.0182, 0.0192, 0.003);
                for (sz = [-1, 1]) translate([x0 + 0.0168, 0, sz * 0.0180]) cube([0.019, 0.0042, 0.0120], center = true);
            }
            quad4() yzx(0.299, 0.024) polygon([ep(0.18, 0.0040), ep(0.82, 0.0040), ep(0.78, 0.0110), ep(0.22, 0.0110)]);
        }
        P("bodyCore") hull() { xr(-0.004, 0.0020, 6); xr(0.008, 0.0160, 6); xr(0.020, 0.0160, 6); }
    }
}

// ---------------------------------------------------------------------------------------------
// v2 Fangback Saber (1.06 m, round 26 pass 2): curved blade in the hero colour that widens to a 60 mm belly with a clipped
// point, a bright 7.5 mm steel cutting edge, five big forward-hooked saw teeth on the back (20 .. 38 mm, each a hooked fang:
// our own rhythm, never swept flame barbs), one long glowing fuller channel (through the blade, glowing bar inside), a heavy
// dark hexagon guard with body-colour face plates, trim chevrons and thick quillons raking back toward the grip, a grip
// wrapped over a body-colour core, a big hex-nut pommel with a trim ring and a glowing gem.
// ---------------------------------------------------------------------------------------------
module fangback_saber() {
    L = 1.06; XB = 0.300; BL = L - XB;
    function yc(u) = 0.060 * u * u - 0.055 * u;
    function bw(u) = 0.040 + 0.020 * sstep(u / 0.72);
    function yb0(u) = yc(u) + 0.42 * bw(u);
    function ye0(u) = yc(u) - 0.58 * bw(u);
    PT = -0.004;
    function yb(u) = u < 0.80 ? yb0(u) : lerp(yb0(0.80), PT, (u - 0.80) / 0.20);
    function ye(u) = u < 0.86 ? ye0(u) : lerp(ye0(u), PT - 0.0005, pow((u - 0.86) / 0.14, 1.6));
    function ks(u) = 1 - 0.75 * cl01((u - 0.86) / 0.14);
    function tb(u) = 0.0095 * (1 - 0.3 * u) * ks(u);
    function tbk(u) = lerp(tb(u) * 0.72, 0.0012, cl01((u - 0.80) / 0.10));
    SF = 0.36; GW = 0.0075; TE = 0.0008;
    US = stations(44, 1.3);
    UE = US[len(US) - 3];
    function bx(u) = XB + BL * u;
    F0 = 0.05; F1 = 0.74;
    function ft(u) = (u - F0) / (F1 - F0);
    function fhw(u) = 0.0004 + 0.0041 * min(1, 7 * ft(u), 5 * (1 - ft(u)));
    function fy(u) = yb0(u) - 0.40 * bw(u);
    FUS = [for (i = [0 : 26]) lerp(F0, F1, i / 26)];
    HT = [0.020, 0.026, 0.031, 0.035, 0.038];
    module pt(u, y, hz) translate([bx(u), y, -hz]) cube([0.0006, 0.0006, 2 * hz]);

    translate([-L / 2, 0, 0.026]) {
        P("body") {
            difference() {
                loft([for (u = US) xring(bx(u), sback(yb(u), ye(u), tbk(u), tb(u), tb(u), TE, SF, u <= UE ? GW : 0))]);
                loft([for (u = FUS) xring(bx(u), rect(fy(u), fhw(u), 0.014))]);
            }
            // five hooked fangs on the back, growing toward the point; each leans forward past its base
            for (k = [0 : 4]) let(ua = 0.12 + k * 0.118, ub = ua + 0.100, um = ub - 0.004, up = ub + 0.024, h = HT[k], t0 = tbk(ua) / 2) {
                hull() {
                    translate([bx(ua), yb(ua) - 0.003, -t0]) cube([0.0006, 0.003, 2 * t0]);
                    translate([bx(ub), yb(ub) - 0.003, -t0]) cube([0.0006, 0.003, 2 * t0]);
                    pt(um, yb(um) + h * 0.58, 0.0016);
                }
                hull() {
                    translate([bx(ub - 0.040), yb(ub - 0.040) - 0.003, -t0 * 0.8]) cube([0.0006, 0.003, 1.6 * t0]);
                    translate([bx(ub), yb(ub) - 0.003, -t0]) cube([0.0006, 0.003, 2 * t0]);
                    pt(um, yb(um) + h * 0.58, 0.0016);
                    pt(up, yb(up) + h, 0.0005);
                }
            }
            // grip core shows between the wraps
            a_xo(0.054, 0.246, 0.0132, 0.0138, 0.002);
            // guard face plates
            for (sz = [-1, 1]) translate([0, 0, sz * 0.0205]) linear_extrude(0.003, center = true)
                polygon([[0.254, 0.0], [0.264, 0.022], [0.290, 0.022], [0.300, 0.0], [0.290, -0.022], [0.264, -0.022]]);
        }
        P("steel") loft([for (u = US) if (u <= UE) xring(bx(u), sedge(yb(u), ye(u), tb(u), TE, SF, GW))]);
        P("bodyGlow") {
            loft([for (u = FUS) xring(bx(u), rect(fy(u), fhw(u) - 0.0005, 0.0026))]);
            hull() { xr(0.002, 0.0150, 6); xr(-0.007, 0.0060, 6); }
        }
        P("suitDark") {
            hull() { xr(0.000, 0.0190, 6); xr(0.009, 0.0260, 6); xr(0.036, 0.0260, 6); xr(0.046, 0.0200, 6); }
            a_plate([[0.244, 0.0], [0.256, 0.031], [0.296, 0.031], [0.308, 0.0], [0.296, -0.031], [0.256, -0.031]], 0.040, 0.004);
            for (s = [-1, 1]) hull() {
                translate([0.256, s > 0 ? 0.022 : -0.028, -0.016]) cube([0.040, 0.006, 0.032]);
                translate([0.226, s > 0 ? 0.074 : -0.080, -0.004]) cube([0.006, 0.006, 0.008]);
            }
        }
        P("trim") {
            a_xo(0.040, 0.054, 0.0200, 0.0200, 0.002, 6);
            a_xo(0.246, 0.256, 0.0175, 0.0180, 0.002);
            for (sz = [-1, 1], sy = [-1, 1]) translate([0, 0, sz * 0.0230]) linear_extrude(0.003, center = true)
                polygon([[0.262, sy * 0.0160], [0.2715, sy * 0.0160], [0.2915, sy * 0.0012], [0.282, sy * 0.0012]]);
        }
        P("leather") wraps(0.062, 0.238, 0.0156, 0.0150, 20, alt = true);
    }
}

// ---------------------------------------------------------------------------------------------
// v6 Faultline Greatsword (1.22 m, round 26 pass 2): the heavy one. A 112 mm blade of four chunky stone chevron blocks
// plus a tip, each split down the middle ("stoneMoss_1..10", darker teal-grey stone so the glow wins; FloatingChunks lets
// them breathe), with 8 mm gaps between blocks and down the centre. Under them a full-width glowing core plate and a
// raised centre rail (bodyGlow), so every gap glows; steel hinge pins with bolt caps sit on the rail at every seam
// ("steel_2"). Two facets per edge, chipped corners, each half a little thicker or thinner. Big body-colour cross-guard
// housing with a trim hexagon ring round the glowing core (bodyCore), chevron arms with trim end caps, twin steel pistons
// per side, a body-colour grip core under leather ribs, steel pommel block with a glowing hex crystal (bodyGlow_2) in a
// trim bezel and four bolt heads.
// ---------------------------------------------------------------------------------------------
module faultline_greatsword() {
    L = 1.22; XB = 0.392;
    function w(x) = 0.056 - 0.006 * (x - XB) / 0.73;
    GC = 0.004; C = 0.026; TE = 0.004; TM = 0.026; B = 0.020; S = 0.003;
    function bev(x, b) = C * b / (w(x) - GC);
    module half(full, mid, inner, dt) hull() {
        linear_extrude(TE, center = true) polygon(full);
        linear_extrude((TM + dt) * 0.74, center = true) polygon(mid);
        linear_extrude(TM + dt, center = true) polygon(inner);
    }
    function lay(xa, xb, b, s) = [[xa + bev(xa, b) + s, w(xa) - b], [xa + C + s, GC], [xb + C - s, GC], [xb + bev(xb, b) - s, w(xb) - b]];
    module block(xa, xb, dt) half([[xa, w(xa)], [xa + C, GC], [xb + C, GC], [xb, w(xb)]], lay(xa, xb, B * 0.45, S * 0.4), lay(xa, xb, B, S), dt);
    XT = 0.996; XS = 1.125;
    module tip(dt) half([[XT, w(XT)], [XT + C, GC], [L, 0.0003], [XS, w(XS)]],
                        [[XT + bev(XT, B * 0.45) + S * 0.4, w(XT) - B * 0.45], [XT + C + S * 0.4, GC], [L - 0.026, 0.0010], [XS - 0.006, w(XS) - B * 0.45]],
                        [[XT + bev(XT, B) + S, w(XT) - B], [XT + C + S, GC], [L - 0.055, 0.0015], [XS - 0.014, w(XS) - B]], dt);
    DT = [0.0010, -0.0008, 0.0, 0.0012, -0.0010, 0.0006, 0.0008, -0.0012, 0.0, 0.0004];
    BX = [for (k = [0 : 3]) XB + 0.004 + k * 0.150];
    BLN = 0.142;
    // chips knocked off the outer top corners (alternating front / back corner, both faces)
    module chips(xa, xb, k, dt) for (sz = [-1, 1]) let(front = k % 2 == 0, x = front ? xb + 0.002 : xa + 0.010, y = w(front ? xb : xa) - 0.004)
        translate([x, y, sz * ((TM + dt) / 2 + 0.003)]) rotate([sz * 28, front ? -22 : 22, front ? 38 : -38]) cube([0.020, 0.016, 0.012], center = true);
    // seam centres on the axis (where the chevron gaps meet the centre gap)
    SEAM = [for (k = [0 : 3]) BX[k] + BLN + C + 0.004];
    function corew(x) = min(w(x) - 0.010, max(0.002, (L - 0.020 - x) * 0.36));

    translate([-L / 2, 0, 0.030]) {
        for (k = [0 : 4], s = [0, 1]) P(str("stoneMoss_", 2 * k + s + 1)) mirror([0, s, 0])
            difference() {
                if (k < 4) block(BX[k], BX[k] + BLN, DT[2 * k + s]); else tip(DT[2 * k + s]);
                if (k < 4) chips(BX[k], BX[k] + BLN, k + s, DT[2 * k + s]);
            }
        P("bodyGlow") {
            loft([for (i = [0 : 16]) let(x = lerp(0.384, 1.180, i / 16)) xring(x, rect(0, corew(x), 0.0055))]);
            loft([for (i = [0 : 12]) let(t = i / 12, x = lerp(0.384, 1.150, t)) xring(x, rect(0, lerp(0.0070, 0.0030, t), lerp(0.0098, 0.0060, t)))]);
        }
        P("steel_2") for (x = SEAM) translate([x, 0, 0]) {
            rotate(30) cylinder(r = 0.0068, h = 0.0262, center = true, $fn = 6);
            for (sz = [-1, 1]) translate([0, 0, sz * 0.0150]) rotate(30) cylinder(r1 = sz > 0 ? 0.0060 : 0.0045, r2 = sz > 0 ? 0.0045 : 0.0060, h = 0.0040, center = true, $fn = 6);
        }
        P("body") {
            difference() {
                a_plate([[0.290, 0.030], [0.304, 0.044], [0.378, 0.044], [0.392, 0.030], [0.392, -0.030], [0.378, -0.044], [0.304, -0.044], [0.290, -0.030]], 0.052, 0.005);
                translate([0.341, 0, 0]) rotate(30) cylinder(r = 0.0160, h = 0.1, center = true, $fn = 6);
            }
            for (s = [0, 1]) mirror([0, s, 0]) a_plate([[0.306, 0.040], [0.348, 0.040], [0.348, 0.070], [0.327, 0.082], [0.306, 0.070]], 0.032, 0.0035);
            a_xo(0.090, 0.286, 0.0142, 0.0148, 0.002);
        }
        P("trim") {
            for (sz = [-1, 1]) translate([0.341, 0, sz * 0.0270]) difference() { rotate(30) cylinder(r = 0.0240, h = 0.003, center = true, $fn = 6); rotate(30) cylinder(r = 0.0175, h = 0.01, center = true, $fn = 6); }
            for (s = [-1, 1]) translate([0.327, s * 0.0800, 0]) cube([0.024, 0.008, 0.020], center = true);
            translate([0.032, 0, 0]) difference() { rotate(30) cylinder(r = 0.0215, h = 0.0500, center = true, $fn = 6); rotate(30) cylinder(r = 0.0158, h = 0.1, center = true, $fn = 6); }
            a_xo(0.078, 0.090, 0.0174, 0.0180, 0.002);
            a_xo(0.286, 0.296, 0.0182, 0.0188, 0.002);
        }
        P("bodyCore") translate([0.341, 0, 0]) hull() for (z = [-1, 1]) {
            translate([0, 0, z * 0.0220]) rotate(30) cylinder(r = 0.0138, h = 0.0002, center = true, $fn = 6);
            translate([0, 0, z * 0.0300]) rotate(30) cylinder(r = 0.0040, h = 0.0002, center = true, $fn = 6);
        }
        P("steel") {
            difference() {
                a_plate([[0.000, 0.016], [0.015, 0.034], [0.050, 0.034], [0.066, 0.018], [0.066, -0.018], [0.050, -0.034], [0.015, -0.034], [0.000, -0.016]], 0.044, 0.004);
                translate([0.032, 0, 0]) rotate(30) cylinder(r = 0.0180, h = 0.1, center = true, $fn = 6);
            }
            for (x = [0.010, 0.054], y = [-0.024, 0.024]) translate([x, y, 0]) rotate(30) cylinder(r = 0.0036, h = 0.0515, center = true, $fn = 6);
            a_xo(0.062, 0.080, 0.0165, 0.0180, 0.002);
            // twin pistons per side from the guard arms to the first block's edge: barrels, rods, pivot eyes
            for (s = [0, 1]) mirror([0, s, 0]) {
                pa = [0.340, 0.066]; pb = [0.470, 0.0625]; d = pb - pa; ang = atan2(d[1], d[0]); ln = norm(d);
                for (z = [-0.0072, 0.0072]) translate([pa[0], pa[1], z]) rotate(ang) {
                    rotate([0, 90, 0]) rotate(22.5) cylinder(r = 0.0056, h = ln * 0.56, $fn = 8);
                    rotate([0, 90, 0]) rotate(22.5) cylinder(r = 0.0032, h = ln, $fn = 8);
                }
                translate([pb[0], pb[1], 0]) cylinder(r = 0.0060, h = 0.0260, center = true, $fn = 10);
            }
        }
        P("bodyGlow_2") translate([0.032, 0, 0]) hull() for (z = [-1, 1]) {
            translate([0, 0, z * 0.0200]) rotate(30) cylinder(r = 0.0150, h = 0.0002, center = true, $fn = 6);
            translate([0, 0, z * 0.0285]) rotate(30) cylinder(r = 0.0050, h = 0.0002, center = true, $fn = 6);
        }
        P("leather") wraps(0.100, 0.278, 0.0168, 0.0205, 24);
    }
}

// ---------------------------------------------------------------------------------------------
// Round 27: the polearm family is two mesh sets (owner decides, BlockoutBuilder.Catalog "altFamily"):
//   spears (this file as family "polearm"): v6 Hex Halberd, v1 Leaf-Blade Spear, v2 Crescent Glaive, v0 Wavebreak Trident,
//   v7 Flame-Tip Spear; swords (family "blade" = blade.scad, which sets SWORD_SET and includes this file): v6 Faultline
//   Greatsword, v1 Vanguard Broadsword, v0 Circuit Katana, v2 Fangback Saber, v7 Magma Cleaver.
// ---------------------------------------------------------------------------------------------

// Shared spear body: butt spike (steel_2), body-colour octagonal shaft, metal ferrules + socket + langets (`metal`, never the
// head's part), wrapped grip gx0..gx1. sx = socket start; the head starts at sx + 0.104.
module spear_base(sx, metal, gx0, gx1) {
    P("steel_2") butt_spike();
    P("body") a_xo(0.080, sx + 0.050, SR, SR, 0.0015);
    P(metal) {
        a_xo(0.084, 0.097, 0.0166, 0.0166, 0.002);
        a_xo(gx0 - 0.022, gx0 - 0.009, 0.0174, 0.0174, 0.002);
        a_xo(gx1 + 0.009, gx1 + 0.022, 0.0174, 0.0174, 0.002);
        a_xo(sx - 0.018, sx - 0.004, 0.0170, 0.0170, 0.002);
        a_xo(sx, sx + 0.082, 0.0160, 0.0186, 0.002);
        a_xo(sx + 0.078, sx + 0.104, 0.0196, 0.0112, 0.002);
        langets(sx - 0.075, sx + 0.002, 0.0125);
    }
    P("leather") wraps(gx0, gx1, 0.0160, 0.0165, 18);
}
function bz2(a, b, c, t) = (1 - t) * (1 - t) * a + 2 * (1 - t) * t * b + t * t * c;
function bz2d(a, b, c, t) = 2 * (1 - t) * (b - a) + 2 * t * (c - b);
// bevelled convex plate: full outline at the thin edge thickness te, inset outline at the full thickness tm
module bplate(pts, te, tm, ins) hull() {
    linear_extrude(te, center = true) polygon(pts);
    linear_extrude(tm, center = true) offset(delta = -ins) polygon(pts);
}

// v0 Wavebreak Trident (1.50 m): three ground tines on a curved crossbar, the middle one with a leaf point, the side ones
// with back-raking barbs, a glowing hex gem in the fork (bodyGlow); trim fittings.
module wavebreak_trident() {
    L = 1.50; SX = 1.064; H0 = SX + 0.104;
    function cw(x) = x < 1.395 ? 0.0072 : x < 1.425 ? lerp(0.0072, 0.0165, sin(90 * (x - 1.395) / 0.030)) : max(0.0004, 0.0165 * pow((L - x) / (L - 1.425), 1.2));
    function ct(x) = x < 1.395 ? 0.0105 : lerp(0.0105, 0.0015, (x - 1.395) / (L - 1.395));
    CX = [for (i = [0 : 26]) lerp(H0 - 0.004, L, 1 - pow(1 - i / 26, 1.3))];
    module side() {
        // crossbar arm: from the socket out and forward to the side tine's root
        A = [H0 - 0.006, 0.0]; B = [H0 + 0.020, 0.052]; C = [H0 + 0.070, 0.060];
        loft([for (i = [0 : 10]) let(t = i / 10) dring(bz2(A, B, C, t), bz2d(A, B, C, t), sdia(0, lerp(0.0090, 0.0068, t), 0.0130, 0.0060, 0.003))]);
        // side tine: forward with a slight inward bow, needle tip
        A2 = [H0 + 0.062, 0.060]; B2 = [H0 + 0.170, 0.066]; C2 = [H0 + 0.276, 0.050];
        loft([for (i = [0 : 14]) let(t = i / 14) dring(bz2(A2, B2, C2, t), bz2d(A2, B2, C2, t),
              sdia(0, 0.0004 + 0.0064 * pow(1 - t, 0.7), 0.0012 + 0.0088 * pow(1 - t, 0.8), 0.0008, 0.0012))]);
        // barb on the outside, raking back
        hull() {
            translate([H0 + 0.200, 0.062, -0.0035]) cube([0.026, 0.003, 0.007]);
            translate([H0 + 0.192, 0.076, -0.0005]) cube([0.002, 0.001, 0.001]);
        }
    }
    translate([-L / 2, 0, 0.0182]) {
        spear_base(SX, "trim", 0.470, 0.780);
        P("steel") {
            loft([for (x = CX) xring(x, sdia(0, cw(x), ct(x), 0.0008, 0.0022))]);
            side(); mirror([0, 1, 0]) side();
            // gem bezel in the fork
            translate([H0 + 0.032, 0, 0]) difference() { rotate(30) cylinder(r = 0.0165, h = 0.0150, center = true, $fn = 6); rotate(30) cylinder(r = 0.0120, h = 0.1, center = true, $fn = 6); }
        }
        P("bodyGlow") translate([H0 + 0.032, 0, 0]) hull() for (z = [-1, 1]) {
            translate([0, 0, z * 0.0060]) rotate(30) cylinder(r = 0.0112, h = 0.0002, center = true, $fn = 6);
            translate([0, 0, z * 0.0105]) rotate(30) cylinder(r = 0.0040, h = 0.0002, center = true, $fn = 6);
        }
    }
}

// v2 Crescent Glaive (1.55 m): a long curved single-edged blade in the hero colour ("body_2", its own hull) with a bright
// steel edge, a forward hook on the back, a glowing channel; gold fittings.
module crescent_glaive() {
    L = 1.55; SX = 1.096; XB = SX + 0.100; BL = L - XB;
    function yc(u) = 0.040 * u * u - 0.012 * u;
    function bw(u) = u < 0.15 ? lerp(0.030, 0.052, sstep(u / 0.15)) : lerp(0.052, 0.046, (u - 0.15) / 0.85);
    PT = 0.010;
    function yb0(u) = yc(u) + 0.40 * bw(u);
    function ye0(u) = yc(u) - 0.60 * bw(u);
    function yb(u) = u < 0.70 ? yb0(u) : lerp(yb0(0.70), PT, pow((u - 0.70) / 0.30, 1.15));
    function ye(u) = u < 0.80 ? ye0(u) : lerp(ye0(u), PT - 0.0005, pow((u - 0.80) / 0.20, 1.5));
    function tb(u) = 0.0105 * (1 - 0.45 * u) * (1 - 0.75 * cl01((u - 0.82) / 0.18));
    SF = 0.40; GW = 0.0060; TE = 0.0008;
    US = stations(32, 1.3);
    UE = US[len(US) - 3];
    function bx(u) = XB + BL * u;
    F0 = 0.12; F1 = 0.62;
    function ft(u) = (u - F0) / (F1 - F0);
    function fhw(u) = 0.0004 + 0.0030 * min(1, 6 * ft(u), 5 * (1 - ft(u)));
    function fy(u) = yb0(u) - 0.34 * bw(u);
    FUS = [for (i = [0 : 20]) lerp(F0, F1, i / 20)];
    translate([-L / 2, 0, 0.0182]) {
        spear_base(SX, "gold", 0.450, 0.760);
        P("body_2") {
            difference() {
                loft([for (u = US) xring(bx(u), sback(yb(u), ye(u), tb(u) * 0.7, tb(u), tb(u), TE, SF, u <= UE ? GW : 0))]);
                loft([for (u = FUS) xring(bx(u), rect(fy(u), fhw(u), 0.014))]);
            }
            // forward hook on the back
            hull() {
                translate([bx(0.06), yb(0.06) - 0.004, -tb(0.06) * 0.35]) cube([0.040, 0.004, tb(0.06) * 0.7]);
                translate([bx(0.26), yb(0.26) + 0.030, -0.0006]) cube([0.0008, 0.0008, 0.0012]);
            }
        }
        P("steel") loft([for (u = US) if (u <= UE) xring(bx(u), sedge(yb(u), ye(u), tb(u), TE, SF, GW))]);
        P("bodyGlow") loft([for (u = FUS) xring(bx(u), rect(fy(u), fhw(u) - 0.0005, max(0.0010, tb(u) / 2 - 0.0014)))]);
    }
}

// v6 Hex Halberd (1.65 m): a lance spike, a crescent axe with a ground convex edge on -Y (body-colour panel, glowing hex
// window) and a forward hook on +Y; gold fittings.
module hex_halberd() {
    L = 1.65; SX = 1.170; H0 = SX + 0.104;
    function sw(x) = x < H0 + 0.05 ? lerp(0.0110, 0.0150, (x - H0) / 0.05) : x < 1.46 ? 0.0150 : max(0.0004, 0.0150 * pow((L - x) / (L - 1.46), 1.1));
    function st(x) = lerp(0.0130, 0.0016, cl01((x - H0) / (L - H0)));
    SXS = [for (i = [0 : 24]) lerp(H0 - 0.004, L, 1 - pow(1 - i / 24, 1.3))];
    AXE = [[1.300, 0.002], [1.268, -0.094], [1.300, -0.101], [1.340, -0.106], [1.375, -0.107], [1.410, -0.106], [1.450, -0.101], [1.484, -0.094], [1.452, 0.002]];
    HOOK = [[1.316, 0.002], [1.396, 0.002], [1.420, 0.054], [1.404, 0.052]];
    translate([-L / 2, 0, 0.0182]) {
        spear_base(SX, "gold", 0.520, 0.840);
        P("steel") difference() {
            union() {
                loft([for (x = SXS) xring(x, sdia(0, sw(x), st(x), 0.0010, 0.0020))]);
                bplate(AXE, 0.0012, 0.0100, 0.016);
                bplate(HOOK, 0.0012, 0.0090, 0.006);
            }
            translate([1.376, -0.050, 0]) rotate(30) cylinder(r = 0.0140, h = 0.1, center = true, $fn = 6);
        }
        P("body_2") difference() {
            for (sz = [-1, 1]) translate([0, 0, sz * 0.0052]) linear_extrude(0.0024, center = true)
                polygon([[1.318, -0.020], [1.300, -0.074], [1.340, -0.084], [1.375, -0.086], [1.410, -0.084], [1.450, -0.074], [1.432, -0.020]]);
            translate([1.376, -0.050, 0]) rotate(30) cylinder(r = 0.0175, h = 0.1, center = true, $fn = 6);
        }
        P("bodyGlow") translate([1.376, -0.050, 0]) rotate(30) cylinder(r = 0.0128, h = 0.0060, center = true, $fn = 6);
    }
}

// ---------------------------------------------------------------------------------------------
// Sword v1 Vanguard Broadsword (1.16 m): straight double-edged steel blade with a long glowing fuller (through-channel,
// chevron ends), body-colour hex ricasso plates, a body-colour guard block with crescent wings sweeping toward the blade
// and a trim chevron badge, wrapped grip, a dark hex pommel ring round a glowing crystal (bodyCore).
// ---------------------------------------------------------------------------------------------
module vanguard_broadsword() {
    L = 1.16; XB = 0.336; BL = L - XB;
    function w(u) = u < 0.80 ? lerp(0.0290, 0.0245, u / 0.80) : max(0.0004, 0.0245 * (1 - (u - 0.80) / 0.20));
    function tc(u) = 0.0112 * (1 - 0.45 * u);
    US = concat([for (i = [0 : 16]) 0.80 * i / 16], [for (i = [1 : 10]) 0.80 + 0.20 * (1 - pow(1 - i / 10, 1.2))]);
    F0 = 0.02; F1 = 0.74;
    function ft(u) = (u - F0) / (F1 - F0);
    function fhw(u) = 0.0004 + 0.0034 * min(1, 8 * ft(u), 8 * (1 - ft(u)));
    FUS = [for (i = [0 : 24]) lerp(F0, F1, i / 24)];
    function bx(u) = XB + BL * u;
    module wing() {
        A = [0.316, 0.018]; B = [0.322, 0.066]; C = [0.392, 0.078];
        loft([for (i = [0 : 12]) let(t = i / 12) dring(bz2(A, B, C, t), bz2d(A, B, C, t),
              sdia(0, 0.0006 + 0.0140 * pow(1 - t, 0.7), 0.0030 + 0.0150 * (1 - t), 0.0016, 0.004))]);
    }
    RIC = [[0.338, -0.0235], [0.392, -0.0235], [0.420, 0.0], [0.392, 0.0235], [0.338, 0.0235]];
    translate([-L / 2, 0, 0.0175]) {
        P("steel") difference() {
            loft([for (u = US) xring(bx(u), sdia(0, w(u), tc(u), 0.0009, 0.0045))]);
            loft([for (u = FUS) xring(bx(u), rect(0, fhw(u), 0.014))]);
        }
        P("bodyGlow") loft([for (u = FUS) xring(bx(u), rect(0, fhw(u) - 0.0005, max(0.0010, tc(u) / 2 - 0.0013)))]);
        P("body") {
            a_plate([[0.300, 0.0], [0.308, 0.022], [0.338, 0.022], [0.346, 0.0], [0.338, -0.022], [0.308, -0.022]], 0.030, 0.003);
            wing(); mirror([0, 1, 0]) wing();
            for (sz = [-1, 1]) translate([0, 0, sz * 0.00425]) linear_extrude(0.0065, center = true) polygon(RIC);
        }
        P("trim") {
            for (sz = [-1, 1], sy = [-1, 1]) translate([0, 0, sz * 0.0160]) linear_extrude(0.003, center = true)
                polygon([[0.310, sy * 0.0150], [0.3185, sy * 0.0150], [0.3365, sy * 0.0012], [0.328, sy * 0.0012]]);
            a_xo(0.049, 0.066, 0.0178, 0.0180, 0.002);
            a_xo(0.288, 0.300, 0.0170, 0.0178, 0.002);
        }
        P("suitDark") {
            a_xo(0.060, 0.296, 0.0128, 0.0134, 0.002);
            translate([0.028, 0, 0]) difference() { rotate(30) cylinder(r = 0.0260, h = 0.0260, center = true, $fn = 6); rotate(30) cylinder(r = 0.0160, h = 0.1, center = true, $fn = 6); }
            a_xo(0.046, 0.0545, 0.0150, 0.0160, 0.002);
        }
        P("leather") wraps(0.072, 0.282, 0.0154, 0.0150, 22, alt = true);
        P("bodyCore") translate([0.028, 0, 0]) hull() for (z = [-1, 1]) {
            translate([0, 0, z * 0.0110]) rotate(30) cylinder(r = 0.0148, h = 0.0002, center = true, $fn = 6);
            translate([0, 0, z * 0.0175]) rotate(30) cylinder(r = 0.0050, h = 0.0002, center = true, $fn = 6);
        }
    }
}

// ---------------------------------------------------------------------------------------------
// Sword v7 Magma Cleaver (0.98 m): a wide cleaver whose blade is a field of dark obsidian shards (suitDark) over a glowing
// core plate (bodyGlow), so every crack between the shards glows; a steel ground edge and a steel spine that runs down the
// chisel tip to the point; a splayed body-colour shard guard on a dark hub; wrapped grip with trim bands; a rough glowing
// ember gem (bodyCore) for a pommel. Archetype only (lava-shard cleaver), our own shard layout.
// ---------------------------------------------------------------------------------------------
module magma_cleaver() {
    L = 0.98; XB = 0.360;
    SH = [
        [[0.010, -0.044], [0.118, -0.044], [0.094, 0.004], [0.010, 0.010]],
        [[0.010, 0.016], [0.090, 0.010], [0.128, 0.041], [0.010, 0.041]],
        [[0.126, -0.044], [0.248, -0.044], [0.214, -0.008], [0.101, 0.002]],
        [[0.099, 0.009], [0.210, -0.001], [0.260, 0.041], [0.136, 0.041]],
        [[0.256, -0.044], [0.378, -0.044], [0.349, 0.012], [0.221, -0.003]],
        [[0.218, 0.004], [0.345, 0.019], [0.390, 0.041], [0.268, 0.041]],
        [[0.386, -0.044], [0.512, -0.044], [0.466, 0.008], [0.356, 0.013]],
        [[0.353, 0.021], [0.464, 0.016], [0.494, 0.041], [0.398, 0.041]],
        [[0.520, -0.044], [0.586, -0.044], [0.511, 0.028], [0.474, 0.014]]];
    translate([-L / 2, 0, 0.022]) {
        P("suitDark") {
            translate([XB, 0, 0]) for (s = SH) bplate(s, 0.0090, 0.0150, 0.0045);
            // guard hub, grip core
            hull() { translate([0.332, 0, 0]) cube([0.040, 0.044, 0.024], center = true); translate([0.332, 0, 0]) cube([0.034, 0.036, 0.032], center = true); }
            a_xo(0.050, 0.314, 0.0128, 0.0134, 0.002);
        }
        P("bodyGlow") translate([XB, 0, 0]) linear_extrude(0.0080, center = true)
            polygon([[0.004, -0.046], [0.590, -0.046], [0.498, 0.043], [0.004, 0.043]]);
        P("steel") translate([XB, 0, 0]) {
            hull() {
                translate([0, -0.0480, -0.0050]) cube([0.584, 0.0020, 0.0100]);
                translate([0, -0.0560, -0.0005]) cube([0.620, 0.0010, 0.0010]);
            }
            hull() { translate([-0.004, 0.0430, -0.0060]) cube([0.506, 0.0060, 0.0120]); }
            hull() {
                translate([0.496, 0.0430, -0.0060]) cube([0.006, 0.0060, 0.0120]);
                translate([0.616, -0.0560, -0.0005]) cube([0.004, 0.0010, 0.0010]);
            }
        }
        P("body") for (s = [0, 1]) mirror([0, s, 0]) for (q = [[0.341, 0.075], [0.307, 0.068], [0.282, 0.050]]) hull() {
            translate([0.318, 0.012, -0.011]) cube([0.028, 0.010, 0.022]);
            translate([q[0], q[1], -0.0020]) cube([0.003, 0.003, 0.004]);
        }
        P("trim") {
            for (x = [0.060, 0.180, 0.300]) a_xo(x - 0.007, x + 0.007, 0.0176, 0.0176, 0.002);
            a_xo(0.036, 0.050, 0.0185, 0.0170, 0.002);
        }
        P("leather") wraps(0.072, 0.290, 0.0160, 0.0160, 20, alt = true);
        P("bodyCore") translate([0.020, 0, 0]) hull() for (p = [[-0.020, 0.004, 0.002], [-0.006, 0.018, 0.008], [0.010, 0.016, -0.012], [0.016, -0.006, 0.014],
                                                              [-0.004, -0.019, -0.006], [0.012, -0.012, -0.015], [-0.014, -0.010, 0.013], [0.004, 0.006, 0.020],
                                                              [-0.010, 0.010, -0.018], [0.018, 0.008, 0.004]])
            translate(p) cube(0.002, center = true);
    }
}

SWORDS = !is_undef(SWORD_SET) && SWORD_SET;
if (!SWORDS) {
    if (v == 6) hex_halberd();
    if (v == 1) leaf_spear();
    if (v == 2) crescent_glaive();
    if (v == 0) wavebreak_trident();
    if (v == 7) flame_spear();
}
if (SWORDS) {
    if (v == 6) faultline_greatsword();
    if (v == 1) vanguard_broadsword();
    if (v == 0) circuit_katana();
    if (v == 2) fangback_saber();
    if (v == 7) magma_cleaver();
}
