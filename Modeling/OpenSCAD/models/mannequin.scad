// mannequin — 0.5 x 1.9 x 0.5. Stylized dress form: round base, pole, torso, simple head.
include <../lib/rounded.scad>
part = "all";

module blob(p, s) translate(p) scale(s) sphere(1, $fn = 28);

P("metal") {
    softcyl(0.25, 0.04, 0.015, fn = 40);
    translate([0, 0, 0.04]) cylinder(r1 = 0.06, r2 = 0.03, h = 0.06, $fn = 20);
    cylinder(r = 0.018, h = 1.0, $fn = 16);
    translate([0, 0, 1.56]) cylinder(r = 0.045, h = 0.02, $fn = 20);           // neck cap
}
P("white") {
    hull() { blob([0, 0, 1.04], [0.17, 0.12, 0.08]); blob([0, 0, 1.24], [0.12, 0.09, 0.06]); }   // hips -> waist
    hull() { blob([0, 0, 1.24], [0.12, 0.09, 0.06]); blob([0, 0, 1.44], [0.19, 0.11, 0.1]); }    // waist -> chest
    translate([0, 0, 1.5]) cylinder(r = 0.04, h = 0.18, $fn = 20);             // neck
    blob([0, 0, 1.78], [0.095, 0.105, 0.12]);                                   // head, top at 1.9
}
