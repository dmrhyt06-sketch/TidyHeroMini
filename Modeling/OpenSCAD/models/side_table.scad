// side_table — 0.6 x 0.5 x 0.6. Round, top at 0.5 flat.
include <../lib/rounded.scad>
part = "all";

P("wood") {
    translate([0, 0, 0.455]) softcyl(0.3, 0.045, 0.015, fn = 40);      // top 0.455..0.5
    translate([0, 0, 0.03]) cylinder(r1 = 0.05, r2 = 0.04, h = 0.43, $fn = 24);
    translate([0, 0, 0.2]) softcyl(0.2, 0.025, 0.008, fn = 36);         // lower ring shelf
    softcyl(0.21, 0.04, 0.015, fn = 36);                                 // base
}
