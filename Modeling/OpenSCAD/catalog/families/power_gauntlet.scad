// Family: power_gauntlet — hero gloves and gauntlets, standing upright on the cuff, back of the hand facing front (-Y).
// Units: meters. Z up, front = -Y, origin = bottom-center.
// The five demo variants (1, 7, 0, 3, 5) are five different glove ARCHETYPES with their own silhouette, finger pose,
// cuff and material mix (owner: "the gauntlets all look alike"); our own shapes and team emblems only:
//   v5 Flare-Cuff Glove   classic hero glove: tall bell cuff, open flat hand, hexagon + chevron badge   (body/trim/gold)
//   v3 Wildspike Glove    elemental glove: spread hand, blunt trim crest spikes, glowing cuff vein     (body/trim/bodyGlow)
//   v0 Beam Pointer Glove sleek emitter glove: index finger up, swept steel cuff fins, hex emitter tip   (body/steel/bodyGlow)
//   v7 Rocket Fist        big fist on a rocket-body cuff, twin booster pods with glowing nozzles, fin  (body/steel/trim/bodyGlow)
//   v1 Knuckle Brawler    squat hulking fist, three stacked gold knuckle plates with studs, strapped cuff (body/gold/rubber/trim)
// Heights keep the rack's variant groups "biggest first" ([5, 3, 0, 7, 1] in fixtures.json): 0.296 > 0.273 > 0.262 > 0.232 > 0.208.
// Variants 2, 4, 6 (not in the demo) keep the old bracer code below.
include <../../lib/rounded.scad>
part = "all";
v = 0;

// legacy table (v2, v4, v6 only)
// [hand (0 open, 1 fist, 2 none = bracer, 3 spread), cuff [rx0, ry0, rx1, ry1, height], ribs, metal part,
//  stones [[x, y, z, shape, size, part]], segmented fingers]
V = [
    [0, [0.048, 0.040, 0.043, 0.036, 0.12], 0, "gold", [], 0],
    [1, [0.048, 0.040, 0.044, 0.037, 0.11], 0, "steel", [], 0],
    [2, [0.052, 0.044, 0.046, 0.039, 0.20], 3, "gold",
        [[0, -0.044, 0.105, 5, 0.026, "glowCyan"]], 0],                                         // 2 Core Bracer
    [0, [0.066, 0.056, 0.043, 0.036, 0.12], 0, "steel", [], 0],
    [2, [0.068, 0.058, 0.050, 0.043, 0.15], 1, "gold",
        [[0, -0.056, 0.105, 4, 0.012, "gemYellow"], [-0.026, -0.054, 0.075, 4, 0.011, "gemBlue"],
         [0.026, -0.054, 0.075, 4, 0.011, "gemBlue"], [0, -0.058, 0.045, 4, 0.012, "gemYellow"]], 0], // 4 Four-Gem Bracer
    [0, [0.050, 0.042, 0.044, 0.037, 0.15], 1, "steel", [], 1],
    [1, [0.050, 0.042, 0.044, 0.037, 0.12], 1, "gold",
        [[0, -0.043, 0.06, 5, 0.022, "glowYellow"]], 0],                                        // 6 Energy Core Fist
    [3, [0.050, 0.042, 0.044, 0.037, 0.11], 0, "steel", [], 0],
];
p = V[v];
HAND = p[0]; C = p[1]; RIBS = p[2]; MP = p[3]; STONES = p[4]; SEG = p[5];
CH = C[4];
$fn = 10;
NEW = v == 1 || v == 7 || v == 0 || v == 3 || v == 5;

// =============================================================================================
// Low-poly kit for the demo variants. Every chamfer is TWO facets (30° + 60°): a single 45° bevel sits on the
// ink pass's crease threshold and draws as a dashed line. Round parts are 12-gons (30° steps) or hexagons.
// =============================================================================================
K = 0.366;   // two-facet chamfer: corner points (inset, height) = (c, 0), (K c, K c), (0, c)

// w x d rectangle with two-facet corners, clockwise seen from +Z
function cprof(w, d, c) = let(a = w / 2, b = d / 2, cc = max(0.0003, min(c, a * 0.8, b * 0.8)), k = K * cc) [
    [a - cc, b], [a - k, b - k], [a, b - cc], [a, -b + cc], [a - k, -b + k], [a - cc, -b],
    [-a + cc, -b], [-a + k, -b + k], [-a, -b + cc], [-a, b - cc], [-a + k, b - k], [-a + cc, b]];
// n-gon ellipse, clockwise seen from +Z (a0 = first vertex angle)
function oprof(rx, ry, fn, a0) = [for (i = [0 : fn - 1]) let(a = a0 - i * 360 / fn) [rx * cos(a), ry * sin(a)]];

// polyhedron through stacked rings (same point count, clockwise from +Z, rising z)
module lofted(rings) {
    n = len(rings[0]); m = len(rings);
    pts = [for (r = rings) for (q = r) q];
    faces = concat([[for (i = [n - 1 : -1 : 0]) i]], [[for (i = [0 : n - 1]) (m - 1) * n + i]],
                   [for (j = [0 : m - 2]) for (i = [0 : n - 1]) let(a = j * n + i, b = j * n + (i + 1) % n) [a, b, b + n, a + n]]);
    polyhedron(pts, faces, convexity = 4);
}
// box loft: rings [z, w, d, c, ox, oy]
module blk(R) lofted([for (r = R) [for (q = cprof(r[1], r[2], r[3])) [q[0] + r[4], q[1] + r[5], r[0]]]]);
// ellipse loft: rings [z, [rx, ry]], centered on o
module elo(R, fn = 12, a0 = 15, o = [0, 0]) lofted([for (r = R) [for (q = oprof(r[1][0], r[1][1], fn, a0)) [q[0] + o[0], q[1] + o[1], r[0]]]]);
// elliptic band z0..z1, radius ra (bottom) -> rb (top), two-facet chamfer e on both ends
// (e = 0: plain square-edged band, for thin glow rings)
module eband(z0, z1, ra, rb, e, fn = 12, a0 = 15, o = [0, 0]) let(h = z1 - z0, dr = rb - ra) elo(e <= 0 ? [[z0, ra], [z1, rb]] : [
    [z0, ra - [e, e]], [z0 + K * e, ra + dr * (K * e / h) - [K * e, K * e]], [z0 + e, ra + dr * (e / h)],
    [z1 - e, rb - dr * (e / h)], [z1 - K * e, rb - dr * (K * e / h) - [K * e, K * e]], [z1, rb - [e, e]]], fn, a0, o);
// bar along +Z, 0..L, w x d with two-facet long edges; optional two-facet end caps e0 / e1, top size w1 x d1
module bar(L, w, d, c, e0 = 0, e1 = 0, w1 = -1, d1 = -1) let(W1 = w1 < 0 ? w : w1, D1 = d1 < 0 ? d : d1) blk(concat(
    e0 > 0 ? [[0, w - 2 * e0, d - 2 * e0, c, 0, 0], [K * e0, w - 2 * K * e0, d - 2 * K * e0, c, 0, 0]] : [],
    [[e0, w, d, c, 0, 0], [L - e1, W1, D1, c, 0, 0]],
    e1 > 0 ? [[L - K * e1, W1 - 2 * K * e1, D1 - 2 * K * e1, c, 0, 0], [L, W1 - 2 * e1, D1 - 2 * e1, c, 0, 0]] : []));
// blunt hexagonal spike along +Z (soft, never a blade)
module spike(L, r) elo([[0, [r, r]], [L * 0.55, [r * 0.8, r * 0.8]], [L * 0.86, [r * 0.5, r * 0.5]], [L, [r * 0.3, r * 0.3]]], 6, 90);
// two-segment finger along +Z from its base: curl bends toward the palm (+Y); tip rounded
module finger(L, w, d, curl1, curl2, p1, p2, tip = 0.006) {
    L1 = L * 0.56; L2 = L * 0.48;
    P(p1) rotate([-curl1, 0, 0]) bar(L1, w, d, w * 0.3);
    P(p2) rotate([-curl1, 0, 0]) translate([0, 0, L1 - d * 0.35]) rotate([-curl2, 0, 0]) bar(L2, w * 0.94, d * 0.92, w * 0.3, 0, tip);
}
// face a +Z-built emblem to the front (-Y), leaning back by t degrees (on a tapering cuff)
module front(pos, t = 0) translate(pos) rotate([90 - t, 0, 0]) children();
// team emblem shapes (2D, unit size)
module chev2() polygon([[-0.9, -0.28], [0, 0.48], [0.9, -0.28], [0.9, -0.82], [0, -0.08], [-0.9, -0.82]]);
FX4 = [-0.033, -0.011, 0.011, 0.033];

// ---------------------------------------------------------------------------------------------
// v5 Flare-Cuff Glove: the classic caped-hero glove. A tall bell cuff flaring out to its open end (a stable base),
// trim rim, gold wrist ring, a big trim hexagon badge with a raised chevron; a soft open hand, fingers together.
// ---------------------------------------------------------------------------------------------
module flare_cuff() {
    P("body") elo([[0.0006, [0.0660, 0.0540]], [0.004, [0.0700, 0.0580]], [0.012, [0.0712, 0.0592]], [0.045, [0.0610, 0.0505]],
                   [0.085, [0.0490, 0.0405]], [0.120, [0.0420, 0.0350]], [0.152, [0.0385, 0.0320]]]);
    P("trim") eband(0, 0.026, [0.0745, 0.0625], [0.0700, 0.0582], 0.004);
    P("gold") eband(0.136, 0.158, [0.0425, 0.0358], [0.0408, 0.0340], 0.0045);
    P("trim") front([0, -0.0410, 0.070], 15) eband(0, 0.009, [0.033, 0.033], [0.033, 0.033], 0.003, 6, 90);
    P("body") front([0, -0.0495, 0.070], 15) translate([0, 0, -0.001]) linear_extrude(0.0055) scale(0.026) chev2();
    P("body") blk([[0.146, 0.068, 0.046, 0.012, 0, 0.002], [0.192, 0.086, 0.042, 0.012, 0, 0.002],
                   [0.222, 0.088, 0.034, 0.010, 0, 0.002]]);
    Ls = [0.066, 0.082, 0.078, 0.062]; Sp = [-4, -1.5, 1.5, 4];
    for (i = [0 : 3]) translate([FX4[i], 0.002, 0.212]) rotate([0, Sp[i], 0]) finger(Ls[i], 0.0205, 0.024, 4, 6, "body", "body", 0.007);
    translate([0.036, -0.002, 0.168]) rotate([12, 40, 0]) finger(0.058, 0.023, 0.025, 0, 10, "body", "body", 0.007);
}

// ---------------------------------------------------------------------------------------------
// v3 Wildspike Glove: an elemental glove (works as flame, wave, leaf or bolt in any hero color). Spread, curled
// hand with trim tips, a crest of blunt trim spikes up the front, side spikes, and a glowing vein ring round the cuff.
// ---------------------------------------------------------------------------------------------
function ry3(z) = 0.048 - 0.008 * (z - 0.010) / 0.108;
function rx3(z) = 0.056 - 0.009 * (z - 0.010) / 0.108;
module wildspike() {
    P("body") elo([[0.0006, [0.0545, 0.0465]], [0.010, [0.056, 0.048]], [0.118, [0.047, 0.040]], [0.128, [0.044, 0.037]]]);
    P("trim") eband(0, 0.020, [0.0590, 0.0510], [0.0575, 0.0495], 0.004);
    P("bodyGlow") eband(0.060, 0.069, [0.0535, 0.0455], [0.0525, 0.0445], 0);
    P("trim") {
        for (s = [[0.030, 0.050, 0.013], [0.084, 0.042, 0.011]])
            translate([0, -ry3(s[0]) + 0.007, s[0]]) rotate([90 - 58, 0, 0]) spike(s[1], s[2]);
        for (sx = [-1, 1]) for (s = [[0.030, 0.026], [0.062, 0.032], [0.094, 0.036]])
            translate([sx * (rx3(s[0]) - 0.005), 0.006, s[0]]) rotate([0, sx * 42, 0]) spike(s[1], 0.0095);
        translate([0, -0.014, 0.150]) rotate([90 - 55, 0, 0]) spike(0.040, 0.011);
    }
    P("body") blk([[0.120, 0.070, 0.046, 0.012, 0, 0.002], [0.168, 0.088, 0.044, 0.012, 0, 0.002],
                   [0.200, 0.090, 0.036, 0.010, 0, 0.002]]);
    Ls = [0.074, 0.090, 0.085, 0.070]; Sp = [-20, -7, 7, 20];
    for (i = [0 : 3]) translate([FX4[i], 0.002, 0.194]) rotate([0, Sp[i], 0]) finger(Ls[i], 0.021, 0.024, 12, 20, "body", "trim", 0.007);
    translate([0.040, -0.004, 0.150]) rotate([10, 48, 0]) finger(0.048, 0.023, 0.025, 0, 16, "body", "trim", 0.007);
}

// ---------------------------------------------------------------------------------------------
// v0 Beam Pointer Glove: a sleek emitter glove. Slim cuff with steel bands and two swept steel fins, three fingers
// curled into the palm, the index finger pointing straight up with a steel collar and a glowing hexagon emitter tip;
// a glowing hexagon node on the back of the hand.
// ---------------------------------------------------------------------------------------------
module beam_pointer() {
    P("body") elo([[0.0006, [0.044, 0.038]], [0.120, [0.040, 0.034]], [0.128, [0.039, 0.033]]], 10, 18);
    P("steel") {
        eband(0, 0.016, [0.0475, 0.0415], [0.0465, 0.0405], 0.004, 10, 18);
        eband(0.106, 0.130, [0.0435, 0.0375], [0.0425, 0.0365], 0.004, 10, 18);
        for (sx = [-1, 1]) scale([sx, 1, 1]) translate([0, 0.006, 0]) rotate([90, 0, 0]) linear_extrude(0.010, center = true)
            polygon([[0.036, 0.024], [0.048, 0.026], [0.072, 0.122], [0.064, 0.133], [0.036, 0.106]]);
        front([0, -0.0175, 0.158]) eband(0, 0.008, [0.019, 0.019], [0.019, 0.019], 0.0025, 6, 90);
        translate([0.025, -0.0215, 0.150]) blk([[0, 0.007, 0.006, 0.002, 0, 0], [0.034, 0.007, 0.006, 0.002, 0.004, 0.003]]);
        translate([0.031, 0, 0.235]) elo([[0, [0.0135, 0.0135]], [0.012, [0.0135, 0.0135]]], 6, 90);
    }
    P("bodyGlow") {
        front([0, -0.0235, 0.158]) eband(0, 0.008, [0.012, 0.012], [0.012, 0.012], 0.003, 6, 90);
        translate([0.031, -0.0005, 0.243]) elo([[0, [0.0095, 0.0095]], [0.013, [0.0095, 0.0095]], [0.0172, [0.0068, 0.0068]], [0.019, [0.0035, 0.0035]]], 6, 90);
    }
    P("body") {
        blk([[0.122, 0.064, 0.044, 0.011, 0, 0.002], [0.166, 0.080, 0.042, 0.011, 0, 0.002], [0.190, 0.082, 0.036, 0.010, 0, 0.002]]);
        for (x = [-0.031, -0.0105, 0.0105]) {
            blk([[0.180, 0.0195, 0.040, 0.006, x, 0.004], [0.204, 0.0195, 0.042, 0.006, x, 0.010], [0.212, 0.016, 0.032, 0.005, x, 0.014]]);
            blk([[0.166, 0.018, 0.016, 0.005, x, 0.031], [0.206, 0.019, 0.018, 0.005, x, 0.028]]);
        }
    }
    translate([0.031, -0.001, 0.184]) finger(0.072, 0.0205, 0.023, 0, 0, "body", "body", 0.004);
    translate([0.040, 0.000, 0.148]) rotate([14, 22, 0]) finger(0.050, 0.022, 0.024, 0, 18, "body", "body", 0.007);
}

// ---------------------------------------------------------------------------------------------
// v7 Rocket Fist: an oversized fist on a rocket-body cuff. Twin steel booster pods with glowing nozzles and glow
// rings, a back fin, front vent slats, a steel knuckle bar with four knuckles, fingers rolled to the palm side.
// ---------------------------------------------------------------------------------------------
module rocket_fist() {
    P("body") {
        elo([[0.0006, [0.045, 0.041]], [0.112, [0.044, 0.040]], [0.120, [0.042, 0.038]]]);
        translate([-0.004, 0, 0]) rotate([90, 0, 90]) linear_extrude(0.008)
            polygon([[0.034, 0.012], [0.064, 0.006], [0.070, 0.014], [0.046, 0.074], [0.034, 0.080]]);
        blk([[0.112, 0.086, 0.070, 0.014, 0, 0.004], [0.170, 0.102, 0.078, 0.016, 0, 0.007],
             [0.222, 0.094, 0.066, 0.014, 0, 0.010], [0.232, 0.080, 0.052, 0.012, 0, 0.010]]);
        for (x = [-0.0375, -0.0125, 0.0125, 0.0375]) blk([[0.148, 0.022, 0.020, 0.006, x, 0.047], [0.204, 0.022, 0.020, 0.006, x, 0.044]]);
        translate([0.054, 0.058, 0.177]) rotate([0, -90, 0]) bar(0.058, 0.024, 0.022, 0.007, 0, 0.007);
    }
    P("trim") eband(0, 0.018, [0.0490, 0.0450], [0.0482, 0.0442], 0);
    P("steel") {
        eband(0.098, 0.122, [0.0475, 0.0435], [0.0470, 0.0430], 0);
        for (sx = [-1, 1]) {
            eband(0.024, 0.104, [0.0170, 0.0170], [0.0160, 0.0160], 0.005, 10, 18, [sx * 0.058, 0.004]);
            elo([[0.008, [0.0175, 0.0175]], [0.013, [0.0165, 0.0165]], [0.028, [0.0125, 0.0125]]], 10, 18, [sx * 0.058, 0.004]);
            for (z = [0.044, 0.084]) translate([sx * 0.048, 0.004, z]) cube([0.016, 0.012, 0.010], center = true);
        }
        for (z = [0.042, 0.058, 0.074]) translate([0, -0.040, z]) cube([0.044, 0.010, 0.0075], center = true);
        blk([[0.194, 0.106, 0.026, 0.008, 0, -0.030], [0.226, 0.100, 0.024, 0.008, 0, -0.030]]);
        for (x = [-0.0375, -0.0125, 0.0125, 0.0375]) translate([x, -0.044, 0.214]) cube([0.019, 0.010, 0.016], center = true);
    }
    P("bodyGlow") for (sx = [-1, 1]) {
        eband(0.058, 0.068, [0.0190, 0.0190], [0.0185, 0.0185], 0, 10, 18, [sx * 0.058, 0.004]);
        elo([[0.003, [0.0065, 0.0065]], [0.006, [0.0105, 0.0105]], [0.0105, [0.0125, 0.0125]]], 10, 18, [sx * 0.058, 0.004]);
    }
}

// ---------------------------------------------------------------------------------------------
// v1 Knuckle Brawler: a squat, hulking fist on a short strapped cuff. Three stacked gold plates step out over the
// back of the hand and the knuckles (each further forward), four hexagon studs on the top plate, a trim hexagon
// with the body-colored team chevron on the lowest plate.
// ---------------------------------------------------------------------------------------------
module knuckle_brawler() {
    P("body") {
        elo([[0.0006, [0.0565, 0.0485]], [0.004, [0.0600, 0.0520]], [0.072, [0.0560, 0.0480]], [0.084, [0.0530, 0.0450]]]);
        blk([[0.078, 0.100, 0.080, 0.016, 0, 0.004], [0.120, 0.116, 0.088, 0.018, 0, 0.006], [0.176, 0.118, 0.086, 0.018, 0, 0.008],
             [0.200, 0.108, 0.074, 0.016, 0, 0.010], [0.208, 0.094, 0.060, 0.014, 0, 0.010]]);
        for (x = [-0.0435, -0.0145, 0.0145, 0.0435]) blk([[0.118, 0.026, 0.020, 0.006, x, 0.051], [0.192, 0.026, 0.020, 0.006, x, 0.048]]);
        blk([[0.100, 0.026, 0.040, 0.008, 0.061, 0.010], [0.150, 0.028, 0.040, 0.008, 0.063, 0.014], [0.168, 0.022, 0.032, 0.007, 0.059, 0.018]]);
        front([0, -0.0490, 0.109]) linear_extrude(0.0045) scale(0.0115) chev2();
    }
    P("rubber") for (z = [0.014, 0.046]) eband(z, z + 0.016, [0.0618 - z * 0.06, 0.0538 - z * 0.06], [0.0612 - z * 0.06, 0.0532 - z * 0.06], 0.003);
    P("gold") {
        for (z = [0.014, 0.046]) translate([0, -0.055 + z * 0.06, z + 0.008]) cube([0.026, 0.010, 0.021], center = true);
        blk([[0.088, 0.084, 0.016, 0.005, 0, -0.037], [0.127, 0.092, 0.016, 0.005, 0, -0.037]]);
        blk([[0.131, 0.106, 0.024, 0.007, 0, -0.040], [0.157, 0.110, 0.024, 0.007, 0, -0.040]]);
        blk([[0.161, 0.124, 0.036, 0.009, 0, -0.042], [0.194, 0.120, 0.036, 0.009, 0, -0.042], [0.204, 0.106, 0.026, 0.007, 0, -0.038]]);
        for (x = [-0.042, -0.014, 0.014, 0.042]) front([x, -0.0575, 0.178]) elo([[0, [0.0100, 0.0100]], [0.007, [0.0092, 0.0092]], [0.0115, [0.0050, 0.0050]]], 6, 90);
    }
    P("trim") front([0, -0.0435, 0.108]) eband(0, 0.0065, [0.0165, 0.0165], [0.0165, 0.0165], 0.002, 6, 90);
}

if (v == 5) flare_cuff();
if (v == 3) wildspike();
if (v == 0) beam_pointer();
if (v == 7) rocket_fist();
if (v == 1) knuckle_brawler();

// =============================================================================================
// Legacy bracers / fists (v2, v4, v6; not in the demo)
// =============================================================================================
module ell(rx, ry, h) scale([rx, ry, 1]) cylinder(r = 1, h = h, $fn = 16);
module opentop(k = 0) difference() { children(); if (HAND == 2) translate([0, 0, CH - 0.03]) ell(C[2] - 0.009 - k, C[3] - 0.009 - k, 0.06); }
function crx(z) = C[0] + (C[2] - C[0]) * z / CH;
function cry(z) = C[1] + (C[3] - C[1]) * z / CH;

if (!NEW) P("body") opentop() hull() { translate([0, 0, 0.0005]) ell(C[0], C[1], 0.001); translate([0, 0, CH - 0.004]) ell(C[2], C[3], 0.001); }
if (!NEW) P(MP) opentop(0.0005) {
    hull() { ell(C[0] + 0.004, C[1] + 0.004, 0.001); translate([0, 0, 0.016]) ell(crx(0.016) + 0.004, cry(0.016) + 0.004, 0.001); }
    translate([0, 0, CH - 0.014]) hull() { ell(crx(CH - 0.014) + 0.004, cry(CH - 0.014) + 0.004, 0.001);
        translate([0, 0, 0.013]) ell(C[2] + 0.004, C[3] + 0.004, 0.001); }
    if (RIBS > 0) for (i = [1 : RIBS]) let(z = CH * i / (RIBS + 1)) translate([0, 0, z - 0.005])
        ell(crx(z) + 0.003, cry(z) + 0.003, 0.01);
}
if (!NEW && HAND == 1) {   // closed fist: knuckle ridge on top, curled fingers on the palm side (+Y)
    P("body") translate([0, 0, CH - 0.006]) soft(0.088, 0.045, 0.084, 0.014, 0.01, 2);
    P(MP) translate([0, -0.022, CH + 0.045]) rotate([90, 0, 0]) linear_extrude(0.007)
        offset(r = 0.008) square([0.064, 0.05], center = true);
    P("body") rod([0.044, -0.004, CH + 0.02], [0.05, 0.026, CH + 0.058], 0.012, 8);
    P("body") hull() for (x = [-0.033, 0.033]) {
        translate([x, -0.006, CH + 0.082]) sphere(r = 0.016, $fn = 8);
        translate([x, 0.03, CH + 0.06]) sphere(r = 0.014, $fn = 8);
        translate([x, 0.03, CH + 0.025]) sphere(r = 0.012, $fn = 8);
    }
    P(MP) for (x = [-0.031, -0.0105, 0.0105, 0.031]) translate([x, -0.008, CH + 0.09]) rotate([-30, 0, 0])
        translate([0, 0, -0.004]) cube([0.017, 0.022, 0.012], center = true);
}
module stone(s, sh) rotate([90, 0, 0]) {
    if (sh == 4) scale([0.75, 1.15, 1]) { cylinder(r = s, h = 0.005, $fn = 4); translate([0, 0, 0.005]) cylinder(r1 = s, r2 = s * 0.4, h = s * 0.5, $fn = 4); }
    if (sh == 5) cylinder(r = s, h = 0.008, $fn = 20);
}
module bezel(s, sh) rotate([90, 0, 0]) {
    fn = sh == 4 ? 4 : 16;
    sc = sh == 4 ? [0.75, 1.15, 1] : [1, 1, 1];
    translate([0, 0, -0.004]) scale(sc) cylinder(r = s + (sh == 5 ? 0.008 : 0.004), h = sh == 5 ? 0.01 : 0.007, $fn = fn);
}
if (!NEW) for (st = STONES) translate([st[0], st[2] < CH ? -cry(st[2]) * sqrt(1 - pow(st[0] / crx(st[2]), 2)) + 0.001 : st[1], st[2]]) {
    P(st[5]) stone(st[4], st[3]);
    P(MP) bezel(st[4], st[3]);
}
