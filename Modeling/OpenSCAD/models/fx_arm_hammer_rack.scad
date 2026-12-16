// fx_arm_hammer_rack - armory build of fx_hammer_rack: same box, anchor and 25 slots. Twin-shoulder crest, thick square
// rails on heavy brackets, one fork per hammer, light ribbed back wall with a fat center pipe.
include <arm_lib.scad>
part = "all";

ID = "fx_arm_hammer_rack"; FAMILY = "war_hammer"; ANCHOR = "top"; IE = [0, 0, 0];
IB = [0.28, 0.549, 0.272]; SIZE = [2.0, 2.25, 0.62];
W = 2.0; D = 0.62; H = 2.25;
YF = -0.16; YB = 0.13; RF = -0.075; RB = 0.215;
TZ = [2.03, 1.40, 0.83];
FK = 0.052;
// 5 + 10 + 10: one hammer kind per group of five (top: five on the front rail; lower levels: a group per half,
// front / back alternating, a gap at the center pipe). Heads up to 0.28 m wide: same-rail neighbors 0.29 m apart.
HX = [0.16, 0.305, 0.45, 0.595, 0.74];
SLOTS = concat(
    [for (i = [0 : 4]) [[(i - 2) * 0.36, YF, TZ[0]], [0, 0, 0]]],
    [for (t = [1, 2]) for (s = [-1, 1]) for (k = [0 : 4])
        [[s * HX[s < 0 ? 4 - k : k], (s < 0 ? 4 - k : k) % 2 == 0 ? YF : YB, TZ[t]], [0, 0, 0]]]);

module item() {
    translate([0, 0, 0.075]) cube([0.28 - 2 * e, 0.272 - 2 * e, 0.15 - 2 * e], center = true);
    translate([0, 0, 0.15]) cylinder(r = 0.022 - e, h = 0.37, $fn = 12);
    translate([0, 0, 0.523]) sphere(0.026 - e, $fn = 12);
}

module fork(s) {
    x = s[0][0]; y = s[0][1]; z = s[0][2] - FK;
    r = y < 0 ? RF : RB;
    P("metal") {
        boxab([x - 0.016, y + 0.05, z - 0.026], [x + 0.016, max(r, y + 0.074), z]);
        boxab([x - 0.075, y + 0.05, z - 0.026], [x + 0.075, y + 0.074, z]);
        // the real grips and collars are up to 5 cm around the handle axis
        for (sx = [-1, 1]) boxab([x + sx * 0.063 - 0.012, y - 0.05, z - 0.026], [x + sx * 0.063 + 0.012, y + 0.06, z]);
    }
}

module fixture() {
    for (s = SLOTS) fork(s);
    P("suitDark") for (z = TZ, ry = [RF, RB]) cb([-0.9, ry - 0.022, z - FK - 0.044], [0.9, ry + 0.022, z - FK + 0.002], 0.01);
    P("glow") for (z = TZ) cb([-0.86, D / 2 - 0.022, z - 0.04], [0.86, D / 2 - 0.014, z - 0.015], 0);

    arm_plinth(W - 0.16, D, 0.25);
    // back wall stays behind the back row's real hammer heads (they reach y 0.287)
    P("paintSteel") cb([-0.9, D / 2 - 0.015, 0.25], [0.9, D / 2, H - 0.14], 0.006);
    P("suitDark") for (x = [-0.64, -0.27, 0.27, 0.64]) cb([x - 0.06, D / 2 - 0.02, 0.25], [x + 0.06, D / 2, H - 0.14], 0.008);
    P("metal") for (x = [-0.64, 0.64], z = [0.5, 1.12, 1.74]) {
        fplate(x - 0.07, z, x + 0.07, z + 0.09, D / 2 - 0.024, 0.024, 0.008);
    }
    P("red") {
        translate([0, 0.27, 0.25]) cylinder(r = 0.028, h = H - 0.39, $fn = 8);
        for (z = [0.5, 1.12, 1.74]) translate([0, 0.27, z]) cylinder(r = 0.038, h = 0.05, $fn = 8);
    }
    for (s = [-1, 1]) {
        post(s * (W / 2 - 0.06), 0.06, -D / 2, D / 2, H - 0.1, 0, s > 0 ? [0.36, 1.32] : [0.62, 1.62], s);
        arm_side(s, s * W / 2, -D / 2, D / 2, H - 0.18, s > 0 ? 2 : 0);
    }
    status(0.94, 0.96, -D / 2 + 0.004, 0.04);
    crest("shoulder", W, D, 2.1, H, [2.125, 2.205], 0);
}

fx_main();
