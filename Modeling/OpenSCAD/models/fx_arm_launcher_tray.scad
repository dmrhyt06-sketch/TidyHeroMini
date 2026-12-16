// fx_arm_launcher_tray - armory build of fx_launcher_tray: same box, anchor and 25 slots. A stepped gadget console:
// hero-color cheeks with bolted plates, five steps of pins in hex sockets, service door + fat vent below, status
// board and an angled hood at the back.
include <arm_lib.scad>
part = "all";

ID = "fx_arm_launcher_tray"; FAMILY = "wrist_launcher"; ANCHOR = "bottom"; IE = [0, 0, 0];
IB = [0.103, 0.137, 0.132]; SIZE = [1.2, 1.6, 0.7];
W = 1.2; H = 1.6; D = 0.7;
PX = 0.2; PY = 0.135;
RY = [for (k = [0 : 4]) -0.275 + k * PY];
RZ = [for (k = [0 : 4]) 0.80 + k * 0.09];
SLOTS = [for (k = [4 : -1 : 0]) for (i = [0 : 4]) [[(i - 2) * PX, RY[k], RZ[k]], [0, 0, 0]]];
PIN = 0.01;

module item() {
    difference() {
        translate([0, 0.012, e]) cylinder(r = 0.048 - e, h = 0.137 - 2 * e, $fn = 24);
        translate([0, 0.012, -0.01]) cylinder(r = 0.034 + e, h = 0.2, $fn = 24);
    }
    translate([0, -0.048, 0.07]) cube([0.06, 0.036 - 2 * e, 0.1], center = true);
}

CH = 0.06;
module fixture() {
    IX = W / 2 - CH;
    FF = -D / 2;
    P("rubber") cb([-W / 2 + 0.03, FF + 0.05, 0], [W / 2 - 0.03, D / 2 - 0.01, 0.09], 0.006);
    P("paintSteel") cb([-IX, RY[0] - PY / 2, 0.07], [IX, D / 2 - 0.02, RZ[0]], 0.02);
    P("suitDark") {
        for (k = [1 : 4]) cb([-IX, RY[k] - PY / 2, 0.5], [IX, D / 2 - 0.02, RZ[k]], 0.014);
        cb([-W / 2 + 0.02, D / 2 - 0.02, 0.07], [W / 2 - 0.02, D / 2, H - 0.1], 0.006);
    }
    // service door + vent
    P("suitDark") frame4(-0.5, 0.12, 0.1, 0.72, FF, 0.022, 0.05);
    P("rubber") fplate(-0.46, 0.16, 0.06, 0.68, FF + 0.006, 0.01, 0.002);
    P("metal") louvre(-0.42, 0.2, 0.02, 0.5, FF, 3, 0.016);
    P("red") fplate(-0.42, 0.55, -0.16, 0.64, FF, 0.016, 0.008);
    status(-0.05, 0.595, FF - 0.0 + 0.004, 0.034);
    // gauge box + big bolts
    P("suitDark") frame4(0.16, 0.38, 0.5, 0.72, FF, 0.022, 0.045);
    P("glow") fplate(0.205, 0.425, 0.455, 0.675, FF + 0.006, 0.006, 0);
    P("metal") bolts([[0.2, 0.22], [0.33, 0.22], [0.46, 0.22]], FF, 0.028, 0.012);
    warn_plate(0.16, 0.09, 0.5, 0.17, FF);

    P("accent") for (s = [-1, 1]) translate([s * (W / 2 - CH / 2 - 0.004), 0, 0]) rotate([90, 0, 90]) linear_extrude(CH - 0.008, center = true)
        polygon([[-D / 2 + 0.012, 0.09], [-D / 2 + 0.012, RZ[0] - 0.02], [-D / 2 + 0.06, RZ[0] + 0.035],
                 [RY[4] - PY / 2, RZ[4] + 0.035], [D / 2 - 0.09, H - 0.11], [D / 2, H - 0.11], [D / 2, 0.09]]);
    P("paintSteel") for (s = [-1, 1]) translate([s * (W / 2 - 0.005), 0, 0]) rotate([90, 0, 90]) linear_extrude(0.01, center = true)
        polygon([[-0.28, 0.14], [0.26, 0.14], [0.3, 0.18], [0.3, 0.74], [0.26, 0.78], [-0.24, 0.78], [-0.28, 0.74]]);
    P("rubber") for (s = [-1, 1]) cb([s * (W / 2 - CH / 2) - CH / 2, -D / 2, 0], [s * (W / 2 - CH / 2) + CH / 2, -D / 2 + 0.09, 0.14], 0.02);
    P("metal") for (s = [-1, 1]) let(z = s > 0 ? 0.42 : 0.26) cb([s * (W / 2 - CH / 2) - CH / 2, -D / 2, z], [s * (W / 2 - CH / 2) + CH / 2, -D / 2 + 0.07, z + 0.11], 0.012);

    // status board at the back
    P("rubber") fplate(-0.42, 1.325, 0.42, 1.485, D / 2 - 0.046, 0.016, 0.01);
    P("glow") fplate(-0.37, 1.36, 0.06, 1.45, D / 2 - 0.052, 0.008, 0);
    P("red") for (x = [0.17, 0.31]) translate([x, D / 2 - 0.036, 1.405]) rotate([90, 0, 0]) cylinder(r = 0.04, h = 0.018, $fn = 6);

    P("metal") for (s = SLOTS) translate([s[0][0], s[0][1] + PIN, s[0][2] - 0.005]) cylinder(r1 = 0.018, r2 = 0.014, h = 0.065, $fn = 6);
    P("glow") for (s = SLOTS) translate([s[0][0], s[0][1] + PIN, s[0][2] - 0.002]) ring(0.022, 0.044, 0.0032, 6);
    P("glow") for (k = [0 : 4]) cb([-IX + 0.012, RY[k] - PY / 2 - 0.004, RZ[k] - 0.034], [IX - 0.012, RY[k] - PY / 2 + 0.004, RZ[k] - 0.012], 0);
    crest("arch", W, 0.1, H - 0.14, H, [H - 0.115, H - 0.03], D / 2 - 0.05);
}

fx_main();
