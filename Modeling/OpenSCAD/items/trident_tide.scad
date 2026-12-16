// trident_tide — 0.30 x 1.70 x 0.06. Tide's trident, modeled standing (it is hung / laid sideways in game).
// Archetype: sea-king trident. Own design: silver wave-curled prongs, blue pearl core, Tide-blue grip wraps.
include <../lib/rounded.scad>
part = "all";

L = 1.70;
SHAFT_R = 0.016;
HEAD = 1.36;    // where the head starts

// Smooth curved tine through a list of points, tapering to a tip
module tine(pts, r0 = 0.014, r1 = 0.003) {
    n = len(pts) - 1;
    for (i = [0 : n - 1]) hull() {
        translate(pts[i]) sphere(r = r0 + (r1 - r0) * i / n, $fn = 14);
        translate(pts[i + 1]) sphere(r = r0 + (r1 - r0) * (i + 1) / n, $fn = 14);
    }
}

P("steel") {
    translate([0, 0, 0.03]) cylinder(r = SHAFT_R, h = HEAD - 0.03, $fn = 20);             // shaft
    // crossbar: a shallow wave from side to side
    tine([[-0.13, 0, HEAD + 0.07], [-0.08, 0, HEAD + 0.02], [0, 0, HEAD + 0.04], [0.08, 0, HEAD + 0.02], [0.13, 0, HEAD + 0.07]], 0.016, 0.016);
    // center prong (straight) with a flat leaf blade tip
    translate([0, 0, HEAD]) cylinder(r = 0.015, h = 0.24, $fn = 20);
    translate([0, 0, HEAD + 0.24]) scale([1, 0.35, 1]) cylinder(r1 = 0.03, r2 = 0, h = 0.1, $fn = 4);
    // side prongs curl outward like breaking waves, then rise
    for (s = [-1, 1]) {
        tine([[s * 0.13, 0, HEAD + 0.07], [s * 0.145, 0, HEAD + 0.14], [s * 0.125, 0, HEAD + 0.22], [s * 0.1, 0, HEAD + 0.28]], 0.014, 0.004);
        translate([s * 0.1, 0, HEAD + 0.28]) scale([1, 0.35, 1]) cylinder(r1 = 0.02, r2 = 0, h = 0.06, $fn = 4);
    }
}
P("gold") {
    translate([0, 0, 0]) cylinder(r1 = 0.02, r2 = 0.022, h = 0.035, $fn = 20);          // butt cap
    translate([0, 0, HEAD - 0.05]) cylinder(r1 = 0.02, r2 = 0.034, h = 0.07, $fn = 20);  // head collar
}
P("gemBlue") translate([0, 0, HEAD + 0.05]) scale([1, 0.7, 1]) sphere(r = 0.03, $fn = 24);  // pearl core
P("heroTide") for (z = [0.5 : 0.045 : 0.82]) translate([0, 0, z]) cylinder(r = SHAFT_R + 0.004, h = 0.03, $fn = 20);
