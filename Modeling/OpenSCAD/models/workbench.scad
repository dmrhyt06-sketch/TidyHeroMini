// workbench - 2.0 x 1.35 x 0.9. Rolling steel work table with a lower tray, a few tools and a small
// screen on a swing arm.
include <../lib/rounded.scad>
part = "all";

P("metal") {
    translate([0, 0, 0.86]) soft(2.0, 0.9, 0.04, 0.02, 0.008);                         // top
    for (x = [-0.92, 0.92], y = [-0.38, 0.38]) translate([x, y, 0.06]) cylinder(r = 0.025, h = 0.8, $fn = 12);
    translate([0, 0, 0.25]) soft(1.9, 0.8, 0.025, 0.01, 0.005);                        // lower tray
    translate([0.75, 0.38, 0.9]) cylinder(r = 0.02, h = 0.35, $fn = 12);                // screen arm
}
P("dark") {
    for (x = [-0.92, 0.92], y = [-0.38, 0.38]) translate([x, y, 0.035]) sphere(0.035, $fn = 12);  // casters
    translate([0.75, 0.3, 1.25]) rotate([-12, 0, 0]) translate([0, 0, 0]) soft(0.5, 0.03, 0.32, 0.01, 0.005);
    translate([-0.55, 0.0, 0.9]) cube([0.08, 0.3, 0.05], center = true);                // vice body
    translate([-0.2, -0.12, 0.9]) rotate([0, 90, 20]) cylinder(r = 0.012, h = 0.25, $fn = 10);
}
P("screen") translate([0.75, 0.283, 1.27]) rotate([-12, 0, 0]) soft(0.46, 0.004, 0.28, 0.005, 0.001);
P("red") {
    translate([0.1, 0.2, 0.9]) soft(0.4, 0.22, 0.14, 0.02, 0.01);                      // tool box
    translate([-0.6, 0.15, 0.275]) soft(0.5, 0.35, 0.22, 0.02, 0.01);                  // box on the tray
}