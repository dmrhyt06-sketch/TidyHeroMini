// Family: power_cell = MICROSCOPE (lab, Bio). The family id stays "power_cell" (saves, album, SpotIds).
// Units: meters. Z up, front = -Y, origin = bottom-center. The iconic side profile (C-arm, eyepiece, stage) lies
// in the XZ plane, so a rack (seen from the front) shows it: stage and objective toward -X, the arm at +X, the big
// eyepiece tube tilting back over the arm.
// Shared hook on every variant: chunky hero-colour C-arm + an exaggerated big eyepiece tube with a mint eyecup +
// a round steel stage. Sizes step down biggest first (fixtures.json groups [1, 2, 0, 4, 3]):
//   v1 Lab Microscope 0.30 (g0), v2 Twin-Eye 0.27 (g1, binocular head), v0 Turret 0.24 (g2, 3 objectives on a
//   revolving nosepiece), v4 Field 0.20 (g3, horseshoe foot + mirror disc), v3 Pocket Scope 0.15 (g4, mini tripod).
// Parts: body (foot, C-arm, head), steel (tubes, objectives, stage), bioMint (eyecups, focus knobs, stage clips,
//        mirror frame), glass (slide, lenses, mirror).
include <../../lib/rounded.scad>
part = "all";
v = 0;

// ---- helpers ----
// chain of Y-axis discs (radius r, thickness t) hulled pairwise through XZ points: the C-arm
module ms_chain(pts, r, t, fn = 16) for (i = [0 : len(pts) - 2]) hull() for (p = [pts[i], pts[i + 1]])
    translate([p[0], 0, p[1]]) rotate([90, 0, 0]) cylinder(r = r, h = t, center = true, $fn = fn);
// two-facet (60/30 deg) chamfered rounded slab, plan w x d, z 0..h, chamfer c (top edge)
module ms_slab(w, d, h, c, rc) hull() {
    linear_extrude(h - c) rr2(w, d, rc);
    linear_extrude(h - 0.366 * c) rr2(w - 0.732 * c, d - 0.732 * c, rc - 0.366 * c);
    linear_extrude(h) rr2(w - 2 * c, d - 2 * c, max(0.002, rc - c));
}
// tube along a direction: from point a (3D), angle t from vertical toward +X, length L, radius r
module ms_tube(a, t, L, r, fn = 20) translate(a) rotate([0, t, 0]) cylinder(r = r, h = L, $fn = fn);
// eyepiece: steel tube + mint eyecup ring at its top end + glass lens
module ms_eyepiece(a, t, L, r, y = 0) {
    P("steel") ms_tube([a[0], y, a[2]], t, L, r);
    P("bioMint") translate([a[0], y, a[2]]) rotate([0, t, 0]) translate([0, 0, L - 0.004]) cylinder(r = r + 0.006, h = 0.020, $fn = 20);
}
// round stage at (x, z), radius R, with two mint clips; glass slide on it
module ms_stage(x, z, R, clips = true) {
    P("steel") translate([x, 0, z]) cylinder(r = R, h = 0.012, $fn = 24);
    P("glass") translate([x, 0, z + 0.0115]) linear_extrude(0.0045) rr2(R * 1.15, R * 0.55, 0.003);
    if (clips) P("bioMint") for (s = [-1, 1]) translate([x + s * R * 0.55, 0, z + 0.012]) hull() {
        translate([0, -R * 0.38, 0]) cylinder(r = 0.006, h = 0.008, $fn = 12);
        translate([0, R * 0.38, 0]) cylinder(r = 0.006, h = 0.008, $fn = 12);
    }
}
// focus knobs: mint discs on both sides of the arm at (x, z)
module ms_knobs(x, z, r, yo) P("bioMint") for (s = [-1, 1]) translate([x, s * yo, z]) rotate([90, 0, 0])
    cylinder(r = r, h = 0.014, center = true, $fn = 20);
// objective: steel barrel down from (x, ztop) with a glass lens tip
module ms_objective(x, ztop, L, r, tilt = 0) translate([x, 0, ztop]) rotate([0, tilt, 0]) {
    P("steel") { translate([0, 0, -L]) cylinder(r = r, h = L, $fn = 16); translate([0, 0, -L * 0.45]) cylinder(r = r + 0.004, h = 0.010, $fn = 16); }
    P("glass") translate([0, 0, -L - 0.004]) cylinder(r = r * 0.6, h = 0.0045, $fn = 14);
}

// ---- v1 Lab Microscope (0.30) ----
module scope1() {
    P("body") {
        translate([0.010, 0, 0]) ms_slab(0.190, 0.130, 0.032, 0.012, 0.030);
        ms_chain([[0.060, 0.028], [0.074, 0.100], [0.068, 0.170], [0.046, 0.214], [0.010, 0.232]], 0.020, 0.040);
        translate([-0.006, 0, 0.214]) rotate([90, 0, 0]) cylinder(r = 0.030, h = 0.046, center = true, $fn = 20);   // head
        translate([0.040, 0, 0.130]) cube([0.040, 0.030, 0.018], center = true);                                   // stage bracket
    }
    ms_eyepiece([0.004, 0, 0.226], 32, 0.072, 0.022);
    ms_objective(-0.016, 0.200, 0.040, 0.013);
    ms_stage(-0.016, 0.124, 0.054);
    ms_knobs(0.074, 0.104, 0.024, 0.026);
}

// ---- v2 Twin-Eye (0.27): binocular head ----
module scope2() {
    P("body") {
        translate([0.008, 0, 0]) ms_slab(0.175, 0.125, 0.030, 0.011, 0.020);
        ms_chain([[0.056, 0.026], [0.068, 0.090], [0.062, 0.152], [0.040, 0.190], [0.008, 0.206]], 0.018, 0.038);
        translate([-0.006, 0, 0.190]) hull() for (s = [-1, 1]) translate([0, s * 0.020, 0]) rotate([0, 0, 0]) cylinder(r = 0.024, h = 0.026, $fn = 20);
        translate([0.036, 0, 0.114]) cube([0.036, 0.028, 0.016], center = true);
    }
    for (s = [-1, 1]) ms_eyepiece([-0.004, 0, 0.208], 30, 0.058, 0.016, s * 0.024);
    ms_objective(-0.014, 0.192, 0.040, 0.012);
    ms_stage(-0.014, 0.110, 0.048);
    ms_knobs(0.068, 0.094, 0.021, 0.024);
}

// ---- v0 Turret (0.24): revolving nosepiece with 3 objectives ----
module scope0() {
    P("body") {
        translate([0.008, 0, 0]) ms_slab(0.160, 0.110, 0.028, 0.010, 0.024);
        ms_chain([[0.052, 0.024], [0.062, 0.082], [0.056, 0.138], [0.036, 0.170], [0.006, 0.184]], 0.017, 0.036);
        translate([-0.006, 0, 0.170]) rotate([90, 0, 0]) cylinder(r = 0.024, h = 0.040, center = true, $fn = 20);
        translate([0.032, 0, 0.098]) cube([0.032, 0.026, 0.015], center = true);
    }
    ms_eyepiece([0.000, 0, 0.180], 26, 0.055, 0.019);
    P("steel") translate([-0.014, 0, 0.150]) rotate([0, -14, 0]) cylinder(r1 = 0.016, r2 = 0.028, h = 0.014, $fn = 20);   // nosepiece
    ms_objective(-0.030, 0.152, 0.048, 0.008, -22);
    ms_objective(-0.016, 0.150, 0.040, 0.010, 0);
    ms_objective(-0.002, 0.152, 0.030, 0.008, 22);
    ms_stage(-0.016, 0.094, 0.044);
    ms_knobs(0.062, 0.082, 0.019, 0.022);
}

// ---- v4 Field Microscope (0.20): horseshoe foot, mirror disc under the stage, straight tube ----
module scope4() {
    P("body") {
        difference() {                                                             // horseshoe foot
            translate([0.010, 0, 0]) ms_slab(0.150, 0.110, 0.026, 0.010, 0.040);
            translate([-0.072, 0, -0.01]) linear_extrude(0.05) rr2(0.070, 0.050, 0.020);
        }
        ms_chain([[0.050, 0.022], [0.056, 0.080], [0.050, 0.128], [0.030, 0.150], [0.000, 0.160]], 0.016, 0.034);
        translate([0.028, 0, 0.094]) cube([0.030, 0.024, 0.014], center = true);
    }
    ms_eyepiece([-0.010, 0, 0.130], 6, 0.068, 0.020);
    ms_objective(-0.012, 0.132, 0.024, 0.011);
    ms_stage(-0.014, 0.088, 0.040, false);
    // mirror: mint frame ring + glass face, tilted, on a steel fork under the stage
    P("steel") translate([0.004, 0, 0.026]) cube([0.040, 0.010, 0.010], center = true);
    translate([-0.016, 0, 0.050]) rotate([0, -28, 0]) {
        P("bioMint") rotate_extrude($fn = 24) polygon([[0.018, -0.005], [0.026, -0.005], [0.026, 0.005], [0.018, 0.005]]);
        P("glass") translate([0, 0, -0.003]) cylinder(r = 0.0185, h = 0.0065, $fn = 24);
    }
    ms_knobs(0.056, 0.080, 0.018, 0.021);
}

// ---- v3 Pocket Scope (0.15): mini tripod ----
module scope3() {
    P("steel") for (a = [0, 120, 240]) hull() {                                  // tripod legs from the hub
        translate([0.020, 0, 0.040]) sphere(r = 0.006, $fn = 12);
        translate([0.020 + 0.050 * cos(a), 0.050 * sin(a), 0.003]) sphere(r = 0.0055, $fn = 12);
    }
    P("steel") for (a = [0, 120, 240]) translate([0.020 + 0.050 * cos(a), 0.050 * sin(a), 0]) cylinder(r = 0.008, h = 0.004, $fn = 12);
    P("body") {
        translate([0.020, 0, 0.034]) cylinder(r = 0.014, h = 0.014, $fn = 16);   // hub
        ms_chain([[0.024, 0.044], [0.030, 0.070], [0.026, 0.098], [0.012, 0.114], [-0.006, 0.120]], 0.012, 0.026);
        translate([0.016, 0, 0.068]) cube([0.024, 0.018, 0.010], center = true);
    }
    ms_eyepiece([-0.008, 0, 0.114], 24, 0.030, 0.014);
    ms_objective(-0.016, 0.112, 0.020, 0.008);
    ms_stage(-0.014, 0.062, 0.030, false);
    ms_knobs(0.030, 0.070, 0.014, 0.017);
}

if (v == 0) scope0();
if (v == 1) scope1();
if (v == 2) scope2();
if (v == 3) scope3();
if (v == 4) scope4();
