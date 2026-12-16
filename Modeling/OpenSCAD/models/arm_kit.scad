// arm_kit - armory furniture and modular kit. Each arm_<name>.scad includes this and calls one module.
// All models: origin bottom-center, front -Y, exact contract box. Wall pieces have their back at y = +D/2.
// Values per object: paintSteel light body, suitDark mid blue (give it the armory body color in Unity), rubber dark
// recess, red accent, gold brass detail, metal steel, ledCyan / ledWhite / screen lights.
// Wall pieces share a pipe line (red z 2.92, steel z 2.78, 7.8 cm off the wall) so pipes run from piece to piece.
include <arm_lib.scad>

// ---- shared ----
module oct(a, z0, z1, c = 0.03) {
    // octagon with its 45-degree corners split in two facets (see cb: a single 45-degree edge inks as dashes)
    b = min(0.03, a * 0.2); e = min(c, (z1 - z0) / 2.01);
    translate([0, 0, z0]) hull() for (t = e < 0.02 ? [90] : [0, 30, 60, 90]) {
        i = e < 0.02 ? 0 : e * (1 - sin(t)); h = e < 0.02 ? 0 : e * (1 - cos(t));
        translate([0, 0, h]) linear_extrude(max(0.001, z1 - z0 - 2 * h)) offset(r = b, $fn = 16) rotate(22.5) circle(r = (a - i - b) / cos(22.5), $fn = 8);
    }
}
module octring(a0, a1, z0, z1) difference() {
    oct(a1, z0, z1, 0.004);
    translate([0, 0, -0.01]) oct(a0, z0, z1 + 0.02, 0);
}
module xpipe(x0, x1, y, z, r) translate([x0, y, z]) rotate([0, 90, 0]) rotate(30) cylinder(r = r, h = x1 - x0, $fn = 6);   // hexagonal: crisp 60-degree creases
module zpipe(x, y, z0, z1, r) translate([x, y, z0]) rotate(30) cylinder(r = r, h = z1 - z0, $fn = 6);
module handle(x0, x1, z, yf, t = 0.05) {     // chunky pull handle
    P("metal") { cb([x0, yf, z - 0.02], [x1, yf + 0.024, z + 0.02], 0.008);
        for (x = [x0, x1 - 0.03]) cb([x, yf, z - 0.02], [x + 0.03, yf + t, z + 0.02], 0.006); }
}
module e_flame() polygon([[0, 0.2], [0.07, 0.09], [0.12, 0.13], [0.15, -0.02], [0.09, -0.16], [-0.07, -0.17], [-0.15, -0.05], [-0.11, 0.06], [-0.06, 0.03]]);
module e_wave() polygon([[-0.19, -0.1], [-0.15, 0.05], [-0.05, 0.14], [0.08, 0.15], [0.17, 0.06], [0.08, 0.08], [0.03, 0.01], [0.09, -0.06], [0.19, -0.05], [0.19, -0.15], [-0.19, -0.15]]);
module e_leaf() polygon([[0, 0.2], [0.11, 0.11], [0.15, -0.02], [0.08, -0.13], [0.015, -0.15], [0.015, -0.2], [-0.015, -0.2], [-0.015, -0.15], [-0.08, -0.13], [-0.15, -0.02], [-0.11, 0.11]]);
module e_bolt() polygon([[0.04, 0.2], [-0.12, -0.03], [-0.02, -0.03], [-0.05, -0.2], [0.12, 0.05], [0.02, 0.05], [0.09, 0.2]]);
module e_team() { difference() { circle(0.19, $fn = 6); circle(0.145, $fn = 6); } polygon([[0, 0.09], [0.09, -0.01], [0.09, -0.08], [0, 0.015], [-0.09, -0.08], [-0.09, -0.01]]); }

// wall base: light plate, dark kick, stepped cornice, lower locker bay, red rail, shared pipe line
module wallbase(W, H, D, flip = false) {
    F = D / 2 - 0.09; py = D / 2 - 0.078; s = flip ? -1 : 1;
    P("paintSteel") cb([-W / 2, F, 0.1], [W / 2, D / 2, H - 0.14], 0.012);
    P("rubber") cb([-W / 2, F - 0.03, 0], [W / 2, D / 2, 0.17], 0.024);
    P("suitDark") {
        cb([-W / 2, F - 0.03, H - 0.2], [W / 2, D / 2, H], 0.03);
        for (x = [-1, 1]) cb([x * (W / 2 - 0.05) - 0.05, F - 0.022, 0.12], [x * (W / 2 - 0.05) + 0.05, D / 2, H - 0.14], 0.02);
        frame4(-W / 2 + 0.1, 0.2, W / 2 - 0.1, 1.06, F - 0.022, 0.028, 0.06);
    }
    P("paintSteel") fplate(-W / 2, H - 0.13, W / 2, H - 0.06, F - 0.03, 0.02, 0.012);
    P("rubber") fplate(-W / 2 + 0.16, 0.26, W / 2 - 0.16, 1.0, F - 0.006, 0.01, 0.004);
    P("paintSteel") {
        fplate(-W / 2 + 0.19, 0.29, -0.025, 0.97, F - 0.018, 0.02, 0.02);
        fplate(0.025, 0.29, W / 2 - 0.19, 0.97, F - 0.018, 0.02, 0.02);
    }
    P("red") fplate(-W / 2, 1.1, W / 2, 1.2, F - 0.024, 0.024, 0.012);
    handle(s * 0.3 - 0.11, s * 0.3 + 0.11, 0.8, F - 0.03, 0.018);
    warn_plate(s > 0 ? -W / 2 + 0.26 : W / 2 - 0.64, 0.38, s > 0 ? -W / 2 + 0.64 : W / 2 - 0.26, 0.54, F - 0.024);
    P("metal") bolts([[-W / 2 + 0.05, 0.36], [W / 2 - 0.05, 0.36], [-W / 2 + 0.05, H - 0.34], [W / 2 - 0.05, H - 0.34]], F - 0.03, 0.028, 0.012);
    // shared pipe line
    P("red") xpipe(-W / 2, W / 2, py, 2.92, 0.036);
    P("metal") xpipe(-W / 2, W / 2, py, 2.78, 0.028);
    P("suitDark") for (x = [-0.62, 0.62]) cb([x - 0.05, py - 0.042, 2.72], [x + 0.05, D / 2, 2.98], 0.016);
}

// ---- gallery ----
module arm_capsule() {
    P("suitDark") { oct(0.64, 0.03, 0.135, 0.018); oct(0.64, 2.5, 2.62, 0.035); }
    P("paintSteel") { oct(0.6, 0.12, 0.17, 0.016); oct(0.6, 2.45, 2.53, 0.016); oct(0.5, 2.6, 2.68, 0.018); }
    P("rubber") oct(0.625, 0, 0.05, 0.008);
    P("metal") {
        for (a = [55, 125], z = [0.3, 1.3, 2.26]) rotate(a) translate([0.6, 0, z]) rotate(30) cylinder(r = 0.05, h = 0.11, $fn = 6);
        translate([0, 0.21, 0.17]) cylinder(r = 0.018, h = 1.42, $fn = 8);
        translate([0, 0.21, 1.5]) rotate([0, 90, 0]) cylinder(r = 0.014, h = 0.46, center = true, $fn = 6);
        translate([0, 0.21, 0.95]) rotate([0, 90, 0]) cylinder(r = 0.014, h = 0.3, center = true, $fn = 6);
        translate([0, 0.21, 0.17]) cylinder(r = 0.08, h = 0.02, $fn = 8);
        bolts([[-0.34, 0.085], [0.34, 0.085]], -0.64, 0.024, 0.014);
    }
    P("suitDark") for (a = [55, 125]) rotate(a) translate([0.6, 0, 0.17]) rotate(30) cylinder(r = 0.04, h = 2.29, $fn = 6);
    P("red") fplate(-0.24, 0.045, 0.24, 0.125, -0.634, 0.016, 0.01);
    P("gold") { translate([0, -0.64, 0.085]) rotate([90, 0, 0]) translate([0, 0, -0.012]) cylinder(r = 0.03, h = 0.012, $fn = 6); oct(0.34, 2.655, 2.68, 0.008); }
    P("ledCyan") {
        translate([0, 0, 0.165]) octring(0.5, 0.545, 0, 0.012);
        translate([0, 0, 2.44]) oct(0.27, 0, 0.012, 0);
        for (a = [55, 125]) rotate(a) translate([0.55, -0.014, 0.44]) cube([0.012, 0.028, 1.8]);
    }
    P("glassClear") translate([0, 0, 0.17]) difference() { cylinder(r = 0.565, h = 2.29, $fn = 32); translate([0, 0, -0.01]) cylinder(r = 0.555, h = 2.31, $fn = 32); }
}

module arm_suit_platform() {
    P("suitDark") oct(1.7, 0, 0.07, 0.03);
    P("rubber") oct(1.44, 0.05, 0.08, 0);
    P("paintSteel") for (k = [0 : 7]) rotate(k * 45 + 22.5) linear_extrude(0.102) polygon([[0.76, -0.25], [1.34, -0.5], [1.34, 0.5], [0.76, 0.25]]);
    P("red") for (k = [0 : 3]) rotate(k * 90 + 22.5) translate([1.05, 0, 0.098]) cube([0.36, 0.2, 0.008], center = true);
    P("gold") for (k = [0 : 3]) rotate(k * 90 + 67.5) translate([1.2, 0, 0.098]) cube([0.14, 0.26, 0.008], center = true);
    P("metal") for (k = [0 : 7]) rotate(k * 45) translate([1.54, 0, 0.066]) cylinder(r = 0.04, h = 0.012, $fn = 6);
    P("ledCyan") {
        translate([0, 0, 0.074]) octring(1.38, 1.43, 0, 0.012);
        translate([0, 0, 0.09]) rotate(30) linear_extrude(0.012) difference() { circle(0.6, $fn = 6); circle(0.52, $fn = 6); }
        translate([0, 0, 0.09]) linear_extrude(0.012) scale(1.5) polygon([[0, 0.18], [0.19, -0.02], [0.19, -0.15], [0, 0.04], [-0.19, -0.15], [-0.19, -0.02]]);
    }
    P("suitDark") translate([0, 0, 0.06]) rotate(30) cylinder(r = 0.74, h = 0.03, $fn = 6);
}

module arm_gallery_bay() {
    W = 1.4; H = 3.62; D = 0.28; f = -D / 2;
    P("paintSteel") cb([-W / 2, f + 0.03, 0], [W / 2, D / 2, H], 0.016);
    P("rubber") { cb([-W / 2, f, 0], [W / 2, f + 0.05, 0.18], 0.024); fplate(-0.5, 0.24, 0.5, 2.7, f + 0.028, 0.01, 0); }
    P("suitDark") {
        cb([-W / 2, f, H - 0.3], [W / 2, f + 0.07, H - 0.02], 0.035);
        for (s = [-1, 1]) cb([s * 0.6 - 0.1, f, 0.16], [s * 0.6 + 0.1, f + 0.055, H - 0.28], 0.03);
        frame4(-0.5, 2.82, 0.5, 3.28, f + 0.012, 0.03, 0.05);
    }
    P("paintSteel") louvre(-0.44, 2.88, 0.44, 3.22, f + 0.012, 3, 0.03);
    P("metal") for (s = [-1, 1], z = [0.52, 1.46, 2.4]) { cb([s * 0.6 - 0.1, f, z], [s * 0.6 + 0.1, f + 0.07, z + 0.14], 0.02); bolts([[s * 0.6, z + 0.07]], f, 0.024, 0.006); }
    P("red") fplate(-W / 2, H - 0.24, W / 2, H - 0.15, f, 0.016, 0.008);
    P("gold") fplate(-0.14, H - 0.215, 0.14, H - 0.175, f - 0.0, 0.01, 0.004);
    P("ledCyan") for (s = [-1, 1], r = [[0.7, 1.42], [1.64, 2.36]]) fplate(s * 0.6 - 0.018, r[0], s * 0.6 + 0.018, r[1], f + 0.002, 0.012, 0);
}

module arm_gallery_end() {
    W = 0.2; H = 3.62; D = 0.28; f = -D / 2;
    P("suitDark") { cb([-W / 2, f + 0.02, 0], [W / 2, D / 2, H], 0.02); cb([-W / 2, f, H - 0.3], [W / 2, f + 0.07, H - 0.02], 0.03); }
    P("rubber") cb([-W / 2, f, 0], [W / 2, f + 0.05, 0.18], 0.02);
    P("paintSteel") fplate(-0.06, 0.26, 0.06, H - 0.36, f + 0.008, 0.02, 0.012);
    P("metal") for (z = [0.5, 1.75, 3.0]) fplate(-W / 2, z, W / 2, z + 0.14, f, 0.05, 0.016);
    P("red") fplate(-W / 2, H - 0.24, W / 2, H - 0.15, f, 0.016, 0.006);
    P("gold") fplate(-0.04, 1.1, 0.04, 1.2, f + 0.004, 0.016, 0.006);
}

module arm_roster_wall() {
    W = 6.0; H = 2.8; D = 0.2; f = -D / 2;
    P("paintSteel") cb([-W / 2, f + 0.04, 0.1], [W / 2, D / 2 - 0.004, H - 0.1], 0.012);
    P("rubber") cb([-W / 2, f, 0], [W / 2, D / 2, 0.17], 0.024);
    P("suitDark") {
        cb([-W / 2, f, H - 0.28], [W / 2, D / 2, H], 0.04);
        for (x = [-3, -1.8, -0.6, 0.6, 1.8, 3]) let(a = max(-W / 2, x - 0.1), b = min(W / 2, x + 0.1)) cb([a, f, 0.1], [b, D / 2, H - 0.2], 0.03);
    }
    P("red") fplate(-W / 2 + 0.05, H - 0.2, W / 2 - 0.05, H - 0.12, f - 0.0, 0.016, 0.008);
    pal = ["heroEmber", "heroTide", "heroGrove", "heroSpark", "paintTeam"];
    for (i = [0 : 4]) let(x = -2.4 + i * 1.2) {
        P("suitDark") fp2(f + 0.012, 0.03) translate([x, 1.62]) rotate(22.5) circle(0.47, $fn = 8);
        P("gold") fp2(f + 0.004, 0.014) translate([x, 1.62]) rotate(22.5) difference() { circle(0.45, $fn = 8); circle(0.385, $fn = 8); }
        P("paintSteel") fp2(f + 0.008, 0.012) translate([x, 1.62]) rotate(22.5) circle(0.39, $fn = 8);
        P(pal[i]) fp2(f, 0.012) translate([x, 1.62]) scale(1.4) { if (i == 0) e_flame(); if (i == 1) e_wave(); if (i == 2) e_leaf(); if (i == 3) e_bolt(); if (i == 4) e_team(); }
        P("rubber") fplate(x - 0.42, 0.26, x + 0.42, 0.92, f + 0.02, 0.016, 0.006);
        P("paintSteel") louvre(x - 0.37, 0.31, x + 0.37, 0.87, f + 0.004, 4, 0.03);
        P("metal") bolts([[x - 0.46, 2.2], [x + 0.46, 2.2]], f + 0.026, 0.026, 0.014);
        P("ledCyan") fplate(x - 0.3, 1.0, x + 0.3, 1.03, f + 0.028, 0.01, 0);
    }
}

// ---- modular walls ----
module arm_wall_panel() { W = 2; H = 3.2; D = 0.12; F = D / 2 - 0.09;
    wallbase(W, H, D);
    P("suitDark") frame4(-0.74, 1.3, 0.74, 2.62, F - 0.02, 0.026, 0.07);
    P("paintSteel") fplate(-0.62, 1.42, 0.62, 2.5, F - 0.014, 0.018, 0.03);
    P("rubber") fplate(0.14, 1.62, 0.54, 1.96, F - 0.024, 0.014, 0.012);
    P("ledCyan") fplate(0.2, 1.72, 0.48, 1.9, F - 0.028, 0.008, 0);
    P("gold") translate([0.34, 0, 0]) fplate(-0.14, 1.64, 0.14, 1.69, F - 0.028, 0.012, 0.004);
    warn_plate(-0.54, 2.16, -0.1, 2.36, F - 0.022);
}
module arm_wall_vent() { W = 2; H = 3.2; D = 0.14; F = D / 2 - 0.09;
    wallbase(W, H, D, true);
    P("rubber") fplate(-0.66, 1.34, 0.66, 2.62, F - 0.012, 0.02, 0.006);
    P("suitDark") frame4(-0.74, 1.28, 0.74, 2.68, F - 0.05, 0.06, 0.09);
    P("paintSteel") louvre(-0.64, 1.38, 0.64, 2.58, F - 0.04, 5, 0.04);
    P("metal") bolts([[-0.69, 1.33], [0.69, 1.33], [-0.69, 2.63], [0.69, 2.63]], F - 0.05, 0.028, 0.01);
}
module arm_wall_pipes() { W = 2; H = 3.2; D = 0.2; F = D / 2 - 0.09;
    wallbase(W, H, D);
    P("suitDark") frame4(-0.82, 1.3, 0.82, 2.62, F - 0.02, 0.026, 0.06);
    P("rubber") fplate(-0.76, 1.36, 0.76, 2.56, F - 0.006, 0.01, 0);
    // junction box fed by the pipe line
    P("paintSteel") cb([-0.42, -0.095, 1.44], [0.06, F, 2.2], 0.04);
    P("suitDark") frame4(-0.38, 1.48, 0.02, 2.16, -0.1, 0.022, 0.05);
    P("ledCyan") fplate(-0.3, 1.86, -0.06, 2.06, -0.096, 0.008, 0);
    P("red") translate([-0.18, -0.092, 1.66]) rotate([90, 0, 0]) cylinder(r = 0.055, h = 0.008, $fn = 6);
    P("gold") { translate([-0.18, -0.086, 1.66]) rotate([90, 0, 0]) cylinder(r = 0.075, h = 0.006, $fn = 6); }
    P("red") zpipe(-0.3, -0.02, 2.2, 2.92, 0.032);
    P("metal") { zpipe(-0.1, -0.02, 2.2, 2.78, 0.026); clamp([-0.3, -0.02, 2.46], 0.1, 0.08, 0.09); clamp([-0.1, -0.02, 2.46], 0.09, 0.08, 0.08); }
    // cable bundle
    P("rubber") cable([[0.06, -0.04, 1.62], [0.34, -0.06, 1.54], [0.52, -0.06, 1.72], [0.52, -0.05, 2.74]], 0.03);
    P("gold") cable([[0.06, -0.03, 1.8], [0.3, -0.05, 1.78], [0.4, -0.05, 1.92], [0.4, -0.04, 2.74]], 0.026);
    P("metal") clamp([0.46, -0.03, 2.3], 0.26, 0.08, 0.1);
}
module arm_pilaster() { W = 0.5; H = 4; D = 0.22; f = -D / 2;
    P("paintSteel") hull() { cb([-W / 2, f + 0.06, 0.2], [W / 2, D / 2, 3.5], 0.016); cb([-W / 2 + 0.08, f + LAYER, 0.2], [W / 2 - 0.08, D / 2, 3.5], 0.016); }
    P("rubber") cb([-W / 2, f, 0], [W / 2, D / 2, 0.24], 0.04);
    P("suitDark") { cb([-W / 2, f, 3.45], [W / 2, D / 2, 4], 0.05); fplate(-0.13, 0.36, 0.13, 3.34, f + 0.004, 0.024, 0.016); }
    P("metal") for (z = [0.74, 1.92, 3.04]) { cb([-W / 2 + 0.02, f, z], [W / 2 - 0.02, f + 0.07, z + 0.16], 0.024); bolts([[-0.16, z + 0.08], [0.16, z + 0.08]], f, 0.026, 0.004); }
    P("red") fplate(-W / 2 + 0.05, 3.55, W / 2 - 0.05, 3.65, f, 0.014, 0.006);
    P("gold") fplate(-0.08, 3.74, 0.08, 3.84, f + 0.002, 0.014, 0.006);
    P("ledCyan") for (r = [[0.98, 1.84], [2.16, 2.96]]) fplate(-0.026, r[0], 0.026, r[1], f + 0.002, 0.008, 0);
}
module door_trim(w, h, D = 0.14) {
    W = w + 0.6; TH = h + 0.5; f = -D / 2; j = 0.3;
    for (s = [-1, 1]) {
        x = s * (w / 2 + j / 2);
        P("suitDark") cb([x - j / 2, f + 0.024, 0.2], [x + j / 2, D / 2, TH], 0.03);
        P("rubber") cb([x - j / 2, f, 0], [x + j / 2, D / 2, 0.24], 0.03);
        P("paintSteel") fplate(x - 0.1, 0.32, x + 0.1, h - 0.1, f + 0.006, 0.026, 0.016);
        P("metal") for (z = [0.82, 1.84]) { fplate(x - 0.14, z, x + 0.14, z + 0.15, f, 0.04, 0.016); bolts([[x - 0.09, z + 0.075], [x + 0.09, z + 0.075]], f, 0.024, 0.004); }
        P("ledCyan") fplate(x - 0.024, 1.08, x + 0.024, 1.74, f + 0.002, 0.008, 0);
        P("suitDark") gusset(s * (w / 2), h, -s * 0.3, -0.3, f + 0.024, 0.05);
        P("paintSteel") gusset(s * (w / 2), h, -s * 0.2, -0.2, f + 0.01, 0.024);
    }
    P("suitDark") cb([-W / 2, f + 0.024, h], [W / 2, D / 2, TH], 0.04);
    P("paintSteel") fp2(f + 0.006, 0.028) polygon([[-w / 2 + 0.24, h + 0.1], [w / 2 - 0.24, h + 0.1], [w / 2 - 0.34, h + 0.42], [-w / 2 + 0.34, h + 0.42]]);
    P("gold") fplate(-w / 2 + 0.46, h + 0.17, w / 2 - 0.46, h + 0.35, f + 0.004, 0.014, 0.008);
    P("rubber") intersection() { hazard(-w / 2 + 0.42, h + 0.17, w / 2 - 0.42, h + 0.35, f, 0.012, 0.2); boxab([-w / 2 + 0.47, f - 0.01, h + 0.178], [w / 2 - 0.47, f + 0.03, h + 0.342]); }
    P("red") for (s = [-1, 1]) cb([s * (w / 2 + 0.15) - 0.14, f + 0.006, h + 0.16], [s * (w / 2 + 0.15) + 0.14, f + 0.03, h + 0.36], 0.016);
    P("metal") for (s = [-1, 1]) bolts([[s * (w / 2 + 0.06), h + 0.26], [s * (w / 2 + 0.24), h + 0.26]], f, 0.024, 0.008);
    P("ledCyan") fplate(-w / 2 + 0.05, h + 0.03, w / 2 - 0.05, h + 0.07, f + 0.018, 0.01, 0);
}
module arm_door_trim_3() door_trim(3.0, 2.6);
module arm_door_trim_6() door_trim(6.0, 2.6);

// ---- lights, floor, wall gear ----
module arm_ceiling_light() { W = 1.5; H = 0.18; D = 0.52;
    P("paintSteel") cb([-W / 2, -D / 2, H - 0.05], [W / 2, D / 2, H], 0.012);              // flange on the ceiling
    P("suitDark") cb([-0.66, -0.22, 0.03], [0.66, 0.22, H - 0.03], 0.04);                  // housing
    P("rubber") cb([-0.56, -0.15, 0.015], [0.56, 0.15, 0.06], 0.004);
    P("ledWhite") cb([-0.54, -0.13, 0], [0.54, 0.13, 0.04], 0.012);
    P("paintSteel") for (x = [-0.18, 0.18]) cb([x - 0.03, -0.16, 0], [x + 0.03, 0.16, 0.06], 0.008);
    P("metal") for (s = [-1, 1]) {
        cb([s * 0.66 - 0.07, -0.25, 0], [s * 0.66 + 0.07, 0.25, H - 0.03], 0.03);              // end brackets
        for (y = [-0.2, 0.2]) translate([s * 0.66, y, H - 0.05 - 0.008]) cylinder(r = 0.026, h = 0.012, $fn = 6);
    }
    P("gold") for (y = [-1, 1]) translate([0, y * 0.232, 0.1]) cube([0.2, 0.024, 0.05], center = true);
}
module arm_wall_light() { W = 0.72; H = 0.24; D = 0.13; f = -D / 2;
    P("suitDark") cb([-W / 2, f + 0.04, 0], [W / 2, D / 2, H], 0.03);
    P("paintSteel") for (s = [-1, 1]) cb([s * 0.31 - 0.05, f + 0.012, 0.012], [s * 0.31 + 0.05, D / 2, H - 0.012], 0.024);
    P("ledWhite") cb([-0.25, f, 0.07], [0.25, f + 0.05, 0.17], 0.018);
    P("metal") for (x = [-0.09, 0.09]) cb([x - 0.016, f, 0.05], [x + 0.016, f + 0.03, 0.19], 0.004);
    P("gold") for (s = [-1, 1]) translate([s * 0.31, f + 0.012, 0.12]) rotate([90, 0, 0]) cylinder(r = 0.026, h = 0.012, center = true, $fn = 6);
}
module arm_floor_grate() { W = 1.6; H = 0.03; D = 1.0;
    P("suitDark") difference() { cb([-W / 2, -D / 2, 0], [W / 2, D / 2, H], 0.012); translate([-W / 2 + 0.12, -D / 2 + 0.12, 0.012]) cube([W - 0.24, D - 0.24, 0.1]); }
    P("rubber") boxab([-W / 2 + 0.1, -D / 2 + 0.1, 0], [W / 2 - 0.1, D / 2 - 0.1, 0.013]);
    P("paintSteel") for (i = [0 : 5]) let(x = -0.55 + i * 0.22) cb([x - 0.06, -D / 2 + 0.12, 0.008], [x + 0.06, D / 2 - 0.12, 0.024], 0.006);
    P("metal") for (x = [-0.72, 0.72], y = [-0.42, 0.42]) translate([x, y, 0.022]) cylinder(r = 0.03, h = 0.008, $fn = 6);
    P("gold") for (s = [-1, 1]) translate([0, s * 0.44, 0.024]) cube([0.3, 0.05, 0.012], center = true);
}
module arm_floor_hatch() { W = 1.2; H = 0.03; D = 1.2;
    P("suitDark") cb([-W / 2, -D / 2, 0], [W / 2, D / 2, 0.022], 0.012);
    P("paintSteel") difference() { cb([-0.46, -0.46, 0.01], [0.46, 0.46, H], 0.014);
        boxab([-0.38, -0.025, 0], [0.38, 0.025, 0.1]); boxab([-0.025, -0.38, 0], [0.025, 0.38, 0.1]); }
    P("rubber") { boxab([-0.38, -0.025, 0.012], [0.38, 0.025, H - 0.006]); boxab([-0.025, -0.38, 0.012], [0.025, 0.38, H - 0.006]); }
    P("gold") for (s = [-1, 1]) translate([0, s * 0.53, 0.012]) cube([1.04, 0.1, 0.014], center = true);
    P("red") for (s = [-1, 1]) translate([0, s * 0.53, 0.018]) linear_extrude(0.008) for (i = [-3 : 3]) translate([i * 0.15, 0]) polygon([[-0.07, -0.05], [0, -0.05], [0.07, 0.05], [0, 0.05]]);
    P("metal") for (x = [-0.36, 0.36], y = [-0.36, 0.36]) translate([x, y, 0.024]) cylinder(r = 0.034, h = 0.006, $fn = 6);
}
module arm_wall_fan() { W = 0.9; H = 0.9; D = 0.18; f = -D / 2;
    P("paintSteel") difference() {
        cb([-W / 2, f + 0.03, 0], [W / 2, D / 2, H], 0.05);
        translate([0, f, H / 2]) rotate([-90, 0, 0]) cylinder(r = 0.36, h = 0.13, $fn = 12);
    }
    P("rubber") translate([0, f + 0.125, H / 2]) rotate([-90, 0, 0]) cylinder(r = 0.375, h = 0.02, $fn = 12);
    P("suitDark") translate([0, f, H / 2]) rotate([-90, 0, 0]) difference() { cylinder(r = 0.43, h = 0.05, $fn = 12); translate([0, 0, -0.01]) cylinder(r = 0.36, h = 0.08, $fn = 12); }
    P("red") translate([0, f + 0.09, H / 2]) rotate([90, 0, 0]) for (k = [0 : 4]) rotate(k * 72) linear_extrude(0.024, center = true) polygon([[0.07, -0.04], [0.33, -0.13], [0.345, 0.05], [0.09, 0.07]]);
    P("metal") translate([0, f + 0.03, H / 2]) rotate([-90, 0, 0]) cylinder(r = 0.1, h = 0.1, $fn = 8);
    P("gold") translate([0, f + 0.022, H / 2]) rotate([-90, 0, 0]) cylinder(r = 0.05, h = 0.012, $fn = 6);
    P("metal") bolts([[-0.385, 0.065], [0.385, 0.065], [-0.385, 0.835], [0.385, 0.835]], f + 0.018, 0.03, 0.014);
}
module arm_pipe_run() { W = 3.0; H = 0.32; D = 0.2;
    P("red") xpipe(-W / 2, W / 2, -0.02, 0.225, 0.062);
    P("metal") {
        xpipe(-W / 2, W / 2, -0.02, 0.085, 0.05);
        for (x = [-1.3, 1.3]) { xpipe(x - 0.05, x + 0.05, -0.02, 0.225, 0.078); xpipe(x - 0.05, x + 0.05, -0.02, 0.085, 0.066); }
    }
    P("suitDark") for (x = [-0.9, 0, 0.9]) cb([x - 0.07, -0.09, 0], [x + 0.07, D / 2, H], 0.03);
    P("paintSteel") for (x = [-0.9, 0.9]) fplate(x - 0.07, 0.11, x + 0.07, 0.2, -D / 2, 0.03, 0.012);
    P("gold") translate([0.45, -0.02, 0.225]) rotate([0, 90, 0]) rotate(30) cylinder(r = 0.075, h = 0.1, center = true, $fn = 6);
}
module arm_wall_console() { W = 1.1; H = 1.7; D = 0.36; f = -D / 2;
    P("rubber") cb([-W / 2 + 0.05, f + 0.07, 0], [W / 2 - 0.05, D / 2, 0.12], 0.012);
    P("suitDark") {
        cb([-W / 2, 0.0, 0.08], [W / 2, D / 2, H], 0.05);
        for (s = [-1, 1]) cb([s * 0.5 - 0.05, f + 0.03, 0.08], [s * 0.5 + 0.05, D / 2, 0.82], 0.03);
    }
    P("paintSteel") {
        cb([-0.45, f + 0.05, 0.1], [0.45, D / 2, 0.76], 0.03);
        xprism(-W / 2, W / 2) polygon([[f, 0.78], [f + 0.015, 0.84], [0.02, 1.02], [0.08, 1.02], [0.08, 0.74], [f + 0.03, 0.74]]);       // angled desk
    }
    P("rubber") translate([0, 0, 0]) xprism(-0.44, 0.44) polygon([[f + 0.03, 0.835], [0.0, 0.998], [0.012, 1.012], [f + 0.042, 0.85]]);
    P("red") translate([0.32, -0.085, 0.925]) rotate([-60, 0, 0]) cylinder(r = 0.055, h = 0.05, $fn = 6);
    P("gold") translate([0.32, -0.08, 0.92]) rotate([-60, 0, 0]) cylinder(r = 0.075, h = 0.018, $fn = 6);
    P("ledCyan") for (x = [-0.34, -0.18, -0.02]) translate([x, -0.09, 0.925]) rotate([-60, 0, 0]) cube([0.11, 0.09, 0.03], center = true);
    P("suitDark") frame4(-0.4, 0.16, 0.02, 0.7, f + 0.04, 0.02, 0.04);
    P("metal") louvre(-0.36, 0.2, -0.02, 0.5, f + 0.044, 3, 0.02);
    P("red") fplate(0.1, 0.46, 0.4, 0.68, f + 0.04, 0.016, 0.012);
    warn_plate(0.1, 0.2, 0.4, 0.36, f + 0.04);
    P("paintSteel") cb([-0.5, -0.03, 1.06], [0.5, 0.03, 1.66], 0.04);
    P("rubber") fplate(-0.44, 1.11, 0.44, 1.61, -0.036, 0.012, 0.006);
    P("screen") fplate(-0.4, 1.15, 0.4, 1.57, -0.042, 0.008, 0);
    P("metal") bolts([[-0.47, 1.09], [0.47, 1.09], [-0.47, 1.63], [0.47, 1.63]], -0.036, 0.018, 0.008);
}
module arm_wall_screen() { W = 1.24; H = 0.82; D = 0.12; f = -D / 2;
    P("suitDark") cb([-W / 2, f + 0.024, 0], [W / 2, D / 2, H], 0.05);
    P("paintSteel") frame4(-W / 2, 0, W / 2, H, f, 0.036, 0.075);
    P("rubber") fplate(-0.55, 0.08, 0.55, 0.74, f + 0.018, 0.012, 0);
    P("screen") fplate(-0.52, 0.11, 0.52, 0.71, f + 0.012, 0.008, 0);
    P("ledCyan") { fplate(-0.44, 0.56, -0.02, 0.61, f + 0.008, 0.006, 0); fplate(-0.44, 0.43, 0.14, 0.48, f + 0.008, 0.006, 0); fplate(-0.44, 0.3, -0.1, 0.35, f + 0.008, 0.006, 0); }
    P("red") fplate(0.26, 0.17, 0.44, 0.35, f + 0.008, 0.006, 0.004);
    P("gold") for (x = [-0.56, 0.56]) translate([x, f + 0.006, 0.04]) rotate([90, 0, 0]) cylinder(r = 0.026, h = 0.012, center = true, $fn = 6);
}
module crate_corners(W, D, z0, z1) P("metal") for (x = [-1, 1], y = [-1, 1])
    cb([x * (W / 2 - 0.05) - 0.05, y * (D / 2 - 0.05) - 0.05, z0], [x * (W / 2 - 0.05) + 0.05, y * (D / 2 - 0.05) + 0.05, z1], 0.022);
module arm_crate_a() { W = 0.95; H = 0.62; D = 0.72;
    P("paintSteel") cb([-W / 2 + 0.03, -D / 2 + 0.03, 0.05], [W / 2 - 0.03, D / 2 - 0.03, 0.48], 0.03);
    P("suitDark") cb([-W / 2, -D / 2, 0.45], [W / 2, D / 2, H - 0.05], 0.05);
    P("paintSteel") cb([-0.34, -0.25, H - 0.07], [0.34, 0.25, H], 0.03);
    crate_corners(W, D, 0.06, 0.5);
    P("rubber") for (x = [-0.34, 0.34]) cb([x - 0.07, -D / 2 + 0.04, 0], [x + 0.07, D / 2 - 0.04, 0.07], 0.02);
    warn_plate(-0.26, 0.17, 0.26, 0.33, -D / 2 + 0.008);
    P("red") for (x = [-0.22, 0.22]) cb([x - 0.05, -D / 2, 0.39], [x + 0.05, -D / 2 + 0.05, 0.52], 0.014);
    for (s = [-1, 1]) P("metal") cb([s * (W / 2 - 0.018) - 0.018, -0.14, 0.27], [s * (W / 2 - 0.018) + 0.018, 0.14, 0.32], 0.008);
}
module arm_crate_b() { W = 0.62; H = 0.44; D = 0.52;
    P("red") cb([-W / 2 + 0.02, -D / 2 + 0.02, 0.05], [W / 2 - 0.02, D / 2 - 0.02, 0.33], 0.03);
    P("suitDark") cb([-W / 2, -D / 2, 0.3], [W / 2, D / 2, H - 0.035], 0.04);
    P("paintSteel") cb([-0.2, -0.15, H - 0.05], [0.2, 0.15, H - 0.02], 0.012);
    P("rubber") cb([-W / 2 + 0.04, -D / 2 + 0.04, 0], [W / 2 - 0.04, D / 2 - 0.04, 0.06], 0.012);
    P("gold") for (s = [-1, 1]) fplate(s * 0.17 - 0.05, 0.24, s * 0.17 + 0.05, 0.36, -D / 2, 0.034, 0.012);
    P("metal") { cb([-0.15, -0.03, H - 0.03], [0.15, 0.03, H], 0.008); for (x = [-1, 1], y = [-1, 1]) cb([x * (W / 2 - 0.035) - 0.035, y * (D / 2 - 0.035) - 0.035, 0.06], [x * (W / 2 - 0.035) + 0.035, y * (D / 2 - 0.035) + 0.035, 0.3], 0.016); }
}
module arm_cart() { W = 1.0; H = 1.02; D = 0.62;
    for (x = [-0.4, 0.4], y = [-0.21, 0.21]) {
        P("rubber") translate([x, y, 0.08]) rotate([90, 0, 0]) cylinder(r = 0.08, h = 0.06, center = true, $fn = 8);
        P("gold") translate([x, y, 0.08]) rotate([90, 0, 0]) cylinder(r = 0.03, h = 0.07, center = true, $fn = 6);
        P("metal") cb([x - 0.04, y - 0.05, 0.09], [x + 0.04, y + 0.05, 0.2], 0.012);
    }
    P("suitDark") { cb([-0.5, -D / 2, 0.16], [0.5, D / 2, 0.32], 0.045); cb([-0.5, -D / 2, 0.67], [0.5, D / 2, 0.8], 0.04); }
    P("paintSteel") { for (x = [-0.45, 0.45], y = [-0.25, 0.25]) cb([x - 0.04, y - 0.04, 0.2], [x + 0.04, y + 0.04, 0.72], 0.014); cb([-0.38, -0.2, 0.32], [0.38, 0.22, 0.62], 0.03); }
    P("red") { cb([-0.36, -0.235, 0.33], [-0.04, 0.1, 0.54], 0.03); cb([-0.28, -0.1, 0.54], [-0.12, 0.05, 0.58], 0.012); }
    warn_plate(0.03, 0.37, 0.35, 0.55, -0.23);
    P("metal") { cb([-0.42, -0.22, 0.8], [0.02, 0.2, 0.87], 0.02); cb([-0.34, -0.03, 0.87], [-0.06, 0.03, 0.91], 0.008); }
    P("rubber") translate([0.24, 0.02, 0.8]) cylinder(r = 0.14, h = 0.1, $fn = 8);
    P("red") translate([0.24, 0.02, 0.88]) cylinder(r = 0.16, h = 0.04, $fn = 8);
    P("metal") { for (y = [-0.25, 0.25]) cb([0.44, y - 0.025, 0.3], [W / 2, y + 0.025, H], 0.01); cb([0.44, -0.28, H - 0.05], [W / 2, 0.28, H], 0.012); }
}
// Run-end towers, bolted to the open end of a back-to-back island. Front -Y faces the aisle.
module arm_run_end_a() { W = 1.28; H = 2.4; D = 0.32; f = -D / 2;
    P("paintSteel") cb([-W / 2, f + 0.08, 0], [W / 2, D / 2, H - 0.1], 0.05);
    P("rubber") { cb([-W / 2, f + 0.03, 0], [W / 2, D / 2, 0.16], 0.04); fplate(-0.5, 0.26, 0.5, 2.06, f + 0.07, 0.012, 0); }
    P("suitDark") { fp2(f + 0.04, 0.05) polygon([[-W / 2, H - 0.3], [-W / 2, H - 0.14], [-0.4, H], [0.4, H], [W / 2, H - 0.14], [W / 2, H - 0.3]]); for (s = [-1, 1]) cb([s * 0.56 - 0.08, f, 0.14], [s * 0.56 + 0.08, D / 2, H - 0.26], 0.03); }
    P("red") { zpipe(-0.24, f + 0.1, 0.14, 2.14, 0.062); }
    P("metal") { zpipe(0.08, f + 0.1, 0.14, 2.14, 0.05); for (z = [0.5, 1.26, 1.92]) { zpipe(-0.24, f + 0.1, z, z + 0.09, 0.08); zpipe(0.08, f + 0.1, z + 0.03, z + 0.11, 0.068); } }
    P("gold") { translate([-0.24, f + 0.024, 0.92]) rotate([90, 0, 0]) cylinder(r = 0.09, h = 0.024, center = true, $fn = 6); hull() { translate([-0.24, f + 0.1, 0.92]) rotate([90, 0, 0]) cylinder(r = 0.03, h = 0.02, center = true, $fn = 6); translate([-0.24, f + 0.03, 0.92]) rotate([90, 0, 0]) cylinder(r = 0.03, h = 0.02, center = true, $fn = 6); } }
    P("rubber") cable([[0.32, f + 0.09, 2.1], [0.4, f + 0.07, 1.64], [0.3, f + 0.07, 1.2], [0.4, f + 0.08, 0.62], [0.32, f + 0.09, 0.2]], 0.034);
    warn_plate(0.18, 0.24, 0.48, 0.44, f + 0.05);
    P("metal") for (s = [-1, 1]) bolts([[s * 0.56, 0.3], [s * 0.56, 2.06]], f + 0.04, 0.03, 0.012);
    P("ledCyan") fplate(-0.34, H - 0.2, 0.34, H - 0.14, f + 0.034, 0.008, 0);
    status(0.56, 1.2, f + 0.016, 0.05, "ledCyan");
}
module arm_run_end_b() { W = 1.28; H = 2.4; D = 0.32; f = -D / 2;
    P("suitDark") cb([-W / 2, f + 0.05, 0], [W / 2, D / 2, H - 0.16], 0.05);
    P("rubber") cb([-W / 2, f + 0.03, 0], [W / 2, D / 2, 0.16], 0.04);
    P("paintSteel") {
        fp2(f + 0.03, 0.05) polygon([[-W / 2, H - 0.34], [-W / 2, H - 0.06], [-W / 2 + 0.06, H], [-0.06, H], [0.14, H - 0.16], [W / 2, H - 0.16], [W / 2, H - 0.34]]);
        fplate(-0.56, 0.22, -0.04, 1.96, f, 0.06, 0.04);
        fplate(0.04, 1.02, 0.56, 1.96, f + 0.02, 0.04, 0.04);
    }
    P("rubber") fplate(-0.48, 1.28, -0.12, 1.86, f + 0.012, 0.012, 0.006);
    P("metal") louvre(-0.45, 1.32, -0.15, 1.82, f + 0.004, 3, 0.03);
    handle(-0.42, -0.18, 0.92, f + 0.004, 0.022);
    warn_plate(-0.46, 0.34, -0.14, 0.56, f + 0.012);
    P("red") fplate(0.1, 1.3, 0.5, 1.84, f + 0.012, 0.016, 0.02);
    P("ledCyan") fplate(0.17, 1.56, 0.43, 1.76, f + 0.006, 0.008, 0);
    P("gold") fplate(0.17, 1.38, 0.43, 1.48, f + 0.006, 0.012, 0.006);
    P("red") zpipe(0.3, f + 0.09, 0.14, 1.04, 0.058);
    P("metal") { for (z = [0.36, 0.76]) zpipe(0.3, f + 0.09, z, z + 0.09, 0.076); bolts([[-0.6, 0.3], [0.6, 0.3], [-0.6, 2.12], [0.6, 2.0]], f + 0.04, 0.026, 0.012); }
    status(0.52, 0.56, f + 0.012, 0.05, "ledCyan");
}
