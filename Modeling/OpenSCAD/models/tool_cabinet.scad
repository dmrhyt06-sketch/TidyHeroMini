// tool_cabinet - 1.8 x 1.25 x 0.6. Red rolling tool chest with drawer rows, steel handles and a dark worktop.
include <../lib/rounded.scad>
part = "all";

P("red") translate([0, 0, 0.08]) soft(1.8, 0.6, 1.12, 0.02, 0.01);
P("dark") {
    translate([0, 0, 1.2]) soft(1.84, 0.64, 0.05, 0.02, 0.01);
    for (z = [0.24, 0.42, 0.58, 0.72, 0.86, 1.0]) translate([0, -0.301, z]) cube([1.76, 0.006, 0.012], center = true);
    translate([0, -0.301, 0.6]) cube([0.012, 0.006, 1.0], center = true);
    for (x = [-0.8, 0.8], y = [-0.24, 0.24]) translate([x, y, 0.04]) sphere(0.04, $fn = 12);
}
P("metal") for (z = [0.16, 0.33, 0.5, 0.65, 0.79, 0.93, 1.08], x = [-0.45, 0.45]) translate([x, -0.31, z]) cube([0.3, 0.02, 0.018], center = true);