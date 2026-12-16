// lab_holo_beam - 1.12 x 1.5 x 0.97 (W x H x D). The projector beam of the lab's analysis table: a thin-walled
// hexagonal funnel widening from the lens (r 0.36, origin = lens top) to r 0.56 at the top, open at both ends.
// Part "holoBeam" (very faint, no collider, no shadow).
include <../lib/rounded.scad>
part = "all";

P("holoBeam") difference() {
    cylinder(r1 = 0.36, r2 = 0.56, h = 1.5, $fn = 6);
    translate([0, 0, -0.01]) cylinder(r1 = 0.35, r2 = 0.55, h = 1.52, $fn = 6);
}
