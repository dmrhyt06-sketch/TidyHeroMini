// fx_arm_blade_board - armory build of fx_blade_board: same box, anchor and 25 slots. A gabled equipment cabinet with a
// light mounting face in a thick hero frame, big steel pucks with one lit bar each, vented side columns.
include <arm_lib.scad>
part = "all";

ID = "fx_arm_blade_board"; FAMILY = "throwing_blade"; ANCHOR = "back"; IE = [-90, 0, 0];
IB = [0.288, 0.024, 0.229]; SIZE = [2.0, 2.1, 0.6];
W = 2.0; D = 0.6; H = 2.1;
PF = -0.02;
PK = 0.012;
CX = [for (i = [0 : 4]) (i - 2) * 0.36];
RZ = [for (j = [0 : 4]) 0.55 + j * 0.3];
SLOTS = [for (z = RZ) for (x = CX) [[x, PF - PK, z], [0, 0, 0]]];

module item() translate([0, 0, e]) linear_extrude(0.024 - 2 * e) rr2(0.288 - 2 * e, 0.229 - 2 * e, 0.06);

module fixture() {
    arm_plinth(W, D, 0.3);
    P("paintSteel") cb([-0.92, PF, 0.3], [0.92, D / 2, H - 0.14], 0.012);
    P("suitDark") for (x = [-0.18, 0.18]) fplate(x - 0.016, 0.42, x + 0.016, 1.96, PF - 0.006, 0.01, 0.003);
    P("suitDark") for (z = [0.7, 1.0, 1.3, 1.6]) fplate(-0.88, z - 0.016, 0.88, z + 0.016, PF - 0.004, 0.008, 0.002);
    P("suitDark") xprism(-0.92, 0.92) polygon([[-D / 2 + LAYER, 0.29], [PF, 0.41], [PF + 0.02, 0.41], [PF + 0.02, 0.29]]);
    P("accent") frame4(-0.92, 0.39, 0.92, 1.995, PF - 0.02, 0.024, 0.046);
    P("metal") for (s = SLOTS) translate([s[0][0], PF, s[0][2]]) rotate([90, 0, 0]) cylinder(r = 0.042, h = PK, $fn = 8);
    P("glow") for (s = SLOTS) fplate(s[0][0] - 0.1, s[0][2] - 0.145, s[0][0] + 0.1, s[0][2] - 0.12, PF - 0.005, 0.006, 0);

    for (s = [-1, 1]) {
        x = s * (W / 2 - 0.04);
        post(x, 0.04, -D / 2, D / 2, H - 0.1, 0.1, s > 0 ? [0.42, 1.86] : [0.78, 1.5], s);
        arm_side(s, s * W / 2, -D / 2, D / 2, H - 0.18, s > 0 ? 3 : 1);
    }
    // feed cable from the plinth into the cabinet, on the deck
    P("red") cable([[0.62, -0.2, 0.33], [0.62, -0.12, 0.37], [0.74, -0.05, 0.41]], 0.026);
    P("metal") clamp([0.62, -0.2, 0.32], 0.09, 0.05, 0.08);
    status(-0.72, 0.345, -0.255, 0.04);
    crest("gable", W, D, 1.97, H, [1.995, 2.07], 0);
}

fx_main();
