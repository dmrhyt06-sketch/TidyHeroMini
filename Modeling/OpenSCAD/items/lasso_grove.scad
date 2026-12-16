// lasso_grove — 0.34 x 0.06 x 0.34. Grove's glowing golden lasso, coiled and lying flat.
// Archetype: shining hero lasso. Own design: braided gold rope grown with small green leaves,
// tied with a vine-green knot.
include <../lib/rounded.scad>
part = "all";

RR = 0.011; // rope radius
// three loose loops, slightly offset and tilted so the coil looks hand-wound
loops = [[0.150, 0.000, 0.000, 0], [0.142, 0.010, -0.006, 3], [0.134, -0.008, 0.008, -4]];

P("glowGold") {
    for (i = [0 : 2]) let(l = loops[i])
        translate([l[1], l[2], RR + i * 0.017]) rotate([l[3], -l[3] * 0.5, i * 40]) torus(l[0], RR, 72, 10);
    // loose tail hanging over the coil edge
    for (i = [0 : 5]) hull() {
        a = 20 + i * 9; b = 20 + (i + 1) * 9;
        translate([0.15 * cos(a) + i * 0.012, 0.15 * sin(a) - i * 0.016, RR + 0.034 - i * 0.004]) sphere(RR, $fn = 10);
        translate([0.15 * cos(b) + (i + 1) * 0.012, 0.15 * sin(b) - (i + 1) * 0.016, RR + 0.034 - (i + 1) * 0.004]) sphere(RR, $fn = 10);
    }
}
P("heroGrove") {
    // binding knot
    translate([-0.152, 0, RR + 0.016]) rotate([0, 90, 0]) scale([1.4, 1, 1]) torus(0.018, 0.007, 20, 8);
    // a few leaves sprouting from the rope
    for (a = [60, 150, 230, 320]) translate([0.148 * cos(a), 0.148 * sin(a), 2 * RR + 0.03])
        rotate([0, 0, a + 70]) rotate([20, 0, 0]) scale([1, 0.45, 0.12]) sphere(r = 0.022, $fn = 14);
}
