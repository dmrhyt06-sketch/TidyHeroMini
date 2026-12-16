// rc_kit - the reception (lobby, x -7..7, z -9..1; cream / walnut, warm). Each rc_<name>.scad includes this and calls one
// module (see gen_rooms.ps1); export with export_armory.ps1 (insets flush part faces).
// Owner: "detailed like the other rooms, but simple and minimal; few models, and big". Few, large, calm shapes.
// Same rules as arm_kit / tr_kit / hb_kit: origin bottom center (wall pieces: on the wall face), front -Y, two 30-degree
// facets instead of 45-degree bevels, round parts 12+ sides. No lettering.
// Paint (ReceptionMaterial in Unity): suitDark = walnut, rubber = deep walnut (kicks, reveals, inner panel), accent =
// travertine, paintSteel = warm cream panel / backer, cream, gold = brass, fabricTeal = caramel leather, paintTeam = Team
// violet (emblem), ledWhite = warm light line, screen = monitor, metal = steel; plants: tree_lib parts (wood, plant,
// leafDark, leafLight, stoneDark, stoneLight).
include <tr_kit.scad>
include <tree_lib.scad>

// ---------- shared ----------
module rsector(b0, b1, fn = 96) rotate(270 + b0) rotate_extrude(angle = b1 - b0, $fn = fn) children();   // bearing 0 = -Y
module rrz(r0, r1, z0, z1) translate([r0, z0]) square([r1 - r0, z1 - z0]);
module rat(b, r, z = 0) rotate(b) translate([0, -r, z]) children();                                     // front (outward) = -Y
// profile corner with two 30-degree facets: from (x0, y1) round to (x1, y0) - for 2D profiles
function bev(cx, cy, k, a0) = [for (t = [a0, a0 + 30, a0 + 60, a0 + 90]) [cx + k * cos(t), cy + k * sin(t)]];
module team2(s = 1) scale(s) e_team();

// ============================ reception desk (focal) ============================
// A shallow arc (radius 4.2 round a centre 3.2 m behind the origin) between two travertine end drums at bearings +-36:
// chord ~5.6 m, front bulging toward the elevator. Layered front: dark toe kick, travertine fluted fascia between walnut
// pilasters, a brass band, a warm light line under the travertine ledge (1.1-1.17 m). Behind the front upstand a lower walnut
// work surface (0.76 m, cream leather top) closed down to the floor: no well. Hall side: recessed deep-walnut panels in a
// walnut frame, brass line, travertine plinth, warm strip under the worktop overhang. Inlaid Team medallion, monitor, bell.
// END JOINTS (owner: "the models overlap"; the ledge ran through the drum cap): the drums (r DR, centre radius DRC) enclose the
// whole arc section (r 3.23..4.29), every arc part is cut back to the drum with a DGAP reveal (`dcut`), and the drum stands
// DTOP above the ledge with its cap there, so the arcs die into the drum's side; no part passes through another.
RC = 3.2; RO = 4.2; RI = 3.3; DA = 36;
DRC = 3.76; DR = 0.55; DGAP = 0.012; DTOP = 1.24;      // drum centre radius, drum radius, reveal, drum top (ledge top 1.17)
BAY = 12;                                             // five equal bays: edges +-30, +-18, +-6 (the drums start at ~+-31)
PIL = [-18, -6, 6, 18];                               // pilasters (front) / stiles (back)
FLUTES = 7;                                           // evenly spaced flutes per side bay, edge to edge
module dcut(e = 0) difference() { children(); for (s = [-1, 1]) rat(s * DA, DRC) translate([0, 0, -0.05]) cylinder(r = DR + DGAP + e, h = 2, $fn = 64); }   // e: per-part step, so no two cut ends share the cylinder
module rc_desk() translate([0, RC, 0]) {
    dcut(0.004) P("rubber") rsector(-DA, DA) rrz(RI + 0.06, RO - 0.07, 0, 0.1);                               // set-in toe kick
    dcut(0) P("suitDark") {
            rsector(-DA, DA) rrz(RI, RO - 0.04, 0.1, 0.76);                                          // body, low part
            rsector(-DA, DA) rrz(RO - 0.27, RO - 0.04, 0.76, 1.1);                                   // front upstand
            for (b = PIL) rat(b, RO - 0.04) cb([-0.06, -0.05, 0.1], [0.06, 0.02, 0.95], 0.02);         // pilasters
        }
    // travertine fascia with vertical flutes in the four side bays; the centre bay holds the medallion
    dcut(0.008) P("accent") {
            rsector(-DA, DA) rrz(RO - 0.045, RO - 0.02, 0.12, 0.92);
            for (b0 = [-30, -18, 6, 18], k = [0 : FLUTES - 1]) let(b = b0 + 1.1 + (k + 0.5) * (BAY - 2.2) / FLUTES)
                rsector(b - 0.38, b + 0.38, 4) polygon([[RO - 0.025, 0.15], [RO + 0.002, 0.17], [RO + 0.01, 0.2], [RO + 0.01, 0.84], [RO + 0.002, 0.87], [RO - 0.025, 0.89]]);
        }
    dcut(0.012) P("gold") {
            rsector(-DA, DA) rrz(RO - 0.04, RO + 0.005, 0.93, 0.97);                                   // brass band
            for (b = PIL) rat(b, RO - 0.04) cb([-0.07, -0.06, 0.9], [0.07, 0.025, 0.97], 0.012);        // capitals
        }
    // ledge: travertine, overhanging the front 9 cm, a warm light line in the shadow under its lip
    dcut(0.008) P("accent") rsector(-DA, DA) polygon([[RO - 0.31, 1.1], [RO + 0.07, 1.1], [RO + 0.085, 1.104], [RO + 0.09, 1.118], [RO + 0.09, 1.152], [RO + 0.085, 1.166], [RO + 0.07, 1.17], [RO - 0.31, 1.17]]);
    dcut(0.016) P("ledWhite") rsector(-DA, DA) rrz(RO - 0.045, RO - 0.035, 1.03, 1.08);
    // work surface behind the upstand (cream leather inlay in a walnut frame), overhanging the back 7 cm
    dcut(0) P("suitDark") rsector(-DA, DA) rrz(RI - 0.07, RO - 0.27, 0.76, 0.8);
    dcut(0.004) P("paintSteel") rsector(-DA, DA) rrz(RI + 0.06, RO - 0.33, 0.8, 0.812);
    // hall side: plinth, recessed fields, rails, stiles, brass line, warm strip
    dcut(0.008) P("accent") rsector(-DA, DA) polygon([[RI - 0.04, 0], [RI + 0.06, 0], [RI + 0.06, 0.13], [RI - 0.025, 0.13], [RI - 0.036, 0.126], [RI - 0.04, 0.115]]);
    dcut(0.004) P("rubber") rsector(-DA, DA) rrz(RI - 0.006, RI + 0.01, 0.2, 0.6);
    dcut(0) P("suitDark") {
            rsector(-DA, DA) rrz(RI - 0.028, RI + 0.01, 0.13, 0.2);                                  // bottom rail
            rsector(-DA, DA) rrz(RI - 0.028, RI + 0.01, 0.6, 0.7);                                   // top rail
            for (b = PIL) rat(b, RI) cb([-0.055, -0.01, 0.13], [0.055, 0.03, 0.7], 0.012);            // stiles
        }
    dcut(0.012) P("gold") rsector(-DA, DA) rrz(RI - 0.034, RI - 0.02, 0.585, 0.602);                          // brass line
    dcut(0.016) P("ledWhite") rsector(-DA, DA) rrz(RI - 0.035, RI + 0.005, 0.705, 0.745);                     // warm strip
    // end drums: deep-walnut foot, travertine body up to DTOP (above the ledge), brass band level with the front band,
    // walnut cap on top - nothing of the arcs reaches inside them
    for (s = [-1, 1]) rat(s * DA, DRC) {
        P("rubber") ring_body(DR - 0.03, 0.1, 0.012, 32);
        P("accent") translate([0, 0, 0.1]) ring_body(DR, DTOP - 0.1, 0.03, 32);
        P("gold") translate([0, 0, 0.93]) ring_body(DR + 0.006, 0.04, 0.01, 32);
        P("suitDark") translate([0, 0, DTOP - 0.001]) ring_body(DR + 0.025, 0.07, 0.02, 32);
    }
    // centre medallion: brass ring, cream disc, the Team emblem in violet
    rat(0, RO - 0.02, 0.53) rotate([90, 0, 0]) {
        P("gold") translate([0, 0, -0.005]) difference() { cylinder(r = 0.3, h = 0.035, $fn = 36); translate([0, 0, -0.01]) cylinder(r = 0.25, h = 0.06, $fn = 36); }
        P("cream") cylinder(r = 0.255, h = 0.022, $fn = 36);
        P("paintTeam") translate([0, 0, 0.02]) linear_extrude(0.016) team2(1.05);
    }
    // monitor: a slim deep-walnut screen tilted back 12 degrees on a brass stand (foot 1 mm into the leather top, so no
    // coplanar faces), its idle face soft cream with the violet Team emblem - and a service bell on the ledge
    rat(-12, RO - 0.6, 0.811) {
        P("gold") { cylinder(r = 0.1, h = 0.015, $fn = 16); translate([0, -0.045, 0]) cb([-0.022, -0.016, 0.012], [0.022, 0.016, 0.24], 0.008); }
        translate([0, -0.02, 0.2]) rotate([12, 0, 0]) {
            P("rubber") cb([-0.29, -0.022, 0], [0.29, 0, 0.35], 0.012);
            P("cream") boxab([-0.27, -0.003, 0.02], [0.27, 0.005, 0.33]);
            P("paintTeam") { translate([0, 0.009, 0.185]) rotate([90, 0, 0]) linear_extrude(0.006) team2(0.5);
                boxab([-0.1, -0.003, 0.055], [0.1, 0.007, 0.065]); }
        }
    }
    rat(13, RO - 0.12, 1.169) {
        P("suitDark") cylinder(r = 0.075, h = 0.023, $fn = 16);
        P("gold") { translate([0, 0, 0.021]) scale([1, 1, 0.8]) difference() { sphere(0.06, $fn = 16); translate([0, 0, -0.1]) cube(0.2, center = true); }
            translate([0, 0, 0.066]) cylinder(r = 0.012, h = 0.02, $fn = 12); }
    }
}
// ============================ elevator portal ============================
// Replaces the steel elevator_portal: same anchors (origin floor at the wall face, front -Y, door hole 1.62 x 2.2, the
// "88" plate sits on the inner panel whose front is at y -0.03). A thick walnut ring (r 1.45-1.75, centre 1.35 m) with
// a brass reveal inside and a travertine outer band, set on two travertine plinths beside the door; deep walnut inner
// panel; two warm light arcs either side of the door.
PZ = 1.35;
module disc_y(r, y0, t, fn = 120) translate([0, y0, PZ]) rotate([90, 0, 0]) cylinder(r = r, h = t, $fn = fn);
module ring_y(prof, fn = 120) translate([0, 0, PZ]) rotate([90, 0, 0]) rotate_extrude($fn = fn) polygon(prof);
module p_hole() translate([0, -1, 1.1]) cube([1.63, 3, 2.2 + 0.02], center = true);   // 1.63: the ring layers' cut faces end inside the plinths (x 0.812)
module p_floor() translate([-3, -3, 0]) cube([6, 6, 6]);
module rc_portal() {
    P("suitDark") intersection() { p_floor(); difference() {
        ring_y(concat([[1.45, 0.002], [1.75, 0.002]], bev(1.72, 0.2, 0.03, 0), bev(1.48, 0.2, 0.03, 90)));
        p_hole(); } }
    P("gold") intersection() { p_floor(); difference() { ring_y([[1.4, 0.006], [1.47, 0.006], [1.47, 0.245], [1.41, 0.245], [1.4, 0.235]]); p_hole(); } }
    P("accent") intersection() { p_floor(); difference() { ring_y(concat([[1.745, 0.004], [1.84, 0.004]], bev(1.82, 0.11, 0.02, 0), [[1.745, 0.13]])); p_hole(); } }
    // plinths the ring stands on, beside the door
    // (x 0.812..1.635, beside the landing door's jamb liner: wide enough that every ring layer below 0.46 m stays inside them - the ring only rises out of their tops)
    for (s = [-1, 1]) P("accent") translate([s * 1.2235, 0, 0]) cb([-0.4115, -0.3, 0], [0.4115, -0.003, 0.42], 0.03);
    for (s = [-1, 1]) P("gold") translate([s * 1.231, 0, 0]) cb([-0.419, -0.315, 0.42], [0.419, -0.005, 0.46], 0.012);
    // inner panel (front at -0.03) with fine vertical grooves either side of the door
    P("rubber") intersection() { p_floor(); difference() { disc_y(1.41, 0, 0.03); p_hole(); } }
    P("ledWhite") translate([0, -0.032, PZ]) rotate([90, 0, 0]) linear_extrude(0.006) {
        for (a = [[148, 212], [-32, 32]]) intersection() {
            difference() { circle(1.27, $fn = 120); circle(1.23, $fn = 120); }
            polygon([[0, 0], for (k = [0 : 12]) let(t = a[0] + (a[1] - a[0]) * k / 12) [3 * cos(t), 3 * sin(t)]]);
        }
    }
}

// ============================ back wall ============================
// Cladding of the elevator wall either side of the portal (|x| 1.95..6.88), origin at the wall face, front -Y, up to the
// soffit (3.62). Per side three tall walnut panels on a travertine skirting, deep-walnut reveals between them, a brass
// pin line at 2.3 m and above it a band of vertical walnut slats over a cream backer (the old slat screens, built in).
WX0 = 1.95; WX1 = 6.88; WTOP = 3.62;
module rc_wall() { wall_half(); mirror([1, 0, 0]) wall_half(); }
module wall_half() {
    w = (WX1 - WX0) / 3;
    P("accent") cb([WX0, -0.035, 0], [WX1, 0, 0.14], 0.012);                                     // skirting
    P("rubber") boxab([WX0, -0.012, 0.14], [WX1, 0, WTOP - 0.01]);                                        // reveals (behind the panels)
    for (i = [0 : 2]) let(x0 = WX0 + i * w + 0.015, x1 = WX0 + (i + 1) * w - 0.015) {
        P("suitDark") { cb([x0, -0.04, 0.16], [x1, -0.005, 2.28], 0.02);                           // lower panel
            cb([x0 + 0.09, -0.058, 0.32], [x1 - 0.09, -0.03, 2.12], 0.025); }                        // its raised field
        P("gold") boxab([x0, -0.03, 2.3], [x1, -0.005, 2.34]);                                     // pin line
        P("paintSteel") boxab([x0 + 0.01, -0.02, 2.37], [x1 - 0.01, -0.007, WTOP - 0.065]);      // ends inside the first / last slat                       // slat backer
        P("suitDark") { boxab([x0, -0.065, 2.36], [x1, -0.005, 2.4]); boxab([x0, -0.065, WTOP - 0.1], [x1, -0.005, WTOP - 0.06]);
            n = floor((x1 - x0) / 0.11);
            for (k = [0 : n]) let(x = x0 + 0.02 + k * (x1 - x0 - 0.04) / n) boxab([x - 0.017, -0.06, 2.4], [x + 0.017, -0.006, WTOP - 0.1]); }
        P("suitDark") boxab([x0, -0.06, WTOP - 0.06], [x1, -0.005, WTOP]);                         // top rail
    }
}

// ============================ bench ============================
// 2.6 x 0.6, seat 0.47: walnut box frame on a set-in deep-walnut plinth, a thick caramel leather cushion in three
// sections, brass end caps.
module rc_bench() {
    L = 2.6; D = 0.6;
    P("rubber") cb([-L / 2 + 0.08, -D / 2 + 0.06, 0], [L / 2 - 0.08, D / 2 - 0.06, 0.1], 0.012);
    P("suitDark") cb([-L / 2, -D / 2, 0.1], [L / 2, D / 2, 0.34], 0.03);
    P("gold") for (s = [-1, 1]) cb([s > 0 ? L / 2 - 0.012 : -L / 2 - 0.006, -D / 2 + 0.06, 0.14], [s > 0 ? L / 2 + 0.006 : -L / 2 + 0.012, D / 2 - 0.06, 0.3], 0.01);
    P("fabricTeal") for (k = [0 : 2]) let(w = (L - 0.08) / 3, x0 = -L / 2 + 0.04 + k * w)
        cb([x0 + 0.01, -D / 2 + 0.02, 0.33], [x0 + w - 0.01, D / 2 - 0.02, 0.47], 0.045);
}

// ============================ planter tree ============================
// A big walnut planter with brass bands (r 0.4-0.48, 0.78 m) and a round-canopy olive tree, ~2.75 m.
module rc_plant() {
    H0 = 0.78;
    planter(0.4, 0.48, H0, "suitDark", "gold", "rubber", n = 12, seed = 7, pebbles = 5);
    soil = H0 - 0.05;
    limb([[0, 0, soil - 0.06], [0.03, 0.01, 1.05], [-0.04, 0.02, 1.36], [0.0, 0.0, 1.6]], [0.12, 0.095, 0.08, 0.072], "wood");
    for (a = [20, 140, 250]) limb([[0, 0, soil + 0.12], [0.22 * cos(a), 0.22 * sin(a), soil - 0.005]], [0.07, 0.032], "wood");
    B = [[0.42, 0.1, 2.05], [-0.36, 0.3, 2.1], [-0.1, -0.42, 2.0]];
    for (b = B) limb([[0, 0, 1.55], (b + [0, 0, 1.55]) / 2 + [0, 0, 0.05], b], [0.055, 0.045, 0.034], "wood");
    limb([[0, 0, 1.58], [0.02, 0.02, 2.0], [0.0, 0.0, 2.38]], [0.055, 0.045, 0.034], "wood");
    clump3([0.0, 0.0, 2.48], [0.5, 0.48, 0.36], seed = 3, L = 0.28, W = 0.18, n = 11);
    for (k = [0 : 4]) let(a = k * 72 + 30, rr = 0.48 + 0.07 * rnd(k + 50))
        clump3([rr * cos(a), rr * sin(a), 2.12 + 0.12 * rnd(k + 19)], [0.38, 0.37, 0.3], seed = k + 4, L = 0.27, W = 0.175, n = 10);
    for (k = [0 : 1]) let(a = k * 170 + 95)
        clump3([0.55 * cos(a), 0.55 * sin(a), 1.84], [0.3, 0.3, 0.24], seed = k + 13, L = 0.23, W = 0.15, n = 8);
}

// ============================ floor inlay (new, the one big added piece) ============================
// A round floor medallion in front of the elevator (diameter 3.4, 6 mm proud of the tiles): walnut ring between brass
// lines, a travertine field, the Team hexagon + chevron in violet with a brass outline. Flat: the heap and Freckles cross it.
module rc_inlay() {
    // stepped tops (field 4 mm, walnut ring and emblem 5 mm, brass lines 6 mm): wherever two parts overlap their tops are
    // >= 1 mm apart, so nothing z-fights on the floor
    P("accent") difference() { cylinder(r = 1.345, h = 0.004, $fn = 72); translate([0, 0, -0.01]) linear_extrude(0.03) offset(delta = 0.02) team2(4.2); }
    P("suitDark") difference() { cylinder(r = 1.675, h = 0.005, $fn = 72); translate([0, 0, -0.01]) cylinder(r = 1.35, h = 0.03, $fn = 72); }
    P("gold") {
        difference() { cylinder(r = 1.7, h = 0.006, $fn = 72); translate([0, 0, -0.01]) cylinder(r = 1.665, h = 0.03, $fn = 72); }
        difference() { cylinder(r = 1.37, h = 0.006, $fn = 72); translate([0, 0, -0.01]) cylinder(r = 1.33, h = 0.03, $fn = 72); }
        linear_extrude(0.006) difference() { offset(delta = 0.03) team2(4.2); team2(4.2); }
    }
    P("paintTeam") linear_extrude(0.005) team2(4.2);
}
