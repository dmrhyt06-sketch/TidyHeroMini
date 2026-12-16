// Family: mystic_amulet — amulets / medallions / talismans on a short chain coil (hero gear), lying flat.
// Eye-free designs: seed, sun, wave, flame, crystal, team hexagon, bolt ring, spiral.
// Units: meters. Z up, front = -Y, origin = bottom-center. Pendant at the front, chain loop behind it.
// Parts: body (owner hero color pendant), metal (chain, rim, relief), accent (gem / glow / plant).
include <../../lib/rounded.scad>
part = "all";
v = 0;
$fn = 12;

// [design, pendant height (Y extent), metal part, accent part, chain loop radii [rx, ry]]
// design: 0 seed, 1 sun, 2 wave, 3 flame, 4 crystal, 5 team hexagon, 6 bolt ring, 7 spiral
V = [
    [0, 0.064, "gold",  "plant",      [0.036, 0.030]],   // 0 Tohum Muskası
    [1, 0.074, "gold",  "glowGold",   [0.040, 0.032]],   // 1 Güneş Madalyonu
    [2, 0.062, "steel", "gemBlue",    [0.036, 0.030]],   // 2 Dalga Madalyonu
    [3, 0.068, "gold",  "glowRed",    [0.034, 0.028]],   // 3 Alev Tılsımı
    [4, 0.080, "steel", "gemGreen",   [0.032, 0.028]],   // 4 Kristal Kolye
    [5, 0.064, "gold",  "trim",       [0.038, 0.030]],   // 5 Altıgen Takım Madalyonu
    [6, 0.066, "steel", "glowYellow", [0.036, 0.030]],   // 6 Şimşek Halkalı Tılsım
    [7, 0.060, "gold",  "gemYellow",  [0.036, 0.030]],   // 7 Sarmal Muska
];
p = V[v];
DS = p[0]; PH = p[1]; MP = p[2]; AP = p[3]; CR = p[4];
yb = PH / 2 + 0.006;                         // bail center
ymax = yb + 0.004 + 2 * CR[1] + 0.004;
yshift = -(ymax - PH / 2) / 2;

module flame2d(s) scale(s) polygon([[0, 1.0], [0.29, 0.55], [0.66, 0.26], [0.75, -0.18], [0.58, -0.62], [0.2, -0.9],
    [-0.03, -0.95], [-0.36, -0.82], [-0.68, -0.48], [-0.74, 0.0], [-0.52, 0.38], [-0.36, 0.14], [-0.3, 0.52], [-0.1, 0.72]]);
module bolt2d(s) scale(s) polygon([[0.2, 1.0], [-0.5, 0.0], [-0.08, 0.0], [-0.3, -1.0], [0.52, 0.16], [0.1, 0.16], [0.38, 1.0]]);
module seed2d() hull() { translate([0, -0.008]) circle(r = 0.024, $fn = 20); translate([0, 0.026]) circle(r = 0.005, $fn = 8); }
module spiral2d() for (i = [0 : 13]) let(a0 = i * 50, a1 = (i + 1) * 50, r0 = 0.004 + a0 * 0.000034, r1 = 0.004 + a1 * 0.000034)
    hull() { translate(r0 * [cos(a0), sin(a0)]) circle(r = 0.0026, $fn = 6); translate(r1 * [cos(a1), sin(a1)]) circle(r = 0.0026, $fn = 6); }

translate([0, yshift, 0]) {
    // ---- pendant ----
    if (DS == 0) {   // seed with a sprout
        P(MP) linear_extrude(0.006) offset(delta = 0.003) seed2d();
        P("body") translate([0, 0, 0.002]) scale([1, 1, 0.5]) hull() { translate([0, -0.008, 0.008]) sphere(r = 0.022, $fn = 14); translate([0, 0.024, 0.006]) sphere(r = 0.004, $fn = 6); }
        P(AP) translate([0, 0, 0.012]) linear_extrude(0.004) {
            translate([-0.0025, -0.012]) square([0.005, 0.024]);
            for (s = [-1, 1]) translate([s * 0.009, 0.006]) rotate(s * -35) scale([1, 0.5]) circle(r = 0.011, $fn = 12);
        }
    }
    if (DS == 1) {   // sun medallion
        P(MP) linear_extrude(0.006) { circle(r = 0.026, $fn = 24);
            for (i = [0 : 11]) rotate(i * 30 + 15) polygon([[0.022, -0.0065], [0.037, 0], [0.022, 0.0065]]); }
        P("body") cylinder(r = 0.022, h = 0.009, $fn = 24);
        P(AP) translate([0, 0, 0.006]) scale([1, 1, 0.55]) sphere(r = 0.012, $fn = 14);
    }
    if (DS == 2) {   // wave medallion
        P(MP) { difference() { cylinder(r = 0.031, h = 0.01, $fn = 24); translate([0, 0, 0.007]) cylinder(r = 0.026, h = 0.01, $fn = 24); }
            translate([0, 0, 0.006]) linear_extrude(0.006) intersection() { circle(r = 0.026, $fn = 24);
                for (o = [0.006, -0.01]) translate([0, o]) polygon(concat(
                    [for (i = [0 : 10]) let(x = -0.03 + 0.06 * i / 10) [x, 0.0045 * sin(x * 12000) + 0.003]],
                    [for (i = [10 : -1 : 0]) let(x = -0.03 + 0.06 * i / 10) [x, 0.0045 * sin(x * 12000) - 0.003]])); } }
        P("body") cylinder(r = 0.0262, h = 0.008, $fn = 24);
        P(AP) translate([0, 0.018, 0.007]) scale([1, 1, 0.6]) sphere(r = 0.005, $fn = 8);
    }
    if (DS == 3) {   // flame talisman
        P(MP) linear_extrude(0.006) offset(delta = 0.003) flame2d(0.031);
        P("body") translate([0, 0, 0.002]) linear_extrude(0.008) flame2d(0.031);
        P(AP) translate([0, 0, 0.004]) linear_extrude(0.0085) translate([0.0, -0.008]) flame2d(0.015);
    }
    if (DS == 4) {   // crystal lying on its side, metal cap at the bail end
        P(AP) translate([0, -0.006, 0.011]) rotate([-90, 0, 0]) rotate(30) {
            translate([0, 0, -0.026]) cylinder(r1 = 0.002, r2 = 0.012, h = 0.012, $fn = 6);
            translate([0, 0, -0.014]) cylinder(r = 0.012, h = 0.038, $fn = 6);
        }
        P(MP) translate([0, 0.026, 0.011]) rotate([-90, 0, 0]) cylinder(r1 = 0.0135, r2 = 0.008, h = 0.012, $fn = 6);
        P("body") translate([0, 0.012, 0.011]) rotate([-90, 0, 0]) cylinder(r = 0.0128, h = 0.008, $fn = 6);
    }
    if (DS == 5) {   // team hexagon with chevron
        P(MP) linear_extrude(0.007) rotate(30) circle(r = 0.032, $fn = 6);
        P("body") linear_extrude(0.01) rotate(30) circle(r = 0.027, $fn = 6);
        P(AP) translate([0, 0, 0.008]) linear_extrude(0.005) scale(0.022)
            for (o = [0.3, -0.4]) translate([0, o]) polygon([[-0.8, -0.2], [0, 0.4], [0.8, -0.2], [0.8, -0.58], [0, 0.02], [-0.8, -0.58]]);
    }
    if (DS == 6) {   // bolt inside a ring
        P(MP) translate([0, 0, 0.004]) torus(0.027, 0.004, 24, 6);
        P("body") cylinder(r = 0.024, h = 0.006, $fn = 24);
        P(AP) linear_extrude(0.01) rotate(-15) bolt2d(0.022);
    }
    if (DS == 7) {   // spiral disc
        P("body") cylinder(r = 0.029, h = 0.008, $fn = 24);
        P(MP) { translate([0, 0, 0.006]) linear_extrude(0.005) spiral2d();
            difference() { cylinder(r = 0.0315, h = 0.009, $fn = 24); translate([0, 0, -0.01]) cylinder(r = 0.0288, h = 0.03, $fn = 24); } }
        P(AP) translate([0, 0, 0.007]) scale([1, 1, 0.6]) sphere(r = 0.005, $fn = 8);
    }

    // ---- bail + chain loop ----
    P(MP) {
        translate([0, yb, 0.0035]) torus(0.0065, 0.0028, 10, 4);
        translate([0, yb + 0.004 + CR[1], 0.0032]) {
            scale([1, CR[1] / CR[0], 1]) torus(CR[0], 0.0028, 24, 4);
            for (i = [0 : 11]) let(a = i * 30 + 15) translate([CR[0] * cos(a), CR[1] * sin(a), 0]) rotate(a)
                cube([0.0068, 0.0085, 0.0064], center = true);
            translate([CR[0] * cos(60), CR[1] * sin(60), 0]) rotate(60) cube([0.012, 0.007, 0.0066], center = true);   // clasp
        }
    }
}
