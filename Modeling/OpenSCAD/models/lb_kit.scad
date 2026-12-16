// lb_kit - laboratory decor. Each lb_<name>.scad includes this and calls one module (see gen_rooms.ps1).
// Helpers (T, cyl, tube, beam, board, poster, emblem_i ...) come from tr_kit; same modelling rules.
// Paint (LabPaint in Unity): suitDark = lab teal body, paintSteel = light mint plate, rubber = deep teal recess,
// gold = lab green, red = lab coral, metal = cool steel, hazardYellow, cream, screen, ledCyan / glowGreen (small lamps).
// Nothing here repeats a tidyable family (no loose crystals, batteries, microscopes, jars, flasks, tube racks,
// hazmat canisters): instruments are big, fixed machines, glassware is one connected distillation line.
include <tr_kit.scad>

module hexp(r, z0, z1) translate([0, 0, z0]) cylinder(r = r, h = z1 - z0, $fn = 6);
module hexs(r, z0, z1, k = 0.03) hull() for (t = [0, 30, 60, 90]) { p = k * (1 - cos(t)); q = k * (1 - sin(t)); hexp(r - p, z0 + q, z1 - q); }
module shell(r0, r1, z0, z1, n = 32) translate([0, 0, z0]) difference() { cylinder(r = r1, h = z1 - z0, $fn = n); translate([0, 0, -0.01]) cylinder(r = r0, h = z1 - z0 + 0.02, $fn = n); }
module six(o = 0) for (a = [0 : 60 : 300]) rotate(a + o) children();

// ============================ focal point ============================

// chunky folded leaf, l long, w wide, rising by `up` degrees, along +X
module leaf3(l, w, up) rotate([0, -up, 0]) for (s = [-1, 1]) hull() { cube([0.02, 0.012, 0.012]); translate([l * 0.5, s * w / 2, 0.05]) cube([0.02, 0.012, 0.014], center = true); translate([l * 0.5, 0, 0]) cube([0.02, 0.012, 0.014], center = true); translate([l, 0, 0.02]) cube(0.014, center = true); }
// growth reactor: hex base, glass tube with a suspended hex core, crown up to the ceiling (4.0). r 1.25
module lb_reactor() {
    P("rubber") hexs(1.16, 0, 0.1, 0.02);
    P("suitDark") { hexs(1.25, 0.08, 0.5, 0.05); hexs(0.98, 0.48, 0.7, 0.04); }
    P("paintSteel") { hexs(1.1, 0.48, 0.56, 0.02); hexs(0.9, 0.68, 0.76, 0.02); }
    a = 1.25 * cos(30);
    six(30) { P("paintSteel") rotate(-90) fplate(-0.4, 0.16, 0.4, 0.44, -a - 0.014, 0.05, 0.02); P("gold") rotate(-90) fplate(-0.3, 0.27, 0.06, 0.33, -a - 0.026, 0.03, 0.01);
        P("rubber") rotate(-90) for (i = [0 : 2]) fplate(0.14 + i * 0.07, 0.22, 0.18 + i * 0.07, 0.38, -a - 0.024, 0.03, 0.004); }
    // console on the front side
    P("suitDark") xprism(-0.42, 0.42) polygon([[-1.46, 0.02], [-1.5, 0.86], [-1.2, 1.06], [-1.0, 1.06], [-1.0, 0.02]]);
    P("screen") xprism(-0.32, 0.32) polygon([[-1.46, 0.9], [-1.25, 1.04], [-1.24, 1.025], [-1.45, 0.885]]);
    P("paintSteel") fplate(-0.34, 0.2, 0.34, 0.72, -1.494, 0.05, 0.02);
    P("red") for (x = [-0.2, 0.2]) ycyl([x, -1.5, 0.58], 0.05, 0.06, 18);
    P("gold") fplate(-0.2, 0.3, 0.2, 0.42, -1.505, 0.03, 0.01);
    // tube ends, glass, struts
    P("metal") { shell(0.64, 0.74, 0.74, 0.9, 36); shell(0.64, 0.74, 2.72, 2.88, 36); six() translate([0.72, 0, 0.74]) cylinder(r = 0.035, h = 2.14, $fn = 12); }
    P("glassClear") shell(0.62, 0.635, 0.76, 2.86, 40);
    P("ledCyan") { translate([0, 0, 0.76]) cylinder(r = 0.6, h = 0.03, $fn = 36); translate([0, 0, 2.83]) cylinder(r = 0.6, h = 0.03, $fn = 36); }
    // the specimen: a giant hero sprout in a planter ring (two hexagon guide rings, seed pod with a chevron leaf pair)
    P("gold") for (k = [0, 1]) translate([0, 0, 1.42 + k * 0.62]) rotate(k * 30) difference() { cylinder(r = 0.5, h = 0.06, $fn = 6); translate([0, 0, -0.01]) cylinder(r = 0.43, h = 0.1, $fn = 6); }
    P("metal") six(30) translate([0.4, -0.02, 0.9]) cube([0.04, 0.04, 1.2]);
    P("rubber") translate([0, 0, 0.78]) cylinder(r = 0.38, h = 0.2, $fn = 24);
    P("leafDark") { tube([0, 0, 0.95], [0.05, 0.02, 1.4], 0.06, 10); tube([0.05, 0.02, 1.4], [-0.02, 0, 1.9], 0.05, 10); for (a = [40, 200]) translate([0.03, 0.01, 1.35]) rotate(a) leaf3(0.34, 0.2, 40); }
    P("plant") for (a = [100, 220, 340]) translate([0, 0, 1.6]) rotate(a) leaf3(0.4, 0.26, 35);
    P("leafLight") { for (a = [20, 140, 260]) translate([-0.02, 0, 1.88]) rotate(a) leaf3(0.46, 0.28, 55); for (a = [70, 250]) translate([0, 0, 1.15]) rotate(a) leaf3(0.3, 0.2, 25); }
    P("red") translate([-0.02, 0, 2.0]) scale([1, 1, 1.25]) sphere(0.11, $fn = 18);
    P("cream") for (b = [[0.46, 0.1, 1.15, 0.05], [-0.3, 0.35, 1.5, 0.04], [0.1, -0.46, 1.65, 0.055], [-0.46, -0.1, 2.1, 0.045], [0.3, 0.38, 2.35, 0.06], [-0.2, -0.4, 2.5, 0.04]]) translate([b[0], b[1], b[2]]) sphere(b[3], $fn = 12);
    // crown
    P("suitDark") { hexs(0.9, 2.86, 3.14, 0.05); hexs(0.62, 3.12, 3.5, 0.04); }
    P("paintSteel") { hexs(0.8, 3.1, 3.18, 0.02); hexs(0.7, 3.46, 3.56, 0.02); }
    P("gold") six(30) rotate(-90) fplate(-0.26, 2.94, 0.26, 3.04, -0.9 * cos(30) - 0.014, 0.04, 0.012);
    P("metal") { cyl([0, 0, 3.54], 0.26, 0.46, 24); six() { tube([0.55, 0, 3.3], [0.8, 0, 3.62], 0.055); tube([0.8, 0, 3.62], [0.8, 0, 4.0], 0.055); } }
    P("rubber") { hexs(0.98, 3.95, 4.0, 0.005); }
}

// ============================ benches and machines ============================

// connected distillation line on a bench top: spheres, coils and a drip tube on a stand (one object, 1.2 wide)
module still() {
    P("metal") { cb([-0.62, -0.14, 0], [0.62, 0.14, 0.03], 0.008); for (x = [-0.5, 0.05, 0.5]) cyl([x, 0.08, 0.02], 0.016, 0.62, 12); for (p = [[-0.5, 0.3], [0.05, 0.42], [0.5, 0.2]]) cb([p[0] - 0.012, -0.03, p[1]], [p[0] + 0.012, 0.09, p[1] + 0.025], 0.004); }
    P("gold") translate([-0.5, -0.03, 0.24]) sphere(0.12, $fn = 18);
    P("red") translate([0.05, -0.03, 0.34]) sphere(0.1, $fn = 18);
    P("cream") { cb([0.38, -0.13, 0.03], [0.62, 0.07, 0.22], 0.03); cyl([-0.5, -0.03, 0.33], 0.035, 0.2, 12); cyl([0.05, -0.03, 0.41], 0.03, 0.16, 12); }
    P("paintSteel") { tube([-0.5, -0.03, 0.52], [0.02, -0.03, 0.56], 0.025, 10); tube([0.08, -0.03, 0.54], [0.5, -0.03, 0.4], 0.025, 10); tube([0.5, -0.03, 0.4], [0.5, -0.03, 0.22], 0.025, 10); for (i = [0 : 3]) translate([0.18 + i * 0.07, -0.03, 0.51 - i * 0.024]) rotate([0, 90, 10]) torus(0.045, 0.014, 14, 6); }
    P("rubber") { cb([-0.6, -0.13, 0.03], [-0.4, 0.07, 0.1], 0.012); }
}
// centrifuge: squat drum with a lid, 0.5 wide
module fuge() { P("paintSteel") cb([-0.26, -0.24, 0], [0.26, 0.24, 0.2], 0.04); P("suitDark") translate([0, 0, 0.19]) softcyl(0.22, 0.13, 0.05, 2, 24); P("metal") cyl([0, 0, 0.31], 0.06, 0.04, 6); P("screen") fplate(-0.2, 0.06, 0.02, 0.15, -0.25, 0.02, 0.004); P("red") ycyl([0.14, -0.25, 0.1], 0.04, 0.04, 14); }
// bench top analyser with a screen, 0.6 wide
module analyser() { P("paintSteel") cb([-0.3, -0.22, 0], [0.3, 0.22, 0.42], 0.04); P("rubber") fplate(-0.24, 0.08, 0.02, 0.34, -0.236, 0.03, 0.012); P("screen") fplate(-0.21, 0.16, -0.01, 0.31, -0.244, 0.02, 0.004); P("gold") for (i = [0 : 2]) ycyl([0.15, -0.23, 0.12 + i * 0.1], 0.035, 0.05, 6); P("suitDark") cb([-0.31, -0.23, 0.36], [0.31, 0.23, 0.46], 0.03); }
module monitor(w = 0.62) { P("suitDark") { cb([-0.13, -0.08, 0], [0.13, 0.08, 0.03], 0.01); cb([-0.03, 0.0, 0.02], [0.03, 0.05, 0.2], 0.008); cb([-w / 2, -0.04, 0.14], [w / 2, 0.02, 0.56], 0.02); } P("screen") fplate(-w / 2 + 0.04, 0.19, w / 2 - 0.04, 0.52, -0.048, 0.02, 0.004); P("gold") fplate(-0.04, 0.15, 0.04, 0.17, -0.046, 0.02, 0.004); }

// double-sided bench island 3.4 x 1.5 (deck 0.92, shelf spine to 1.75)
module lb_bench() {
    P("rubber") cb([-1.62, -0.62, 0], [1.62, 0.62, 0.1], 0.02);
    P("suitDark") cb([-1.66, -0.68, 0.08], [1.66, 0.68, 0.86], 0.03);
    P("paintSteel") { cb([-1.7, -0.75, 0.85], [1.7, 0.75, 0.92], 0.02); for (s = [0, 1]) rotate(s * 180) for (i = [0 : 3]) let(x = -1.6 + i * 0.8) { if (i % 2 == 0) for (k = [0 : 2]) fplate(x + 0.04, 0.16 + k * 0.23, x + 0.76, 0.36 + k * 0.23, -0.7, 0.04, 0.015); else fplate(x + 0.04, 0.16, x + 0.76, 0.82, -0.7, 0.04, 0.015); } }
    P("metal") for (s = [0, 1]) rotate(s * 180) for (i = [0 : 3]) let(x = -1.6 + i * 0.8) { if (i % 2 == 0) for (k = [0 : 2]) cb([x + 0.28, -0.735, 0.24 + k * 0.23], [x + 0.52, -0.69, 0.27 + k * 0.23], 0.008); else cb([x + 0.62, -0.735, 0.4], [x + 0.66, -0.69, 0.62], 0.008); }
    P("gold") for (s = [0, 1]) rotate(s * 180) fplate(-1.68, 0.862, 1.68, 0.9, -0.762, 0.03, 0.008);
    for (s = [-1, 1]) rotate(s * 90) { P("paintSteel") fplate(-0.58, 0.16, 0.58, 0.8, -1.68, 0.04, 0.02); P("gold") fplate(-0.5, 0.2, 0.5, 0.3, -1.695, 0.03, 0.01); P("rubber") for (k = [0 : 2]) fplate(-0.4, 0.42 + k * 0.11, 0.05, 0.47 + k * 0.11, -1.69, 0.02, 0.006); P("red") fp2(-1.7, 0.03) translate([0.32, 0.55]) scale(0.8) e_team(); }
    // spine shelf
    P("suitDark") { for (x = [-1.5, 0, 1.5]) cb([x - 0.04, -0.05, 0.9], [x + 0.04, 0.05, 1.74], 0.012); }
    P("paintSteel") { cb([-1.6, -0.22, 1.36], [1.6, 0.22, 1.4], 0.01); cb([-1.6, -0.22, 1.72], [1.6, 0.22, 1.76], 0.01); }
    P("rubber") cb([-1.46, -0.02, 1.0], [1.46, 0.02, 1.3], 0.004);
    // boxes and binders on the shelf (blocky, fixed)
    P("red") for (x = [-1.4, 0.2, 0.9]) cb([x, -0.16, 1.4], [x + 0.28, 0.16, 1.58], 0.015);
    P("gold") for (x = [-1.05, 0.55]) cb([x, -0.16, 1.4], [x + 0.2, 0.16, 1.64], 0.015);
    P("cream") { for (i = [0 : 4]) cb([-0.75 + i * 0.09, -0.15, 1.4], [-0.68 + i * 0.09, 0.15, 1.66], 0.006); cb([1.25, -0.15, 1.4], [1.5, 0.15, 1.53], 0.012); }
    P("suitDark") { cb([-1.3, -0.17, 1.76], [-0.7, 0.17, 1.98], 0.02); cb([0.5, -0.17, 1.76], [1.0, 0.17, 1.9], 0.02); }
    P("gold") cb([-1.31, -0.1, 1.83], [-0.69, 0.1, 1.89], 0.006);
    // instruments
    translate([-1.0, -0.46, 0.92]) still();
    translate([0.3, -0.46, 0.92]) fuge();
    translate([1.1, -0.44, 0.92]) analyser();
    translate([1.05, 0.46, 0.92]) rotate(180) monitor(0.7);
    translate([0.1, 0.46, 0.92]) rotate(180) still();
    translate([-1.05, 0.45, 0.92]) rotate(180) analyser();
    P("cream") { cb([0.62, 0.36, 0.92], [0.94, 0.6, 0.93], 0.003); cb([-0.58, 0.4, 0.92], [-0.34, 0.66, 0.935], 0.003); }
}
// single-sided low bench for the glass side 2.4 x 1.25 x 0.75 (stays under the view)
module lb_lowbench() {
    P("rubber") cb([-1.14, -0.3, 0], [1.14, 0.34, 0.1], 0.02);
    P("suitDark") cb([-1.18, -0.34, 0.08], [1.18, 0.36, 0.8], 0.03);
    P("paintSteel") { cb([-1.2, -0.38, 0.79], [1.2, 0.38, 0.86], 0.02); for (i = [0 : 2]) fplate(-1.12 + i * 0.76, 0.16, -0.4 + i * 0.76, 0.76, -0.36, 0.04, 0.015); }
    P("metal") for (i = [0 : 2]) cb([-0.88 + i * 0.76, -0.395, 0.62], [-0.64 + i * 0.76, -0.35, 0.65], 0.008);
    P("gold") fplate(-1.18, 0.805, 1.18, 0.84, -0.39, 0.03, 0.008);
    translate([-0.7, -0.06, 0.86]) analyser(); translate([0.05, -0.05, 0.86]) fuge(); translate([0.75, -0.05, 0.86]) monitor(0.6);
}
// fume hood 1.6 x 2.6 x 0.85 (front -Y, back y = +0.42), duct stub on top to 4.0
module lb_hood() {
    P("rubber") cb([-0.76, -0.36, 0], [0.76, 0.42, 0.1], 0.02);
    P("suitDark") { cb([-0.8, -0.42, 0.08], [0.8, 0.42, 0.84], 0.03); for (x = [-0.74, 0.74]) cb([x - 0.06, -0.4, 0.82], [x + 0.06, 0.42, 2.2], 0.02); cb([-0.8, 0.3, 0.82], [0.8, 0.42, 2.2], 0.02); cb([-0.8, -0.42, 2.02], [0.8, 0.42, 2.34], 0.04); hull() { translate([0, 0.05, 2.33]) cube([1.3, 0.6, 0.02], center = true); translate([0, 0.12, 2.75]) cube([0.5, 0.4, 0.02], center = true); } }
    P("paintSteel") { cb([-0.82, -0.44, 0.83], [0.82, 0.42, 0.9], 0.02); for (x = [-0.76, 0.02]) fplate(x, 0.16, x + 0.74, 0.78, -0.44, 0.05, 0.02); fplate(-0.66, 0.94, 0.66, 1.98, 0.286, 0.03, 0.01); cb([-0.66, -0.36, 1.62], [0.66, -0.31, 1.7], 0.01); }
    P("metal") { for (x = [-0.1, 0.06]) cb([x, -0.475, 0.5], [x + 0.04, -0.43, 0.7], 0.008); translate([0, 0.12, 2.74]) cylinder(r = 0.19, h = 1.26, $fn = 20); cb([-0.6, -0.39, 1.56], [0.6, -0.34, 1.63], 0.01); }
    P("gold") { translate([0, 0.12, 3.1]) cylinder(r = 0.215, h = 0.06, $fn = 20); translate([0, 0.12, 3.7]) cylinder(r = 0.215, h = 0.06, $fn = 20); fplate(-0.72, 2.08, 0.72, 2.28, -0.435, 0.03, 0.012); }
    P("rubber") T("FUME HOOD", 0.12, 0, 2.18, -0.447, 0.02);
    P("glassClear") cb([-0.67, -0.355, 1.68], [0.67, -0.335, 2.02], 0.002);
    translate([-0.1, 0.0, 0.9]) scale(0.85) still();
    P("red") ycyl([0.72, -0.41, 1.3], 0.035, 0.04, 14);
    P("ledWhite") cb([-0.55, -0.1, 2.0], [0.55, 0.05, 2.018], 0.002);
}
// server bank, run end 1.7 wide x 2.15 x 0.75 (front -Y, back y = +0.375): three racks
module lb_server() {
    P("rubber") cb([-0.83, -0.3, 0], [0.83, 0.36, 0.1], 0.02);
    P("suitDark") { for (i = [-1 : 1]) cb([i * 0.565 - 0.28, -0.3, 0.08], [i * 0.565 + 0.28, 0.375, 2.08], 0.025); cb([-0.85, -0.2, 2.06], [0.85, 0.3, 2.15], 0.025); }
    P("rubber") for (i = [-1 : 1]) fplate(i * 0.565 - 0.235, 0.18, i * 0.565 + 0.235, 2.0, -0.312, 0.03, 0.01);
    for (i = [-1 : 1], k = [0 : 6]) let(x = i * 0.565, z = 0.22 + k * 0.25) {
        P((i + k + 8) % 4 == 3 ? "gold" : "paintSteel") fplate(x - 0.21, z, x + 0.21, z + 0.2, -0.33, 0.03, 0.01);
        P("rubber") for (j = [0 : 3]) fplate(x - 0.02 + j * 0.05, z + 0.05, x + 0.005 + j * 0.05, z + 0.15, -0.338, 0.02, 0.003);
        P((i + 2 * k) % 3 == 0 ? "ledCyan" : "glowGreen") for (j = [0 : 1]) ycyl([x - 0.16 + j * 0.06, -0.332, z + 0.1], 0.018, 0.02, 12);
    }
    P("metal") for (i = [-1 : 1]) cb([i * 0.565 + 0.2, -0.36, 0.95], [i * 0.565 + 0.235, -0.31, 1.25], 0.008);
    P("red") cb([-0.85, -0.24, 2.09], [0.85, -0.18, 2.13], 0.008);
    P("metal") for (x = [-0.6, -0.45, 0.4]) cyl([x, 0.1, 2.1], 0.04, 1.9, 12);
}
// cryo tanks, run end 0.95 wide x 1.9 x 0.6: two ribbed vessels on a skid, gauges
module lb_cryo() {
    P("rubber") cb([-0.47, -0.28, 0], [0.47, 0.28, 0.12], 0.03);
    for (s = [-1, 1]) translate([s * 0.225, 0.02, 0]) { P("paintSteel") translate([0, 0, 0.1]) softcyl(0.21, 1.5, 0.12, 3, 24); P("suitDark") for (z = [0.35, 0.85, 1.3]) cyl([0, 0, z], 0.22, 0.08, 24); P("metal") { cyl([0, 0, 1.58], 0.06, 0.14, 12); cyl([0, 0, 1.7], 0.1, 0.03, 12); tube([0, 0, 1.68], [s * 0.0, 0.14, 1.85], 0.03, 10); }
        P("red") cyl([0, 0, 1.73], 0.09, 0.03, 6); P("gold") ycyl([0, -0.215, 0.65], 0.1, 0.05, 24); P("cream") ycyl([0, -0.225, 0.65], 0.08, 0.05, 24); P("red") translate([0, -0.255, 0.65]) rotate([0, s * 40, 0]) translate([-0.01, 0, -0.01]) cube([0.02, 0.012, 0.07]); }
    P("metal") tube([-0.225, 0.16, 1.85], [0.225, 0.16, 1.85], 0.035, 10);
    P("gold") fplate(-0.4, 0.02, 0.4, 0.1, -0.295, 0.03, 0.01);
}
// sample fridge 1.2 x 2.0 x 0.65 with a glass door; inside only neutral trays
module lb_fridge() {
    P("rubber") cb([-0.56, -0.25, 0], [0.56, 0.32, 0.1], 0.02);
    P("paintSteel") { difference() { cb([-0.6, -0.3, 0.08], [0.6, 0.325, 2.0], 0.04); boxab([-0.5, -0.4, 0.5], [0.5, 0.22, 1.76]); } }
    P("rubber") fplate(-0.5, 0.5, 0.5, 1.76, 0.2, 0.03, 0.004);
    P("suitDark") { frame4(-0.56, 0.44, 0.56, 1.82, -0.33, 0.05, 0.07); fplate(-0.5, 0.16, 0.5, 0.38, -0.32, 0.04, 0.015); }
    P("metal") { for (z = [0.78, 1.1, 1.42]) cb([-0.5, -0.22, z], [0.5, 0.2, z + 0.025], 0.004); cb([0.44, -0.39, 0.95], [0.49, -0.32, 1.35], 0.01); }
    P("cream") for (z = [0.805, 1.125], i = [0 : 2]) cb([-0.45 + i * 0.31, -0.15, z], [-0.2 + i * 0.31, 0.15, z + 0.12], 0.012);
    P("gold") for (i = [0 : 2]) cb([-0.45 + i * 0.31, -0.15, 1.445], [-0.2 + i * 0.31, 0.15, 1.58], 0.012);
    P("red") for (i = [0 : 1]) cb([-0.4 + i * 0.42, -0.15, 0.5], [-0.05 + i * 0.42, 0.15, 0.68], 0.012);
    for (s = [-1, 1]) { P("suitDark") cb([s * 0.6 - 0.008, -0.2, 0.3], [s * 0.6 + 0.008, 0.24, 1.0], 0.003); P("gold") cb([s * 0.6 - 0.014, -0.22, 1.5], [s * 0.6 + 0.014, 0.26, 1.62], 0.003); P("rubber") for (k = [0 : 3]) cb([s * 0.6 - 0.016, -0.12, 0.42 + k * 0.13], [s * 0.6 + 0.016, 0.16, 0.48 + k * 0.13], 0.003); }
    P("suitDark") cb([-0.5, 0.31, 0.3], [0.5, 0.336, 1.85], 0.006); P("rubber") for (k = [0 : 5]) cb([-0.4, 0.32, 0.45 + k * 0.1], [0.4, 0.345, 0.5 + k * 0.1], 0.004); P("gold") cb([-0.5, 0.32, 1.45], [0.5, 0.344, 1.55], 0.004);
    P("glassClear") cb([-0.5, -0.31, 0.5], [0.5, -0.295, 1.76], 0.002);
    P("ledWhite") cb([-0.46, -0.2, 1.74], [0.46, -0.12, 1.755], 0.002);
    P("gold") fplate(-0.34, 1.85, 0.34, 1.96, -0.318, 0.04, 0.01); P("rubber") T("KEEP COLD", 0.075, 0, 1.905, -0.326, 0.02);
}
// robot work cell: hazard-edged round base, chunky arm bending over a small print table  2.0 x 1.9 x 2.0
module lb_robot() {
    P("rubber") cyl([0, 0, 0], 1.0, 0.04, 36);
    P("hazardYellow") translate([0, 0, 0.04]) linear_extrude(0.012) for (a = [0 : 20 : 340]) rotate(a) polygon([[0.86 * cos(-5), 0.86 * sin(-5)], [0.98 * cos(0), 0.98 * sin(0)], [0.98 * cos(10), 0.98 * sin(10)], [0.86 * cos(5), 0.86 * sin(5)]]);
    P("suitDark") { translate([0, 0.35, 0.04]) softcyl(0.36, 0.26, 0.05, 3, 30); translate([0, 0.35, 0.28]) cyl([0, 0, 0], 0.25, 0.22, 24); }
    P("gold") { translate([0, 0.35, 0.48]) cyl([0, 0, 0], 0.29, 0.1, 24); xcyl([0, 0.4, 0.76], 0.2, 0.46, 18); }
    P("paintSteel") { hull() { xcyl([0, 0.4, 0.76], 0.16, 0.3, 18); xcyl([0, 0.25, 1.6], 0.13, 0.26, 18); } cb([-0.2, 0.2, 0.56], [0.2, 0.55, 0.74], 0.05); hull() { xcyl([0, 0.25, 1.6], 0.11, 0.24, 18); xcyl([0, -0.45, 1.38], 0.08, 0.2, 18); } }
    P("suitDark") { xcyl([0, 0.25, 1.6], 0.17, 0.36, 18); xcyl([0, -0.45, 1.38], 0.12, 0.28, 18); cyl([0, -0.5, 1.12], 0.06, 0.2, 18); cb([-0.15, -0.57, 1.06], [0.15, -0.43, 1.14], 0.02); }
    P("metal") { for (s = [-1, 1]) { cb([s * 0.1 - 0.025, -0.54, 0.9], [s * 0.1 + 0.025, -0.46, 1.08], 0.01); xcyl([s * 0.24, 0.25, 1.6], 0.07, 0.02, 6); xcyl([s * 0.24, 0.4, 0.76], 0.08, 0.02, 6); } }
    P("rubber") { tube([0.24, 0.5, 0.6], [0.28, 0.55, 1.2], 0.035, 10); tube([0.28, 0.55, 1.2], [0.2, 0.3, 1.66], 0.035, 10); }
    P("red") { hexplate_block(); }
    // print table
    P("suitDark") { cb([-0.4, -0.8, 0.04], [0.4, -0.2, 0.6], 0.04); }
    P("paintSteel") cb([-0.46, -0.86, 0.59], [0.46, -0.14, 0.66], 0.02);
    P("screen") fplate(-0.2, 0.36, 0.12, 0.52, -0.815, 0.03, 0.004);
    P("gold") fplate(-0.34, 0.12, 0.34, 0.24, -0.82, 0.04, 0.012);
}
module hexplate_block() translate([0, -0.5, 0.66]) { cylinder(r = 0.2, h = 0.1, $fn = 6); translate([0, 0, 0.1]) cylinder(r = 0.13, h = 0.16, $fn = 6); }
// 3D printer on a stand 1.0 x 1.85 x 0.8
module lb_printer() {
    P("rubber") cb([-0.44, -0.34, 0], [0.44, 0.34, 0.1], 0.02);
    P("suitDark") { cb([-0.48, -0.38, 0.08], [0.48, 0.38, 0.8], 0.03); for (x = [-0.42, 0.42], y = [-0.32, 0.32]) cb([x - 0.05, y - 0.05, 0.8], [x + 0.05, y + 0.05, 1.75], 0.012); cb([-0.48, -0.38, 1.68], [0.48, 0.38, 1.86], 0.04); }
    P("paintSteel") { fplate(-0.4, 0.16, 0.4, 0.5, -0.4, 0.04, 0.02); cb([-0.34, -0.28, 0.84], [0.34, 0.28, 0.9], 0.015); cb([-0.3, 0.3, 0.9], [0.3, 0.33, 1.66], 0.006); }
    P("screen") fplate(-0.3, 0.56, 0.0, 0.72, -0.395, 0.03, 0.004);
    P("red") ycyl([0.2, -0.39, 0.64], 0.07, 0.06, 18);
    P("metal") { xcyl([0, 0, 1.42], 0.025, 0.8, 12); xcyl([0, 0.1, 1.42], 0.025, 0.8, 12); }
    P("gold") { cb([-0.02, -0.1, 1.28], [0.2, 0.16, 1.52], 0.02); translate([0.09, 0.03, 1.2]) cylinder(r1 = 0.015, r2 = 0.05, h = 0.09, $fn = 12); }
    // the half-printed dog bowl / hex bust
    P("hazardYellow") translate([0.02, 0, 0.9]) { cylinder(r = 0.2, h = 0.06, $fn = 6); translate([0, 0, 0.05]) cylinder(r1 = 0.17, r2 = 0.1, h = 0.2, $fn = 6); }
    P("gold") fplate(-0.36, 1.71, 0.36, 1.83, -0.392, 0.03, 0.01); P("rubber") T("MAKE-O-MATIC", 0.075, 0, 1.77, -0.4, 0.02);
    P("red") for (x = [-0.2, 0.2]) ycyl([x, 0.15, 2.0], 0.16, 0.12, 18); P("rubber") for (x = [-0.2, 0.2]) ycyl([x, 0.15, 2.0], 0.07, 0.16, 12); P("suitDark") cb([-0.42, 0.1, 1.84], [0.42, 0.2, 1.92], 0.01);
}
// hydroponics planter 1.8 x 1.15 x 0.6 (low: the view stays open)
module lb_hydro() {
    P("rubber") cb([-0.84, -0.24, 0], [0.84, 0.24, 0.1], 0.02);
    P("suitDark") cb([-0.88, -0.28, 0.08], [0.88, 0.28, 0.5], 0.03);
    P("paintSteel") { cb([-0.9, -0.3, 0.49], [0.9, 0.3, 0.6], 0.025); for (i = [0 : 2]) fplate(-0.82 + i * 0.56, 0.15, -0.3 + i * 0.56, 0.44, -0.3, 0.04, 0.015); }
    P("gold") fplate(-0.86, 0.53, 0.86, 0.57, -0.312, 0.03, 0.008);
    P("rubber") cb([-0.82, -0.22, 0.58], [0.82, 0.22, 0.615], 0.004);
    for (i = [0 : 3]) translate([-0.63 + i * 0.42, (i % 2) * 0.1 - 0.05, 0.6]) {
        P(i % 2 == 0 ? "leafLight" : "plant") for (k = [0 : 4]) rotate(k * 72 + i * 25) rotate([0, 35 + (k % 2) * 12, 0]) scale([0.5, 1, 1]) cylinder(r1 = 0.04, r2 = 0.001, h = 0.1, $fn = 6);
        P(i % 2 == 0 ? "leafLight" : "plant") for (k = [0 : 5]) rotate(k * 60 + i * 25) rotate([0, 30 + (k % 2) * 22, 0]) hull() { translate([-0.006, -0.02, 0]) cube([0.012, 0.04, 0.02]); translate([-0.008, -0.085, 0.2]) cube([0.016, 0.17, 0.04]); translate([-0.004, -0.004, 0.42 - (k % 2) * 0.08]) cube(0.01); }
        P("leafDark") for (k = [0 : 2]) rotate(k * 120 + 40 + i * 25) rotate([0, 8, 0]) hull() { translate([-0.006, -0.02, 0]) cube([0.012, 0.04, 0.02]); translate([-0.008, -0.07, 0.28]) cube([0.016, 0.14, 0.04]); translate([-0.004, -0.004, 0.52]) cube(0.01); }
    }
    P("metal") { tube([-0.86, 0.2, 0.55], [-0.86, 0.2, 0.75], 0.03, 10); tube([-0.86, 0.2, 0.75], [0.86, 0.2, 0.75], 0.03, 10); tube([0.86, 0.2, 0.75], [0.86, 0.2, 0.55], 0.03, 10); }
}
// double helix sculpture on a hex plinth 0.8 x 2.2
module lb_helix() {
    P("suitDark") hexs(0.4, 0, 0.5, 0.04); P("paintSteel") hexs(0.34, 0.48, 0.56, 0.02); P("gold") six(30) rotate(-90) fplate(-0.12, 0.14, 0.12, 0.36, -0.4 * cos(30) - 0.014, 0.04, 0.02);
    n = 18; function hp(i, s) = [0.24 * cos(i * 30 + s * 180), 0.24 * sin(i * 30 + s * 180), 0.62 + i * 0.085];
    P("metal") cyl([0, 0, 0.55], 0.03, 1.62, 12);
    for (s = [0, 1]) P(s == 0 ? "gold" : "red") for (i = [0 : n - 2]) tube(hp(i, s), hp(i + 1, s), 0.05, 10);
    P("cream") for (i = [0 : 2 : n - 1]) tube(hp(i, 0), hp(i, 1), 0.024, 8);
}
// rolling whiteboard 2.2 x 1.95 x 0.6 with cartoon formulas
module lb_whiteboard() {
    P("metal") { for (x = [-1.05, 1.05]) { cb([x - 0.035, -0.035, 0.08], [x + 0.035, 0.035, 1.95], 0.01); cb([x - 0.04, -0.3, 0.06], [x + 0.04, 0.3, 0.12], 0.015); } cb([-1.05, -0.02, 0.34], [1.05, 0.02, 0.39], 0.008); }
    P("rubber") for (x = [-1.05, 1.05], y = [-0.26, 0.26]) xcyl([x, y, 0.045], 0.045, 0.05, 14);
    P("suitDark") cb([-1.1, -0.045, 0.72], [1.1, 0.045, 1.95], 0.015);
    P("cream") for (s = [0, 1]) rotate(s * 180) fplate(-1.04, 0.78, 1.04, 1.89, -0.052, 0.03, 0.004);
    P("suitDark") { T("CAPE + WIND = WOOSH!", 0.15, 0, 1.75, -0.06, 0.02); T("2 x NAP = POWER", 0.12, -0.35, 1.06, -0.06, 0.02); rotate(180) T("DO NOT LICK SCIENCE", 0.16, 0, 1.62, -0.06, 0.02); }
    P("red") { fp2(-0.06, 0.02) translate([-0.6, 1.4]) scale(1.3) difference() { circle(0.16, $fn = 6); circle(0.13, $fn = 6); } T("?!", 0.2, 0.75, 1.1, -0.06, 0.02); }
    P("gold") { fp2(-0.06, 0.02) { translate([0.2, 1.4]) scale(1.2) e_bolt(); translate([0.7, 1.4]) scale(1.1) e_leaf(); translate([-0.22, 1.4]) { square([0.22, 0.035], center = true); square([0.035, 0.22], center = true); } } rotate(180) fp2(-0.06, 0.02) translate([0, 1.15]) scale(1.4) e_team(); }
    P("metal") cb([-0.8, -0.13, 0.72], [0.8, -0.04, 0.75], 0.006); P("red") cb([-0.5, -0.1, 0.75], [-0.36, -0.07, 0.775], 0.004); P("gold") cb([-0.3, -0.1, 0.75], [-0.16, -0.07, 0.775], 0.004);
}
module lb_stool() { P("gold") translate([0, 0, 0.58]) softcyl(0.19, 0.08, 0.03, 2, 24); P("metal") { cyl([0, 0, 0.1], 0.035, 0.49, 12); translate([0, 0, 0.25]) torus(0.16, 0.018, 24, 8); for (a = [0 : 72 : 288]) rotate(a) cb([0, -0.025, 0.05], [0.25, 0.025, 0.1], 0.01); } P("rubber") for (a = [0 : 72 : 288]) rotate(a) translate([0.24, 0, 0.035]) sphere(0.035, $fn = 12); }
module lb_cart() {
    P("metal") { for (x = [-0.4, 0.4], y = [-0.24, 0.24]) cb([x - 0.02, y - 0.02, 0.1], [x + 0.02, y + 0.02, 0.92], 0.006); tube([-0.48, -0.24, 0.98], [-0.48, 0.24, 0.98], 0.025, 10); for (y = [-0.24, 0.24]) tube([-0.4, y, 0.88], [-0.48, y, 0.98], 0.025, 10); }
    P("paintSteel") for (z = [0.22, 0.54, 0.86]) cb([-0.45, -0.28, z], [0.45, 0.28, z + 0.045], 0.012);
    P("rubber") for (x = [-0.4, 0.4], y = [-0.24, 0.24]) ycyl([x, y, 0.06], 0.06, 0.04, 16);
    P("red") cb([-0.36, -0.2, 0.585], [0.0, 0.2, 0.75], 0.02); P("gold") cb([0.06, -0.2, 0.265], [0.38, 0.2, 0.42], 0.02); P("suitDark") cb([-0.36, -0.2, 0.265], [-0.02, 0.2, 0.36], 0.02);
    translate([0.1, 0, 0.905]) rotate(0) scale(0.8) fuge();
}
// eye-wash station on the wall 0.6 x 1.9 (back y 0)
module lb_eyewash() {
    P("gold") cb([-0.3, -0.06, 0.9], [0.3, 0, 1.9], 0.02); P("cream") { fplate(-0.25, 1.4, 0.25, 1.85, -0.072, 0.03, 0.01); }
    P("gold") { fp2(-0.084, 0.02) translate([0, 1.68]) { difference() { scale([1, 0.6]) circle(0.17, $fn = 20); scale([1, 0.6]) circle(0.13, $fn = 20); } circle(0.05, $fn = 14); } T("EYE WASH", 0.07, 0, 1.48, -0.08, 0.02); }
    P("metal") { cyl([0, -0.28, 0], 0.04, 0.9, 12); cb([-0.14, -0.36, 0], [0.14, -0.1, 0.04], 0.01); tube([0, -0.05, 0.98], [0, -0.28, 0.98], 0.03, 10); }
    P("paintSteel") translate([0, -0.28, 0.88]) cylinder(r1 = 0.1, r2 = 0.24, h = 0.12, $fn = 24); P("red") { cb([0.14, -0.38, 1.0], [0.24, -0.28, 1.02], 0.004); for (s = [-1, 1]) cyl([s * 0.08, -0.28, 1.0], 0.03, 0.05, 12); }
}
module lb_bin() { P("red") { translate([0, 0, 0.02]) softcyl(0.22, 0.58, 0.03, 2, 24); } P("suitDark") { translate([0, 0, 0.58]) softcyl(0.235, 0.1, 0.04, 2, 24); cyl([0, 0, 0], 0.2, 0.04, 24); } P("rubber") { cyl([0, 0, 0.28], 0.225, 0.14, 24); cb([-0.1, -0.27, 0.0], [0.1, -0.16, 0.05], 0.01); } P("cream") T("TOSS", 0.09, 0, 0.35, -0.236, 0.03); }
// ============================ walls ============================

// periodic chart of the heroes 4.2 x 1.5
module lb_periodic() {
    W = 4.2; H = 1.5; board(W, H, "suitDark", "cream", 0.06);
    P("suitDark") T("THE PERIODIC TABLE OF HEROES", 0.16, 0, H - 0.2, -0.094, 0.03);
    c = ["heroEmber", "heroTide", "heroGrove", "heroSpark", "paintTeam"];
    sym = [["Fl", "Wa", "Le", "Zp", "He"], ["Hm", "Sp", "Vi", "Bz", "Cv"], ["As", "Ic", "Ro", "Pw", "Go"]];
    for (r = [0 : 2], i = [0 : 10]) if (!(r == 0 && i > 1 && i < 9) && !(r == 1 && i > 3 && i < 7)) let(x = -1.8 + i * 0.36, z = 0.88 - r * 0.32, k = (i + r * 2) % 5) {
        P(c[k]) fplate(x - 0.16, z - 0.14, x + 0.16, z + 0.14, -0.1, 0.03, 0.01);
        P("cream") if ((i + r) % 3 == 0) fp2(-0.114, 0.02) translate([x, z]) scale(0.55) emblem_i(k); else T(sym[r][k], 0.13, x, z, -0.114, 0.02);
    }
    P("suitDark") fp2(-0.094, 0.03) { translate([-0.05, 0.9]) scale(1.1) difference() { circle(0.17, $fn = 6); circle(0.13, $fn = 6); } }
    P("red") fp2(-0.094, 0.03) translate([-0.05, 0.9]) scale(0.7) polygon([[0, 0.09], [0.09, -0.01], [0.09, -0.08], [0, 0.015], [-0.09, -0.08], [-0.09, -0.01]]);
}
// monitor wall 4.4 x 1.4: five screens on a steel frame
module lb_monitors() {
    P("suitDark") { for (x = [-2.1, 0, 2.1]) cb([x - 0.06, -0.06, 0], [x + 0.06, 0, 1.4], 0.015); for (z = [0.2, 1.12]) cb([-2.2, -0.05, z], [2.2, 0, z + 0.1], 0.012);
        for (m = [[-1.62, 0.1, 1.1, 0.62], [-1.62, 0.76, 1.1, 0.54], [0, 0.06, 1.95, 1.28], [1.62, 0.1, 1.1, 0.54], [1.62, 0.68, 1.1, 0.64]]) cb([m[0] - m[2] / 2, -0.13, m[1]], [m[0] + m[2] / 2, -0.03, m[1] + m[3]], 0.025); }
    P("rubber") for (m = [[-1.62, 0.1, 1.1, 0.62], [-1.62, 0.76, 1.1, 0.54], [0, 0.06, 1.95, 1.28], [1.62, 0.1, 1.1, 0.54], [1.62, 0.68, 1.1, 0.64]]) fplate(m[0] - m[2] / 2 + 0.05, m[1] + 0.05, m[0] + m[2] / 2 - 0.05, m[1] + m[3] - 0.05, -0.138, 0.03, 0.006);
    // painted displays: hex map, bars, wave, gauge, dog
    P("gold") { for (i = [0 : 5]) fplate(-2.02 + i * 0.15, 0.2, -1.92 + i * 0.15, 0.3 + [0.1, 0.22, 0.15, 0.3, 0.2, 0.34][i], -0.146, 0.02, 0.004); fp2(-0.146, 0.02) translate([0, 0.72]) difference() { circle(0.52, $fn = 6); circle(0.45, $fn = 6); } fp2(-0.146, 0.02) for (i = [0 : 9]) translate([1.17 + i * 0.1, 0.36 + 0.12 * sin(i * 70)]) circle(0.035, $fn = 10); }
    P("ledCyan") { fp2(-0.146, 0.02) translate([0, 0.7]) scale(3.2) polygon([[0, 0.09], [0.09, -0.01], [0.09, -0.08], [0, 0.015], [-0.09, -0.08], [-0.09, -0.01]]); fp2(-0.146, 0.02) for (i = [0 : 7]) translate([-2.03 + i * 0.115, 1.03 + 0.1 * sin(i * 80)]) square([0.1, 0.03], center = true); }
    P("red") { T("ALL CALM", 0.15, 1.62, 1.0, -0.146, 0.02); for (x = [-0.82, 0.82]) fp2(-0.146, 0.02) translate([x, 0.2]) circle(0.05, $fn = 12); }
    P("paintSteel") { T("CITY WATCH", 0.1, 0, 0.17, -0.146, 0.02); }
}
module lb_sign_safety() { board(2.4, 0.62, "suitDark", "hazardYellow", 0.05); P("suitDark") { T("GOGGLES ON, HERO!", 0.22, 0, 0.31, -0.094, 0.03); } }
module lb_sign_lab() { board(2.9, 0.7, "suitDark", "gold", 0.05); P("cream") T("LABORATORY", 0.32, 0.1, 0.35, -0.094, 0.03); P("suitDark") fp2(-0.094, 0.03) translate([-1.15, 0.35]) e_team(); }
module lb_poster_a() { poster(0.95, 1.2, "gold"); P("cream") { fp2(-0.056, 0.02) translate([0, 0.72]) polygon([[-0.07, 0.28], [0.07, 0.28], [0.07, 0.08], [0.26, -0.26], [-0.26, -0.26], [-0.07, 0.08]]); T("SCIENCE!", 0.17, 0, 0.2, -0.056, 0.02); } P("red") fp2(-0.066, 0.02) translate([0, 0.72]) polygon([[-0.13, -0.03], [0.13, -0.03], [0.24, -0.23], [-0.24, -0.23]]); P("suitDark") T("IT GOES BLOOP", 0.085, 0, 0.36, -0.056, 0.02); }
module lb_clock() tr_clock();
// wall pipes 2 m along X: three runs with valves and clamps (back y 0), z 0..0.5
module lb_wallpipe() {
    P("gold") xcyl([0, -0.1, 0.4], 0.055, 2.0, 12); P("paintSteel") xcyl([0, -0.1, 0.22], 0.075, 2.0, 14); P("red") xcyl([0, -0.1, 0.06], 0.045, 2.0, 12);
    P("suitDark") for (x = [-0.6, 0.6]) cb([x - 0.05, -0.2, 0], [x + 0.05, 0, 0.48], 0.016);
    P("metal") { for (x = [-0.95, 0.05]) xcyl([x, -0.1, 0.22], 0.095, 0.07, 14); ycyl([0.28, -0.2, 0.22], 0.03, 0.12, 12); }
    P("red") translate([0.28, -0.27, 0.22]) rotate([90, 0, 0]) torus(0.085, 0.02, 20, 8);
}

// ============================ ceiling ============================

// round duct 2 m along X d 0.5, centre z 0, hung 0.36 above
module lb_duct() {
    P("paintSteel") xcyl([0, 0, 0], 0.235, 2.0, 18); P("gold") for (x = [-0.97, 0.03]) xcyl([x, 0, 0], 0.255, 0.07, 18);
    P("suitDark") { cb([-0.54, -0.03, 0.2], [-0.46, 0.03, 0.36], 0.008); cb([0.28, -0.14, -0.262], [0.78, 0.14, -0.18], 0.02); }
    P("rubber") for (i = [0 : 3]) cb([0.33 + i * 0.11, -0.1, -0.27], [0.39 + i * 0.11, 0.1, -0.24], 0.004);
}
module lb_duct_end() { P("suitDark") xcyl([0, 0, 0], 0.27, 0.1, 18); P("gold") xcyl([0.03, 0, 0], 0.18, 0.1, 18); }
// ladder cable tray 2 m along X, 0.44 wide, with three cables; z 0..0.5 (ceiling hanger)
module lb_tray() {
    P("suitDark") { for (y = [-0.2, 0.2]) cb([-1, y - 0.02, 0], [1, y + 0.02, 0.1], 0.006); for (x = [-0.8 : 0.4 : 0.8]) cb([x - 0.025, -0.2, 0.005], [x + 0.025, 0.2, 0.035], 0.004); for (y = [-0.2, 0.2]) cb([-0.02, y - 0.015, 0.08], [0.02, y + 0.015, 0.5], 0.004); cb([-0.06, -0.24, 0.47], [0.06, 0.24, 0.5], 0.006); }
    P("red") xcyl([0, -0.1, 0.075], 0.04, 2.0, 10); P("gold") xcyl([0, 0.01, 0.07], 0.035, 2.0, 10); P("paintSteel") xcyl([0, 0.11, 0.08], 0.045, 2.0, 10);
}
// junction box under the ceiling where trays and pipes end; z 0..0.54
module lb_jbox() { P("suitDark") cb([-0.26, -0.38, 0], [0.26, 0.38, 0.54], 0.03); P("paintSteel") { for (s = [0, 1]) rotate(s * 180) fplate(-0.2, 0.06, 0.2, 0.4, -0.394, 0.03, 0.012); } P("gold") for (s = [0, 1]) rotate(s * 180) fplate(-0.1, 0.18, 0.1, 0.28, -0.405, 0.03, 0.008); P("rubber") cb([-0.28, -0.3, 0.02], [0.28, 0.3, 0.3], 0.02); }
// three ceiling pipes 2 m along X, z 0..0.4
module lb_cpipes() {
    P("red") xcyl([0, -0.2, 0.1], 0.07, 2.0, 14); P("hazardYellow") xcyl([0, 0, 0.1], 0.055, 2.0, 12); P("metal") { xcyl([0, 0.2, 0.1], 0.085, 2.0, 14); for (x = [-0.95]) { xcyl([x, 0.2, 0.1], 0.105, 0.08, 14); xcyl([x, -0.2, 0.1], 0.09, 0.08, 14); } }
    P("suitDark") { cb([-0.04, -0.32, 0.0], [0.04, 0.32, 0.03], 0.006); for (y = [-0.31, 0.31]) cb([-0.02, y - 0.015, 0], [0.02, y + 0.015, 0.4], 0.004); }
}

// ============================ floor paint ============================
module lb_floor_ring() {
    P("hazardYellow") linear_extrude(0.005) difference() { circle(2.1, $fn = 6); circle(1.86, $fn = 6); }
    P("suitDark") linear_extrude(0.0065) intersection() { difference() { circle(2.1, $fn = 6); circle(1.86, $fn = 6); } for (i = [-12 : 12]) translate([i * 0.36, 0]) polygon([[-2.2, -2.2], [-2.02, -2.2], [2.38, 2.2], [2.2, 2.2]]); }
}
module lb_floor_path() { P("gold") linear_extrude(0.005) { for (y = [-0.6, 0.6]) translate([0, y]) square([4, 0.06], center = true); for (i = [0 : 2]) translate([-1.4 + i * 1.3, 0]) polygon([[0, 0.22], [0.14, 0.22], [0.36, 0], [0.14, -0.22], [0, -0.22], [0.22, 0]]); } }
// work mat 4.6 x 3.0
module lb_floor_mat() { P("suitDark") linear_extrude(0.004) square([4.6, 2.9], center = true); P("gold") linear_extrude(0.0055) difference() { square([4.6, 2.9], center = true); square([4.46, 2.76], center = true); } P("rubber") linear_extrude(0.0055) for (i = [-5 : 5], j = [-2 : 2]) translate([i * 0.4 + (abs(j) % 2) * 0.2, j * 0.5]) circle(0.13, $fn = 6); }
