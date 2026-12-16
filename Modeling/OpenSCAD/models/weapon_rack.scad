// weapon_rack — 4.0 x 2.0 x 0.8. Open shelving/rack unit, long along X (decorative, empty).
include <../lib/rounded.scad>
part = "all";

W = 4.0; H = 2.0; D = 0.8; pw = 0.06;
xs = [-W / 2 + pw / 2, -0.66, 0.66, W / 2 - pw / 2];
shelfZ = [0.1, 0.75, 1.4];

P("metal") {
    for (x = xs, y = [-1, 1]) translate([x, y * (D / 2 - pw / 2), 0]) soft(pw, pw, H, 0.012, 0.006);  // uprights
    for (x = xs) {
        translate([x, 0, 0]) soft(pw, D, 0.04, 0.012, 0.006);                                         // feet runners
    }
    // rear X bracing in the two outer bays
    for (b = [[xs[0], xs[1]], [xs[2], xs[3]]]) {
        rod([b[0], D / 2 - 0.03, 0.15], [b[1], D / 2 - 0.03, 1.35], 0.012, 10);
        rod([b[1], D / 2 - 0.03, 0.15], [b[0], D / 2 - 0.03, 1.35], 0.012, 10);
    }
    // front lip rails on each shelf
    for (z = shelfZ) translate([0, -D / 2 + 0.03, z + 0.06]) xrod(W - 0.1, 0.012, 12);
    // hook pegs on the top shelf rail area (decorative)
    for (x = [-1.6 : 0.4 : 1.6]) translate([x, -D / 2 + 0.03, 1.4 + 0.04]) cylinder(r = 0.012, h = 0.03, $fn = 10);
}
P("dark") {
    for (z = shelfZ) translate([0, 0, z]) soft(W - 0.02, D - 0.04, 0.04, 0.02, 0.008);
    translate([0, 0, H - 0.04]) soft(W, D, 0.04, 0.02, 0.008);                                       // top at 2.0
    // vertical holder slots on the lower shelf (pegboard-like back strips)
    translate([0, D / 2 - 0.02, 0.14]) wallbox(W - 0.12, 0.55, 0.01, 0.01, 0);
}
