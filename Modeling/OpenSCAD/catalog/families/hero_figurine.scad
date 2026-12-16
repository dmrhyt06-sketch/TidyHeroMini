// Family: hero_figurine — small blocky toy action figures (~16 cm) on a round base, different poses.
// Units: meters. Z up, front = -Y, origin = bottom-center.
// Parts: body (suit), cream (face + hands), trim (cape, belt, boots, chest emblem), dark (base / flight rod).
include <../../lib/rounded.scad>
part = "all";
v = 0;

BH = 0.012;              // base height
HX = 0.011; HZ = 0.06;   // hip joint
SX = 0.027; SZ = 0.1;    // shoulder joint

// pose: [torso drop, [knee L, ankle L], [knee R, ankle R], [elbow L, hand L], [elbow R, hand R], cape (0 none, 1 hanging, 2 spread)]
// L = -X side, R = +X side. Coordinates are figure-local (feet at z = 0, facing -Y).
POSES = [
    // 0 standing
    [0, [[-HX, 0, 0.033], [-0.012, 0, 0.008]], [[HX, 0, 0.033], [0.012, 0, 0.008]],
        [[-0.032, 0, 0.077], [-0.033, -0.002, 0.054]], [[0.032, 0, 0.077], [0.033, -0.002, 0.054]], 1],
    // 1 flying (built upright, tipped forward onto the rod)
    [0, [[-0.008, 0, 0.033], [-0.008, 0.004, 0.008]], [[0.008, 0, 0.033], [0.008, 0.004, 0.008]],
        [[-0.032, 0.006, 0.077], [-0.03, 0.01, 0.056]], [[0.025, -0.004, 0.128], [0.02, -0.004, 0.156]], 1],
    // 2 fist up
    [0, [[-0.014, 0, 0.033], [-0.017, 0, 0.008]], [[0.014, 0, 0.033], [0.017, 0, 0.008]],
        [[-0.047, 0.004, 0.084], [-0.024, -0.004, 0.066]], [[0.03, 0, 0.127], [0.03, 0, 0.155]], 1],
    // 3 cape spread wide
    [0, [[-0.016, 0, 0.033], [-0.02, 0, 0.008]], [[0.016, 0, 0.033], [0.02, 0, 0.008]],
        [[-0.05, 0.002, 0.092], [-0.07, 0.006, 0.08]], [[0.05, 0.002, 0.092], [0.07, 0.006, 0.08]], 2],
    // 4 kneeling landing, fist on the ground
    [-0.03, [[-0.012, 0.002, 0.008], [-0.012, 0.04, 0.008]], [[0.013, -0.032, 0.04], [0.013, -0.036, 0.008]],
        [[-0.036, -0.012, 0.047], [-0.022, -0.034, 0.012]], [[0.042, 0.012, 0.062], [0.052, 0.03, 0.072]], 1],
    // 5 running
    [0, [[-HX, 0.014, 0.03], [-HX, 0.036, 0.03]], [[HX, -0.02, 0.036], [HX, -0.022, 0.008]],
        [[-0.032, -0.014, 0.08], [-0.032, -0.032, 0.09]], [[0.032, 0.016, 0.08], [0.032, 0.03, 0.066]], 1],
    // 6 hands on hips, wide stance
    [0, [[-0.016, 0, 0.033], [-0.022, 0, 0.008]], [[0.016, 0, 0.033], [0.022, 0, 0.008]],
        [[-0.048, 0.004, 0.084], [-0.025, -0.002, 0.066]], [[0.048, 0.004, 0.084], [0.025, -0.002, 0.066]], 0],
    // 7 arms crossed
    [0, [[-0.014, 0, 0.033], [-0.016, 0, 0.008]], [[0.014, 0, 0.033], [0.016, 0, 0.008]],
        [[-0.031, -0.014, 0.08], [0.016, -0.02, 0.086]], [[0.031, -0.016, 0.077], [-0.016, -0.022, 0.08]], 1],
];
PZ = POSES[v];
DZ = PZ[0];

module seg(a, b, w) hull() { translate(a) cube(w, center = true); translate(b) cube(w, center = true); }
module legs(m) {   // m: 0 = suit part, 1 = boot part
    for (L = [[-HX, PZ[1]], [HX, PZ[2]]]) {
        hip = [L[0], 0, HZ + DZ]; knee = L[1][0]; ank = L[1][1];
        mid = knee + (ank - knee) * 0.5;
        if (m == 0) { seg(hip, knee, 0.017); seg(knee, mid, 0.016); }
        if (m == 1) { seg(mid, ank, 0.018); translate(ank + [0, -0.008, -0.001]) cube([0.019, 0.03, 0.014], center = true); }
    }
}
module arms(m) {   // m: 0 = sleeves, 1 = hands
    for (A = [[-SX, PZ[3]], [SX, PZ[4]]]) {
        sh = [A[0], 0, SZ + DZ]; el = A[1][0]; hd = A[1][1];
        if (m == 0) { seg(sh, el, 0.013); seg(el, hd, 0.012); }
        if (m == 1) translate(hd) cube(0.015, center = true);
    }
}
module torso() translate([0, 0, DZ]) hull() {
    translate([0, 0, 0.098]) cube([0.05, 0.026, 0.014], center = true);
    translate([0, 0, 0.064]) cube([0.036, 0.022, 0.012], center = true);
}
module headBox(g = 0) translate([0, -0.001, 0.127 + DZ]) soft(0.032 + 2 * g, 0.03 + 2 * g, 0.032 + 2 * g, 0.008, 0.005, 1, $fn = 8);
module cowl() intersection() {
    translate([0, 0, -0.0015]) headBox(0.0015);
    union() {
        translate([-0.05, -0.008, 0]) cube([0.1, 0.1, 0.3]);          // back of the head
        translate([-0.05, -0.1, 0.149 + DZ]) cube([0.1, 0.2, 0.1]);    // top / forehead
    }
}
module cape() {
    if (PZ[5] == 1) hull() {
        translate([0, 0.016, 0.104 + DZ]) cube([0.05, 0.004, 0.006], center = true);
        translate([0, 0.026, 0.03 + DZ * 0.5]) cube([0.07, 0.004, 0.006], center = true);
    }
    if (PZ[5] == 2) hull() {
        translate([0, 0.016, 0.104]) cube([0.05, 0.004, 0.006], center = true);
        for (s = [-1, 1]) translate([s * 0.07, 0.012, 0.082]) cube([0.006, 0.004, 0.006], center = true);
        translate([0, 0.03, 0.018]) cube([0.15, 0.004, 0.006], center = true);
    }
}
module belt() translate([0, 0, 0.062 + DZ]) cube([0.038, 0.024, 0.008], center = true);
module chest() translate([0, -0.012, 0.09 + DZ]) rotate([90, 0, 0]) rotate([0, 0, 30]) cylinder(r = 0.008, h = 0.004, $fn = 6);

module figure(part) {
    if (part == "body") { torso(); legs(0); arms(0); cowl(); }
    if (part == "cream") { headBox(); arms(1); }
    if (part == "trim") { cape(); belt(); chest(); legs(1); }
}
module posed(pn) {
    if (v == 1) rotate([0, 0, 90]) translate([0, 0.075, 0.088]) rotate([80, 0, 0]) figure(pn);
    else translate([0, 0, BH]) figure(pn);
}

for (pn = ["body", "cream", "trim"]) P(pn) posed(pn);
P("dark") {
    softcyl(0.048, BH, 0.004, 1, 32);
    if (v == 1) cylinder(r = 0.005, h = 0.09, $fn = 10);
}
