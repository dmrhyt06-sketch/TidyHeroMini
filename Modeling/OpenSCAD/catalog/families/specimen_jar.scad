// Family: specimen_jar - "Creature Jar" (lab, Bio). ONE object: a clear glass specimen jar with a chunky
// mint-teal screw lid, a carry bail on top and a mint foot ring; inside, a cartoon creature in the owner's hero
// colour (body) squashed against the front of the glass (every creature is clipped by the inner glass cylinder,
// so its front reads as a flat "pressed" patch) with round ink-navy dot eyes (suitDark, never white / teardrop).
// Hook (every variant): the bail-handled mint lid over a round glass jar with a hero-coloured creature inside.
// Variants (= fx_jar_shelf groups, biggest first):
//   g0 v1 Tentacle Jar 0.27  - squid-like head pressed to the glass, four curling tentacles
//   g1 v0 Eyeball Jar  0.24  - one big hero-coloured eyeball (trim iris, navy pupil), sleepy lid, nerve tail
//   g2 v2 Brain Jar    0.21  - wrinkly brain (gyri tubes) on a curly stem, two little eyes
//   g3 v3 Sprout Jar   0.18  - mutant sprout: bulb head with eyes, two leaves on the glass, plum soil
//   g4 v4 Gloop Jar    0.15  - empty here: Tidy/GloopCritter.cs builds the animated goo critter at runtime
//                              (vessel kept to its size: inner radius >= 46 mm, glass floor <= 10 mm, glass to 108 mm)
// Parts: glassClear (CatalogVialGlass, round comic glass; ItemFactory adds the glass shadow proxy), bioMint (lid, foot,
// bail), body (creature, lid band), suitDark (eyes, soil), trim (eyeball iris only).
// Units: meters. Z up, front = -Y, origin = bottom-center.
include <../../lib/rounded.scad>
part = "all";
v = 0;

// [height, glass radius, kind]
V = [
    [0.240, 0.0700, 1],    // v0 Eyeball Jar  (g1)
    [0.270, 0.0780, 0],    // v1 Tentacle Jar (g0)
    [0.210, 0.0620, 2],    // v2 Brain Jar    (g2)
    [0.180, 0.0550, 3],    // v3 Sprout Jar   (g3)
    [0.150, 0.0480, 4],    // v4 Gloop Jar    (g4)
];
H = V[v][0]; R = V[v][1]; K = V[v][2];

// ---- jar dimensions ----
HB  = 0.035 * H + 0.004;          // foot height = glass floor
KH  = 0.075 * H + 0.004;          // lid knob height
KR  = 0.30 * R;                   // lid knob radius
LT  = H - KH;                     // lid top
HL  = 0.085 * H + 0.005;          // lid height
L0  = LT - HL;                    // lid bottom
RN  = 0.66 * R;                   // neck radius
RS  = 0.90 * R;                   // radius where the belly meets the shoulder
ZT  = L0 + 0.003;                 // neck shoulder top (inside the lid)
ZS  = ZT - 1.3 * (RS - RN);       // shoulder start
RL  = RN + 0.0055;                // lid radius
RI  = R - 0.0015;                 // inner clip: creatures end here (pressed to the glass)
ZF  = HB + 0.001;                 // creature floor
ZC  = ZS - 0.002;                 // creature ceiling (shoulder start)

// two-facet (30 / 60 deg) corner points
function ctop(r, z, c) = [[r, z - c], [r - 0.366 * c, z - 0.366 * c], [r - c, z]];
function cbot(r, z, c) = [[r - c, z], [r - 0.366 * c, z + 0.366 * c], [r, z + c]];
function nrm(a) = a / norm(a);
function tng(p, i) = nrm(i == 0 ? p[1] - p[0] : i == len(p) - 1 ? p[i] - p[i - 1] : p[i + 1] - p[i - 1]);

// swept tube along a polyline p with radii r (rounded tip cap), k sides
// rotation-minimising normals (projection transport): no twist where the tube turns vertical
function rmf(p, i = 0, N = [0, 0, 0], acc = []) = i == len(p) ? acc :
    let(T = tng(p, i), N1 = i == 0 ? nrm(cross(T, abs(T[2]) < 0.9 ? [0, 0, 1] : [1, 0, 0])) : nrm(N - (N * T) * T)) rmf(p, i + 1, N1, concat(acc, [N1]));
module tube(p, r, k = 12) {
    n = len(p); Ns = rmf(p);
    ring = [for (i = [0 : n - 1]) let(T = tng(p, i), N = Ns[i], B = cross(T, N))
            for (j = [0 : k - 1]) let(a = 360 * j / k) p[i] + r[i] * (cos(a) * N + sin(a) * B)];
    pts = concat(ring, [p[0] - tng(p, 0) * r[0] * 0.3, p[n - 1] + tng(p, n - 1) * r[n - 1] * 0.9]);
    faces = concat(
        [for (i = [0 : n - 2]) for (j = [0 : k - 1]) each [[i * k + j, (i + 1) * k + j, (i + 1) * k + (j + 1) % k], [i * k + j, (i + 1) * k + (j + 1) % k, i * k + (j + 1) % k]]],
        [for (j = [0 : k - 1]) [n * k, j, (j + 1) % k]],
        [for (j = [0 : k - 1]) [n * k + 1, (n - 1) * k + (j + 1) % k, (n - 1) * k + j]]);
    polyhedron(pts, faces);
}
// point on a cylinder around Z: angle phi from the front (-Y), radius fraction f of RI, height fraction h of ZF..ZC
function rloc(z) = rb(max(0, min(1, (z - HB) / (ZS - HB)))) - 0.0015;   // inner glass radius at height z
function cyl(phi, f, h) = let(z = ZF + (ZC - ZF) * h, r = rloc(z) * f) [r * sin(phi), -r * cos(phi), z];

// everything inside the glass is clipped by the inner glass cylinder (the creature presses against it)
module pressed(extra = 0) intersection() { children(); rotate_extrude($fn = 16) intersection() { offset(delta = extra - 0.0015) glassprof(); translate([0, ZF - 0.001]) square([1, ZC - ZF + 0.004]); } }
// glass half-profile: a soft belly (0.88 R at the foot, R in the middle, 0.90 R under the shoulder), round shoulder, neck
function rb(u) = R * (u < 0.45 ? 0.88 + 0.12 * sin(90 * u / 0.45) : 0.90 + 0.10 * cos(90 * (u - 0.45) / 0.55));
module glassprof() polygon(concat([[0, HB - 0.0015]], [for (i = [0 : 4]) let(u = i / 4) [rb(u), HB - 0.0015 + (ZS - HB + 0.0015) * u]],
    [for (i = [1 : 2]) let(a = 90 * i / 2) [RN + (RS - RN) * cos(a), ZS + (ZT - ZS) * sin(a)]], [[RN, ZT + 0.008], [0, ZT + 0.008]]));
// round ink dot eye looking out the front at angle phi, height z
module eye(phi, z, s) rotate(phi) translate([0, -(rloc(z) - 0.5 * s), z]) rotate([90, 0, 0]) scale([1, 1.1, 1])
    hull() { cylinder(r = s, h = 0.45 * s, $fn = 12); cylinder(r = 0.72 * s, h = 0.8 * s, $fn = 12); }

// ---- the jar ----
module jar() {
    P("glassClear") rotate_extrude($fn = 24) glassprof();
    P("bioMint") {
        rotate_extrude($fn = 16) polygon(concat([[0, 0]], cbot(0.88 * R + 0.005, 0, 0.003), ctop(0.88 * R + 0.005, HB, 0.003), [[0, HB]]));   // foot
        rotate_extrude($fn = 16) polygon(concat([[0, L0]], cbot(RL, L0, 0.003), ctop(RL, LT, 0.004), [[0, LT]]));   // screw lid
        translate([0, 0, LT - 0.002]) rotate_extrude($fn = 12) polygon(concat([[0, 0]], [[KR * 0.8, 0]], [[KR, KH * 0.35]], ctop(KR, KH + 0.002, 0.004), [[0, KH + 0.002]])); // knob
    }
    // raised hero-colour grip band round the lid
    P("body") translate([0, 0, L0 + HL * 0.40]) rotate_extrude($fn = 16)
        polygon([[RL - 0.002, 0], [RL + 0.0022, 0], [RL + 0.0022, 0.0052], [RL - 0.002, 0.0052]]);
}

// ---- creatures ----
module tentacle_creature() {
    hz = 0.62; hc = cyl(0, 0.40, hz);                 // head centre
    hr = [0.56 * RI, 0.58 * RI, 0.50 * RI];
    // one tentacle: from under the head out to the glass, along the floor, then a curl up and inward
    function tpath(phi0, turn, hh) = [for (i = [0 : 4]) let(u = i / 4,
        f = u < 0.55 ? 0.22 + 0.75 * sin(90 * u / 0.55) : 0.97 - 0.42 * pow((u - 0.55) / 0.45, 1.6),
        h = u < 0.55 ? hh * (1 - pow(u / 0.55, 0.8)) + 0.05 * (u / 0.55) : 0.05 + 0.26 * pow((u - 0.55) / 0.45, 1.3))
        cyl(phi0 + turn * u, min(f, 0.985 - (0.21 - 0.035 * i)), h)];
    T = [[-40, 40, 0.42], [40, -42, 0.42], [-125, -55, 0.46], [128, 60, 0.46]];
    P("body") pressed() union() {
        translate(hc + [0, 0.06 * RI, 0.12 * RI]) scale([hr[0], hr[1], hr[2] * 1.3]) sphere(1, $fn = 14);   // tall squid head
        for (t = T) tube(tpath(t[0], t[1], t[2]), [for (i = [0 : 4]) RI * (0.21 - 0.035 * i)], 12);
    }
    P("suitDark") pressed(0.0006) for (s = [-1, 1]) eye(s * 21, hc[2] + 0.06 * RI, 0.13 * RI);
}
module eyeball_creature() {
    er = 0.70 * RI; ez = ZF + (ZC - ZF) * 0.56; ey = -(RI - er) - 0.0045;
    P("body") pressed() union() {
        translate([0, ey, ez]) sphere(er, $fn = 20);
        // sleepy upper lid: a cap of a slightly bigger sphere, tipped forward
        intersection() {
            translate([0, ey, ez]) sphere(er + 0.0035, $fn = 20);
            translate([0, ey, ez]) rotate([-28, 0, 0]) translate([0, 0, er * 0.42]) cylinder(r = er * 1.2, h = er, $fn = 20);
        }
        // optic-nerve tail curling to the floor
        tube([[0, ey + er * 0.8, ez - er * 0.3], [0.2 * RI, 0.45 * RI, ez - er * 0.8], [0.45 * RI, 0.35 * RI, ZF + 0.05 * (ZC - ZF)],
              [0.62 * RI, -0.05 * RI, ZF + 0.03 * (ZC - ZF)], [0.55 * RI, -0.45 * RI, ZF + 0.06 * (ZC - ZF)]],
             [0.20 * er, 0.17 * er, 0.14 * er, 0.12 * er, 0.10 * er], 12);
    }
    // iris (trim) and pupil (suitDark), each a cap a little proud of the one below
    P("trim") pressed(0.0006) intersection() {
        translate([0, ey, ez]) sphere(er + 0.0008, $fn = 20);
        translate([0, ey, ez - 0.06 * er]) rotate([90, 0, 0]) cylinder(r = 0.50 * er, h = er * 1.2, $fn = 20);
    }
    P("suitDark") pressed(0.0012) intersection() {
        translate([0, ey, ez]) sphere(er + 0.0016, $fn = 20);
        translate([0, ey, ez - 0.08 * er]) rotate([90, 0, 0]) cylinder(r = 0.24 * er, h = er * 1.2, $fn = 16);
    }
}

module brain_creature() {
    bz = ZF + (ZC - ZF) * 0.60; br = [0.70 * RI, 0.84 * RI, 0.50 * RI];
    // folds lying on the brain's surface, front to back, wiggling sideways (lateral angle th from the top)
    function gyrus(th, ph) = [for (i = [0 : 6]) let(t = -74 + 148 * i / 6, a = th + 9 * sin(t * 3 + ph))
        [0, 0, bz] + 0.93 * [br[0] * sin(a) * cos(t), br[1] * sin(t), br[2] * cos(a) * cos(t)]];
    P("body") pressed() union() {
        translate([0, 0, bz]) scale(br) sphere(1, $fn = 14);
        for (g = [[-30, 0], [30, 120], [-78, 60], [78, 200]]) tube(gyrus(g[0], g[1]), [for (i = [0 : 6]) 0.17 * RI * (0.8 + 0.2 * sin(i * 30))], 12);
        // brain stem curling down to the floor
        tube([[0, 0.20 * RI, bz - br[2] * 0.6], [0.10 * RI, 0.30 * RI, ZF + 0.30 * (ZC - ZF)], [-0.15 * RI, 0.20 * RI, ZF + 0.10 * (ZC - ZF)],
              [-0.35 * RI, -0.20 * RI, ZF + 0.05 * (ZC - ZF)]], [0.20 * RI, 0.17 * RI, 0.15 * RI, 0.13 * RI], 12);
    }
    P("suitDark") pressed(0.0006) for (s = [-1, 1]) eye(s * 24, bz - br[2] * 0.30, 0.12 * RI);
}

module sprout_creature() {
    hc = cyl(0, 0.42, 0.66); hr = 0.50 * RI;
    P("suitDark") {
        rotate_extrude($fn = 20) polygon([[0, ZF - 0.0015], [RI - 0.0005, ZF - 0.0015], [RI - 0.0005, ZF + 0.008],
                                          [RI * 0.62, ZF + 0.017], [RI * 0.25, ZF + 0.021], [0, ZF + 0.022]]);     // plum soil
        pressed(0.0006) for (s = [-1, 1]) eye(s * 24, hc[2] + 0.02 * RI, 0.13 * RI);
    }
    P("body") pressed() union() {
        tube([[0, 0.05 * RI, ZF + 0.010], [0.12 * RI, 0.05 * RI, ZF + 0.30 * (ZC - ZF)], [-0.06 * RI, -0.10 * RI, ZF + 0.50 * (ZC - ZF)], hc + [0, 0.1 * RI, -0.2 * hr]],
             [0.13 * RI, 0.12 * RI, 0.12 * RI, 0.12 * RI], 12);
        translate(hc) scale([1, 1, 0.92]) sphere(hr, $fn = 16);
        // curly top shoot
        tube([hc + [0, 0.05 * RI, hr * 0.8], hc + [0.12 * RI, 0.10 * RI, hr * 1.25], hc + [0.28 * RI, 0.02 * RI, hr * 1.35], hc + [0.32 * RI, -0.10 * RI, hr * 1.12]],
             [0.09 * RI, 0.08 * RI, 0.07 * RI, 0.065 * RI], 12);
        // two leaves spread against the glass, left and right
        for (s = [-1, 1]) {
            rotate(s * 72) translate([0, -RI * 0.88, ZF + 0.30 * (ZC - ZF)]) rotate([90, 0, 0]) rotate(s * 28)
                linear_extrude(0.012, center = true) polygon(concat(
                    [for (i = [0 : 6]) let(t = i / 6) [0.27 * RI * sin(180 * pow(t, 0.75)), 0.72 * RI * t]],
                    [for (i = [5 : -1 : 1]) let(t = i / 6) [-0.20 * RI * sin(180 * pow(t, 0.75)), 0.72 * RI * t]]));
            tube([[0.04 * s * RI, 0.0, ZF + 0.26 * (ZC - ZF)], [0.45 * s * RI, -0.2 * RI, ZF + 0.28 * (ZC - ZF)], cyl(s * 72, 0.86, 0.31)],
                 [0.10 * RI, 0.09 * RI, 0.08 * RI], 12);
        }
    }
}

jar();
if (K == 0) tentacle_creature();
if (K == 1) eyeball_creature();
if (K == 2) brain_creature();
if (K == 3) sprout_creature();
