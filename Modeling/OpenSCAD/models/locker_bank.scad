// locker_bank — 1.2 x 1.9 x 0.5. Three hero lockers with vented doors and colored name strips.
include <../lib/rounded.scad>
part = "all";

W = 1.2; D = 0.5; H = 1.9; LW = W / 3;
P("metal") {
    translate([0, 0.01, 0.08]) soft(W, D - 0.02, H - 0.08, 0.01, 0.006);             // body
    translate([0, 0.02, 0]) soft(W - 0.04, D - 0.06, 0.08, 0.01, 0.004);             // plinth
}
P("white") for (i = [0 : 2]) translate([-W / 2 + LW * (i + 0.5), -D / 2 + 0.01, 0.1]) wallbox(LW - 0.02, H - 0.13, 0.02, 0.01, 0.005);
P("dark") for (i = [0 : 2], v = [0 : 4]) translate([-W / 2 + LW * (i + 0.5), -D / 2 - 0.002, 1.45 + v * 0.05])
    cube([LW * 0.6, 0.008, 0.015], center = true);                                     // vents
P("metal") for (i = [0 : 2]) translate([-W / 2 + LW * (i + 0.5) + LW * 0.32, -D / 2 - 0.012, 0.95]) cube([0.02, 0.02, 0.16], center = true);
strips = ["heroEmber", "heroTide", "heroGrove"];
for (i = [0 : 2]) P(strips[i]) translate([-W / 2 + LW * (i + 0.5), -D / 2 - 0.003, 1.3]) cube([LW * 0.5, 0.008, 0.05], center = true);
