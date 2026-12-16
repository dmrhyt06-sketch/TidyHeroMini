// credenza_drawer — 0.85 x 0.155 x 0.40. Front face at y = -0.2. Inner floor top at 0.01;
// inner space x +-0.39, y -0.18..0.19.
include <../lib/rounded.scad>
part = "all";

FW = 0.85; FH = 0.155; D = 0.40;
TW = 0.8; TH = 0.11; T = 0.01;
P("lightWood") translate([0, -D / 2 + 0.01, 0]) wallbox(FW, FH, 0.02, 0.008, 0.004);
P("wood") {
    translate([-TW / 2, -D / 2 + 0.02, 0]) cube([TW, D - 0.02, T]);
    for (s = [-1, 1]) translate([s > 0 ? TW / 2 - T : -TW / 2, -D / 2 + 0.02, 0]) cube([T, D - 0.02, TH]);
    translate([-TW / 2, D / 2 - T, 0]) cube([TW, T, TH]);
}
P("metal") translate([0, -D / 2 - 0.01, FH * 0.55]) hull() for (s = [-1, 1]) translate([s * 0.05, 0, 0]) sphere(r = 0.009, $fn = 14);
