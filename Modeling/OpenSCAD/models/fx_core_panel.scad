// fx_core_panel - 1.68 x 1.69 x 0.5. Battery charging wall: a tall hexagonal board with 25 horizontal battery clips
// in five rows of five (one battery size per row, biggest at the bottom). Each slot = a steel contact strip with two
// spring clips (fingers above and below the battery, sized per row) and a painted "+" mark at the + end.
// Hero-color hexagon frame, light line along the base.
// Item: power_core = battery (modeled lying along X, "+" end at +X, up to 0.20 x 0.093 x 0.113). itemEuler (-90,0,0)
// turns its top to the front (its +Y side up); anchor back = its underside on the contact strip (slot point).
include <fx_lib.scad>
part = "all";

ID = "fx_core_panel"; FAMILY = "power_core"; ANCHOR = "back"; IE = [-90, 0, 0];
IB = [0.20, 0.093, 0.113]; SIZE = [1.68, 1.69, 0.5];
W = 1.68; H = 1.69; D = 0.5;
PX = 0.225; PZ = 0.195; PF = 0.0; BOSS = 0.014; Z0 = 0.55;
// per row (g0 bottom .. g4 top): battery length (X), vertical extent on the board (item Y), protrusion (item Z)
BAT = [[0.199, 0.090, 0.093], [0.181, 0.098, 0.087], [0.160, 0.085, 0.061], [0.139, 0.113, 0.063], [0.096, 0.071, 0.078]];
SLOTS = [for (k = [0 : 4]) for (i = [0 : 4]) [[(i - 2) * PX, PF - BOSS, Z0 + k * PZ], [0, 0, 0]]];
ZC = Z0 + 2 * PZ;                       // board center height

module item() translate([0, 0, e]) linear_extrude(0.093 - 2 * e) square([0.20 - 2 * e, 0.113 - 2 * e], center = true);

module hex2d(r) rotate(30) circle(r, $fn = 6);
module clipset(x, z, b) {
    L = b[0]; dv = b[1]; hp = b[2];
    P("metal") {
        translate([x - L * 0.36, PF - BOSS, z - dv * 0.22]) cube([L * 0.72, BOSS + 0.002, dv * 0.44]);       // contact strip
        for (sx = [-1, 1]) for (sz = [-1, 1]) let(xc = x + sx * L * 0.27)                                    // spring fingers
            hull() {
                translate([xc - 0.012, PF - 0.004, z + sz * (dv / 2 + 0.006) - 0.005]) cube([0.024, 0.006, 0.010]);
                translate([xc - 0.011, PF - BOSS - hp * 0.62, z + sz * (dv / 2 + 0.010) - 0.0045]) cube([0.022, 0.006, 0.009]);
            }
    }
    P("glow") translate([x + L / 2 - 0.012, PF - 0.003, z + dv / 2 + 0.030]) {                               // painted "+"
        translate([-0.012, 0, -0.004]) cube([0.024, 0.004, 0.008]);
        translate([-0.004, 0, -0.012]) cube([0.008, 0.004, 0.024]);
    }
}
module fixture() {
    P("suitDark") {
        translate([0, PF, ZC]) rotate([-90, 0, 0]) linear_extrude(0.05) rotate(90) offset(r = 0.04) hex2d(0.80);  // board
        for (sx = [-1, 1]) {
            translate([sx * 0.45, 0, 0]) soft(0.09, D, 0.05, 0.01, 0.005);
            translate([sx * 0.45, PF + 0.03, 0]) soft(0.09, 0.06, 0.4, 0.006, 0.003);
        }
    }
    P("accent") translate([0, PF - 0.006, ZC]) rotate([-90, 0, 0]) linear_extrude(0.012) rotate(90)
        difference() { offset(r = 0.04) hex2d(0.80); offset(r = 0.04) hex2d(0.765); }
    for (k = [0 : 4]) for (i = [0 : 4]) clipset((i - 2) * PX, Z0 + k * PZ, BAT[k]);
    P("glow") translate([0, PF - 0.003, ZC - 0.69]) cube([0.6, 0.006, 0.012], center = true);
}

fx_main();
