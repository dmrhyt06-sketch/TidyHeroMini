// Family: gadget_capsule — demo: "Test Tube Rack" (lab, Chem). Non-demo kinds 1 / 3 are the old armory gadgets.
// Units: meters. Z up, front = -Y, origin = bottom-center, resting pose on a shelf.
// ONE object (demo variants): an upright row of clear glass test tubes (glassClear; ItemFactory adds the glass shadow proxy)
// holding liquid in the owner's hero colour (body, 1.5 mm inside the glass) in a hero-coloured holder (body), corks
// (lightWood) on some tubes and cream foam bubbling out of one or two. Hook: the comb silhouette of tube tops over a holder.
// Five holder styles, biggest first (fx_capsule_tray groups g0..g4 = v0, v5, v6, v4, v2):
//   v0 6-Tube Rack 0.18 (two rails, end posts) / v5 5-Tube Carry Rack 0.16 (arched handle) / v6 4-Tube Rack + Drip Tray 0.14
//   / v4 3-Tube Block 0.11 (drilled block) / v2 2-Tube Clip Stand 0.08 (round foot, post, spring clips).
// Parts: glassClear, body (holder, liquid), lightWood (corks), cream (foam).
include <../../lib/rounded.scad>
part = "all";
v = 0;

// [kind, size]
// kinds: 0 / 2 / 4 / 5 / 6 test-tube holders (demo), 1 mini drone, 3 grappling hook head (non-demo)
V = [
    [0, 0.18],   // 0 6-Tube Rack          (g0)
    [1, 0.17],   // 1 Mini Drone (non-demo)
    [2, 0.08],   // 2 2-Tube Clip Stand    (g4)
    [3, 0.16],   // 3 Kanca Başlığı (non-demo)
    [4, 0.11],   // 4 3-Tube Block         (g3)
    [5, 0.16],   // 5 5-Tube Carry Rack    (g1)
    [6, 0.14],   // 6 4-Tube Rack + Drip Tray (g2)
];
k = V[v][0]; S = V[v][1];

// ---- test tubes ----
TR = 0.0105;    // tube outer radius
GL = 0.0015;    // glass wall
function ctop(r, z, c) = [[r, z - c], [r - 0.366 * c, z - 0.366 * c], [r - c, z]];
// one tube standing with its round bottom at z0, length L, fill fraction f, top: 0 open, 1 cork, 2 foam
module tube(x, y, z0, L, f, top) translate([x, y, z0]) {
    P("glassClear") rotate_extrude($fn = 12) polygon([[0, 0], [TR * 0.55, 0.0012], [TR * 0.92, 0.0045], [TR, TR], [TR, L], [TR + 0.0016, L + 0.0012], [TR + 0.0016, L + 0.003], [0, L + 0.003]]);
    P("body") rotate_extrude($fn = 12) polygon([[0, GL], [TR * 0.5, GL + 0.001], [TR - GL, TR], [TR - GL, f * L], [0, f * L]]);
    if (top == 1) P("lightWood") translate([0, 0, L - 0.006]) rotate_extrude($fn = 12) polygon(concat([[0, 0], [TR - GL - 0.0004, 0], [TR + 0.0012, 0.009]], ctop(TR + 0.0012, 0.016, 0.003), [[0, 0.016]]));
    if (top == 2) P("cream") {
        translate([0, 0, L + 0.006]) sphere(TR * 1.25, $fn = 12);
        translate([TR * 0.7, -TR * 0.5, L - 0.006]) sphere(TR * 0.75, $fn = 12);
    }
}
// a row of n tubes centred on x = 0 at pitch p; pattern lists repeat
module row(n, p, z0, L, fills, tops, y = 0)
    for (i = [0 : n - 1]) tube((i - (n - 1) / 2) * p, y, z0, L * (1 - 0.04 * (i % 2)), fills[i % len(fills)], tops[i % len(tops)]);
module bx(c, s) translate(c) cube(s, center = true);

if (k == 0) {   // 6-Tube Rack: base plate, front + back rails, end posts with caps
    w = S; n = 6; p = 0.0275; L = 0.125; zr = 0.072; d = 0.050;
    P("body") {
        bx([0, 0, 0.005], [w, d, 0.010]);
        for (sy = [-1, 1]) bx([0, sy * (TR + 0.0045), zr], [w - 0.004, 0.006, 0.012]);                 // rails
        for (sx = [-1, 1]) {
            bx([sx * (w / 2 - 0.0055), 0, 0.050], [0.011, d - 0.012, 0.096]);                         // end posts
            translate([sx * (w / 2 - 0.0055), 0, 0.098]) rotate([90, 0, 0]) cylinder(r = 0.0085, h = d - 0.012, center = true, $fn = 12);
        }
    }
    row(n, p, 0.006, L, [0.55, 0.72, 0.40], [1, 0, 2, 1, 1, 0]);
}
if (k == 5) {   // 5-Tube Carry Rack: shallow base, one centre rail, arched carry handle over the tubes
    w = S; n = 5; p = 0.0272; L = 0.112; zr = 0.064; d = 0.046;
    P("body") {
        bx([0, 0, 0.006], [w, d, 0.012]);
        for (sy = [-1, 1]) bx([0, sy * (TR + 0.0042), zr], [w - 0.016, 0.006, 0.011]);
        for (sx = [-1, 1]) hull() { bx([sx * (w / 2 - 0.008), 0, 0.010], [0.016, d - 0.004, 0.004]); bx([sx * (w / 2 - 0.006), 0.006, zr], [0.010, 0.034, 0.010]); }
        // arched carry handle just behind the tubes, from the end posts up over the tube tops
        translate([0, TR + 0.011, zr]) scale([1, 1, 0.95]) rotate([90, 0, 0]) rotate_extrude(angle = 180, $fn = 20) translate([w / 2 - 0.006, 0]) square([0.010, 0.010], center = true);
    }
    row(n, p, 0.008, L, [0.62, 0.45, 0.70], [2, 1, 0, 1, 1]);
}
if (k == 6) {   // 4-Tube Rack on a drip tray: a rimmed tray, low rack, a puddle in the tray
    w = S; n = 4; p = 0.028; L = 0.104; zr = 0.060; d = 0.064; wr = 0.118;
    P("body") {
        difference() { bx([0, 0, 0.007], [w, d, 0.014]); bx([0, 0, 0.012], [w - 0.010, d - 0.010, 0.012]); }   // drip tray
        bx([0, 0.006, 0.010], [wr, 0.040, 0.008]);
        for (sy = [-1, 1]) bx([0, 0.006 + sy * (TR + 0.0042), zr], [wr - 0.006, 0.006, 0.011]);
        for (sx = [-1, 1]) bx([sx * (wr / 2 - 0.005), 0.006, 0.036], [0.010, 0.030, 0.056]);
        translate([0.030, -0.022, 0.0065]) scale([1.6, 1, 1]) cylinder(r = 0.007, h = 0.002, $fn = 12);                     // drip puddle
    }
    row(n, p, 0.0115, L, [0.50, 0.68], [1, 2, 0, 1], 0.006);
}
if (k == 4) {   // 3-Tube Block: a chunky drilled block, tubes sunk into it
    w = S; n = 3; p = 0.031; L = 0.094; hb = 0.040; d = 0.048;
    P("body") difference() {
        hull() { bx([0, 0, (hb - 0.004) / 2], [w, d, hb - 0.004]); bx([0, 0, hb / 2], [w - 0.0046, d - 0.0046, hb]); }
        for (i = [0 : n - 1]) translate([(i - 1) * p, 0, 0.008]) cylinder(r = TR + 0.0012, h = hb, $fn = 12);
        for (sx = [-1, 1]) translate([sx * (w / 2 - 0.009), -d / 2 - 0.001, 0.014]) rotate([-90, 0, 0]) cylinder(r = 0.005, h = 0.004, $fn = 12);   // grip dimples
    }
    row(n, p, 0.0085, L, [0.60, 0.42, 0.75], [1, 2, 1]);
}
if (k == 2) {   // 2-Tube Clip Stand: round foot, centre post, two spring clips
    n = 2; p = 0.034; L = 0.088;
    P("body") {
        hull() for (sx = [-1, 1]) translate([sx * 0.018, 0, 0]) rotate_extrude($fn = 16) polygon(concat([[0, 0], [0.024, 0]], ctop(0.024, 0.009, 0.003), [[0, 0.009]]));   // stadium foot
        translate([0, TR + 0.006, 0]) cylinder(r = 0.0055, h = 0.078, $fn = 12);                                  // post behind the tubes
        for (z = [0.032, 0.066]) translate([0, 0, z]) {
            for (sx = [-1, 1]) translate([sx * p / 2, 0, 0]) rotate_extrude($fn = 12) polygon([[TR + 0.0004, 0], [TR + 0.0034, 0], [TR + 0.0034, 0.007], [TR + 0.0004, 0.007]]);   // clips
            bx([0, TR * 0.5 + 0.003, 0.0035], [0.010, TR + 0.006, 0.007]);
        }
    }
    row(n, p, 0.0085, L, [0.66, 0.48], [2, 1]);
}

// ---- non-demo variants (unchanged) ----
if (k == 1) {   // quad mini drone with rotor guards
    a = S / 2 - 0.03; hz = 0.02;
    P("body") {
        translate([0, 0, hz - 0.006]) soft(0.06, 0.07, 0.03, 0.02, 0.01, 1, $fn = 16);
        for (sx = [-1, 1], sy = [-1, 1]) rod([0, 0, hz + 0.01], [sx * a, sy * a, hz + 0.014], 0.006, 8);
    }
    P("trim") for (sx = [-1, 1], sy = [-1, 1]) translate([sx * a, sy * a, hz + 0.014]) {
        torus(0.03, 0.004, 16, 4);
        cylinder(r = 0.008, h = 0.012, center = true, $fn = 12);
    }
    P("dark") {
        for (sx = [-1, 1], sy = [-1, 1]) translate([sx * a, sy * a, hz + 0.019]) cube([0.05, 0.008, 0.003], center = true);
        for (sx = [-1, 1]) translate([sx * 0.02 - 0.003, -0.025, 0]) cube([0.006, 0.05, hz]);
    }
    P("glowCyan") translate([0, -0.035, hz + 0.008]) rotate([90, 0, 0]) cylinder(r = 0.008, h = 0.006, center = true, $fn = 14);
}
if (k == 3) {   // grappling hook head lying flat: shaft, four curved prongs, eye ring
    L = S; pl = 0.04; pr = 0.0055;
    cz = 0.707 * pl + pr + 0.002;
    x0 = L / 2 - 0.035;
    translate([0, 0, cz]) {
        P("body") {
            translate([-0.015, 0, 0]) xrod(L - 0.07, 0.012, 16);
            translate([x0 + 0.006, 0, 0]) rotate([0, 90, 0]) cylinder(r1 = 0.014, r2 = 0.006, h = 0.03, $fn = 16);
        }
        P("metal") for (t = [45, 135, 225, 315]) {
            pa = [x0, 0, 0];
            pb = [x0 - 0.002, pl * cos(t), pl * sin(t)];
            pc = [x0 - 0.032, pl * 1.12 * cos(t), pl * 1.12 * sin(t)];
            rod(pa, pb, pr, 8);
            rod(pb, pc, pr, 8);
        }
        P("trim") translate([-L / 2 + 0.026, 0, 0]) rotate([90, 0, 0]) torus(0.022, 0.006, 20, 8);
    }
}
