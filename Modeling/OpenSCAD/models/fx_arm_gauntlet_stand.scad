// fx_arm_gauntlet_stand - armory build of fx_gauntlet_stand: same box, anchor and 25 slots. A 5 x 5 locker wall under a
// wedge crest: light frame, dark niches, octagonal pedestals, one fat lit bar per niche.
include <arm_lib.scad>
part = "all";

ID = "fx_arm_gauntlet_stand"; FAMILY = "power_gauntlet"; ANCHOR = "bottom"; IE = [0, 0, 0];
IB = [0.147, 0.308, 0.126]; SIZE = [1.2, 2.2, 0.4];
W = 1.2; H = 2.2; D = 0.4;
PX = 0.228; PZ = 0.37; PED = 0.02;
YF = -0.17; YBK = 0.10; YI = -0.03;
FL = [for (k = [0 : 4]) 0.26 + k * PZ];
SLOTS = [for (k = [4 : -1 : 0]) for (i = [0 : 4]) [[(i - 2) * PX, YI, FL[k] + PED], [0, 0, 0]]];

module item() translate([0, 0, e]) scale([0.147 / 0.126, 1, 1]) cylinder(r = 0.063 - e, h = 0.308 - 2 * e, $fn = 20);

module fixture() {
    arm_plinth(W, D, FL[0], 0, true);
    P("suitDark") boxab([-W / 2 + 0.04, YBK, FL[0] - 0.01], [W / 2 - 0.04, D / 2, H - 0.12]);
    P("paintSteel") {
        for (k = [1 : 4]) cb([-0.56, YF, FL[k] - 0.032], [0.56, YBK + 0.01, FL[k]], 0.01);
        cb([-0.56, YF, FL[4] + PZ - 0.032], [0.56, YBK + 0.01, H - 0.1], 0.01);
        for (i = [1 : 4]) let(x = (i - 2.5) * PX) cb([x - 0.019, YF, FL[0]], [x + 0.019, YBK + 0.01, H - 0.1], 0.007);
    }
    P("metal") for (s = SLOTS) translate([s[0][0], s[0][1], s[0][2] - PED]) cylinder(r = 0.072, h = PED, $fn = 8);
    P("rubber") for (s = SLOTS) translate([s[0][0], YBK - 0.006, s[0][2] + 0.155]) cube([0.19, 0.012, 0.33], center = true);
    P("glow") for (s = SLOTS) {
        translate([s[0][0], YBK - 0.014, s[0][2] + 0.17]) cube([0.12, 0.006, 0.24], center = true);
        translate([s[0][0], YF + 0.002, s[0][2] - PED - 0.016]) cube([0.15, 0.006, 0.02], center = true);
    }
    for (s = [-1, 1]) {
        post(s * (W / 2 - 0.022), 0.022, -D / 2, D / 2, H - 0.1, 0.1, [], s);
        P("accent") fplate(s * (W / 2 - 0.022) - 0.018, FL[0] + 0.02, s * (W / 2 - 0.022) + 0.018, H - 0.16, -D / 2, 0.016, 0.005);
        P("metal") cb([s * (W / 2 - 0.022) - 0.022, -D / 2, s > 0 ? 0.62 : 1.36], [s * (W / 2 - 0.022) + 0.022, -D / 2 + 0.06, (s > 0 ? 0.62 : 1.36) + 0.12], 0.01);
        arm_side(s, s * W / 2, -D / 2, D / 2, H - 0.16, s > 0 ? 0 : 3);
    }
    // the crest is a front fascia only: the top row of gauntlets reaches z 2.068 behind it
    crest("gable", W, 0.1, 2.0, H, [2.025, 2.125], -0.15);
    status(0.49, 2.05, -D / 2, 0.036);
}

fx_main();
