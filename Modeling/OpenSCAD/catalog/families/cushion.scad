// Family: cushion — square pillow, round pillow, bolster, floor cushion, emblem pillow, knot pillow, lumbar flame pillow.
// Units: meters. Z up, front = -Y, origin = bottom-center, lying flat. Parts: body (fabric color), trim (piping/buttons/emblem).
include <../../lib/rounded.scad>
part = "all";
v = 0;

module bolt2(s) polygon(s * [[0.1, 1], [-0.45, -0.05], [-0.02, -0.05], [-0.25, -1], [0.45, 0.15], [0.02, 0.15], [0.3, 1]]);
module flame2(s) scale(s) {
    hull() { translate([0, -0.45]) circle(0.42, $fn = 16); translate([0.05, 0.95]) circle(0.04, $fn = 6); }
    hull() { translate([0.3, -0.4]) circle(0.22, $fn = 10); translate([0.55, 0.35]) circle(0.04, $fn = 6); }
    hull() { translate([-0.3, -0.4]) circle(0.22, $fn = 10); translate([-0.5, 0.2]) circle(0.04, $fn = 6); }
}
// Pillow outline: rounded rectangle with gently pinched (concave) sides, or a circle.
module pshape(w, d, rnd) {
    if (rnd) circle(w / 2, $fn = 24);
    else offset(r = 0.03, $fn = 10) offset(delta = -0.03) difference() {
        square([w, d], center = true);
        for (s = [-1, 1]) {
            translate([0, s * (d / 2 + 0.9 - 0.018)]) circle(0.9, $fn = 60);
            translate([s * (w / 2 + 0.9 - 0.018), 0]) circle(0.9, $fn = 60);
        }
    }
}
// Puffy pillow: stacked scaled slices, widest at mid height, domed top/bottom.
function psc(u) = 0.3 + 0.7 * pow(sin(180 * u), 0.55);
module pil(w, d, h, rnd = false) {
    n = 6;
    for (k = [0 : n - 1]) {
        u0 = k / n; u1 = (k + 1) / n;
        translate([0, 0, u0 * h]) linear_extrude(h / n + 0.0001, scale = psc(u1) / psc(u0)) scale(psc(u0)) pshape(w, d, rnd);
    }
}
module piping(w, d, h, rnd = false) translate([0, 0, h / 2 - 0.006]) linear_extrude(0.012) difference() {
    offset(delta = 0.005) pshape(w, d, rnd); offset(delta = -0.004) pshape(w, d, rnd);
}// Appliqué that follows the pillow's top surface
module applique(w, d, h) intersection() {
    translate([0, 0, h * 0.5]) linear_extrude(h) children();
    translate([0, 0, h / 2]) scale([1, 1, 1.18]) translate([0, 0, -h / 2]) pil(w, d, h);
}

if (v == 0) {                                   // Kare Yastık
    w = 0.40; h = 0.14;
    P("body") pil(w, w, h);
    P("trim") piping(w, w, h);
}
if (v == 1) {                                   // Yuvarlak Yastık
    r = 0.2; h = 0.12;
    P("body") pil(2 * r, 2 * r, h, true);
    P("trim") {
        piping(2 * r, 2 * r, h, true);
        translate([0, 0, h - 0.004]) cylinder(r = 0.016, h = 0.008, $fn = 14);
    }
}
if (v == 2) {                                   // Silindir Yastık
    r = 0.08; L = 0.36;
    translate([0, 0, r]) {
        P("body") hull() {
            xrod(L, r, 24);
            for (s = [-1, 1]) translate([s * L / 2, 0, 0]) scale([0.45, 1, 1]) sphere(r * 0.98, $fn = 20);
        }
        P("trim") for (s = [-1, 1]) {
            translate([s * L / 2, 0, 0]) rotate([0, 90, 0]) torus(r - 0.004, 0.007, 24, 6);
            translate([s * (L / 2 + r * 0.42), 0, 0]) rotate([0, 90, 0]) cylinder(r = 0.016, h = 0.012, center = true, $fn = 14);
        }
    }
}
if (v == 3) {                                   // Yer Minderi
    w = 0.55; h = 0.10;
    P("body") soft(w, w, h, 0.07, 0.04, 3);
    P("trim") {
        for (p = [[0, 0], [-1, -1], [1, -1], [1, 1], [-1, 1]]) translate([p[0] * 0.14, p[1] * 0.14, h - 0.004]) cylinder(r = 0.014, h = 0.008, $fn = 12);
        translate([0, w / 2 - 0.004, h * 0.5]) rotate([0, 90, 0]) scale([0.5, 1, 1]) intersection() {
            torus(0.04, 0.007, 20, 6);
            translate([0, 0.05, 0]) cube(0.1, center = true);
        }
    }
}
if (v == 4) {                                   // Amblemli Yastık (bolt)
    w = 0.40; h = 0.14;
    P("body") pil(w, w, h);
    P("trim") {
        piping(w, w, h);
        applique(w, w, h) bolt2(0.14);
    }
}
if (v == 5) {                                   // Düğümlü Yastık (knot)
    n = 21; s = 0.052; tr = 0.05;
    pts = [for (i = [0 : n]) let(t = i * 360 / n) [s * (sin(t) + 2 * sin(2 * t)), s * (cos(t) - 2 * cos(2 * t)), 0.02 * -sin(3 * t)]];
    P("body") translate([0, -0.025, tr + 0.02]) for (i = [0 : n - 1]) hull() {
        translate(pts[i]) sphere(tr, $fn = 10);
        translate(pts[i + 1]) sphere(tr, $fn = 10);
    }
}
if (v == 6) {                                   // Alev Amblemli Bel Yastığı
    w = 0.46; d = 0.28; h = 0.12;
    P("body") pil(w, d, h);
    P("trim") {
        piping(w, d, h);
        applique(w, d, h) flame2(0.085);
    }
}
