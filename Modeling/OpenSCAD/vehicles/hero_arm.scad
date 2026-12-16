// hero_arm — separate right arm of hero_figure, raised for waving.
// Origin = shoulder joint (attach at hero_figure anchor rightShoulder). Rotate it there.
// Rest pose: arm points up and slightly outward (+X), elbow slightly bent, open hand with palm facing +Y,
// thumb toward -X (toward the head). Units: meters, Z up.
// Parts: suit (shoulder, upper arm, forearm), white (glove: cuff + open hand).
include <../lib/rounded.scad>
part = "all";

module HP(n) {
    cols = [["suit", [0.95, 0.55, 0.15]], ["white", [0.97, 0.97, 0.96]], ["dark", [0.18, 0.18, 0.22]],
            ["skin", [0.93, 0.74, 0.60]], ["fabric", [0.85, 0.30, 0.25]]];
    idx = search([n], cols)[0];
    if (part == n || part == "all") color(cols[idx][1]) children();
}

module limb(a, b, ra, rb, fn = 14) hull() { translate(a) sphere(ra, $fn = fn); translate(b) sphere(rb, $fn = fn); }
function lerp(a, b, t) = a + (b - a) * t;

EL = [0.10, 0.00, 0.30];   // elbow
WR = [0.13, 0.03, 0.53];   // wrist
TILT = 7;                  // hand follows the forearm direction (lean toward +X)

HP("suit") {
    sphere(0.095, $fn = 16);                       // shoulder ball (sits inside the body's r 0.11 ball)
    limb([0, 0, 0], EL, 0.085, 0.07);
    limb(EL, lerp(EL, WR, 0.75), 0.07, 0.062);
}

HP("white") {
    limb(lerp(EL, WR, 0.68), WR, 0.075, 0.07, 16);  // glove cuff
    translate(WR) rotate([0, TILT, 0]) {
        // palm: flat mitten in the XZ plane, 5 cm thick (Y)
        hull() for (x = [-0.035, 0.035], z = [0.02, 0.09]) translate([x, 0, z]) scale([1, 0.85, 1]) sphere(0.03, $fn = 12);
        // four fingers, slightly spread, middle ones longer
        for (f = [[-0.045, 0.065, -8], [-0.015, 0.08, -3], [0.015, 0.078, 3], [0.045, 0.06, 8]])
            translate([f[0], 0, 0.09]) rotate([0, f[2], 0]) limb([0, 0, 0], [0, 0, f[1]], 0.019, 0.017, 10);
        // thumb toward -X, tilted up and slightly forward (palm side)
        limb([-0.04, 0.005, 0.035], [-0.095, 0.02, 0.085], 0.021, 0.018, 10);
    }
}
