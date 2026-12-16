// Family: energy_crystal - faceted ENERGY CRYSTALS (lab, Tech), back after the Tesla-coil detour (owner: "kristaller
// daha iyiydi"). Units: meters. Z up, front = -Y, origin = bottom-center.
// The pre-coil crystals (pointed shards on hex steel plinths, a sphere-cut gem) restyled a size up and richer, so they
// hold their own next to the new lab objects. Family look: one wide two-tier hex plinth (flat to the front, hero-trim
// band between the tiers, a tiny glowing "power gem" bodyCore set in its front face) under every cut, crystals in the
// owner colour (bodyGlow, self-lit below the bloom threshold). Only bodyCore may bloom. Each variant is a different cut,
// sizes step down biggest first (fixtures.json groups [0, 2, 1, 3, 4], tallest on the back step):
//   v0 Spire Crystal   0.39 (g0): tall spire + 4 side shards in a clawed collar
//   v2 Twin Crystal    0.32 (g1): two double-terminated crystals floating in a V over a core emitter, four claws
//   v1 Crystal Cluster 0.29 (g2): main + 5 shards fanning out of a faceted stone in a trim cradle (stone = its plinth)
//   v3 Crown Crystal   0.25 (g3): a short spire in a ring of six splayed shards inside a pointed trim crown
//   v4 Cut Gem         0.21 (g4): brilliant-cut gem point-down in four prongs on a collared stem
// (A split-geode cut was tried for v3: its upright oval read as a creature jar in the silhouette test, 0.87.)
// Edges are two-facet chamfers (60 + 30 deg), never one 45 deg bevel; parts overlap >= 0.5 mm, never share a face.
// Parts (<= 4): bodyGlow (crystals), bodyCore (tiny glowing gem / emitter), trim (band, collars, claws, prongs, crown,
//               cradle), steel (plinth, stem) or stoneGrey (v1 stone).
include <../../lib/rounded.scad>
part = "all";
v = 0;

module PC(n, col) if (part == n || part == "all") color(col) children();   // bodyCore is not in rounded.scad's list
CORE = [1.0, 0.75, 0.55];

// ---- helpers ----
// hex prism with chamfered vertical edges (12-gon: 6 wide faces at 30 + 60 i deg, 6 narrow chamfers), z 0..h
module ec_prism(r, h) intersection() {
    cylinder(r = r, h = h, $fn = 6);
    rotate(30) cylinder(r = r * 1.04, h = h, $fn = 6);
}
// crystal shard standing on z = 0: narrower foot, chamfered prism, faceted tip offset by off
module ec_shard(r, h, tip, off = [0, 0], rot = 0) hull() {
    rotate(rot) ec_prism(r * 0.86, 0.002);
    rotate(rot) translate([0, 0, h * 0.12]) ec_prism(r, h * 0.88);
    rotate(rot + 30) translate([off[0] * 0.5, off[1] * 0.5, h + tip * 0.45]) cylinder(r = r * 0.42, h = 0.0015, $fn = 6);
    translate([off[0], off[1], h + tip - 0.001]) cylinder(r = 0.0012, h = 0.001, $fn = 4);
}
// double-terminated crystal centered on z = 0
module ec_bipyr(r, h, tip, off = [0, 0]) hull() {
    translate([0, 0, -h / 2]) ec_prism(r, h);
    for (s = [-1, 1]) {
        rotate(30) translate([s * off[0] * 0.5, s * off[1] * 0.5, s * (h / 2 + tip * 0.45)]) cylinder(r = r * 0.42, h = 0.0015, center = true, $fn = 6);
        translate([s * off[0], s * off[1], s * (h / 2 + tip)]) cylinder(r = 0.0012, h = 0.001, center = true, $fn = 4);
    }
}
// leaning shard: foot at polar (a, d) on height z0, tilted outward by t degrees
module ec_lean(a, d, z0, t, r, h, tip, rot = 0) rotate(a) translate([d, 0, z0]) rotate([0, t, 0]) ec_shard(r, h, tip, [0.002, 0.001], rot);
// rounded hexagon, circumradius r, corners at 0 + 60 i deg (a flat faces the front, -Y)
module ec_hexf(r) offset(r = 0.003, $fn = 8) circle(r = r - 0.0035, $fn = 6);
// hex tier, circumradius r, height h: two-facet foot (3.5 mm) and two-facet top chamfer c (60 then 30 deg)
module ec_tier(r, h, c) hull() {
    linear_extrude(0.001) ec_hexf(r - 0.0035);
    translate([0, 0, 0.0013]) linear_extrude(0.001) ec_hexf(r - 0.0013);
    translate([0, 0, 0.0035]) linear_extrude(h - c - 0.0035) ec_hexf(r);
    translate([0, 0, h - 0.366 * c - 0.001]) linear_extrude(0.001) ec_hexf(r - 0.366 * c);
    translate([0, 0, h - 0.001]) linear_extrude(0.001) ec_hexf(r - c);
}
// hex band (solid), circumradius r, height h, both edges two-facet chamfered by c
module ec_band(r, h, c) hull() {
    linear_extrude(0.001) ec_hexf(r - c);
    translate([0, 0, 0.366 * c]) linear_extrude(0.001) ec_hexf(r - 0.366 * c);
    translate([0, 0, c]) linear_extrude(h - 2 * c) ec_hexf(r);
    translate([0, 0, h - 0.366 * c - 0.001]) linear_extrude(0.001) ec_hexf(r - 0.366 * c);
    translate([0, 0, h - 0.001]) linear_extrude(0.001) ec_hexf(r - c);
}
// chain of rounded segments through points [x, y, z, radius]
module ec_chain(pts, fn = 8) for (i = [0 : len(pts) - 2]) hull() {
    translate([pts[i][0], pts[i][1], pts[i][2]]) sphere(r = pts[i][3], $fn = fn);
    translate([pts[i + 1][0], pts[i + 1][1], pts[i + 1][2]]) sphere(r = pts[i + 1][3], $fn = fn);
}
// small hex cabochon set into a vertical face, pointing out along -Y from y0 (1 mm inside the face)
module ec_cab(y0, z, r) translate([0, y0 + 0.001, z]) rotate([90, 0, 0]) hull() {
    cylinder(r = r, h = 0.002, $fn = 6);
    translate([0, 0, 0.0045]) cylinder(r = r * 0.6, h = 0.001, $fn = 6);
}

// The family plinth: lower hex tier (0.168 wide, 0.146 deep), hero-trim band, upper tier; top at PT.
PR = 0.084; PU = 0.062; PT = 0.0595;
module ec_plinth() {
    P("steel") {
        ec_tier(PR, 0.030, 0.010);
        translate([0, 0, 0.0375]) ec_tier(PU, 0.022, 0.007);
    }
    P("trim") translate([0, 0, 0.0295]) ec_band(0.070, 0.0085, 0.0025);
    PC("bodyCore", CORE) ec_cab(-((PU - 0.0035) * cos(30) + 0.003), 0.0465, 0.0072);   // power gem in the upper tier's front
}

// ---- 0 Spire Crystal (0.39, g0) ----
module crystal0() {
    ec_plinth();
    P("trim") {
        translate([0, 0, PT - 0.001]) ec_band(0.049, 0.024, 0.006);                   // collar
        for (a = [90, 210, 330]) rotate(a) {                                           // claws up the spire's wide faces
            hull() {
                translate([0.0350, 0, PT + 0.020]) cube([0.0120, 0.0190, 0.004], center = true);
                translate([0.0330, 0, PT + 0.064]) rotate([0, -5, 0]) scale([0.62, 1, 1]) cylinder(r = 0.0082, h = 0.012, $fn = 10);
            }
            translate([0.0318, 0, PT + 0.0805]) scale([0.68, 1, 0.8]) sphere(r = 0.0086, $fn = 10);
        }
    }
    P("bodyGlow") translate([0, 0, PT - 0.003]) {
        ec_shard(0.0340, 0.232, 0.100, [0.004, -0.003], 0);
        ec_lean(150, 0.030, 0.006, 18, 0.0185, 0.105, 0.050, 12);
        ec_lean(30, 0.031, 0.008, 24, 0.0150, 0.075, 0.040, 25);
        ec_lean(255, 0.032, 0.008, 28, 0.0130, 0.052, 0.032, 8);
        ec_lean(290, 0.034, 0.010, 38, 0.0100, 0.034, 0.024, 40);
    }
}

// ---- 2 Twin Crystal (0.32, g1): two double-terminated crystals floating in a V over a core emitter ----
module crystal2() {
    ec_plinth();
    P("trim") for (a = [45, 135, 225, 315]) rotate(a) {                                 // four claws, foot on the band
        hull() { translate([0.058, 0, 0.034]) cube([0.012, 0.012, 0.004], center = true);
                 translate([0.059, 0, 0.042]) sphere(r = 0.0062, $fn = 8); }
        ec_chain([[0.059, 0, 0.042, 0.0072], [0.072, 0, 0.112, 0.0068], [0.068, 0, 0.190, 0.0062],
                  [0.054, 0, 0.238, 0.0056], [0.046, 0, 0.248, 0.0060]], 8);           // curls in at the crystals' waist
    }
    P("bodyGlow") for (s = [-1, 1]) translate([s * 0.024, 0, 0.214]) rotate([0, s * 17, 0]) rotate(30 + s * 8)
        ec_bipyr(s < 0 ? 0.0270 : 0.0245, s < 0 ? 0.094 : 0.082, s < 0 ? 0.050 : 0.044, [0.002, 0.002]);
    PC("bodyCore", CORE) translate([0, 0, PT - 0.001]) scale([1, 1, 0.62]) sphere(r = 0.0150, $fn = 12);   // emitter
}

// ---- 1 Crystal Cluster (0.29, g2): crystals fanning out of a faceted stone (the plinth) in a trim cradle ----
ROCK = [[0, 0, 0.008], [0.068, 0.010, 0.012], [0.050, 0.052, 0.014], [-0.008, 0.064, 0.012], [-0.058, 0.040, 0.014],
        [-0.070, -0.006, 0.012], [-0.040, -0.056, 0.013], [0.012, -0.062, 0.012], [0.056, -0.038, 0.014],
        [0.040, 0.024, 0.046], [-0.010, 0.042, 0.050], [-0.040, 0.008, 0.048], [-0.016, -0.034, 0.052],
        [0.030, -0.020, 0.054], [0.005, 0.002, 0.060], [0.060, -0.006, 0.032], [-0.052, -0.032, 0.034], [0.018, 0.056, 0.034]];
module crystal1() {
    P("stoneGrey") hull() for (p = ROCK) translate(p) sphere(r = 0.0068, $fn = 6);
    P("trim") difference() {                                                            // hex cradle ring the stone sits in
        ec_band(PR, 0.020, 0.005);
        translate([0, 0, 0.004]) linear_extrude(0.03) ec_hexf(PR - 0.012);
    }
    P("bodyGlow") {
        translate([0.002, 0, 0.048]) ec_shard(0.0255, 0.162, 0.082, [0.003, -0.002], 8);
        ec_lean(250, 0.024, 0.042, 30, 0.0175, 0.070, 0.042, 15);
        ec_lean(320, 0.026, 0.044, 40, 0.0140, 0.052, 0.032, 40);
        ec_lean(35, 0.024, 0.048, 26, 0.0165, 0.084, 0.040, 5);
        ec_lean(130, 0.024, 0.048, 34, 0.0145, 0.062, 0.034, 25);
        ec_lean(195, 0.028, 0.040, 46, 0.0115, 0.044, 0.026, 10);
    }
    PC("bodyCore", CORE) for (c = [[0.054, -0.034, 0.032, 0.0062], [-0.048, -0.040, 0.030, 0.0055], [-0.058, 0.024, 0.030, 0.0052]])
        translate([c[0], c[1], c[2]]) rotate([20, 30, c[0] * 900]) scale([1, 1, 0.75]) sphere(r = c[3], $fn = 6);   // energy chips
}

// ---- 3 Crown Crystal (0.25, g3): short spire, a ring of six splayed shards, a pointed trim crown ----
module crystal3() {
    ec_plinth();
    P("bodyGlow") translate([0, 0, PT - 0.003]) {
        ec_shard(0.0280, 0.118, 0.070, [0.002, -0.003], 0);
        for (i = [0 : 5]) ec_lean(i * 60 + 30, 0.034, 0.002, 30 + (i % 2) * 8, 0.0135 + (i % 2) * 0.002,
                                  0.040 + (i % 2) * 0.016, 0.028 + (i % 3) * 0.004, i * 7);
    }
    P("trim") translate([0, 0, PT - 0.001]) {
        difference() { ec_band(0.056, 0.014, 0.004); translate([0, 0, -0.01]) linear_extrude(0.04) ec_hexf(0.044); }
        for (i = [0 : 5]) rotate(i * 60) hull() {                                       // crown points between the shards
            translate([0.0480, 0, 0.012]) cube([0.0070, 0.0180, 0.003], center = true);
            translate([0.0500, 0, 0.0400]) rotate([0, 90, 0]) cylinder(r = 0.0028, h = 0.0050, center = true, $fn = 6);
        }
    }
}

// ---- 4 Cut Gem (0.21, g4): brilliant-cut gem point-down in four prongs on a collared stem ----
module crystal4() {
    G = 0.165;                                                                         // girdle height
    ec_plinth();
    P("bodyGlow") translate([0, 0, G]) {
        hull() {                                                                       // crown: girdle, star facets, table
            cylinder(r = 0.0720, h = 0.0060, $fn = 16);
            translate([0, 0, 0.0240]) cylinder(r = 0.0570, h = 0.001, $fn = 8);
            translate([0, 0, 0.0410]) rotate(22.5) cylinder(r = 0.0390, h = 0.001, $fn = 8);
        }
        hull() {                                                                       // pavilion
            translate([0, 0, 0.0005]) cylinder(r = 0.0720, h = 0.001, $fn = 16);
            translate([0, 0, -0.046]) rotate(22.5) cylinder(r = 0.0330, h = 0.001, $fn = 8);
            translate([0, 0, -0.0790]) cylinder(r = 0.0045, h = 0.001, $fn = 8);
        }
    }
    P("steel") translate([0, 0, PT - 0.001]) rotate_extrude($fn = 20) polygon([[0, 0], [0.0200, 0], [0.0140, 0.0080],
        [0.0115, 0.0140], [0.0115, 0.0180], [0.0165, 0.0230], [0.0225, 0.0300], [0.0235, 0.0340], [0.0195, 0.0360], [0, 0.0360]]);   // stem + cup
    P("trim") {
        translate([0, 0, PT + 0.0075]) rotate_extrude($fn = 20) polygon([[0.0100, 0], [0.0150, 0], [0.0162, 0.0020], [0.0162, 0.0080],
                                                                         [0.0150, 0.0100], [0.0100, 0.0100]]);   // collar on the stem
        for (a = [45, 135, 225, 315]) rotate(a)
            ec_chain([[0.0190, 0, PT + 0.0330, 0.0055], [0.0360, 0, 0.1060, 0.0055], [0.0580, 0, 0.1360, 0.0050],
                      [0.0745, 0, 0.1670, 0.0046], [0.0690, 0, 0.1770, 0.0040]], 8);
    }
    PC("bodyCore", CORE) translate([0, 0, PT + 0.0345]) scale([1, 1, 0.55]) sphere(r = 0.0100, $fn = 10);   // charge light in the cup
}

if (v == 0) crystal0();
if (v == 1) crystal1();
if (v == 2) crystal2();
if (v == 3) crystal3();
if (v == 4) crystal4();
