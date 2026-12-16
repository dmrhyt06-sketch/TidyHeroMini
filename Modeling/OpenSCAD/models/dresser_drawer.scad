// dresser_drawer — 1.13 x 0.245 x 0.46. One drawer for the dresser. Front face at y = -0.23.
// Inner floor top at 0.012; inner space x +-0.53, y -0.205..0.215.
include <../lib/rounded.scad>
part = "all";

FW = 1.13; FH = 0.245; D = 0.46;
TW = 1.09; TH = 0.18; T = 0.012;
P("lightWood") translate([0, -D / 2 + 0.01, 0]) wallbox(FW, FH, 0.02, 0.01, 0.004);       // front panel
P("wood") {
    translate([-TW / 2, -D / 2 + 0.02, 0]) cube([TW, D - 0.02, T]);                       // floor
    for (s = [-1, 1]) translate([s > 0 ? TW / 2 - T : -TW / 2, -D / 2 + 0.02, 0]) cube([T, D - 0.02, TH]);
    translate([-TW / 2, D / 2 - T, 0]) cube([TW, T, TH]);                                  // back
}
P("metal") translate([0, -D / 2 - 0.012, FH * 0.55]) hull() {
    for (s = [-1, 1]) translate([s * 0.06, 0, 0]) sphere(r = 0.011, $fn = 14);
}
