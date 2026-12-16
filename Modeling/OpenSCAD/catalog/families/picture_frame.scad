// Family: picture_frame — standing photo frames (portrait, landscape, oval, double, polaroid, easel, round on foot).
// Units: meters. Z up, front = -Y, origin = bottom-center. Parts: body (frame), trim (mat), paper (photo), plant (photo hills) + per variant.
include <../../lib/rounded.scad>
part = "all";
v = 0;

module prof(w, h, oval) { if (oval) scale([w, h]) circle(0.5, $fn = 36); else rr2(w, h, 0.004); }
// extrude a 2D (X, Z) profile between y0 < y1
module slab(y0, y1) translate([0, y1, 0]) rotate([90, 0, 0]) linear_extrude(y1 - y0) children();

// Upright frame in the XZ plane, thickness t centered on y = 0, z 0..h.
module frame(w, h, fw, oval = false, mat = true, t = 0.014) {
    pw = w - 2 * fw - (mat ? 0.022 : 0); ph = h - 2 * fw - (mat ? 0.022 : 0);
    f = -t / 2;
    translate([0, 0, h / 2]) {
        P("body") difference() {
            slab(f, -f) prof(w, h, oval);
            slab(f - 0.01, f + 0.005) prof(w - 2 * fw, h - 2 * fw, oval);
        }
        if (mat) P("trim") difference() {
            slab(f + 0.0035, f + 0.0055) prof(w - 2 * fw + 0.001, h - 2 * fw + 0.001, oval);
            slab(f - 0.01, f + 0.01) prof(pw, ph, oval);
        }
        P("paper") slab(f + 0.0045, f + 0.0056) prof(pw + 0.001, ph + 0.001, oval);
        P("plant") intersection() {
            slab(f + 0.004, f + 0.0052) prof(pw, ph, oval);
            slab(f + 0.003, f + 0.006) {
                translate([-pw * 0.22, -ph / 2 - pw * 0.12]) circle(pw * 0.38, $fn = 28);
                translate([pw * 0.3, -ph / 2 - pw * 0.22]) circle(pw * 0.4, $fn = 28);
            }
        }
    }
}

// Lean a frame back by a degrees and add a back leg; result centered in Y.
module leaning(h, t = 0.014, a = 10) {
    y1 = t / 2 * cos(a) + 0.55 * h * sin(a); z1 = -t / 2 * sin(a) + 0.55 * h * cos(a);
    y2 = y1 + 0.3 * h;
    ymin = -t / 2 * cos(a);
    translate([0, -(ymin + y2 + 0.002) / 2, t / 2 * sin(a)]) {
        rotate([-a, 0, 0]) children();
        P("body") hull() {
            translate([0, y1, z1]) cube([0.02, 0.004, 0.006], center = true);
            translate([0, y2, 0.003 - t / 2 * sin(a)]) cube([0.02, 0.004, 0.006], center = true);
        }
    }
}

if (v == 0) leaning(0.20) frame(0.15, 0.20, 0.02);                       // Dikey Çerçeve
if (v == 1) leaning(0.16) frame(0.22, 0.16, 0.025);                      // Yatay Çerçeve
if (v == 2) leaning(0.20) frame(0.15, 0.20, 0.022, true);                // Oval Çerçeve
if (v == 3) {                                                            // İkili Çerçeve
    w = 0.13; h = 0.17; a = 22;
    translate([0, -w * sin(a) / 2, 0]) for (s = [-1, 1]) rotate([0, 0, s * a]) translate([s * (w / 2 + 0.002), 0, 0]) frame(w, h, 0.018);
}
if (v == 4) {                                                            // Polaroid Standı
    cw = 0.088; ch = 0.107; ct = 0.004;
    P("body") difference() {
        soft(0.075, 0.04, 0.026, 0.008, 0.006, 2);
        translate([0, 0, 0.026]) rotate([-6, 0, 0]) cube([0.095, ct + 0.001, 0.03], center = true);
    }
    translate([0, 0, 0.012]) rotate([-6, 0, 0]) {
        P("white") translate([0, 0, ch / 2]) cube([cw, ct, ch], center = true);
        P("paper") translate([0, -ct / 2 - 0.0005, ch - 0.0045 - 0.0395]) cube([0.079, 0.0012, 0.079], center = true);
        P("plant") translate([0, -ct / 2 - 0.0012, ch - 0.0045 - 0.079]) intersection() {
            translate([-0.0395, -0.0006, 0]) cube([0.079, 0.0012, 0.079]);
            union() {
                translate([-0.015, 0, -0.01]) yrod(0.0012, 0.035, 28);
                translate([0.025, 0, -0.015]) yrod(0.0012, 0.035, 28);
            }
        }
    }
}
if (v == 5) {                                                            // Mini Şövale
    a = atan(0.04 / 0.27); t = 0.014;
    P("wood") {
        for (s = [-1, 1]) rod([s * 0.075, -0.02, 0.004], [s * 0.012, 0.02, 0.27], 0.006, 8);
        rod([0, 0.02, 0.26], [0, 0.11, 0.004], 0.006, 8);
        translate([0, -0.029, 0.072]) cube([0.15, 0.03, 0.012], center = true);
    }
    translate([0, -0.02 + 0.078 * tan(a) - 0.006 - t / 2 - 0.001, 0.078]) rotate([-a, 0, 0]) frame(0.17, 0.13, 0.018, false, false, t);
}
if (v == 6) {                                                            // Yuvarlak Ayaklı Çerçeve
    d = 0.16;
    P("body") {
        hull() { translate([0, 0, 0]) soft(0.09, 0.05, 0.012, 0.02, 0.005, 2); translate([0, 0, 0.02]) cube([0.03, 0.02, 0.002], center = true); }
    }
    translate([0, 0, 0.012]) frame(d, d, 0.022, true, true, 0.016);
}
