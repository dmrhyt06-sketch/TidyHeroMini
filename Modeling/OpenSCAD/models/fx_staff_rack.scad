// fx_staff_rack - 2.4 x 2.05 x 0.45. Slat-wall staff rack: two columns of 12 staffs lying on paired cradle
// hooks (upturned steel lips), a light line along the wall behind every row, and one "crown" cradle centered
// on top on a hero-color hexagon backplate. Hero-color frame posts and base fascia.
// Item: baton_staff (modeled lying along X, up to 1.10 x 0.045 x 0.176). itemEuler (0,0,0), anchor bottom =
// underside on the two hooks (hooks at +-0.17 m from the slot so even the 0.5 m batons rest on both).
include <fx_lib.scad>
part = "all";

ID = "fx_staff_rack"; FAMILY = "baton_staff"; ANCHOR = "bottom"; IE = [0, 0, 0];
IB = [1.10, 0.045, 0.176]; SIZE = [2.4, 2.05, 0.45];
W = 2.4; H = 2.05; D = 0.45;
CX = [-0.59, 0.59]; YS = -0.06; PF = 0.05;            // column centers, slot Y (box center), wall front face
RZ = [for (k = [0 : 11]) 0.30 + 0.12 * k];
CROWN = [0, YS, 1.82];
SLOTS = concat([for (z = RZ) for (x = CX) [[x, YS, z], [0, 0, 0]]], [[CROWN, [0, 0, 0]]]);
HK = 0.17;

module item() translate([0, 0, e]) linear_extrude(0.045 - 2 * e) square([1.1 - 2 * e, 0.176 - 2 * e], center = true);

module hook(x, z) P("metal") {
    boxab([x - 0.009, YS - 0.1, z - 0.016], [x + 0.009, PF, z]);                      // arm
    boxab([x - 0.009, YS - 0.112, z - 0.016], [x + 0.009, YS - 0.1, z + 0.028]);      // upturned lip
    translate([x, YS - 0.106, z + 0.028]) rotate([0, 90, 0]) cylinder(r = 0.006, h = 0.018, center = true, $fn = 10);
}
module fixture() {
    for (s = SLOTS) for (sx = [-1, 1]) hook(s[0][0] + sx * HK, s[0][2]);
    P("suitDark") {
        difference() {
            boxab([-W / 2 + 0.05, PF, 0.06], [W / 2 - 0.05, PF + 0.04, H - 0.04]);
            for (z = RZ) translate([0, PF, z + 0.07]) cube([W - 0.2, 0.024, 0.014], center = true);   // slat grooves
        }
        boxab([-W / 2 + 0.05, -D / 2, 0], [W / 2 - 0.05, D / 2, 0.06]);                                // base
        for (sx = [-1, 1]) translate([sx * (W / 2 - 0.02), PF + 0.01, 0]) soft(0.04, 0.14, H, 0.008, 0.004);
    }
    P("glow") for (z = RZ) translate([0, PF + 0.006, z + 0.07]) cube([W - 0.22, 0.006, 0.008], center = true);
    P("accent") {
        for (sx = [-1, 1]) translate([sx * (W / 2 - 0.02), PF - 0.06 - 0.004, H / 2]) cube([0.03, 0.008, H - 0.1], center = true);
        translate([0, PF - 0.004, CROWN[2] + 0.04]) rotate([90, 0, 0]) translate([0, 0, -0.004]) linear_extrude(0.008)
            difference() { scale([1, 0.55]) circle(0.33, $fn = 6); scale([1, 0.55]) circle(0.3, $fn = 6); }
        translate([0, -D / 2, 0.03]) cube([W - 0.12, 0.008, 0.04], center = true);
    }
    P("glow") translate([0, PF - 0.003, CROWN[2] + 0.04]) rotate([90, 0, 0]) translate([0, 0, -0.003]) linear_extrude(0.006)
        difference() { scale([1, 0.55]) circle(0.29, $fn = 6); scale([1, 0.55]) circle(0.275, $fn = 6); }
}

fx_main();
