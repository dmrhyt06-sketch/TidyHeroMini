// belt_team — 0.38 x 0.07 x 0.30. The team's utility belt, buckled and lying flat.
// Archetype: gadget belt with pouches. Own design: dark leather strap, rounded brass capsule
// pouches, and the team's hexagon buckle with an upward chevron.
include <../lib/rounded.scad>
part = "all";

RX = 0.16; RY = 0.12;   // inner ellipse radii
BAND = 0.05;            // strap height
TH = 0.012;             // strap thickness

module ellipse(rx, ry) scale([rx, ry]) circle(r = 1, $fn = 96);

P("leather") linear_extrude(BAND) difference() { ellipse(RX + TH, RY + TH); ellipse(RX, RY); }

// Capsule pouches around the back and sides (buckle sits at the front, -Y)
P("gold") for (a = [20, 52, 84, 116, 148, 200, 232, 340]) {
    x = (RX + TH + 0.012) * cos(a); y = (RY + TH + 0.012) * sin(a);
    translate([x, y, 0.004]) rotate([0, 0, a + 90]) hull() {
        translate([0, 0, 0.012]) scale([1, 0.6, 1]) cylinder(r = 0.016, h = 0.03, $fn = 20);
        translate([0, 0, 0.042]) scale([1, 0.6, 0.5]) sphere(r = 0.016, $fn = 20);
        translate([0, 0, 0.012]) scale([1, 0.6, 0.5]) sphere(r = 0.016, $fn = 20);
    }
}
// Buckle: hexagon plate with a raised chevron
P("steel") translate([0, -(RY + TH) + 0.002, BAND / 2]) rotate([90, 0, 0]) rotate([0, 0, 30]) cylinder(r = 0.034, h = 0.01, $fn = 6);
P("heroSpark") translate([0, -(RY + TH) - 0.008, BAND / 2 - 0.012]) rotate([90, 0, 0])
    linear_extrude(0.004) polygon([[-0.02, 0], [0, 0.022], [0.02, 0], [0.012, 0], [0, 0.012], [-0.012, 0]]);
