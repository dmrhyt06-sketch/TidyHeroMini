// fx_blade_board - 2.0 x 2.1 x 0.6. Shadow board: a tall dark panel with a 5 x 5 grid of lit outline frames
// (corner ticks + rounded outline) and a magnetic mount puck in each; the throwing blades hang flat on the
// pucks, face out. Hero-color frame and nameplate, light lines top and bottom, splayed feet.
// Item: throwing_blade (modeled lying flat, up to 0.288 x 0.024 x 0.229). itemEuler (-90,0,0) turns its face
// to the front (its +Y edge goes up); anchor back = its back face on the puck front (slot point).
include <fx_lib.scad>
part = "all";

ID = "fx_blade_board"; FAMILY = "throwing_blade"; ANCHOR = "back"; IE = [-90, 0, 0];
IB = [0.288, 0.024, 0.229]; SIZE = [2.0, 2.1, 0.6];
W = 2.0; D = 0.6; H = 2.1;
PF = -0.02;                        // panel front face (OpenSCAD Y)
PK = 0.012;                        // puck thickness
CX = [for (i = [0 : 4]) (i - 2) * 0.36];
RZ = [for (j = [0 : 4]) 0.55 + j * 0.3];
SLOTS = [for (z = RZ) for (x = CX) [[x, PF - PK, z], [0, 0, 0]]];

module item() translate([0, 0, e]) linear_extrude(0.024 - 2 * e) rr2(0.288 - 2 * e, 0.229 - 2 * e, 0.06);

module outline(w, h, t) difference() { rr2(w, h, 0.05); rr2(w - 2 * t, h - 2 * t, 0.05 - t); }
module fixture() {
    P("suitDark") {
        boxab([-W / 2 + 0.04, PF, 0.30], [W / 2 - 0.04, PF + 0.06, H - 0.1]);            // panel
        for (sx = [-1, 1]) {
            translate([sx * 0.78, 0, 0]) soft(0.08, D, 0.05, 0.01, 0.005);                  // feet
            translate([sx * 0.78, PF + 0.03, 0]) soft(0.08, 0.06, 0.32, 0.006, 0.003);      // legs
        }
        boxab([-0.82, PF + 0.005, 0.24], [0.82, PF + 0.055, 0.30]);                        // lower rail
    }
    fx_header(W, 0.1, H - 0.1, 0.1, PF + 0.03);
    P("accent") translate([0, PF - 0.004, 0.30]) rotate([90, 0, 0]) translate([0, 0, -0.004]) linear_extrude(0.008)
        translate([0, (H - 0.4) / 2]) outline(W - 0.08, H - 0.4, 0.035);
    P("metal") for (s = SLOTS) translate([s[0][0], PF, s[0][2]]) rotate([90, 0, 0]) cylinder(r = 0.035, h = PK, $fn = 14);
    P("glow") {
        for (s = SLOTS) translate([s[0][0], PF - 0.003, s[0][2]]) rotate([90, 0, 0]) translate([0, 0, -0.003])
            linear_extrude(0.006) { outline(0.32, 0.262, 0.008, $fn = 8); for (a = [0, 90, 180, 270]) rotate(a) translate([0.15, 0]) square([0.03, 0.008], center = true); }
        translate([0, PF - 0.003, 0.36]) cube([W - 0.2, 0.006, 0.012], center = true);
    }
}

fx_main();
