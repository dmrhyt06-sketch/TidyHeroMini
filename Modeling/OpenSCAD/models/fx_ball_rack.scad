// fx_ball_rack - 2.2 x 2.3 x 0.6. Medicine-ball towers: five columns of five balls, each ball sitting on a
// small cup pad at the end of a steel arm and framed by a horizontal light halo; a dark back spine per
// column, hero-color header, side-post bands and base fascia.
// Item: medicine_ball (up to 0.36 dia). itemEuler (0,0,0), anchor bottom = lowest point on the pad.
include <fx_lib.scad>
part = "all";

ID = "fx_ball_rack"; FAMILY = "medicine_ball"; ANCHOR = "bottom"; IE = [0, 0, 0];
IB = [0.36, 0.36, 0.36]; SIZE = [2.2, 2.3, 0.6];
W = 2.2; H = 2.3; D = 0.6;
PX = 0.42; YC = -0.06;                         // column pitch, ball center line (OpenSCAD Y)
LV = [for (k = [0 : 4]) 0.26 + 0.395 * k];      // pad tops
SLOTS = [for (k = [4 : -1 : 0]) for (i = [0 : 4]) [[(i - 2) * PX, YC, LV[k]], [0, 0, 0]]];

module item() translate([0, 0, 0.18]) sphere(0.18 - e, $fn = 32);

module fixture() {
    for (i = [0 : 4]) let(x = (i - 2) * PX) {
        P("suitDark") translate([x, 0.2, 0]) soft(0.07, 0.07, H - 0.12, 0.008, 0.004);                  // spine
        for (z = LV) {
            P("metal") {
                boxab([x - 0.015, YC, z - 0.022], [x + 0.015, 0.17, z - 0.006]);                          // arm
                translate([x, YC, z - 0.012]) cylinder(r = 0.05, h = 0.012, $fn = 14);                     // pad
                for (sx = [-1, 1]) rod([x + sx * 0.2 * cos(60), YC + 0.2 * sin(60), z + 0.045], [x + sx * 0.03, 0.17, z + 0.045], 0.007, 6);
            }
            P("glow") translate([x, YC, z + 0.04]) ring(0.195, 0.205, 0.01, 32);
        }
        P("glow") translate([x, 0.2 - 0.037, H / 2 - 0.06]) cube([0.014, 0.006, H - 0.4], center = true);
    }
    fx_header(W, 0.1, H - 0.12, 0.12, 0.18);
    P("suitDark") {
        translate([0, 0.02, 0]) soft(W - 0.04, D - 0.04, 0.06, 0.01, 0.005);
        for (sx = [-1, 1]) translate([sx * (W / 2 - 0.03), 0.13, 0]) soft(0.06, 0.2, H - 0.12, 0.008, 0.004);
    }
    P("accent") {
        translate([0, -D / 2 + 0.018, 0.03]) cube([W - 0.1, 0.01, 0.035], center = true);
        for (sx = [-1, 1]) translate([sx * (W / 2 - 0.03), 0.03 - 0.004, (H - 0.12) / 2]) cube([0.04, 0.008, H - 0.3], center = true);
    }
}
fx_main();
