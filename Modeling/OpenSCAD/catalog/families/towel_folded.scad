// Family: towel_folded — folded / rolled towels for the bathroom and training room.
// Units: meters. Z up, front = -Y, origin = bottom-center, lying on a shelf.
// Parts: body (towel color), trim (woven stripe / hem / strap color).
include <../../lib/rounded.scad>
part = "all";
v = 0;

// [kind, w/len, d/r, h, layers, stripes]
// kinds: 0 folded slab, 1 single roll, 2 washcloth stack, 3 yoga roll w/ strap, 4 roll pyramid, 5 hand towel w/ loop
V = [
    [0, 0.32, 0.22, 0.080, 3, 1],   // 0 Katlanmış Banyo Havlusu
    [1, 0.22, 0.045, 0,    0, 2],   // 1 Rulo El Havlusu
    [2, 0.14, 0.14, 0.018, 4, 0],   // 2 Lif Havlu Yığını
    [0, 0.30, 0.20, 0.060, 2, 2],   // 3 Çizgili Havlu
    [3, 0.60, 0.055, 0,    0, 1],   // 4 Rulo Yoga Havlusu
    [4, 0.20, 0.034, 0,    0, 2],   // 5 Havlu Rulo Piramidi
    [5, 0.20, 0.13, 0.036, 2, 1],   // 6 Askılı El Havlusu
];
p = V[v];
k = p[0];

// folded slab with fold grooves running all around
module folded(w, d, h, n) {
    difference() {
        soft(w, d, h, 0.025, min(0.02, h / n * 0.6), 2);
        for (i = [1 : n - 1]) translate([0, 0, h * i / n - 0.003]) difference() {
            cube([w + 0.02, d + 0.02, 0.006], center = true);
            cube([w - 0.012, d - 0.012, 0.02], center = true);
        }
    }
}
module stripe_slab(w, d, h, x, sw) {
    intersection() {
        translate([0, 0, -0.001]) soft(w + 0.004, d + 0.004, h + 0.002, 0.025, min(0.02, h * 0.3), 2);
        translate([x, 0, h / 2]) cube([sw, d + 0.02, h + 0.02], center = true);
    }
}
// roll lying along X, slightly squashed so it rests flat
module roll(L, r, fn = 24) {
    translate([0, 0, r * 0.9]) scale([1, 1, 0.9]) difference() {
        xrod(L, r, fn);
        for (sx = [-1, 1]) translate([sx * L / 2, 0, 0]) difference() {
            xrod(0.01, r * 0.62, fn);
            xrod(0.02, r * 0.5, fn);
        }
    }
}
module roll_band(L, r, x, bw, fn = 24) {
    translate([x, 0, r * 0.9]) scale([1, 1, 0.9]) xrod(bw, r + 0.0025, fn);
}

if (k == 0) {
    w = p[1]; d = p[2]; h = p[3];
    P("body") folded(w, d, h, p[4]);
    P("trim") for (i = [0 : p[5] - 1]) stripe_slab(w, d, h, w * 0.3 - i * 0.045, 0.022);
}
if (k == 1) {
    L = p[1]; r = p[2];
    P("body") roll(L, r);
    P("trim") for (sx = [-1, 1]) roll_band(L, r, sx * (L / 2 - 0.03), 0.018);
}
if (k == 2) {
    w = p[1]; t = p[3];
    for (i = [0 : p[4] - 1]) {
        P(i % 2 == 0 ? "body" : "trim") translate([0, 0, i * t]) rotate([0, 0, (i % 2 == 0 ? 1 : -1) * 5 * (i % 3)])
            soft(w, w, t + (i == p[4] - 1 ? 0 : 0.0005), 0.02, 0.007, 1);
    }
}
if (k == 3) {
    L = p[1]; r = p[2];
    P("body") roll(L, r, 28);
    P("trim") {
        for (sx = [-1, 1]) roll_band(L, r, sx * L * 0.3, 0.03, 28);
        // buckle
        for (sx = [-1, 1]) translate([sx * L * 0.3, -r - 0.002, r * 0.9]) cube([0.04, 0.008, 0.026], center = true);
    }
}
if (k == 4) {
    L = p[1]; r = p[2];
    for (pos = [[0, -r * 1.02, 0], [0, r * 1.02, 0], [0, 0, r * 1.62]]) translate(pos) {
        P("body") roll(L, r, 16);
        P("trim") for (sx = [-1, 1]) roll_band(L, r, sx * (L / 2 - 0.025), 0.014, 16);
    }
}
if (k == 5) {
    w = p[1]; d = p[2]; h = p[3];
    P("body") folded(w, d, h, p[4]);
    P("trim") {
        // hem band along the front edge
        intersection() {
            translate([0, 0, -0.001]) soft(w + 0.004, d + 0.004, h + 0.002, 0.025, min(0.02, h * 0.3), 2);
            translate([0, -d / 2 + 0.008, h / 2]) cube([w + 0.02, 0.024, h + 0.02], center = true);
        }
        // hanging loop lying on top at the back
        translate([0, d / 2 - 0.012, h]) scale([1, 1, 0.5]) difference() {
            hull() { translate([-0.02, 0, 0]) cylinder(r = 0.008, h = 0.008, $fn = 12);
                     translate([0.02, 0, 0]) cylinder(r = 0.008, h = 0.008, $fn = 12);
                     translate([0, 0.035, 0]) cylinder(r = 0.02, h = 0.008, $fn = 16); }
            hull() { translate([-0.006, 0.012, -0.01]) cylinder(r = 0.006, h = 0.03, $fn = 12);
                     translate([0.006, 0.012, -0.01]) cylinder(r = 0.006, h = 0.03, $fn = 12);
                     translate([0, 0.033, -0.01]) cylinder(r = 0.011, h = 0.03, $fn = 12); }
        }
    }
}
