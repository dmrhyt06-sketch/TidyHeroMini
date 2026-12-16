// Family: blaster - the GUN mesh set of the energy_bow demo family (round 30, owner: "pistols / guns replace three of the bow
// cabinets"; v2 detail pass). BlockoutBuilder.Catalog: demo.json "altFamily" -> blaster_{v}__{part}.stl for Ember / Spark / Team;
// item ids stay energy_bow_{v}_{owner}. Cartoon-heroic energy blasters (archetypes only: hero / villain ray guns, silver-age ray
// guns, sci-fi pistols; no real firearm, no bullets / magazines, no licensed prop).
// Lying on the left side: barrel +X, top +Y, grip -Y, thickness Z (decorated right side +Z); bbox centred in XY.
// Kit: bv / bvr = convex outline plates with two-facet (30 / 60 deg) bevels (never one 45 deg chamfer: the ink pass dashes it),
// grip() = ergonomic grip with finger grooves, wrap bands, trim backstrap and steel pommel cap, guard() = rounded trigger loop,
// panel() = recessed suitDark side panel with a glowing window sunk 2 mm below it (glow framed by dark = reads at 3 m).
// No two parts share a face plane (zscan 0): every inlay is >= 1 mm proud or sunk.
include <../../lib/rounded.scad>
part = "all";
v = 0;
SC = 1.2;   // cartoon scale: modelled at real-pistol size, shown 1.2x (reads on the rack and in the hand)

// ---------------------------------------------------------------- kit
module bvc(t, c) hull() {   // children = ONE convex 2D outline
    linear_extrude(t - 2 * c, center = true) children();
    linear_extrude(t - 0.732 * c, center = true) offset(delta = -0.366 * c) children();
    linear_extrude(t, center = true) offset(delta = -c) children();
}
module bv(pts, t, c = 0.003) bvc(t, c) polygon(pts);
module bvr(pts, t, c = 0.003, r = 0.004) bvc(t, c) offset(r = r, $fn = 16) offset(delta = -r) polygon(pts);
// chamfered frustum along X (axis at y, z)
module xc(x0, x1, r0, r1, y = 0, ch = 0.0015, fn = 20, z = 0) translate([0, y, z]) hull()
    for (s = [[x0, r0 - ch], [x0 + ch, r0], [x1 - ch, r1], [x1, r1 - ch]]) translate([s[0], 0, 0]) rotate([0, 90, 0])
        rotate(180 / fn) cylinder(r = max(0.0004, s[1]), h = 0.0002, center = true, $fn = fn);
module xcyl(x0, x1, r, y = 0, fn = 16, z = 0) translate([x0, y, z]) rotate([0, 90, 0]) rotate(180 / fn) cylinder(r = r, h = x1 - x0, $fn = fn);
module hexz(x, y, r, h) translate([x, y, 0]) rotate(30) cylinder(r = r, h = h, center = true, $fn = 6);
module box(a, b) translate(a) cube(b - a);
function un(d) = d / norm(d);

// recessed side panel: cut (inside the body's difference) + parts. pp = panel outline, wp = glow window, fz = body face |z|
module panel_cut(pp, wp, fz) for (s = [-1, 1]) {
    translate([0, 0, s * (fz + 0.007)]) linear_extrude(0.020, center = true) offset(r = 0.002, $fn = 12) offset(delta = -0.002) polygon(pp);
    translate([0, 0, s * (fz + 0.001)]) linear_extrude(0.020, center = true) offset(delta = 0.0005) polygon(wp);
}
module panel(pp, wp, fz) for (s = [-1, 1]) {
    P("suitDark") translate([0, 0, s * (fz - 0.00475)]) linear_extrude(0.0065, center = true) difference() {
        offset(r = 0.0012, $fn = 12) offset(delta = -0.0020 - 0.0012) polygon(pp);
        offset(delta = -0.0004) polygon(wp);
    }
    P("bodyGlow") translate([0, 0, s * (fz - 0.00775)]) linear_extrude(0.0085, center = true) offset(delta = -0.0006) polygon(wp);
}
// trim accent line laid on a flat face (1.4 mm proud)
module accent(pp, fz) P("trim") for (s = [-1, 1]) translate([0, 0, s * (fz + 0.0002)]) linear_extrude(0.0024, center = true) polygon(pp);
// ergonomic grip from a convex quad [top front, bottom front, bottom back, top back]: palm swell on the back, finger grooves
// on the front, thin wrap lines across both faces, a trim backstrap (2 mm proud of the faces, 2.5 mm off the back) in two
// segments following the swell, a steel pommel cap
module grip(q, t, grooves = 3, wraps = 5, swell = 0.005) {
    tf = q[0]; bf = q[1]; bb = q[2]; tb = q[3];
    u = un(bf - tf); u2 = un(bb - tb);
    n = [-u[1], u[0]];          // front edge outward
    n2 = [u2[1], -u2[0]];       // back edge outward
    sw = tb + 0.55 * (bb - tb) + n2 * swell;
    P("suitDark") difference() {
        bvr([tf, bf, bb, sw, tb], t, 0.003, 0.005);
        for (i = [1 : grooves]) let(p = tf + (i / (grooves + 1)) * (bf - tf) + n * 0.0062)
            translate([p[0], p[1], 0]) cylinder(r = 0.0085, h = t + 0.01, center = true, $fn = 12);
        if (wraps > 0) for (i = [1 : wraps], s = [-1, 1]) let(f = 0.16 + 0.66 * (i - 0.5) / wraps, a = tf + f * (bf - tf), b = tb + f * (bb - tb),
                a2 = a + 0.3 * (a - b), b2 = b + 0.3 * (b - a), w = 0.0009 * u)
            translate([0, 0, s * t / 2]) linear_extrude(0.0024, center = true) polygon([a2 + w, b2 + w, b2 - w, a2 - w]);
    }
    P("trim") for (seg = [[tb - u2 * 0.004, sw], [sw, bb - u2 * 0.002]]) let(a = seg[0], c = seg[1], d = un(c - a), m = [d[1], -d[0]])
        bvc(t + 0.004, 0.0015) polygon([a + m * 0.0025, c + m * 0.0025, c - m * 0.007, a - m * 0.007]);
    // steel pommel cap, 1 mm wider than the grip on every side
    P("steel") bvc(t + 0.002, 0.0015) polygon([bf - u * 0.005 + n * 0.0012, bf + u * 0.006 + n * 0.0012, bb + u2 * 0.006 + n2 * 0.0012, bb - u2 * 0.005 + n2 * 0.0012]);
}
// rounded trigger loop round the convex opening q
module guard(q, w = 0.0045, t = 0.010) P("suitDark") linear_extrude(t, center = true) difference() {
    offset(r = w, $fn = 16) offset(r = 0.003, $fn = 12) offset(delta = -0.003) polygon(q);
    offset(r = 0.003, $fn = 12) offset(delta = -0.003) polygon(q);
}
// curved trigger blade hanging from (x, y)
module trigger(x, y, s = 1) P("steel") translate([x, y, 0]) linear_extrude(0.006, center = true) scale(s)
    polygon([[-0.003, 0.003], [0.004, 0.003], [0.004, -0.008], [0.0095, -0.017], [0.0055, -0.0205], [-0.003, -0.0095]]);

// [x0, x1, y0, y1, half thickness] = the kind's true bounds (placement centres on the mesh bounds; keep them in step)
BB = [[-0.1503, 0.2001, -0.1341, 0.0460, 0.0208],   // v0 Longshot Duelist
      [-0.2620, 0.2621, -0.1141, 0.0870, 0.0251],    // v1 Sunforge Carbine
      [0, 0, 0, 0, 0],
      [-0.1242, 0.1651, -0.1161, 0.0720, 0.0293],   // v3 Arc Drum Revolver
      [-0.1140, 0.1301, -0.1061, 0.0880, 0.0164],   // v4 Hexsight Smart Pistol
      [-0.0683, 0.1070, -0.0553, 0.0528, 0.0268]];   // v5 Pocket Zapper
b = BB[v];
CX = (b[0] + b[1]) / 2; CY = (b[2] + b[3]) / 2;
echo(GUN = v, SIZE = SC * [b[1] - b[0], b[3] - b[2], 2 * b[4]], CENTRE = [CX, CY]);

// ---------------------------------------------------------------------------------------------
// v1 Sunforge Carbine (0.52 m): bulky shoulder-fire blaster. Stepped receiver (lower + narrower upper), angled stock with a
// trim-ringed hex thumbhole + dark butt pad, recessed dark side panel with a long glowing cell window, glowing core behind
// three vents, top carry handle cradling a glowing power cell, finned steel shroud with glow bands, flared trim emitter dish
// with a glowing disc + prong between two big emitter fins; ergonomic grip + foregrip, rounded guard.
// ---------------------------------------------------------------------------------------------
module carbine() {
    LR = [[-0.152, -0.016], [0.085, -0.016], [0.098, -0.004], [0.098, 0.034], [-0.152, 0.034]];
    UR = [[-0.140, 0.030], [0.075, 0.030], [0.085, 0.040], [0.085, 0.052], [-0.125, 0.052], [-0.140, 0.044]];
    ST = [[-0.255, -0.060], [-0.230, -0.068], [-0.150, -0.018], [-0.150, 0.040], [-0.255, 0.030]];
    PP = [[-0.124, -0.010], [0.060, -0.010], [0.060, 0.027], [-0.124, 0.027]];
    WP = [[-0.104, 0.004], [0.036, 0.004], [0.042, 0.0095], [0.036, 0.015], [-0.104, 0.015], [-0.110, 0.0095]];
    P("body") difference() {
        union() { bv(LR, 0.044, 0.004); bv(UR, 0.032, 0.004); bv(ST, 0.034, 0.004); }
        hexz(-0.207, -0.010, 0.0160, 0.1);
        panel_cut(PP, WP, 0.022);
        for (x = [0.070, 0.079, 0.088]) hull() for (y = [0.003, 0.025]) translate([x, y, 0]) cylinder(r = 0.0028, h = 0.1, center = true, $fn = 10);
    }
    panel(PP, WP, 0.022);
    accent([[-0.118, 0.0405], [0.066, 0.0405], [0.066, 0.0435], [-0.118, 0.0435]], 0.016);
    P("trim") difference() { hexz(-0.207, -0.010, 0.0205, 0.038); hexz(-0.207, -0.010, 0.0145, 0.05); }
    P("suitDark") bv([[-0.262, -0.0615], [-0.249, -0.0665], [-0.248, 0.0345], [-0.262, 0.0315]], 0.038, 0.003);   // butt pad
    // glowing core seen through the vents
    P("bodyGlow") box([0.064, 0.000, -0.009], [0.094, 0.028, 0.009]);
    // carry handle + power cell
    P("steel") {
        bv([[-0.107, 0.048], [-0.091, 0.048], [-0.094, 0.082], [-0.106, 0.082]], 0.014, 0.002);
        bv([[0.040, 0.048], [0.056, 0.048], [0.053, 0.082], [0.041, 0.082]], 0.014, 0.002);
        bv([[-0.113, 0.077], [0.059, 0.077], [0.056, 0.087], [-0.110, 0.087]], 0.017, 0.002);
    }
    P("suitDark") { xc(-0.091, -0.079, 0.0112, 0.0112, 0.0645, 0.0015, 12); xc(0.029, 0.041, 0.0112, 0.0112, 0.0645, 0.0015, 12); }
    P("bodyGlow") xc(-0.081, 0.031, 0.0085, 0.0085, 0.0645, 0.001, 16);
    // shroud, fins, glow bands
    P("steel") {
        xc(0.090, 0.200, 0.019, 0.019, 0.020, 0.002, 16);
        for (x = [0.104, 0.124, 0.144, 0.164]) xc(x, x + 0.006, 0.026, 0.026, 0.020, 0.0012, 12);
        xc(0.198, 0.213, 0.0225, 0.0225, 0.020, 0.0015, 16);
        bv([[0.199, 0.037], [0.212, 0.037], [0.246, 0.046], [0.250, 0.053], [0.214, 0.053]], 0.006, 0.0015);
        bv([[0.199, 0.003], [0.212, 0.003], [0.246, -0.006], [0.250, -0.013], [0.214, -0.013]], 0.006, 0.0015);
    }
    P("bodyGlow") for (x = [0.112, 0.132, 0.152]) xc(x, x + 0.009, 0.0207, 0.0207, 0.020, 0.0008, 12);
    P("trim") difference() { xc(0.211, 0.244, 0.0175, 0.0255, 0.020, 0.0015, 16); xc(0.218, 0.2445, 0.0125, 0.0215, 0.020, 0.0003, 16); }
    P("bodyGlow") { xc(0.215, 0.224, 0.0138, 0.0138, 0.020, 0.0010, 12); xc(0.222, 0.262, 0.0070, 0.0015, 0.020, 0.0005, 12); }
    grip([[-0.055, -0.012], [-0.068, -0.108], [-0.108, -0.100], [-0.092, -0.012]], 0.030, 3, 3);
    grip([[0.075, -0.012], [0.071, -0.082], [0.049, -0.082], [0.045, -0.012]], 0.026, 2, 0);
    guard([[-0.052, -0.010], [0.020, -0.010], [0.020, -0.020], [0.008, -0.042], [-0.050, -0.042]], 0.0045, 0.012);
    trigger(0.000, -0.016);
}

// ---------------------------------------------------------------------------------------------
// v0 Longshot Duelist (0.36 m): elegant long-barrel duelling blaster. Short sculpted frame with a tapered hood, recessed dark
// panel with a glow line, long steel barrel carrying a stack of six glowing coil rings between dark spacers, flared steel bell
// muzzle with a trim crown, a glowing disc + prong inside; hammer spur, long raked grip, rounded guard.
// ---------------------------------------------------------------------------------------------
module duelist() {
    LF = [[-0.135, 0.000], [0.010, 0.000], [0.018, 0.008], [0.018, 0.026], [-0.120, 0.032], [-0.140, 0.022]];
    HD = [[-0.125, 0.024], [0.000, 0.024], [0.030, 0.029], [0.030, 0.034], [-0.110, 0.040], [-0.128, 0.034]];
    PP = [[-0.112, 0.004], [-0.012, 0.004], [-0.012, 0.022], [-0.112, 0.022]];
    WP = [[-0.098, 0.010], [-0.026, 0.010], [-0.023, 0.013], [-0.026, 0.016], [-0.098, 0.016], [-0.101, 0.013]];
    P("body") difference() { union() { bv(LF, 0.030, 0.003); bv(HD, 0.022, 0.003); } panel_cut(PP, WP, 0.015); }
    panel(PP, WP, 0.015);
    accent([[-0.104, 0.0335], [0.008, 0.0290], [0.008, 0.0305], [-0.104, 0.0350]], 0.011);
    P("steel") {
        xc(0.010, 0.170, 0.0085, 0.0085, 0.016, 0.001, 16);
        xc(0.032, 0.142, 0.0110, 0.0110, 0.016, 0.001, 16);
        difference() { xc(0.158, 0.192, 0.0100, 0.0200, 0.016, 0.0015, 16); xc(0.168, 0.1935, 0.0060, 0.0165, 0.016, 0.0003, 16); }
        bv([[-0.130, 0.026], [-0.118, 0.034], [-0.140, 0.046], [-0.150, 0.041]], 0.010, 0.0015);
        bv([[0.020, 0.033], [0.028, 0.033], [0.026, 0.041], [0.022, 0.041]], 0.006, 0.001);
    }
    P("bodyGlow") {
        for (x = [0.040, 0.058, 0.076, 0.094, 0.112, 0.130]) xc(x, x + 0.007, 0.0145, 0.0145, 0.016, 0.0012, 16);
        xc(0.170, 0.176, 0.0062, 0.0062, 0.016, 0.0006, 16);
        xc(0.174, 0.200, 0.0045, 0.0012, 0.016, 0.0004, 12);
    }
    P("suitDark") for (x = [0.034, 0.046, 0.064, 0.082, 0.100, 0.118, 0.136]) xc(x, x + (x < 0.04 || x > 0.13 ? 0.007 : 0.013), 0.0128, 0.0128, 0.016, 0.0008, 16);
    P("trim") difference() { xc(0.1905, 0.1985, 0.0212, 0.0212, 0.016, 0.0012, 16); xcyl(0.18, 0.21, 0.0155, 0.016, 16); }
    grip([[-0.085, 0.002], [-0.108, -0.128], [-0.148, -0.120], [-0.132, 0.002]], 0.028, 3, 5);
    guard([[-0.083, 0.002], [-0.012, 0.002], [-0.012, -0.010], [-0.024, -0.034], [-0.080, -0.034]], 0.0042, 0.010);
    trigger(-0.032, 0.000);
}

// ---------------------------------------------------------------------------------------------
// v3 Arc Drum Revolver (0.29 m): open frame (rear frame, front frame, top + bottom straps) round a big fluted steel drum twice the
// frame's thickness, glowing strips in the six flutes and six glowing cell faces in front; heavy barrel with a slotted vent rib
// and a body-colour under-lug, trim crown with a glowing emitter + prong; recessed dark panel with a hexagon glow window, big
// hammer spur, ergonomic grip, rounded guard.
// ---------------------------------------------------------------------------------------------
module revolver() {
    DY = 0.024; DR = 0.0295;
    FR = [[-0.105, -0.010], [-0.034, -0.010], [-0.034, 0.062], [-0.085, 0.058], [-0.112, 0.034]];
    FF = [[0.036, -0.006], [0.058, 0.004], [0.058, 0.052], [0.036, 0.0605]];
    PP = [[-0.098, 0.004], [-0.042, 0.004], [-0.042, 0.044], [-0.098, 0.044]];
    WP = [for (k = [0 : 5]) [-0.070 + 0.0105 * cos(60 * k), 0.024 + 0.0105 * sin(60 * k)]];
    P("body") difference() {
        union() {
            bv(FR, 0.032, 0.003); bv(FF, 0.032, 0.003);
            bv([[-0.036, 0.0545], [0.038, 0.0545], [0.038, 0.0605], [-0.036, 0.0625]], 0.022, 0.002);
            bv([[-0.036, -0.013], [0.038, -0.009], [0.038, -0.0068], [-0.036, -0.0068]], 0.026, 0.002);
            bv([[0.056, 0.009], [0.115, 0.013], [0.115, 0.021], [0.056, 0.021]], 0.016, 0.002);   // under-lug
        }
        panel_cut(PP, WP, 0.016);
    }
    panel(PP, WP, 0.016);
    accent([[-0.084, 0.0480], [-0.044, 0.0495], [-0.044, 0.0520], [-0.084, 0.0505]], 0.016);
    P("steel") {
        difference() {
            xc(-0.033, 0.033, DR, DR, DY, 0.004, 24);
            for (k = [0 : 5]) let(a = 60 * k) translate([0, DY + 0.0318 * sin(a), 0.0318 * cos(a)]) rotate([0, 90, 0]) cylinder(r = 0.0078, h = 0.052, center = true, $fn = 12);
            for (k = [0 : 5]) let(a = 30 + 60 * k) translate([0.033, DY + 0.0150 * sin(a), 0.0150 * cos(a)]) rotate([0, 90, 0]) cylinder(r = 0.0056, h = 0.008, center = true, $fn = 10);
        }
        xc(0.030, 0.0375, 0.0050, 0.0050, DY, 0.0008, 12);    // axle
        bv([[0.056, 0.016], [0.148, 0.020], [0.148, 0.044], [0.056, 0.046]], 0.022, 0.003);
        difference() {
            bv([[0.060, 0.044], [0.146, 0.042], [0.146, 0.050], [0.060, 0.052]], 0.010, 0.0015);
            for (x = [0.070 : 0.014 : 0.142]) box([x - 0.0035, 0.0465, -0.02], [x + 0.0035, 0.06, 0.02]);
        }
        bv([[-0.090, 0.050], [-0.074, 0.056], [-0.108, 0.072], [-0.120, 0.066]], 0.012, 0.0015);   // hammer spur
    }
    P("bodyGlow") {
        for (k = [0 : 5]) let(a = 60 * k) translate([0, DY + 0.0245 * sin(a), 0.0245 * cos(a)]) rotate([0, 90, 0]) cylinder(r = 0.0046, h = 0.048, center = true, $fn = 10);
        for (k = [0 : 5]) let(a = 30 + 60 * k) translate([0.0315, DY + 0.0150 * sin(a), 0.0150 * cos(a)]) rotate([0, 90, 0]) cylinder(r = 0.0048, h = 0.004, center = true, $fn = 10);
        xc(0.149, 0.1545, 0.0080, 0.0080, 0.032, 0.0006, 16);
        xc(0.153, 0.165, 0.0050, 0.0015, 0.032, 0.0004, 12);
    }
    P("trim") difference() { xc(0.145, 0.158, 0.0175, 0.0175, 0.032, 0.0018, 16); xcyl(0.14, 0.17, 0.0085, 0.032, 16); }
    grip([[-0.072, -0.010], [-0.085, -0.110], [-0.122, -0.102], [-0.108, -0.010]], 0.030, 3, 4);
    guard([[-0.070, -0.006], [-0.012, -0.006], [-0.012, -0.016], [-0.024, -0.040], [-0.066, -0.040]], 0.0045, 0.011);
    trigger(-0.028, -0.010);
}

// ---------------------------------------------------------------------------------------------
// v4 Hexsight Smart Pistol (0.25 m): angular cyberpunk pistol. Wedge slide with a stepped top plate, rear + front serrations and a
// full-length side light slit (dark liner, glowing bar), dark polymer frame, notched accessory rail, ported steel compensator with
// a glowing emitter; hexagon holo-sight (steel frame, trim rim, glowing lens) on a steel mount; angular grip with wrap bands.
// ---------------------------------------------------------------------------------------------
module smartpistol() {
    SL = [[-0.112, 0.006], [0.104, 0.006], [0.122, 0.018], [0.118, 0.036], [-0.100, 0.042], [-0.114, 0.032]];
    SLIT = [[-0.072, 0.0155], [0.094, 0.0155], [0.098, 0.0195], [0.094, 0.0235], [-0.072, 0.0235], [-0.076, 0.0195]];
    GLOW = [[-0.068, 0.0175], [0.090, 0.0175], [0.0925, 0.0195], [0.090, 0.0215], [-0.068, 0.0215], [-0.0705, 0.0195]];
    P("body") difference() {
        union() { bv(SL, 0.030, 0.0045); bv([[-0.095, 0.036], [0.080, 0.034], [0.090, 0.040], [-0.088, 0.046]], 0.020, 0.003); }
        for (s = [-1, 1]) translate([0, 0, s * 0.0155]) linear_extrude(0.012, center = true) polygon(SLIT);
        for (x = [-0.098 : 0.008 : -0.066], s = [-1, 1]) translate([0, 0, s * 0.0175]) linear_extrude(0.008, center = true) polygon([[x - 0.0018, 0.026], [x + 0.0018, 0.026], [x + 0.0018, 0.05], [x - 0.0018, 0.05]]);
        for (x = [0.064 : 0.008 : 0.096], s = [-1, 1]) translate([0, 0, s * 0.0175]) linear_extrude(0.008, center = true) polygon([[x - 0.0016, 0.026], [x + 0.0016, 0.026], [x + 0.0016, 0.05], [x - 0.0016, 0.05]]);
    }
    P("suitDark") {
        for (s = [-1, 1]) translate([0, 0, s * 0.0080]) linear_extrude(0.0060, center = true) offset(delta = -0.0004) polygon(SLIT);
        bv([[-0.105, -0.004], [0.070, -0.004], [0.082, 0.008], [-0.110, 0.008]], 0.026, 0.0025);
    }
    P("bodyGlow") for (s = [-1, 1]) translate([0, 0, s * 0.0100]) linear_extrude(0.0060, center = true) polygon(GLOW);
    accent([[-0.058, 0.0298], [0.056, 0.0292], [0.056, 0.0312], [-0.058, 0.0318]], 0.015);
    P("steel") {
        difference() {
            bv([[0.036, -0.0115], [0.080, -0.0115], [0.080, -0.002], [0.036, -0.002]], 0.018, 0.0015);
            for (x = [0.042 : 0.008 : 0.076]) box([x - 0.002, -0.014, -0.02], [x + 0.002, -0.0090, 0.02]);
        }
        difference() {
            xc(0.106, 0.130, 0.0135, 0.0135, 0.021, 0.002, 16);
            for (x = [0.112, 0.118]) box([x - 0.0016, 0.012, -0.02], [x + 0.0016, 0.040, 0.02]);
            xcyl(0.124, 0.140, 0.0085, 0.021, 16);
        }
        bv([[-0.026, 0.044], [0.026, 0.044], [0.020, 0.0545], [-0.020, 0.0545]], 0.018, 0.002);
        difference() { hexz(0, 0.068, 0.0185, 0.010); hexz(0, 0.068, 0.0130, 0.02); }
    }
    P("trim") difference() { hexz(0, 0.068, 0.0200, 0.0064); hexz(0, 0.068, 0.0170, 0.02); }
    P("bodyGlow") { hexz(0, 0.068, 0.0134, 0.0040); xc(0.125, 0.1285, 0.0080, 0.0080, 0.021, 0.0006, 16); }
    grip([[-0.050, -0.002], [-0.062, -0.100], [-0.108, -0.094], [-0.098, -0.002]], 0.028, 3, 6);
    guard([[-0.048, 0.000], [0.018, 0.000], [0.018, -0.010], [0.006, -0.034], [-0.044, -0.036]], 0.0042, 0.012);
    trigger(-0.012, -0.004);
}

// ---------------------------------------------------------------------------------------------
// v5 Pocket Zapper (0.17 m): chunky retro ray gun. Bulbous body (two flattened spheres) with a glowing hexagon gem (bodyCore) in
// a trim bezel, steel neck with three cooling fins and glowing rings between them, a flared trim dish emitter holding a glowing
// orb, a steel antenna with a glowing tip; rounded bird's-head grip with a trim backstrap and a steel pommel ball; spur trigger.
// ---------------------------------------------------------------------------------------------
module zapper() {
    P("body") difference() {
        hull() {
            translate([-0.030, 0.024, 0]) scale([1, 0.75, 0.62]) sphere(r = 0.030, $fn = 16);
            translate([0.025, 0.026, 0]) scale([1, 0.8, 0.62]) sphere(r = 0.020, $fn = 16);
        }
        hexz(-0.026, 0.026, 0.0105, 0.1);
    }
    P("trim") difference() { hexz(-0.026, 0.026, 0.0130, 0.043); hexz(-0.026, 0.026, 0.0098, 0.05); }
    P("bodyCore") translate([-0.026, 0.026, 0]) hull() for (z = [-1, 1]) {
        translate([0, 0, z * 0.0170]) rotate(30) cylinder(r = 0.0098, h = 0.0002, center = true, $fn = 6);
        translate([0, 0, z * 0.0212]) rotate(30) cylinder(r = 0.0040, h = 0.0002, center = true, $fn = 6);
    }
    P("steel") {
        xc(0.036, 0.082, 0.0100, 0.0100, 0.026, 0.001, 16);
        for (x = [0.045, 0.056, 0.067]) xc(x, x + 0.005, 0.0200, 0.0200, 0.026, 0.0010, 16);
        xcyl(0.088, 0.1045, 0.0020, 0.026, 10);
    }
    P("bodyGlow") {
        for (x = [0.0505, 0.0615]) xc(x, x + 0.005, 0.0140, 0.0140, 0.026, 0.0008, 16);
        translate([0.089, 0.026, 0]) sphere(r = 0.0100, $fn = 16);
        translate([0.1040, 0.026, 0]) sphere(r = 0.0030, $fn = 10);
    }
    P("trim") difference() { xc(0.076, 0.098, 0.0120, 0.0270, 0.026, 0.0012, 24); xc(0.080, 0.0985, 0.0080, 0.0235, 0.026, 0.0003, 24); }
    // grip: rounded bird's head
    // grip: slim rounded bird's head in the hero trim (retro "ivory" handle), two finger grooves, thin wrap lines, a suitDark
    // backstrap following the back curve, steel pommel ball
    P("trim") difference() {
        bvc(0.022, 0.0028) hull() { translate([-0.024, 0.012]) circle(r = 0.007, $fn = 16); translate([-0.050, 0.013]) circle(r = 0.007, $fn = 16);
            translate([-0.036, -0.032]) circle(r = 0.008, $fn = 16); translate([-0.058, -0.040]) circle(r = 0.008, $fn = 16); }
        for (y = [-0.008, -0.021]) translate([-0.0215 + y * 0.30, y, 0]) cylinder(r = 0.0068, h = 0.04, center = true, $fn = 12);
        for (y = [-0.010, -0.020, -0.030], s = [-1, 1]) translate([0, 0, s * 0.011]) linear_extrude(0.0024, center = true)
            polygon([[-0.07, y - 0.0009], [-0.01, y - 0.0009 + 0.006], [-0.01, y + 0.0009 + 0.006], [-0.07, y + 0.0009]]);
    }
    P("suitDark") bvc(0.0255, 0.0012) hull() { translate([-0.0545, 0.011]) circle(r = 0.0048, $fn = 10); translate([-0.0635, -0.036]) circle(r = 0.0048, $fn = 10); }
    P("steel") translate([-0.053, -0.047, 0]) scale([1, 1, 0.9]) sphere(r = 0.0085, $fn = 16);
    trigger(0.002, 0.008, 0.8);
}

scale(SC) translate([-CX, -CY, b[4]]) {
    if (v == 1) carbine();
    if (v == 0) duelist();
    if (v == 3) revolver();
    if (v == 4) smartpistol();
    if (v == 5) zapper();
}
