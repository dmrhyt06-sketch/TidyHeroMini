// gauntlet_team — 0.14 x 0.33 x 0.09. The team's four-stone gauntlet, standing upright on its cuff.
// Archetype: jeweled power gauntlet. Own design: silver plate armor, bronze trim, and only four
// knuckle stones in the team's colors (red Ember, blue Tide, green Grove, yellow Spark).
include <../lib/rounded.scad>
part = "all";

CUFF_H = 0.13;
PALM_Z = CUFF_H;
PALM_H = 0.10;

module seg(a, b, r) hull() { translate(a) sphere(r = r, $fn = 14); translate(b) sphere(r = r * 0.92, $fn = 14); }

// Slightly curled finger: three segments from the knuckle (x, z)
module finger(x, len, curl = 12) {
    k = [x, -0.005, PALM_Z + PALM_H];
    a = len * 0.42; b = len * 0.32; c = len * 0.26;
    p1 = k + [0, -a * sin(curl), a * cos(curl)];
    p2 = p1 + [0, -b * sin(curl * 2.2), b * cos(curl * 2.2)];
    p3 = p2 + [0, -c * sin(curl * 3.4), c * cos(curl * 3.4)];
    seg(k, p1, 0.012); seg(p1, p2, 0.011); seg(p2, p3, 0.0095);
}

P("steel") {
    // cuff: flared tube
    cylinder(r1 = 0.058, r2 = 0.05, h = CUFF_H, $fn = 40);
    // back of hand + palm
    translate([0, 0, PALM_Z]) hull() {
        translate([0, 0, 0.01]) scale([1, 0.55, 1]) cylinder(r = 0.05, h = 0.01, $fn = 32);
        translate([0, -0.003, PALM_H - 0.012]) scale([1, 0.42, 1]) cylinder(r = 0.054, h = 0.012, $fn = 32);
    }
    for (i = [0 : 3]) finger(-0.039 + i * 0.026, [0.085, 0.1, 0.095, 0.075][i]);
    // thumb
    seg([0.055, -0.01, PALM_Z + 0.03], [0.075, -0.03, PALM_Z + 0.07], 0.013);
    seg([0.075, -0.03, PALM_Z + 0.07], [0.078, -0.045, PALM_Z + 0.11], 0.011);
}
P("gold") {
    translate([0, 0, CUFF_H - 0.012]) cylinder(r = 0.055, h = 0.016, $fn = 40);     // cuff rim
    translate([0, 0, 0]) cylinder(r = 0.061, h = 0.014, $fn = 40);                  // cuff base
    // knuckle plate
    translate([0, 0.012, PALM_Z + PALM_H - 0.02]) scale([1, 0.35, 1]) cylinder(r = 0.058, h = 0.016, $fn = 32);
}
// Four team stones on the knuckles (back of the hand faces +Y)
gems = ["gemRed", "gemBlue", "gemGreen", "gemYellow"];
for (i = [0 : 3]) P(gems[i]) translate([-0.039 + i * 0.026, 0.026, PALM_Z + PALM_H - 0.012]) scale([1, 0.7, 1.2]) sphere(r = 0.0105, $fn = 16);
