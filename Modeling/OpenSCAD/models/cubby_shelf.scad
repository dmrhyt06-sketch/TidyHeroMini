// cubby_shelf - 1.2 x 1.2 x 0.4. 3 x 3 cubbies: dark metal frame, glass floors with light lines.
// Cell floor tops at 0.025, 0.4167, 0.8083; column centers x = -0.3917, 0, 0.3917.
include <../lib/rounded.scad>
part = "all";

W = 1.2; H = 1.2; D = 0.4; T = 0.025;
cell = (W - 4 * T) / 3;
P("suitDark") {
    translate([0, 0, 3 * (cell + T)]) soft(W, D, T, 0.006, 0.004);                       // top
    for (k = [0 : 3]) translate([-W / 2 + T / 2 + k * (cell + T), 0, 0]) soft(T, D, H, 0.004, 0.003);
    translate([0, D / 2 - 0.006, 0]) wallbox(W - 0.01, H - 0.01, 0.012, 0.002, 0);
}
P("glassClear") for (k = [0 : 2]) translate([0, 0, k * (cell + T)]) soft(W - 0.01, D, T, 0.004, 0.002);
P("ledWhite") for (k = [0 : 2]) translate([0, -(D / 2 - 0.015), k * (cell + T) - 0.003]) cube([W - 0.06, 0.008, 0.006], center = true);