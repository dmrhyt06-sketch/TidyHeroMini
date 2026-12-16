// elevator_portal - 3.5 x 3.1 x 0.3. Round portal around the elevator door on the reception wall
// (origin = floor at the wall face, front = -Y = into the reception): a thick brushed-steel ring cut by
// the floor into a solid base, dark tinted panels inside it with glowing cyan arcs either side of the 1.6 x 2.2 door
// opening, and a short light arc above the door.
include <../lib/rounded.scad>
part = "all";

Ro = 1.75; Ri = 1.45; Dp = 0.3; zc = 1.35;
module disc(r, y0, t) translate([0, y0, zc]) rotate([90, 0, 0]) cylinder(r = r, h = t, $fn = 128);
module door_hole() translate([0, -1, 1.1]) cube([1.62, 3, 2.2 + 0.02], center = true);
module floor_clip() translate([-3, -3, 0]) cube([6, 6, 6]);
module arc2d(r0, r1, a0, a1) intersection() {
    difference() { circle(r1, $fn = 128); circle(r0, $fn = 128); }
    polygon([[0, 0], for (k = [0 : 12]) let(a = a0 + (a1 - a0) * k / 12) [3 * cos(a), 3 * sin(a)]]);
}

// The ring's lower part becomes a solid steel base that sits on the floor (no thin foot); the doorway
// itself is cut out so the threshold stays flush.
module base_segment() intersection() { disc(Ro, 0, Dp); translate([-3, -Dp - 0.01, 0]) cube([6, Dp + 0.02, 0.42]); }
P("metal") intersection() {
    floor_clip();
    difference() { union() { difference() { disc(Ro, 0, Dp); disc(Ri, 0.01, Dp + 0.02); } base_segment(); } door_hole(); }
}
P("suitDark") intersection() { floor_clip(); difference() { disc(Ri, 0, 0.03); door_hole(); } }
P("ledCyan") translate([0, -0.035, zc]) rotate([90, 0, 0]) linear_extrude(0.01) {
    arc2d(1.22, 1.29, 145, 228);     // left arc
    arc2d(1.22, 1.29, -48, 35);      // right arc
    arc2d(1.36, 1.4, 62, 118);       // over the door
}