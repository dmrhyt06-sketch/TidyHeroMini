// elevator_cab - 2.66 x 2.98 x 2.66 (origin = cab floor center, floor top at Z 0; front/doors = +Y,
// i.e. toward the reception). Round glass capsule: steel platform with a grille floor and a glowing base
// ring, clear glass wall (front opening 84 deg for the doors), steel posts, handrail, steel top with
// cyan light rings on the ceiling.
include <../lib/rounded.scad>
part = "all";

R = 1.23; open = 42;      // glass radius, half-angle of the door opening around +Y
module sector_cut(a) rotate(90 - a) rotate_extrude(angle = 2 * a, $fn = 96) square([3, 6]);   // pie wedge around +Y
module ring(r0, r1, z0, h, cut = true) difference() {
    translate([0, 0, z0]) difference() { cylinder(r = r1, h = h, $fn = 128); translate([0, 0, -0.01]) cylinder(r = r0, h = h + 0.02, $fn = 128); }
    if (cut) translate([0, 0, -1]) sector_cut(open);
}

P("suitDark") {
    translate([0, 0, -0.22]) cylinder(r = 1.33, h = 0.2, $fn = 128);                 // platform body
    for (k = [0 : 6]) translate([0, 0, -0.02]) difference() { cylinder(r = 0.25 + k * 0.15, h = 0.02, $fn = 96); cylinder(r = 0.2 + k * 0.15, h = 0.03, $fn = 96); }
}
P("metal") {
    translate([0, 0, -0.02]) difference() { cylinder(r = 1.21, h = 0.015, $fn = 128); for (k = [0 : 6]) cylinder(r = 0.25 + k * 0.15, h = 0.03, $fn = 96); }  // floor rings
    ring(R - 0.02, 1.33, 0, 0.1);                                                     // base band
    translate([0, 0, 2.42]) cylinder(r = 1.33, h = 0.34, $fn = 128);                  // top cap
    for (a = [90 - open, 90 + open, 180 + 15, 360 - 15, 270]) rotate(a) translate([R + 0.01, 0, 0]) cylinder(r = 0.045, h = 2.45, $fn = 16);  // posts
    ring(1.1, 1.14, 0.95, 0.04);                                                      // handrail
}
P("glassClear") ring(R - 0.012, R, 0.1, 2.32);
P("white") translate([0, 0, 2.4]) cylinder(r = 1.2, h = 0.02, $fn = 128);             // ceiling
P("ledCyan") {
    for (r = [0.35, 0.7, 1.05]) translate([0, 0, 2.395]) difference() { cylinder(r = r + 0.03, h = 0.01, $fn = 96); translate([0, 0, -0.01]) cylinder(r = r, h = 0.05, $fn = 96); }
    translate([0, 0, -0.2]) difference() { cylinder(r = 1.345, h = 0.03, $fn = 128); translate([0, 0, -0.01]) cylinder(r = 1.3, h = 0.05, $fn = 128); }   // glowing base ring
}