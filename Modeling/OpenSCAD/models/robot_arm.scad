// robot_arm - 0.9 x 2.0 x 1.6. Generic industrial workshop arm: round base, turret, two arm segments,
// wrist and a two-finger gripper reaching forward (-Y).
include <../lib/rounded.scad>
part = "all";

base = [0, 0.35, 0];
P("suitDark") {
    translate(base) softcyl(0.42, 0.12, 0.02, fn = 48);
    translate(base + [0, 0, 0.12]) cylinder(r = 0.24, h = 0.3, $fn = 40);
    translate(base + [0, 0, 0.55]) rotate([0, 90, 0]) cylinder(r = 0.13, h = 0.34, center = true, $fn = 32);   // shoulder joint
    translate([0, -0.25, 1.55]) rotate([0, 90, 0]) cylinder(r = 0.1, h = 0.26, center = true, $fn = 28);        // elbow joint
    translate([0, -0.95, 1.25]) sphere(0.08, $fn = 20);                                                         // wrist
}
P("paintSpark") {
    translate(base + [0, 0, 0.4]) cylinder(r = 0.2, h = 0.12, $fn = 40);                                        // turret band
    hull() { translate(base + [0, 0, 0.55]) rotate([0, 90, 0]) cylinder(r = 0.1, h = 0.24, center = true, $fn = 24);
             translate([0, -0.25, 1.55]) rotate([0, 90, 0]) cylinder(r = 0.08, h = 0.2, center = true, $fn = 24); }
    hull() { translate([0, -0.25, 1.55]) rotate([0, 90, 0]) cylinder(r = 0.07, h = 0.16, center = true, $fn = 24);
             translate([0, -0.95, 1.25]) sphere(0.06, $fn = 20); }
}
P("metal") for (s = [-1, 1]) hull() { translate([s * 0.04, -1.0, 1.22]) sphere(0.025, $fn = 10); translate([s * 0.05, -1.15, 1.16]) sphere(0.015, $fn = 10); }