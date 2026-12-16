// Family: book — hardcovers, paperbacks, comics, notebook, stack, leaning pair, open book.
// Units: meters. Z up, front = -Y, origin = bottom-center. Parts: body (cover), trim (accents), paper, + per variant.
include <../../lib/rounded.scad>
part = "all";
v = 0;

// Lying-flat hardcover: width w (X), height d (Y), thickness t (Z); spine on -X.
// cp = cover part, bp = band/label part, nb = spine bands, lab = cover label
module hc(w, d, t, cp = "body", bp = "trim", nb = 2, lab = true, corners = false) {
    b = 0.004; o = 0.004; s = 0.006;
    P(cp) {
        translate([-w / 2, -d / 2, 0]) cube([w, d, b]);
        translate([-w / 2, -d / 2, t - b]) cube([w, d, b]);
        translate([-w / 2, -d / 2, 0]) cube([b, d, t]);
        translate([-w / 2 + b, 0, t / 2]) scale([s / (t / 2), 1, 1]) yrod(d, t / 2, 16);
    }
    P("paper") translate([-w / 2 + b, -d / 2 + o, b]) cube([w - b - o, d - 2 * o, t - 2 * b]);
    P(bp) {
        for (i = [0 : nb - 1]) {
            yy = nb == 1 ? 0 : -d * 0.36 + i * d * 0.72 / (nb - 1);
            translate([-w / 2 + b, yy, t / 2]) scale([(s + 0.002) / (t / 2 + 0.0015), 1, 1]) yrod(0.009, t / 2 + 0.0015, 16);
        }
        if (lab) translate([w * 0.08, d * 0.12, t - 0.001]) linear_extrude(0.0025) rr2(w * 0.5, d * 0.22, 0.006);
        if (corners) for (sy = [-1, 1]) translate([w / 2 - 0.012, sy * (d / 2 - 0.012), -0.0015])
            linear_extrude(t + 0.003) polygon([[-0.006, sy * -0.006], [0.0135, sy * -0.006], [0.0135, sy * 0.0135]]);
    }
}

// Lying-flat paperback / comic: flush covers, pages visible on 3 edges.
module pb(w, d, t, cp = "body") {
    c = 0.003;
    P(cp) {
        translate([-w / 2, -d / 2, 0]) cube([w, d, c]);
        translate([-w / 2, -d / 2, t - c]) cube([w, d, c]);
        translate([-w / 2, -d / 2, 0]) cube([c, d, t]);
    }
    P("paper") translate([-w / 2 + c, -d / 2 + 0.0015, c]) cube([w - c - 0.0015, d - 0.003, t - 2 * c]);
}

// Stand a flat book upright: thickness -> X, cover width -> Y (spine to front -Y), height -> Z.
module stand(t, d) multmatrix([[0, 0, 1, -t / 2], [1, 0, 0, 0], [0, 1, 0, d / 2], [0, 0, 0, 1]]) children();

module bolt2(s) polygon(s * [[0.1, 1], [-0.45, -0.05], [-0.02, -0.05], [-0.25, -1], [0.45, 0.15], [0.02, 0.15], [0.3, 1]]);

if (v == 0) hc(0.16, 0.235, 0.032);                       // Ciltli Kitap
if (v == 1) {                                             // Karton Kapaklı Kitap
    pb(0.13, 0.198, 0.02);
    P("trim") translate([0.0015, 0.03, 0.0195]) linear_extrude(0.002) square([0.127, 0.045], center = true);
}
if (v == 2) stand(0.075, 0.27) hc(0.19, 0.27, 0.075, "body", "gold", 3, false, true);  // Kalın Cilt (standing)
if (v == 3) {                                             // Çizgi Roman
    pb(0.17, 0.26, 0.008);
    P("trim") {
        translate([0.0015, 0.105, 0.0075]) linear_extrude(0.002) square([0.167, 0.045], center = true);
        translate([0.01, -0.02, 0.0075]) linear_extrude(0.002) circle(0.05, $fn = 10);
    }
    P("gemYellow") translate([0.01, -0.02, 0.009]) linear_extrude(0.002) bolt2(0.042);
}
if (v == 4) {                                             // Lastikli Defter
    w = 0.15; d = 0.21; t = 0.022;
    P("body") {
        linear_extrude(0.004) rr2(w, d, 0.012);
        translate([0, 0, t - 0.004]) linear_extrude(0.004) rr2(w, d, 0.012);
        translate([-w / 2, -d / 2 + 0.012, 0]) cube([0.006, d - 0.024, t]);
        translate([-w / 2 + 0.006, -d / 2, 0]) cube([0.006, d, t]);
    }
    P("paper") translate([0.002, 0, 0.004]) linear_extrude(t - 0.008) rr2(w - 0.008, d - 0.006, 0.01);
    P("rubber") translate([w / 2 - 0.022, 0, t / 2]) difference() {
        cube([0.008, d + 0.004, t + 0.004], center = true);
        cube([0.02, d - 0.001, t - 0.0005], center = true);
    }
    P("trim") translate([0.02, -d / 2 - 0.03, 0]) cube([0.008, 0.035, 0.002]);   // ribbon bookmark
}
if (v == 5) {                                             // Üçlü Kitap Yığını
    hc(0.17, 0.245, 0.034, "body", "trim", 2, false);
    translate([0, 0, 0.034]) rotate([0, 0, 9]) pb(0.14, 0.205, 0.024, "trim");
    translate([0.004, 0, 0.058]) rotate([0, 0, -7]) hc(0.15, 0.22, 0.03, "body", "trim", 1, true);
}
if (v == 6) {                                             // Eğik Duran Kitaplar
    t = 0.03; a = 18; hB = 0.21; xa = 0.055;
    translate([xa + t / 2, 0, 0]) stand(t, 0.24) hc(0.165, 0.24, t, "body", "trim", 2, false);
    translate([xa - hB * sin(a), 0, 0]) rotate([0, a, 0]) translate([-0.013, 0, 0])
        stand(0.026, hB) hc(0.15, hB, 0.026, "trim", "body", 2, false);
}
if (v == 7) {                                             // Açık Kitap
    w = 0.30; d = 0.22;
    P("body") translate([0, 0, 0]) linear_extrude(0.004) rr2(w + 0.01, d + 0.008, 0.004);
    P("paper") for (s = [-1, 1]) hull() {
        translate([s * 0.004 - (s < 0 ? 0.002 : 0), -d / 2, 0.003]) cube([0.002, d, 0.006]);
        translate([s * 0.04, 0, 0.012]) yrod(d, 0.01, 16);
        translate([s * (w / 2 - 0.008), 0, 0.006]) yrod(d, 0.006, 12);
        translate([s * (w / 2 - 0.014) - 0.006, -d / 2, 0.003]) cube([0.012, d, 0.003]);
    }
    P("trim") translate([-0.004, -d / 2 - 0.03, 0]) cube([0.008, 0.04, 0.003]);
}
