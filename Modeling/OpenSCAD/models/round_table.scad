// round_table - 1.6 x 0.42 x 1.6. Low walnut drum table with a travertine top (top at Z 0.42).
include <../lib/rounded.scad>
part = "all";

P("wood") cylinder(r = 0.55, h = 0.38, $fn = 64);
P("stoneLight") translate([0, 0, 0.38]) softcyl(0.8, 0.04, 0.012, fn = 72);