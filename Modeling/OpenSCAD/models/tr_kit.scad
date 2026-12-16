// tr_kit - training hall decor (gym). Each tr_<name>.scad includes this and calls one module (see gen_rooms.ps1).
// Same rules as arm_kit: origin bottom center, front -Y, two 30-degree chamfer facets (cb), no 45-degree bevels, no
// 8-sided rounds, parts never end on the same plane by design (export_armory.ps1 insets the rest).
// Paint (TrainPaint in Unity): paintSteel = cream-peach plate, suitDark = plum body, rubber = deep plum recess,
// gold = gym yellow, red = gym orange, metal = warm steel, fabricTeal = red leather, cream / lightWood as is.
// Wall pieces: back at y = 0 (they hang on the wall face), front toward -Y.
include <arm_kit.scad>
use <../../../Assets/_TidyHero/Fonts/Bangers-Regular.ttf>

module T(s, size, x, z, yf, t = 0.014, h = "center") fp2(yf, t) translate([x, z]) text(s, size = size, font = "Bangers", halign = h, valign = "center", $fn = 6);
module rot4() for (a = [0 : 90 : 270]) rotate(a) children();
module cyl(p, r, h, n = 16) translate(p) cylinder(r = r, h = h, $fn = n);
module xcyl(p, r, l, n = 16) translate(p) rotate([0, 90, 0]) cylinder(r = r, h = l, center = true, $fn = n);
module ycyl(p, r, l, n = 16) translate(p) rotate([90, 0, 0]) cylinder(r = r, h = l, center = true, $fn = n);
module tube(a, b, r = 0.03, n = 12) hull() { translate(a) sphere(r, $fn = n); translate(b) sphere(r, $fn = n); }
// square steel beam between two points
module beam(a, b, s = 0.07) { d = b - a; l = norm(d); translate(a) rotate([0, acos(d[2] / l), atan2(d[1], d[0])]) translate([-s / 2, -s / 2, 0]) cube([s, s, l]); }
module pad(a, b, c = 0.035) cb(a, b, c);
// team emblem flat on the floor: hexagon ring + upward chevron (+y), outer radius r, height h
module floor_emblem(r, h) linear_extrude(h) {
    difference() { circle(r, $fn = 6); circle(r * 0.8, $fn = 6); }
    translate([0, r * 0.02]) scale(r * 2.6) polygon([[0, 0.19], [0.2, 0.0], [0.2, -0.13], [0, 0.06], [-0.2, -0.13], [-0.2, 0.0]]);
}
module burst2(rx, rz, n = 14, k = 0.78) polygon([for (i = [0 : 2 * n - 1]) let(a = i * 180 / n, s = i % 2 == 0 ? 1 : k) [rx * s * cos(a), rz * s * sin(a)]]);
module emblem_i(i) { if (i == 0) e_flame(); else if (i == 1) e_wave(); else if (i == 2) e_leaf(); else if (i == 3) e_bolt(); else e_team(); }

// ============================ set pieces ============================

// sparring ring 5.4 x 5.4 (+ steps in front); deck 0.42
module tr_ring() {
    W = 2.7; Z = 0.42;
    P("rubber") cb([-W + 0.12, -W + 0.12, 0], [W - 0.12, W - 0.12, 0.3], 0.03);
    P("suitDark") { for (a = [0 : 90 : 270]) rotate(a) cb([-W, -W, Z - 0.13], [W, -W + 0.3, Z - 0.02], 0.03);
        rot4() for (x = [-2.3, 2.3]) cb([x - 0.14, -W + 0.06, 0], [x + 0.14, -W + 0.3, Z - 0.1], 0.03); }
    P("cream") translate([0, 0, Z - 0.1]) cb([-W + 0.12, -W + 0.12, 0], [W - 0.12, W - 0.12, 0.1], 0.03);
    P("paintSteel") rot4() for (x = [-1.55, 0, 1.55]) fplate(x - 0.6, 0.05, x + 0.6, 0.28, -W + 0.08, 0.06, 0.02);
    P("red") { rot4() cb([-W + 0.02, -W - 0.012, Z - 0.1], [W - 0.02, -W + 0.1, Z - 0.05], 0.012);
        translate([0, 0, Z - 0.004]) floor_emblem(1.45, 0.012); }
    P("gold") { rot4() for (x = [-1.55, 0, 1.55]) intersection() { hazard(x - 0.75, 0.09, x + 0.75, 0.24, -W + 0.064, 0.04, 0.2); boxab([x - 0.5, -W - 0.1, 0], [x + 0.5, -W + 0.2, 0.4]); }
        translate([0, 0, Z - 0.004]) linear_extrude(0.01) difference() { square(4.3, center = true); square(4.1, center = true); } }
    for (i = [0 : 3]) rotate(i * 90) {
        c = [-W + 0.3, -W + 0.3, 0];
        P("metal") cyl(c + [0, 0, Z - 0.1], 0.075, 1.36, 18);
        P("gold") { cyl(c + [0, 0, Z + 1.25], 0.1, 0.07, 18); cyl(c + [0, 0, Z - 0.02], 0.14, 0.05, 6); }
        P(i % 2 == 0 ? "red" : "suitDark") translate(c + [0.11, 0.11, 0]) rotate(-45) pad([-0.15, -0.06, Z + 0.22], [0.15, 0.06, Z + 1.14], 0.04);
        P("cream") translate(c + [0.11, 0.11, 0]) rotate(-45) for (z = [0.46, 0.86]) cb([-0.153, -0.064, Z + z], [0.153, 0.066, Z + z + 0.07], 0.01);
        for (k = [0 : 2]) let(z = Z + 0.36 + k * 0.33) {
            P(k == 1 ? "cream" : "red") xcyl([0, -W + 0.3, z], 0.032, 2 * W - 0.75, 12);
            P("metal") for (s = [-1, 1]) xcyl([s * (W - 0.44), -W + 0.3, z], 0.045, 0.14, 6);
        }
        P("suitDark") for (x = [-0.8, 0.8]) cb([x - 0.03, -W + 0.262, Z + 0.3], [x + 0.03, -W + 0.338, Z + 1.08], 0.01);
    }
    P("lightWood") { cb([-0.55, -W - 0.62, 0.16], [0.55, -W - 0.3, 0.21], 0.012); cb([-0.55, -W - 0.32, 0.3], [0.55, -W - 0.01, 0.345], 0.012); }
    P("suitDark") for (x = [-0.5, 0.42]) { cb([x, -W - 0.6, 0], [x + 0.08, -W - 0.02, 0.17], 0.012); cb([x, -W - 0.3, 0.1], [x + 0.08, -W - 0.02, 0.31], 0.012); }
}

module barbell(L = 2.1) {       // square-cut plum gym bumpers (never the round hero-coloured weight plates)
    P("metal") xcyl([0, 0, 0], 0.018, L, 12);
    for (s = [-1, 1]) {
        P("rubber") translate([s * (L / 2 - 0.2), 0, 0]) cb([-0.04, -0.2, -0.2], [0.04, 0.2, 0.2], 0.06);
        P("red") translate([s * (L / 2 - 0.12), 0, 0]) cb([-0.03, -0.15, -0.15], [0.03, 0.15, 0.15], 0.05);
        P("gold") xcyl([s * (L / 2 - 0.06), 0, 0], 0.04, 0.05, 6);
    }
}
// power rack with bench and a racked barbell 2.2 x 2.45 x 2.2
module tr_power_rack() {
    P("suitDark") { for (x = [-0.62, 0.62], y = [-0.55, 0.65]) cb([x - 0.05, y - 0.05, 0.05], [x + 0.05, y + 0.05, 2.36], 0.012);
        for (x = [-0.62, 0.62]) cb([x - 0.06, -0.75, 0.05], [x + 0.06, 0.85, 0.15], 0.02); }
    P("red") { for (y = [-0.55, 0.65]) cb([-0.72, y - 0.045, 2.32], [0.72, y + 0.045, 2.44], 0.02);
        for (x = [-0.62, 0.62]) cb([x - 0.045, -0.6, 2.33], [x + 0.045, 0.7, 2.43], 0.02); }
    P("gold") { for (x = [-0.62, 0.62]) cb([x - 0.04, -0.6, 0.62], [x + 0.04, 0.7, 0.69], 0.012); fplate(-0.5, 2.335, 0.5, 2.425, -0.62, 0.026, 0.01); }
    P("rubber") { T("HERO RACK", 0.07, 0, 2.38, -0.63, 0.02); for (x = [-0.62, 0.62], z = [0.35 : 0.3 : 2.2]) ycyl([x, -0.601, z], 0.022, 0.012, 6); }
    P("metal") for (x = [-0.62, 0.62]) { cb([x - 0.035, -0.72, 1.16], [x + 0.035, -0.6, 1.21], 0.008); cb([x - 0.035, -0.72, 1.16], [x + 0.035, -0.69, 1.3], 0.008); }
    translate([0, -0.66, 1.235]) barbell(2.16);
    P("rubber") { cb([-1.1, -1.1, 0], [-0.62, 1.1, 0.05], 0.01); cb([0.62, -1.1, 0], [1.1, 1.1, 0.05], 0.01); }
    P("lightWood") cb([-0.62, -1.1, 0], [0.62, 1.1, 0.048], 0.01);
    P("fabricTeal") pad([-0.16, -0.95, 0.4], [0.16, 0.25, 0.5]);
    P("metal") for (y = [-0.8, 0.1]) { cb([-0.04, y - 0.04, 0.08], [0.04, y + 0.04, 0.41], 0.01); cb([-0.24, y - 0.04, 0.045], [0.24, y + 0.04, 0.1], 0.012); }
    P("rubber") for (x = [-0.62, 0.62], z = [0.5, 0.98]) translate([x + (x > 0 ? 0.14 : -0.14), 0.65, z]) cb([-0.05, -0.19, -0.19], [0.05, 0.19, 0.19], 0.06);
    P("gold") for (x = [-0.62, 0.62], z = [0.5, 0.98]) xcyl([x + (x > 0 ? 0.2 : -0.2), 0.65, z], 0.04, 0.05, 6);
}

module tr_treadmill() {
    P("suitDark") { cb([-0.42, -0.95, 0.03], [0.42, 1.0, 0.17], 0.04); cb([-0.42, -1.0, 0.1], [0.42, -0.62, 0.3], 0.06);
        for (s = [-1, 1]) hull() { translate([s * 0.38, -0.74, 0.25]) cube([0.08, 0.14, 0.02], center = true); translate([s * 0.38, -0.84, 1.1]) cube([0.07, 0.1, 0.02], center = true); } }
    P("rubber") { cb([-0.3, -0.62, 0.15], [0.3, 0.97, 0.185], 0.01); for (s = [-1, 1]) tube([s * 0.38, -0.8, 1.06], [s * 0.38, -0.35, 1.0], 0.032); }
    P("gold") { for (s = [-1, 1]) cb([s * 0.36 - 0.03, -0.6, 0.165], [s * 0.36 + 0.03, 0.95, 0.195], 0.008); fplate(-0.3, 0.17, 0.3, 0.23, -1.012, 0.02, 0.01); }
    P("paintSteel") translate([0, -0.86, 1.12]) rotate([-25, 0, 0]) cb([-0.43, -0.04, -0.02], [0.43, 0.06, 0.32], 0.03);
    P("screen") translate([0, -0.86, 1.12]) rotate([-25, 0, 0]) cb([-0.2, 0.05, 0.09], [0.2, 0.07, 0.28], 0.005);
    P("red") translate([0, -0.86, 1.12]) rotate([-25, 0, 0]) for (s = [-1, 1]) cb([s * 0.31 - 0.06, 0.05, 0.06], [s * 0.31 + 0.06, 0.075, 0.24], 0.012);
}

module tr_bike() {
    P("suitDark") { cb([-0.28, -0.62, 0], [0.28, -0.5, 0.07], 0.02); cb([-0.28, 0.5, 0], [0.28, 0.62, 0.07], 0.02); cb([-0.06, -0.6, 0.05], [0.06, 0.6, 0.13], 0.02);
        beam([0, 0.12, 0.35], [0, 0.35, 0.88], 0.08); beam([0, -0.3, 0.4], [0, -0.46, 1.06], 0.08); }
    P("red") { xcyl([0, -0.3, 0.4], 0.34, 0.1, 24); hull() { translate([-0.07, -0.3, 0.32]) cube([0.14, 0.5, 0.12]); translate([-0.06, 0.1, 0.22]) cube([0.12, 0.2, 0.2]); } }
    P("paintSteel") xcyl([0, -0.3, 0.4], 0.25, 0.125, 24);
    P("gold") xcyl([0, -0.3, 0.4], 0.1, 0.15, 6);
    P("rubber") { pad([-0.13, 0.18, 0.88], [0.13, 0.48, 0.97], 0.03); for (s = [-1, 1]) { tube([s * 0.04, -0.46, 1.08], [s * 0.26, -0.48, 1.1], 0.03); tube([s * 0.26, -0.48, 1.1], [s * 0.26, -0.28, 1.12], 0.034); cb([s * 0.17 - 0.06, 0.08 - s * 0.12, 0.27 + s * 0.1], [s * 0.17 + 0.06, 0.2 - s * 0.12, 0.31 + s * 0.1], 0.012); } }
    P("metal") xcyl([0, 0.12, 0.28], 0.03, 0.34, 12);
    P("suitDark") cb([-0.14, -0.56, 1.1], [0.14, -0.5, 1.3], 0.02);
    P("screen") cb([-0.1, -0.505, 1.13], [0.1, -0.49, 1.27], 0.004);
}

module tr_rower() {
    P("suitDark") { cb([-0.3, -1.05, 0], [0.3, -0.92, 0.08], 0.02); cb([-0.25, 0.95, 0], [0.25, 1.05, 0.3], 0.02); cb([-0.06, -0.6, 0.28], [0.06, 1.1, 0.36], 0.02); cb([-0.08, -1.04, 0.05], [0.08, -0.6, 0.4], 0.02); }
    P("red") xcyl([0, -0.82, 0.48], 0.34, 0.2, 24);
    P("paintSteel") xcyl([0, -0.82, 0.48], 0.22, 0.22, 24);
    P("gold") xcyl([0, -0.82, 0.48], 0.08, 0.25, 6);
    P("rubber") { pad([-0.17, 0.35, 0.38], [0.17, 0.65, 0.48], 0.035); for (s = [-1, 1]) translate([s * 0.2, -0.45, 0.3]) rotate([-40, 0, 0]) cb([-0.08, -0.02, 0], [0.08, 0.03, 0.3], 0.01); xcyl([0, -0.38, 0.6], 0.026, 0.44, 12); }
    P("metal") { for (s = [-1, 1]) cb([s * 0.08 - 0.02, -0.55, 0.34], [s * 0.08 + 0.02, 1.0, 0.375], 0.008); beam([0, -0.95, 0.75], [0, -0.75, 1.05], 0.05); }
    P("suitDark") cb([-0.15, -0.78, 1.0], [0.15, -0.72, 1.22], 0.02);
    P("screen") cb([-0.11, -0.725, 1.03], [0.11, -0.71, 1.19], 0.004);
}

// cable machine: two weight-stack towers and a crossbar 2.6 x 2.35 x 0.8
module tr_cable() {
    for (s = [-1, 1]) translate([s * 1.02, 0, 0]) {
        P("suitDark") { cb([-0.26, -0.4, 0], [0.26, 0.4, 0.1], 0.02); for (y = [-0.28, 0.28]) cb([-0.05, y - 0.05, 0.08], [0.05, y + 0.05, 2.25], 0.012); cb([-0.2, -0.36, 2.15], [0.2, 0.36, 2.3], 0.03); }
        P("rubber") for (i = [0 : 8]) cb([-0.15, -0.2, 0.14 + i * 0.085], [0.15, 0.2, 0.14 + i * 0.085 + 0.065], 0.012);
        P("gold") for (i = [0 : 8]) cb([-0.04, -0.212, 0.15 + i * 0.085], [0.04, -0.19, 0.15 + i * 0.085 + 0.045], 0.004);
        P("metal") { for (y = [-0.12, 0.12]) cyl([0, y, 0.1], 0.02, 2.1, 12); ycyl([-s * 0.14, -0.05, 2.06], 0.09, 0.05, 18); ycyl([-s * 0.14, -0.05, 0.62], 0.07, 0.05, 18); }
        P("red") { cb([-0.17, -0.24, 0.92], [0.17, 0.24, 1.0], 0.02); ycyl([-s * 0.14, -0.05, 2.06], 0.045, 0.07, 6); }
        P("rubber") { tube([-s * 0.2, -0.05, 2.0], [-s * 0.24, -0.05, 1.42], 0.02, 8); xcyl([-s * 0.24, -0.05, 1.38], 0.03, 0.22, 12); }
    }
    P("suitDark") cb([-0.9, -0.07, 2.17], [0.9, 0.07, 2.29], 0.025);
    P("red") cb([-0.5, -0.095, 2.12], [0.5, 0.095, 2.34], 0.03);
    P("cream") T("PULL!", 0.15, 0, 2.23, -0.11, 0.03);
}

// freestanding frame: heavy bag and speed bag 3.0 x 2.6 x 1.3
module tr_bag_frame() {
    P("suitDark") for (x = [-1.35, 1.35]) { cb([x - 0.06, -0.06, 0.06], [x + 0.06, 0.06, 2.5], 0.015); cb([x - 0.07, -0.65, 0], [x + 0.07, 0.65, 0.09], 0.025); for (s = [-1, 1]) beam([x, s * 0.55, 0.07], [x, s * 0.04, 0.8], 0.06); }
    P("red") cb([-1.48, -0.09, 2.44], [1.48, 0.09, 2.6], 0.03);
    P("cream") T("POW!  WHAM!  POW!", 0.1, 0, 2.52, -0.104, 0.03);
    P("gold") for (x = [-1.35, 1.35]) { cb([x - 0.1, -0.1, 2.36], [x + 0.1, 0.1, 2.42], 0.012); cb([x - 0.085, -0.085, 0.8], [x + 0.085, 0.085, 0.9], 0.012); }
    P("fabricTeal") translate([-0.45, 0, 0.5]) softcyl(0.27, 1.35, 0.07, 3, 28);
    P("cream") { cyl([-0.45, 0, 0.78], 0.275, 0.06, 28); cyl([-0.45, 0, 1.5], 0.275, 0.06, 28); }
    P("metal") { for (a = [0 : 120 : 240]) tube([-0.45 + 0.2 * cos(a), 0.2 * sin(a), 1.82], [-0.45, 0, 2.18], 0.02, 8); cyl([-0.45, 0, 2.16], 0.035, 0.3, 12); cyl([0.75, 0, 2.2], 0.03, 0.26, 12); }
    P("lightWood") cyl([0.75, 0, 2.14], 0.34, 0.06, 28);
    P("fabricTeal") translate([0.75, 0, 1.62]) { scale([1, 1, 1.35]) translate([0, 0, 0.14]) sphere(0.16, $fn = 20); cyl([0, 0, 0.36], 0.035, 0.18, 12); }
}

// wobbling padded target dummy on a weighted base 1.0 x 1.8 x 0.75
module tr_dummy() {
    P("rubber") { oct(0.36, 0, 0.14, 0.03); cyl([0, 0, 0.12], 0.1, 0.12, 18); }
    P("gold") oct(0.3, 0.13, 0.17, 0.01);
    P("metal") cyl([0, 0, 0.22], 0.06, 0.4, 16);
    P("paintSteel") hull() { translate([0, 0, 0.58]) cb([-0.17, -0.13, 0], [0.17, 0.13, 0.1], 0.04); translate([0, 0, 1.2]) cb([-0.27, -0.16, 0], [0.27, 0.16, 0.12], 0.05); }
    P("lightWood") translate([0, 0, 1.46]) cb([-0.15, -0.15, 0], [0.15, 0.15, 0.32], 0.06);
    P("suitDark") { for (s = [-1, 1]) ycyl([s * 0.06, -0.15, 1.66], 0.022, 0.03, 12); fp2(-0.162, 0.03) translate([0, 1.56]) square([0.12, 0.025], center = true); cyl([0, 0, 1.3], 0.07, 0.2, 16); cb([-0.2, -0.17, 0.66], [0.2, 0.17, 0.76], 0.03); }
    P("red") { for (s = [-1, 1]) hull() { translate([s * 0.27, 0, 1.2]) sphere(0.1, $fn = 14); translate([s * 0.42, -0.06, 0.98]) sphere(0.085, $fn = 14); }
        ycyl([0, -0.15, 1.02], 0.14, 0.06, 6); ycyl([0, -0.18, 1.02], 0.055, 0.06, 6); }
    P("cream") { ycyl([0, -0.165, 1.02], 0.1, 0.06, 6); }
}

// battle ropes on a floor anchor; ropes lie in waves toward -Y
module tr_ropes() {
    P("suitDark") cb([-0.35, 0.95, 0], [0.35, 1.3, 0.3], 0.04);
    P("gold") { ycyl([0, 0.93, 0.18], 0.1, 0.06, 6); fplate(-0.3, 0.02, 0.3, 0.07, 0.93, 0.03, 0.01); }
    for (s = [-1, 1]) {
        P(s > 0 ? "red" : "cream") for (i = [0 : 9]) let(y0 = 0.9 - i * 0.2, y1 = y0 - 0.2)
            tube([s * (0.1 + i * 0.034) + 0.07 * sin(i * 90), y0, 0.05], [s * (0.1 + (i + 1) * 0.034) + 0.07 * sin((i + 1) * 90), y1, 0.05], 0.045, 10);
        P("rubber") tube([s * 0.44, -1.1, 0.055], [s * 0.5, -1.35, 0.055], 0.055, 10);
    }
}

module tr_pommel() {
    P("fabricTeal") pad([-0.8, -0.19, 0.86], [0.8, 0.19, 1.16], 0.09);
    P("cream") for (x = [-0.42, 0.42]) cb([x - 0.05, -0.194, 0.85], [x + 0.05, 0.194, 1.165], 0.02);
    P("lightWood") for (x = [-0.22, 0.22]) { tube([x, -0.1, 1.15], [x, -0.1, 1.3], 0.03); tube([x, 0.1, 1.15], [x, 0.1, 1.3], 0.03); tube([x, -0.1, 1.3], [x, 0.1, 1.3], 0.03); }
    P("suitDark") for (x = [-0.55, 0.55]) { beam([x, 0, 0.9], [x, -0.36, 0.05], 0.08); beam([x, 0, 0.9], [x, 0.36, 0.05], 0.08); cb([x - 0.06, -0.46, 0], [x + 0.06, 0.46, 0.07], 0.02); }
    P("gold") for (x = [-0.55, 0.55]) cb([x - 0.06, -0.07, 0.78], [x + 0.06, 0.07, 0.87], 0.015);
}
module tr_beam() {
    P("lightWood") pad([-1.7, -0.07, 0.5], [1.7, 0.07, 0.66], 0.025);
    P("red") for (x = [-1.62, 1.5]) cb([x, -0.075, 0.49], [x + 0.12, 0.075, 0.667], 0.02);
    P("suitDark") for (x = [-1.2, 1.2]) { beam([x, 0, 0.52], [x, -0.3, 0.04], 0.07); beam([x, 0, 0.52], [x, 0.3, 0.04], 0.07); cb([x - 0.05, -0.38, 0], [x + 0.05, 0.38, 0.06], 0.02); }
}
// stack of gym mats, folded ones on top 1.9 x 0.95 x 1.2
module tr_mats() {
    c = ["red", "gold", "suitDark", "red", "gold"];
    for (i = [0 : 4]) { x = [0, 0.05, -0.04, 0.03, -0.02][i]; P(c[i]) pad([-0.9 + x, -0.58, i * 0.15], [0.9 + x, 0.58, i * 0.15 + 0.142], 0.03);
        P("cream") for (s = [-1, 1]) cb([x + s * 0.5 - 0.1, -0.6, i * 0.15 + 0.05], [x + s * 0.5 + 0.1, -0.57, i * 0.15 + 0.1], 0.008); }
    P("paintSteel") { pad([-0.5, -0.5, 0.75], [0.5, 0.45, 0.84], 0.03); pad([-0.46, -0.48, 0.842], [0.5, 0.45, 0.93], 0.03); }
}
// gymnastic rings on a floor-standing frame; rings at 2.3 m over a thin mat 2.4 x 3.1 x 1.45
module tr_rings() {
    P("suitDark") for (x = [-1.05, 1.05]) { beam([x, -0.62, 0.04], [x, 0, 2.95], 0.08); beam([x, 0.62, 0.04], [x, 0, 2.95], 0.08); cb([x - 0.07, -0.72, 0], [x + 0.07, 0.72, 0.08], 0.02); cb([x - 0.05, -0.42, 1.0], [x + 0.05, 0.42, 1.07], 0.012); }
    P("red") cb([-1.18, -0.08, 2.92], [1.18, 0.08, 3.06], 0.03);
    P("gold") for (x = [-1.05, 1.05]) cb([x - 0.11, -0.1, 2.89], [x + 0.11, 0.1, 3.09], 0.03);
    P("cream") for (x = [-0.27, 0.27]) cb([x - 0.03, -0.012, 2.5], [x + 0.03, 0.012, 2.94], 0.004);
    P("lightWood") for (x = [-0.27, 0.27]) translate([x, 0, 2.4]) rotate([90, 0, 0]) torus(0.115, 0.026, 24, 10);
    P("gold") pad([-0.85, -0.68, 0], [0.85, 0.68, 0.06], 0.02);
    P("red") cb([-0.6, -0.45, 0.05], [0.6, 0.45, 0.066], 0.004);
}
// climbing wall 2.0 x 3.5 x 0.55 with a crash pad (back y 0)
module tr_climb() {
    P("suitDark") { cb([-1.0, -0.1, 0], [1.0, 0, 3.45], 0.02); cb([-1.0, -0.2, 3.3], [1.0, -0.02, 3.5], 0.03); }
    P("paintSteel") for (i = [0 : 1], k = [0 : 2]) let(x = -0.95 + i * 0.96, z = 0.06 + k * 1.08) hull() { translate([x, -0.12, z]) cube([0.94, 0.03, 1.05]);
        translate([x + 0.3, (i + k) % 2 == 0 ? -0.2 : -0.15, z + 0.36]) cube([0.34, 0.03, 0.34]); }
    H = [[-0.7,0.4,0],[-0.3,0.75,1],[-0.75,1.1,2],[-0.2,1.35,0],[-0.6,1.7,1],[-0.15,2.05,2],[-0.7,2.4,0],[-0.3,2.8,1],[0.35,0.5,2],[0.75,0.85,0],[0.3,1.15,1],[0.7,1.5,2],[0.25,1.75,0],[0.75,2.1,1],[0.35,2.5,2],[0.7,2.9,0]];
    for (h = H) P(["red", "gold", "fabricTeal"][h[2]]) translate([h[0], -0.13, h[1]]) rotate([90, h[0] * 90, 0]) hull() { cylinder(r = 0.1, h = 0.07, $fn = 7); translate([0.015, 0.02, 0]) cylinder(r = 0.06, h = 0.15, $fn = 7); }
    P("gold") { T("CLIMB TIME", 0.12, 0, 3.4, -0.216, 0.03); pad([-0.95, -0.55, 0], [0.95, -0.12, 0.14], 0.04); }
}

// ============================ end caps and stations ============================

// water + towel station, run end 1.38 wide x 2.06 x 0.6 (front -Y, back y = +0.275)
module tr_water() {
    P("suitDark") cb([-0.69, -0.2, 0.06], [0.69, 0.275, 2.0], 0.03);
    P("rubber") { cb([-0.66, -0.2, 0], [0.66, 0.27, 0.08], 0.02); fplate(-0.62, 0.86, 0.02, 1.86, -0.206, 0.02, 0.01); }
    P("paintSteel") { fplate(0.08, 0.14, 0.62, 1.1, -0.225, 0.03, 0.02); for (z = [0.86, 1.19, 1.52]) cb([-0.62, -0.31, z], [0.02, -0.1, z + 0.04], 0.008); fplate(-0.62, 0.14, 0.02, 0.8, -0.225, 0.03, 0.02); }
    P("cream") for (z = [0.9, 1.23, 1.56], i = [0 : 2]) ycyl([-0.5 + i * 0.2, -0.2, z + 0.09], 0.092, 0.17, 14);
    P("red") { for (z = [0.9, 1.23, 1.56], i = [0 : 2]) ycyl([-0.5 + i * 0.2, -0.2, z + 0.09], 0.05, 0.18, 14); cb([-0.69, -0.23, 1.88], [0.69, 0.2, 2.06], 0.03); }
    P("cream") T("HYDRATE, HERO!", 0.095, 0, 1.97, -0.245, 0.03);
    P("rubber") fplate(0.16, 0.66, 0.54, 1.02, -0.234, 0.03, 0.01);
    P("metal") cb([0.14, -0.33, 0.62], [0.56, -0.2, 0.66], 0.01);
    P("red") cb([0.24, -0.29, 0.88], [0.31, -0.2, 0.95], 0.01);
    P("heroTide") cb([0.39, -0.29, 0.88], [0.46, -0.2, 0.95], 0.01);
    P("gold") fplate(0.2, 0.24, 0.5, 0.5, -0.24, 0.02, 0.01);
    P("heroTide") translate([0.35, -0.16, 1.16]) softcyl(0.2, 0.58, 0.06, 2, 24);
    P("cream") for (z = [1.3, 1.48]) translate([0.35, -0.16, z]) cylinder(r = 0.206, h = 0.05, $fn = 24);
    P("paintSteel") translate([0.35, -0.16, 1.09]) cylinder(r = 0.23, h = 0.07, $fn = 24);
}
// lockers, run end 0.93 wide x 2.0 x 0.5
module tr_locker() {
    P("suitDark") cb([-0.465, -0.2, 0.06], [0.465, 0.25, 2.0], 0.02);
    P("rubber") cb([-0.45, -0.18, 0], [0.45, 0.24, 0.08], 0.02);
    for (i = [0 : 2]) let(x = -0.445 + i * 0.3) {
        P(["red", "gold", "red"][i]) fplate(x, 0.12, x + 0.29, 1.82, -0.225, 0.03, 0.015);
        P("rubber") for (k = [0 : 2]) fplate(x + 0.07, 1.6 - k * 0.07, x + 0.22, 1.63 - k * 0.07, -0.232, 0.02, 0.004);
        P("metal") cb([x + 0.22, -0.26, 0.92], [x + 0.26, -0.22, 1.1], 0.008);
        P("cream") fp2(-0.234, 0.02) translate([x + 0.145, 1.32]) scale(0.32) e_team();
    }
    P("cream") fplate(-0.44, 1.86, 0.44, 1.96, -0.215, 0.03, 0.012);
    P("rubber") T("LOCKERS", 0.06, 0, 1.91, -0.225, 0.02);
}
// plyo boxes 1.5 x 0.95 x 0.75
module plyo(p, w, d, h, n) {
    P("lightWood") translate(p) cb([-w / 2, -d / 2, 0], [w / 2, d / 2, h], 0.015);
    P("red") translate(p) fplate(-w / 2 + 0.06, h / 2 - 0.1, w / 2 - 0.06, h / 2 + 0.1, -d / 2 - 0.012, 0.03, 0.01);
    P("cream") translate(p) T(n, 0.12, 0, h / 2, -d / 2 - 0.024, 0.03);
    P("rubber") translate(p) cb([-w / 2 - 0.006, -d / 2 - 0.006, h - 0.04], [w / 2 + 0.006, d / 2 + 0.006, h + 0.008], 0.01);
}
module tr_plyo() { plyo([-0.36, 0, 0], 0.7, 0.7, 0.5, "20"); plyo([0.4, 0.02, 0], 0.66, 0.66, 0.35, "14"); plyo([-0.33, 0.04, 0.51], 0.6, 0.6, 0.4, "16"); }
module tr_bench() {
    P("lightWood") for (i = [0 : 2]) cb([-0.9, -0.2 + i * 0.137, 0.4], [0.9, -0.2 + i * 0.137 + 0.122, 0.45], 0.012);
    P("suitDark") for (x = [-0.7, 0.7]) { cb([x - 0.04, -0.18, 0], [x + 0.04, 0.18, 0.06], 0.015); cb([x - 0.035, -0.06, 0.04], [x + 0.035, 0.06, 0.41], 0.012); cb([x - 0.04, -0.19, 0.35], [x + 0.04, 0.19, 0.405], 0.012); }
    P("cream") { pad([0.35, -0.19, 0.45], [0.68, 0.17, 0.5], 0.02); pad([0.37, -0.17, 0.503], [0.66, 0.15, 0.545], 0.02); }
    P("red") cb([0.43, -0.195, 0.452], [0.49, 0.176, 0.549], 0.008);
}
module tr_rollers() {
    P("suitDark") difference() { cyl([0, 0, 0], 0.3, 0.45, 18); cyl([0, 0, 0.05], 0.265, 0.5, 18); }
    P("red") { difference() { cyl([0, 0, 0.16], 0.306, 0.1, 18); cyl([0, 0, 0.1], 0.28, 0.3, 18); } cyl([-0.1, 0.05, 0.06], 0.085, 0.86, 16); }
    P("gold") cyl([0.1, 0.09, 0.06], 0.08, 0.74, 16);
    P("cream") cyl([0.03, -0.12, 0.06], 0.085, 0.64, 16);
}
module tr_cones() for (i = [0 : 2]) translate([i * 0.02, 0, i * 0.12]) { P("red") translate([0, 0, 0.02]) cylinder(r1 = 0.15, r2 = 0.04, h = 0.42, $fn = 20); P("rubber") cb([-0.2, -0.2, 0], [0.2, 0.2, 0.025], 0.004); P("cream") cyl([0, 0, 0.2], 0.1, 0.06, 20); }

// ============================ walls ============================

module board(w, h, body = "suitDark", plate = "cream", f = 0.06) { P(body) cb([-w / 2, -0.07, 0], [w / 2, 0, h], 0.02); P(plate) fplate(-w / 2 + f, f, w / 2 - f, h - f, -0.082, 0.03, 0.01); }
// mural over the plate trees 7.4 x 1.75
module tr_mural_lift() {
    W = 7.4; H = 1.75; board(W, H, "suitDark", "gold", 0.07);
    P("red") intersection() { fp2(-0.094, 0.03) translate([0, H / 2]) for (i = [0 : 13]) rotate(i * 360 / 14) polygon([[0, 0], [5, 0.55], [5, -0.55]]); boxab([-W / 2 + 0.07, -0.2, 0.07], [W / 2 - 0.07, 0, H - 0.07]); }
    P("cream") { fp2(-0.106, 0.04) translate([0, H / 2]) burst2(2.75, 0.76, 18, 0.86); fp2(-0.106, 0.03) for (s = [-1, 1]) translate([s * 3.1, H / 2]) circle(0.5, $fn = 6); }
    P("suitDark") { T("LIFT LIKE A HERO!", 0.48, 0, H / 2, -0.124, 0.04); fp2(-0.12, 0.03) for (s = [-1, 1]) translate([s * 3.1, H / 2]) scale(1.9) e_team(); }
}
// over the bottle cubbies 5.4 x 1.15
module tr_mural_water() {
    W = 5.4; H = 1.15; board(W, H, "suitDark", "paintSteel", 0.06);
    P("heroTide") intersection() { fp2(-0.094, 0.03) polygon(concat([for (i = [0 : 54]) let(x = -W / 2 + i * 0.1) [x, 0.34 + 0.1 * sin(i * 30)]], [[W / 2, 0], [-W / 2, 0]])); boxab([-W / 2 + 0.06, -0.2, 0.06], [W / 2 - 0.06, 0, H - 0.06]); }
    P("red") T("SWEAT.  SIP.  SAVE THE DAY.", 0.33, 0, 0.72, -0.108, 0.04);
    P("cream") fp2(-0.104, 0.03) for (i = [0 : 8]) translate([-2.3 + i * 0.56, 0.2 + (i % 2) * 0.1]) circle(0.04 + 0.02 * (i % 3), $fn = 12);
}
// scoreboard 3.6 x 1.18 x 0.18
module tr_score() {
    W = 3.6; H = 1.12;
    P("suitDark") cb([-W / 2, -0.14, 0], [W / 2, 0, H], 0.03);
    P("gold") { frame4(-W / 2 + 0.03, 0.03, W / 2 - 0.03, H - 0.03, -0.155, 0.03, 0.05); fplate(-1.0, H - 0.3, 1.0, H - 0.08, -0.16, 0.03, 0.012); }
    P("rubber") { fplate(-W / 2 + 0.1, 0.1, W / 2 - 0.1, H - 0.34, -0.148, 0.02, 0.006); T("HERO LEAGUE", 0.13, 0, H - 0.19, -0.17, 0.03); }
    for (i = [0 : 4]) let(x = -1.36 + i * 0.68, c = ["heroEmber", "heroTide", "heroGrove", "heroSpark", "paintTeam"][i], n = ["21", "18", "20", "19", "88"][i]) {
        P(c) fplate(x - 0.28, 0.16, x + 0.28, 0.4, -0.165, 0.03, 0.012);
        P("cream") { fp2(-0.18, 0.03) translate([x, 0.28]) scale(0.5) emblem_i(i); T(n, 0.25, x, 0.585, -0.165, 0.03); }
    }
    P("metal") for (x = [-1.3, 1.3]) cb([x - 0.05, -0.1, H - 0.01], [x + 0.05, -0.02, H + 0.06], 0.012);
}
module poster(w, h, bg) { P("lightWood") cb([-w / 2, -0.035, 0], [w / 2, 0, h], 0.012); P(bg) fplate(-w / 2 + 0.04, 0.04, w / 2 - 0.04, h - 0.04, -0.045, 0.02, 0.006); }
module tr_poster_a() { poster(0.95, 1.2, "red"); P("gold") fp2(-0.056, 0.02) translate([0, 0.68]) burst2(0.42, 0.36, 12, 0.7); P("cream") { T("NEVER SKIP", 0.12, 0, 0.26, -0.06, 0.02); T("CAPE DAY", 0.14, 0, 0.12, -0.06, 0.02); } P("suitDark") fp2(-0.068, 0.02) translate([0, 0.68]) polygon([[-0.07, 0.2], [0.07, 0.2], [0.1, 0.12], [0.2, -0.2], [0.07, -0.13], [0, -0.2], [-0.07, -0.13], [-0.2, -0.2], [-0.1, 0.12]]); }
module tr_poster_b() { poster(0.95, 1.2, "gold"); P("suitDark") { fp2(-0.056, 0.02) translate([0, 0.72]) { square([0.5, 0.06], center = true); for (s = [-1, 1]) translate([s * 0.28, 0]) square([0.13, 0.36], center = true); } T("ONE MORE", 0.14, 0, 0.36, -0.056, 0.02); } P("red") T("REP!", 0.2, 0, 0.16, -0.056, 0.02); P("cream") fp2(-0.056, 0.02) for (s = [-1, 1]) translate([s * 0.28, 1.02]) circle(0.04, $fn = 6); }
// weekly schedule 1.6 x 1.2
module tr_schedule() {
    poster(1.6, 1.2, "cream"); P("red") fplate(-0.74, 0.96, 0.74, 1.14, -0.056, 0.02, 0.006); P("cream") T("POWER HOUR", 0.12, 0, 1.05, -0.066, 0.02);
    r = [["MON", "FLY LAPS"], ["TUE", "CAPE YOGA"], ["WED", "ROOF RUNS"], ["THU", "LIFT A BUS"], ["FRI", "NAP CLUB"]];
    for (i = [0 : 4]) let(z = 0.85 - i * 0.165) { P(i % 2 == 0 ? "gold" : "paintSteel") fplate(-0.72, z - 0.07, -0.36, z + 0.07, -0.055, 0.02, 0.005); P("suitDark") { T(r[i][0], 0.085, -0.54, z, -0.064, 0.02); T(r[i][1], 0.095, 0.2, z, -0.055, 0.02); } }
}
// wall clock face (middle at z 0.4); its hands are models of their own, turned by WallClock at runtime
module tr_clock() {
    P("suitDark") ycyl([0, -0.05, 0.4], 0.4, 0.1, 30); P("cream") ycyl([0, -0.06, 0.4], 0.34, 0.1, 30);
    P("rubber") for (a = [0 : 30 : 330]) if (a % 90 != 0) translate([0, -0.1, 0.4]) rotate([0, a, 0]) translate([-0.012, -0.018, 0.27]) cube([0.024, 0.03, 0.05]);
    P("red") for (a = [0 : 90 : 270]) translate([0, -0.1, 0.4]) rotate([0, a, 0]) translate([-0.022, -0.02, 0.245]) cube([0.044, 0.03, 0.08]);
}
// hands: origin = pivot, pointing up, front -Y; y = depth in front of the wall, like the face (face at -0.11)
module hand(w, l, tail, y, t) fp2(y, t) polygon([[-w * 0.5, -tail], [w * 0.5, -tail], [w * 0.62, l * 0.72], [0, l], [-w * 0.62, l * 0.72]]);
module tr_clock_hour() { P("rubber") hand(0.05, 0.2, 0.05, -0.132, 0.011); }
module tr_clock_minute() { P("rubber") hand(0.036, 0.29, 0.06, -0.147, 0.011); }
module tr_clock_second() { P("red") { fp2(-0.162, 0.01) polygon([[-0.008, -0.09], [0.008, -0.09], [0.006, 0.31], [-0.006, 0.31]]); fp2(-0.162, 0.01) translate([0, -0.1]) circle(0.034, $fn = 6); }
    P("gold") ycyl([0, -0.14, 0], 0.036, 0.058, 6); }
// sign over a door 5.4 x 0.62
module tr_door_sign() { board(5.4, 0.62, "suitDark", "red", 0.05); P("gold") for (s = [-1, 1]) fp2(-0.094, 0.03) translate([s * 2.2, 0.31]) e_team(); P("cream") T("TRAINING HALL", 0.32, 0, 0.31, -0.096, 0.03); }
module tr_wall_fan() {
    P("suitDark") cb([-0.45, -0.1, 0], [0.45, 0, 0.9], 0.03); P("rubber") ycyl([0, -0.09, 0.45], 0.36, 0.06, 30);
    P("gold") translate([0, -0.125, 0.45]) rotate([-90, 0, 0]) ring(0.36, 0.41, 0.06, 30);
    P("paintSteel") for (i = [0 : 5]) translate([0, -0.13, 0.45]) rotate([0, i * 60, 0]) hull() { translate([-0.04, -0.01, 0.05]) cube([0.08, 0.012, 0.02]); translate([-0.02, -0.005, 0.3]) cube([0.14, 0.012, 0.03]); }
    P("red") ycyl([0, -0.13, 0.45], 0.08, 0.06, 6);
}

// ============================ ceiling ============================

// box truss segment, 2 m along X, 0.32 x 0.32, origin at its bottom middle
module tr_truss() {
    P("gold") { for (y = [-0.13, 0.13], z = [0.03, 0.29]) cb([-1, y - 0.03, z - 0.03], [1, y + 0.03, z + 0.03], 0.008);
        for (x = [-0.94, 0, 0.94], y = [-0.13, 0.13]) cb([x - 0.025, y - 0.02, 0.03], [x + 0.025, y + 0.02, 0.29], 0.004); }
    P("suitDark") { for (y = [-0.13, 0.13], s = [0, 1]) beam([s == 0 ? -0.92 : 0.92, y, 0.06], [s == 0 ? -0.02 : 0.02, y, 0.26], 0.03);
        for (x = [-0.94, 0, 0.94]) cb([x - 0.02, -0.13, 0.015], [x + 0.02, 0.13, 0.045], 0.004);
        cb([-0.05, -0.19, 0.315], [0.05, 0.19, 0.36], 0.01); cb([-0.03, -0.03, 0.34], [0.03, 0.03, 0.47], 0.004); cb([-0.11, -0.11, 0.45], [0.11, 0.11, 0.48], 0.008); }
}
// round air duct 2 m along X, d 0.47, centre at z 0, hung 0.36 above
module tr_duct() {
    P("red") xcyl([0, 0, 0], 0.235, 2.0, 18); P("paintSteel") for (x = [-0.97, 0.03]) xcyl([x, 0, 0], 0.255, 0.07, 18);
    P("suitDark") { cb([-0.54, -0.03, 0.2], [-0.46, 0.03, 0.36], 0.008); cb([0.28, -0.14, -0.262], [0.78, 0.14, -0.18], 0.02); }
    P("rubber") for (i = [0 : 3]) cb([0.33 + i * 0.11, -0.1, -0.27], [0.39 + i * 0.11, 0.1, -0.24], 0.004);
}
module tr_duct_end() { P("suitDark") xcyl([0, 0, 0], 0.27, 0.1, 18); P("gold") xcyl([0.03, 0, 0], 0.18, 0.1, 18); P("rubber") for (z = [-0.1, -0.02, 0.06]) cb([0.06, -0.15, z], [0.095, 0.15, z + 0.04], 0.004); }
// hero banner 0.9 x 0.97, hangs from its top edge (z 0) down
module tr_banner(i = 0) {
    P("metal") xcyl([0, 0, 0], 0.022, 1.0, 12);
    P(["heroEmber", "heroTide", "heroGrove", "heroSpark", "paintTeam"][i]) fp2(-0.008, 0.016) polygon([[-0.42, 0.01], [0.42, 0.01], [0.42, -0.8], [0, -0.95], [-0.42, -0.8]]);
    P("cream") for (s = [0, 1]) rotate(s * 180) { fp2(-0.014, 0.01) translate([0, -0.4]) scale(1.35) emblem_i(i);
        fp2(-0.013, 0.01) polygon([[-0.42, -0.68], [0, -0.83], [0.42, -0.68], [0.42, -0.74], [0, -0.89], [-0.42, -0.74]]); }
}
module tr_banner_ember() tr_banner(0);
module tr_banner_tide() tr_banner(1);
module tr_banner_grove() tr_banner(2);
module tr_banner_spark() tr_banner(3);
module tr_banner_team() tr_banner(4);
// bunting: 5.8 m along X, sagging 0.3
module tr_bunting() {
    L = 5.8; n = 14; function sag(x) = -0.3 * (1 - pow(2 * x / L, 2));
    P("cream") for (i = [0 : n - 1]) let(x0 = -L / 2 + i * L / n, x1 = x0 + L / n) hull() { translate([x0, 0, sag(x0)]) cube([0.01, 0.022, 0.022], center = true); translate([x1, 0, sag(x1)]) cube([0.01, 0.022, 0.022], center = true); }
    for (i = [0 : n - 1]) let(xm = -L / 2 + (i + 0.5) * L / n) P(["red", "gold", "paintSteel"][i % 3]) translate([xm, 0, sag(xm)]) fp2(-0.006, 0.012) polygon([[-0.16, 0.0], [0.16, 0.0], [0, -0.3]]);
}

// ============================ floor paint (no colliders) ============================

// lines round the sparring ring 9.2 x 7.4
module tr_floor_court() {
    P("gold") linear_extrude(0.006) { for (s = [-1, 1]) { translate([s * 4.6, 0]) square([0.09, 7.4], center = true); translate([0, s * 3.66]) square([9.2, 0.09], center = true); } }
    P("cream") linear_extrude(0.005) for (s = [-1, 1]) translate([s * 4.6, 0]) difference() { circle(1.1, $fn = 36); circle(1.02, $fn = 36); translate([s * 5, 0]) square([10, 10], center = true); }
}
// big team emblem, r 1.95
module tr_floor_emblem() {
    P("suitDark") linear_extrude(0.004) circle(1.95, $fn = 6);
    P("red") floor_emblem(1.85, 0.007);
    P("cream") linear_extrude(0.0055) difference() { circle(1.44, $fn = 6); circle(1.3, $fn = 6); }
}
// running lane 6 m x 1.1 with arrows
module tr_floor_lane() {
    P("cream") linear_extrude(0.005) { for (y = [-0.55, 0.55]) translate([0, y]) square([6, 0.06], center = true); for (x = [-2.9, 2.9]) translate([x, 0]) square([0.08, 1.1], center = true); }
    P("gold") linear_extrude(0.0055) for (i = [0 : 3]) translate([-1.8 + i * 1.1, 0]) polygon([[0, 0.28], [0.18, 0.28], [0.42, 0], [0.18, -0.28], [0, -0.28], [0.24, 0]]);
}
// free-weight area: checkered rubber tiles with a yellow edge 5.6 x 3.6
module tr_floor_tiles() {
    P("suitDark") linear_extrude(0.004) square([5.6, 3.6], center = true);
    P("rubber") linear_extrude(0.0055) for (i = [0 : 5], j = [0 : 3]) if ((i + j) % 2 == 0) translate([-2.25 + i * 0.9, -1.2 + j * 0.8]) square([0.86, 0.76], center = true);
    P("gold") linear_extrude(0.0065) difference() { square([5.6, 3.6], center = true); square([5.46, 3.46], center = true); }
}
