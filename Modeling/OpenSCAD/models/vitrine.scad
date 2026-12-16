// vitrine — 2.2 x 0.9 x 0.9. Display pedestal, top at 0.9 flat over the whole top.
include <../lib/rounded.scad>
part = "all";

P("metal") {
    translate([0, 0, 0.86]) soft(2.2, 0.9, 0.04, 0.04, 0.01);          // top plate 0.86..0.9
    soft(2.1, 0.8, 0.06, 0.04, 0.01);                                   // plinth
    // trim band
    translate([0, 0, 0.74]) soft(2.16, 0.86, 0.025, 0.04, 0.008);
}
P("dark") translate([0, 0, 0.05]) soft(2.12, 0.82, 0.82, 0.04, 0.02);
