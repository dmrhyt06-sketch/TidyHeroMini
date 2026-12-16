// Family: round_shield — round throwing / arm shields, lying face-up (hero gear).
// Units: meters. Z up, front = -Y, origin = bottom-center.
// Own emblems only (flame, wave, leaf, bolt, team hexagon, sun, chevron) — no star, no red-white-blue.
// Parts: body (owner hero color dome), trim (rings / center disc), rim metal, emblem material.
include <../../lib/rounded.scad>
part = "all";
v = 0;

// [R, dome rise, outline $fn, rim style, rim part, rings [[r0, r1, part]], emblem, emblem part, emblem radius]
// rim style: 0 rolled tube, 1 beveled flat band, 2 scalloped, 3 riveted band, 4 double thin rings
// emblem: 0 none (center boss), 1 flame, 2 wave, 3 leaf, 4 bolt, 5 team hexagon, 6 sun, 7 double chevron
V = [
    [0.36, 0.050, 28, 0, "gold",  [[0.19, 0.25, "trim"], [0, 0.13, "trim"]],              1, "body", 0.105], // 0 Alev Amblemli Kalkan
    [0.34, 0.040, 28, 2, "steel", [[0.255, 0.285, "trim"], [0, 0.15, "trim"]],            2, "body", 0.115], // 1 Dalga Amblemli Kalkan
    [0.30, 0.065, 28, 4, "gold",  [[0, 0.13, "trim"]],                                    3, "gold", 0.105], // 2 Yaprak Amblemli Kalkan
    [0.38, 0.045, 12, 1, "dark",  [[0.17, 0.24, "trim"]],                                 4, "glowYellow", 0.13], // 3 Şimşek Kalkanı
    [0.35, 0.050, 28, 3, "steel", [[0.22, 0.26, "trim"], [0, 0.145, "trim"]],             5, "body", 0.12], // 4 Altıgen Takım Kalkanı
    [0.37, 0.060, 28, 0, "gold",  [[0.25, 0.29, "trim"]],                                 6, "gold", 0.15], // 5 Güneş Kalkanı
    [0.24, 0.050, 24, 1, "steel", [[0.10, 0.145, "trim"]],                                0, "steel", 0.075], // 6 Küçük Kabaralı Kalkan
    [0.40, 0.035, 16, 3, "gold",  [[0.15, 0.29, "trim"], [0, 0.11, "dark"]],              7, "gold", 0.085], // 7 Şevronlu Geniş Kalkan
];
p = V[v];
R = p[0]; H = p[1]; FN = p[2]; RS = p[3]; RP = p[4]; RINGS = p[5]; EM = p[6]; EP = p[7]; ER = p[8];
T = 0.014;                                  // edge thickness
function top(r) = T + H * (1 - pow(r / R, 2));

// ---------------------------------------------------------------------------------------------
// v0 Flame Emblem Shield (hand-shaped): domed face with a concave back and two straps, a rolled
// steel rim held by six riveted clamps that break the outline, and a big layered flame
// (gold outline > trim flame > body-colored core) that follows the dome. No concentric rings.
// Parts: body (face, flame core), trim (flame, back straps), steel (rim, clamps), gold (outline, rivets).
// ---------------------------------------------------------------------------------------------
S_FN = 44;                                  // outline segments
S_RF = 0.340;                               // face (body) radius, tucked under the rim
S_TE = 0.020; S_H = 0.048;                  // face height at the rim edge, dome rise
S_RB = 0.312; S_DB = 0.017;                 // concave back: radius, depth
function s_top(r) = S_TE + S_H * (1 - pow(min(r, S_RF) / S_RF, 2));
function s_back(r) = r >= S_RB ? 0 : S_DB * (1 - pow(r / S_RB, 2));

// Flame: chains of [x, y, r] discs, hulled pairwise -> curved, tapering tongues
FL_MAIN  = [[0.000, -0.100, 0.100], [-0.014, -0.008, 0.083], [-0.002, 0.068, 0.058], [0.020, 0.132, 0.034],
            [0.024, 0.178, 0.017], [0.010, 0.222, 0.005]];
FL_LEFT  = [[-0.050, -0.110, 0.066], [-0.114, -0.028, 0.044], [-0.130, 0.046, 0.024], [-0.122, 0.104, 0.005]];
FL_RIGHT = [[0.060, -0.118, 0.058], [0.118, -0.048, 0.037], [0.132, 0.014, 0.020], [0.126, 0.066, 0.005]];
FL_CORE  = [[0.004, -0.118, 0.050], [-0.004, -0.058, 0.040], [0.008, -0.004, 0.026], [0.026, 0.044, 0.010],
            [0.024, 0.072, 0.004]];

// one disc of a layer: from inside the dome up to `lift` above it, chamfered top edge
module fl_disc(q, grow, lift, ch) let(r = max(0.003, q[2] + grow), zs = s_top(norm([q[0], q[1]])))
    translate([q[0], q[1], zs - 0.008]) {
        cylinder(r = r, h = 0.008 + lift - ch, $fn = 14);
        translate([0, 0, 0.008 + lift - ch]) cylinder(r1 = r, r2 = max(0.001, r - ch), h = ch, $fn = 14);
    }
module fl_chain(c, grow, lift, ch) for (i = [0 : len(c) - 2]) hull() { fl_disc(c[i], grow, lift, ch); fl_disc(c[i + 1], grow, lift, ch); }
module flame_layer(grow, lift, ch) for (c = [FL_MAIN, FL_LEFT, FL_RIGHT]) fl_chain(c, grow, lift, ch);

// rim clamp: wraps over the rolled rim from the face to the outside
module clamp() hull() {
    translate([0.292, 0, s_top(0.292) - 0.004]) linear_extrude(0.010) square([0.006, 0.040], center = true);
    translate([0.334, 0, 0.037]) linear_extrude(0.010) square([0.022, 0.058], center = true);
    translate([0.366, 0, 0.005]) linear_extrude(0.026) square([0.010, 0.052], center = true);
}

module shield0() {
    P("body") {
        rotate_extrude($fn = S_FN) polygon(concat(
            [for (i = [0 : 3]) let(r = S_RB * i / 3) [r, s_back(r)]],
            [[S_RF, 0]],
            [for (i = [0 : 6]) let(r = S_RF * (1 - i / 6)) [r, s_top(r)]]));
        fl_chain(FL_CORE, 0, 0.016, 0.004);                                   // flame core
    }
    P("trim") {
        flame_layer(0, 0.012, 0.004);
        for (sy = [-1, 1]) translate([0, sy * 0.095, 0]) {                    // back straps
            translate([0, 0, 0.004]) linear_extrude(0.0065) rr2(0.34, 0.036, 0.008, $fn = 8);
            for (sx = [-1, 1]) translate([sx * 0.165, 0, 0.003]) linear_extrude(s_back(norm([0.165, 0.095])) + 0.002) rr2(0.04, 0.046, 0.01, $fn = 8);
        }
    }
    P("gold") {
        flame_layer(0.016, 0.006, 0.003);                                     // flame outline
        for (e = [[-0.178, 0.112, 20, 0.020], [0.172, 0.096, -25, 0.016], [-0.062, 0.232, 10, 0.014]])   // embers
            translate([e[0], e[1], s_top(norm([e[0], e[1]])) - 0.006]) rotate(e[2])
                hull() { linear_extrude(0.010) scale([e[3] * 0.62, e[3]]) circle(r = 1, $fn = 4);
                         linear_extrude(0.013) scale([e[3] * 0.32, e[3] * 0.55]) circle(r = 1, $fn = 4); }
        for (i = [0 : 5]) rotate(i * 60 + 30) translate([0.334, 0, 0.043]) cylinder(r1 = 0.011, r2 = 0.006, h = 0.0075, $fn = 8);
    }
    P("steel") {
        rotate_extrude($fn = S_FN) offset(r = 0.006, $fn = 6)
            polygon([[0.318, 0.006], [0.348, 0.006], [0.348, 0.028], [0.318, 0.032]]);
        for (i = [0 : 5]) rotate(i * 60 + 30) clamp();
    }
}

if (v <= 4) armory_shield();

// ---------------------------------------------------------------------------------------------
// Hand-shaped variants 1, 2, 4 share v0's build: a domed face with a concave back and two straps,
// a sculpted rim and a layered emblem made of disc chains that follow the dome.
// [face radius, edge height, dome rise, rim style (1 scalloped tube, 2 gold tube + leaf clamps, 4 riveted band)]
// ---------------------------------------------------------------------------------------------
GS = v == 1 ? [0.312, 0.020, 0.030, 1] : v == 2 ? [0.272, 0.022, 0.050, 2] : [0.312, 0.020, 0.040, 4];
G_RF = GS[0]; G_TE = GS[1]; G_H = GS[2]; G_RS = GS[3];
G_RB = G_RF - 0.030; G_DB = 0.015;
function g_top(r) = G_TE + G_H * (1 - pow(min(r, G_RF) / G_RF, 2));
function g_back(r) = r >= G_RB ? 0 : G_DB * (1 - pow(r / G_RB, 2));
module g_disc(q, grow, lift, ch) let(r = max(0.003, q[2] + grow), zs = g_top(norm([q[0], q[1]])))
    translate([q[0], q[1], zs - 0.008]) {
        if (ch <= 0) cylinder(r = r, h = 0.008 + lift, $fn = 9);
        else { cylinder(r = r, h = 0.008 + lift - ch, $fn = 9);
               translate([0, 0, 0.008 + lift - ch]) cylinder(r1 = r, r2 = max(0.001, r - ch), h = ch, $fn = 9); }
    }
module g_chain(c, grow, lift, ch) for (i = [0 : len(c) - 2]) hull() { g_disc(c[i], grow, lift, ch); g_disc(c[i + 1], grow, lift, ch); }
module g_face() rotate_extrude($fn = 32) polygon(concat(
    [for (i = [0 : 2]) let(r = G_RB * i / 2) [r, g_back(r)]], [[G_RF, 0]],
    [for (i = [0 : 5]) let(r = G_RF * (1 - i / 5)) [r, g_top(r)]]));
module g_straps() for (sy = [-1, 1]) translate([0, sy * 0.085, 0]) {
    translate([0, 0, 0.004]) linear_extrude(0.0065) rr2(G_RF, 0.034, 0.008, $fn = 8);
    for (sx = [-1, 1]) translate([sx * G_RF * 0.46, 0, 0.003]) linear_extrude(g_back(norm([G_RF * 0.46, 0.085])) + 0.002) rr2(0.038, 0.044, 0.01, $fn = 8);
}
module g_tube(r0, r1, z0, z1) rotate_extrude($fn = 30)
    polygon([[r0 + 0.004, z0], [r1 - 0.006, z0], [r1, z0 + 0.008], [r1, z1 - 0.008], [r1 - 0.008, z1], [r0 + 0.008, z1], [r0, z1 - 0.008]]);

// v1 Wave Emblem Shield: steel rolled rim with 12 rounded scallops (wave crests around the edge), a
// big curling double wave (steel outline > trim wave > body core) with spray drops.
W_A = [[-0.200, -0.100, 0.022], [-0.090, -0.040, 0.032], [0.030, 0.068, 0.040], [0.058, 0.140, 0.036],
       [0.030, 0.200, 0.030], [-0.038, 0.214, 0.025], [-0.090, 0.174, 0.019], [-0.092, 0.124, 0.014], [-0.056, 0.100, 0.009]];
W_B = [[-0.222, -0.172, 0.015], [-0.100, -0.160, 0.020], [0.020, -0.130, 0.022], [0.128, -0.080, 0.020], [0.190, -0.020, 0.014],
       [0.200, 0.030, 0.007]];
W_C = [[-0.150, -0.080, 0.010], [-0.070, -0.030, 0.016], [0.004, 0.040, 0.019], [0.036, 0.110, 0.016], [0.022, 0.160, 0.008]];
W_D = [[0.110, 0.180, 0.014], [0.140, 0.130, 0.010], [0.128, 0.226, 0.008]];
W_F = [[[0.030, 0.200, 0.014], [0.068, 0.240, 0.006]], [[-0.038, 0.214, 0.012], [-0.034, 0.262, 0.005]], [[0.058, 0.140, 0.014], [0.104, 0.150, 0.005]]];
module shield1() {
    P("body") { g_face(); g_chain(W_C, 0, 0.016, 0.004); }
    P("trim") { g_chain(W_A, 0, 0.012, 0.004); g_chain(W_B, 0, 0.012, 0.004); for (c = W_F) g_chain(c, 0, 0.012, 0.004); for (d = W_D) g_disc(d, 0, 0.010, 0.004); g_straps(); }
    P("steel") {
        g_chain(W_A, 0.014, 0.006, 0); g_chain(W_B, 0.014, 0.006, 0);
        g_tube(0.296, 0.336, 0.004, 0.032);
        translate([0, 0, 0.004]) linear_extrude(0.019) difference() {                          // scalloped flange
            union() { circle(r = 0.330, $fn = 30); for (i = [0 : 11]) rotate(i * 30 + 15) translate([0.335, 0]) circle(r = 0.0235, $fn = 8); }
            circle(r = 0.300, $fn = 30);
        }
    }
}

// v2 Leaf Emblem Shield: tall dome, gold rolled rim held by six small gold leaf clamps, a big
// tilted trim leaf with a gold outline, raised gold midrib and side veins and a curled stem.
L_LEAF = [[0.000, -0.175, 0.008], [0.000, -0.130, 0.040], [0.004, -0.060, 0.070], [0.010, 0.020, 0.076], [0.016, 0.090, 0.058],
          [0.020, 0.150, 0.030], [0.022, 0.188, 0.006]];
L_RIB = [[0.000, -0.215, 0.007], [0.000, -0.170, 0.0065], [0.006, -0.040, 0.006], [0.016, 0.090, 0.005], [0.021, 0.165, 0.004]];
L_STEM = [[0.000, -0.215, 0.009], [-0.020, -0.238, 0.008], [-0.042, -0.236, 0.006]];
L_VEINS = [for (k = [[-0.085, 0.048], [0.000, 0.052], [0.080, 0.038]], s = [-1, 1])
    [[0.004 + 0.0001 * k[0], k[0], 0.0045], [0.004 + s * k[1], k[0] + k[1] * 0.85, 0.0035]]];
function lr(c) = [for (q = c) [q[0] * cos(-20) - q[1] * sin(-20), q[0] * sin(-20) + q[1] * cos(-20), q[2]]];
module shield2() {
    P("body") g_face();
    P("trim") { g_chain(lr(L_LEAF), 0, 0.012, 0.004); g_straps(); }
    P("gold") {
        g_chain(lr(L_LEAF), 0.013, 0.006, 0);
        g_chain(lr(L_RIB), 0, 0.017, 0.003); g_chain(lr(L_STEM), 0, 0.014, 0.004);
        for (vn = L_VEINS) g_chain(lr(vn), 0, 0.016, 0.003);
        g_tube(0.262, 0.304, 0.004, 0.034);
        for (i = [0 : 5]) rotate(i * 60 + 10) translate([0.283, 0, 0]) rotate(90) {
            translate([0, 0, 0.030]) hull() { translate([-0.016, 0, 0]) cylinder(r = 0.008, h = 0.008, $fn = 10);
                translate([0.010, 0, 0]) cylinder(r = 0.014, h = 0.009, $fn = 12); translate([0.034, 0, 0]) cylinder(r = 0.003, h = 0.007, $fn = 6); }
        }
    }
}

// v4 Hexagon Team Shield: bevelled steel rim band with twelve trim rivets, six steel studs, and the
// team emblem: a trim hexagon ring with a steel outline around a raised steel plate carrying a
// trim upward chevron.
T_HEX = [for (i = [0 : 6]) [0.138 * cos(i * 60 + 30), 0.138 * sin(i * 60 + 30), 0.019]];
T_CHEV = [[-0.074, -0.034, 0.019], [0.000, 0.040, 0.021], [0.074, -0.034, 0.019]];
module shield4() {
    P("body") g_face();
    P("trim") {
        g_chain(T_HEX, 0, 0.012, 0.004); g_chain(T_CHEV, 0, 0.018, 0.005); g_straps();
        for (i = [0 : 11]) rotate(i * 30) translate([0.328, 0, 0.033]) cylinder(r1 = 0.010, r2 = 0.006, h = 0.008, $fn = 8);
    }
    P("steel") {
        g_chain(T_HEX, 0.012, 0.006, 0);
        hull() for (i = [0 : 5]) rotate(i * 60 + 30) g_disc([0.104, 0, 0.012], 0, 0.008, 0.004);       // emblem plate
        rotate_extrude($fn = 44) polygon([[0.296, 0.000], [0.355, 0.000], [0.355, 0.024], [0.346, 0.034], [0.300, g_top(0.300) + 0.006]]);
        for (i = [0 : 5]) rotate(i * 60) translate([0.215, 0, g_top(0.215) - 0.006]) hull() {
            cylinder(r = 0.016, h = 0.006, $fn = 3); translate([0, 0, 0.006]) cylinder(r = 0.008, h = 0.006, $fn = 3); }
    }
}

// ---------------------------------------------------------------------------------------------
// v3 Geode Shield (mystic): a faceted grey stone shield cracked into fourteen plates (seven radial
// cracks + one ring crack); the wide cracks are filled almost flush with glowing hero-coloured crystal,
// a big crystal heart bursts out of the centre, crystals poke out of every radial crack and chunky
// stone shards sit on the rim. Back: the crystal shows in the outer cracks, a hero-coloured inner
// field (with a small crystal boss) carries two leather straps with leather pads.
// Parts: stoneGrey (plates, rim shards), bodyGlow (crystal bed, heart, crack crystals), body (back field, boss), leather (straps).
// ---------------------------------------------------------------------------------------------
module x_rock(pts) hull() polyhedron(points = pts, faces = [[for (i = [0 : len(pts) - 1]) i]]);
module x_xtal(len, r) hull() {
    translate([0, 0, -0.006]) cylinder(r1 = r * 0.78, r2 = r, h = max(0.002, len - r * 1.6), $fn = 6);
    translate([0, 0, len * 0.88]) cylinder(r = r * 0.42, h = 0.001, $fn = 6);
}
GE_N = 7; GE_G = 0.019; GE_GR = 0.017;   // half width of the radial cracks / of the ring crack
GE_J = [[2, -5, 4], [-3, 6, -2], [4, -4, 3], [-2, 5, -4], [3, -6, 2], [-4, 4, -3], [2, -3, 5]];   // crack jitter (deg) at r = inner/mid/outer
GE_RI = 0.140; GE_RM = 0.235; GE_RO = 0.366;
GE_ZB = 0.010;                            // plate bottoms (the crystal bed shows below them in the cracks)
function ge_ang(k, i) = k * 360 / GE_N + 9 + GE_J[k % GE_N][i];
function ge_dome(r) = 0.014 + 0.036 * (1 - pow(min(r, 0.39) / 0.39, 2));
function ge_z(r, s) = ge_dome(r) + 0.007 * sin(s * 97);
// point at radius r on crack k, pushed sideways by +-GE_G (side = +1: toward higher angles)
function ge_pt(k, i, r, side) = let(a = ge_ang(k, i)) [r * cos(a) - side * GE_G * sin(a), r * sin(a) + side * GE_G * cos(a)];
module ge_plate(k) {
    k1 = k + 1;
    for (h = [0, 1]) {
        rs = h == 0 ? [GE_RI, GE_RM - GE_GR] : [GE_RM + GE_GR, GE_RO];
        is = h == 0 ? [0, 1] : [1, 2];
        p2 = concat([for (j = [0, 1]) ge_pt(k, is[j], rs[j], 1)], [for (j = [1, 0]) ge_pt(k1, is[j], rs[j], -1)]);
        extra = h == 1 ? [let(a = (ge_ang(k, 2) + ge_ang(k1, 2) + (k1 == GE_N ? 360 : 0)) / 2) [0.378 * cos(a), 0.378 * sin(a)]] : [];
        pts = concat(p2, extra);
        x_rock(concat([for (j = [0 : len(pts) - 1]) [pts[j][0], pts[j][1], GE_ZB]],
                      [for (j = [0 : len(pts) - 1]) let(r = norm(pts[j]), f = r > 0.3 ? 0.965 : 1) [pts[j][0] * f, pts[j][1] * f, ge_z(r, k * 7 + j + h * 3)]]));
    }
}
module shield3() {
    P("stoneGrey") {
        for (k = [0 : GE_N - 1]) ge_plate(k);
        for (k = [0 : GE_N - 1]) let(a = ge_ang(k, 2) + 3, c = [0.362 * cos(a), 0.362 * sin(a)], s = 0.032 + 0.006 * sin(k * 77))   // rim shards
            x_rock([for (j = [0 : 6]) let(b = a + j * 360 / 7 + 15 * sin(k * 31 + j * 53), rr = s * (0.75 + 0.25 * sin(j * 71 + k * 13)))
                        [c[0] + rr * cos(b), c[1] + rr * sin(b), j % 2 == 0 ? 0.0 : 0.024 + 0.018 * sin(j * 43 + k * 29) * sin(j * 43 + k * 29)]]);
    }
    P("bodyGlow") {
        // crystal bed: a dome just under the plate tops, its underside just above the plate bottoms (glowing cracks on the back too)
        rotate_extrude($fn = 28) polygon(concat([[0, 0.0115], [0.352, 0.0115]],
            [for (i = [0 : 6]) let(r = 0.352 * (1 - i / 6)) [r, ge_dome(r) - 0.0075]]));
        x_rock(concat([for (i = [0 : 6]) let(a = i * 360 / 7 + 10) [0.148 * cos(a), 0.148 * sin(a), ge_dome(0.148) - 0.002]],
                      [for (i = [0 : 6]) let(a = i * 360 / 7 + 36) [0.112 * cos(a), 0.112 * sin(a), 0.054]],
                      [for (i = [0 : 5]) let(a = i * 60 + 20) [0.062 * cos(a), 0.062 * sin(a), 0.062]]));   // heart
        translate([0.004, -0.006, 0.036]) x_xtal(0.036, 0.030);
        for (c = [[0, 0.060, 64, 0.104, 0.027], [72, 0.064, 66, 0.098, 0.025], [150, 0.060, 62, 0.104, 0.026], [215, 0.066, 68, 0.094, 0.024],
                  [290, 0.062, 64, 0.100, 0.025], [110, 0.030, 46, 0.064, 0.020], [250, 0.028, 44, 0.066, 0.019], [330, 0.034, 50, 0.060, 0.018]])
            rotate(c[0]) translate([c[1], 0, 0.032]) rotate([0, c[2] + 4, 0]) x_xtal(c[3], c[4]);
        for (k = [0 : GE_N - 1]) let(a = ge_ang(k, 1) + (k % 2) * 3, r = k % 2 == 0 ? 0.290 : 0.200)    // crystals in every radial crack
            translate([r * cos(a), r * sin(a), ge_dome(r) - 0.010]) rotate(a + (k % 2 == 0 ? 0 : 180)) rotate([0, 64, 0]) x_xtal(0.058, 0.017);
    }
    P("body") {
        // back: hero-coloured inner field with a small faceted boss between the straps
        translate([0, 0, 0.002]) hull() { cylinder(r = 0.236, h = 0.0065, $fn = 14); cylinder(r = 0.244, h = 0.004, $fn = 14); }
        x_rock(concat([for (i = [0 : 5]) let(a = i * 60) [0.034 * cos(a), 0.034 * sin(a), 0.004]], [[0, 0, 0.0005]]));
    }
    P("leather") for (sy = [-1, 1]) translate([0, sy * 0.090, 0]) {
        translate([0, 0, 0.001]) linear_extrude(0.007) rr2(0.36, 0.040, 0.010, $fn = 8);
        for (sx = [-1, 1]) translate([sx * 0.170, 0, 0]) hull() {
            linear_extrude(0.008) rr2(0.050, 0.052, 0.012, $fn = 8); translate([0, 0, 0.008]) linear_extrude(0.002) rr2(0.040, 0.044, 0.010, $fn = 8); }
    }
}






// ---- variants 5..7 (v0..v4 used this generic path before they got their own models) ----
GEN = v >= 5;
// Dome (solid, flat bottom on the shelf)
if (GEN) P("body") rotate_extrude($fn = FN) polygon(concat([[0, 0], [R, 0]],
    [for (i = [0 : 4]) let(r = R * (1 - i / 4)) [r, top(r)]]));

// Painted rings riding on the dome
// The band follows the dome's curve (sampled), so its middle never sinks into the dome (z-fighting).
module band(r0, r1, lift = 0.004, n = 5) rotate_extrude($fn = FN) polygon(concat(
    [for (i = [0 : n]) let(r = r0 + (r1 - r0) * i / n) [r, top(r) - 0.003]],
    [for (i = [n : -1 : 0]) let(r = r0 + (r1 - r0) * i / n) [r, top(r) + lift]]));
if (GEN) for (rg = RINGS) P(rg[2]) band(rg[0], rg[1]);

// Rim
if (GEN) P(RP) {
    if (RS == 0) translate([0, 0, 0.017]) torus(R - 0.006, 0.017, FN, 6);
    if (RS == 1 || RS == 3) rotate_extrude($fn = FN) polygon([
        [R - 0.05, 0], [R + 0.005, 0], [R + 0.005, T + 0.008], [R - 0.05, top(R - 0.05) + 0.005]]);
    if (RS == 3) for (i = [0 : 7]) rotate(i * 45 + 22.5) translate([R - 0.024, 0, top(R - 0.024) + 0.002])
        cylinder(r1 = 0.016, r2 = 0.011, h = 0.011, $fn = 8);
    if (RS == 2) linear_extrude(T + 0.009) difference() {
        union() {
            circle(r = R - 0.004, $fn = FN);
            for (i = [0 : 13]) rotate(i * 360 / 14) translate([R - 0.004, 0]) circle(r = 0.024, $fn = 8);
        }
        circle(r = R - 0.035, $fn = FN);
    }
    if (RS == 4) {
        rotate_extrude($fn = FN) polygon([[R - 0.02, 0], [R + 0.004, 0], [R + 0.004, T + 0.008], [R - 0.02, top(R - 0.02) + 0.006]]);
        band(R - 0.065, R - 0.045, 0.006);
    }
}

// Emblem 2D shapes, unit radius ~1
module flame2d() polygon([
    [0, 1.0], [0.29, 0.55], [0.66, 0.26], [0.75, -0.18], [0.58, -0.62], [0.2, -0.9], [-0.03, -0.95],
    [-0.36, -0.82], [-0.68, -0.48], [-0.74, 0.0], [-0.52, 0.38], [-0.36, 0.14], [-0.3, 0.52], [-0.1, 0.72]]);
module wave2d() for (o = [0.32, -0.3]) translate([0, o]) polygon(concat(
    [for (i = [0 : 12]) let(x = -0.95 + 1.9 * i / 12) [x, 0.16 * sin(x * 300) + 0.12]],
    [for (i = [12 : -1 : 0]) let(x = -0.95 + 1.9 * i / 12) [x, 0.16 * sin(x * 300) - 0.12]]));
module leaf2d() rotate(-30) difference() {
    union() {
        intersection() { translate([0.62, 0]) circle(r = 1.0, $fn = 28); translate([-0.62, 0]) circle(r = 1.0, $fn = 28); }
        translate([-0.05, -1.0]) square([0.1, 0.3]);
    }
    translate([-0.035, -0.55]) square([0.07, 1.1]);
}
module bolt2d() polygon([[0.2, 1.0], [-0.5, 0.0], [-0.08, 0.0], [-0.3, -1.0], [0.52, 0.16], [0.1, 0.16], [0.38, 1.0]]);
module hex2d() {
    difference() { circle(r = 1.0, $fn = 6); circle(r = 0.78, $fn = 6); }
    polygon([[-0.48, 0.3], [0, -0.12], [0.48, 0.3], [0.48, 0.0], [0, -0.44], [-0.48, 0.0]]);
}
module sun2d() {
    circle(r = 0.5, $fn = 20);
    for (i = [0 : 7]) rotate(i * 45) polygon([[0.58, -0.13], [1.0, 0], [0.58, 0.13]]);
}
module chevron2d() for (o = [0.42, -0.38]) translate([0, o])
    polygon([[-0.9, -0.2], [0, 0.42], [0.9, -0.2], [0.9, -0.62], [0, 0.0], [-0.9, -0.62]]);

ez = top(ER) - 0.002;                    // emblem base (embedded into the dome)
eh = T + H + 0.012 - ez;                 // emblem top above the center disc
if (GEN) P(EP) {
    if (EM == 0) translate([0, 0, top(0) - 0.01]) scale([1, 1, 0.55]) sphere(r = ER, $fn = 20);
    if (EM > 0) translate([0, 0, ez]) linear_extrude(eh) scale(ER) {
        if (EM == 1) flame2d();
        if (EM == 2) wave2d();
        if (EM == 3) leaf2d();
        if (EM == 4) bolt2d();
        if (EM == 5) hex2d();
        if (EM == 6) sun2d();
        if (EM == 7) chevron2d();
    }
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
// Armory restyle of demo variants 0..4: a faceted dome, one wide bolted rim, a big raised emblem
// plate and a thick emblem on it. v3 (mystic) is a rough stone slab with one S-shaped crystal
// seam and three blunt crystal clusters along it: nothing radiates from the center.
// ---------------------------------------------------------------------------------------------
// [face radius, edge height, dome rise, outer radius, rim top, plate top, emblem top]
AS = v == 0 ? [0.310, 0.020, 0.050, 0.354, 0.042, 0.072, 0.084] : v == 1 ? [0.292, 0.020, 0.034, 0.346, 0.038, 0.056, 0.066] :
     v == 2 ? [0.252, 0.022, 0.054, 0.304, 0.044, 0.078, 0.088] : [0.302, 0.020, 0.042, 0.355, 0.042, 0.064, 0.076];
function a_top(r) = AS[1] + AS[2] * (1 - pow(min(r, AS[0]) / AS[0], 2));
// back: lip -> slope -> ledge (BK[1]) -> round well of radius BK[0] (0 = none) down to BK[2]; see "Backs" below
BK = v == 0 ? [0.152, 0.019, 0.037] : v == 1 ? [0.146, 0.017, 0.031] : v == 2 ? [0, 0.019, 0.034] : [0, 0.019, 0.034];
module a_face() rotate_extrude($fn = 16) polygon(concat(
    BK[0] > 0 ? [[0, BK[2]], [BK[0], BK[2]], [BK[0] + 0.006, BK[1] + 0.005], [BK[0] + 0.014, BK[1]]] : [[0, BK[1]]],
    [[AS[0] - 0.044, BK[1]], [AS[0] - 0.022, 0.010], [AS[0], 0.010]],
    [for (i = [0 : 3]) let(r = AS[0] * (1 - i / 3)) [r, a_top(r)]]));
// rim: its back is two rolled beads (z 0) with a 4.5 mm groove between them that holds the back rivets
module a_rim() rotate_extrude($fn = 16) polygon([[AS[0] - 0.020, 0.013], [AS[0] - 0.010, 0.0005], [AS[0] - 0.001, 0.0005], [AS[0] + 0.004, 0.0055],
    [AS[3] - 0.020, 0.0055], [AS[3] - 0.014, 0], [AS[3] - 0.008, 0], [AS[3], 0.009], [AS[3], AS[4] - 0.012],
    [AS[3] - 0.014, AS[4]], [AS[0] + 0.006, AS[4]], [AS[0] - 0.020, AS[4] - 0.012]]);
// its bottom stays inside the dome, above the back's well
module a_plate(r, fn, rot = 0) let(zb = BK[2] + 0.005) translate([0, 0, zb]) rotate(rot) hull() {
    cylinder(r = r * 0.84, h = 0.001, $fn = fn);
    translate([0, 0, max(0, a_top(r / cos(180 / 16)) - 0.004 - zb)]) cylinder(r = r, h = AS[5] - 0.008 - max(zb, a_top(r / cos(180 / 16)) - 0.004), $fn = fn);
    cylinder(r = r - 0.008, h = AS[5] - zb, $fn = fn);
}
// emblem layer standing on the plate, top at z
module a_on(z) translate([0, 0, (AS[5] - 0.004 + z) / 2]) children();
function a_h(z) = z - AS[5] + 0.004;
module a_bolts(n, r, a0, s = 0.015) for (i = [0 : n - 1]) rotate(a0 + i * 360 / n) translate([r, 0, AS[4] - 0.002]) cylinder(r1 = s, r2 = s * 0.62, h = 0.009, $fn = 6);

A_FLAME = [[[-0.085, -0.125], [0.085, -0.125], [0.120, -0.055], [0.085, 0.030], [0.045, 0.085], [0.030, 0.165], [0.008, 0.170], [-0.045, 0.075], [-0.105, -0.020], [-0.120, -0.070]],
           [[-0.118, -0.060], [-0.150, 0.020], [-0.140, 0.060], [-0.120, 0.060], [-0.075, 0.015]],
           [[0.100, -0.030], [0.075, 0.030], [0.105, 0.095], [0.125, 0.095], [0.145, 0.020], [0.125, -0.050]]];
A_WAVE = [[[-0.150, -0.050, 0.030], [-0.060, -0.025, 0.036], [0.030, 0.035, 0.038], [0.052, 0.098, 0.032], [0.002, 0.130, 0.026], [-0.046, 0.100, 0.020]],
          [[-0.150, -0.122, 0.020], [-0.030, -0.108, 0.024], [0.100, -0.072, 0.022], [0.150, -0.020, 0.017]]];
A_LEAF = [[0, -0.170], [0.046, -0.120], [0.080, -0.040], [0.082, 0.040], [0.056, 0.110], [0.018, 0.164], [-0.018, 0.164], [-0.056, 0.110], [-0.082, 0.040], [-0.080, -0.040], [-0.046, -0.120]];

// v3: rough slab outline and the S-shaped seam across it
A_ROCK = [[0.000, -0.395], [0.190, -0.330], [0.318, -0.215], [0.372, -0.050], [0.350, 0.130], [0.262, 0.270], [0.095, 0.372], [-0.100, 0.377], [-0.270, 0.272], [-0.362, 0.110], [-0.374, -0.080], [-0.300, -0.235], [-0.165, -0.345]];
A_SEAM = [[-0.275, -0.110, 0.026], [-0.215, -0.185, 0.052], [-0.130, -0.175, 0.036], [-0.065, -0.095, 0.068], [0.000, 0.005, 0.046], [0.055, 0.095, 0.072], [0.135, 0.160, 0.040], [0.215, 0.170, 0.056], [0.275, 0.105, 0.028]];
module a_seam(t, grow, zc) translate([0, 0, zc]) a_chain([for (q = A_SEAM) [q[0], q[1], q[2] + grow]], t, 0.004, 7);

module shield_geode() {
    P("stoneGrey") {
        difference() {
            hull() { translate([0, 0, 0.006]) linear_extrude(0.024) polygon(A_ROCK);
                     linear_extrude(0.002) offset(delta = -0.014) polygon(A_ROCK);
                     translate([0, 0, 0.044]) linear_extrude(0.002) offset(delta = -0.074) polygon(A_ROCK); }
            a_seam(0.036, 0.010, 0.046);
            // back: carved-out field with a stepped edge, and the crystal seam showing through its floor
            hull() { translate([0, 0, -0.001]) linear_extrude(0.001) offset(delta = -0.030) polygon(A_ROCK);
                     translate([0, 0, 0.005]) linear_extrude(0.001) offset(delta = -0.050) polygon(A_ROCK);
                     translate([0, 0, 0.0125]) linear_extrude(0.001) offset(delta = -0.071) polygon(A_ROCK); }
            translate([0, 0, -0.001]) linear_extrude(0.023) offset(delta = -0.071) polygon(A_ROCK);
            intersection() { translate([0, 0, 0.0192]) a_chain([for (i = [1 : len(A_SEAM) - 2]) A_SEAM[i]], 0.014, 0.004, 7); linear_extrude(0.1) offset(delta = -0.083) polygon(A_ROCK); }
        }
        for (b = [[0.205, -0.190, 0.092, 20], [-0.210, 0.175, 0.098, 50], [0.040, 0.280, 0.060, 10]])
            translate([b[0], b[1], 0.040]) rotate(b[3]) a_disc([0, 0, b[2]], 0.026, 0.009, 6);
        // back: broken ledges left standing on the carved floor
        b_rel(0.0105, 0.024, 0.010) polygon([[0.030, -0.250], [0.130, -0.245], [0.225, -0.170], [0.262, -0.085], [0.180, -0.060], [0.085, -0.150]]);
        b_rel(0.0120, 0.024, 0.009) polygon([[0.285, -0.060], [0.272, 0.020], [0.215, 0.030], [0.200, -0.030]]);
        b_rel(0.0105, 0.024, 0.010) polygon([[-0.150, 0.262], [-0.222, 0.196], [-0.262, 0.095], [-0.205, 0.070], [-0.165, 0.150]]);
        b_rel(0.0120, 0.024, 0.009) polygon([[0.010, 0.290], [0.105, 0.285], [0.100, 0.222], [0.020, 0.205]]);
    }
    P("bodyGlow") {
        a_seam(0.018, 0, 0.037);
        intersection() { translate([0, 0, 0.0215]) a_chain([for (i = [1 : len(A_SEAM) - 2]) let(q = A_SEAM[i]) [q[0], q[1], q[2] - 0.004]], 0.011, 0.0045, 7); linear_extrude(0.1) offset(delta = -0.084) polygon(A_ROCK); }                                                       // the same seam on the back
        intersection() { translate([0, 0, 0.5265]) cube(1, center = true); for (c = [[-0.205, -0.175, 10], [0.000, 0.005, 95], [0.205, 0.165, 215]]) {
            a_xt([c[0], c[1], 0.030], c[2] + 20, 16, 0.042, 0.056);
            a_xt([c[0] + 0.050 * cos(c[2]), c[1] + 0.050 * sin(c[2]), 0.030], c[2], 32, 0.044, 0.040);
            a_xt([c[0] + 0.044 * cos(c[2] + 140), c[1] + 0.044 * sin(c[2] + 140), 0.030], c[2] + 140, 28, 0.040, 0.034);
        } }
    }
    P("body") back_body();
    P("leather") back_trim();
}

// ---------------------------------------------------------------------------------------------
// Backs of v0..v4 (owner: "completely flat backs"). Everything sits in a dished shell, inside the old thickness
// (z >= 0, so bounds, rack pose and the floor contact are unchanged): rolled rim with rivets, hero-coloured field with
// a deeper well, and a forearm loop + hand grip that bridge the well with ~2 cm of air under them.
// v0 six steel spokes, v1 whirlpool ribs + quilted pad, v2 leaf-shaped well with gold veins, v3 carved stone with the
// glowing seam and a hero-coloured harness frame, v4 six steel plates around a hexagon well with the team chevron.
// "out" faces -Z here: b_rel(zo, zi, c) = relief of a convex outline from zi (buried) to zo, two-facet bevel of width c.
// ---------------------------------------------------------------------------------------------
module b_rel(zo, zi, c) hull() {
    translate([0, 0, zo + c * 0.75]) linear_extrude(zi - zo - c * 0.75) children();
    translate([0, 0, zo + c * 0.25]) linear_extrude(0.0002) offset(delta = -c * 0.35) children();
    translate([0, 0, zo]) linear_extrude(0.0002) offset(delta = -c) children();
}
module b_rr(w, d, k) polygon([[-w/2 + k, -d/2], [w/2 - k, -d/2], [w/2, -d/2 + k], [w/2, d/2 - k], [w/2 - k, d/2], [-w/2 + k, d/2], [-w/2, d/2 - k], [-w/2, -d/2 + k]]);
module b_rl(zo, zi, c) hull() { translate([0, 0, zo + c * 0.58]) linear_extrude(zi - zo - c * 0.58) children(); translate([0, 0, zo]) linear_extrude(0.0002) offset(delta = -c) children(); }   // one 30-degree facet
module b_bolt(x, y, zo, zi, r = 0.010) translate([x, y, zo]) rotate(17) cylinder(r1 = r * 0.62, r2 = r * 1.25, h = zi - zo, $fn = 6);
// ribbon rib along a centre line [[x, y, half width]]: two-facet cross section, blunt ends
module b_sweep(cl, zo, zi, c = 0.007) {
    n = len(cl);
    function nrm(i) = let(a = cl[max(0, i - 1)], b = cl[min(n - 1, i + 1)], d = [b[0] - a[0], b[1] - a[1]]) [-d[1], d[0]] / norm(d);
    sec = [[-1, 0, 0], [-1, 0, 2], [-1, 0.35, 3], [-1, 1, 4], [1, 1, 4], [1, 0.35, 3], [1, 0, 2], [1, 0, 0]];
    z = [zi, 0, zo + c * 0.75, zo + c * 0.25, zo];
    pts = [for (i = [0 : n - 1]) for (s = sec) let(o = s[0] * (cl[i][2] - s[1] * c), k = nrm(i)) [cl[i][0] + k[0] * o, cl[i][1] + k[1] * o, z[s[2]]]];
    polyhedron(points = pts, faces = concat([[for (j = [0 : 7]) j]], [[for (j = [7 : -1 : 0]) (n - 1) * 8 + j]],
        [for (i = [0 : n - 2]) for (j = [0 : 7]) let(a = i * 8 + j, b = i * 8 + (j + 1) % 8) [a, a + 8, b + 8, b]]));
}
// forearm loop: a strap along Y at x, ends on the ledge (z zl), arched over the well; outer face at zo, thickness th
B_TH = 0.0095;
module b_sec(x, w, z) translate([x, 0, z]) rotate([90, 0, 0]) linear_extrude(0.0004, center = true)
    polygon([[-w/2 + 0.007, 0], [w/2 - 0.007, 0], [w/2, 0.004], [w/2, B_TH], [-w/2, B_TH], [-w/2, 0.004]]);
module b_strap(x, L, w, zl, zo) { P5 = [[-L, zl - B_TH + 0.002], [-L + 0.028, zl - B_TH + 0.001], [-L * 0.46, zo], [L * 0.46, zo], [L - 0.028, zl - B_TH + 0.001], [L, zl - B_TH + 0.002]];
    for (i = [0 : 4]) hull() for (q = [P5[i], P5[i + 1]]) translate([0, q[0], 0]) b_sec(x, w, q[1]); }module b_anchors(x, L, w, zl) for (s = [-1, 1]) translate([x, s * (L - 0.006)]) b_rl(zl - 0.0125, zl + 0.003, 0.006) b_rr(w + 0.018, 0.038, 0.010);
module b_anchor_bolts(x, L, w, zl) for (s = [-1, 1], k = [-1, 1]) b_bolt(x + k * w * 0.27, s * (L - 0.006), max(0.0004, zl - 0.0165), zl - 0.010, 0.0085);
module b_buckle(x, y, w, z) translate([x, y]) { a = w / 2 + 0.008;
    for (s = [-1, 1]) { translate([0, s * 0.024]) b_rl(z, z + 0.012, 0.004) square([2 * a, 0.013], center = true); translate([s * (a - 0.005), 0]) b_rl(z + 0.0005, z + 0.0115, 0.004) square([0.013, 0.050], center = true); }
    b_rl(z + 0.001, z + 0.010, 0.003) square([0.011, 0.046], center = true); }// hand grip: bar along Y at x between two posts standing on the well floor zw
module b_bar(x, G, r, z) translate([x, 0, z]) scale([1, 1, 0.76]) rotate([90, 0, 0]) rotate(15) cylinder(r = r, h = 2 * G, center = true, $fn = 12);
module b_posts(x, G, zw, zo) for (s = [-1, 1]) translate([x, s * G]) { b_rl(zo, zw - 0.002, 0.007) b_rr(0.042, 0.032, 0.009); b_rl(zw - 0.007, zw + 0.004, 0.006) b_rr(0.062, 0.050, 0.012); }
module b_wraps(x, G, r, z) for (y = [-1, 0, 1]) translate([x, y * G * 0.48, z]) scale([1, 1, 0.76]) rotate([90, 0, 0]) rotate(15) cylinder(r = r, h = G * 0.40, center = true, $fn = 12);
module b_rim_bolts(n, a0, r) for (i = [0 : n - 1]) rotate(a0 + i * 360 / n) b_bolt((AS[0] + AS[3] - 0.016) / 2, 0, 0.0012, 0.010, r);
module b_rad(n, a0) for (i = [0 : n - 1]) rotate(a0 + i * 360 / n) children();

// v1 whirlpool rib, quilted pad
B_SWIRL = [for (i = [0 : 4]) let(t = i / 4, r = 0.284 - 0.118 * t, a = 22 * t * t + 6 * t) [r * cos(a), r * sin(a), 0.029 - 0.015 * t]];
module back_pad() {
    for (i = [0, 1], j = [-1, 0, 1]) translate([i * 0.056 - 0.030, j * 0.066]) b_rel(0.019, 0.034, 0.010) b_rr(0.052, 0.062, 0.010);
    b_posts(0.092, 0.082, BK[2], 0.0025);
}
// v2 leaf-shaped well (same tilt as the front leaf) and its veins
B_LEAF = [for (q = A_LEAF) [q[0] * 1.52, q[1] * 1.16]];
module b_leaf_rim() difference() { b_rel(0.0100, 0.024, 0.007) offset(delta = 0.016) polygon(B_LEAF); translate([0, 0, 0.005]) linear_extrude(0.030) offset(delta = -0.003) polygon(B_LEAF); }
module l_well() difference() { children(); rotate(-20) hull() {
    translate([0, 0, BK[2] - 0.001]) linear_extrude(0.001) offset(delta = -0.008) polygon(B_LEAF);
    translate([0, 0, BK[1] + 0.006]) linear_extrude(0.001) offset(delta = -0.005) polygon(B_LEAF);
    translate([0, 0, BK[1] - 0.004]) linear_extrude(0.004) offset(delta = 0.004) polygon(B_LEAF); } }
// v4 hexagon well
module h_well() difference() { children(); rotate(30) hull() {
    translate([0, 0, BK[2] - 0.001]) cylinder(r = 0.122, h = 0.001, $fn = 6);
    translate([0, 0, BK[1] + 0.006]) cylinder(r = 0.126, h = 0.001, $fn = 6);
    translate([0, 0, BK[1] - 0.003]) cylinder(r = 0.136, h = 0.003, $fn = 6); } }
A_FRAME = -0.069;

module back_body() {
    if (v == 0) b_rad(6, 0) translate([0.226, 0]) b_rl(0.0115, 0.022, 0.008) polygon([[-0.046, -0.028], [-0.030, -0.042], [0.036, -0.062], [0.036, 0.062], [-0.030, 0.042], [-0.046, 0.028]]);
    if (v == 3) {
        difference() {                                                                                // harness frame
            hull() { translate([0, 0, 0.016]) linear_extrude(0.0085) offset(delta = A_FRAME) polygon(A_ROCK);
                     translate([0, 0, 0.0125]) linear_extrude(0.001) offset(delta = A_FRAME - 0.006) polygon(A_ROCK); }
            hull() { translate([0, 0, 0.0124]) linear_extrude(0.001) offset(delta = A_FRAME - 0.030) polygon(A_ROCK);
                     translate([0, 0, 0.016]) linear_extrude(0.011) offset(delta = A_FRAME - 0.036) polygon(A_ROCK); }
        }
        b_posts(0.112, 0.094, 0.022, 0.002);
        b_anchors(-0.105, 0.186, 0.068, 0.0220);
        b_buckle(-0.105, 0.036, 0.068, 0.0005);
    }
}
module back_trim() {
    if (v == 0) { b_strap(-0.078, 0.188, 0.072, BK[1], 0.004); b_wraps(0.088, 0.092, 0.0165, 0.0140);
        for (j = [-1, 0, 1]) translate([0.009, j * 0.066]) b_rel(0.022, 0.040, 0.011) b_rr(0.084, 0.060, 0.012); }
    if (v == 1) { b_strap(-0.088, 0.180, 0.068, BK[1], 0.004); b_wraps(0.092, 0.082, 0.0160, 0.0133); b_anchor_bolts(-0.088, 0.180, 0.068, BK[1]); }
    if (v == 2) rotate(70) { b_strap(-0.056, 0.166, 0.060, BK[1], 0.0040); b_wraps(0.070, 0.076, 0.0155, 0.0133); b_anchor_bolts(-0.056, 0.166, 0.060, BK[1]); }
    if (v == 4) { b_strap(-0.068, 0.182, 0.070, 0.0150, 0.0035); b_wraps(0.074, 0.078, 0.0160, 0.0135); b_anchor_bolts(-0.068, 0.182, 0.070, 0.0150);
        translate([0.188, -0.004]) for (s = [-1, 1]) b_rel(0.0065, 0.016, 0.004) polygon([[0, 0.042], [0, 0.004], [s * 0.050, -0.042], [s * 0.050, -0.004]]);
        b_rim_bolts(8, 0, 0.0115); }
    if (v == 3) {                                                                                     // leather
        b_strap(-0.105, 0.186, 0.068, 0.0220, 0.0035); b_bar(0.112, 0.096, 0.0135, 0.0138); b_wraps(0.112, 0.094, 0.0165, 0.0138);
        b_anchor_bolts(-0.105, 0.186, 0.068, 0.0220);
        for (j = [-1, 1]) translate([0.008, j * 0.095]) b_rel(0.0125, 0.0245, 0.010) b_rr(0.104, 0.076, 0.016);
    }
}
module back_steel() {
    if (v == 0) { b_rad(6, 30) b_sweep([[0.128, 0, 0.013], [0.168, 0, 0.023], [0.298, 0, 0.030]], 0.0070, 0.024, 0.009);
        b_anchors(-0.078, 0.188, 0.072, BK[1]); b_posts(0.088, 0.092, BK[2], 0.0025); b_bar(0.088, 0.094, 0.0130, 0.0140); }
    if (v == 1) { b_rad(6, 15) b_sweep(B_SWIRL, 0.0070, 0.022, 0.009);
        b_anchors(-0.088, 0.180, 0.068, BK[1]); b_bar(0.092, 0.084, 0.0130, 0.0133); b_buckle(-0.088, 0.036, 0.068, 0.0005); }
    if (v == 4) { b_rad(6, 30) b_rl(0.0105, 0.022, 0.010) polygon([for (q = [[0.142, 6.5], [0.142, 53.5], [0.248, 56], [0.257, 30], [0.248, 4]]) [q[0] * cos(q[1]), q[0] * sin(q[1])]]);
        b_posts(0.074, 0.078, BK[2], 0.0025); b_bar(0.074, 0.080, 0.0130, 0.0135); b_buckle(-0.068, 0.036, 0.070, 0.0003);
        b_anchors(-0.068, 0.182, 0.070, 0.0150); }
}
module back_gold() {
    if (v == 0) { b_rim_bolts(12, 15, 0.0115); b_anchor_bolts(-0.078, 0.188, 0.072, BK[1]); b_buckle(-0.078, 0.036, 0.072, 0.0005); }
    if (v == 2) {
        rotate(-20) { b_leaf_rim();
            b_sweep([[0, -0.170, 0.012], [0, -0.06, 0.015], [0, 0.07, 0.014], [0, 0.170, 0.009]], 0.0235, 0.038, 0.006);              // veins
            for (q = [[-0.110, 0.085], [-0.010, 0.085], [0.072, 0.062]], s = [-1, 1]) b_sweep([[0, q[0], 0.011], [s * q[1], q[0] + q[1] * 0.82, 0.009]], 0.0255, 0.038, 0.005); }
        rotate(70) { b_anchors(-0.056, 0.166, 0.060, BK[1]); b_posts(0.070, 0.076, BK[2], 0.0025); b_bar(0.070, 0.078, 0.0130, 0.0133); b_buckle(-0.056, 0.034, 0.060, 0.0005); }
        b_rim_bolts(10, 10, 0.0115);
    }
}
// ---------------------------------------------------------------------------------------------
// v1 Wave Emblem Shield (owner: the old thin wave lines were bland next to the other shields):
// a hero badge in relief. Dark plum 12-sided badge plate in a steel ring set with twelve
// body-coloured studs, carrying a cresting DOUBLE wave: a big trim breaker curling over (open
// curl eye, foam claws, three trim spray drops off its lip, a body-coloured inner swirl) and a
// body-coloured front swell, each standing on its own steel outline. Every layer is a bevelled
// relief (shallow 30° top facets, no 45° single bevels) and has its own height: no two parts
// share a face plane. Reads for every owner: the pale trims (cream, ice, lime, gold) sit on the
// dark plate, Spark's indigo trim is held by its steel outline next to the yellow swell.
// (A steel plate was tried first: the pale trims washed out on it.)
// Parts: body (face, front swell, inner swirl, ring studs), trim (breaker, spray, back straps),
// steel (rim, rim knobs, badge ring, wave outlines), suitDark (badge plate).
// ---------------------------------------------------------------------------------------------
// bevelled relief of a 2D outline (concave is fine): vertical sides from z0, a 30° top facet of width c, top at z1
module w_bev(z0, z1, c) minkowski() {
    translate([0, 0, z0]) linear_extrude(max(0.0005, z1 - z0 - c * 0.58)) offset(delta = -c) children();
    cylinder(r1 = c, r2 = 0, h = c * 0.58, $fn = 8);
}
// 12-sided plate / ring with a 30° chamfer on top
module w_plate(r, z0, z1, c, fn = 12) rotate(180 / fn) hull() {
    translate([0, 0, z0]) cylinder(r = r, h = z1 - z0 - c * 0.58, $fn = fn);
    translate([0, 0, z0]) cylinder(r = r - c, h = z1 - z0, $fn = fn);
}
function w_tf(pts, s, d) = [for (q = pts) [q[0] * s + d[0], q[1] * s + d[1]]];
// big breaker: base along the bottom, back climbing to the crest, lip curling over to the left and
// down, then the underside back into an open curl eye and the wave face sweeping down-left
W_MAIN = w_tf([[-0.165, -0.070], [0.160, -0.070], [0.172, -0.020], [0.160, 0.050], [0.125, 0.115], [0.070, 0.158],
    [0.005, 0.172], [-0.060, 0.160], [-0.104, 0.152], [-0.092, 0.132], [-0.130, 0.116], [-0.112, 0.094],
    [-0.144, 0.066], [-0.120, 0.040], [-0.094, 0.028],
    [-0.078, 0.058], [-0.055, 0.088], [-0.020, 0.102], [0.016, 0.092], [0.040, 0.064], [0.040, 0.030],
    [0.016, 0.002], [-0.030, -0.010], [-0.080, -0.008], [-0.130, -0.030]], 0.90, [0.022, 0.004]);
// front swell: bottom follows the badge, top rolls up into a small crest on the right curling back left
W_FRONT = concat([for (a = [200 : 20 : 340]) [0.160 * cos(a), 0.160 * sin(a)]],
    [[0.163, -0.012], [0.150, 0.030], [0.112, 0.048], [0.072, 0.036], [0.040, 0.006], [0.066, 0.006],
     [0.086, -0.012], [0.090, -0.040], [0.068, -0.062], [0.020, -0.068], [-0.050, -0.052], [-0.110, -0.044]]);
// body-coloured inner swirl along the inside of the breaker's back
W_SWIRL = [[0.132, 0.068, 0.007], [0.114, 0.100, 0.011], [0.070, 0.125, 0.011], [0.020, 0.131, 0.009], [-0.022, 0.124, 0.005]];
module w_chain(c) for (i = [0 : len(c) - 2]) hull() for (q = [c[i], c[i + 1]]) translate([q[0], q[1]]) circle(r = q[2], $fn = 10);
// spray drops off the breaker's lip: [x, y, radius, direction, length]
W_SPRAY = [[-0.141, 0.104, 0.012, 160, 0.024], [-0.150, 0.040, 0.009, 195, 0.020], [-0.118, 0.146, 0.008, 135, 0.014]];
module w_drop(d, grow) hull() {
    translate([d[0], d[1]]) circle(r = d[2] + grow, $fn = 10);
    translate([d[0] + d[4] * cos(d[3]), d[1] + d[4] * sin(d[3])]) circle(r = 0.002 + grow * 0.7, $fn = 6);
}
module shield_wave() {
    P("body") {
        a_face(); back_body();
        w_bev(0.053, 0.068, 0.004) polygon(W_FRONT);                                         // front swell
        w_bev(0.058, 0.0665, 0.003) w_chain(W_SWIRL);                                         // inner swirl
        for (i = [0 : 11]) rotate(i * 30) translate([0.218, 0, 0.040])                          // ring studs
            hull() { cylinder(r = 0.0105, h = 0.009, $fn = 8); cylinder(r = 0.006, h = 0.0135, $fn = 8); }
    }
    P("trim") {
        w_bev(0.051, 0.0635, 0.004) polygon(W_MAIN);                                          // breaker
        back_trim();
        for (d = W_SPRAY) w_bev(0.051, 0.0625, 0.003) w_drop(d, 0);
    }
    P("suitDark") { w_plate(0.212, 0.042, 0.056, 0.008); back_pad(); }                                        // badge plate
    P("steel") {
        difference() { w_plate(0.238, 0.027, 0.046, 0.008); cylinder(r = 0.196, h = 0.080, center = true, $fn = 16); }                                             // badge ring
        w_bev(0.049, 0.0605, 0.003) offset(r = 0.008, $fn = 12) polygon(W_MAIN);              // breaker outline
        for (d = W_SPRAY) w_bev(0.049, 0.0595, 0.003) w_drop(d, 0.006);
        w_bev(0.052, 0.065, 0.003) offset(r = 0.008, $fn = 12) polygon(W_FRONT);              // swell outline (over the breaker)
        a_rim(); back_steel();
        for (i = [0 : 7]) rotate(i * 45) translate([0.322, 0, 0.019]) a_disc([0, 0, 0.024], 0.038, 0.009, 8);
    }
}

module armory_shield() {
    if (v == 3) shield_geode();
    if (v == 0) {
        P("body") { a_face(); back_body(); a_on(AS[6]) a_poly([[-0.050, -0.105], [0.050, -0.105], [0.065, -0.055], [0.030, 0.020], [0.005, 0.050], [-0.030, 0.010], [-0.065, -0.050]], a_h(AS[6]), 0.004); }
        P("trim") { for (q = A_FLAME) a_on(AS[6] - 0.003) a_poly(q, a_h(AS[6] - 0.003), 0.004); back_trim(); }
        P("gold") { back_gold(); a_plate(0.205, 8, 22.5); a_bolts(6, 0.326, 0, 0.014); }
        P("steel") { a_rim(); back_steel();
            for (i = [0 : 5]) rotate(i * 60 + 30) translate([0.337, 0, 0.021]) a_box(0.068, 0.078, 0.042, 0.011); }
    }
    if (v == 1) shield_wave();
    if (v == 2) {
        P("body") { l_well() a_face(); back_body(); }
        P("trim") { back_trim(); rotate(-20) a_on(AS[6] - 0.003) a_poly(A_LEAF, a_h(AS[6] - 0.003), 0.005); }
        P("gold") {
            a_plate(0.200, 8, 22.5); a_rim(); back_gold();
            rotate(-20) a_on(AS[6]) {
                a_poly([[-0.008, -0.188], [0.008, -0.188], [0.007, 0.128], [-0.007, 0.128]], a_h(AS[6]), 0.003);
                for (y = [-0.085, 0.000], s = [-1, 1]) a_poly([[s * 0.004, y], [s * 0.004, y + 0.018], [s * 0.052, y + 0.062], [s * 0.060, y + 0.046]], a_h(AS[6]), 0.002);
            }
            for (i = [0 : 5]) rotate(i * 60 + 10) translate([0.276, 0, AS[4] - 0.002]) cylinder(r1 = 0.016, r2 = 0.010, h = 0.008, $fn = 6);
        }
    }
    if (v == 4) {
        P("body") { h_well() a_face(); back_body(); }
        P("trim") {
            back_trim();
            a_on(AS[6] - 0.003) difference() {
                rotate(30) a_disc([0, 0, 0.158], a_h(AS[6] - 0.003), 0.005, 6);
                rotate(30) cylinder(r = 0.118, h = 0.08, center = true, $fn = 6);
            }
            a_on(AS[6]) for (s = [-1, 1]) a_poly([[0, 0.066], [s * 0.086, -0.018], [s * 0.086, -0.070], [0, 0.014]], a_h(AS[6]), 0.004);
            a_bolts(8, 0.324, 22.5, 0.015);
        }
        P("steel") { a_plate(0.196, 6, 30); a_rim(); back_steel(); }
    }
}
