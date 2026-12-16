// clothes_rail — 9.2 x 2.1 x 0.6. Two end poles with feet, horizontal bar (dia 0.06) at Z 2.05.
include <../lib/rounded.scad>
part = "all";

X = 4.55;
P("metal") {
    for (s = [-1, 1]) {
        translate([s * X, 0, 0.03]) cylinder(r = 0.03, h = 2.02, $fn = 20);      // pole
        translate([s * X, 0, 0.01]) soft(0.1, 0.6, 0.04, 0.03, 0.012);           // foot bar
        for (y = [-0.26, 0.26]) translate([s * X, y, 0.012]) sphere(0.012, $fn = 10); // glides
        translate([s * X, 0, 2.05]) sphere(0.045, $fn = 20);                      // end knob
    }
    translate([0, 0, 2.05]) xrod(2 * X, 0.03, 20);                              // hanging bar
}
