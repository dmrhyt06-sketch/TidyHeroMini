// fx_arm_polearm_rack - armory build of fx_polearm_rack: same box, anchor and 25 slots. Stepped crest, stepped base with
// hex sockets, heavy guide beam, towers that step in above it to clear the blades, a fat red feed pipe on the back wall.
include <arm_lib.scad>
part = "all";

ID = "fx_arm_polearm_rack"; FAMILY = "polearm"; ANCHOR = "bottom"; IE = [0, 0, 90];
IB = [1.70, 0.088, 0.24]; SIZE = [2.4, 2.3, 0.62];
W = 2.4; D = 0.62; H = 2.3;
PX = 0.175; YF = -0.13; YB = 0.14; ZF = 0.25; ZB = 0.33; ZC = 1.13;
function yaw(x) = x < -0.01 ? 20 : x > 0.01 ? -20 : 0;
SLOTS = concat([for (i = [0 : 12]) let(x = (i - 6) * PX) [[x, YF, ZF], [0, yaw(x), 0]]],
               [for (i = [0 : 11]) let(x = (i - 5.5) * PX) [[x, YB, ZB], [0, yaw(x), 0]]]);

module item() {
    translate([0, 0, 0.044]) rotate([0, 90, 0]) cylinder(r = 0.022 - e, h = 1.7 - 2 * e, center = true, $fn = 12);
    translate([0.65, 0, 0.044]) cube([0.4 - 2 * e, 0.24 - 2 * e, 0.04 - 2 * e], center = true);
}

module fixture() {
    IW = W - 0.2;
    arm_plinth(IW, D, ZF, 0, true);
    P("suitDark") cb([-IW / 2, 0.0, ZF - 0.02], [IW / 2, D / 2, ZB], 0.03);
    P("accent") fplate(-IW / 2 + 0.05, ZB - 0.07, IW / 2 - 0.05, ZB - 0.014, -0.004, 0.016, 0.006);
    P("glow") for (s = SLOTS) translate([s[0][0], s[0][1], s[0][2] - 0.002]) ring(0.03, 0.058, 0.0035, 6);

    // guide beam
    P("paintSteel") difference() {
        cb([-1.095, -D / 2 + 0.02, ZC - 0.07], [1.095, D / 2 - 0.02, ZC], 0.024);
        for (s = SLOTS) translate([s[0][0], s[0][1], ZC - 0.09]) cylinder(r = 0.072, h = 0.14, $fn = 6);   // wide: on some polearms the shaft sits off the box center
    }
    P("accent") fplate(-1.05, ZC - 0.06, 1.05, ZC - 0.012, -D / 2 + 0.012, 0.016, 0.006);

    // back wall: light panels between mid ribs, feed pipe with clamps
    P("paintSteel") cb([-1.09, D / 2 - 0.03, ZB], [1.09, D / 2, H - 0.14], 0.006);
    P("suitDark") for (x = [-0.76, 0, 0.76]) cb([x - 0.05, D / 2 - 0.04, ZB], [x + 0.05, D / 2, H - 0.14], 0.016);
    P("rubber") for (x = [-0.38, 0.38]) fplate(x - 0.26, 1.2, x + 0.26, 1.98, D / 2 - 0.036, 0.012, 0.006);
    P("red") cable([[-0.92, 0.268, ZB], [-0.92, 0.268, 0.94], [-0.74, 0.268, 1.0]], 0.026);
    P("metal") clamp([-0.92, 0.27, 0.62], 0.08, 0.08, 0.05);

    for (s = [-1, 1]) {
        post(s * 1.145, 0.055, -D / 2, D / 2, 1.44, 0, [0.3, 1.02], s);
        post(s * 1.174, 0.026, -D / 2, D / 2, H - 0.1, 1.40, [], s);
        P("paintSteel") hull() {        // shoulder where the tower steps in
            cb([s * 1.145 - 0.055 + (s < 0 ? LAYER : 0), -D / 2 + LAYER, 1.40], [s * 1.145 + 0.055 - (s > 0 ? LAYER : 0), D / 2, 1.42], 0);
            cb([s * 1.174 - 0.026 + (s < 0 ? LAYER : 0), -D / 2 + LAYER, 1.40], [s * 1.174 + 0.026 - (s > 0 ? LAYER : 0), D / 2, 1.52], 0);
        }
        arm_side(s, s * W / 2, -D / 2, D / 2, H - 0.18, s > 0 ? 1 : 3);
    }
    status(-1.145, 0.86, -D / 2 - 0.0 + 0.004, 0.04);
    crest("step", W, D, 2.14, H, [2.16, 2.27], 0, -0.98);
}

fx_main();
