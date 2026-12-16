// Family: storage_box — lidded boxes, shoe box, crate, chest, document box, hat box, drawer box, clip box.
// Units: meters. Z up, front = -Y, origin = bottom-center. Parts: body (box color), trim (lid/accent) + per variant.
include <../../lib/rounded.scad>
part = "all";
v = 0;

// Box with an overhanging lid: w x d x h total, lid height lh
module lidbox(w, d, h, lh, rc = 0.006) {
    P("body") softtop(w, d, h - lh + 0.004, rc, 0.002, 1);
    P("trim") translate([0, 0, h - lh]) soft(w + 0.008, d + 0.008, lh, rc + 0.004, 0.004, 2);
}

if (v == 0) {                                   // Kapaklı Kutu
    lidbox(0.30, 0.22, 0.18, 0.045);
    P("trim") translate([0, -0.11 - 0.004, 0.085]) rotate([90, 0, 0]) linear_extrude(0.004) rr2(0.07, 0.03, 0.006);
}
if (v == 1) {                                   // Ayakkabı Kutusu
    lidbox(0.33, 0.20, 0.12, 0.035, 0.002);
    P("paper") translate([0, -0.1 - 0.002, 0.045]) rotate([90, 0, 0]) linear_extrude(0.003) square([0.11, 0.04], center = true);
    P("trim") translate([0.33 / 2, 0, 0.048]) rotate([0, 90, 0]) linear_extrude(0.003) rr2(0.025, 0.06, 0.012);
}
if (v == 2) {                                   // Ahşap Kasa (open crate)
    w = 0.34; d = 0.24; h = 0.20; s = 0.012; ns = 3; g = 0.012;
    sh = (h - 0.012 - (ns - 1) * g) / ns;
    P("trim") for (x = [-1, 1], y = [-1, 1]) translate([x * (w / 2 - 0.015), y * (d / 2 - 0.015), h / 2]) cube([0.03, 0.03, h], center = true);
    P("body") {
        translate([0, 0, 0]) linear_extrude(0.012) square([w - 0.006, d - 0.006], center = true);
        for (i = [0 : ns - 1]) translate([0, 0, 0.012 + i * (sh + g)]) difference() {
            linear_extrude(sh) square([w, d], center = true);
            translate([0, 0, -0.01]) linear_extrude(sh + 0.02) square([w - 2 * s, d - 2 * s], center = true);
            if (i == ns - 1) for (x = [-1, 1]) translate([x * w / 2, 0, sh * 0.55]) cube([0.05, 0.08, sh * 0.5], center = true);
        }
    }
}
if (v == 3) {                                   // Mandallı Sandık
    w = 0.30; d = 0.19; hb = 0.13; r = d / 2;
    P("body") {
        softtop(w, d, hb, 0.008, 0.002, 1);
        translate([0, 0, hb]) intersection() {
            scale([1, 1, 0.55]) xrod(w, r, 24);
            translate([0, 0, r]) cube([w + 0.01, d + 0.01, 2 * r], center = true);
        }
    }
    P("trim") for (x = [-0.10, 0.10]) translate([x, 0, 0]) {
        linear_extrude(hb) square([0.022, d + 0.006], center = true);
        translate([0, 0, hb]) intersection() {
            scale([1, 1, 0.55]) xrod(0.022, r + 0.003, 24);
            translate([0, 0, r]) cube([0.03, d + 0.02, 2 * r], center = true);
        }
    }
    P("gold") translate([0, -d / 2, hb]) {
        translate([0, -0.002, -0.03]) cube([0.04, 0.008, 0.05], center = true);
        translate([0, -0.006, -0.036]) yrod(0.006, 0.008, 12);
    }
}
if (v == 4) {                                   // Arşiv Kutusu
    w = 0.26; d = 0.34; h = 0.26;
    P("body") difference() {
        softtop(w, d, h - 0.05 + 0.004, 0.004, 0.001, 1);
        for (x = [-1, 1]) translate([x * w / 2, 0, h - 0.09]) cube([0.03, 0.09, 0.025], center = true);
    }
    P("trim") difference() {
        translate([0, 0, h - 0.05]) soft(w + 0.008, d + 0.008, 0.05, 0.006, 0.003, 1);
        for (x = [-1, 1]) translate([x * w / 2, 0, h - 0.09]) cube([0.04, 0.09, 0.025], center = true);
    }
    P("paper") translate([0, -d / 2, 0.11]) rotate([90, 0, 0]) linear_extrude(0.003) square([0.15, 0.09], center = true);
    P("dark") for (x = [-1, 1]) translate([x * (w / 2 - 0.006), 0, h - 0.09]) cube([0.012, 0.085, 0.02], center = true);
}
if (v == 5) {                                   // Yuvarlak Şapka Kutusu
    r = 0.15; h = 0.17;
    P("body") cylinder(r = r, h = h - 0.04, $fn = 40);
    P("trim") translate([0, 0, h - 0.045]) softcyl(r + 0.006, 0.045, 0.005, 2, 40);
    P("fabric") {
        translate([0, 0, h - 0.004]) for (s = [-1, 1]) rod([s * 0.05, 0, 0], [s * 0.02, 0, 0.06], 0.006, 8);
        translate([0, 0, h + 0.058]) xrod(0.05, 0.006, 8);
    }
}
if (v == 6) {                                   // Çekmeceli Kutu
    w = 0.26; d = 0.22; h = 0.20; dh = (h - 0.03) / 2;
    P("body") difference() {
        softtop(w, d, h, 0.006, 0.006, 2);
        for (i = [0, 1]) translate([0, -d / 2, 0.012 + i * (dh + 0.006) + dh / 2]) cube([w - 0.024, 0.02, dh], center = true);
    }
    P("trim") for (i = [0, 1]) translate([0, -d / 2 + 0.006, 0.012 + i * (dh + 0.006) + 0.002]) {
        translate([0, 0, dh / 2 - 0.002]) cube([w - 0.03, 0.012, dh - 0.004], center = true);
    }
    P("metal") for (i = [0, 1]) translate([0, -d / 2 - 0.004, 0.012 + i * (dh + 0.006) + dh / 2]) {
        xrod(0.06, 0.006, 12);
        for (s = [-1, 1]) translate([s * 0.027, 0.004, 0]) yrod(0.012, 0.005, 10);
    }
}
if (v == 7) {                                   // Klipsli Saklama Kutusu
    wt = 0.36; dt = 0.26; wb = 0.31; db = 0.21; h = 0.17;
    P("body") hull() {
        linear_extrude(0.001) rr2(wb, db, 0.025);
        translate([0, 0, h - 0.036]) linear_extrude(0.001) rr2(wt - 0.012, dt - 0.012, 0.03);
    }
    P("trim") translate([0, 0, h - 0.036]) soft(wt, dt, 0.036, 0.035, 0.006, 2);
    P("white") for (s = [-1, 1]) translate([s * (wt / 2 + 0.002), 0, h - 0.03]) {
        cube([0.012, 0.09, 0.05], center = true);
        translate([s * 0.004, 0, -0.022]) cube([0.012, 0.09, 0.01], center = true);
    }
}
