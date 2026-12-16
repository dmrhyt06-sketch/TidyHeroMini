// lamp_dome - 0.77 x 1.05 x 0.77 (W x H x D). Training-hall industrial dome pendant: a deep dome shade (part
// "cream", painted per room by PaintLamp: training orange) with a brass rim, a wire cage around the bulb under it,
// a glowing up-light ring around the neck (it lights the ceiling: the lamp's "Tavan Parıltısı"), hung on a 2.6 cm
// rod from a ceiling canopy. Origin = lowest point (cage bottom); the canopy top touches the ceiling at Z 1.05 (bottom 2.95 m above the floor under a 4 m ceiling).
// Round parts are 32-sided; the shade profile steps 15 degrees (no ink creases on it).
include <../lib/rounded.scad>
part = "all";

module lring(r0, r1, h, fn = 32) difference() { cylinder(r = r1, h = h, $fn = fn); translate([0, 0, -0.01]) cylinder(r = r0, h = h + 0.02, $fn = fn); }

H = 1.05;           // ceiling
R = 0.37;           // shade rim radius
ZR = 0.17;          // shade rim height
DH = 0.27;          // dome height above the rim
NECK = 0.12;        // neck radius
T = 0.02;           // shell thickness
FN = 32;

function outer(t) = [NECK + (R - NECK) * cos(t), ZR + DH * sin(t)];
function inner(t) = [NECK - T + (R - NECK) * cos(t), ZR + DH * sin(t) - T];

P("cream") rotate_extrude($fn = FN) polygon(concat([for (t = [0 : 15 : 90]) outer(t)], [for (t = [90 : -15 : 0]) inner(t)]));
P("gold") translate([0, 0, ZR - 0.02]) lring(R - 0.012, R + 0.014, 0.04, FN);
// socket cap on the neck, a collar on the rod, the rod, the ceiling canopy
P("cream") {
    translate([0, 0, ZR + DH - 0.01]) cylinder(r = 0.085, h = 0.09, $fn = FN);
    translate([0, 0, H - 0.045]) cylinder(r = 0.11, h = 0.045, $fn = FN);
}
P("metal") {
    translate([0, 0, ZR + DH + 0.075]) cylinder(r = 0.03, h = 0.05, $fn = 12);
    translate([0, 0, H - 0.09]) cylinder(r = 0.03, h = 0.05, $fn = 12);
}
// Part "rod" = the thin wires (rod + cage), drawn with TidyHero/ThinLit (never under ~1.8 px wide on screen, so they
// don't break into dashes far away). Its sides must be smooth (>= 12 sides: the importer smooths under 40 degrees),
// or the faces part when the shader widens them.
P("rod") {
    translate([0, 0, ZR + DH + 0.07]) cylinder(r = 0.013, h = H - (ZR + DH + 0.07) - 0.04, $fn = 12);
    // cage: a bottom ring and six bars up to the rim (round bars, 12 sides)
    translate([0, 0, 0.012]) rotate_extrude($fn = 24) translate([0.13, 0]) circle(0.012, $fn = 12);
    for (a = [0 : 60 : 300]) rotate(a) for (s = [[[0.13, 0, 0.012], [0.22, 0, 0.07]], [[0.22, 0, 0.07], [R - 0.05, 0, ZR - 0.005]]])
        hull() { translate(s[0]) sphere(0.011, $fn = 12); translate(s[1]) sphere(0.011, $fn = 12); }
}
// bulb (glows in the room's lamp color) and the up-light ring around the neck
P("ledWarm") {
    translate([0, 0, 0.16]) sphere(0.085, $fn = 24);
    translate([0, 0, ZR + 0.08]) cylinder(r = 0.03, h = DH - 0.09, $fn = 12);
    translate([0, 0, ZR + DH - 0.012]) lring(NECK - 0.004, NECK + 0.035, 0.022, FN);
}
