// hall_tree_palm - 1.64 x 2.41 x 1.39 (W x H x D). Tall slender parlour palm (kentia type) for the Great Hall: violet 12-sided
// planter with gold bands, three ringed stems of different heights, each with a crown of arching fronds whose
// leaflets fan out in a herringbone and droop in a shallow V.
include <tree_lib.scad>
part = "all";

H0 = 0.72;
planter(0.25, 0.33, H0, "paintTeam", "gold", "stoneDark", seed = 8);
soil = H0 - 0.045;

// stems: [foot offset, crown point, radius]
S = [[[0.04, 0.03], [0.12, 0.08, 2.12], 0.042],
     [[-0.05, 0.02], [-0.16, 0.05, 1.78], 0.038],
     [[0.0, -0.05], [-0.02, -0.15, 1.45], 0.034]];

// frond: crown c, azimuth a, length len, rise (initial slope); leaflet pairs along a drooping arc
function fz(t, len, rise) = len * (rise * t - (rise + 0.55) * t * t);
module frond(c, a, len, rise, parts, seed) {
    n = 6;
    translate(c) rotate([0, 0, a]) {
        // rachis: a narrow ridged strip per segment (12 triangles each, no round tube)
        PT("plant") for (i = [0 : n - 1]) let(t0 = i / n, t1 = (i + 1) / n, a0 = [len * t0, 0, fz(t0, len, rise)],
                                             a1 = [len * t1, 0, fz(t1, len, rise)], d = a1 - a0)
            translate(a0) rotate([0, -atan2(d[2], d[0]), 0]) rotate([0, 0, -90]) leaf(norm(d) * 1.04, 0.04 - 0.003 * i, 0.012, 0.004);
        // leaflets
        for (i = [1 : n]) let(t = i / (n + 0.6), x = len * t, z = fz(t, len, rise),
                              th = atan2(len * (rise - 2 * (rise + 0.55) * t), len),
                              L = 0.36 * (1.05 - 0.55 * t) + 0.06, W = 0.095 * (1.1 - 0.4 * t))
            PT(parts[i % len(parts)]) for (s = [-1, 1])
                translate([x, 0, z]) rotate([0, -th, 0]) rotate([0, 0, s * 48 - 90]) rotate([-18 - 8 * t, 0, 0]) rotate([0, s * 20, 0])
                    leaf(L, W, 0.012, 0.018);
        // tip leaf
        let(t = 1, th = atan2(len * (rise - 2 * (rise + 0.55)), len))
            PT(parts[0]) translate([len, 0, fz(1, len, rise)]) rotate([0, -th, 0]) rotate([0, 0, -90]) leaf(0.22, 0.08, 0.012, 0.018);
    }
}

for (si = [0 : len(S) - 1]) let(s = S[si], f = s[0], c = s[1], r = s[2]) {
    // slightly bowed stem with bark-ring collars every 0.2 m
    mid = [(f[0] + c[0]) / 2 + c[0] * 0.15, (f[1] + c[1]) / 2 + c[1] * 0.15, (soil + c[2]) / 2];
    limb([[f[0], f[1], soil - 0.05], mid, c], [r * 1.25, r * 1.05, r * 0.9], "lightWood");
    PT("wood") for (z = [soil + 0.2 : 0.21 : c[2] - 0.15]) let(
        u = (z - soil) / (c[2] - soil),
        p = u < 0.5 ? f + (([mid[0], mid[1]] - f) * u * 2) : [mid[0], mid[1]] + ([c[0], c[1]] - [mid[0], mid[1]]) * (u - 0.5) * 2)
        translate([p[0], p[1], z]) cylinder(r = r * (1.25 - 0.35 * u) + 0.012, h = 0.028, $fn = 12);
    // crown sheath
    PT("leafDark") translate(c - [0, 0, 0.1]) cylinder(r1 = r * 1.1, r2 = r * 1.6, h = 0.14, $fn = 10);
    // fronds: older ones droop low, a young one stands up
    nf = si == 2 ? 4 : 5;
    for (k = [0 : nf - 1]) let(a = k * 360 / nf + si * 37 + (rnd(si * 9 + k) - 0.5) * 22,
                               len = (si == 0 ? 0.6 : si == 1 ? 0.54 : 0.48) * (0.9 + 0.2 * rnd(si * 4 + k)),
                               rise = 0.55 + 0.5 * rnd(si * 13 + k * 5))
        frond(c, a, len, rise, k % 2 == 0 ? ["plant", "leafDark"] : ["leafLight", "plant"], si * 10 + k);
    // spear: young rolled frond straight up
    PT("leafLight") translate(c) hull() { sphere(0.025, $fn = 10); translate([0, 0, 0.28]) sphere(0.008, $fn = 10); }
}
