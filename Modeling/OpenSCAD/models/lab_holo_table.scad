// lab_holo_table - 2.8 x 0.98 x 2.42 (W x H x D). Laboratory analysis table, built like the armory kit: a hexagonal
// stack of chunky layers (dark set-in toe kick, teal body with louvered and plated side panels, light waist band,
// wide teal top with a light console rim), a dark recessed deck with panel seams, three sloped console pods with a
// screen and a row of buttons each, and a raised projector ring with a glowing lens in the middle (the hologram
// stands on it: lab_holo_beam / lab_holo_emblem). Flat hex sides face front/back (circle $fn = 6).
// Parts (LabPaint in Unity): suitDark = lab teal body, paintSteel = light mint plate, rubber = deep teal recess,
// gold = lab green accent, metal = bare steel, screen, ledCyan (lens), glowCyan (buttons), red (one button).
include <arm_lib.scad>
part = "all";

RT = 1.4;           // top circumradius (apothem 1.212)
RB = 1.02;          // body circumradius (apothem 0.883)
ZT = 0.74;          // top slab bottom
ZD = 0.88;          // deck height
AB = RB * cos(30);  // body apothem
AT = RT * cos(30);  // top apothem

module hex(r, h) linear_extrude(h) circle(r, $fn = 6);
module hexring(r0, r1, h) linear_extrude(h) difference() { circle(r1, $fn = 6); circle(r0, $fn = 6); }
module hexslab(r, z0, z1, k) hull() for (t = [0, 30, 60, 90]) {
    p = k * (1 - cos(t)); q = k * (1 - sin(t));
    translate([0, 0, z0 + q]) hex(r - p, z1 - z0 - 2 * q);
}
// the six sides: children are built for the front side (normal -Y) and turned to each side's normal (30 + 60 k)
module sides(ks = [0 : 5]) for (k = ks) rotate(30 + 60 * k + 90) children();

// ---- base ----
P("rubber") hex(RB - 0.09, 0.09);                                         // toe kick
P("suitDark") hexslab(RB, 0.07, 0.62, 0.05);                              // body
P("paintSteel") translate([0, 0, 0.6]) hexslab(RB - 0.06, 0, 0.16, 0.025);   // waist band
// side panels: louvers on three sides, a plate with a status light and bolts on the others
sides() {
    w = RB * 0.5 - 0.1;                                                   // half the panel width (side length = RB)
    P("rubber") fplate(-w, 0.16, w, 0.52, -AB - 0.004, 0.016, 0.006);
}
sides([0, 2, 4]) {
    w = RB * 0.5 - 0.14;
    P("paintSteel") louvre(-w, 0.18, w, 0.5, -AB - 0.02, 3, 0.026);
}
sides([1, 3, 5]) {
    P("paintSteel") fplate(-0.22, 0.2, 0.22, 0.46, -AB - 0.03, 0.026, 0.012);
    P("gold") fplate(-0.16, 0.3, 0.16, 0.36, -AB - 0.045, 0.016, 0.006);
    P("metal") bolts([[-0.18, 0.24], [0.18, 0.24], [-0.18, 0.42], [0.18, 0.42]], -AB - 0.044, 0.018, 0.014);
}

// ---- top ----
P("suitDark") hexslab(RT, ZT, ZD - 0.02, 0.035);                          // top slab
P("paintSteel") translate([0, 0, ZD - 0.03]) hexring(RT - 0.13, RT - 0.02, 0.05);   // console rim
P("rubber") translate([0, 0, ZD - 0.03]) hex(RT - 0.128, 0.03);         // recessed deck (top at ZD)
P("suitDark") for (a = [0 : 60 : 300]) rotate(a) translate([0.58, -0.02, ZD - 0.004]) cube([RT - 0.13 - 0.6, 0.04, 0.012]);   // deck seams
P("gold") translate([0, 0, ZD - 0.03]) hexring(RT - 0.02, RT + 0.004, 0.02);   // green edge line

// console pods on three sides: a sloped block on the rim with a screen and three buttons in front of it
PY0 = -AT + 0.07; PY1 = -AT + 0.42;
function pod_s(y) = ZD + 0.03 + (y - PY0) * 0.1 / (PY1 - PY0);           // pod slope surface
sides([1, 3, 5]) {
    y0 = PY0; y1 = PY1;
    P("suitDark") xprism(-0.34, 0.34) polygon([[y0, ZD], [y0, ZD + 0.03], [y1, ZD + 0.13], [y1, ZD]]);
    ya = y0 + 0.1; yb = y1 - 0.04;
    P("screen") xprism(-0.27, 0.27) polygon([[ya, pod_s(ya) + 0.006], [yb, pod_s(yb) + 0.006], [yb, pod_s(yb) - 0.008], [ya, pod_s(ya) - 0.008]]);
    for (i = [0 : 2]) let(x = -0.14 + i * 0.14, yc = y0 + 0.05)
        P(i == 2 ? "red" : "glowCyan") translate([x, yc, pod_s(yc) - 0.006]) rotate([16, 0, 0]) cylinder(r = 0.024, h = 0.018, $fn = 12);
}
// projector: steel ring on a light collar, glowing lens, six green emitters
P("paintSteel") translate([0, 0, ZD - 0.01]) cylinder(r = 0.52, h = 0.03, $fn = 36);
P("metal") translate([0, 0, ZD + 0.02]) difference() { cylinder(r = 0.46, h = 0.07, $fn = 36); translate([0, 0, 0.03]) cylinder(r = 0.37, h = 0.1, $fn = 36); }
P("ledCyan") translate([0, 0, ZD + 0.02]) cylinder(r = 0.37, h = 0.04, $fn = 36);
P("gold") for (a = [0 : 60 : 300]) rotate(a + 30) translate([0.415, 0, ZD + 0.09]) cylinder(r = 0.028, h = 0.012, $fn = 6);
