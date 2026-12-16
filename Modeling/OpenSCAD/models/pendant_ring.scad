// pendant_ring - 1.9 x 1.7 x 1.9. Big ring pendant: dark ring with a warm light underside, hung on three
// 2.2 cm cables (thin ones broke into dashes under the ink pass) (origin = ring bottom center; cables reach Z 1.7).
include <../lib/rounded.scad>
part = "all";

P("dark") { translate([0, 0, 0.06]) torus(0.9, 0.06, 96, 16); for (a = [0, 120, 240]) rotate(a) translate([0.9, 0, 0.1]) cylinder(r = 0.011, h = 1.6, $fn = 8); }
P("ledWarm") translate([0, 0, 0.0]) difference() { cylinder(r = 0.93, h = 0.02, $fn = 96); translate([0, 0, -0.01]) cylinder(r = 0.87, h = 0.05, $fn = 96); }