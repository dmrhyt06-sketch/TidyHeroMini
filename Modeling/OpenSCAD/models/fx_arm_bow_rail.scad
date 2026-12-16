// fx_arm_bow_rail - armory build of fx_bow_rail: same box, anchor and 25 slots. Twin-arched crest over the two bow
// columns, light service wall with mid ribs behind the layers, fat red conduit, lit rails, one steel clip per bow.
include <arm_lib.scad>
part = "all";

ID = "fx_arm_bow_rail"; FAMILY = "energy_bow"; ANCHOR = "top"; IE = [-90, 0, 0];
IB = [1.144, 0.05, 0.336]; SIZE = [2.4, 2.22, 0.5];
W = 2.4; H = 2.22; D = 0.5;
CX = 0.585; PZ = 0.135;
LY = [-0.1, 0.0, 0.1];
COLS = [[-CX, 2.05, 13], [CX, 2.05 - PZ / 2, 12]];
SLOTS = [for (c = COLS) for (k = [0 : c[2] - 1]) [[c[0], LY[k % 3], c[1] - k * PZ], [0, 0, 0]]];

module item() translate([0, 0, e]) linear_extrude(0.05 - 2 * e) {
    intersection() {
        difference() {
            translate([0, -0.168]) scale([0.572 - e, 0.336 - e]) circle(1, $fn = 48);
            translate([0, -0.168]) scale([0.53, 0.29]) circle(1, $fn = 48);
        }
        translate([-1, -0.168 + e]) square([2, 1]);
    }
    translate([-0.555, -0.168 + e]) square([1.11, 0.006]);
}

module fixture() {
    for (s = SLOTS) let(x = s[0][0], y = s[0][1], z = s[0][2]) {
        P("glow") translate([x > 0 ? 0.01 : -1.155, y + 0.04, z - 0.056]) cube([1.145, 0.02, 0.025]);
        P("metal") boxab([x - 0.04, y + 0.028, z - 0.062], [x + 0.04, y + 0.046, z - 0.004]);
    }
    P("suitDark") for (g = LY) translate([-0.012, g + 0.04, 0.07]) cube([0.024, 0.03, H - 0.2]);
    P("paintSteel") cb([-1.17, 0.2, 0.06], [1.17, D / 2, H - 0.12], 0.012);
    P("suitDark") for (x = [-0.86, -0.3, 0.3, 0.86]) cb([x - 0.06, 0.172, 0.07], [x + 0.06, 0.23, H - 0.12], 0.018);
    P("rubber") for (x = [-0.58, 0.58]) fplate(x - 0.2, 0.16, x + 0.2, 1.98, 0.19, 0.016, 0.006);
    P("metal") for (x = [-0.86, 0.86], z = [0.34, 1.16, 1.84]) cb([x - 0.07, 0.164, z], [x + 0.07, 0.2, z + 0.09], 0.01);
    P("red") {
        translate([-0.08, 0.2, 0.08]) cylinder(r = 0.032, h = H - 0.22, $fn = 8);
        for (z = [0.37, 1.19, 1.87]) translate([-0.08, 0.2, z]) cylinder(r = 0.04, h = 0.05, $fn = 8);
    }
    P("suitDark") cb([-W / 2 + 0.01, -D / 2 + LAYER, 0], [W / 2 - 0.01, D / 2, 0.08], 0.024);
    P("accent") fplate(-W / 2 + 0.08, 0.016, W / 2 - 0.08, 0.066, -D / 2, 0.018, 0.008);
    for (s = [-1, 1]) {
        x = s * (W / 2 - 0.017);
        P("paintSteel") cb([x - 0.017 + (s < 0 ? LAYER : 0), -D / 2 + LAYER, 0], [x + 0.017 - (s > 0 ? LAYER : 0), D / 2, H - 0.1], 0.008);
        arm_side(s, s * W / 2, -D / 2, D / 2, H - 0.16, s > 0 ? 2 : 1);
        P("accent") fplate(x - 0.016, 0.14, x + 0.016, H - 0.2, -D / 2, 0.014, 0.004);
        P("metal") for (z = s > 0 ? [0.08, 1.06, 1.92] : [0.08, 0.72, 1.52]) cb([x - 0.017, -D / 2, z], [x + 0.017, -D / 2 + 0.07, z + 0.1], 0.008);
    }
    crest("twin", W, D, 2.09, H, [2.11, 2.19], 0, 0);
}

fx_main();
