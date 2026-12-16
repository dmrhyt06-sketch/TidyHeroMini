// fx_hammer_rack - 2.0 x 2.25 x 0.62. Hammer wall: three tiers of hammers hanging head-down from steel forks
// (the pommel rests on the fork, the handle drops between its prongs), alternating on a front and a back rail
// so the wide heads can overlap in rhythm (9 + 8 + 8). A light line on the back panel marks every slot.
// Item: war_hammer, upright variants (head down, pommel up; up to 0.28 x 0.55 x 0.27). itemEuler (0,0,0),
// anchor top = the pommel top at the slot point (fork 5.2 cm below it).
include <fx_lib.scad>
part = "all";

ID = "fx_hammer_rack"; FAMILY = "war_hammer"; ANCHOR = "top"; IE = [0, 0, 0];
IB = [0.28, 0.549, 0.272]; SIZE = [2.0, 2.25, 0.62];
W = 2.0; D = 0.62; H = 2.25;
YF = -0.16; YB = 0.13; RF = -0.075; RB = 0.215;      // slot rows and their rails (OpenSCAD Y)
TZ = [2.03, 1.40, 0.83];
FK = 0.052;                                          // fork top below the slot point
// tier 0: 9 alternating; tiers 1, 2: 4 front (+-0.18, +-0.54) and 4 back (+-0.36, +-0.72)
SLOTS = concat(
    [for (i = [0 : 8]) [[(i - 4) * 0.18, i % 2 == 0 ? YF : YB, TZ[0]], [0, 0, 0]]],
    [for (t = [1, 2]) for (x = [-0.72, -0.54, -0.36, -0.18, 0.18, 0.36, 0.54, 0.72])
        [[x, (abs(x) == 0.18 || abs(x) == 0.54) ? YF : YB, TZ[t]], [0, 0, 0]]]);

module item() {
    translate([0, 0, 0.075]) cube([0.28 - 2 * e, 0.272 - 2 * e, 0.15 - 2 * e], center = true);
    translate([0, 0, 0.15]) cylinder(r = 0.022 - e, h = 0.37, $fn = 12);
    translate([0, 0, 0.523]) sphere(0.026 - e, $fn = 12);
}

// steel fork under the pommel: arm from the rail, a bridge behind the handle, two prongs either side of it
module fork(s) {
    x = s[0][0]; y = s[0][1]; z = s[0][2] - FK;
    r = y < 0 ? RF : RB;
    P("metal") {
        boxab([x - 0.012, y + 0.03, z - 0.018], [x + 0.012, r, z]);
        boxab([x - 0.042, y + 0.03, z - 0.018], [x + 0.042, y + 0.046, z]);
        for (sx = [-1, 1]) {
            boxab([x + sx * 0.034 - 0.008, y - 0.035, z - 0.018], [x + sx * 0.034 + 0.008, y + 0.04, z]);
        }
    }
}
module fixture() {
    for (s = SLOTS) fork(s);
    P("metal") for (z = TZ) {
        translate([0, RF, z - FK - 0.009]) xrod(W - 0.08, 0.012, 8);
        translate([0, RB, z - FK - 0.009]) xrod(W - 0.08, 0.012, 8);
    }
    P("suitDark") {
        boxab([-W / 2 + 0.04, D / 2 - 0.025, 0.06], [W / 2 - 0.04, D / 2, H - 0.12]);               // back panel
        boxab([-W / 2 + 0.05, -D / 2 + 0.04, 0], [W / 2 - 0.05, D / 2, 0.06]);                      // base
        for (sx = [-1, 1]) translate([sx * (W / 2 - 0.025), 0, 0]) soft(0.05, D, H - 0.12, 0.008, 0.004);
    }
    fx_header(W, D, H - 0.12, 0.12);
    P("accent") for (sx = [-1, 1]) translate([sx * (W / 2 - 0.025), -D / 2 - 0.003, (H - 0.12) / 2]) cube([0.03, 0.006, H - 0.3], center = true);
    P("glow") {
        for (s = SLOTS) translate([s[0][0], D / 2 - 0.027, s[0][2] - 0.33]) cube([0.012, 0.006, 0.42], center = true);
        for (z = TZ) translate([0, D / 2 - 0.027, z - 0.02]) cube([W - 0.14, 0.006, 0.01], center = true);
        translate([0, -D / 2 + 0.035, 0.05]) cube([W - 0.14, 0.01, 0.012], center = true);
    }
}

fx_main();
