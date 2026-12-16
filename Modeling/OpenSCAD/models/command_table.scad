// command_table - 3.6 x 0.78 x 3.6. Round mission table: dark pedestal with a glowing foot ring, glossy
// dark top (Z 0.78) with a cyan light ring and a round holo-projector lens in the middle.
include <../lib/rounded.scad>
part = "all";

P("suitDark") {
    cylinder(r1 = 1.15, r2 = 0.9, h = 0.7, $fn = 96);
    translate([0, 0, 0.7]) cylinder(r = 1.0, h = 0.03, $fn = 96);
}
P("dark") translate([0, 0, 0.73]) difference() {
    softcyl(1.8, 0.05, 0.015, fn = 128);
    translate([0, 0, 0.04]) difference() { cylinder(r = 1.62, h = 0.05, $fn = 128); cylinder(r = 1.58, h = 0.05, $fn = 128); }
}
P("ledCyan") {
    translate([0, 0, 0.775]) difference() { cylinder(r = 1.615, h = 0.004, $fn = 128); translate([0, 0, -0.01]) cylinder(r = 1.585, h = 0.05, $fn = 128); }
    translate([0, 0, 0.0]) difference() { cylinder(r = 1.17, h = 0.02, $fn = 96); translate([0, 0, -0.01]) cylinder(r = 1.12, h = 0.05, $fn = 96); }
}
P("screen") translate([0, 0, 0.76]) cylinder(r = 0.42, h = 0.025, $fn = 64);