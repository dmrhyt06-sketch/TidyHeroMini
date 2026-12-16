// fx_launcher_tray - 1.2 x 1.6 x 0.7. Gadget console: five lit steps rising to the back (0.80 -> 1.16 m),
// each with five forearm pins in glowing sockets; a wrist launcher slides its cuff over a pin. Hero-color side
// cheeks and nameplate on a back panel, light lines along every step edge.
// Item: wrist_launcher (modeled standing on its cuff, device on the -Y side, up to 0.103 x 0.137 x 0.132).
// itemEuler (0,0,0), anchor bottom = cuff bottom on the step (the cuff axis sits ~1 cm behind the box
// center because the device sticks out front, so the pin is set 1 cm back).
include <fx_lib.scad>
part = "all";

ID = "fx_launcher_tray"; FAMILY = "wrist_launcher"; ANCHOR = "bottom"; IE = [0, 0, 0];
IB = [0.103, 0.137, 0.132]; SIZE = [1.2, 1.6, 0.7];
W = 1.2; H = 1.6; D = 0.7;
PX = 0.2; PY = 0.135;
RY = [for (k = [0 : 4]) -0.275 + k * PY];
RZ = [for (k = [0 : 4]) 0.80 + k * 0.09];
SLOTS = [for (k = [4 : -1 : 0]) for (i = [0 : 4]) [[(i - 2) * PX, RY[k], RZ[k]], [0, 0, 0]]];
PIN = 0.01;          // pin offset behind the slot point (OpenSCAD +Y)

module item() {      // cuff tube around the axis (1.2 cm behind box center) + device block in front
    difference() {
        translate([0, 0.012, e]) cylinder(r = 0.048 - e, h = 0.137 - 2 * e, $fn = 24);
        translate([0, 0.012, -0.01]) cylinder(r = 0.034 + e, h = 0.2, $fn = 24);
    }
    translate([0, -0.048, 0.07]) cube([0.06, 0.036 - 2 * e, 0.1], center = true);
}

module fixture() {
    P("suitDark") {
        for (k = [0 : 4]) difference() {
            boxab([-W / 2 + 0.04, RY[k] - PY / 2, 0], [W / 2 - 0.04, D / 2 - 0.02, RZ[k]]);
            for (i = [0 : 4]) translate([(i - 2) * PX, RY[k] + PIN, RZ[k] - 0.004]) ring(0.019, 0.029, 0.01, 12);
        }
        boxab([-W / 2 + 0.04, D / 2 - 0.02, 0], [W / 2 - 0.04, D / 2, H - 0.1]);          // back panel
    }
    fx_header(W, 0.06, H - 0.1, 0.1, D / 2 - 0.03);
    P("accent") for (sx = [-1, 1]) translate([sx * (W / 2 - 0.02), 0, 0]) rotate([90, 0, 90]) linear_extrude(0.04, center = true)
        polygon([[RY[0] - PY / 2, 0], [RY[0] - PY / 2, RZ[0] + 0.02], [RY[4] - PY / 2, RZ[4] + 0.02], [D / 2 - 0.02, RZ[4] + 0.2], [D / 2 - 0.02, 0]]);
    P("metal") for (s = SLOTS) translate([s[0][0], s[0][1] + PIN, s[0][2] - 0.005]) {
        cylinder(r = 0.013, h = 0.055, $fn = 10);
        translate([0, 0, 0.055]) sphere(0.013, $fn = 8);
    }
    P("glow") {
        for (s = SLOTS) translate([s[0][0], s[0][1] + PIN, s[0][2] - 0.0035]) ring(0.0195, 0.0285, 0.0025, 12);
        for (k = [0 : 4]) translate([0, RY[k] - PY / 2 - 0.003, RZ[k] - 0.012]) cube([W - 0.1, 0.006, 0.01], center = true);
    }
}

fx_main();
