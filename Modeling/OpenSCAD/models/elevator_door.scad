// elevator_door - one curved glass door leaf of the round cab (the right leaf; mirror X for the left).
// Origin = cab center. The leaf covers angles 48..90 deg (closed) just outside the cab glass (r 1.26)
// and slides around the cab when rotated. Steel leading edge with a cyan light line, steel top/bottom rails.
include <../lib/rounded.scad>
part = "all";

r0 = 1.255; r1 = 1.27; a0 = 48; a1 = 90;
module arc(rr0, rr1, z0, h, b0 = a0, b1 = a1) rotate(b0) rotate_extrude(angle = b1 - b0, $fn = 128) translate([rr0, z0]) square([rr1 - rr0, h]);
P("glassClear") arc(r0, r1, 0.06, 2.28);
P("metal") {
    arc(r0 - 0.005, r1 + 0.01, 0.0, 0.06);
    arc(r0 - 0.005, r1 + 0.01, 2.34, 0.06);
    arc(r0 - 0.01, r1 + 0.015, 0.0, 2.4, a1 - 1.6, a1);
}
P("ledCyan") arc(r1 + 0.012, r1 + 0.02, 0.15, 2.1, a1 - 1.0, a1 - 0.4);