// hero_figure — original stylized superhero (cozy toy proportions, ~3.8 heads), 1.85 m tall.
// Body WITHOUT the right arm (hero_arm) and WITHOUT the cape (hero_cape).
// Hovering-flight idle: upright, legs together and slightly bent, toes pointing down, left fist on hip.
// Units: meters, Z up, face = +Y. Figure's right side = +X. Origin: lowest toe point at Z = 0, body axis at X = Y = 0.
// Anchors: rightShoulder [0.28, 0, 1.22], capeTop [0, -0.10, 1.31], head [0, 0.01, 1.60].
// Parts: suit (tinted per hero), white (emblem, buckle, glove, boot cuffs, eyes), dark (mask, hair, belt, boots), skin.
include <../lib/rounded.scad>
part = "all";

// Own part selector (material keys not in the shared furniture palette).
module HP(n) {
    cols = [["suit", [0.95, 0.55, 0.15]], ["white", [0.97, 0.97, 0.96]], ["dark", [0.18, 0.18, 0.22]],
            ["skin", [0.93, 0.74, 0.60]], ["fabric", [0.85, 0.30, 0.25]]];
    idx = search([n], cols)[0];
    if (part == n || part == "all") color(cols[idx][1]) children();
}

FN = 20;
module blob(c, s, e = 0, fn = FN) translate(c) scale(s + [e, e, e]) sphere(1, $fn = fn);
module limb(a, b, ra, rb, fn = 14) hull() { translate(a) sphere(ra, $fn = fn); translate(b) sphere(rb, $fn = fn); }
function lerp(a, b, t) = a + (b - a) * t;

// ---- key points ----
SH = 0.28; SZ = 1.22;                 // shoulder balls (x = +-SH)
HEAD = [0, 0.01, 1.60]; HEADS = [0.215, 0.20, 0.238];  // skin top 1.838, hair cap top 1.85
// legs (s = -1 left, +1 right)
function hip(s)   = [s * 0.100,  0.00, 0.80];
function knee(s)  = [s * 0.095,  0.06, 0.46];
function ankle(s) = [s * 0.090, -0.04, 0.15];
function toe(s)   = [s * 0.090,  0.03, 0.044];
// left arm, fist on the hip
LSH = [-SH, 0, SZ - 0.02]; LEL = [-0.47, -0.05, 1.01]; LWR = [-0.34, -0.01, 0.90]; LFIST = [-0.275, 0.0, 0.865];

module torso(e = 0) hull() {
    blob([0, 0, 1.14], [0.27, 0.17, 0.16], e);   // chest
    blob([0, 0, 0.95], [0.21, 0.145, 0.10], e);  // waist
    blob([0, 0, 0.83], [0.215, 0.15, 0.10], e);  // hips
    for (s = [-1, 1]) translate([s * SH, 0, SZ]) sphere(0.11 + e, $fn = FN);
}
module head(e = 0) blob(HEAD, HEADS, e, 28);

// ---------------- suit ----------------
HP("suit") {
    torso();
    limb(LSH, LEL, 0.085, 0.07);                              // left upper arm
    limb(LEL, lerp(LEL, LWR, 0.7), 0.07, 0.062);              // left forearm (glove covers the rest)
    for (s = [-1, 1]) {
        limb(hip(s), knee(s), 0.11, 0.085);                    // thigh
        limb(knee(s), lerp(knee(s), ankle(s), 0.35), 0.085, 0.08);   // upper shin (boot covers the rest)
    }
}

// ---------------- skin ----------------
HP("skin") {
    limb([0, -0.01, 1.26], [0, 0, 1.42], 0.085, 0.085);       // neck
    head();
    translate([0, 0.205, 1.565]) scale([1, 0.8, 1]) sphere(0.03, $fn = 12);   // small nose bump
}

// ---------------- dark ----------------
HP("dark") {
    // mask band across the eyes (front half of the head)
    intersection() {
        head(0.014);
        translate([-0.3, -0.02, 1.585]) cube([0.6, 0.4, 0.085]);
    }
    // hair cap: top and back of the head
    intersection() {
        head(0.012);
        union() {
            translate([-0.3, -0.3, 1.71]) cube([0.6, 0.6, 0.2]);
            translate([-0.3, -0.3, 1.48]) cube([0.6, 0.24, 0.42]);
        }
    }
    // belt
    intersection() {
        torso(0.012);
        translate([-0.5, -0.5, 0.80]) cube([1, 1, 0.075]);
    }
    // boots: lower shin + foot, slightly inflated over the suit
    for (s = [-1, 1]) {
        limb(lerp(knee(s), ankle(s), 0.3), ankle(s), 0.091, 0.073);
        limb(ankle(s), toe(s), 0.073, 0.045);
    }
}

// ---------------- white ----------------
HP("white") {
    // chest emblem: plain soft disc that follows the chest
    intersection() {
        torso(0.01);
        translate([0, 0, 1.13]) rotate([-90, 0, 0]) cylinder(r = 0.085, h = 0.4, $fn = 24);
    }
    // belt buckle
    translate([0, 0.155, 0.8375]) rotate([90, 0, 0]) translate([0, 0, -0.02]) softshape(0.04, 0.012, 2) rr2(0.10, 0.07, 0.02);
    // mask eyes (small ovals on the band)
    for (s = [-1, 1]) translate([s * 0.075, 0.185, 1.628]) rotate([0, 0, s * 20]) scale([1.3, 0.6, 0.9]) sphere(0.034, $fn = 12);
    // left glove: cuff + fist
    limb(lerp(LEL, LWR, 0.62), LWR, 0.074, 0.07);
    translate(LFIST) scale([0.95, 1.05, 1]) sphere(0.075, $fn = 16);
    // boot cuffs
    for (s = [-1, 1]) limb(lerp(knee(s), ankle(s), 0.27), lerp(knee(s), ankle(s), 0.36), 0.104, 0.1, 16);
}
