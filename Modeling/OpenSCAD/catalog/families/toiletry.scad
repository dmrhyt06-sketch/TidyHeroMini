// Family: toiletry — bathroom bottles, tubes, soap, brushes.
// Units: meters. Z up, front = -Y, origin = bottom-center, resting pose on a shelf.
// Parts: body (item color), trim (caps / pumps / accents), white where noted.
include <../../lib/rounded.scad>
part = "all";
v = 0;

// [kind, size scale]
// kinds: 0 pump bottle, 1 tube, 2 jar, 3 soap on dish, 4 toothbrush cup, 5 spray bottle, 6 comb + brush
V = [
    [0, 1.0],   // 0 Pompalı Şişe
    [1, 1.0],   // 1 Krem Tüpü
    [2, 1.0],   // 2 Krem Kavanozu
    [3, 1.0],   // 3 Sabunluk ve Sabun
    [4, 1.0],   // 4 Diş Fırçası Bardağı
    [5, 1.0],   // 5 Sprey Şişe
    [6, 1.0],   // 6 Tarak ve Fırça
];
k = V[v][0]; s = V[v][1];

if (k == 0) {   // pump bottle: rounded oval bottle, pump head with spout
    hb = 0.15;
    P("body") hull() {
        translate([0, 0, 0]) scale([1, 0.7, 1]) cylinder(r = 0.036, h = 0.01, $fn = 28);
        translate([0, 0, hb - 0.025]) scale([1, 0.7, 1]) cylinder(r = 0.036, h = 0.01, $fn = 28);
        translate([0, 0, hb - 0.001]) cylinder(r = 0.016, h = 0.001, $fn = 20);
    }
    P("trim") {
        translate([0, 0, hb - 0.002]) cylinder(r = 0.017, h = 0.016, $fn = 20);
        translate([0, 0, hb + 0.014]) cylinder(r = 0.007, h = 0.022, $fn = 12);
        translate([0, 0, hb + 0.036]) softcyl(0.014, 0.014, 0.004, 2, 20);
        hull() {
            translate([0, 0, hb + 0.042]) sphere(0.0055, $fn = 10);
            translate([0, -0.04, hb + 0.038]) sphere(0.0045, $fn = 10);
        }
    }
}
if (k == 1) {   // tube lying flat: round cap end, flat crimped end
    L = 0.16; rr = 0.019;
    P("body") hull() {
        translate([-L / 2 + 0.022, 0, rr]) rotate([0, 90, 0]) cylinder(r = rr, h = 0.004, $fn = 20);
        translate([L / 2 - 0.016, 0, rr * 0.55]) cube([0.004, 0.05, 0.006], center = true);
    }
    P("trim") {
        translate([L / 2 - 0.004, 0, rr * 0.55]) cube([0.022, 0.052, 0.007], center = true);   // crimp band
        translate([-L / 2, 0, rr]) rotate([0, 90, 0]) intersection() {
            cylinder(r = 0.016, h = 0.024, $fn = 6);
        }
    }
}
if (k == 2) {   // jar: squat jar with wide screw lid
    P("body") cylinder(r = 0.038, h = 0.045, $fn = 32);
    P("trim") translate([0, 0, 0.043]) softcyl(0.041, 0.022, 0.006, 2, 32);
}
if (k == 3) {   // soap bar on an oval dish with lip
    P("trim") difference() {
        hull() {
            scale([1.5, 1, 1]) cylinder(r = 0.05, h = 0.004, $fn = 32);
            translate([0, 0, 0.014]) scale([1.5, 1, 1]) cylinder(r = 0.058, h = 0.004, $fn = 32);
        }
        translate([0, 0, 0.006]) scale([1.5, 1, 1]) cylinder(r = 0.052, h = 0.03, $fn = 32);
    }
    P("body") translate([0, 0, 0.006]) soft(0.09, 0.058, 0.03, 0.02, 0.01, 2);
}
if (k == 4) {   // toothbrush cup with two brushes leaning
    P("body") difference() {
        cylinder(r1 = 0.033, r2 = 0.038, h = 0.1, $fn = 28);
        translate([0, 0, 0.008]) cylinder(r1 = 0.028, r2 = 0.033, h = 0.1, $fn = 28);
    }
    for (i = [0 : 1]) {
        a = i == 0 ? 13 : -15;
        sx = i == 0 ? -0.012 : 0.012;
        sy = i == 0 ? 0.006 : -0.006;
        P("trim") translate([sx, sy, 0.009]) rotate([0, a, 0]) {
            hull() { sphere(0.005, $fn = 8); translate([0, 0, 0.12]) scale([1.3, 0.8, 1]) sphere(0.006, $fn = 8); }
            hull() { translate([0, 0, 0.12]) scale([1.3, 0.8, 1]) sphere(0.006, $fn = 8);
                     translate([0, 0, 0.175]) cube([0.012, 0.007, 0.01], center = true); }
        }
        P("white") translate([sx, sy, 0.009]) rotate([0, a, 0])
            translate([0, -0.009, 0.162]) cube([0.011, 0.012, 0.026], center = true);
    }
}
if (k == 5) {   // spray bottle with trigger head
    hb = 0.16;
    P("body") {
        cylinder(r = 0.034, h = hb - 0.02, $fn = 28);
        translate([0, 0, hb - 0.02]) cylinder(r1 = 0.034, r2 = 0.014, h = 0.02, $fn = 28);
    }
    P("trim") {
        translate([0, 0, hb - 0.002]) cylinder(r = 0.015, h = 0.014, $fn = 20);
        // head block running to the front (-Y)
        hull() {
            translate([0, 0.006, hb + 0.012]) cube([0.026, 0.03, 0.002], center = true);
            translate([0, -0.012, hb + 0.05]) cube([0.024, 0.06, 0.012], center = true);
        }
        translate([0, -0.045, hb + 0.05]) rotate([90, 0, 0]) cylinder(r = 0.007, h = 0.012, center = true, $fn = 12);
        // trigger
        hull() {
            translate([0, -0.03, hb + 0.04]) cube([0.012, 0.01, 0.004], center = true);
            translate([0, -0.036, hb + 0.0]) cube([0.012, 0.008, 0.004], center = true);
        }
    }
}
if (k == 6) {   // comb + paddle brush lying flat side by side
    // paddle brush (body) at +Y, bristle pad (white) on top
    P("body") translate([0, 0.035, 0]) {
        hull() { translate([0.045, 0, 0]) scale([1.25, 1, 1]) cylinder(r = 0.04, h = 0.016, $fn = 28);
                 translate([-0.03, 0, 0]) cylinder(r = 0.012, h = 0.016, $fn = 16); }
        hull() { translate([-0.03, 0, 0]) cylinder(r = 0.012, h = 0.016, $fn = 16);
                 translate([-0.11, 0, 0]) cylinder(r = 0.014, h = 0.016, $fn = 16); }
    }
    P("white") translate([0.045, 0.035, 0.016]) scale([1.25, 1, 1]) cylinder(r = 0.033, h = 0.01, $fn = 24);
    // comb (trim) at -Y: spine + teeth
    P("trim") translate([0, -0.05, 0]) {
        translate([0, 0.012, 0]) soft(0.18, 0.016, 0.008, 0.005, 0.002, 1);
        for (i = [0 : 11]) translate([-0.083 + i * 0.015, -0.012, 0]) cube([0.007, 0.024, 0.006], center = false);
    }
}
