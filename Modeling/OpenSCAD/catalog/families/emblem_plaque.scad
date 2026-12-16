// Family: emblem_plaque — team emblem desk stands and wall plaques (flat plaques lie face-up).
// Emblems: flame (Ember), wave (Tide), leaf (Grove), bolt (Spark), hexagon + chevron (team).
// Units: meters. Z up, front = -Y, origin = bottom-center.
include <../../lib/rounded.scad>
part = "all";
v = 0;

// --- team emblems (~0.05 tall at scale 1, centered) ---
module flame2D() translate([0, -0.003]) difference() {
    union() {
        hull() { translate([0.002, -0.009]) circle(0.014, $fn = 20); translate([0.007, 0.028]) circle(0.002, $fn = 8); }
        hull() { translate([-0.006, -0.01]) circle(0.009, $fn = 14); translate([-0.017, 0.012]) circle(0.002, $fn = 8); }
    }
    hull() { translate([0.002, -0.013]) circle(0.005, $fn = 12); translate([0.005, 0.006]) circle(0.0015, $fn = 6); }
}
// three stacked sine-wave stripes
module waveBand(y0, t = 0.0075, a = 0.0045, w = 0.05) polygon(concat(
    [for (i = [0 : 12]) let(x = -w / 2 + w * i / 12) [x, y0 + a * sin(360 * i / 12) + t / 2]],
    [for (i = [12 : -1 : 0]) let(x = -w / 2 + w * i / 12) [x, y0 + a * sin(360 * i / 12) - t / 2]]));
module wave2D() for (y = [-0.015, 0, 0.015]) waveBand(y);
module leaf2D() rotate(-30) union() {
    intersection() { translate([-0.012, 0]) circle(0.022, $fn = 28); translate([0.012, 0]) circle(0.022, $fn = 28); }
    translate([-0.002, -0.026]) square([0.004, 0.01]);
}
module bolt2D() polygon([[-0.005, 0.024], [0.013, 0.024], [0.003, 0.005], [0.013, 0.005], [-0.009, -0.025], [-0.002, -0.004], [-0.012, -0.004]]);
module chevron2D() polygon([[-0.012, -0.007], [0, 0.006], [0.012, -0.007], [0.012, -0.014], [0, -0.001], [-0.012, -0.014]]);
module hexTeam2D() difference() { rotate(30) circle(0.022, $fn = 6); chevron2D(); }
module emblem2D(k) {
    if (k == 0) flame2D();
    if (k == 1) wave2D();
    if (k == 2) leaf2D();
    if (k == 3) bolt2D();
    if (k == 4) hexTeam2D();
}
// upright emblem slab, 2D y -> z, thickness t centered on y = 0
module upright(t) rotate([90, 0, 0]) linear_extrude(t, center = true) children();
// flat relief on a plaque lying face-up, top of plate at z
module relief(z, h) translate([0, 0, z - 0.001]) linear_extrude(h + 0.001) children();

if (v == 0) {          // flame on a wooden desk stand
    P("wood") soft(0.12, 0.06, 0.022, 0.012, 0.005, 2, $fn = 10);
    P("body") translate([0, 0, 0.022 + 0.026 * 3 - 0.006]) upright(0.018) scale(3) flame2D();
    P("gold") translate([0, -0.031, 0.011]) rotate([90, 0, 0]) linear_extrude(0.002) rr2(0.07, 0.01, 0.002);
}
if (v == 1) {          // wave on a rounded rectangle plaque, lying flat
    P("body") soft(0.2, 0.15, 0.014, 0.02, 0.005, 2, $fn = 10);
    P("trim") relief(0.014, 0.004) difference() { rr2(0.18, 0.13, 0.014, $fn = 10); rr2(0.164, 0.114, 0.008, $fn = 10); }
    P("gold") relief(0.014, 0.008) scale(2.5) wave2D();
}
if (v == 2) {          // leaf on an upright shield plaque with a wooden foot
    shield = [[-0.06, 0.07], [0.06, 0.07], [0.06, 0.0], [0.0, -0.065], [-0.06, 0.0]];
    P("lightWood") soft(0.1, 0.06, 0.018, 0.01, 0.005, 2, $fn = 10);
    P("body") translate([0, 0.005, 0.018 + 0.065 - 0.008]) upright(0.014) offset(r = 0.008, $fn = 12) polygon(shield);
    P("gold") translate([0, 0.005 - 0.008, 0.018 + 0.075]) upright(0.006) scale(2.2) leaf2D();
}
if (v == 3) {          // bolt on a round plaque, lying flat
    P("body") softcyl(0.08, 0.014, 0.005, 2, 40);
    P("trim") relief(0.014, 0.004) difference() { circle(0.074, $fn = 40); circle(0.064, $fn = 40); }
    P("glowYellow") relief(0.014, 0.008) scale(2.3) bolt2D();
}
if (v == 4) {          // team hexagon + chevron on a trophy pedestal
    P("dark") {
        softcyl(0.05, 0.016, 0.004, 1, 6);
        translate([0, 0, 0.015]) cylinder(r1 = 0.03, r2 = 0.022, h = 0.025, $fn = 6);
    }
    P("body") translate([0, 0, 0.04 + 0.022 * 3 - 0.008]) upright(0.02) scale(3) rotate(30) circle(0.022, $fn = 6);
    P("gold") translate([0, -0.011, 0.04 + 0.022 * 3 - 0.008]) upright(0.006) scale(3) chevron2D();
    P("trim") translate([0, 0, 0.04 + 0.022 * 3 - 0.008]) upright(0.016) scale(3) difference() {
        offset(delta = 0.004) rotate(30) circle(0.022, $fn = 6); rotate(30) circle(0.022, $fn = 6);
    }
}
if (v == 5) {          // flame on a hexagon plaque, lying flat
    P("body") rotate([0, 0, 30]) softshape(0.016, 0.005, 2) circle(0.09, $fn = 6);
    P("trim") relief(0.016, 0.004) rotate(30) difference() { circle(0.082, $fn = 6); circle(0.072, $fn = 6); }
    P("gold") relief(0.016, 0.009) scale(2.4) flame2D();
}
if (v == 6) {          // wave disc standing in a wooden cradle
    P("wood") difference() {
        soft(0.11, 0.05, 0.03, 0.01, 0.005, 2, $fn = 10);
        translate([0, 0, 0.068]) rotate([90, 0, 0]) cylinder(r = 0.055, h = 0.1, center = true, $fn = 32);
    }
    P("body") translate([0, 0, 0.068]) rotate([90, 0, 0]) cylinder(r = 0.055, h = 0.014, center = true, $fn = 36);
    P("glowCyan") translate([0, -0.008, 0.07]) upright(0.004) scale(2.0) wave2D();
}
if (v == 7) {          // long team plaque with all four emblems around the hexagon
    P("body") soft(0.32, 0.1, 0.014, 0.014, 0.005, 2, $fn = 10);
    P("trim") relief(0.014, 0.004) difference() { rr2(0.3, 0.084, 0.01, $fn = 10); rr2(0.288, 0.072, 0.006, $fn = 10); }
    P("gold") for (i = [0 : 4]) translate([-0.12 + i * 0.06, 0, 0]) relief(0.014, 0.007) scale(1.15) emblem2D([0, 1, 4, 2, 3][i]);
}
