// boot_cabinet — 1.4 x 0.5 x 0.6. Low cabinet, top at 0.5 flat.
include <../lib/rounded.scad>
part = "all";

W = 1.4; D = 0.6;
P("wood") {
    translate([0, 0, 0.46]) soft(W, D, 0.04, 0.03, 0.012);                       // top 0.46..0.5
    translate([0, 0.01, 0.06]) soft(W - 0.06, D - 0.06, 0.41, 0.02, 0.008);      // carcass, front -0.27
    for (s = [-1, 1]) translate([s * (W - 0.08) / 4, -0.27, 0.08]) wallbox((W - 0.08) / 2 - 0.02, 0.36, 0.03, 0.015, 0.006);
}
P("metal") {
    for (s = [-1, 1]) translate([s * 0.06, -0.29, 0.38]) yrod(0.02, 0.014, 16);   // knobs
    for (x = [-1, 1], y = [-1, 1]) translate([x * (W / 2 - 0.08), y * (D / 2 - 0.08), 0]) cylinder(r = 0.02, h = 0.07, $fn = 12);
}
