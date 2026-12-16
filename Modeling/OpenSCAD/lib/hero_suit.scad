// Original armored hero suits for the armor gallery (TidyHero heroes only; no film or comic designs).
// 1.9 m tall, A-pose, origin at the floor between the feet, front = -Y. Units: meters.
// Parts: <paint> armor plates, "suitDark" undersuit and big second-color plates, <trim> accents, <glow> visor + emblem.
// Soft chunky low poly: rounded 8/12-sided lofts, two-step beveled plates over a darker undersuit, blunt crests.
// Every suit has its own body proportions and plate language (see V(...) tables):
// ember = heavy brawler, tide = smooth flowing, grove = layered leaf/bark, spark = lean streamlined,
// team = balanced hexagon commander, proto = utilitarian bolted workshop rig.
// Fit: everything stays inside radius 0.50 of the capsule axis (glass at 0.555) and in front of the rig pole (y 0.19).
// em_hex is also used by models/reception_arc.scad: keep its shape.

// ---- 2D chest emblems (about 0.13 m tall, centered) ----
module em_flame() {
    polygon([[0, 0.068], [0.018, 0.035], [0.042, 0.012], [0.05, -0.022], [0.035, -0.052], [0, -0.064],
             [-0.035, -0.052], [-0.05, -0.022], [-0.04, 0.008], [-0.022, 0.0], [-0.016, 0.03], [-0.004, 0.04]]);
}
module em_wave() {
    for (y0 = [-0.03, 0.012])
        translate([0, y0]) polygon([[-0.06, -0.008], [-0.036, 0.016], [-0.012, 0.004], [0.012, 0.022], [0.036, 0.008], [0.06, 0.026],
                                    [0.06, 0.006], [0.036, -0.012], [0.012, 0.002], [-0.012, -0.016], [-0.036, -0.004], [-0.06, -0.028]]);
}
module em_leaf() {
    rotate(-28) difference() {
        polygon([[0, -0.07], [0.04, -0.035], [0.05, 0.008], [0.03, 0.045], [0, 0.074], [-0.03, 0.045], [-0.05, 0.008], [-0.04, -0.035]]);
        polygon([[-0.004, -0.075], [0.004, -0.075], [0.003, 0.04], [-0.003, 0.04]]);
    }
}
module em_bolt() {
    polygon([[0.022, 0.068], [-0.038, -0.004], [-0.004, -0.004], [-0.024, -0.068], [0.042, 0.012], [0.006, 0.012]]);
}
module em_hex() {
    difference() { circle(0.062, $fn = 6); circle(0.047, $fn = 6); }
    polygon([[-0.032, -0.012], [0, 0.02], [0.032, -0.012], [0.032, -0.03], [0, 0.002], [-0.032, -0.03]]);
}
module em_proto() { for (i = [-1 : 1]) translate([0, i * 0.026]) square([0.09 - abs(i) * 0.022, 0.015], center = true); }

module emblem(style) {
    if (style == "ember") em_flame();
    else if (style == "tide") em_wave();
    else if (style == "grove") em_leaf();
    else if (style == "spark") em_bolt();
    else if (style == "team") em_hex();
    else em_proto();
}

// ---- per-suit table: V(st, ember, tide, grove, spark, team, proto) ----
function V(st, a, b, c, d, e, f) = st == "ember" ? a : st == "tide" ? b : st == "grove" ? c : st == "spark" ? d : st == "team" ? e : f;
function hs_e(st) = V(st, 2.7, 2.0, 2.2, 2.0, 2.4, 3.6);          // cross-section: 2 = round, higher = squarer
function hs_c2(st) = V(st, "d", "t", "d", "d", "d", "d");         // big second-color plates
function hs_ac(st) = V(st, "d", "t", "d", "t", "t", "t");         // belts, collars, cuffs
function hs_cw(st) = V(st, 0.285, 0.255, 0.265, 0.225, 0.26, 0.27);
function hs_cf(st) = V(st, 0.2, 0.185, 0.19, 0.165, 0.19, 0.195);
function hs_cb(st) = V(st, 0.155, 0.152, 0.155, 0.145, 0.155, 0.155);
function hs_wa(st) = V(st, 0.215, 0.175, 0.195, 0.15, 0.19, 0.21);
function hs_hp(st) = V(st, 0.235, 0.205, 0.22, 0.185, 0.22, 0.235);
function hs_cy(st) = (hs_cb(st) - hs_cf(st)) / 2;
function hs_d(st) = hs_cb(st) + hs_cf(st);

// ---- soft low-poly helpers ----
// One section = [cx, cy, z, width, depth]. n must be 8 or 12 (flats face the axes, extents stay exact).
function hs_ring(s, n, e) = let (k = pow(cos(180 / n), 2 / e))
    [for (i = [0 : n - 1]) let (a = (i + 0.5) * 360 / n, c = cos(a), q = sin(a))
        [s[0] + sign(c) * pow(abs(c), 2 / e) / k * s[3] / 2, s[1] + sign(q) * pow(abs(q), 2 / e) / k * s[4] / 2, s[2]]];
// Grown (g > 0, plates) or shrunk (g < 0, undersuit cores) sections. A shrunk core also gives up 3 mm at both ends, so its
// end caps never lie in the plane of the armor loft it sits in (coplanar caps of two meshes z-fight).
function hs_g(secs, g) = let (n = len(secs), dz = g < 0 ? 0.003 : 0)
    [for (i = [0 : n - 1]) let (s = secs[i]) [s[0], s[1], s[2] + (i == 0 ? dz : i == n - 1 ? -dz : 0), s[3] + 2 * g, s[4] + 2 * g]];

// Loft with chamfered (soft) ends. Sections in ascending z.
module hs_l(secs, n = 8, e = 2.2, c = 0.014) {
    f = secs[0]; l = secs[len(secs) - 1];
    all = concat([[f[0], f[1], f[2], max(f[3] - 2 * c, 0.01), max(f[4] - 2 * c, 0.01)], [f[0], f[1], f[2] + c, f[3], f[4]]],
                 len(secs) > 2 ? [for (i = [1 : len(secs) - 2]) secs[i]] : [],
                 [[l[0], l[1], l[2] - c, l[3], l[4]], [l[0], l[1], l[2], max(l[3] - 2 * c, 0.01), max(l[4] - 2 * c, 0.01)]]);
    m = len(all);
    pts = [for (s = all) each hs_ring(s, n, e)];
    sides = [for (r = [0 : m - 2]) for (i = [0 : n - 1]) let (a = r * n + i, b = r * n + (i + 1) % n, u = a + n, w = b + n)
             each [[a, u, w], [a, w, b]]];
    polyhedron(points = pts, faces = concat([[for (i = [0 : n - 1]) i]], [[for (i = [n - 1 : -1 : 0]) (m - 1) * n + i]], sides), convexity = 4);
}
module hs_yex(y0, y1) translate([0, y1, 0]) rotate([90, 0, 0]) linear_extrude(y1 - y0, convexity = 6) children();
module hs_xex(x0, x1) translate([x0, 0, 0]) rotate([90, 0, 90]) linear_extrude(x1 - x0, convexity = 6) children();
module hs_rnd(r = 0.012) offset(r = r, $fn = 8) offset(delta = -r) children();
// Plate that follows a loft: outline (x, z) projected along Y, two steps for a big soft bevel.
module hs_pl(secs, g = 0.01, n = 8, e = 2.2, y0 = -0.5, y1 = 0, t = 0.008) {
    intersection() { hs_l(hs_g(secs, g), n, e, 0.01); hs_yex(y0, y1) hs_rnd() children(); }
    if (t > 0) intersection() { hs_l(hs_g(secs, g + t), n, e, 0.01); hs_yex(y0, y1) offset(delta = -t * 1.3) hs_rnd() children(); }
}
// Blunt sculpted forms: hulls between flattened low-poly spheres, each point = [x, y, z, rx, ry, rz].
module hs_blob(p, fn = 8) translate([p[0], p[1], p[2]]) scale([p[3], p[4], p[5]]) sphere(1, $fn = fn);
module hs_chain(pts, fn = 8) for (i = [0 : len(pts) - 2]) hull() { hs_blob(pts[i], fn); hs_blob(pts[i + 1], fn); }
module hs_side(sx) { if (sx < 0) mirror([1, 0, 0]) children(); else children(); }
module hs_both() { children(); mirror([1, 0, 0]) children(); }
module hs_stud(p, r = 0.012) translate(p) rotate([90, 0, 0]) cylinder(r1 = r, r2 = r * 0.68, h = 0.012, $fn = 6);
function hs_xs(pts, w) = [for (p = pts) [p[0] * w, p[1]]];
function hs_hexp(c, r, sx = 1) = [for (i = [0 : 5]) [c[0] + sx * r * cos(60 * i), c[1] + r * sin(60 * i)]];

// Piece gate: "all" draws everything; otherwise only the matching piece.
// Pieces: "helmet", "torso", "armL" (sx = -1), "armR" (sx = +1), "legs".
module pc(name, piece) if (piece == "all" || piece == name) children();
function armName(sx) = sx < 0 ? "armL" : "armR";

// ---- helmet ----
function hs_headTop(st) = V(st, 1.85, 1.835, 1.85, 1.83, 1.84, 1.85);
function hs_headS(st) = let (t = hs_headTop(st), w = V(st, 0.238, 0.226, 0.232, 0.216, 0.23, 0.236))
    [[0, 0.01, 1.585, w * 0.64, 0.178], [0, 0, 1.635, w * 0.88, 0.238], [0, -0.002, 1.705, w, 0.264],
     [0, 0, 1.77, w, 0.26], [0, 0.004, t - 0.026, w * 0.8, 0.216], [0, 0.008, t, w * 0.46, 0.13]];

module hs_visor2(st) {
    if (st == "ember") hs_rnd(0.022) polygon([[-0.098, 1.682], [-0.09, 1.74], [-0.035, 1.757], [0, 1.768], [0.035, 1.757], [0.09, 1.74], [0.098, 1.682], [0.04, 1.668], [-0.04, 1.668]]);
    else if (st == "tide") translate([0, 1.717]) scale([0.098, 0.05]) circle(1, $fn = 16);
    else if (st == "grove") translate([0, 1.718]) hs_rnd(0.02) polygon([[-0.098, 0.012], [-0.045, 0.048], [0.04, 0.045], [0.098, -0.012], [0.045, -0.046], [-0.04, -0.045]]);
    else if (st == "spark") translate([0, 1.722]) hs_rnd(0.024) polygon([[-0.096, -0.036], [0.066, -0.04], [0.096, 0.03], [0.05, 0.044], [-0.07, 0.04]]);
    else if (st == "team") translate([0, 1.718]) hs_rnd(0.01) scale([1.62, 0.92]) circle(0.058, $fn = 6);
    else translate([0, 1.718]) hs_rnd(0.03) square([0.196, 0.082], center = true);   // proto: one friendly wide visor
}
module hs_helmet(st, ch) {
    S = hs_headS(st); e = V(st, 2.5, 2, 2.2, 2, 2.3, 3);
    if (ch == "a") {
        hs_l(S, 12, e, 0.012);
        hs_pl(S, 0.008, 12, e) polygon([[-0.095, 1.772], [-0.05, 1.786], [0, 1.805], [0.05, 1.786], [0.095, 1.772], [0.075, 1.83], [-0.075, 1.83]]);
        hs_pl(S, 0.006, 12, e, 0.02, 0.3) polygon([[-0.07, 1.625], [0.07, 1.625], [0.082, 1.755], [0, 1.812], [-0.082, 1.755]]);
        if (st == "ember") {
            B = [[0, -0.085, 1.812, 0.042, 0.04, 0.02], [0, -0.005, 1.84, 0.074, 0.09, 0.034]];
            for (tip = [[0, 0.06, 1.898, 0.058, 0.05, 0.026], [0, 0.124, 1.878, 0.047, 0.036, 0.023], [0, 0.14, 1.822, 0.038, 0.026, 0.025]])
                hull() { hs_blob(B[0]); hs_blob(B[1]); hs_blob(tip); }
        } else if (st == "tide") hs_chain([[0, -0.085, 1.81, 0.036, 0.04, 0.021], [0, 0, 1.848, 0.042, 0.062, 0.024], [0, 0.09, 1.838, 0.037, 0.05, 0.026], [0, 0.138, 1.79, 0.031, 0.03, 0.03], [0, 0.125, 1.738, 0.022, 0.024, 0.024]]);
        else if (st == "grove") {
            hs_blob([0, -0.06, 1.832, 0.075, 0.036, 0.021]);
            hs_chain([[0, -0.06, 1.836, 0.04, 0.03, 0.018], [0, 0.055, 1.87, 0.066, 0.075, 0.018], [0, 0.128, 1.846, 0.036, 0.04, 0.018]]);
            hs_both() {
                hs_chain([[0.03, -0.056, 1.826, 0.03, 0.03, 0.018], [0.08, 0.035, 1.84, 0.042, 0.062, 0.02], [0.102, 0.108, 1.802, 0.026, 0.04, 0.02]]);
                hs_chain([[0.06, -0.072, 1.792, 0.024, 0.03, 0.018], [0.11, 0.0, 1.775, 0.02, 0.052, 0.026], [0.118, 0.082, 1.745, 0.016, 0.04, 0.022]]);
            }
        } else if (st == "spark") hs_chain([[0, -0.07, 1.822, 0.018, 0.045, 0.014], [0, 0.04, 1.85, 0.021, 0.06, 0.019], [0, 0.14, 1.815, 0.013, 0.03, 0.017]]);
        else if (st == "team") hs_yex(-0.105, 0.075) hs_rnd(0.008) polygon([[-0.074, 1.812], [0, 1.872], [0.074, 1.812], [0.074, 1.782], [0, 1.836], [-0.074, 1.782]]);
        else hs_l([[0, 0.01, 1.83, 0.14, 0.17], [0, 0.01, 1.862, 0.115, 0.14]], 8, 3.4, 0.01);
    }
    if (ch == hs_c2(st)) hs_pl(S, 0.007, 12, e) polygon([[-0.086, 1.662], [-0.04, 1.652], [0.04, 1.652], [0.086, 1.662], [0.07, 1.618], [0.03, 1.594], [-0.03, 1.594], [-0.07, 1.618]]);   // rounded chin guard
    if (ch == "d") {
        translate([0, 0.012, 1.581]) cylinder(r1 = 0.08, r2 = 0.074, h = 0.05, $fn = 8);
        intersection() { hs_l(hs_g(S, 0.004), 12, e, 0.012); hs_yex(-0.3, 0) offset(delta = 0.016) hs_visor2(st); }
    }
    if (ch == hs_ac(st)) hs_both() translate([V(st, 0.112, 0.106, 0.109, 0.101, 0.108, 0.111), 0.03, 1.685]) rotate([0, 90, 0]) cylinder(r1 = 0.046, r2 = 0.036, h = 0.022, $fn = st == "team" ? 6 : 8);
    if (ch == "t") { if (st == "proto") for (x = [-0.06, 0.06]) hs_stud([x, -0.122, 1.805], 0.011); else hs_both() hs_stud([0.045, -0.106, 1.625], 0.009); }
    if (ch == "g") intersection() { hs_l(hs_g(S, 0.009), 12, e, 0.012); hs_yex(-0.3, 0) hs_visor2(st); }
}

// ---- torso ----
function hs_ts(st) = let (cw = hs_cw(st), wa = hs_wa(st), hp = hs_hp(st), d = hs_d(st), cy = hs_cy(st))
    [[0, cy * 0.5, 0.875, hp * 1.35, d * 0.58], [0, cy * 0.6, 0.97, hp * 2, d * 0.78], [0, cy * 0.7, 1.05, (hp + wa) * 0.98, d * 0.76],
     [0, cy * 0.8, 1.14, wa * 2, d * 0.78], [0, cy, 1.27, cw * 1.72, d * 0.93], [0, cy, 1.41, cw * 2, d],
     [0, cy, 1.51, cw * 1.82, d * 0.9], [0, cy * 0.6, 1.585, cw * 0.98, d * 0.62]];

function hs_pec(st) = V(st,
    [[0.03, 1.3], [0.03, 1.5], [0.35, 1.555], [0.8, 1.545], [1.05, 1.47], [1.05, 1.34], [0.72, 1.275], [0.3, 1.265]],
    [[0.03, 1.33], [0.03, 1.52], [0.4, 1.555], [0.85, 1.52], [1.05, 1.42], [0.85, 1.3], [0.4, 1.28]],
    [[0.03, 1.27], [0.03, 1.48], [0.3, 1.55], [0.75, 1.535], [1.05, 1.44], [0.85, 1.33], [0.45, 1.29]],
    [[0.03, 1.36], [0.03, 1.53], [0.6, 1.56], [1.05, 1.49], [0.85, 1.36], [0.4, 1.32]],
    [[0.03, 1.3], [0.03, 1.49], [0.3, 1.55], [0.85, 1.55], [1.05, 1.42], [0.8, 1.29], [0.3, 1.27]],
    [[0.03, 1.29], [0.03, 1.545], [1.03, 1.545], [1.03, 1.29]]);

// Abdomen: 2-3 large overlapping plates, a different layout per suit.
module hs_abs(st, ch) {
    T = hs_ts(st); e = hs_e(st); w = hs_wa(st); c2 = hs_c2(st);
    if (st == "ember") {
        if (ch == c2) hs_pl(T, 0.014, 8, e) polygon(hs_xs([[-1.0, 1.285], [1.0, 1.285], [1.06, 1.17], [0.86, 1.09], [-0.86, 1.09], [-1.06, 1.17]], w));
        if (ch == "a") hs_pl(T, 0.026, 8, e) polygon(hs_xs([[-0.76, 1.145], [0.76, 1.145], [0.64, 1.05], [-0.64, 1.05]], w));
    } else if (st == "tide") {
        if (ch == c2) hs_pl(T, 0.012, 8, e) polygon(hs_xs([[-1.05, 1.27], [-0.5, 1.235], [0, 1.225], [0.5, 1.235], [1.05, 1.27], [0.92, 1.17], [0.45, 1.13], [0, 1.12], [-0.45, 1.13], [-0.92, 1.17]], w));
        if (ch == "a") {
            hs_pl(T, 0.022, 8, e) polygon(hs_xs([[-0.94, 1.2], [-0.45, 1.165], [0, 1.155], [0.45, 1.165], [0.94, 1.2], [0.8, 1.11], [0.4, 1.08], [0, 1.07], [-0.4, 1.08], [-0.8, 1.11]], w));
            hs_pl(T, 0.012, 8, e) polygon(hs_xs([[-0.82, 1.115], [0, 1.09], [0.82, 1.115], [0.62, 1.05], [0, 1.04], [-0.62, 1.05]], w));
        }
    } else if (st == "grove") {
        if (ch == c2) hs_both() hs_pl(T, 0.014, 8, e) polygon(hs_xs([[0.06, 1.275], [0.72, 1.27], [1.08, 1.19], [0.82, 1.1], [0.4, 1.06], [0.06, 1.12]], w));
        if (ch == "a") hs_pl(T, 0.024, 8, e) polygon(hs_xs([[0, 1.262], [0.34, 1.205], [0.46, 1.13], [0.28, 1.07], [0, 1.04], [-0.28, 1.07], [-0.46, 1.13], [-0.34, 1.205]], w));
    } else if (st == "spark") {
        if (ch == c2) hs_both() hs_pl(T, 0.012, 8, e) polygon(hs_xs([[0.3, 1.3], [1.08, 1.27], [1.02, 1.14], [0.68, 1.05], [0.3, 1.05]], w));
        if (ch == "a") hs_pl(T, 0.022, 8, e) polygon(hs_xs([[-0.42, 1.31], [0.42, 1.31], [0.46, 1.17], [0.26, 1.06], [0, 1.04], [-0.26, 1.06], [-0.46, 1.17]], w));
    } else if (st == "team") {
        if (ch == c2) hs_both() hs_pl(T, 0.012, 8, e) polygon(hs_hexp([w * 0.68, 1.16], 0.082));
        if (ch == "a") hs_pl(T, 0.024, 8, e) polygon(hs_hexp([0, 1.165], 0.108));
    } else {
        if (ch == c2) hs_pl(T, 0.012, 8, e) polygon(hs_xs([[-1.0, 1.28], [1.0, 1.28], [1.0, 1.17], [-1.0, 1.17]], w));
        if (ch == "a") hs_pl(T, 0.022, 8, e) polygon(hs_xs([[-0.9, 1.19], [0.9, 1.19], [0.82, 1.055], [-0.82, 1.055]], w));
    }
}

module hs_torso(st, ch) {
    T = hs_ts(st); e = hs_e(st); cw = hs_cw(st); cf = hs_cf(st); cy = hs_cy(st); d = hs_d(st); hp = hs_hp(st); wa = hs_wa(st);
    em = V(st, 1.45, 1.35, 1.38, 1.3, 1.38, 1.3);
    if (ch == "d") {
        hs_l(hs_g(T, -0.012), 8, e, 0.014);
        translate([0, 0.004, 1.54]) cylinder(r1 = 0.105, r2 = 0.082, h = 0.064, $fn = 8);   // top 4 mm over the collar tops (1.6)
        intersection() { hs_l(hs_g(T, 0.026), 8, e, 0.01); hs_yex(-0.5, -0.05) offset(delta = 0.016) translate([0, 1.405]) scale(em) emblem(st); }
    }
    if (ch == "a") {
        hs_both() hs_pl(T, 0.012, 8, e) polygon(hs_xs(hs_pec(st), cw));
        hs_both() intersection() { hs_l(hs_g(T, 0.004), 8, e, 0.012); hs_xex(cw * 0.62, 0.45) hs_rnd() polygon([[-0.3, 1.2], [0.28, 1.2], [0.28, 1.5], [-0.3, 1.5]]); }
        hs_pl(T, 0.01, 8, e) polygon(hs_xs([[-1.02, 0.975], [1.02, 0.975], [0.92, 0.915], [0.34, 0.862], [-0.34, 0.862], [-0.92, 0.915]], hp));   // pelvis
        hs_pl(T, 0.01, 8, e, 0, 0.5) polygon(hs_xs([[-1.02, 0.975], [1.02, 0.975], [0.82, 0.885], [-0.82, 0.885]], hp));
        hs_both() hs_pl(T, 0.012, 8, e, 0, 0.5) polygon(hs_xs([[0, 1.25], [0.72, 1.25], [0.94, 1.41], [0.72, 1.54], [0, 1.54]], cw));   // shoulder blades
        hs_pl(T, 0.006, 8, e, 0, 0.5) polygon(hs_xs([[-0.8, 1.06], [0.8, 1.06], [0.9, 1.285], [-0.9, 1.285]], wa));                       // lower back
        hs_abs(st, ch);
    } else if (ch == hs_c2(st)) hs_abs(st, ch);
    if (ch == hs_c2(st)) hs_pl(T, 0.014, 8, e, 0, 0.5) polygon(hs_xs([[-0.34, 1.28], [0.34, 1.28], [0.44, 1.42], [0.28, 1.52], [-0.28, 1.52], [-0.44, 1.42]], cw));   // back unit
    if (ch == hs_ac(st)) {
        hs_l([[0, cy * 0.7, 0.982, hp * 2 + 0.018, d * 0.82], [0, cy * 0.7, 1.05, (hp + wa) + 0.012, d * 0.8]], 8, e, 0.012);
        hs_both() hs_l([[cw * 0.42, 0.002, V(st, 1.53, 1.53, 1.53, 1.53, 1.53, 1.515), cw * 0.72, V(st, 0.19, 0.19, 0.19, 0.19, 0.19, 0.19)], [cw * 0.28, 0.002, 1.6, cw * 0.42, 0.13]], 8, 2.4, 0.012);
    }
    if (ch == "t") {
        hs_both() hs_stud([hp * 0.62, -d * 0.41 + cy * 0.7 - 0.004, 1.016], 0.014);
        if (st == "proto") for (p = [[0.2, 1.52], [0.2, 1.315], [-0.2, 1.52], [-0.2, 1.315], [0.1, 1.255], [-0.1, 1.255]]) hs_stud([p[0], -cf * 0.86, p[1]], 0.012);
    }
    if (ch == "g") {
        intersection() { hs_l(hs_g(T, 0.03), 8, e, 0.01); hs_yex(-0.5, -0.05) offset(delta = st == "ember" ? -0.016 : 0) translate([0, 1.405]) scale(em) emblem(st); }
        hs_l([[0, -d * 0.41 + cy * 0.7 + 0.006, 1.002, 0.09, 0.02], [0, -d * 0.41 + cy * 0.7 + 0.006, 1.03, 0.09, 0.02]], 8, 3, 0.004);
    }
}

// ---- arms (modeled on +X, mirrored for the left) ----
function hs_px(st) = V(st, 0.34, 0.33, 0.335, 0.3, 0.335, 0.33);
function hs_pw(st) = V(st, 0.29, 0.262, 0.27, 0.22, 0.27, 0.28);
function hs_pd(st) = V(st, 0.31, 0.27, 0.28, 0.225, 0.275, 0.29);
function hs_pt(st) = V(st, 1.6, 1.565, 1.555, 1.535, 1.56, 1.55);
function hs_sx(st) = V(st, 0.325, 0.325, 0.325, 0.3, 0.32, 0.325);
function hs_ex(st) = V(st, 0.37, 0.368, 0.37, 0.345, 0.365, 0.368);
function hs_fx(st) = V(st, 0.392, 0.392, 0.395, 0.37, 0.39, 0.392);
function hs_ua(st) = V(st, 0.19, 0.16, 0.17, 0.125, 0.165, 0.17);
function hs_fa(st) = V(st, 0.205, 0.175, 0.18, 0.135, 0.175, 0.19);
function hs_fw(st) = V(st, 0.15, 0.13, 0.135, 0.105, 0.135, 0.145);

function hs_paul(st) = let (p = hs_px(st), w = hs_pw(st), d = hs_pd(st), t = hs_pt(st))
    [[p + 0.008, 0, 1.385, w * 0.86, d * 0.86], [p, 0, 1.44, w * 0.98, d * 0.98], [p, 0, 1.485, w, d], [p - 0.004, 0, t - 0.035, w * 0.84, d * 0.84], [p - 0.01, 0, t, w * 0.48, d * 0.5]];
function hs_upper(st) = let (s = hs_sx(st), x = hs_ex(st), a = hs_ua(st))
    [[x, 0, 1.12, a * 0.8, a * 0.84], [(s + x) / 2, 0, 1.27, a, a * 1.04], [s, 0, 1.43, a * 0.92, a * 0.96]];
function hs_fore(st) = let (x = hs_ex(st), f = hs_fx(st), a = hs_fa(st))
    [[f, -0.004, 0.925, a * 0.86, a * 0.9], [f - 0.008, -0.004, 1.0, a, a * 1.02], [(x + f) / 2, -0.003, 1.095, a * 0.92, a * 0.96], [x, 0, 1.175, a * 0.72, a * 0.76]];
function hs_fist(st) = let (f = hs_fx(st), w = hs_fw(st))
    [[f, -0.006, 0.785, w * 0.84, w * 0.94], [f, -0.006, 0.83, w, w * 1.08], [f, -0.006, 0.895, w, w * 1.05], [f, -0.006, 0.935, w * 0.84, w * 0.9]];

module hs_arm(st, ch) {
    e = hs_e(st); p = hs_px(st); w = hs_pw(st); d = hs_pd(st); t = hs_pt(st); F = hs_fore(st); U = hs_upper(st); Q = hs_paul(st);
    f = hs_fx(st); x = hs_ex(st); fa = hs_fa(st); fw = hs_fw(st); ua = hs_ua(st); c2 = hs_c2(st);
    if (ch == "d") {
        hs_l(hs_g(U, -0.012), 8, e);
        hs_l(hs_g(F, -0.016), 8, e);
        hs_l([[p + 0.012, 0, 1.33, w * 0.72, d * 0.72], [p, 0, 1.47, w * 0.86, d * 0.86]], 12, e);
    }
    if (ch == "a") {
        hs_l(Q, 12, e, 0.018);
        hs_l([[p + 0.018, 0, 1.325, w * 0.76, d * 0.76], [p + 0.012, 0, 1.392, w * 0.92, d * 0.92]], 12, e, 0.016);       // lower lame
        hs_l(F, 8, e, 0.016);
        hs_l(hs_fist(st), 8, max(e, 2.6), 0.016);
        hs_blob([f - fw * 0.56, -fw * 0.42, 0.862, 0.026, 0.036, 0.04], 8);                                             // thumb
        hs_pl(U, 0.006, 8, e, -0.4, 0.4) polygon([[x - ua * 0.12, 1.17], [x + ua * 0.72, 1.17], [p + ua * 0.72, 1.39], [p - ua * 0.1, 1.39]]);  // outer upper-arm plate
    }
    if (ch == c2) {
        hs_pl(F, 0.009, 8, e) polygon([[f - fa * 0.46, 0.965], [f + fa * 0.42, 0.965], [x + fa * 0.46, 1.1], [x + fa * 0.2, 1.15], [x - fa * 0.3, 1.15], [x - fa * 0.46, 1.08]]);
        hs_l([[x, 0, 1.105, fa * 0.74, fa * 0.78], [x - 0.004, 0, 1.15, ua * 0.97, ua * 1.01], [x - 0.012, 0, 1.2, ua * 0.76, ua * 0.8]], 8, e, 0.012);   // elbow
    }
    if (ch == hs_ac(st)) {
        hs_l([[f, -0.004, 0.91, fa * 0.92, fa * 0.96], [f - 0.002, -0.004, 0.955, fa * 0.97, fa * 1.02]], 8, e, 0.012);   // gauntlet cuff
        hs_l([[p + 0.004, 0, 1.378, w * 0.93, d * 0.93], [p + 0.002, 0, 1.408, w * 0.98, d * 0.98]], 12, e, 0.01);        // shoulder rim
    }
    // a different shoulder and forearm language per suit
    if (st == "ember") {
        if (ch == "d") hs_pl(Q, 0.006, 12, e) polygon([[p - w * 0.36, 1.43], [p + w * 0.36, 1.43], [p + w * 0.26, t - 0.012], [p - w * 0.26, t - 0.012]]);
        if (ch == "a") { hs_chain([[p - 0.055, -0.012, t - 0.012, 0.038, 0.058, 0.03], [p - 0.04, 0.0, t + 0.0, 0.03, 0.044, 0.018]]); hs_chain([[p + 0.05, 0.0, t - 0.026, 0.035, 0.052, 0.026], [p + 0.062, 0.0, t - 0.012, 0.026, 0.038, 0.016]]); }
        if (ch == "d") hull() for (a = [-1, 1]) hs_blob([f + a * fw * 0.3, -fw * 0.54 - 0.006, 0.862, fw * 0.18, 0.02, 0.032], 8);
    } else if (st == "tide") {
        if (ch == "t") hs_pl(Q, 0.006, 12, e) polygon([[p - w * 0.42, 1.455], [p, 1.5], [p + w * 0.42, 1.455], [p + w * 0.28, 1.52], [p, 1.545], [p - w * 0.28, 1.52]]);
        if (ch == "a") hs_chain([[f + fa * 0.44, 0.03, 0.985, 0.014, 0.04, 0.036], [x + fa * 0.5, 0.075, 1.07, 0.012, 0.028, 0.034]]);
    } else if (st == "grove") {
        if (ch == "d") for (i = [0, 1]) hs_pl(Q, 0.005 + i * 0.008, 12, e) polygon([[p - w * (0.42 - i * 0.1), 1.43 + i * 0.03], [p + w * (0.42 - i * 0.1), 1.43 + i * 0.03], [p + w * (0.28 - i * 0.08), 1.51 + i * 0.012], [p, 1.548], [p - w * (0.28 - i * 0.08), 1.51 + i * 0.012]]);
        if (ch == "a") hs_pl(F, 0.02, 8, e) polygon([[f, 0.965], [f + fa * 0.26, 1.02], [x + fa * 0.26, 1.09], [x, 1.14], [x - fa * 0.26, 1.09], [f - fa * 0.26, 1.02]]);
    } else if (st == "spark") {
        if (ch == "d") hs_pl(Q, 0.006, 12, e) polygon([[p - w * 0.4, 1.43], [p + w * 0.42, 1.43], [p + w * 0.12, t - 0.016], [p - w * 0.26, t - 0.016]]);
    } else if (st == "team") {
        if (ch == "d") hs_pl(Q, 0.006, 12, e) polygon(hs_hexp([p, 1.485], 0.066));
        if (ch == "a") hs_pl(F, 0.02, 8, e) polygon(hs_hexp([(x + f) / 2, 1.055], 0.048));
    } else {
        if (ch == "d") hs_pl(Q, 0.006, 12, e) polygon([[p - w * 0.38, 1.435], [p + w * 0.38, 1.435], [p + w * 0.38, 1.525], [p - w * 0.38, 1.525]]);
        if (ch == "t") for (a = [-1, 1]) for (z = [1.45, 1.51]) hs_stud([p + a * w * 0.31, -d * 0.42, z], 0.01);
    }
    if (ch == "t") hs_stud([f, -fw * 0.54 - 0.004, 0.91], 0.01);
    if (ch == "g") intersection() { hs_l(hs_g(F, 0.031), 8, e, 0.01); hs_yex(-0.4, -0.02) translate([(x + f) / 2, 1.05]) scale(0.58) emblem(st); }
}

// ---- legs (modeled on +X, mirrored) ----
function hs_lx(st) = V(st, 0.15, 0.135, 0.14, 0.125, 0.14, 0.15);
function hs_tw(st) = V(st, 0.25, 0.215, 0.225, 0.185, 0.225, 0.235);
function hs_sw(st) = V(st, 0.235, 0.2, 0.21, 0.165, 0.21, 0.225);
function hs_bw(st) = V(st, 0.2, 0.175, 0.18, 0.15, 0.18, 0.195);
function hs_ty(st) = V(st, -0.27, -0.25, -0.25, -0.235, -0.25, -0.265);
function hs_thigh(st) = let (x = hs_lx(st), w = hs_tw(st))
    [[x, -0.004, 0.545, w * 0.68, w * 0.76], [x, -0.006, 0.68, w * 0.92, w], [x, -0.002, 0.84, w, w * 1.04], [x * 0.92, 0, 0.958, w * 0.88, w * 0.9]];   // top 17 mm under the pelvis plate top (0.975) and 6 mm under its bevel step: no shared plane
function hs_shin(st) = let (x = hs_lx(st), w = hs_sw(st))
    [[x, -0.012, 0.125, w * 0.68, w * 0.8], [x, -0.016, 0.25, w * 0.92, w * 1.04], [x, -0.016, 0.37, w, w * 1.08], [x, -0.012, 0.5, w * 0.8, w * 0.86]];
function hs_knee(st) = let (x = hs_lx(st), k = hs_tw(st) * 0.82)
    [[x, -0.026, 0.45, k * 0.86, k * 0.82], [x, -0.03, 0.525, k, k * 0.92], [x, -0.026, 0.615, k * 0.84, k * 0.76]];

module hs_boot(st) {
    x = hs_lx(st); w = hs_bw(st); ty = hs_ty(st);
    intersection() {
        hull() {
            hs_blob([x, ty + 0.085, 0.052, w * 0.48, 0.085, 0.052], 12);
            hs_blob([x, 0.052, 0.07, w * 0.47, 0.07, 0.07], 12);
            hs_blob([x, -0.01, 0.17, w * 0.42, 0.09, 0.05], 12);
        }
        translate([-1, -1, 0.02]) cube([2, 2, 1]);
    }
}
module hs_leg(st, ch) {
    e = hs_e(st); x = hs_lx(st); tw = hs_tw(st); sw = hs_sw(st); bw = hs_bw(st); ty = hs_ty(st); c2 = hs_c2(st);
    H = hs_thigh(st); N = hs_shin(st); K = hs_knee(st);
    if (ch == "d") {
        hs_l(hs_g(H, -0.012), 8, e);
        hs_l(hs_g(N, -0.012), 8, e);
        hs_l([[x, -0.004, 0.42, sw * 0.68, sw * 0.72], [x, -0.004, 0.66, tw * 0.66, tw * 0.7]], 8, e);    // knee joint (top inside the thigh ring, no shared skin)
        hs_l([[x, (ty + 0.125) / 2, 0, bw + 0.012, 0.125 - ty], [x, (ty + 0.125) / 2, 0.042, bw + 0.012, 0.125 - ty]], 12, 3, 0.012);  // sole
    }
    if (ch == "a") {
        hs_l(H, 8, e, 0.014);
        hs_l(N, 8, e, 0.014);
        hs_boot(st);
        hs_l(K, 8, e, 0.014);
        hs_pl(K, 0.012, 8, e, -0.4, -0.01) polygon([[x - tw * 0.22, 0.47], [x + tw * 0.22, 0.47], [x + tw * 0.3, 0.53], [x + tw * 0.21, 0.6], [x - tw * 0.21, 0.6], [x - tw * 0.3, 0.53]]);
    }
    // second-color thigh and shin plates, a different cut per suit
    if (ch == c2) {
        if (st == "ember") { hs_pl(H, 0.009, 8, e) polygon([[x - tw * 0.32, 0.63], [x + tw * 0.32, 0.63], [x + tw * 0.4, 0.78], [x + tw * 0.34, 0.91], [x - tw * 0.34, 0.91], [x - tw * 0.4, 0.78]]); hs_pl(N, 0.009, 8, e) polygon([[x - sw * 0.3, 0.17], [x + sw * 0.3, 0.17], [x + sw * 0.4, 0.33], [x + sw * 0.3, 0.44], [x - sw * 0.3, 0.44], [x - sw * 0.4, 0.33]]); }
        else if (st == "tide") { hs_pl(H, 0.009, 8, e, -0.5, 0.5) polygon([[x - tw * 0.1, 0.61], [x + tw * 0.62, 0.68], [x + tw * 0.62, 0.86], [x + tw * 0.1, 0.92], [x - tw * 0.28, 0.82]]); hs_pl(N, 0.009, 8, e, -0.5, 0.5) polygon([[x - sw * 0.08, 0.15], [x + sw * 0.62, 0.25], [x + sw * 0.62, 0.42], [x + sw * 0.1, 0.46], [x - sw * 0.28, 0.32]]); }
        else if (st == "grove") { for (i = [0, 1]) hs_pl(H, 0.008 + i * 0.008, 8, e) polygon([[x, 0.625 + i * 0.09], [x + tw * 0.4, 0.69 + i * 0.09], [x + tw * 0.3, 0.8 + i * 0.07], [x, 0.87 + i * 0.05], [x - tw * 0.3, 0.8 + i * 0.07], [x - tw * 0.4, 0.69 + i * 0.09]]); hs_pl(N, 0.009, 8, e) polygon([[x, 0.15], [x + sw * 0.42, 0.25], [x + sw * 0.36, 0.38], [x, 0.455], [x - sw * 0.36, 0.38], [x - sw * 0.42, 0.25]]); }
        else if (st == "spark") { hs_pl(H, 0.009, 8, e, -0.5, 0.5) polygon([[x + tw * 0.02, 0.61], [x + tw * 0.62, 0.66], [x + tw * 0.62, 0.92], [x + tw * 0.14, 0.92]]); hs_pl(N, 0.009, 8, e, -0.5, 0.5) polygon([[x + sw * 0.0, 0.14], [x + sw * 0.62, 0.2], [x + sw * 0.62, 0.45], [x + sw * 0.14, 0.46]]); }
        else if (st == "team") { hs_pl(H, 0.009, 8, e) polygon(hs_hexp([x, 0.77], tw * 0.42)); hs_pl(N, 0.009, 8, e) polygon(hs_hexp([x, 0.31], sw * 0.44)); }
        else { hs_pl(H, 0.009, 8, e) polygon([[x - tw * 0.36, 0.65], [x + tw * 0.36, 0.65], [x + tw * 0.36, 0.9], [x - tw * 0.36, 0.9]]); hs_pl(N, 0.009, 8, e) polygon([[x - sw * 0.34, 0.18], [x + sw * 0.34, 0.18], [x + sw * 0.34, 0.44], [x - sw * 0.34, 0.44]]); }
        if (st != "spark" && st != "tide") hs_pl(N, 0.009, 8, e, 0.01, 0.4, 0) polygon([[x - sw * 0.28, 0.2], [x + sw * 0.28, 0.2], [x + sw * 0.36, 0.34], [x + sw * 0.26, 0.46], [x - sw * 0.26, 0.46], [x - sw * 0.36, 0.34]]);   // calf plate
    }
    if (ch == hs_ac(st)) hs_l([[x, -0.012, 0.142, sw * 0.76, sw * 0.88], [x, -0.012, 0.19, sw * 0.82, sw * 0.96]], 8, e, 0.016);   // ankle cuff
    if (ch == "t") {
        if (st == "proto") for (a = [-1, 1]) for (z = [0.2, 0.42]) hs_stud([x + a * sw * 0.32, -sw * 0.44 - 0.016, z], 0.01);
        else hs_stud([x, -0.03 - tw * 0.33 - 0.006, 0.572], 0.01);
    }
    if (ch == "g") hs_l([[x, ty + 0.014, 0.05, bw * 0.5, 0.03], [x, ty + 0.014, 0.078, bw * 0.5, 0.03]], 8, 3, 0.003);
}

// ---- the suit ----
module hs_channel(style, ch, piece) {
    pc("helmet", piece) hs_helmet(style, ch);
    pc("torso", piece) hs_torso(style, ch);
    for (sx = [-1, 1]) {
        pc(armName(sx), piece) hs_side(sx) hs_arm(style, ch);
        pc("legs", piece) hs_side(sx) hs_leg(style, ch);
    }
}
module hero_suit(style, paint, trim, glow, piece = "all") {
    P(paint) hs_channel(style, "a", piece);
    P("suitDark") hs_channel(style, "d", piece);
    P(trim) hs_channel(style, "t", piece);
    P(glow) hs_channel(style, "g", piece);
}
