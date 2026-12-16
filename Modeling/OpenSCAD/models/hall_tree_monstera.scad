// hall_tree_monstera - 1.61 x 1.62 x 1.68 (W x H x D). Broad split-leaf plant for the Great Hall: low wide lavender-grey stone bowl with
// a gold rim band, arching stalks carrying heart-shaped leaves with deep splits and holes, hung tip-down and
// outward so the faces show at eye height. Old leaves dark, big and low; young leaves light, small, high and less split.
include <tree_lib.scad>
part = "all";

H0 = 0.46;
planter(0.3, 0.44, H0, "stoneGrey", "gold", "stoneDark", seed = 21);
soil = H0 - 0.045;

// right half of a heart-shaped leaf (x >= 0): the stalk meets the sinus at the origin, the basal lobe reaches back
// to y -0.2, the tip is at +Y 0.9 (length 1, scaled). `n` deep splits run from the edge almost to the midrib, angled
// toward the tip like the veins; mature leaves also get two oval holes along the midrib.
SPL = [[0.5, 40], [0.3, 26], [0.1, 10], [-0.08, -28]];      // [y at the midrib end, angle] from the tip down
module half2d(n) difference() {
    polygon([[0, 0], [0.06, -0.1], [0.17, -0.2], [0.32, -0.2], [0.45, -0.1], [0.52, 0.08], [0.52, 0.3], [0.46, 0.5],
             [0.34, 0.68], [0.18, 0.82], [0, 0.9]]);
    if (n > 0) for (s = [0 : n - 1]) let(y = SPL[s][0], a = SPL[s][1])
        translate([0.09, y]) rotate(a) polygon([[0, -0.012], [0.6, -0.04], [0.6, 0.04], [0, 0.012]]);
    if (n >= 3) for (h = [[0.17, 0.21, 22], [0.16, 0.41, 32]]) translate([h[0], h[1]]) rotate(h[2]) scale([0.055, 0.028]) circle(1, $fn = 10);
}
// whole leaf: two halves folded down 12 degrees about the midrib (a soft tent), plus a raised midrib
module bigleaf(L, col, n) {
    PT(col) for (s = [-1, 1]) scale([s, 1, 1]) rotate([0, 12, 0]) linear_extrude(0.016, center = true) scale(L) half2d(n);
    PT("leafDark") translate([0, 0, 0.006]) rotate([-90, 0, 0]) cylinder(r1 = 0.016, r2 = 0.005, h = L * 0.82, $fn = 10);
}

// leaves: [azimuth, stalk top height, reach, leaf length, pitch (tip down), part, splits per side]
// Every leaf hangs 25-55 degrees tip-down and outward, so its face turns toward people standing around it.
LV = [[-90, 1.08, 0.5, 0.64, -48, "plant", 4], [-30, 1.28, 0.48, 0.56, -42, "plant", 4], [-150, 1.18, 0.5, 0.6, -46, "leafDark", 4],
      [25, 1.02, 0.56, 0.66, -54, "leafDark", 4], [90, 1.42, 0.38, 0.58, -38, "plant", 4], [150, 1.04, 0.54, 0.56, -52, "leafDark", 3],
      [210, 1.48, 0.34, 0.5, -34, "plant", 3], [-60, 1.58, 0.16, 0.36, -28, "leafLight", 2], [140, 1.62, 0.12, 0.32, -25, "leafLight", 1],
      [40, 1.5, 0.2, 0.4, -30, "leafLight", 2]];

for (i = [0 : len(LV) - 1]) let(v = LV[i], a = v[0], h = v[1], rch = v[2], dir = [cos(a), sin(a), 0],
                                p0 = dir * 0.03 + [0, 0, soil - 0.03], p1 = dir * rch * 0.12 + [0, 0, soil + (h - soil) * 0.55],
                                p2 = dir * rch * 0.62 + [0, 0, h - 0.02], p3 = dir * rch + [0, 0, h - 0.06]) {
    // stalk: rises close to the center, then arcs out and over into the leaf
    limb([p0, p1, p2, p3], [0.024, 0.02, 0.017, 0.015], "plant");
    // leaf hangs from the stalk end, tip outward and down, with a little twist
    translate(p3) rotate([0, 0, a - 90 + (rnd(i * 7) - 0.5) * 20]) rotate([v[4], 0, 0]) bigleaf(v[3], v[5], v[6]);
}
// sheaths at the base
PT("leafDark") for (k = [0 : 4]) let(a = k * 72 + 10)
    translate([0.05 * cos(a), 0.05 * sin(a), soil - 0.02]) rotate([0, 0, a]) rotate([0, 14, 0]) cylinder(r1 = 0.045, r2 = 0.02, h = 0.22, $fn = 10);