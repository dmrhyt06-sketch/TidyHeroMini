// bench — 3.0 x 0.45 x 0.8. Padded waiting bench, long along X.
include <../lib/rounded.scad>
part = "all";

P("fabricTeal") {
    translate([0, 0, 0.31]) soft(3.0, 0.8, 0.14, 0.06, 0.05);
    // tufting seams are implied by two subtle cushion splits
}
P("metal") {
    // seat tray
    translate([0, 0, 0.28]) soft(2.9, 0.7, 0.035, 0.02, 0.008);
    // three sled legs
    for (x = [-1.3, 0, 1.3]) {
        for (y = [-0.3, 0.3]) translate([x, y, 0]) soft(0.05, 0.05, 0.3, 0.012, 0.006);
        translate([x, 0, 0]) soft(0.05, 0.7, 0.03, 0.012, 0.006);        // floor runner
        translate([x, 0, 0.25]) soft(0.05, 0.66, 0.035, 0.012, 0.006);   // top crossbar
    }
    // long stretcher
    translate([0, 0, 0.1]) xrod(2.62, 0.015);
}
