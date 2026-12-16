// fx_arm_shield_rack - armory build of fx_shield_rack: same box, anchor and 25 slots. Arched crest, two heavy trays,
// back rails placed in the free space above and below the angled shields, low steel combs between them.
include <arm_lib.scad>
part = "all";

ID = "fx_arm_shield_rack"; FAMILY = "round_shield"; ANCHOR = "bottom"; IE = [-90, 0, 0];
IB = [0.81, 0.095, 0.81]; SIZE = [2.4, 2.2, 0.7];
W = 2.4; D = 0.7; H = 2.2;
PITCH = 0.144; YAW = 55;
Z1 = 0.27; Z2 = 1.16;
TIERS = [[Z1, 13, YAW], [Z2, 12, -YAW]];
SLOTS = [for (t = TIERS) for (i = [0 : t[1] - 1]) [[(i - (t[1] - 1) / 2) * PITCH, 0, t[0]], [0, t[2], 0]]];
function pdir(a) = [cos(a), -sin(a)];

module item() translate([0, 0, e]) cylinder(r = 0.405 - e, h = 0.095 - 2 * e, $fn = 40);

module combs(z, n, a) {
    d = pdir(a);
    // the 2.3 cm gap between shields limits these blades; they stay low and wide
    P("metal") for (k = [0 : n], sg = [-1, 1]) let(x = (k - n / 2) * PITCH, p = [x, 0] + sg * 0.25 * d)
        translate([p[0], p[1], z - 0.004]) rotate(-a) translate([-0.05, -0.008, 0]) cube([0.1, 0.016, 0.06]);
    P("glow") for (s = [0 : n - 1]) translate([(s - (n - 1) / 2) * PITCH, 0, z - 0.002]) rotate(-a) translate([-0.2, -0.0125, 0]) cube([0.4, 0.025, 0.0035]);
}

module back_rail(z0, z1, red = false) {
    P("paintSteel") cb([-1.13, 0.318, z0], [1.13, D / 2, z1], 0.012);
    P(red ? "red" : "suitDark") cb([-1.0, 0.31, z0 + 0.03], [1.0, 0.33, z1 - 0.03], 0.006);
}

module fixture() {
    arm_plinth(W - 0.12, D, Z1 - 0.002);
    combs(Z1, 13, YAW);
    combs(Z2, 12, -YAW);
    // middle tray with a hero band
    P("suitDark") cb([-1.14, -D / 2 + LAYER, Z2 - 0.07], [1.14, D / 2, Z2], 0.025);
    P("accent") fplate(-1.06, Z2 - 0.06, 1.06, Z2 - 0.012, -D / 2, 0.018, 0.006);
    back_rail(Z1, Z1 + 0.15); back_rail(Z1 + 0.68, Z2 - 0.07, true);
    back_rail(Z2, Z2 + 0.15); back_rail(Z2 + 0.68, 2.04);
    for (s = [-1, 1]) {
        post(s * 1.17, 0.03, -D / 2, D / 2, H - 0.1, 0, [0.34, 1.09], s);
        arm_side(s, s * W / 2, -D / 2, D / 2, H - 0.22, s > 0 ? 0 : 2);
    }
    // heavy brackets under the tray ends, in the corner the round shields leave free
    P("metal") for (s = [-1, 1]) translate([0, 0, 0]) {
        gusset(s * 1.14, Z2 - 0.07, -s * 0.09, -0.11, -D / 2 + 0.006, 0.04);
        gusset(s * 1.14, Z1, -s * 0.05, 0.09, -D / 2 + 0.006, 0.03);
    }
    crest("arch", W, D, 2.03, H, [2.055, 2.165], 0, 0.98);
}

fx_main();
