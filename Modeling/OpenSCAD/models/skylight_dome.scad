// skylight_dome - 22 x ~4.9 x 22 (origin = hall center at the ceiling line, Z 0 = 8 m in the game).
// The whole hall ceiling: a light stone slab with a round opening, a ring beam with a light line, and a
// glass dome (spherical cap, 4.5 m tall) on a white triangulated steel frame: radial ribs, rings and
// diagonals, with a small oculus ring at the top.
include <../lib/rounded.scad>
part = "all";

S = 22; Rb = 10.6; capH = 4.5; z0 = 0.3;
Rs = (Rb * Rb + capH * capH) / (2 * capH);      // sphere radius
zc = z0 + capH - Rs;                            // sphere center height
ribs = 16;
phi0 = asin((z0 - zc) / Rs);
levels = [for (j = [0 : 4]) phi0 + j * (86 - phi0) / 4];
function pt(i, j, r = Rs - 0.06) = let(t = i * 360 / ribs, p = levels[j]) [r * cos(p) * cos(t), r * cos(p) * sin(t), zc + r * sin(p)];

P("soffit") difference() {
    translate([0, 0, 0]) linear_extrude(z0) square(S, center = true);
    translate([0, 0, -1]) cylinder(r = Rb, h = 3, $fn = 128);
}
P("stoneLight") translate([0, 0, -0.35]) difference() { cylinder(r = Rb + 0.25, h = 0.35 + z0 + 0.12, $fn = 128); translate([0, 0, -1]) cylinder(r = Rb - 0.15, h = 3, $fn = 128); }
P("ledWhite") translate([0, 0, -0.35]) difference() { cylinder(r = Rb - 0.135, h = 0.025, $fn = 128); translate([0, 0, -1]) cylinder(r = Rb - 0.165, h = 3, $fn = 128); }
P("glassClear") intersection() {
    translate([0, 0, zc]) difference() { sphere(Rs, $fn = 128); sphere(Rs - 0.03, $fn = 128); }
    translate([-Rb - 1, -Rb - 1, z0]) cube([2 * Rb + 2, 2 * Rb + 2, capH + 1]);
}
P("white") {
    for (i = [0 : ribs - 1]) {
        for (j = [0 : 3]) {
            rod(pt(i, j), pt(i, j + 1), 0.07, 10);                           // rib
            rod(pt(i, j), pt(i + 1, j), 0.055, 10);                          // ring
            if ((i + j) % 2 == 0) rod(pt(i, j), pt(i + 1, j + 1), 0.04, 8);  // diagonal
            else rod(pt(i + 1, j), pt(i, j + 1), 0.04, 8);
        }
        rod(pt(i, 4), pt(i + 1, 4), 0.07, 10);                               // oculus ring
    }
    translate([0, 0, z0]) difference() { cylinder(r = Rb - 0.05, h = 0.12, $fn = 128); translate([0, 0, -1]) cylinder(r = Rb - 0.25, h = 3, $fn = 128); }
}