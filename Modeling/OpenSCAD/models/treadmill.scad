// treadmill — 0.9 x 1.2 x 2.0. Belt along Y, console/handles at the -Y end.
include <../lib/rounded.scad>
part = "all";

P("dark") {
    translate([0, 0.05, 0.03]) soft(0.8, 1.9, 0.13, 0.08, 0.03);          // deck 0.03..0.16
    translate([0, 0.08, 0.15]) soft(0.6, 1.72, 0.025, 0.05, 0.008);       // belt
    translate([0, -0.78, 0.03]) soft(0.8, 0.3, 0.22, 0.08, 0.05);         // motor hood
    translate([0, -0.9, 1.04]) soft(0.86, 0.2, 0.16, 0.06, 0.04);         // console 1.04..1.2, y -1.0..-0.8
    for (x = [-0.3, 0.3], y = [-0.85, 0.9]) translate([x, y, 0]) cylinder(r = 0.03, h = 0.04, $fn = 12); // feet
}
P("metal") {
    for (s = [-1, 1]) {
        translate([s * 0.42, 0.05, 0.13]) soft(0.06, 1.86, 0.05, 0.02, 0.01);   // side rails
        rod([s * 0.4, -0.82, 0.18], [s * 0.4, -0.88, 1.06], 0.025, 12);         // uprights
        rod([s * 0.42, -0.86, 1.0], [s * 0.42, -0.42, 1.0], 0.02, 12);          // handles
    }
    translate([0, -0.86, 1.0]) xrod(0.84, 0.02, 12);
}
P("screen") translate([0, -0.9, 1.198]) linear_extrude(0.002) rr2(0.5, 0.12, 0.02);  // display flush on console top
