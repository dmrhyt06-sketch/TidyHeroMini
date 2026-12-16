// Family: sport_ball — balls of the training room. Bottoms are slightly flattened (or sit on a ring) so they rest.
// Units: meters. Z up, front = -Y, origin = bottom-center.
// Parts: body (ball color), trim (panels / seams / laces).
include <../../lib/rounded.scad>
part = "all";
v = 0;

// [kind, radius]
// kinds: 0 soccer, 1 basketball, 2 rugby, 3 tennis pair, 4 volleyball, 5 bowling on ring
V = [
    [0, 0.110],   // 0 Futbol Topu
    [1, 0.120],   // 1 Basketbol Topu
    [2, 0.095],   // 2 Ragbi Topu
    [3, 0.034],   // 3 Tenis Topu İkilisi
    [4, 0.105],   // 4 Voleybol Topu
    [5, 0.108],   // 5 Bowling Topu
];
k = V[v][0]; r = V[v][1];

// bowling finger holes, from depth d0 to d1 below the surface (ball center at cz)
module holes(d0, d1) {
    cz = 0.012 + sqrt(r * r - 0.04 * 0.04);
    translate([0, 0, cz]) rotate([30, 0, 0]) {
        for (sx = [-1, 1]) translate([sx * 0.018, 0.016, r - d0]) cylinder(r = 0.011, h = d0 - d1, $fn = 12);
        translate([0, -0.03, r - d0]) cylinder(r = 0.013, h = d0 - d1, $fn = 12);
    }
}
module floor_clip(s = 0.6) { intersection() { children(); translate([0, 0, s / 2]) cube(s, center = true); } }

phi = (1 + sqrt(5)) / 2;
ico = [[0, 1, phi], [0, -1, phi], [0, 1, -phi], [0, -1, -phi], [1, phi, 0], [-1, phi, 0], [1, -phi, 0], [-1, -phi, 0],
       [phi, 0, 1], [-phi, 0, 1], [phi, 0, -1], [-phi, 0, -1]];

if (k == 0) {   // soccer: body + 12 pentagon patches
    cut = 0.008; cz = r - cut;
    P("body") floor_clip() translate([0, 0, cz]) sphere(r, $fn = 24);
    P("trim") floor_clip() translate([0, 0, cz]) intersection() {
        sphere(r + 0.003, $fn = 24);
        for (d = ico) {
            n = d / norm(d);
            rotate([0, acos(n[2]), atan2(n[1], n[0])]) translate([0, 0, r - 0.02]) cylinder(r = 0.044, h = 0.03, $fn = 5);
        }
    }
}
if (k == 1) {   // basketball: seam rings
    cut = 0.008; cz = r - cut; t = 0.0045;
    P("body") floor_clip() translate([0, 0, cz]) sphere(r, $fn = 22);
    P("trim") floor_clip() translate([0, 0, cz]) {
        rotate([90, 0, 0]) torus(r * 0.99, t, 28, 4);
        rotate([0, 90, 0]) torus(r * 0.99, t, 28, 4);
        for (sx = [-1, 1]) translate([sx * r * 0.62, 0, 0]) rotate([0, 90, 0]) torus(r * 0.99 * sqrt(1 - 0.62 * 0.62), t, 24, 4);
    }
}
if (k == 2) {   // rugby ball lying along X with laces
    sx = 1.55; cut = 0.01; cz = r - cut;
    P("body") floor_clip() translate([0, 0, cz]) scale([sx, 1, 1]) sphere(r, $fn = 24);
    P("trim") translate([0, 0, cz]) {
        translate([0, 0, r - 0.003]) cube([0.09, 0.006, 0.008], center = true);
        for (i = [-2 : 2]) translate([i * 0.018, 0, r - 0.002]) cube([0.006, 0.026, 0.007], center = true);
    }
}
if (k == 3) {   // two tennis balls side by side with curvy seams
    cut = 0.004; cz = r - cut;
    for (sx = [-1, 1]) translate([sx * (r - 0.001), 0, 0]) {
        P("body") floor_clip(0.2) translate([0, 0, cz]) sphere(r, $fn = 20);
        P("trim") floor_clip(0.2) translate([0, 0, cz]) rotate([sx * 35, 25, sx * 30]) scale([1, 1, 1]) {
            torus(r * 0.995, 0.0026, 24, 4);
        }
    }
}
if (k == 4) {   // volleyball: three curved panel stripes
    cut = 0.008; cz = r - cut; w = 0.032;
    P("body") floor_clip() translate([0, 0, cz]) sphere(r, $fn = 24);
    P("trim") floor_clip() translate([0, 0, cz]) intersection() {
        sphere(r + 0.002, $fn = 24);
        union() {
            translate([0, r / 2, 0]) cube([w, r + 0.01, 2 * r + 0.02], center = true);
            translate([-r / 2, 0, 0]) cube([r + 0.01, 2 * r + 0.02, w], center = true);
            translate([0, 0, r / 2]) cube([2 * r + 0.02, w, r + 0.01], center = true);
        }
    }
}
if (k == 5) {   // bowling ball with finger holes on a rest ring
    cz = 0.012 + sqrt(r * r - 0.04 * 0.04);
    P("body") difference() {
        translate([0, 0, cz]) sphere(r, $fn = 24);
        holes(0.03, -0.03);
    }
    P("dark") holes(0.032, 0.026);
    P("trim") translate([0, 0, 0.008]) torus(0.04, 0.008, 24, 8);
}
