// coffee_table — 2.4 x 0.42 x 1.2. Top at 0.42, flat over (at least) the central 1.2 x 0.8.
include <../lib/rounded.scad>
part = "all";

P("wood") {
    translate([0, 0, 0.36]) soft(2.4, 1.2, 0.06, 0.35, 0.02);          // top 0.36..0.42
    translate([0, 0, 0.09]) soft(2.0, 0.85, 0.035, 0.25, 0.012);       // lower shelf
    for (x = [-0.92, 0.92], y = [-0.38, 0.38])
        translate([x, y, 0]) softcyl(0.055, 0.37, 0.015, fn = 24);     // chunky legs
}
