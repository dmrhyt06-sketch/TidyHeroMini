// mirror — 1.0 x 1.8 x 0.06. Origin at bottom center, glass faces -Y. Rounded wooden frame.
include <../lib/rounded.scad>
part = "all";

W = 1.0; H = 1.8; T = 0.06; F = 0.07;
P("wood") difference() {
    wallbox(W, H, T, 0.3, 0.015);
    translate([0, -0.03, F]) wallbox(W - 2 * F, H - 2 * F, 0.03, 0.3 - F, 0);   // recess for glass (front 0.02 deep)
}
P("mirror") translate([0, -0.0125, F]) wallbox(W - 2 * F, H - 2 * F, 0.01, 0.3 - F, 0); // glass face at y -0.0175
