// suit_capsule - 1.3 x 2.7 x 1.3. Glass display pod for a hero suit: dark plinth with a glowing ring,
// clear glass tube, top cap with a down-light, two back posts with vertical LED strips.
// The suit pieces hang on the plinth top at Z 0.17 (assembled suit coordinates), in front of a thin
// display rig: a pole behind the body with a shoulder bar and a hip bar.
include <../lib/rounded.scad>
part = "all";

P("suitDark") {
    softcyl(0.62, 0.17, 0.02, fn = 64);                                  // plinth
    translate([0, 0, 2.46]) softcyl(0.64, 0.22, 0.02, fn = 64);          // top cap
    for (a = [55, 125]) rotate(a) translate([0.6, 0, 0.17]) cylinder(r = 0.04, h = 2.29, $fn = 20);  // back posts
}
P("ledCyan") {
    translate([0, 0, 0.165]) difference() { cylinder(r = 0.54, h = 0.012, $fn = 64); translate([0, 0, -0.01]) cylinder(r = 0.5, h = 0.05, $fn = 64); }
    translate([0, 0, 2.455]) cylinder(r = 0.42, h = 0.01, $fn = 48);     // down-light
    for (a = [55, 125]) rotate(a) translate([0.565, 0, 0.3]) cube([0.012, 0.03, 2.05]);  // LED strips facing the pod
}
P("glassClear") translate([0, 0, 0.17]) difference() { cylinder(r = 0.565, h = 2.29, $fn = 64); translate([0, 0, -0.01]) cylinder(r = 0.555, h = 2.31, $fn = 64); }
P("metal") {
    translate([0, 0.21, 0.17]) cylinder(r = 0.018, h = 1.42, $fn = 16);                   // rig pole
    translate([0, 0.21, 1.5]) rotate([0, 90, 0]) cylinder(r = 0.014, h = 0.46, center = true, $fn = 12);  // shoulder bar
    translate([0, 0.21, 0.95]) rotate([0, 90, 0]) cylinder(r = 0.014, h = 0.3, center = true, $fn = 12);  // hip bar
    translate([0, 0.21, 0.17]) cylinder(r = 0.08, h = 0.02, $fn = 24);
}
