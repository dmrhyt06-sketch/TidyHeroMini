// armor_wall — 6.0 x 2.8 x 0.2. Wall display panel, front face at Y = -0.1.
// Items hang at Y ~ -0.15: disc (X -1.5, Z 1.6, dia 0.8); rods at (X 1.2, Z 1.9) and (X 1.2, Z 1.2), 1.8 long.
// Nothing protrudes in front of Y = -0.1.
include <../lib/rounded.scad>
part = "all";

W = 6.0; H = 2.8; T = 0.2; F = 0.06;   // frame width

P("suitDark") {
    // back body (inside the frame), front of slats at -0.095
    translate([0, 0.01, 0]) wallbox(W - 0.02, H - 0.02, T - 0.02, 0.02, 0.004);
    n = 24; sw = (W - 2 * F) / n;
    for (i = [0 : n - 1])
        translate([-W / 2 + F + sw * (i + 0.5), -0.087, F]) wallbox(sw - 0.018, H - 2 * F, 0.016, 0.004, 0);
}
P("metal") {
    // slim perimeter frame, flush with front face Y = -0.1
    translate([0, 0, 0]) difference() {
        wallbox(W, H, T, 0.03, 0.008);
        translate([0, 0, F]) wallbox(W - 2 * F, H - 2 * F, T + 0.1, 0.01, 0);
    }
    // small flush mounting plates behind the hanging spots (recessed, not protruding)
    translate([-1.5, -0.087, 1.56]) wallbox(0.12, 0.08, 0.024, 0.01, 0.003);
    for (z = [1.2, 1.9], x = [0.4, 2.0])
        translate([x, -0.087, z - 0.04]) wallbox(0.08, 0.08, 0.024, 0.01, 0.003);
}
P("ledCyan") {
    // cyan light strips just inside the top and bottom frame rails
    translate([0, -0.0945, H - F - 0.03]) wallbox(W - 2 * F - 0.04, 0.025, 0.01, 0.008, 0);
    translate([0, -0.0945, F + 0.005]) wallbox(W - 2 * F - 0.04, 0.025, 0.01, 0.008, 0);
}
