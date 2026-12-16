// pouf — 0.9 x 0.4 x 0.9. Round soft ottoman.
include <../lib/rounded.scad>
part = "all";

P("fabricTeal") {
    difference() {
        softcyl(0.45, 0.4, 0.13, steps = 5, fn = 48);
        translate([0, 0, 0.4]) scale([1, 1, 0.5]) sphere(0.03, $fn = 16);    // tufted button dimple
    }
    translate([0, 0, 0.2]) torus(0.437, 0.013, 48, 8);                        // piping seam
}
