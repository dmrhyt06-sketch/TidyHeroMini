// display_screen — 4.0 x 2.0 x 0.08. Origin at bottom center; screen faces -Y with a thin bezel.
include <../lib/rounded.scad>
part = "all";

W = 4.0; H = 2.0; T = 0.08; B = 0.06;
P("dark") {
    difference() {
        wallbox(W, H, T, 0.04, 0.012);
        translate([0, -0.04, B]) wallbox(W - 2 * B, H - 2 * B, 0.02, 0.01, 0);  // shallow screen recess
    }
}
P("screen") translate([0, -0.0255, B]) wallbox(W - 2 * B, H - 2 * B, 0.005, 0.01, 0); // glass at y -0.028
