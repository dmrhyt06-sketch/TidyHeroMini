// dining_table - 1.4 x 0.75 x 1.4. Round glass top (Z 0.75) on a walnut pedestal and a dark foot.
include <../lib/rounded.scad>
part = "all";

P("dark") softcyl(0.38, 0.04, 0.012, fn = 48);
P("wood") cylinder(r1 = 0.16, r2 = 0.1, h = 0.72, $fn = 32);
P("glassClear") translate([0, 0, 0.72]) cylinder(r = 0.7, h = 0.03, $fn = 72);