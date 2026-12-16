// Family: claw_glove — clawed gloves / bracers with 2–4 blunt toy blades (hero gear), lying palm-down,
// fingers / blades pointing +X. Units: meters. Z up, front = -Y, origin = bottom-center.
// Parts: body (owner hero color armor), blade metal, glove material, accent.
include <../../lib/rounded.scad>
part = "all";
v = 0;
$fn = 10;

// [hand (0 open glove, 1 fist, 2 bracer only), blades, blade shape, blade length, fan angle,
//  blade part, glove part, accent part]
// blade shape: 0 straight, 1 down-curved, 2 short fingertip hooks, 3 leaf, 4 wavy
V = [
    [1, 3, 0, 0.20, 0,  "steel", "leather", "gold"],    // 0 Üç Bıçaklı Pençe Eldiveni
    [2, 2, 1, 0.24, 0,  "steel", "dark",    "gold"],    // 1 İki Bıçaklı Pençe Bilekliği
    [0, 4, 2, 0.04, 0,  "steel", "leather", "gold"],    // 2 Uçları Pençeli Eldiven
    [1, 3, 1, 0.19, 0,  "gold",  "dark",    "steel"],   // 3 Kavisli Pençe Eldiveni
    [2, 3, 0, 0.17, 14, "steel", "leather", "gold"],    // 4 Yelpaze Pençe Bilekliği
    [1, 4, 0, 0.09, 0,  "steel", "leather", "gold"],    // 5 Kısa Pençeli Yumruk
    [2, 2, 3, 0.20, 9,  "gold",  "dark",    "steel"],   // 6 Yaprak Bıçaklı Bileklik
    [1, 3, 4, 0.18, 0,  "steel", "dark",    "gold"],    // 7 Dalgalı Pençe Eldiveni
];
p = V[v];
HAND = p[0]; NB = p[1]; BS = p[2]; BL = p[3]; FAN = p[4]; BP = p[5]; GP = p[6]; AP = p[7];

RZ = 0.028; RY = 0.043;                         // cuff half-height / half-width
CX0 = HAND == 2 ? -0.13 : -0.22;                 // cuff start x
CX1 = HAND == 2 ? 0.06 : -0.045;                 // cuff end x
ZB = HAND == 2 ? 2 * RZ + 0.01 : 0.046;          // blade base height
XB = HAND == 2 ? 0.0 : 0.005;                    // blade root x
xmax = BS == 2 ? 0.115 + BL : max(XB + BL + 0.01, HAND == 0 ? 0.12 : 0.075);
xshift = -(xmax + CX0) / 2;
CV = min(0.05, ZB - 0.012);            // blade droop for curved blades

module blunt(a = 0.003) offset(r = a) offset(delta = -a) children();
module blade2d() blunt() {
    if (BS == 0) polygon([[0, -0.012], [BL * 0.8, -0.009], [BL, 0.002], [BL * 0.82, 0.012], [0, 0.013]]);
    if (BS == 1) polygon(concat(
        [for (i = [0 : 6]) let(t = i / 6) [BL * t, 0.013 - CV * t * t]],
        [[BL + 0.008, -CV - 0.004]],
        [for (i = [6 : -1 : 0]) let(t = i / 6) [BL * t * 0.97, -0.012 - CV * t * t + 0.008 * t]]));
    if (BS == 2) polygon([[0, -0.006], [BL * 0.6, -0.008], [BL, -0.026], [BL * 0.9, -0.002], [BL * 0.4, 0.009], [0, 0.009]]);
    if (BS == 3) polygon([[0, -0.01], [BL * 0.25, -0.012], [BL * 0.6, -0.022], [BL, 0], [BL * 0.6, 0.024], [BL * 0.25, 0.014], [0, 0.012]]);
    if (BS == 4) polygon(concat(
        [for (i = [0 : 8]) let(t = i / 8) [BL * t, 0.011 + 0.012 * sin(t * 540)]],
        [[BL + 0.012, 0.012 * sin(540)]],
        [for (i = [8 : -1 : 0]) let(t = i / 8) [BL * t, -0.011 + 0.012 * sin(t * 540)]]));
}
module blade() rotate([90, 0, 0]) linear_extrude(0.007, center = true) blade2d();

translate([xshift, 0, 0]) {
    // cuff along X with rims
    P("body") translate([(CX0 + CX1) / 2, 0, RZ]) rotate([0, 90, 0]) scale([RZ, RY, 1]) cylinder(r = 1, h = CX1 - CX0, center = true, $fn = 16);
    P(AP) for (x = [CX0 + 0.008, CX1 - 0.008]) translate([x, 0, RZ]) rotate([0, 90, 0]) scale([RZ + 0.004, RY + 0.004, 1])
        cylinder(r = 1, h = 0.016, center = true, $fn = 16);
    // hand
    if (HAND != 2) {
        P(GP) translate([-0.01, 0, 0]) soft(0.11, 0.09, 0.036, 0.022, 0.012, 2);
        P(GP) rod([-0.03, -0.045, 0.014], [0.015, -0.062, 0.012], 0.012, 8);                 // thumb
        if (HAND == 0) for (y = [-0.0345, -0.0115, 0.0115, 0.0345]) P(GP) rod([0.04, y, 0.016], [0.105 - abs(y) * 0.4, y, 0.011], 0.0098, 8);
        if (HAND == 1) P(GP) hull() for (y = [-0.035, 0.035]) translate([0.045, y, 0.02]) sphere(r = 0.02, $fn = 8);
        if (HAND == 0) P(AP) for (y = [-0.0345, -0.0115, 0.0115, 0.0345]) translate([0.04, y, 0.026]) sphere(r = 0.009, $fn = 8);
    }
    // blade housing
    hw = NB * 0.024 + 0.014;
    if (BS != 2) P("body") translate([XB - 0.035, 0, ZB - 0.02]) soft(0.075, hw + (FAN > 0 ? 0.02 : 0), 0.03, 0.01, 0.008, 1);
    if (BS != 2) P(AP) for (i = [0 : NB - 1]) translate([XB + 0.002, (i - (NB - 1) / 2) * 0.024, ZB + 0.006]) cube([0.012, 0.016, 0.012], center = true);
    // blades
    P(BP) {
        if (BS == 2) for (y = [-0.0345, -0.0115, 0.0115, 0.0345]) translate([0.105 - abs(y) * 0.4, y, 0.016]) blade();
        else for (i = [0 : NB - 1]) let(o = i - (NB - 1) / 2)
            translate([XB - 0.03, o * 0.024, ZB]) rotate(o * FAN) translate([0.0, 0, 0]) blade();
    }
}
