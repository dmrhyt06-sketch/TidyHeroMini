// partition — 3.0 x 2.2 x 0.05. Stall partition panel along X with small metal feet.
include <../lib/rounded.scad>
part = "all";

P("suitDark") translate([0, 0, 0.15]) wallbox(3.0, 2.05, 0.04, 0.05, 0.012);
P("metal") {
    for (x = [-1.2, 0, 1.2]) translate([x, 0, 0]) {
        soft(0.16, 0.05, 0.02, 0.01, 0.005);                                    // foot
        soft(0.04, 0.03, 0.2, 0.01, 0.005);                                     // post into panel
        translate([0, 0, 0.15]) soft(0.1, 0.05, 0.08, 0.01, 0.004);             // clamp shoe
    }
    translate([0, 0, 2.17]) soft(3.0, 0.05, 0.03, 0.01, 0.005);                 // top rail, top at 2.2
}
