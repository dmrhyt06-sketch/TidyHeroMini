// fx_crystal_steps - 2.2 x 1.37 x 1.0. Energy crystal grandstand: five full-width steps rising toward the back (5 x 5),
// one crystal cut per step, the tallest (spire) on the top step at the back (g0) down to the cut gem at the front (g4).
// Every step has a hero-color band on its riser and a painted hex pad (1 cm wider than the crystals' hex plinth, flat to
// the front) under each crystal; a back wall with a header beam (status LED + category band) closes the stand.
// Item: energy_crystal (modeled standing on its hex plinth, up to 0.17 x 0.39 x 0.165). itemEuler (0,0,0), anchor bottom = pad top.
include <fx_lib.scad>
part = "all";

ID = "fx_crystal_steps"; FAMILY = "energy_crystal"; ANCHOR = "bottom"; IE = [0, 0, 0];
IB = [0.17, 0.39, 0.165]; SIZE = [2.2, 1.37, 1.0];
W = 2.2; D = 1.0; PX = 0.44; RY = 0.19; Y0 = -0.405; Z0 = 0.30; RZ = 0.12; PAD = 0.004;
function rowY(k) = Y0 + k * RY;            // k = 0 front (g4) .. 4 back (g0)
function rowZ(k) = Z0 + k * RZ;            // step top
// slot order: back row (g0) first, then toward the front
SLOTS = [for (k = [4 : -1 : 0]) for (i = [0 : 4]) [[(i - 2) * PX, rowY(k), rowZ(k) + PAD], [0, 0, 0]]];
WALL = 0.44;                               // back wall front face (Y)

module item() translate([0, 0, e]) linear_extrude(0.39 - 2 * e) circle(0.084 - e, $fn = 6);

module fixture() {
    P("suitDark") {
        soft(W, D, 0.05, 0.02, 0.008);                                                      // platform
        for (k = [0 : 4]) let(y0 = rowY(k) - 0.085)                                          // steps
            translate([0, (y0 + WALL) / 2, 0.04]) soft(W - 0.02, WALL - y0, rowZ(k) - 0.04, 0.012, 0.008);
        translate([0, (WALL + D / 2) / 2, 0.04]) soft(W - 0.02, D / 2 - WALL + 0.0, 1.25 - 0.04, 0.008, 0.004);  // back wall
    }
    fx_header(W, 0.08, 1.25, 0.12, 0.46);
    P("accent") for (k = [0 : 4]) translate([0, rowY(k) - 0.085 - 0.003, rowZ(k) - 0.03])      // riser bands
        cube([W - 0.08, 0.008, 0.03], center = true);
    P("glow") {
        for (s = SLOTS) translate([s[0][0], s[0][1], s[0][2] - PAD - 0.002]) cylinder(r = 0.094, h = PAD + 0.002, $fn = 6);   // hex pad, flat to the front
        translate([0, -D / 2 - 0.002, 0.025]) cube([W - 0.08, 0.006, 0.01], center = true);
    }
}

fx_main();
