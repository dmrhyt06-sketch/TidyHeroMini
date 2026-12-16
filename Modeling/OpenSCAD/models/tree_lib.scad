// tree_lib - shared shapes of the hall trees (hall_tree_*). Not a model itself (not in models.json).
// Style (matches the armory restyle): chunky stylised low poly, 3 leaf values per tree
//   leafDark = shaded under-clumps, plant = mid leaves, leafLight = sunny top leaves,
//   wood = bark, stoneDark = plum soil, planters in stoneLight / paintTeam / stoneDark with gold bands.
// Comic pipeline: round things use 10-12 sides (30-36 degrees between facets, under the ink crease threshold,
// never 8 sides = 45 degrees). Leaves are >= 12 cm, folded <= 20 degrees per half, so ink lands on the real
// steps between leaf layers and the silhouette, not on every facet.
include <../lib/rounded.scad>

// Leaf parts that rounded.scad does not know yet (preview colors; Unity maps them in GearMaterial).
module PT(n) {
    extra = [["leafDark", [0.26, 0.53, 0.36]], ["leafLight", [0.58, 0.77, 0.36]], ["bark", [0.47, 0.33, 0.26]]];
    i = search([n], extra)[0];
    if (is_num(i)) { if (part == n || part == "all") color(extra[i][1]) children(); }
    else P(n) children();
}

// Deterministic pseudo random in [0,1) from an integer seed.
function rnd(s) = let(x = sin(s * 127.1 + 311.7) * 43758.5453) x - floor(x);

// Leaf: a flat 6-point outline (base at the origin, tip at +Y, length L, width W) whose sides droop by
// `fold`, closed by a shallow ridge T above and a belly below (two fans: 12 triangles). The halves meet at
// well under 30 degrees, so the ink pass sees one plate, not a gem.
module leaf(L, W, T = 0.016, fold = 0.022) {
    o = [[0, 0], [W * 0.5, L * 0.34], [W * 0.32, L * 0.72], [0, L], [-W * 0.32, L * 0.72], [-W * 0.5, L * 0.34]];
    n = len(o);
    pts = concat([for (p = o) [p[0], p[1], -fold * abs(p[0]) / (W * 0.5)]], [[0, L * 0.45, T], [0, L * 0.45, -T * 0.4 - fold * 0.5]]);
    faces = concat([for (i = [0 : n - 1]) [n, (i + 1) % n, i]], [for (i = [0 : n - 1]) [n + 1, i, (i + 1) % n]]);
    polyhedron(pts, faces);
}
// Same leaf but with its long axis along direction angle th (degrees, in the XZ plane, from +X toward +Z),
// width along Y, top facing th + 90. Use inside rotate([0, 0, azimuth]).
module leaf_xz(th, L, W) rotate([0, -th, 0]) rotate([0, 0, -90]) leaf(L, W);

// Faceted ellipsoid (12 sides: 30 degrees between facets).
module blob(r, fn = 12) scale(r) sphere(1, $fn = fn);

// One leaf clump: a faceted core with rings of leaf shingles lying on it like roof tiles, tips pointing
// down/out so the silhouette is serrated. rings = [[elevation, count, lift, part], ...]
module clump(c, r, rings, L = 0.2, W = 0.13, seed = 1, core = "leafDark") {
    translate(c) {
        PT(core) blob(r * 0.86, 10);
        for (ri = [0 : len(rings) - 1]) let(g = rings[ri], e = g[0], n = g[1], lift = g[2])
            PT(g[3]) for (k = [0 : n - 1]) let(
                j = rnd(seed * 31 + ri * 7 + k),
                a = 360 * k / n + (ri % 2) * 180 / n + (j - 0.5) * 18,
                ee = e + (rnd(seed * 17 + k * 3 + ri) - 0.5) * 10,
                p = [r[0] * cos(ee) * cos(a), r[1] * cos(ee) * sin(a), r[2] * sin(ee)] * 0.9,
                s = 0.85 + 0.3 * rnd(seed * 5 + k + ri * 11))
                translate(p) rotate([0, 0, a]) leaf_xz(ee - 90 + lift, L * s, W * s);
    }
}

// Standard 3-value clump: dark lower ring, mid side ring, light top rosette.
module clump3(c, r, seed = 1, L = 0.2, W = 0.13, n = 9, core = "plant") {
    clump(c, r, [[-28, n, 22, "leafDark"], [6, n, 17, "plant"], [38, n - 1, 13, "leafLight"], [68, 4, 10, "leafLight"]], L, W, seed, core);
}

// Tapered limb through points with radii (10 sides, hull of balls).
module limb(pts, rs, part = "wood") PT(part)
    for (i = [0 : len(pts) - 2]) hull() {
        translate(pts[i]) sphere(rs[i], $fn = 10);
        translate(pts[i + 1]) sphere(rs[i + 1], $fn = 10);
    }

// Ring of `n` sides with a two-facet chamfer (30 degree steps) top and bottom: radius r, z 0..h, chamfer k.
module ring_body(r, h, k = 0.03, n = 12, r2 = undef) {
    rt = r2 == undef ? r : r2;
    hull() {
        for (t = [0, 30, 60, 90]) {
            p = k * (1 - cos(t)); q = k * (1 - sin(t));
            translate([0, 0, q]) rotate(180 / n) cylinder(r1 = r - p, r2 = r - p, h = 0.0005, $fn = n);
            translate([0, 0, h - q - 0.0005]) rotate(180 / n) cylinder(r = rt - p, h = 0.0005, $fn = n);
        }
    }
}

// Planter: 12-sided tapered body, chamfered rim lip, a band, a set-in foot band, plum soil with pebbles.
// r0 = foot radius, r1 = top radius, h = rim top. Returns soil top at h - 0.05.
module planter(r0, r1, h, body = "stoneLight", band = "gold", foot = "stoneDark", n = 12, seed = 3, pebbles = 4) {
    lip = 0.07;
    PT(foot) ring_body(r0 - 0.015, 0.07, 0.015, n);
    PT(body) translate([0, 0, 0.06]) ring_body(r0, h - lip - 0.06, 0.02, n, r1 - 0.02);
    PT(body) difference() {
        translate([0, 0, h - lip]) ring_body(r1 + 0.035, lip, 0.022, n);
        translate([0, 0, h - lip - 0.01]) rotate(180 / n) cylinder(r = r1 - 0.04, h = lip + 0.02, $fn = n);
    }
    // band: a proud ring a third of the way down
    bz = h - lip - (h - lip) * 0.3;
    PT(band) translate([0, 0, bz]) ring_body(r0 + (r1 - r0) * (bz / h) + 0.018, 0.05, 0.012, n);
    // lower band at the foot
    PT(band) translate([0, 0, 0.1]) ring_body(r0 + (r1 - r0) * (0.1 / h) + 0.014, 0.035, 0.01, n);
    // soil (plum) slightly below the rim, with a few chunky pebbles
    PT("stoneDark") translate([0, 0, h - lip - 0.005]) rotate(180 / n) cylinder(r = r1 - 0.035, h = lip - 0.04, $fn = n);
    PT("stoneLight") for (k = [0 : pebbles - 1]) let(a = k * 360 / pebbles + rnd(seed + k) * 40, rr = (r1 - 0.1) * (0.45 + 0.5 * rnd(seed * 3 + k)))
        translate([rr * cos(a), rr * sin(a), h - 0.045]) scale([1, 0.8, 0.5]) sphere(0.035 + 0.015 * rnd(k + seed), $fn = 10);
}
