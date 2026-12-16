// dresser — 1.2 x 0.9 x 0.5. Chest of drawers (carcass only; the three drawers are dresser_drawer).
// Openings: bottoms at 0.06, 0.3333, 0.6067, each 0.2533 high, full inner width 1.14.
include <../lib/rounded.scad>
part = "all";

W = 1.2; D = 0.5; H = 0.9;
gap = 0.02; open_h = (0.8 - 2 * gap) / 3;
P("wood") {
    translate([0, 0, H - 0.04]) soft(W + 0.02, D + 0.02, 0.04, 0.02, 0.01);          // top
    for (s = [-1, 1]) translate([s * (W / 2 - 0.015), 0, 0]) soft(0.03, D, H - 0.03, 0.006, 0.004);
    translate([0, 0, 0]) soft(W - 0.03, D - 0.04, 0.06, 0.006, 0.003);               // plinth
    translate([0, D / 2 - 0.01, 0.06]) wallbox(W - 0.03, 0.8, 0.02, 0.002, 0);         // back
    for (k = [1, 2]) translate([0, 0, 0.06 + k * open_h + (k - 1) * gap]) soft(W - 0.03, D - 0.01, gap, 0.004, 0.002);
    translate([0, 0, 0.06 - 0.012]) soft(W - 0.03, D - 0.01, 0.012, 0.004, 0.002);
}
