// Family: throwing_blade — original throwing blades / discs (hero gear), lying flat.
// Own shapes: falcon wing, leaf, bolt, crescent, gear disc, three-arm swirl, wavy ring, boomerang. No bat shape.
// Units: meters. Z up, front = -Y, origin = bottom-center. All edges blunt (toy-like).
// Parts: body (owner hero color raised center plate), edge metal, hub accent (metal / glow).
include <../../lib/rounded.scad>
part = "all";
v = 0;

// [shape, edge part, hub part, hub [x, y], hub radius, finger hole, center offset [x, y]]
V = [
    [0, "steel", "gold",       [-0.06, 0],     0.026, 1, [-0.037, 0.0]],   // 0 Şahin Kanadı Bıçağı
    [1, "steel", "gold",       [-0.09, 0],     0.02,  1, [0.005, 0]],      // 1 Yaprak Fırlatma Bıçağı
    [2, "gold",  "glowYellow", [0, 0],         0.018, 0, [0, 0]],          // 2 Şimşek Fırlatma Bıçağı
    [3, "steel", "trim",       [-0.06, 0],     0.02,  0, [0.012, 0]],      // 3 Hilal Fırlatma Bıçağı
    [4, "steel", "gold",       [0, 0],         0.03,  1, [0, 0]],          // 4 Dişli Fırlatma Diski
    [5, "steel", "glowCyan",   [0, 0],         0.026, 0, [0, 0]],          // 5 Girdap Fırlatma Bıçağı
    [6, "gold",  "trim",       [0, 0],         0.0,   0, [0, 0]],          // 6 Dalgalı Halka Bıçak
    [7, "steel", "gold",       [0, 0.02],      0.022, 0, [0, 0.02]],       // 7 Bumerang Bıçak
];
p = V[v];
SH = p[0]; EP = p[1]; HP = p[2]; HC = p[3]; HR = p[4]; HOLE = p[5]; OFF = p[6];

module blunt(a = 0.003) offset(r = a) offset(delta = -a) children();
module shape2d() blunt() {
    if (SH == 0) {   // swept falcon wing with feather notches
        polygon([[-0.07, 0.02], [0.0, 0.045], [0.08, 0.05], [0.15, 0.036], [0.175, 0.018], [0.14, 0.004],
                 [0.118, -0.002], [0.122, -0.022], [0.092, -0.016], [0.09, -0.042], [0.062, -0.028],
                 [0.05, -0.054], [0.022, -0.034], [-0.008, -0.048], [-0.03, -0.026], [-0.07, -0.022]]);
        translate([-0.06, 0]) circle(r = 0.036, $fn = 20);
    }
    if (SH == 1) {   // leaf with stem ring
        intersection() { translate([0, -0.062]) circle(r = 0.1, $fn = 36); translate([0, 0.062]) circle(r = 0.1, $fn = 36); }
        translate([-0.09, 0]) circle(r = 0.026, $fn = 16);
        translate([-0.09, -0.008]) square([0.04, 0.016]);
    }
    if (SH == 2) rotate(-62) scale(0.105)   // lightning bolt
        polygon([[0.2, 1.0], [-0.5, 0.0], [-0.08, 0.0], [-0.3, -1.0], [0.52, 0.16], [0.1, 0.16], [0.38, 1.0]]);
    if (SH == 3) difference() {   // crescent
        circle(r = 0.095, $fn = 36);
        translate([0.05, 0]) circle(r = 0.078, $fn = 36);
    }
    if (SH == 4) {   // gear disc
        circle(r = 0.075, $fn = 30);
        for (i = [0 : 9]) rotate(i * 36) translate([0.08, 0]) square([0.03, 0.024], center = true);
    }
    if (SH == 5) {   // three-arm swirl
        circle(r = 0.04, $fn = 18);
        for (i = [0 : 2]) rotate(i * 120) difference() {
            translate([0.04, 0]) circle(r = 0.06, $fn = 24);
            translate([0.058, 0.024]) circle(r = 0.056, $fn = 24);
            translate([-0.05, -0.1]) square([0.05, 0.2]);
        }
    }
    if (SH == 6) difference() {   // wavy ring
        polygon([for (i = [0 : 47]) let(a = i * 7.5) (0.105 + 0.01 * cos(a * 8)) * [cos(a), sin(a)]]);
        circle(r = 0.07, $fn = 32);
    }
    if (SH == 7) for (s = [-1, 1]) hull() {   // boomerang
        translate([0, 0.025]) circle(r = 0.03, $fn = 16);
        translate([s * 0.13, -0.04]) circle(r = 0.014, $fn = 10);
    }
}
module holecut() if (HOLE == 1) translate([HC[0], HC[1], -0.01]) cylinder(r = HR * 0.48, h = 0.05, $fn = 14);

// ---------------------------------------------------------------------------------------------
// Hand-shaped demo variants 0, 1, 2, 3, 5: every blade piece is a convex plate bevelled on both
// faces (thin edge, raised centre), a body-coloured panel stands proud of each piece on both faces,
// and a chamfered hub ring (with a finger hole where the old one had it) sits on top and bottom.
// Same footprint, thickness and centre offset as before.
// ---------------------------------------------------------------------------------------------
NEW = v == 0 || v == 1 || v == 2 || v == 3 || v == 5;
ZM = 0.009;                                                    // mid plane
module bev(te = 0.004, tm = 0.010, ins = 0.007) translate([0, 0, ZM]) hull() {
    linear_extrude(te, center = true) children();
    linear_extrude(tm, center = true) offset(delta = -ins) children();
}
module panel(ins = 0.010, t = 0.0128) translate([0, 0, ZM]) linear_extrude(t, center = true) offset(delta = -ins) children();
module hub(c, r, hole, h = 0.018) translate([c[0], c[1], 0]) difference() {
    hull() { cylinder(r = r - 0.003, h = h, $fn = 18); translate([0, 0, 0.003]) cylinder(r = r, h = h - 0.006, $fn = 18); }
    if (hole) { translate([0, 0, -0.01]) cylinder(r = r * 0.48, h = 0.05, $fn = 14);
        for (z = [0, h]) translate([0, 0, z]) cylinder(r1 = r * 0.48 + 0.003 * (z > 0 ? 0 : 1), r2 = r * 0.48 + 0.003 * (z > 0 ? 1 : 0), h = 0.003 * 2, center = true, $fn = 14); }
}
module disc2(c, r, fn = 14) translate(c) circle(r = r, $fn = fn);
// tapered arc piece list: centre c, outer radius ro, angles a0..a1, max width w, n pieces
function arc_pt(c, ro, a, wd, k) = let(r = ro - k * wd) [c[0] + r * cos(a), c[1] + r * sin(a)];
function arc_pieces(c, ro, a0, a1, w, n, wmin = 0.004) = [for (i = [0 : n - 1]) let(u0 = i / n, u1 = (i + 1) / n,
    b0 = a0 + (a1 - a0) * u0, b1 = a0 + (a1 - a0) * u1, w0 = wmin + w * sin(180 * u0), w1 = wmin + w * sin(180 * u1))
    [arc_pt(c, ro, b0, w0, 0), arc_pt(c, ro, b1, w1, 0), arc_pt(c, ro, b1, w1, 1), arc_pt(c, ro, b0, w0, 1)]];

// v1 Leaf Throwing Blade: leaf lens + stem ring, gold midrib and veins
LF_LENS = [for (i = [0 : 16]) let(t = -1 + 2 * i / 16) [0.078 * t, 0.038 * (1 - t * t) * (1 + 0.15 * t)]];
module leaf_lens(s) polygon([for (q = LF_LENS) [q[0], s * q[1]]]);
// v2 Lightning: bolt split into two convex halves
BOLT_A = [[0.2, 1.0], [-0.5, 0.0], [-0.08, 0.0], [0.1, 0.16], [0.38, 1.0]];
BOLT_B = [[-0.08, 0.0], [-0.3, -1.0], [0.52, 0.16], [0.1, 0.16]];
module boltp(q) rotate(-62) scale(0.105) polygon(q);
// v5 Vortex: three spiral arms of three pieces each
function vx_pt(u, k) = let(a = 112 * u, r = 0.034 + 0.058 * u + k * (0.026 * (1 - u) + 0.004) * (k > 0 ? 1 : 0)) [r * cos(a), r * sin(a)];
VX_ARM = [for (i = [0 : 2]) let(u0 = i / 3, u1 = (i + 1) / 3) [vx_pt(u0, 0), vx_pt(u1, 0), vx_pt(u1, 1), vx_pt(u0, 1)]];
// v3 Crescent: tapered moon from 62 to 298 degrees
CR_P = arc_pieces([0, 0], 0.095, 64, 296, 0.040, 8);
function arc_full(c, ro, a0, a1, w, n, wmin = 0.004) = concat(
    [for (i = [0 : n]) let(u = i / n) arc_pt(c, ro, a0 + (a1 - a0) * u, wmin + w * sin(180 * u), 0)],
    [for (i = [n : -1 : 0]) let(u = i / n) arc_pt(c, ro, a0 + (a1 - a0) * u, wmin + w * sin(180 * u), 1)]);
CR_FULL = arc_full([0, 0], 0.095, 64, 296, 0.040, 12);
VX_FULL = concat([for (i = [0 : 6]) vx_pt(i / 6, 0)], [for (i = [6 : -1 : 0]) vx_pt(i / 6, 1)]);
module step_shape() {
    if (v == 3) polygon(CR_FULL);
    if (v == 5) { circle(r = 0.042, $fn = 18); for (k = [0 : 2]) rotate(k * 120) polygon(VX_FULL); }
}
STEP = v == 3 || v == 5;
module stepbev() translate([0, 0, ZM]) {
    linear_extrude(0.005, center = true) step_shape();
    linear_extrude(0.0075, center = true) offset(delta = -0.0025) step_shape();
    linear_extrude(0.010, center = true) offset(delta = -0.005) step_shape();
}
// v0 Hawk Wing: covert wing body + four trailing feathers
HW_FEATH = [[-0.004, -0.006, -0.046, -0.044, 0.021], [0.036, 0.000, -0.004, -0.048, 0.021], [0.078, 0.008, 0.044, -0.040, 0.019], [0.120, 0.014, 0.096, -0.022, 0.015]];

module piece(i) {
    if (v == 1) { if (i == 0) leaf_lens(1); if (i == 1) leaf_lens(-1); if (i == 2) hull() { disc2([-0.09, 0], 0.026, 16); disc2([-0.06, 0], 0.012); } }
    if (v == 2) { if (i == 0) boltp(BOLT_A); if (i == 1) boltp(BOLT_B); }
    if (v == 5) { if (i == 0) circle(r = 0.042, $fn = 18); if (i > 0) rotate(((i - 1) % 3) * 120) polygon(VX_ARM[floor((i - 1) / 3)]); }
    if (v == 3) polygon(CR_P[i]);
    if (v == 0) {
        if (i == 0) hull() { disc2([-0.060, 0], 0.036, 18); disc2([0.010, 0.018], 0.030); disc2([0.090, 0.030], 0.020); disc2([0.170, 0.022], 0.005, 8); disc2([0.120, 0.004], 0.010); disc2([-0.040, -0.020], 0.016); }
        if (i > 0) let(f = HW_FEATH[i - 1]) hull() { disc2([f[0], f[1]], f[4]); disc2([f[2], f[3]], 0.009, 10); }
    }
}
NP = v == 1 ? 3 : v == 2 ? 2 : v == 5 ? 10 : v == 3 ? 8 : 5;
PANEL_INS = v == 2 ? 0.010 : v == 3 ? 0.008 : 0.009;

module blade_new() translate([-OFF[0], -OFF[1], 0]) {
    P(EP) difference() {
        if (STEP) stepbev(); else union() for (i = [0 : NP - 1]) bev(0.004, 0.010, 0.007) piece(i);
        if (HOLE == 1) translate([HC[0], HC[1], -0.01]) cylinder(r = HR * 0.48, h = 0.05, $fn = 14);
    }
    P("body") difference() {
        if (v == 3) panel(0.008) polygon(CR_FULL);
        else if (v == 5) for (k = [0 : 2]) rotate(k * 120) panel(0.0065) polygon(VX_FULL);
        else union() for (i = [0 : NP - 1]) if (!(v == 1 && i == 2)) panel(v == 0 && i > 0 ? 0.006 : PANEL_INS) piece(i);
        if (HR > 0) translate([HC[0], HC[1], -0.01]) cylinder(r = HR + 0.002, h = 0.05, $fn = 16);
    }
    P(HP) {
        if (HR > 0 && HP != "glowYellow" && HP != "glowCyan") hub(HC, HR, HOLE == 1);
        if (v == 1) translate([0, 0, ZM]) linear_extrude(0.0158, center = true) {     // midrib + veins
            translate([-0.070, -0.0028]) square([0.135, 0.0056]);
            for (x = [-0.035, 0.0, 0.035], s = [-1, 1]) translate([x, 0]) rotate(s * 42) translate([0, -0.0024]) square([0.030, 0.0048]);
        }
    }
    if (v == 2 || v == 5) {
        P(EP) translate([HC[0], HC[1], 0]) difference() {
            hull() { cylinder(r = HR + 0.005, h = 0.016, $fn = 18); translate([0, 0, 0.002]) cylinder(r = HR + 0.007, h = 0.012, $fn = 18); }
            translate([0, 0, -0.01]) cylinder(r = HR - 0.002, h = 0.05, $fn = 18); }
        P(HP) translate([HC[0], HC[1], 0.0]) { translate([0, 0, 0.0112]) scale([1, 1, 0.0065 / HR]) sphere(r = HR, $fn = 14);
                                                translate([0, 0, 0.0068]) scale([1, 1, 0.0065 / HR]) sphere(r = HR, $fn = 14); }
    }
}
if (NEW) armory_blade();

if (!NEW) translate([-OFF[0], -OFF[1], 0]) {
    P(EP) difference() { linear_extrude(0.008) shape2d(); holecut(); }
    P("body") difference() { translate([0, 0, 0.002]) linear_extrude(0.012) offset(delta = SH == 4 ? -0.0125 : -0.01) shape2d(); holecut(); }
    if (SH == 6) P(HP) {   // grip bar across the ring with a wrapped center
        translate([0, 0, 0.007]) cube([0.15, 0.026, 0.014], center = true);
        translate([0, 0, 0.009]) xrod(0.05, 0.012, 10);
    }
    if (HR > 0) P(HP) difference() {
        translate([HC[0], HC[1], 0.004]) cylinder(r = HR, h = 0.014, $fn = 16);
        holecut();
    }
    if (SH == 1) P(HP) translate([0, 0, 0.012]) linear_extrude(0.004) {   // leaf vein
        translate([-0.075, -0.003]) square([0.14, 0.006]);
        for (x = [-0.035, 0.0, 0.035], s = [-1, 1]) translate([x, 0]) rotate(s * 40) translate([0, -0.0025]) square([0.03, 0.005]);
    }
    if (SH == 4) P(HP) for (i = [0 : 2]) rotate(i * 120 + 30) translate([0.05, 0, 0.012]) cylinder(r = 0.008, h = 0.006, $fn = 8);
}

// ---------------------------------------------------------------------------------------------
// Armory restyle helpers: chunky low-poly construction with blunt ends and readable chamfers.
// ---------------------------------------------------------------------------------------------
module a_disc(q, t, c, fn = 8) let(r = max(0.002, q[2]), cc = min(c, r * 0.6, t * 0.45)) translate([q[0], q[1], 0]) hull() {
    cylinder(r = r - cc, h = t, center = true, $fn = fn);
    cylinder(r = r, h = t - 2 * cc, center = true, $fn = fn);
}
module a_chain(ch, t, c, fn = 8) for (i = [0 : len(ch) - 2]) hull() { a_disc(ch[i], t, c, fn); a_disc(ch[i + 1], t, c, fn); }
module a_box(w, d, h, c) hull() {
    cube([w - 2 * c, d - 2 * c, h], center = true);
    cube([w - 2 * c, d, h - 2 * c], center = true);
    cube([w, d - 2 * c, h - 2 * c], center = true);
}
// convex plate from a point list, chamfered on both faces; ins shrinks the outline first
module a_poly(pts, t, c, ins = 0) hull() {
    linear_extrude(t - 2 * c, center = true) offset(delta = -ins) polygon(pts);
    linear_extrude(t, center = true) offset(delta = -ins - c) polygon(pts);
}
// chamfered frustums along X / Y / Z with flats on the axes
module a_ring(r, fn) rotate(180 / fn) cylinder(r = max(0.001, r), h = 0.0002, center = true, $fn = fn);
module a_xo(x0, x1, r0, r1, ch = 0.003, fn = 8) hull() for (s = [[x0, r0 - ch], [x0 + ch, r0], [x1 - ch, r1], [x1, r1 - ch]])
    translate([s[0], 0, 0]) rotate([0, 90, 0]) a_ring(s[1], fn);
module a_yo(y0, y1, r0, r1, ch = 0.003, fn = 8) hull() for (s = [[y0, r0 - ch], [y0 + ch, r0], [y1 - ch, r1], [y1, r1 - ch]])
    translate([0, s[0], 0]) rotate([90, 0, 0]) a_ring(s[1], fn);
module a_zo(z0, z1, r0, r1, ch = 0.003, fn = 8) hull() for (s = [[z0, r0 - ch], [z0 + ch, r0], [z1 - ch, r1], [z1, r1 - ch]])
    translate([0, 0, s[0]]) a_ring(s[1], fn);
// blunt hexagonal crystal: root p, spun rz, tilted away from +Z
module a_xt(p, rz, tilt, len, r) translate(p) rotate([0, tilt, rz]) hull() {
    cylinder(r = r * 0.8, h = 0.001, $fn = 6);
    translate([0, 0, len * 0.62]) cylinder(r = r, h = 0.001, $fn = 6);
    translate([0, 0, len - 0.001]) cylinder(r = r * 0.52, h = 0.001, $fn = 6);
}

// ---------------------------------------------------------------------------------------------
// Armory restyle of demo variants 1, 2, 5, 3, 0: fat blunt plates, a raised body-colored panel on
// each piece and one big hub. Footprint and 18 mm thickness kept.
// ---------------------------------------------------------------------------------------------
// v3 is a chevron boomerang built on the Team chevron: two thick blunt arms meeting at a big hub.
function a_vx(u, k) = let(a = k * 120 + 118 * u, r = 0.030 + 0.055 * u, w = 0.026 * (1 - u) + 0.013) [r * cos(a), r * sin(a), w];
A_P =
    v == 0 ? [[[-0.059, -0.016], [-0.050, 0.026], [-0.020, 0.038], [0.080, 0.049], [0.160, 0.040], [0.205, 0.026], [0.212, 0.014], [0.150, 0.002], [-0.030, -0.022]],
              [[-0.032, -0.018], [0.020, -0.008], [0.016, -0.050], [-0.012, -0.057], [-0.032, -0.050]],
              [[0.030, -0.006], [0.086, 0.000], [0.086, -0.042], [0.060, -0.050], [0.036, -0.045]],
              [[0.096, 0.002], [0.150, 0.004], [0.158, -0.018], [0.130, -0.030], [0.104, -0.030]]] :
    v == 1 ? [[[-0.056, -0.012], [-0.020, -0.036], [0.030, -0.038], [0.066, -0.012], [0.073, 0], [0.066, 0.012], [0.030, 0.038], [-0.020, 0.036], [-0.056, 0.012]]] :
    v == 3 ? [[[-0.107, -0.008], [-0.107, 0.022], [-0.014, 0.094], [0.018, 0.094], [0.030, 0.082], [0.030, 0.056], [-0.036, -0.008]],
              [[-0.107, 0.008], [-0.107, -0.022], [-0.014, -0.094], [0.018, -0.094], [0.030, -0.082], [0.030, -0.056], [-0.036, 0.008]]] :
    v == 2 ? [[[0.111, 0.036], [0.104, 0.046], [-0.040, 0.030], [-0.046, 0.006], [0.030, 0.006]],
              [[-0.107, -0.030], [-0.100, -0.040], [0.044, -0.024], [0.050, 0.000], [-0.026, 0.000]], [[-0.046, 0.006], [-0.040, 0.030], [0.050, 0.000], [0.044, -0.024]]] : [];
A_CH = v == 5 ? [for (k = [0 : 2]) [for (i = [0 : 3]) a_vx(i / 3, k)]] : [];
A_HUB = v == 0 ? [-0.023, 0, 0.027] : v == 1 ? [-0.095, 0, 0.021] : v == 2 ? [0.002, 0.003, 0.015] : v == 3 ? [-0.074, 0, 0.025] : [0.006, 0.005, 0.029];
// hub / rib parts stand 0.5 mm proud of the 18 mm body faces, and their bolt hole is 0.5 mm smaller than the plate's:
// flush faces z-fought
A_HT = 0.019;
function a_in(c, d) = [for (q = c) [q[0], q[1], max(0.004, q[2] - d)]];

module armory_blade() translate([0, 0, 0.009]) {
    P(EP) difference() {
        union() {
            for (q = A_P) a_poly(q, 0.013, 0.004);
            for (c = A_CH) a_chain(c, 0.013, 0.004, 6);
            if (v == 1) { translate([-0.095, 0, 0]) a_disc([0, 0, 0.026], 0.013, 0.004, 8); translate([-0.066, 0, 0]) a_box(0.040, 0.022, 0.013, 0.004); }
            if (v == 5) a_disc([A_HUB[0], A_HUB[1], 0.042], 0.013, 0.004, 8);
            if (v == 2 || v == 5) a_disc([A_HUB[0], A_HUB[1], A_HUB[2] + 0.007], 0.0185, 0.004, 8);   // between the body (18) and the hub (19 mm)
        }
        if (v == 0 || v == 1) translate([A_HUB[0], A_HUB[1], 0]) cylinder(r = A_HUB[2] * 0.48, h = 0.05, center = true, $fn = 8);
        if (v == 2 || v == 5) translate([A_HUB[0], A_HUB[1], 0]) cylinder(r = A_HUB[2], h = 0.05, center = true, $fn = 8);
    }
    P("body") difference() {
        union() {
            for (q = A_P) a_poly(q, 0.018, 0.0035, 0.0065);
            for (c = A_CH) a_chain(a_in(c, 0.0065), 0.018, 0.0035, 6);
            if (v == 5) a_disc([A_HUB[0], A_HUB[1], 0.035], 0.018, 0.0035, 8);
        }
        translate([A_HUB[0], A_HUB[1], 0]) cylinder(r = A_HUB[2] + 0.001, h = 0.05, center = true, $fn = 8);
    }
    if (v == 0 || v == 1 || v == 3) P(HP) difference() {
        a_disc([A_HUB[0], A_HUB[1], A_HUB[2]], A_HT, 0.004, 8);
        if (v != 3) translate([A_HUB[0], A_HUB[1], 0]) cylinder(r = A_HUB[2] * 0.48 - 0.0005, h = 0.05, center = true, $fn = 8);
    }
    if (v == 1) P(HP) {
        translate([-0.002, 0, 0]) a_box(0.096, 0.011, A_HT, 0.0025);
        for (x = [-0.030, 0.010], s = [-1, 1]) a_poly([[x, s * 0.002], [x + 0.014, s * 0.002], [x + 0.034, s * 0.024], [x + 0.022, s * 0.028]], A_HT, 0.002);
    }
    if (v == 2 || v == 5) P(HP) a_disc([A_HUB[0], A_HUB[1], A_HUB[2] + 0.0005], A_HT, 0.005, 8);
}
