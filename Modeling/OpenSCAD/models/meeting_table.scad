// meeting_table — 7.0 x 0.75 x 2.6. Long table, top at 0.75 flat; rounded corners.
include <../lib/rounded.scad>
part = "all";

W = 7.0; D = 2.6;
P("wood") {
    translate([0, 0, 0.69]) soft(W, D, 0.06, 0.6, 0.02);                         // top 0.69..0.75
    translate([0, 0, 0.6]) soft(W - 1.2, 0.3, 0.09, 0.05, 0.015);                // center spine beam
}
P("metal") for (x = [-2.7, 0, 2.7]) {
    translate([x, 0, 0]) soft(0.12, 1.9, 0.04, 0.03, 0.012);                    // floor bar
    translate([x, 0, 0.65]) soft(0.12, 2.0, 0.04, 0.03, 0.012);                 // top bar
    for (y = [-0.7, 0.7]) translate([x, y, 0]) soft(0.1, 0.1, 0.69, 0.03, 0.01); // legs
}
