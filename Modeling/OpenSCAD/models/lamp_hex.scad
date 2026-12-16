// lamp_hex - 1.2 x 0.8 x 1.04 (W x H x D). Laboratory hex panel lamp: a flat hexagonal housing (part "cream",
// painted per room by PaintLamp: lab mint) with a glowing honeycomb diffuser underneath (a center hex and six
// spokes in steel), a glowing up-light rim on top (it lights the ceiling around it), hung on three 2.2 cm rods with
// ceiling plates. Origin = diffuser center (lowest point); the plates touch the ceiling at Z 0.8.
// Hexagons have flat sides front/back (OpenSCAD circle $fn = 6); the housing edge is two 30-degree facets.
include <../lib/rounded.scad>
part = "all";

H = 0.8;            // ceiling
RP = 0.6;           // housing circumradius
TH = 0.1;           // housing thickness (above the diffuser)
RD = 0.5;           // diffuser circumradius

module hex(r, h) linear_extrude(h) circle(r, $fn = 6);
module hexring(r0, r1, h) linear_extrude(h) difference() { circle(r1, $fn = 6); circle(r0, $fn = 6); }
// hexagonal slab z0..z1 with its outer edges broken into 30-degree facets (k = facet size)
module hexslab(r, z0, z1, k) hull() for (t = [0, 30, 60, 90]) {
    p = k * (1 - cos(t)); q = k * (1 - sin(t));
    translate([0, 0, z0 + q]) hex(r - p, z1 - z0 - 2 * q);
}

P("cream") {
    hexslab(RP, 0.012, 0.012 + TH, 0.03);
    translate([0, 0, 0.012 + TH]) hex(0.22, 0.05);                      // hub
}
P("metal") {
    translate([0, 0, 0.002]) hexring(RD, RD + 0.045, 0.02);              // diffuser frame
    translate([0, 0, 0]) hexring(0.2, 0.235, 0.016);                     // center cell
    for (a = [0 : 60 : 300]) rotate(a) translate([0.2, -0.0125, 0]) cube([RD - 0.2, 0.025, 0.016]);   // spokes to the corners
    for (a = [30, 150, 270]) rotate(a)
        translate([0.42, 0, 0.012 + TH - 0.01]) cylinder(r = 0.028, h = 0.05, $fn = 12);          // rod clamp
}
// the rods: part "rod" (TidyHero/ThinLit: never under ~1.8 px wide on screen; smooth 12-sided sides)
P("rod") for (a = [30, 150, 270]) rotate(a)
    translate([0.42, 0, 0.012 + TH]) cylinder(r = 0.011, h = H - 0.012 - TH - 0.025, $fn = 12);
P("cream") for (a = [30, 150, 270]) rotate(a) translate([0.42, 0, H - 0.025]) cylinder(r = 0.06, h = 0.025, $fn = 16);   // ceiling plates
P("ledWhite") {
    translate([0, 0, 0.004]) hex(RD + 0.001, 0.008);                     // diffuser (under the frame and spokes)
    translate([0, 0, 0.012 + TH - 0.002]) hexring(RP - 0.1, RP - 0.06, 0.012);   // up-light rim on top
}
