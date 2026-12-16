// reception_arc - 6.6 x 1.15 x 3.4 (origin = arc center, the desk curves around it at r 2.45..3.25,
// 110 degrees, convex side to the front -Y). Fluted travertine front, travertine top at Z 1.15,
// walnut inner work counter (Z 0.75), light lines at the base and under the top lip, and the team's
// glowing hexagon chevron on the front.
include <../lib/rounded.scad>
include <../lib/hero_suit.scad>
part = "all";

A = 110;
module ring(r0, r1, z0, h) rotate(270 - A / 2) rotate_extrude(angle = A, $fn = 160) translate([r0, z0]) square([r1 - r0, h]);
module capends(r0, r1, z0, h) for (s = [-1, 1]) rotate(270 + s * A / 2) translate([(r0 + r1) / 2, 0, z0])
    scale([(r1 - r0) / 2, (r1 - r0) / 2, 1]) cylinder(r = 1, h = h, $fn = 32);

P("stoneLight") {
    ring(2.95, 3.15, 0.06, 1.04);                               // front shell
    for (i = [0 : 54]) rotate(270 - A / 2 + 1 + i * (A - 2) / 54) translate([3.15, 0, 0.06]) cylinder(r = 0.018, h = 1.04, $fn = 8);  // flutes
    ring(2.45, 3.25, 1.1, 0.05);                                // top
    capends(2.45, 3.25, 0.0, 1.15);
}
P("wood") { ring(2.45, 2.95, 0.72, 0.04); ring(2.5, 2.95, 0.06, 0.66); }
P("dark") ring(2.6, 3.05, 0.0, 0.06);
P("ledWhite") { ring(3.05, 3.07, 0.005, 0.03); ring(3.2, 3.22, 1.075, 0.02); }
P("ledCyan") translate([0, -3.19, 0.6]) rotate([90, 0, 0]) linear_extrude(0.03) scale(5) em_hex();