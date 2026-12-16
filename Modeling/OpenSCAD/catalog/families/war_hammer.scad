// Family: war_hammer — storm / war hammers (hero gear). Standing head-down like a trophy, or lying on its side.
// Units: meters. Z up, front = -Y, origin = bottom-center.
// Own head shapes (octagon, drum, flared double face, chamfered block, hex, sledge, barrel, winged drum).
// Parts: body (owner hero color head + grip bands), handle material, accent metal, optional glow / strap.
include <../../lib/rounded.scad>
part = "all";
v = 0;

// [head style, head length HL, head radius HR, handle length, handle radius, pose (0 stand, 1 lie),
//  handle part, accent part, glow part ("" none), wrist strap]
V = [
    [0, 0.22, 0.075, 0.30, 0.020, 0, "leather", "gold",  "glowYellow", 1], // 0 Sekizgen Fırtına Çekici
    [1, 0.20, 0.070, 0.34, 0.019, 0, "wood",    "steel", "",           0], // 1 Yuvarlak Başlı Çekiç
    [2, 0.27, 0.066, 0.62, 0.018, 1, "leather", "gold",  "",           0], // 2 Çift Yüzlü Savaş Çekici
    [3, 0.25, 0.072, 0.36, 0.020, 0, "leather", "steel", "glowCyan",   0], // 3 Blok Başlı Çekiç
    [4, 0.21, 0.072, 0.45, 0.019, 1, "wood",    "gold",  "",           0], // 4 Altıgen Başlı Çekiç
    [5, 0.17, 0.050, 0.82, 0.017, 1, "wood",    "steel", "",           0], // 5 Uzun Saplı Balyoz
    [6, 0.24, 0.080, 0.28, 0.020, 0, "wood",    "gold",  "",           1], // 6 Fıçı Başlı Tokmak
    [7, 0.19, 0.066, 0.30, 0.019, 0, "leather", "gold",  "",           1], // 7 Kanatlı Çekiç
];
p = V[v];
ST = p[0]; HL = p[1]; HR = p[2]; L = p[3]; hr = p[4]; POSE = p[5]; HP = p[6]; AP = p[7]; GP = p[8]; STRAP = p[9];

// Head half-height above its center (handle starts here) — all heads are centered at the origin, axis X.
hz = ST == 0 ? HR * cos(22.5) * 1.04 : ST == 3 || ST == 5 ? HR + 0.004 : ST == 4 ? HR * cos(30) : HR * 1.03;

module xcyl(r, len, fn = 24) rotate([0, 90, 0]) cylinder(r = r, h = len, center = true, $fn = fn);
module octo(len, r) rotate([0, 90, 0]) rotate([0, 0, 22.5]) cylinder(r = r, h = len, center = true, $fn = 8);
module hexo(len, r) rotate([0, 90, 0]) rotate([0, 0, 30]) cylinder(r = r, h = len, center = true, $fn = 6);
module drum(len, r) rotate([0, 90, 0]) translate([0, 0, -len / 2]) softcyl(r, len, 0.022, 2, 24);
module wing2d() polygon([[0, -0.03], [0.035, -0.01], [0.065, 0.04], [0.08, 0.13], [0.058, 0.105], [0.052, 0.135],
                         [0.035, 0.09], [0.026, 0.11], [0.01, 0.065], [0, 0.06]]);

module head() {
    if (ST == 0) {
        P("body") octo(HL, HR);
        P(AP) for (s = [-1, 1]) translate([s * (HL / 2 + 0.011), 0, 0]) octo(0.022, HR * 1.04);
    }
    if (ST == 1 || ST == 7) {
        P("body") drum(HL, HR);
        P(AP) for (s = [-1, 1]) translate([s * HL * 0.28, 0, 0]) xcyl(HR * 1.03, 0.02, 24);
    }
    if (ST == 7) P(AP) for (s = [-1, 1]) mirror([0, s < 0 ? 1 : 0, 0]) translate([0, HR - 0.01, 0])
        rotate([90, 0, 90]) linear_extrude(0.018, center = true) wing2d();
    if (ST == 2) {
        P("body") { xcyl(HR * 0.72, HL * 0.5, 20);
            for (s = [-1, 1]) translate([s * HL * 0.35, 0, 0]) rotate([0, s * 90, 0])
                cylinder(r1 = HR * 0.72, r2 = HR, h = HL * 0.2, center = true, $fn = 20); }
        P(AP) for (s = [-1, 1]) translate([s * (HL / 2 - 0.012), 0, 0]) xcyl(HR, 0.024, 20);
        P(AP) xcyl(HR * 0.76, 0.03, 20);
    }
    if (ST == 3) {   // tapered block: wide waist, smaller square faces
        P("body") hull() {
            translate([0, 0, -HR]) soft(HL * 0.45, HR * 1.7, 2 * HR, 0.01, 0.008, 1);
            for (s = [-1, 1]) translate([s * (HL / 2 - 0.01), 0, 0]) cube([0.02, HR * 1.2, HR * 1.45], center = true);
        }
        P(AP) for (s = [-1, 1]) translate([s * (HL / 2 + 0.004), 0, 0]) rotate([0, 90, 0]) rotate(45)
            cylinder(r1 = HR * 0.9, r2 = HR * 0.75, h = 0.022, center = true, $fn = 4);
        P(AP) translate([0, 0, -HR - 0.004]) soft(0.03, HR * 1.7 + 0.008, 2 * HR + 0.008, 0.008, 0.004, 1);
    }
    if (ST == 5) {
        d = HR * 2;
        P("body") translate([0, 0, -HR]) soft(HL, d, 2 * HR, 0.012, 0.012, 2);
        P(AP) for (s = [-1, 1]) translate([s * (HL / 2 + 0.006), 0, -HR - 0.004]) soft(0.022, d + 0.008, 2 * HR + 0.008, 0.01, 0.005, 1);
    }
    if (ST == 4) {
        P("body") hexo(HL, HR);
        P(AP) for (s = [-1, 1]) translate([s * (HL / 2 + 0.008), 0, 0]) hexo(0.016, HR * 0.8);
        P(AP) hexo(0.03, HR * 1.04);
    }
    if (ST == 6) {
        P("body") hull() { xcyl(HR * 0.82, HL, 24); xcyl(HR, HL * 0.55, 24); }
        P(AP) for (s = [-1, 1]) translate([s * (HL / 2 - 0.012), 0, 0]) xcyl(HR * 0.86, 0.02, 24);
    }
    // glow inlays
    if (GP != "" && ST == 0) P(GP) octo(0.03, HR * 1.02);
    if (GP != "" && ST == 3) P(GP) for (s = [-1, 1]) translate([s * HL * 0.13, 0, 0]) rotate([90, 0, 0])
        cylinder(r = 0.02, h = HR * 1.7 + 0.012, center = true, $fn = 4);
}

module handle() translate([0, 0, hz - 0.004]) {
    P(HP) cylinder(r = hr, h = L, $fn = 12);
    P("body") for (z = [0.06 : (L > 0.5 ? 0.09 : 0.05) : L - 0.06]) translate([0, 0, z]) cylinder(r = hr + 0.003, h = 0.016, $fn = 12);
    P(AP) {
        cylinder(r1 = hr + 0.02, r2 = hr + 0.005, h = 0.03, $fn = 12);           // collar
        translate([0, 0, L - 0.012]) cylinder(r1 = hr + 0.002, r2 = hr + 0.009, h = 0.02, $fn = 12);
        translate([0, 0, L + 0.012]) sphere(r = hr + 0.01, $fn = 12);           // pommel
    }
    if (STRAP == 1) P("leather") translate([0, 0, L - 0.025]) rotate([0, 70, 0]) scale([1, 0.55, 1])
        rotate_extrude($fn = 16) translate([hr + 0.025, 0]) square([0.006, 0.014], center = true);
}

module hammer() { head(); handle(); }

// ---------------------------------------------------------------------------------------------
// v0 Octagonal Storm Hammer (hand-shaped war hammer, stands on its head like the other upright
// variants). Chamfered octagonal head with gold bands, a waisted neck flaring into a steel striking
// face on one side and a drooping steel beak on the other, a steel team-hexagon plate (body-colored
// chevron) on both faces, a gold socket with riveted steel langets, a tapering steel haft, a
// spiral-wrapped leather grip and a faceted gold pommel. No wrist strap, long haft, beak: a war
// hammer, not a "god hammer". Size kept: 0.264 x 0.481 x 0.144, pommel shape fits fx_hammer_rack.
// Parts: body (head, flare, chevrons), steel (face, beak, plates, langets, haft), gold, leather (grip).
// ---------------------------------------------------------------------------------------------
W_HZ = 0.0695;                        // head half-height (band flats), head center height
W_TOP = 0.481 - W_HZ;                 // pommel top above the head center

// chamfered octagonal prism along X, flats on top/bottom
module w_oct(x0, x1, rc, ch = 0.006) {
    module pr(a, b, r) translate([a, 0, 0]) rotate([0, 90, 0]) rotate([0, 0, 22.5]) cylinder(r = r, h = b - a, $fn = 8);
    hull() { pr(x0, x1, rc - ch); pr(x0 + ch, x1 - ch, rc); }
}
// chamfered octagonal prism along Z
module w_voct(z0, z1, rc, ch = 0.004) {
    module pr(a, b, r) translate([0, 0, a]) rotate([0, 0, 22.5]) cylinder(r = r, h = b - a, $fn = 8);
    hull() { pr(z0, z1, rc - ch); pr(z0 + ch, z1 - ch, rc); }
}
// thin rounded-rect slab across the head axis at x (height hz along Z, width wy along Y)
module w_slab(x, zc, hgt, wy, rc) translate([x, 0, zc]) rotate([0, 90, 0]) linear_extrude(0.003, center = true) rr2(hgt, wy, rc);
module w_rivet(r = 0.0065) scale([1, 1, 0.6]) sphere(r = r, $fn = 10);

module hammer0() {
    rc_core = 0.064 / cos(22.5);      // core flats at +-0.064
    rc_band = W_HZ / cos(22.5);       // band flats at +-0.072
    P("body") {
        w_oct(-0.074, 0.074, rc_core, 0.008);                                             // core
        hull() { w_oct(0.070, 0.076, 0.058 / cos(22.5), 0.002); w_oct(0.098, 0.106, 0.068 / cos(22.5), 0.003); } // flare
        hull() { w_oct(-0.086, -0.070, 0.056 / cos(22.5), 0.004); }                       // neck to the beak
        for (sy = [-1, 1]) translate([0, sy * 0.068, 0]) mirror([0, sy > 0 ? 1 : 0, 0]) rotate([90, 0, 0])   // chevrons
            linear_extrude(0.0035) scale(0.021) polygon([[-0.9, -0.25], [0, 0.45], [0.9, -0.25], [0.9, -0.75], [0, -0.05], [-0.9, -0.75]]);
    }
    P("steel") {
        w_oct(0.104, 0.132, 0.069 / cos(22.5), 0.010);                                    // striking face
        for (sy = [-1, 1]) translate([0, sy * 0.064, 0]) rotate([sy * -90, 0, 0])         // hexagon plates
            hull() { cylinder(r = 0.034, h = 0.002, $fn = 6); cylinder(r = 0.030, h = 0.005, $fn = 6); }
        hull() { w_slab(-0.082, 0, 0.084, 0.066, 0.016); w_slab(-0.110, -0.010, 0.042, 0.032, 0.010); }   // beak
        hull() { w_slab(-0.110, -0.010, 0.042, 0.032, 0.010); translate([-0.1255, 0, -0.027]) sphere(r = 0.0065, $fn = 10); }
        for (sy = [-1, 1]) translate([0, sy * 0.0215, 0.074]) hull() {                    // langets
            translate([0, 0, 0.004]) cube([0.016, 0.005, 0.008], center = true);
            translate([0, 0, 0.074]) scale([1, 1, 1.4]) rotate([90, 0, 0]) cylinder(r = 0.008, h = 0.005, center = true, $fn = 12);
        }
        hull() {                                                                          // tapering haft
            translate([0, 0, 0.070]) cylinder(r = 0.0195, h = 0.01, $fn = 16);
            translate([0, 0, 0.205]) cylinder(r = 0.0172, h = 0.01, $fn = 16);
        }
    }
    P("gold") {
        for (sx = [-1, 1]) translate([sx * 0.060, 0, 0]) w_oct(-0.011, 0.011, rc_band, 0.005);   // bands
        for (sx = [-1, 1], sy = [-1, 1]) translate([sx * 0.060, sy * W_HZ, 0]) rotate([sy * -90, 0, 0]) w_rivet(0.006);
                hull() { w_voct(0.058, 0.064, 0.036, 0.002); w_voct(0.086, 0.094, 0.027, 0.003); }   // socket
        for (sy = [-1, 1]) translate([0, sy * 0.024, 0.138]) rotate([sy * -90, 0, 0]) w_rivet(0.0055);
        w_voct(0.208, 0.222, 0.0235, 0.004);                                              // grip ring
        w_voct(W_TOP - 0.066, W_TOP - 0.054, 0.0225, 0.004);                              // end ring
        hull() {                                                                          // faceted pommel
            w_voct(W_TOP - 0.054, W_TOP - 0.051, 0.022, 0.001);
            w_voct(W_TOP - 0.042, W_TOP - 0.018, 0.0335, 0.0);
            w_voct(W_TOP - 0.004, W_TOP, 0.019, 0.0);
        }
    }
    P("leather") {
        translate([0, 0, 0.215]) cylinder(r = 0.0172, h = W_TOP - 0.060 - 0.215, $fn = 14); // grip core
        for (z = [0.228 : 0.0165 : W_TOP - 0.074]) translate([0, 0, z]) rotate([14, 0, 0])
            cylinder(r1 = 0.0198, r2 = 0.0212, h = 0.010, center = true, $fn = 14);           // spiral wrap
    }
}

// ---------------------------------------------------------------------------------------------
// Shared helpers for the hand-shaped variants 1, 3, 6, 7 (z = 0 is the floor, head axis X).
// ---------------------------------------------------------------------------------------------
// convex hull of a point list (faceted stone, crystals)
module m_rock(pts) hull() polyhedron(points = pts, faces = [[for (i = [0 : len(pts) - 1]) i]]);
// hexagonal crystal with a pointed tip, base at the origin, growing along +Z
module m_xtal(len, r) hull() {
    translate([0, 0, -0.004]) cylinder(r1 = r * 0.78, r2 = r, h = max(0.002, len - r * 1.6), $fn = 6);
    translate([0, 0, len - 0.001]) cylinder(r = r * 0.42, h = 0.001, $fn = 6);
}
// crystal placed at root p, tilted ay toward +X and ax toward -Y (degrees)
module m_xtal_at(p, ay, ax, len, r, spin = 0) translate(p) rotate([ax, ay, 0]) rotate(spin) m_xtal(len, r);
// chunky irregular stone ring around the Z axis (bevelled: narrow - wide - narrow)
module m_sband(z0, h, r, seed = 0) m_rock(concat(
    [for (i = [0 : 6]) let(a = i * 360 / 7 + seed * 17) (r * 0.84) * [cos(a), sin(a), 0] + [0, 0, z0]],
    [for (i = [0 : 6]) let(a = i * 360 / 7 + 26 + seed * 11, k = 0.93 + 0.07 * sin(a * 3 + seed * 50)) [r * k * cos(a), r * k * sin(a), z0 + h * (0.45 + 0.1 * cos(a * 2 + seed * 30))]],
    [for (i = [0 : 6]) let(a = i * 360 / 7 + 10 + seed * 23) (r * 0.82) * [cos(a), sin(a), 0] + [0, 0, z0 + h]]));
// twisted strand (helix tube) of a braided haft
module m_strand(z0, len, off, r, turns, a0 = 0, sl = 15, fn = 7) translate([0, 0, z0]) rotate(a0)
    linear_extrude(height = len, twist = -360 * turns, slices = ceil(turns * sl), convexity = 4, $fn = fn) translate([off, 0]) circle(r = r, $fn = fn);
// chamfered octagonal prism along Z (rings, collars)
module m_voct(z0, z1, rc, ch = 0.003) {
    module pr(a, b, r) translate([0, 0, a]) rotate([0, 0, 22.5]) cylinder(r = r, h = b - a, $fn = 8);
    hull() { pr(z0, z1, rc - ch); pr(z0 + ch, z1 - ch, rc); }
}
module m_rivet(r = 0.006) scale([1, 1, 0.6]) sphere(r = r, $fn = 8);

// ---------------------------------------------------------------------------------------------
// v3 Runestone Hammer (mystic): a chunky faceted grey stone head split open: the striking half is
// a glowing hero-coloured geode (crystal core, a big cluster bursting up and out of the end, small
// crystals on both faces), held by a broken stone corner below; wide glowing veins and geode
// windows run over both faces and the top of the stone half. The haft is two twisted strands
// (hero colour + leather) held by stone bands, topped by a hero-coloured crystal in a stone cup.
// Parts: stoneGrey (head, corner, socket, bands, cup), bodyGlow (geode, crystals, veins), body (strand, tip), leather (strand).
// ---------------------------------------------------------------------------------------------
// vein: chain of [x, z] points on the face y = sy * 0.064, square tube (width 2 * r) standing proud of the stone
module r_vein(q, sy, r = 0.0075) for (i = [0 : len(q) - 2]) hull() for (pt = [q[i], q[i + 1]])
    translate([pt[0], sy * 0.0625, pt[1]]) rotate([90, 0, 0]) rotate(45) cylinder(r = r, h = 0.019, center = true, $fn = 4);
module hammer3() {
    P("stoneGrey") {
        m_rock([[-0.118, -0.056, 0.000], [-0.122, 0.054, 0.000], [-0.060, -0.062, 0.000], [-0.050, 0.064, 0.000], [0.030, -0.058, 0.000], [0.034, 0.056, 0.000],
                [-0.138, -0.050, 0.030], [-0.140, 0.046, 0.026],
                [-0.140, -0.040, 0.075], [-0.137, 0.050, 0.070], [-0.100, -0.067, 0.060], [-0.110, 0.067, 0.070], [-0.030, -0.067, 0.040],
                [-0.020, 0.067, 0.075], [0.020, -0.064, 0.048], [0.022, 0.063, 0.042],
                [-0.132, -0.040, 0.112], [-0.130, 0.044, 0.106], [-0.080, -0.062, 0.122], [-0.070, 0.060, 0.124], [-0.020, -0.062, 0.110], [-0.012, 0.060, 0.114],
                [-0.105, -0.030, 0.134], [-0.110, 0.028, 0.130], [-0.050, -0.035, 0.136], [-0.040, 0.030, 0.136], [-0.016, -0.040, 0.126], [-0.020, 0.036, 0.127]]); // stone half
        m_rock([[0.070, -0.054, 0.000], [0.072, 0.056, 0.000], [0.124, -0.050, 0.000], [0.126, 0.048, 0.000],
                [0.074, -0.061, 0.030], [0.078, 0.060, 0.026], [0.142, -0.040, 0.024], [0.142, 0.044, 0.028],
                [0.132, -0.058, 0.044], [0.130, 0.060, 0.040], [0.100, -0.050, 0.052], [0.104, 0.050, 0.050]]);   // broken corner under the geode
        m_rock(concat([for (i = [0 : 6]) let(a = i * 360 / 7 + 8) [0.040 * cos(a), 0.040 * sin(a) * 0.95, 0.118]],
                      [for (i = [0 : 6]) let(a = i * 360 / 7 + 30) [0.031 * cos(a), 0.031 * sin(a), 0.166 + 0.004 * sin(a * 2)]])); // socket
        m_sband(0.298, 0.028, 0.027, 1);
        m_sband(0.452, 0.030, 0.028, 2);
        m_rock(concat([for (i = [0 : 5]) let(a = i * 60 + 15) [0.024 * cos(a), 0.024 * sin(a), 0.476]],
                      [for (i = [0 : 5]) let(a = i * 60 + 40) [0.026 * cos(a), 0.026 * sin(a), 0.494 + 0.003 * cos(a * 2)]])); // tip cup
    }
    P("bodyGlow") {
        m_rock([[0.008, -0.058, 0.004], [0.012, 0.058, 0.004], [0.100, -0.054, 0.004], [0.104, 0.052, 0.004],
                [-0.002, -0.060, 0.060], [0.002, 0.060, 0.058], [0.128, -0.046, 0.046], [0.130, 0.044, 0.054], [0.134, 0.000, 0.030],
                [-0.014, -0.050, 0.118], [-0.010, 0.050, 0.116], [0.088, -0.052, 0.102], [0.092, 0.048, 0.106], [0.122, -0.006, 0.094],
                [0.040, 0.000, 0.128]]);                                                                 // geode core
        // big cluster bursting up and out of the striking end
        m_xtal_at([0.050, 0.000, 0.060], 10, 0, 0.180, 0.026, 10);
        m_xtal_at([0.080, -0.018, 0.070], 36, 16, 0.130, 0.021, 25);
        m_xtal_at([0.070, 0.022, 0.074], 22, -20, 0.140, 0.020, 0);
        m_xtal_at([0.030, -0.020, 0.090], -10, 26, 0.110, 0.017, 40);
        m_xtal_at([0.024, 0.024, 0.092], -16, -24, 0.100, 0.016, 15);
        m_xtal_at([0.100, 0.010, 0.060], 58, -8, 0.074, 0.017, 5);
        m_xtal_at([0.100, -0.024, 0.040], 74, 14, 0.058, 0.015, 30);
        m_xtal_at([0.104, 0.026, 0.044], 80, -16, 0.054, 0.014, 12);
        // small crystals breaking out of both faces of the geode
        for (sy = [-1, 1]) {
            m_xtal_at([0.050, sy * 0.036, 0.040], 10, sy * -52, 0.036, 0.013, 20);
            m_xtal_at([0.086, sy * 0.034, 0.080], 28, sy * -48, 0.034, 0.012, 0);
            m_xtal_at([0.020, sy * 0.036, 0.084], -14, sy * -50, 0.032, 0.011, 40);
        }
        // wide veins and geode windows over both faces of the stone half
        for (sy = [-1, 1]) {
            r_vein([[0.008, 0.096], [-0.030, 0.104], [-0.070, 0.090], [-0.104, 0.100]], sy);
            r_vein([[0.010, 0.050], [-0.030, 0.034], [-0.062, 0.050]], sy);
            r_vein([[-0.030, 0.104], [-0.044, 0.070], [-0.062, 0.050], [-0.090, 0.030], [-0.112, 0.036]], sy, 0.0065);
            translate([-0.090, sy * 0.0615, 0.066]) rotate([90, 0, 0]) rotate(8) hull() {
                cylinder(r = 0.021, h = 0.012, center = true, $fn = 6); cylinder(r = 0.016, h = 0.019, center = true, $fn = 6); }
        }
        // veins over the top of the stone half, a small cluster poking out of it
        for (q = [[[-0.012, -0.030, 0.126], [-0.050, -0.010, 0.133], [-0.090, -0.022, 0.129], [-0.118, 0.004, 0.117]], [[-0.050, -0.010, 0.133], [-0.072, 0.026, 0.129]]])
            for (i = [0 : len(q) - 2]) hull() for (pt = [q[i], q[i + 1]])
                translate(pt) rotate(45) cylinder(r = 0.0075, h = 0.018, center = true, $fn = 4);
        // geode window + vein on the blunt stone end, so the owner color also reads from that side
        translate([-0.1305, 0.002, 0.066]) rotate([0, 90, 0]) rotate(12) hull() {
            cylinder(r = 0.027, h = 0.008, center = true, $fn = 6); cylinder(r = 0.021, h = 0.012, center = true, $fn = 6); }
        hull() for (pt = [[-0.1325, 0.010, 0.088], [-0.1245, -0.004, 0.114]]) translate(pt) rotate([0, 90, 0]) rotate(45) cylinder(r = 0.007, h = 0.012, center = true, $fn = 4);
        m_xtal_at([-0.088, -0.020, 0.120], -24, 18, 0.046, 0.012, 10);
        m_xtal_at([-0.080, 0.012, 0.122], -40, -18, 0.038, 0.011, 30);
    }
    P("leather") m_strand(0.150, 0.315, 0.0085, 0.0098, 2.6, 180);
    P("body") {
        m_strand(0.150, 0.315, 0.0085, 0.0098, 2.6, 0);
        // hero-coloured crystal tip in the stone cup (in `body`, not `bodyGlow`: every part gets one convex
        // collider, so the glowing part stays on the head and the haft's hull stays thin)
        translate([0, 0, 0.486]) m_xtal(0.063, 0.020);
    }
}

// ---------------------------------------------------------------------------------------------
// v1 Geode Hammer (mystic): the head is one big double-pointed glowing hero-coloured crystal with
// four big side crystals, held by a slim grey stone cradle with two stone claws; the haft alternates
// small stone rings and braids of two twisted strands (hero colour + leather); a hero-coloured
// crystal pommel bursts out of a stone cup at the top.
// Parts: bodyGlow (head crystals), stoneGrey (cradle, claws, socket, rings, cup), body (strand, pommel), leather (strand).
// ---------------------------------------------------------------------------------------------
G_R = 0.066; G_HC = 0.0725;          // crystal radius, head center height
module hammer1() {
    P("bodyGlow") translate([0, 0, G_HC]) {
        m_rock(concat([for (sx = [-1, 1], i = [0 : 5]) let(a = i * 60) [sx * 0.044, G_R * cos(a), G_R * sin(a)]],
                      [for (sx = [-1, 1], i = [0 : 5]) let(a = i * 60 + 30) [sx * 0.100, 0.018 * cos(a), 0.018 * sin(a)]]));                                  // double-pointed crystal
        for (s = [[0.034, 0.030, 38, -40, 0.062, 0.017], [-0.030, -0.030, -38, 40, 0.062, 0.017], [0.036, -0.028, 42, 36, 0.056, 0.016], [-0.034, 0.028, -40, -36, 0.056, 0.016],
                  [0.050, 0.000, 70, 0, 0.040, 0.014], [-0.050, 0.004, -68, 4, 0.040, 0.014]])
            translate([s[0], s[1], 0.020]) rotate([s[3], s[2], 0]) m_xtal(s[4], s[5]);              // side crystals
    }
    P("stoneGrey") {
        translate([0, 0, G_HC]) m_rock(concat(                                                       // slim cradle
            [for (sx = [-1, 1], i = [0 : 5]) let(a = i * 60 + 30 * (sx + 1) / 2 + 4) [sx * 0.010, 0.073 * cos(a), 0.073 * sin(a) * 0.98]],
            [for (sx = [-1, 1], i = [0 : 5]) let(a = i * 60 + 12) [sx * 0.019, 0.066 * cos(a), 0.068 * sin(a)]]));
        for (sx = [-1, 1]) translate([0, 0, G_HC]) m_rock([[sx * 0.016, -0.015, 0.060], [sx * 0.016, 0.015, 0.060], [sx * 0.014, -0.010, 0.075],
            [sx * 0.014, 0.010, 0.075], [sx * 0.070, -0.006, 0.030], [sx * 0.070, 0.006, 0.030], [sx * 0.073, 0, 0.039]]); // claws hugging the crystal
        m_rock(concat([for (i = [0 : 6]) let(a = i * 360 / 7) [0.034 * cos(a), 0.034 * sin(a), G_HC + 0.050]],
                      [for (i = [0 : 6]) let(a = i * 360 / 7 + 25) [0.025 * cos(a), 0.025 * sin(a), 0.170]])); // socket
        m_sband(0.244, 0.020, 0.023, 3);
        m_sband(0.354, 0.020, 0.023, 4);
        m_rock(concat([for (i = [0 : 6]) let(a = i * 360 / 7 + 5) [0.020 * cos(a), 0.020 * sin(a), 0.448]],
                      [for (i = [0 : 6]) let(a = i * 360 / 7 + 30) [0.029 * cos(a), 0.029 * sin(a), 0.472]],
                      [for (i = [0 : 6]) let(a = i * 360 / 7 + 12) [0.024 * cos(a), 0.024 * sin(a), 0.482]]));   // pommel cup
    }
    P("leather") for (z = [[0.166, 0.080], [0.262, 0.094], [0.372, 0.078]]) m_strand(z[0], z[1], 0.0075, 0.0088, z[1] / 0.045, 180, 12, 6);
    P("body") {
        for (z = [[0.166, 0.080], [0.262, 0.094], [0.372, 0.078]]) m_strand(z[0], z[1], 0.0075, 0.0088, z[1] / 0.045, 0, 12, 6);
        // crystal pommel (in `body` so the glowing part's convex collider stays on the head)
        translate([0, 0, 0.470]) {
            m_xtal(0.050, 0.020);
            rotate([0, 30, 30]) m_xtal(0.036, 0.013);
            rotate([0, -28, -40]) m_xtal(0.032, 0.012);
            rotate([24, 0, 160]) m_xtal(0.030, 0.011);
        }
    }
}

// ---------------------------------------------------------------------------------------------
// v6 Barrel-Head Mallet: bulging barrel head with gold hoops and rivets, bevelled gold end caps with
// a domed boss, a gold socket with nailed langets, a tapering wood haft, a spiral leather grip and
// a wood knob with a gold cap. Parts: body (barrel), gold, wood, leather.
// ---------------------------------------------------------------------------------------------
B_HC = 0.081;
function b_r(x) = 0.065 + 0.016 * (1 - pow(x / 0.108, 2));      // barrel radius along X
module hammer6() {
    translate([0, 0, B_HC]) {
        P("body") rotate([0, 90, 0]) rotate_extrude($fn = 24) polygon(concat([[0, -0.108]],
            [for (i = [0 : 8]) let(x = -0.108 + 0.216 * i / 8) [b_r(x), x]], [[0, 0.108]]));
        P("gold") {
            for (sx = [-1, 1]) translate([sx * 0.066, 0, 0]) rotate([0, 90, 0]) hull() {
                cylinder(r = b_r(0.066) + 0.001, h = 0.022, center = true, $fn = 20);
                cylinder(r = b_r(0.066) + 0.004, h = 0.016, center = true, $fn = 20);
            }
            for (sx = [-1, 1], a = [90, 270]) translate([sx * 0.066, 0, 0]) rotate([a, 0, 0]) translate([0, 0, b_r(0.066) + 0.003]) scale([1, 1, 0.6]) sphere(r = 0.006, $fn = 6);
            for (sx = [-1, 1]) translate([sx * 0.108, 0, 0]) rotate([0, sx * 90, 0]) {
                hull() { cylinder(r = 0.064, h = 0.003, $fn = 20); translate([0, 0, 0.006]) cylinder(r = 0.066, h = 0.003, $fn = 20);
                         translate([0, 0, 0.009]) cylinder(r = 0.058, h = 0.001, $fn = 20); }
                hull() { translate([0, 0, 0.006]) cylinder(r = 0.030, h = 0.002, $fn = 16); translate([0, 0, 0.014]) cylinder(r = 0.018, h = 0.002, $fn = 16); }
            }
        }
    }
    P("gold") {
        hull() { m_voct(0.150, 0.156, 0.034, 0.002); m_voct(0.178, 0.186, 0.025, 0.003); }        // socket
        for (sy = [-1, 1]) translate([0, sy * 0.022, 0.176]) hull() {                             // langets
            cube([0.014, 0.005, 0.006], center = true);
            translate([0, 0, 0.060]) scale([1, 1, 1.4]) rotate([90, 0, 0]) cylinder(r = 0.007, h = 0.005, center = true, $fn = 12);
        }
        for (sy = [-1, 1]) translate([0, sy * 0.025, 0.226]) rotate([sy * -90, 0, 0]) m_rivet(0.005);
        m_voct(0.318, 0.330, 0.0225, 0.004);
        m_voct(0.438, 0.448, 0.0215, 0.003);
        translate([0, 0, 0.466]) scale([1, 1, 0.7]) sphere(r = 0.019, $fn = 12);
    }
    P("wood") {
        hull() { translate([0, 0, 0.170]) cylinder(r = 0.0185, h = 0.01, $fn = 14); translate([0, 0, 0.315]) cylinder(r = 0.0165, h = 0.01, $fn = 14); }
        hull() { translate([0, 0, 0.446]) cylinder(r = 0.020, h = 0.004, $fn = 14); translate([0, 0, 0.458]) scale([1, 1, 0.8]) sphere(r = 0.024, $fn = 14); }
    }
    P("leather") {
        translate([0, 0, 0.326]) cylinder(r = 0.0165, h = 0.116, $fn = 10);
        for (z = [0.338 : 0.0155 : 0.430]) translate([0, 0, z]) rotate([14, 0, 0]) cylinder(r1 = 0.0192, r2 = 0.0205, h = 0.009, center = true, $fn = 10);
    }
}

// ---------------------------------------------------------------------------------------------
// v7 Winged Hammer: rounded drum head with gold bands and bevelled steel faces, a pair of layered
// three-feather gold wings rising from the head sides, a steel haft, a leather grip with gold
// rings and a gold teardrop pommel. Parts: body (head), gold (wings, bands, pommel), steel, leather.
// ---------------------------------------------------------------------------------------------
module feather(b, t, rb, rt, th, dx) translate([dx, 0, 0]) rotate([90, 0, 90]) translate([0, 0, -th / 2])
    softshape(th, 0.0028, 1) hull() { translate(b) circle(r = rb, $fn = 8); translate(t) circle(r = rt, $fn = 6); }
module hammer7() {
    hc = 0.067;
    translate([0, 0, hc]) {
        P("body") rotate([0, 90, 0]) translate([0, 0, -0.082]) softcyl(0.066, 0.164, 0.014, 3, 24);
        P("steel") for (sx = [-1, 1]) translate([sx * 0.082, 0, 0]) rotate([0, sx * 90, 0]) hull() {
            cylinder(r = 0.060, h = 0.004, $fn = 20); translate([0, 0, 0.009]) cylinder(r = 0.053, h = 0.004, $fn = 20); }
        P("gold") for (sx = [-1, 1]) translate([sx * 0.052, 0, 0]) rotate([0, 90, 0]) hull() {
            cylinder(r = 0.067, h = 0.018, center = true, $fn = 20); cylinder(r = 0.0695, h = 0.012, center = true, $fn = 20); }
        P("gold") for (sy = [-1, 1]) mirror([0, sy < 0 ? 1 : 0, 0]) {
            translate([0, 0, 0]) rotate([90, 0, 90]) translate([0, 0, -0.009]) softshape(0.018, 0.003, 1) hull() {   // wing root
                translate([0.050, 0.004]) circle(r = 0.022, $fn = 10); translate([0.088, 0.060]) circle(r = 0.020, $fn = 10); translate([0.066, 0.100]) circle(r = 0.015, $fn = 8); }
            feather([0.060, 0.000], [0.122, 0.068], 0.018, 0.010, 0.012, -0.004);
            feather([0.062, 0.010], [0.125, 0.114], 0.019, 0.011, 0.012, 0.0);
            feather([0.058, 0.020], [0.110, 0.160], 0.018, 0.011, 0.012, 0.004);
        }
    }
    P("steel") {
        for (sy = [-1, 1]) translate([0, sy * 0.021, hc + 0.060]) hull() {                       // langets
            cube([0.014, 0.005, 0.006], center = true);
            translate([0, 0, 0.060]) scale([1, 1, 1.4]) rotate([90, 0, 0]) cylinder(r = 0.007, h = 0.005, center = true, $fn = 12);
        }
        hull() { translate([0, 0, hc + 0.060]) cylinder(r = 0.0185, h = 0.01, $fn = 14); translate([0, 0, 0.300]) cylinder(r = 0.0165, h = 0.01, $fn = 14); }
    }
    P("gold") {
        hull() { m_voct(hc + 0.058, hc + 0.064, 0.032, 0.002); m_voct(hc + 0.082, hc + 0.090, 0.024, 0.003); }
        for (sy = [-1, 1]) translate([0, sy * 0.0235, hc + 0.112]) rotate([sy * -90, 0, 0]) m_rivet(0.005);
        m_voct(0.302, 0.315, 0.0225, 0.004);
        m_voct(0.418, 0.430, 0.022, 0.004);
        hull() { translate([0, 0, 0.428]) cylinder(r = 0.012, h = 0.002, $fn = 14); translate([0, 0, 0.448]) sphere(r = 0.019, $fn = 10);
                 translate([0, 0, 0.470]) cylinder(r = 0.002, h = 0.002, $fn = 8); }
    }
    P("leather") {
        translate([0, 0, 0.312]) cylinder(r = 0.0165, h = 0.110, $fn = 10);
        for (z = [0.322 : 0.0155 : 0.414]) translate([0, 0, z]) rotate([-14, 0, 0])
            cylinder(r1 = 0.0190, r2 = 0.0203, h = 0.009, center = true, $fn = 10);
    }
}

top = hz + L + 0.012 + hr + 0.01;    // pommel tip above head center
if (v == 0) armory_hammer0();
else if (v == 1) armory_hammer1();
else if (v == 3) shard_hammer3();
else if (v == 6) armory_hammer6();
else if (v == 7) armory_hammer7();
else if (POSE == 0) translate([0, 0, hz]) hammer();
else translate([-(top - HR) / 2, 0, HR * (ST == 2 || ST == 4 ? 1 : 1.03)]) rotate([0, 90, 0]) rotate([0, 0, 90]) hammer();

// ---------------------------------------------------------------------------------------------
// Armory restyle helpers: chunky low-poly construction with blunt ends and readable chamfers.
// ---------------------------------------------------------------------------------------------
module a_disc(q, t, c, fn = 8) let(r = max(0.002, q[2]), cc = min(c, r * 0.6, t * 0.45)) translate([q[0], q[1], 0]) hull() {
    cylinder(r = r - cc, h = t, center = true, $fn = fn);
    cylinder(r = r, h = t - 2 * cc, center = true, $fn = fn);
}
module a_chain(ch, t, c, fn = 8) for (i = [0 : len(ch) - 2]) hull() { a_disc(ch[i], t, c, fn); a_disc(ch[i + 1], t, c, fn); }
module a_box(w, d, h, c) hull() {
    cube([w - 2 * c, d - 2 * c, h], center = true);
    cube([w - 2 * c, d, h - 2 * c], center = true);
    cube([w, d - 2 * c, h - 2 * c], center = true);
}
// convex plate from a point list, chamfered on both faces; ins shrinks the outline first
module a_poly(pts, t, c, ins = 0) hull() {
    linear_extrude(t - 2 * c, center = true) offset(delta = -ins) polygon(pts);
    linear_extrude(t, center = true) offset(delta = -ins - c) polygon(pts);
}
// chamfered frustums along X / Y / Z with flats on the axes
module a_ring(r, fn) rotate(180 / fn) cylinder(r = max(0.001, r), h = 0.0002, center = true, $fn = fn);
module a_xo(x0, x1, r0, r1, ch = 0.003, fn = 8) hull() for (s = [[x0, r0 - ch], [x0 + ch, r0], [x1 - ch, r1], [x1, r1 - ch]])
    translate([s[0], 0, 0]) rotate([0, 90, 0]) a_ring(s[1], fn);
module a_yo(y0, y1, r0, r1, ch = 0.003, fn = 8) hull() for (s = [[y0, r0 - ch], [y0 + ch, r0], [y1 - ch, r1], [y1, r1 - ch]])
    translate([0, s[0], 0]) rotate([90, 0, 0]) a_ring(s[1], fn);
module a_zo(z0, z1, r0, r1, ch = 0.003, fn = 8) hull() for (s = [[z0, r0 - ch], [z0 + ch, r0], [z1 - ch, r1], [z1, r1 - ch]])
    translate([0, 0, s[0]]) a_ring(s[1], fn);
// blunt hexagonal crystal: root p, spun rz, tilted away from +Z
module a_xt(p, rz, tilt, len, r) translate(p) rotate([0, tilt, rz]) hull() {
    cylinder(r = r * 0.8, h = 0.001, $fn = 6);
    translate([0, 0, len * 0.62]) cylinder(r = r, h = 0.001, $fn = 6);
    translate([0, 0, len - 0.001]) cylinder(r = r * 0.52, h = 0.001, $fn = 6);
}

// ---------------------------------------------------------------------------------------------
// Armory restyle of demo variants 7, 6, 0, 1, 3: fat hafts, big socket blocks, three grip blocks and
// chunky pommels. v7 is now a wide hexagonal ram (no wings); v1/v3 keep stone + bodyGlow with
// a few large blunt crystals.
// ---------------------------------------------------------------------------------------------
module a_grip(z0, z1, r, n = 3) for (i = [0 : n - 1]) let(h = (z1 - z0) / n) a_zo(z0 + i * h + 0.002, z0 + (i + 1) * h - 0.002, r, r, 0.006);
module a_yh(y0, y1, r0, r1, ch = 0.006) hull() for (s = [[y0, r0 - ch], [y0 + ch, r0], [y1 - ch, r1], [y1, r1 - ch]])
    translate([0, s[0], 0]) rotate([90, 0, 0]) cylinder(r = s[1], h = 0.0002, center = true, $fn = 6);

module armory_hammer0() {
    hc = 0.0725;
    translate([0, 0, hc]) {
        P("body") {
            a_xo(-0.092, 0.092, 0.0750, 0.0750, 0.010);
            for (sy = [-1, 1]) translate([0, sy * 0.0725, 0]) rotate([90, 0, 0]) linear_extrude(0.003, center = true)
                scale(0.034) polygon([[-0.85, -0.25], [0, 0.48], [0.85, -0.25], [0.85, -0.78], [0, -0.05], [-0.85, -0.78]]);
        }
        P("steel") {
            a_xo(0.086, 0.132, 0.0785, 0.0660, 0.012);
            hull() { translate([-0.090, 0, 0]) a_box(0.012, 0.100, 0.112, 0.005); translate([-0.127, 0, -0.012]) a_box(0.010, 0.052, 0.054, 0.004); }
            for (sy = [-1, 1]) translate([0, sy * 0.0700, 0]) rotate([90, 0, 0]) rotate(30) a_disc([0, 0, 0.046], 0.006, 0.002, 6);
        }
        P("steel") for (sx = [-1, 1]) translate([sx * 0.074, 0, 0]) a_xo(-0.015, 0.015, 0.0795, 0.0795, 0.005);
    }
    P("steel") a_zo(0.138, 0.198, 0.042, 0.031, 0.008);
    P("gold") { a_zo(0.316, 0.338, 0.0350, 0.0350, 0.006); hull() { a_zo(0.424, 0.438, 0.031, 0.040, 0.004); a_zo(0.452, 0.481, 0.040, 0.025, 0.008); } }
    P("leather") { a_grip(0.336, 0.426, 0.0320); a_zo(0.190, 0.326, 0.0285, 0.0285, 0.002); }
}

function a_barrel(x) = 0.066 + 0.015 * (1 - pow(x / 0.104, 2));
module armory_hammer6() {
    hc = 0.081;
    translate([0, 0, hc]) {
        P("body") rotate([0, 90, 0]) rotate(15) rotate_extrude($fn = 12) polygon(concat([[0, -0.106]], [for (i = [0 : 4]) let(x = -0.106 + 0.212 * i / 4) [a_barrel(x), x]], [[0, 0.106]]));
        P("gold") for (sx = [-1, 1]) {
            translate([sx * 0.062, 0, 0]) a_xo(-0.019, 0.019, 0.0835, 0.0835, 0.006, 12);
            hull() { translate([sx * 0.103, 0, 0]) rotate([0, 90, 0]) a_ring(0.070, 12); translate([sx * 0.124, 0, 0]) rotate([0, 90, 0]) a_ring(0.045, 12); }
        }
    }
    P("gold") a_zo(0.150, 0.206, 0.044, 0.033, 0.008);
    P("wood") { a_zo(0.196, 0.326, 0.0290, 0.0270, 0.002); hull() { a_zo(0.428, 0.440, 0.030, 0.040, 0.004); a_zo(0.452, 0.479, 0.041, 0.026, 0.008); } }
    P("leather") { a_grip(0.338, 0.430, 0.0325); a_zo(0.318, 0.340, 0.0355, 0.0355, 0.006); }
}

module armory_hammer7() {
    hc = 0.0825;
    translate([0, 0, hc]) {
        P("body") a_yh(-0.092, 0.092, 0.0880, 0.0880, 0.010);
        P("steel") for (sy = [-1, 1]) translate([0, sy * 0.070, 0]) a_yh(-0.016, 0.016, 0.0950, 0.0950, 0.006);
        P("steel") for (sy = [-1, 1]) {
            hull() { translate([0, sy * 0.090, 0]) rotate([90, 0, 0]) cylinder(r = 0.078, h = 0.002, center = true, $fn = 6);
                     translate([0, sy * 0.118, 0]) rotate([90, 0, 0]) cylinder(r = 0.070, h = 0.002, center = true, $fn = 6); }
            hull() { translate([0, sy * 0.118, 0]) rotate([90, 0, 0]) cylinder(r = 0.052, h = 0.002, center = true, $fn = 6);
                     translate([0, sy * 0.1355, 0]) rotate([90, 0, 0]) cylinder(r = 0.042, h = 0.001, center = true, $fn = 6); }
        }
    }
    P("steel") a_zo(0.156, 0.214, 0.044, 0.032, 0.008);
    P("gold") { a_zo(0.316, 0.338, 0.0345, 0.0345, 0.006); hull() { a_zo(0.420, 0.432, 0.029, 0.038, 0.004); a_zo(0.444, 0.472, 0.039, 0.024, 0.008); } }
    P("leather") { a_grip(0.336, 0.422, 0.0315); a_zo(0.205, 0.326, 0.0280, 0.0280, 0.002); }
}

module armory_hammer1() {
    hc = 0.0645;
    translate([0, 0, hc]) {
        P("bodyGlow") {
            a_xo(-0.088, 0.088, 0.0660, 0.0660, 0.010, 6);
            for (sx = [-1, 1]) hull() { translate([sx * 0.086, 0, 0]) rotate([0, 90, 0]) a_ring(0.058, 6); translate([sx * 0.100, 0, 0]) rotate([0, 90, 0]) a_ring(0.034, 6); }
            a_xt([0.052, 0, 0.040], 0, 34, 0.052, 0.024);
            a_xt([-0.052, 0, 0.040], 180, 34, 0.052, 0.024);
        }
        P("stoneGrey") a_xo(-0.024, 0.024, 0.0730, 0.0730, 0.008, 6);
    }
    P("stoneGrey") {
        a_zo(0.116, 0.178, 0.044, 0.032, 0.008);
    }
    P("body") { a_zo(0.170, 0.242, 0.0290, 0.0290, 0.005); a_zo(0.346, 0.432, 0.0290, 0.0290, 0.005); a_xt([0, 0, 0.468], 0, 0, 0.0525, 0.029);
        hull() { a_zo(0.430, 0.442, 0.030, 0.040, 0.005); a_zo(0.452, 0.474, 0.040, 0.034, 0.006); } }
    P("leather") { a_zo(0.260, 0.328, 0.0315, 0.0315, 0.006); for (z = [0.240, 0.326]) a_zo(z, z + 0.022, 0.0345, 0.0345, 0.006); }
}

module armory_hammer3() {
    P("stoneGrey") {
        translate([-0.055, 0, 0.068]) a_box(0.170, 0.142, 0.136, 0.022);
        translate([0.092, 0, 0.024]) a_box(0.104, 0.136, 0.048, 0.013);
        a_zo(0.126, 0.190, 0.046, 0.033, 0.008);
    }
    P("bodyGlow") {
        translate([0.074, 0, 0.066]) a_box(0.116, 0.122, 0.092, 0.018);
        a_xt([0.066, 0.002, 0.092], 0, 8, 0.130, 0.040);
        a_xt([0.104, -0.024, 0.070], 330, 46, 0.082, 0.028);
        a_xt([0.100, 0.030, 0.072], 30, 40, 0.074, 0.025);
        for (sy = [-1, 1]) translate([0, sy * 0.0695, 0]) rotate([90, 0, 0])
            a_chain([[0.006, 0.100, 0.015], [-0.052, 0.072, 0.017], [-0.116, 0.092, 0.013]], 0.006, 0.002, 6);
    }
    P("body") { a_zo(0.186, 0.298, 0.0300, 0.0300, 0.005); a_xt([0, 0, 0.500], 0, 0, 0.0500, 0.030);
        hull() { a_zo(0.474, 0.484, 0.030, 0.038, 0.004); a_zo(0.492, 0.506, 0.038, 0.034, 0.005); } }
    P("leather") { a_zo(0.318, 0.410, 0.0325, 0.0325, 0.006); a_zo(0.430, 0.476, 0.0325, 0.0325, 0.006); for (z = [0.296, 0.408]) a_zo(z, z + 0.024, 0.0360, 0.0360, 0.006); }
}

// ---------------------------------------------------------------------------------------------
// v3 Shardstone Hammer (replaces the stone-box Runestone restyle; armory_hammer3 above is unused).
// Hangs head-down like the others. The head is two clusters of hand-carved stone chunks (3 big slabs +
// a few chips per side) floating a few millimetres apart around a glowing core orb; an inner glowing
// mass shows through every gap and seeps out toward the orb. A slim steel shaft ends in a spear point
// that hovers over the orb, with a hero-coloured crown and fins, a diamond gem set in a steel frame,
// a hero-coloured grip and a faceted pommel. Long shaft, no strap, no square brick head.
// Every chunk is its own part (stoneGrey_1..8) and the orb is bodyGlow_1, so the runtime animator
// (Runtime/Tidy/FloatingChunks.cs) can drift them; colliders stay on the rest pose (one hull per part).
// Parts: stoneGrey_1..8 (chunks, chips), bodyGlow (inner glow), bodyGlow_1 (orb), bodyGlow_2 (gem),
// steel (point, shaft, frame, pommel), body (crown, fins, grip, pommel band).
// ---------------------------------------------------------------------------------------------
// own part selector for the numbered pieces (P() only knows the shared names; colours are preview only)
module PS(n, col) if (part == n || part == "all") color(col) children();
SG = [0.58, 0.56, 0.66]; GL = [0.45, 0.95, 0.85];
function s_sum(q, i = 0) = i >= len(q) ? [0, 0] : q[i] + s_sum(q, i + 1);
// Carved chunk: convex outline q ([x, z] points) extruded along Y (thickness t around y0). Both faces are
// bevelled with two 30-degree facets (mid layer at 0.366 c), never one 45-degree chamfer (it would draw as a
// dashed crease under the ink pass). yaw turns it about Z around its own centre (moves only Y, keeps the gaps),
// sk shears the faces apart along X for a hand-cut look.
// chip = [front vertex, back vertex, amount]: that outline corner is pulled toward the centre on the face
// layers only, so the hull gets a big slanted chip facet there (front = -Y).
function s_pull(q, m, k, f) = [for (i = [0 : len(q) - 1]) i == k ? q[i] + (m - q[i]) * f : q[i]];
module s_chunk(q, t, c, y0 = 0, yaw = 0, sk = 0, chip = [-1, -1, 0]) {
    m = s_sum(q) / len(q);
    translate([m[0], y0, m[1]]) rotate([0, 0, yaw]) translate([-m[0], 0, -m[1]]) hull()
        for (s = [-1, 1], L = [[t / 2 - c, 0, 0], [t / 2 - 0.366 * c, 0.366 * c, 0.5], [t / 2, c, 1]])
            translate([s * sk * (L[1] / c), s * L[0], 0]) rotate([90, 0, 0])
                linear_extrude(0.0004, center = true) offset(delta = -L[1])
                    polygon(s_pull(q, m, s < 0 ? chip[0] : chip[1], chip[2] * L[2]));
}
module g_box(x0, x1, z0, z1, d) translate([(x0 + x1) / 2, 0, (z0 + z1) / 2]) cube([x1 - x0, d, z1 - z0], center = true);
module s_box(x0, x1, z0, z1, d) translate([(x0 + x1) / 2, 0, (z0 + z1) / 2]) a_box(x1 - x0, d, z1 - z0, min(0.006, d * 0.2));

// Pass 2: one rectangular head (0.274 x 0.168 x 0.140) split by 12-16 mm cracks into floating pieces: per side a
// striking face cut in two + an inner top and bottom block, a keystone under the core and two chips. A glowing inner
// mass fills the head and shows through every crack (front, top and both ends). Stone = stoneMoss (teal-grey).
H_C = 0.087;             // core orb centre (head centre) height
H_T = 0.140;             // stone depth (Y)
module h_piece(n, q, y0 = 0, yaw = 0, sk = 0, chip = [-1, -1, 0], t = H_T, c = 0.012) PS(n, SM) s_chunk(q, t, c, y0, yaw, sk, chip);
SM = [0.39, 0.55, 0.49];
module shard_hammer3() {
    // right side (+X)
    h_piece("stoneMoss_1", [[0.113, 0.100], [0.128, 0.096], [0.137, 0.106], [0.137, 0.160], [0.129, 0.169], [0.115, 0.166], [0.112, 0.130]], 0.002, 2, 0.002, [3, 5, 0.25]);
    h_piece("stoneMoss_2", [[0.113, 0.012], [0.124, 0.004], [0.136, 0.010], [0.137, 0.074], [0.128, 0.084], [0.114, 0.082], [0.112, 0.050]], -0.003, -2, -0.002, [2, 4, 0.25]);
    h_piece("stoneMoss_3", [[0.050, 0.108], [0.099, 0.120], [0.100, 0.162], [0.092, 0.170], [0.058, 0.170], [0.050, 0.158]], -0.002, -3, 0.003, [4, 2, 0.30]);
    h_piece("stoneMoss_4", [[0.050, 0.020], [0.060, 0.006], [0.100, 0.004], [0.100, 0.106], [0.050, 0.094]], 0.003, 3, -0.002, [2, 0, 0.25]);
    // left side (-X), cracks slanted the other way
    h_piece("stoneMoss_5", [[-0.112, 0.072], [-0.128, 0.066], [-0.137, 0.078], [-0.137, 0.158], [-0.130, 0.169], [-0.114, 0.168], [-0.112, 0.120]], -0.002, -2, -0.002, [4, 2, 0.25]);
    h_piece("stoneMoss_6", [[-0.112, 0.010], [-0.122, 0.004], [-0.136, 0.012], [-0.137, 0.046], [-0.128, 0.054], [-0.113, 0.056]], 0.003, 2, 0.002, [3, 1, 0.25]);
    h_piece("stoneMoss_7", [[-0.050, 0.094], [-0.100, 0.082], [-0.100, 0.164], [-0.090, 0.170], [-0.058, 0.170], [-0.050, 0.160]], 0.002, 3, -0.003, [3, 4, 0.30]);
    h_piece("stoneMoss_8", [[-0.050, 0.080], [-0.100, 0.068], [-0.100, 0.008], [-0.062, 0.004], [-0.050, 0.018]], -0.003, -3, 0.002, [2, 4, 0.25]);
    // keystone under the core
    h_piece("stoneMoss_9", [[-0.036, 0.008], [0.000, 0.002], [0.036, 0.008], [0.038, 0.032], [0.000, 0.036], [-0.038, 0.032]], 0, 0, 0, [4, 1, 0.20], 0.120, 0.010);
    // two chips hovering over the cracks (one in front, one behind)
    PS("stoneMoss_10", SM) {
        s_chunk([[0.064, 0.098], [0.080, 0.094], [0.086, 0.106], [0.074, 0.114], [0.062, 0.108]], 0.018, 0.003, -0.084, 8);
        s_chunk([[-0.066, 0.074], [-0.084, 0.070], [-0.088, 0.082], [-0.074, 0.090], [-0.064, 0.084]], 0.018, 0.003, 0.084, -8);
    }
    // inner glow mass: fills the head 14 mm behind the faces, shows through every crack
    PS("bodyGlow", GL) {
        g_box(0.054, 0.130, 0.012, 0.162, 0.112);
        g_box(-0.130, -0.054, 0.012, 0.162, 0.112);
        g_box(-0.044, 0.044, 0.010, 0.030, 0.100);
    }
    PS("bodyCore", GL) translate([0, 0, H_C]) rotate([0, 0, 18]) sphere(r = 0.040, $fn = 10);     // core orb
    PS("bodyGlow_2", GL) hull() {                                                                    // shaft gem
        translate([0, 0, 0.262]) cylinder(r = 0.001, h = 0.001, $fn = 4);
        translate([0, 0, 0.316]) cylinder(r = 0.031, h = 0.001, center = true, $fn = 4);
        translate([0, 0, 0.370]) cylinder(r = 0.001, h = 0.001, $fn = 4);
    }
    P("steel") {
        hull() {                                                                                     // spear point over the orb
            translate([0, 0, 0.133]) cylinder(r = 0.002, h = 0.001, $fn = 6);
            translate([0, 0, 0.152]) cylinder(r = 0.018, h = 0.001, $fn = 6);
            translate([0, 0, 0.168]) cylinder(r = 0.015, h = 0.001, $fn = 6);
        }
        a_zo(0.194, 0.392, 0.0170, 0.0185, 0);                                                       // shaft
        rotate([90, 0, 0]) linear_extrude(0.012, center = true) polygon([[0, 0.246], [0.044, 0.316], [0, 0.386], [-0.044, 0.316]]); // gem frame
        for (z = [0.384, 0.474]) a_zo(z, z + 0.010, 0.024, 0.024, 0);                                // grip rings
        a_zo(0.480, 0.508, 0.017, 0.017, 0);                                                         // neck
        hull() { a_zo(0.505, 0.507, 0.018, 0.018, 0); a_zo(0.515, 0.517, 0.028, 0.028, 0); }          // pommel
        hull() { a_zo(0.523, 0.525, 0.028, 0.028, 0); translate([0, 0, 0.546]) cylinder(r = 0.004, h = 0.001, $fn = 8); }
    }
    P("body") {
        hull() { a_zo(0.162, 0.166, 0.022, 0.023, 0); a_zo(0.176, 0.180, 0.034, 0.034, 0); a_zo(0.196, 0.200, 0.021, 0.021, 0); }  // crown
        for (sx = [-1, 1]) mirror([sx < 0 ? 1 : 0, 0, 0])                                            // fins toward the head
            rotate([90, 0, 0]) linear_extrude(0.010, center = true) polygon([[0.016, 0.198], [0.034, 0.182], [0.040, 0.161], [0.031, 0.166], [0.016, 0.172]]);
        for (i = [0 : 1]) let(z = 0.394 + i * 0.040) a_zo(z, z + 0.037, 0.022, 0.022, 0.004);        // grip blocks
        a_zo(0.516, 0.524, 0.0295, 0.0295, 0.002);                                                   // pommel band
    }
}