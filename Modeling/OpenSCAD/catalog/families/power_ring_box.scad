// Family: power_ring_box — a hero power ring standing in a small open ring box (hero gear).
// Units: meters. Z up, front = -Y, origin = bottom-center. Lid hinged open at the back; ring faces front.
// Parts: body (owner hero color box), cushion material, ring metal, gem / glow.
include <../../lib/rounded.scad>
part = "all";
v = 0;
$fn = 12;

// [box (0 square, 1 round, 2 hex, 3 octagon, 4 clamshell, 5 tall square), width, base height, lid thickness,
//  cushion part, band (0 round, 1 wide flat, 2 shoulders, 3 double, 4 signet, 5 glow inlay),
//  gem cut (0 round, 1 square, 2 hex, 3 emerald, 4 teardrop, 5 signet plate, 6 twin stones, 7 glow orb),
//  gem size, ring part, gem part]
V = [
    [0, 0.065, 0.034, 0.018, "cream",  0, 0, 0.011, "gold",  "gemRed"],      // 0 Pırlanta Taşlı Güç Yüzüğü
    [1, 0.066, 0.032, 0.016, "dark",   1, 1, 0.011, "steel", "gemBlue"],     // 1 Kare Taşlı Güç Yüzüğü
    [2, 0.072, 0.030, 0.016, "cream",  2, 2, 0.012, "gold",  "gemGreen"],    // 2 Altıgen Taşlı Güç Yüzüğü
    [3, 0.068, 0.034, 0.016, "fabric", 0, 3, 0.012, "gold",  "gemYellow"],   // 3 Uzun Kesim Taşlı Yüzük
    [4, 0.072, 0.026, 0.0,   "cream",  3, 4, 0.011, "steel", "gemBlue"],     // 4 İstiridye Kutulu Damla Yüzük
    [5, 0.055, 0.050, 0.016, "dark",   4, 5, 0.013, "gold",  "trim"],        // 5 Mühürlü Güç Yüzüğü
    [0, 0.080, 0.024, 0.014, "dark",   0, 6, 0.008, "gold",  "gemRed"],      // 6 Çift Taşlı Güç Yüzüğü
    [1, 0.062, 0.036, 0.016, "cream",  5, 7, 0.011, "steel", "glowCyan"],    // 7 Işıklı Güç Yüzüğü
];
p = V[v];
BX = p[0]; W = p[1]; BH = p[2]; LH = p[3]; CP = p[4]; BS = p[5]; GC = p[6]; GS = p[7]; RP = p[8]; GP = p[9];
RR = 0.012; rt = 0.0035;                  // ring radius / band tube radius
LA = -105;                                // lid opening angle
yshift = BX == 4 ? -0.012 : -(LH + 0.2 * W) / 2;

module box2d() {
    if (BX == 0 || BX == 5) rr2(W, W, 0.008);
    if (BX == 1 || BX == 4) circle(r = W / 2, $fn = 28);
    if (BX == 2) rotate(30) circle(r = W / 2 / cos(30), $fn = 6);
    if (BX == 3) rotate(22.5) circle(r = W / 2 / cos(22.5), $fn = 8);
}

translate([0, yshift, 0]) {
    // Base
    P("body") if (BX == 4) translate([0, 0, 0]) intersection() {
        translate([0, 0, BH]) scale([1, 1, BH / (W / 2)]) sphere(r = W / 2, $fn = 18);
        translate([0, 0, BH / 2]) cube([W, W, BH], center = true);
    } else linear_extrude(BH) box2d();
    // Cushion with a slit for the ring
    P(CP) difference() {
        translate([0, 0, BH - 0.006]) linear_extrude(0.01) offset(delta = -0.005) if (BX == 4) circle(r = W / 2 - 0.002, $fn = 28); else box2d();
        translate([0, 0, BH + 0.001]) cube([W, 0.006, 0.01], center = true);
    }
    // Lid, hinged at the back edge
    translate([0, W / 2, BH]) rotate([LA, 0, 0]) translate([0, -W / 2, 0]) {
        if (BX == 4) {
            P("body") difference() {
                scale([1, 1, 0.55]) sphere(r = W / 2, $fn = 18);
                translate([0, 0, -W / 2]) cube(W + 0.01, center = true);
                scale([1, 1, 0.55]) sphere(r = W / 2 - 0.006, $fn = 18);
            }
            P(CP) translate([0, 0, 0.001]) cylinder(r = W / 2 - 0.006, h = 0.004, $fn = 24);
        } else {
            P("body") linear_extrude(LH) box2d();
            P(CP) translate([0, 0, -0.003]) linear_extrude(0.004) offset(delta = -0.005) box2d();
        }
    }
    // Front clasp
    P(RP) translate([0, -(BX == 4 ? W / 2 * 0.9 : W / 2) - 0.002, BH - 0.009]) cube([0.012, 0.006, 0.01], center = true);

    // Ring, standing in the slit, facing front
    rz = BH + RR - 0.002;
    translate([0, 0, rz]) {
        P(RP) {
            if (BS == 0 || BS == 2 || BS == 4) rotate([90, 0, 0]) torus(RR, rt, 20, 6);
            if (BS == 1 || BS == 5) rotate([90, 0, 0]) rotate_extrude($fn = 20) translate([RR - 0.002, 0]) square([0.006, 0.009], center = true);
            if (BS == 3) for (y = [-0.0035, 0.0035]) translate([0, y, 0]) rotate([90, 0, 0]) torus(RR, 0.0028, 20, 6);
            if (BS == 2) for (s = [-1, 1]) rotate([0, s * 28, 0]) translate([0, 0, RR + 0.001]) sphere(r = 0.0045, $fn = 8);
            // setting
            translate([0, 0, RR - 0.001]) cylinder(r1 = 0.005, r2 = GC == 5 ? 0.009 : GS * 0.75, h = 0.006, $fn = GC == 1 ? 4 : GC == 2 ? 6 : 10);
        }
        if (BS == 5) P(GP) rotate([90, 0, 0]) rotate_extrude($fn = 20) translate([RR + 0.0012, 0]) circle(r = 0.0025, $fn = 6);
        // gem on top
        translate([0, 0, RR + 0.005]) {
            if (GC == 0) P(GP) { cylinder(r = GS, h = 0.003, $fn = 10); translate([0, 0, 0.003]) cylinder(r1 = GS, r2 = GS * 0.55, h = GS * 0.45, $fn = 10); }
            if (GC == 1) P(GP) rotate(45) { cylinder(r = GS, h = 0.003, $fn = 4); translate([0, 0, 0.003]) cylinder(r1 = GS, r2 = GS * 0.6, h = GS * 0.45, $fn = 4); }
            if (GC == 2) P(GP) { cylinder(r = GS, h = 0.003, $fn = 6); translate([0, 0, 0.003]) cylinder(r1 = GS, r2 = GS * 0.55, h = GS * 0.5, $fn = 6); }
            if (GC == 3) P(GP) scale([1.35, 0.8, 1]) rotate(22.5) { cylinder(r = GS, h = 0.003, $fn = 8); translate([0, 0, 0.003]) cylinder(r1 = GS, r2 = GS * 0.65, h = GS * 0.4, $fn = 8); }
            if (GC == 4) P(GP) scale([1, 0.75, 0.8]) hull() { translate([-0.003, 0, 0]) sphere(r = GS * 0.8, $fn = 10); translate([GS * 0.9, 0, 0]) sphere(r = 0.002, $fn = 6); }
            if (GC == 5) {
                P(RP) translate([0, 0, -0.002]) scale([1.1, 0.85, 1]) cylinder(r = GS, h = 0.006, $fn = 16);
                P(GP) translate([0, 0, 0.003]) linear_extrude(0.003) difference() { circle(r = GS * 0.75, $fn = 6); circle(r = GS * 0.4, $fn = 6); }
            }
            if (GC == 6) P(GP) for (x = [-0.0075, 0.0075]) translate([x, 0, 0]) { cylinder(r = GS, h = 0.003, $fn = 8); translate([0, 0, 0.003]) cylinder(r1 = GS, r2 = GS * 0.5, h = GS * 0.5, $fn = 8); }
            if (GC == 7) P(GP) translate([0, 0, GS * 0.6]) sphere(r = GS, $fn = 12);
        }
    }
}
