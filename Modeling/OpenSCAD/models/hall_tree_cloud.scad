// hall_tree_cloud - 1.74 x 2.18 x 0.87 (W x H x D). Cloud-pruned tree (big bonsai) on a gallery plinth for the Great Hall:
// travertine plinth with a gold band, a plum stone tray with moss mounds and pebbles, a thick twisting walnut trunk
// with long side branches, each ending in a flat layered foliage pad (dark underside, mid body, sunny top, leafy rim).
include <tree_lib.scad>
part = "all";

// plinth (travertine, gold band, set-in dark foot)
PT("stoneDark") translate([0, 0, 0]) soft(0.84, 0.64, 0.06, 0.03, 0.012, $fn = 12);
PT("stoneLight") translate([0, 0, 0.05]) soft(0.9, 0.7, 0.34, 0.04, 0.03, $fn = 12);
PT("gold") translate([0, 0, 0.3]) soft(0.92, 0.72, 0.045, 0.045, 0.01, $fn = 12);
// tray
TZ = 0.39;
PT("stoneDark") translate([0, 0, TZ]) difference() {
    soft(1.1, 0.78, 0.15, 0.06, 0.03, $fn = 12);
    translate([0, 0, 0.06]) soft(0.98, 0.66, 0.2, 0.04, 0.0, $fn = 12);
}
PT("gold") translate([0, 0, TZ + 0.035]) difference() {
    soft(1.115, 0.795, 0.03, 0.065, 0.008, $fn = 12);
    translate([0, 0, -0.01]) soft(1.05, 0.73, 0.05, 0.05, 0.0, $fn = 12);
}
SOIL = TZ + 0.12;
PT("stoneDark") translate([0, 0, TZ + 0.05]) soft(0.98, 0.66, SOIL - TZ - 0.05, 0.04, 0.0, $fn = 12);
// moss mounds and pebbles
PT("leafDark") for (m = [[-0.3, -0.12, 0.13], [0.28, 0.14, 0.11], [0.05, -0.2, 0.09], [-0.12, 0.2, 0.08]])
    translate([m[0], m[1], SOIL - 0.02]) blob([m[2] * 1.3, m[2], m[2] * 0.45], 10);
PT("stoneLight") for (k = [0 : 3]) let(x = -0.38 + 0.25 * k + 0.05 * rnd(k), y = 0.22 * (rnd(k * 3 + 1) - 0.5) * 2)
    translate([x, y, SOIL]) scale([1, 0.8, 0.55]) sphere(0.035 + 0.02 * rnd(k + 7), $fn = 10);

// trunk: thick, twisting, leaning left then back over the tray
T = [[0.06, 0.02, SOIL - 0.05], [0.1, 0.0, 0.78], [-0.05, 0.03, 1.05], [-0.12, 0.06, 1.3], [-0.02, 0.04, 1.6], [0.04, 0.0, 1.9]];
limb(T, [0.13, 0.11, 0.09, 0.08, 0.065, 0.05], "wood");
// nebari (surface roots)
for (a = [0, 95, 200, 290]) limb([[0.06, 0.02, SOIL + 0.06], [0.06 + 0.24 * cos(a), 0.02 + 0.18 * sin(a), SOIL - 0.01]], [0.075, 0.03], "wood");
// branches: from trunk point to pad center
BR = [[T[1] + [0, 0, 0.05], [0.52, -0.08, 1.02]],
      [T[2] + [0, 0, 0.05], [-0.5, -0.06, 1.3]],
      [T[3] + [0, 0, 0.1], [0.42, 0.18, 1.55]],
      [T[4], [-0.4, 0.14, 1.8]]];
for (b = BR) limb([b[0], (b[0] + b[1]) / 2 + [0, 0, 0.06], b[1] - [0, 0, 0.04]], [0.05, 0.04, 0.03], "wood");

// foliage pad: flat layered cloud with a leafy rim
module pad(c, r, seed) {
    PT("leafDark") translate(c - [0, 0, r[2] * 0.3]) blob([r[0], r[1], r[2] * 0.62], 10);
    PT("leafLight") translate(c + [0.03, -0.02, r[2] * 0.42]) blob([r[0] * 0.66, r[1] * 0.66, r[2] * 0.48], 10);
    clump(c, r * 0.98, [[-14, 10, 14, "leafDark"], [16, 9, 10, "plant"], [44, 6, 8, "leafLight"]], 0.21, 0.15, seed, "plant");
}
pad([0.52, -0.08, 1.06], [0.33, 0.27, 0.15], 3);
pad([-0.5, -0.06, 1.34], [0.3, 0.26, 0.14], 7);
pad([0.42, 0.18, 1.6], [0.3, 0.25, 0.14], 11);
pad([-0.4, 0.14, 1.84], [0.27, 0.24, 0.13], 17);
pad([0.05, 0.0, 2.04], [0.36, 0.3, 0.16], 23);
