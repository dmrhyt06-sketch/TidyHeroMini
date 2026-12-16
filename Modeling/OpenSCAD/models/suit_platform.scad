// suit_platform - 3.4 x 0.1 x 3.4. Round suit-up pad: dark outer ring, metal deck with radial grooves,
// glowing rings and a white center disc. Low enough to walk onto.
include <../lib/rounded.scad>
part = "all";

P("suitDark") {
    softcyl(1.7, 0.06, 0.02, fn = 96);
    for (a = [0 : 30 : 359]) rotate(a) translate([0.95, -0.012, 0.09]) cube([0.45, 0.024, 0.012]);  // grooves
}
P("metal") translate([0, 0, 0.0]) difference() { cylinder(r = 1.45, h = 0.095, $fn = 96); translate([0, 0, -0.01]) cylinder(r = 0.72, h = 0.2, $fn = 64); }
P("ledCyan") {
    translate([0, 0, 0.09]) difference() { cylinder(r = 1.5, h = 0.012, $fn = 96); translate([0, 0, -0.01]) cylinder(r = 1.46, h = 0.05, $fn = 96); }
    translate([0, 0, 0.09]) difference() { cylinder(r = 0.72, h = 0.012, $fn = 64); translate([0, 0, -0.01]) cylinder(r = 0.66, h = 0.05, $fn = 64); }
}
P("white") cylinder(r = 0.66, h = 0.1, $fn = 64);