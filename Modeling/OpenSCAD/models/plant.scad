// plant — 0.9 x 1.5 x 0.9. Terracotta pot (dia 0.55, h 0.5) with a lush foliage clump.
include <../lib/rounded.scad>
part = "all";

P("pot") {
    cylinder(r1 = 0.22, r2 = 0.26, h = 0.44, $fn = 36);
    translate([0, 0, 0.42]) softcyl(0.275, 0.08, 0.02, fn = 36);   // rim, top at 0.5
}
P("plant") {
    // soil/base of foliage
    translate([0, 0, 0.44]) cylinder(r = 0.245, h = 0.05, $fn = 36);
    // stems
    for (a = [0, 120, 240]) rod([0, 0, 0.47], [0.12 * cos(a), 0.12 * sin(a), 0.8], 0.022, 8);
    blobs = [
        [[ 0.00,  0.00, 0.95], 0.36],
        [[ 0.18,  0.08, 0.82], 0.275],
        [[-0.19, -0.06, 0.85], 0.265],
        [[ 0.04, -0.19, 0.88], 0.265],
        [[-0.05,  0.19, 0.90], 0.265],
        [[ 0.05,  0.02, 1.245], 0.255],
        [[-0.13,  0.09, 1.12], 0.22],
        [[ 0.15, -0.10, 1.10], 0.20],
        [[ 0.20,  0.16, 1.02], 0.18],
        [[-0.20, -0.18, 1.04], 0.17]
    ];
    for (b = blobs) translate(b[0]) sphere(b[1], $fn = 20);
}
