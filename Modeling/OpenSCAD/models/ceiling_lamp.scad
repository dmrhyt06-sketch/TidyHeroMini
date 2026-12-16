// ceiling_lamp — 0.7 x 0.25 x 0.7. EXCEPTION: origin at TOP center (Z 0 = ceiling), extends down to Z -0.25.
include <../lib/rounded.scad>
part = "all";

P("metal") {
    translate([0, 0, -0.04]) softcyl(0.35, 0.04, 0.012, fn = 48);              // canopy -0.04..0
    translate([0, 0, -0.05]) torus(0.31, 0.014, 48, 10);                        // rim ring
}
P("lamp") translate([0, 0, -0.04]) intersection() {
    scale([0.31, 0.31, 0.21]) sphere(1, $fn = 40);
    translate([0, 0, -0.5]) cube(1, center = true);
}
