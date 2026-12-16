// lamp_drum - 0.87 x 1.0 x 0.87 (W x H x D). Reception drum pendant: a cream fabric drum shade (part "cream",
// painted per room by PaintLamp) between walnut rims, a glowing diffuser closing its bottom and a second one at
// its top (the up-light on the ceiling), a brass spider, a 2.2 cm brass rod and a walnut ceiling canopy.
// Origin = bottom rim center; the canopy top touches the ceiling at Z 1.0 (bottom 3.0 m above the floor under a 4 m ceiling: at 2.75 m it hung into the view). 40-sided rounds.
include <../lib/rounded.scad>
part = "all";

module lring(r0, r1, h, fn = 40) difference() { cylinder(r = r1, h = h, $fn = fn); translate([0, 0, -0.01]) cylinder(r = r0, h = h + 0.02, $fn = fn); }

H = 1.0;            // ceiling
R = 0.42;           // shade radius
DH = 0.34;          // shade height

P("cream") translate([0, 0, 0.02]) lring(R - 0.014, R, DH - 0.04);
P("wood") {
    lring(R - 0.02, R + 0.014, 0.032);                                   // bottom rim
    translate([0, 0, DH - 0.032]) lring(R - 0.02, R + 0.014, 0.032);    // top rim
    translate([0, 0, H - 0.05]) cylinder(r = 0.1, h = 0.05, $fn = 40);  // ceiling canopy
}
P("gold") {
    for (a = [0, 120, 240]) rotate(a) translate([0, -0.011, DH - 0.035]) cube([R - 0.02, 0.022, 0.022]);   // spider
    translate([0, 0, DH - 0.04]) cylinder(r = 0.04, h = 0.06, $fn = 16);                                  // hub
    translate([0, 0, H - 0.1]) cylinder(r = 0.028, h = 0.06, $fn = 16);                                   // collar
}
// the rod: part "rod" (gold, TidyHero/ThinLit: never under ~1.8 px wide on screen; smooth 12-sided sides)
P("rod") translate([0, 0, DH]) cylinder(r = 0.011, h = H - DH - 0.04, $fn = 12);
P("ledWarm") {
    translate([0, 0, 0.012]) cylinder(r = R - 0.016, h = 0.008, $fn = 40);        // bottom diffuser
    translate([0, 0, DH - 0.05]) cylinder(r = R - 0.016, h = 0.008, $fn = 40);    // top diffuser (up-light)
}
