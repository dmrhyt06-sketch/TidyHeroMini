// power_core_spark — 0.17 x 0.05 x 0.15. Spark's chest power core, lying face-up.
// Archetype: glowing chest reactor. Own design: hexagonal steel housing, six dark cells around
// a bright core, and Spark-yellow bolts.
include <../lib/rounded.scad>
part = "all";

R = 0.085;   // housing outer "radius" (corner)
H = 0.035;

P("steel") difference() {
    rotate([0, 0, 30]) softshape(H, 0.006) circle(r = R, $fn = 6);
    translate([0, 0, H - 0.008]) cylinder(r = 0.06, h = 0.02, $fn = 48);        // recess for the cells
}
P("dark") translate([0, 0, H - 0.01]) difference() {
    cylinder(r = 0.059, h = 0.012, $fn = 48);
    for (a = [0 : 60 : 300]) rotate([0, 0, a]) translate([0.04, 0, -0.01]) cube([0.04, 0.006, 0.05], center = true); // cell gaps
}
P("glowCyan") {
    translate([0, 0, H - 0.01]) cylinder(r = 0.026, h = 0.02, $fn = 40);        // bright core
    for (a = [0 : 60 : 300]) rotate([0, 0, a + 30]) translate([0.043, 0, H]) scale([1, 0.55, 1]) cylinder(r = 0.011, h = 0.004, $fn = 16);
}
P("heroSpark") for (a = [0 : 60 : 300]) rotate([0, 0, a]) translate([R * 0.86, 0, H - 0.002]) cylinder(r = 0.006, h = 0.006, $fn = 12);
