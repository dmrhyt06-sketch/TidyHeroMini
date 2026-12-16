// hall_tree_topiary - 1.51 x 2.34 x 0.74 (W x H x D). Clipped boxwood topiary in the shape of the Team emblem (hexagon with an
// upward chevron), facing -Y, on a walnut stem with a clipped ball at its foot, in a violet planter with gold bands.
// The hedge is built from overlapping faceted tufts (dark back layer, mid body, light sunny tops) so it reads as
// clipped leaves, not as a smooth tube.
include <tree_lib.scad>
part = "all";

H0 = 0.6;
planter(0.28, 0.35, H0, "paintTeam", "gold", "stoneDark", seed = 13);
soil = H0 - 0.045;

C = [0, 0, 1.68];      // emblem center
R = 0.6;               // hexagon center-line corner radius (corners left/right, flat top/bottom like the emblem)
WB = 0.24;             // bar width (across the bar, in the emblem plane)
D = 0.36;              // hedge depth (Y); the front is a flat trimmed face at y = -D / 2
K = 0.045;             // edge chamfer (two facets, 30 degrees apart)
RO = R + WB / 2 / cos(30); RI = R - WB / 2 / cos(30);

// stem: from the soil through the foot ball to the hexagon's bottom bar, and on to the chevron
limb([[0, 0, soil - 0.05], [0.015, 0, 0.8], [0, 0, C[2] - R * 0.866]], [0.06, 0.05, 0.045], "wood");
limb([[0, 0, C[2] - R * 0.866], [0, 0, C[2] - 0.02]], [0.04, 0.03], "wood");
for (a = [30, 160, 270]) limb([[0, 0, soil + 0.07], [0.16 * cos(a), 0.16 * sin(a), soil - 0.005]], [0.045, 0.022], "wood");

function cross3(a, b) = [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
// local frame: x along u, z along n (both unit, perpendicular), origin p
module frame(p, u, n) let(y = cross3(n, u))
    multmatrix([[u[0], y[0], n[0], p[0]], [u[1], y[1], n[1], p[1]], [u[2], y[2], n[2], p[2]], [0, 0, 0, 1]]) children();
// clipped-hedge facet: a flat six-sided mound on a face (normal n), big and shallow so it reads as trimmed leaves
// (its slopes stay within ~25 degrees of the face, under the ink crease threshold)
module mound(p, u, n, s, h = 0.011) frame(p, u, n) rotate(rnd(p[0] * 91 + p[2] * 37) * 60) scale([s * 1.25, s, h]) sphere(1, $fn = 6);
function hcol(n) = n[2] > 0.45 ? "leafLight" : n[2] < -0.45 ? "leafDark" : "plant";

// hexagonal prism in the XZ plane, corner radius r, y from y0 to y1
module hexp(r, y0, y1) translate([0, y1, 0]) rotate([90, 0, 0]) linear_extrude(y1 - y0) circle(r, $fn = 6);

// the hexagon ring: crisp outer/inner faces, flat front and back, chamfered front/back edges
PT("plant") translate(C) difference() {
    hull() for (t = [0, 30, 60, 90]) let(p = K * (1 - cos(t)), q = K * (1 - sin(t))) hexp(RO - p / cos(30), -D / 2 + q, D / 2 - q);
    for (s = [-1, 1]) hull() for (t = [0, 30, 60, 90]) let(p = K * (1 - cos(t)), q = K * (1 - sin(t)))
        hexp(RI + p / cos(30), s > 0 ? -0.01 : -D / 2 + q - (q < 0.001 ? 0.01 : 0), s > 0 ? D / 2 - q + (q < 0.001 ? 0.01 : 0) : 0.01);
}
// trimmed leaf facets: front face and outer faces, two rows each (inner faces and the back stay plain trimmed planes)
for (k = [0 : 5]) let(a0 = k * 60, a1 = a0 + 60, am = a0 + 30,
                      e0 = [cos(a0), 0, sin(a0)], e1 = [cos(a1), 0, sin(a1)], u = (e1 - e0) / norm(e1 - e0),
                      no = [cos(am), 0, sin(am)]) {
    // front: two rows across the bar
    for (i = [0 : 3]) for (r = [-1, 1]) let(t = (i + 0.5 + (r > 0 ? 0.25 : -0.25)) / 4, m = e0 * R + (e1 - e0) * R * t + no * r * WB * 0.2)
        PT(r > 0 && no[2] > 0.4 ? "leafLight" : "plant") mound(C + m + [0, -D / 2, 0], u, [0, -1, 0], 0.066 + 0.01 * rnd(k * 17 + i * 3 + r));
    // outer face: along the bar, two rows in depth
    for (i = [0 : 3]) for (r = [-1, 1]) let(t = (i + 0.5 + r * 0.22) / 4, m = (e0 + (e1 - e0) * t) * RO * cos(30) / cos(30) + no * 0.0,
                                            pm = e0 * RO + (e1 - e0) * RO * t)
        PT(hcol(no)) mound(C + pm + [0, r * D * 0.19, 0], u, no, 0.066 + 0.01 * rnd(k * 31 + i * 5 + r));
}

// upward chevron inside (emblem proportions), slightly set back from the ring's front: two clipped bars
CW = 0.2; CD = 0.3;
chev = [[-0.33, -0.22], [0, 0.11], [0.33, -0.22]];
// chamfered hedge bar between 2D points a and b (x, z), extended by `ext` at both ends
module cbar(a, b, ext = 0) let(d = b - a, L = norm(d) + 2 * ext, ang = atan2(d[1], d[0]), m = (a + b) / 2)
    translate(C + [m[0], 0.02, m[1]]) rotate([0, -ang, 0])
        hull() for (t = [0, 30, 60, 90]) let(p = K * (1 - cos(t)), q = K * (1 - sin(t)))
            cube([L - 2 * p, CD - 2 * q, CW - 2 * p], center = true);
PT("plant") {
    cbar(chev[0], chev[1]); cbar(chev[1], chev[2]);
    // apex: hull of both arm ends, so the chevron gets one clean point instead of a notch
    hull() { cbar(chev[1] + (chev[0] - chev[1]) * 0.25, chev[1]); cbar(chev[1], chev[1] + (chev[2] - chev[1]) * 0.25); }
}
for (j = [0, 1]) let(a = chev[j], b = chev[j + 1], d = b - a, L = norm(d) + CW * 0.5, ang = atan2(d[1], d[0]),
                     m = (a + b) / 2, u = [cos(ang), 0, sin(ang)], up = [-sin(ang), 0, cos(ang)]) {
    for (i = [0 : 3]) for (r = [-1, 1]) let(t = (i + 0.5) / 4 - 0.5, pm = [m[0], 0, m[1]] + u * (L - 0.08) * t + up * r * CW * 0.24)
        PT(r > 0 ? "leafLight" : "plant") mound(C + pm + [0, 0.02 - CD / 2, 0], u, [0, -1, 0], 0.05);
    for (i = [0 : 3]) let(t = (i + 0.5) / 4 - 0.5, pm = [m[0], 0, m[1]] + u * (L - 0.08) * t + up * CW / 2)
        PT("leafLight") mound(C + pm + [0, 0.02, 0], u, up, 0.06);
}
// gold Team emblem on the planter's front face (hexagon ring + upward chevron), leaning with the planter's taper
PT("gold") translate([0, -(0.28 + 0.05 * 0.19 / 0.47) * cos(15) + 0.004, 0.25]) rotate([-atan(0.07 / H0), 0, 0]) rotate([90, 0, 0])
    linear_extrude(0.018) scale(0.5) {
        difference() { circle(0.19, $fn = 6); circle(0.14, $fn = 6); }
        polygon([[0, 0.09], [0.1, -0.01], [0.1, -0.085], [0, 0.015], [-0.1, -0.085], [-0.1, -0.01]]);
    }

// clipped foot ball around the stem: faceted ball with trimmed facets
FB = [0, 0, 0.95]; FR = 0.25;
PT("plant") translate(FB) blob([FR, FR, FR * 0.86], 12);
for (e = [-30, 0, 30, 62]) let(n = e == 62 ? 4 : e == 30 ? 6 : 8) for (k = [0 : n - 1]) let(a = k * 360 / n + e,
        nn = [cos(e) * cos(a), cos(e) * sin(a), sin(e)], tg = [-sin(a), cos(a), 0])
    PT(hcol(nn)) mound(FB + [FR * nn[0], FR * nn[1], FR * 0.86 * nn[2]], tg, nn, 0.1, 0.02);
