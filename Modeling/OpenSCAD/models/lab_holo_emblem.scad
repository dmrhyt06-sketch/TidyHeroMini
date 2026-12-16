// lab_holo_emblem - 1.0 x 1.5 x 1.0 (W x H x D). The hologram over the lab's analysis table (origin = projector
// lens top): the Team emblem (pointy-top hexagon with an upward chevron, 0.84 m) standing at Z 0.95, with two flat
// hex scan rings around its foot and its top. One part ("holoBeam" so it has no collider and no shadow; Unity gives
// it the light hologram tint, M.holo). It turns slowly (HoloSpin). Our own emblem, no other IP.
include <../lib/rounded.scad>
part = "all";

EZ = 0.95;          // emblem center
RE = 0.42;          // emblem hexagon circumradius
T = 0.045;          // emblem depth

module emblem2d() {
    difference() { rotate(30) circle(RE, $fn = 6); rotate(30) circle(RE - 0.075, $fn = 6); }
    // upward chevron
    polygon([[-0.2, -0.16], [0, 0.04], [0.2, -0.16], [0.2, -0.05], [0, 0.15], [-0.2, -0.05]]);
}

P("holoBeam") {
    translate([0, 0, EZ]) rotate([90, 0, 0]) linear_extrude(T, center = true) emblem2d();
    for (z = [0.36, 1.48]) translate([0, 0, z]) linear_extrude(0.012) difference() { circle(z < 1 ? 0.44 : 0.36, $fn = 6); circle(z < 1 ? 0.41 : 0.335, $fn = 6); }
}
