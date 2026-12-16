// fx_cell_dock - 1.35 x 2.1 x 0.45. Microscope bench shelves: a tall backplate with five full-width bench shelves
// (one microscope size per shelf, biggest at the bottom, shelf spacing grows with the item height), each on two
// steel brackets, a painted bench mat under every microscope and a painted edge strip on the shelf nose.
// Hero-color side rails and nameplate.
// Item: power_cell = microscope (modeled standing, up to 0.19 x 0.315 x 0.13). itemEuler (0,0,0), anchor bottom = mat top.
include <fx_lib.scad>
part = "all";

ID = "fx_cell_dock"; FAMILY = "power_cell"; ANCHOR = "bottom"; IE = [0, 0, 0];
IB = [0.19, 0.315, 0.13]; SIZE = [1.35, 2.1, 0.45];
W = 1.35; H = 2.1; D = 0.45;
PX = 0.245; YI = -0.1; PF = 0.0; YF = -0.19; ST = 0.032; MAT = 0.003;   // pitch, item Y, backplate front, shelf nose, shelf thickness
FL = [0.27, 0.66, 1.02, 1.35, 1.64];                                    // shelf tops, g0 (bottom) .. g4
SLOTS = [for (k = [4 : -1 : 0]) for (i = [0 : 4]) [[(i - 2) * PX, YI, FL[k] + MAT], [0, 0, 0]]];

module item() translate([0, 0, e]) linear_extrude(0.315 - 2 * e) square([0.19 - 2 * e, 0.13 - 2 * e], center = true);

module shelf(z) {
    P("suitDark") translate([0, (YF + PF) / 2, z - ST]) soft(W - 0.14, PF - YF, ST, 0.012, 0.008);
    P("metal") for (sx = [-1, 1]) translate([sx * 1.5 * PX, 0, z - ST]) hull() {                         // brackets, between two columns
        translate([-0.009, YF + 0.03, -0.004]) cube([0.018, PF - YF - 0.03 + 0.002, 0.004]);
        translate([-0.009, PF - 0.004, -0.12]) cube([0.018, 0.006, 0.004]);
    }
    P("glow") {
        translate([0, YF - 0.003, z - ST / 2]) cube([W - 0.18, 0.006, 0.012], center = true);              // nose strip
        for (i = [0 : 4]) translate([(i - 2) * PX, YI, z - 0.001]) linear_extrude(MAT + 0.001) rr2(0.205, 0.145, 0.03);  // bench mats
    }
}
module fixture() {
    for (z = FL) shelf(z);
    P("suitDark") {
        boxab([-W / 2 + 0.06, PF, 0.08], [W / 2 - 0.06, PF + 0.05, H - 0.1]);                // backplate
        boxab([-W / 2 + 0.06, -D / 2, 0], [W / 2 - 0.06, D / 2, 0.08]);                     // base
        for (sx = [-1, 1]) translate([sx * (W / 2 - 0.035), 0.02, 0]) soft(0.07, 0.16, H - 0.1, 0.01, 0.005);
    }
    fx_header(W, 0.2, H - 0.1, 0.1, 0.02);
    P("accent") for (sx = [-1, 1]) translate([sx * (W / 2 - 0.035), -0.06 - 0.004, H / 2]) cube([0.05, 0.008, H - 0.3], center = true);
}

fx_main();
