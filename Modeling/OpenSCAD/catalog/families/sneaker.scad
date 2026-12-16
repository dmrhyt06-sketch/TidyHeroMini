// Family: sneaker â€” one shoe, toe pointing +X, standing on its sole.
// Units: meters. Z up, front = -Y, origin = bottom-center.
// Parts: body (upper color), trim (midsole / laces / straps), rubber (outsole / studs).
include <../../lib/rounded.scad>
part = "all";
v = 0;

// [kind, sole thickness, heel (collar) height above sole, lace style 0 none 1 laces 2 straps]
// kinds: 0 runner, 1 high-top, 2 slip-on, 3 cleat, 4 slide sandal, 5 trainer
V = [
    [0, 0.032, 0.070, 1],   // 0 KoÅŸu AyakkabÄ±sÄ±
    [1, 0.026, 0.140, 1],   // 1 Basketbol Botu
    [2, 0.020, 0.052, 0],   // 2 BaÄŸcÄ±ksÄ±z AyakkabÄ±
    [3, 0.010, 0.068, 1],   // 3 Krampon
    [4, 0.030, 0.000, 0],   // 4 Terlik
    [5, 0.024, 0.082, 2],   // 5 Antrenman AyakkabÄ±sÄ±
];
p = V[v];
k = p[0]; st = p[1]; hh = p[2]; lace = p[3];
L = 0.28; stud = (k == 3) ? 0.012 : 0;
z0 = stud;   // bottom of the sole plate

module outline(g = 0) hull() {
    translate([-L / 2 + 0.042, 0]) circle(0.040 + g, $fn = 20);
    translate([L / 2 - 0.046, 0.004]) circle(0.047 + g, $fn = 20);
}
ih = min(hh, k == 1 ? 0.075 : 0.062);   // instep height above the sole
module upper_solid(zs) hull() {
    translate([-L / 2 + 0.046, 0, zs]) cylinder(r = 0.036, h = hh, $fn = 20);
    translate([-0.01, 0, zs + ih - 0.02]) scale([1.6, 1, 0.6]) sphere(0.04, $fn = 16);
    translate([L / 2 - 0.05, 0.004, zs + 0.016]) scale([1.1, 0.95, 0.5]) sphere(0.045, $fn = 16);
    translate([0, 0, zs]) linear_extrude(0.01) offset(-0.003) outline(0);
}
// collar opening at the heel
module collar_cut(zs) translate([-0.075, 0, zs + ih - 0.012]) scale([1.5, 1, 1]) cylinder(r = 0.026, h = 0.3, $fn = 20);
// instep surface line (collar front -> toe), x from -0.025 to 0.05
// (high-top: straight line from the collar front-top down to the toe top)
function instep(t) = k == 1
    ? let(zs = z0 + st, x = -0.045 + t * 0.07) [x, 0, zs + hh - 0.002 - (hh - 0.042) * (x + 0.058) / 0.148]
    : let(x = -0.025 + t * 0.075, zs = z0 + st)
      [x, 0, x <= -0.01 ? zs + ih + 0.002 : zs + ih + 0.002 + (0.036 - ih) * (x + 0.01) / 0.1];
lace_tilt = k == 1 ? atan((hh - 0.042) / 0.148) : atan((ih - 0.036) / 0.1);

if (k != 4) {
    zs = z0 + st;
    P("body") difference() {
        upper_solid(zs - 0.004);
        if (k != 1) collar_cut(zs);
        if (k == 1) translate([-L / 2 + 0.05, 0, zs + 0.06]) cylinder(r = 0.028, h = 0.2, $fn = 20);
    }
    // sole: rubber outsole + trim midsole (runner / trainer / high-top), or all rubber
    if (k == 0 || k == 5) {
        P("rubber") translate([0, 0, z0]) linear_extrude(0.008) outline(0.003);
        P("trim") translate([0, 0, z0 + 0.007]) hull() {
            linear_extrude(st - 0.007 - (k == 0 ? 0.008 : 0)) outline(0.004);
            if (k == 0) translate([-0.03, 0, 0]) linear_extrude(st - 0.007) offset(-0.01) outline(0);
        }
    } else {
        P("rubber") translate([0, 0, z0]) linear_extrude(st) outline(0.003);
    }
    if (k == 3) P("rubber") for (pt = [[-0.1, -0.022], [-0.1, 0.022], [-0.06, 0], [0.04, -0.03], [0.04, 0.03], [0.09, -0.028], [0.09, 0.032], [0.115, 0]])
        translate([pt[0], pt[1], 0]) cylinder(r1 = 0.006, r2 = 0.008, h = stud + 0.001, $fn = 10);
    // laces: bars across the instep
    if (lace == 1) P("trim") for (i = [0 : 3]) {
        q = instep(i / 3);
        translate(q) rotate([0, lace_tilt, 0]) cube([0.008, 0.05, 0.008], center = true);
    }
    // velcro straps
    if (lace == 2) P("trim") for (i = [0 : 1]) {
        q = instep(0.15 + i * 0.6);
        translate(q) rotate([0, lace_tilt, 0]) hull() {
            translate([0, -0.028, -0.01]) cube([0.022, 0.004, 0.02], center = true);
            translate([0, 0, 0.002]) cube([0.022, 0.05, 0.008], center = true);
            translate([0, 0.028, -0.01]) cube([0.022, 0.004, 0.02], center = true);
        }
    }
    // high-top: padded ankle collar ring + toe cap
    if (k == 1) P("trim") {
        translate([-L / 2 + 0.05, 0, zs + hh - 0.012]) scale([1.05, 1, 1]) difference() {
            cylinder(r = 0.039, h = 0.014, $fn = 20);
            translate([0, 0, -0.01]) cylinder(r = 0.028, h = 0.04, $fn = 20);
        }
        intersection() {
            translate([L / 2 - 0.05, 0.004, zs + 0.019]) scale([1.18, 0.98, 0.65]) sphere(0.044, $fn = 16);
            translate([L / 2 - 0.02, 0, zs + 0.03]) cube([0.07, 0.12, 0.06], center = true);
        }
    }
    // slip-on: padded rim around the opening + toe stripe
    if (k == 2) P("trim") {
        translate([-0.075, 0, zs + ih - 0.016]) scale([1.5, 1, 1]) difference() {
            cylinder(r = 0.032, h = 0.014, $fn = 20);
            translate([0, 0, -0.01]) cylinder(r = 0.025, h = 0.04, $fn = 20);
        }
        intersection() {
            translate([0, 0, zs - 0.004]) linear_extrude(0.016) offset(0.004) outline(0);
            translate([L / 2 - 0.04, 0, 0]) cube([0.09, 0.2, 0.2], center = true);
        }
    }
    // heel pull tab for runner / trainer / cleat
    if (k == 0 || k == 3 || k == 5) P("trim")
        translate([-L / 2 + 0.008, 0, zs + hh - 0.02]) cube([0.01, 0.022, 0.032], center = true);
}
if (k == 4) {   // slide sandal: footbed, outsole, wide strap
    P("rubber") linear_extrude(0.008) outline(0.002);
    P("body") translate([0, 0, 0.007]) hull() {
        linear_extrude(st - 0.007) outline(0);
        translate([-0.02, 0, 0]) linear_extrude(st - 0.007 + 0.006) offset(-0.012) outline(0);
    }
    P("trim") translate([0.035, 0, st - 0.002]) intersection() {
        difference() {
            scale([1, 0.058, 0.05]) xrod(0.08, 1, 24);
            scale([1, 0.050, 0.042]) xrod(0.1, 1, 24);
        }
        translate([0, 0, 0.05]) cube([0.09, 0.2, 0.1], center = true);
    }
}
