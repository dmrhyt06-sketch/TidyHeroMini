// hb_kit - the Great Hall's walk-in juice bar (east wall, z 13.75). Each hb_<name>.scad includes this and calls one
// module (see gen_rooms.ps1); export with export_armory.ps1 (insets flush part faces).
// Same rules as arm_kit / tr_kit: origin = the back bar's center on the floor, front -Y, two 30-degree facets instead of
// 45-degree bevels, round parts 12+ sides. No lettering anywhere (owner).
// Walk-in (owner: items fell into the bartender's well): counter arc 170 degrees (bearings -85..85, 0 = front) with the
// worktop r 1.95..2.5 at 1.085 m (a free, flat surface: items land on it); below 1.8 m nothing of the back bar reaches past
// r 0.93, so the aisle behind the counter is 1.02 m wide all along, open at both ends of the arc and round the back. No
// shelves or clutter on the counter's inner side or the aisle floor (nothing can wedge there).
// Top: slim violet column with a hologram projector collar (the icons are hb_holo, spun by HoloSpin), a hub with six swept
// fins carrying a floating halo ring (r 1.28..1.56, 3.21..3.31 m) whose underside is one warm light band; the bar's one
// spot light sits in that band at the front.
// Paint (HallBarMaterial in Unity, hall identity violet + gold, walnut + cream):
//   suitDark = walnut body, paintSteel = soft violet panels, rubber = deep plum (kick, plinth, collar), cream, gold,
//   metal = steel, accent = travertine worktop / ledge, fabricTeal = violet seat leather, paintTeam = deep violet fins,
//   medallion emblems and hub, ledWhite = warm light band / lenses, glassClear, screen = hologram icons (holo material),
//   heroEmber / heroTide / heroGrove / heroSpark / red = juice and fruit colours (own paints, not the hero item colours),
//   plant = leaves.
// Nothing here looks like a tidyable family: no loose hammers, balls, plates, crystals, jars, flasks or canisters with
// hazard marks; the syrup bottles are plain straight cylinders, the glassware is fixed (dispensers, blender).
include <tr_kit.scad>

AR = 85;                                                            // counter arc: bearings -AR..AR
module sector(b0, b1, fn = 72) rotate(270 + b0) rotate_extrude(angle = b1 - b0, $fn = fn) children();
module rz(r0, r1, z0, z1) translate([r0, z0]) square([r1 - r0, z1 - z0]);
module at(b, r, z = 0) rotate(b) translate([0, -r, z]) children();  // local frame on the arc: front (outward) = -Y
// corner points of a rounded profile corner in 30-degree steps
function arcpts(c, k, a0, a1) = [for (t = [a0 : (a1 > a0 ? 30 : -30) : a1]) [c[0] + k * cos(t), c[1] + k * sin(t)]];
module cylz(r, z0, z1, n = 24) translate([0, 0, z0]) cylinder(r = r, h = z1 - z0, $fn = n);
module cone(r0, r1, z0, z1, n = 16) translate([0, 0, z0]) cylinder(r1 = r0, r2 = r1, h = z1 - z0, $fn = n);
// flat plate in the radial plane at bearing b, profile (r, z), thickness t
module radial(b, t) rotate(b - 90) rotate([90, 0, 0]) linear_extrude(t, center = true) children();

TOP = 1.085;                                                        // worktop surface
PIL = [-75, -45, -15, 15, 45, 75];                                  // pilasters; five 30-degree bays between them
RB = 0.93;                                                          // back bar: outermost radius below 1.8 m
RI = 1.95;                                                          // counter: innermost radius (worktop edge)

// ============================ counter ============================
module hb_counter() {
    P("rubber") { sector(-AR + 0.6, AR - 0.6) rz(2.1, 2.26, 0, 0.11);                   // set-in toe kick
        sector(-AR + 0.6, AR - 0.6) rz(2.005, 2.03, 0, 0.09); }                         // inner kick strip
    P("suitDark") {
        sector(-AR, AR) rz(2.02, 2.34, 0.09, 1.0);                                       // walnut body
        for (b = PIL) at(b, 2.34) cb([-0.055, -0.055, 0.12], [0.055, 0.02, 0.9], 0.02);  // pilasters
        for (s = [-1, 1]) rotate(s * AR) cb([s > 0 ? -0.03 : -0.075, -2.39, 0.1], [s > 0 ? 0.075 : 0.03, -1.98, 0.99], 0.025);   // end posts
    }
    P("gold") {
        for (b = PIL) at(b, 2.34) cb([-0.065, -0.07, 0.885], [0.065, 0.025, 0.95], 0.012);   // pilaster capitals
        sector(-AR + 0.4, AR - 0.4, 48) rz(2.32, 2.365, 0.95, 0.985);                   // cornice band
        for (s = [-1, 1]) rotate(s * AR) cb([s > 0 ? -0.035 : -0.08, -2.4, 0.88], [s > 0 ? 0.08 : 0.035, -1.97, 0.94], 0.012);
        // foot rail on brackets (one per pilaster), round end caps
        sector(-AR + 5, AR - 5, 54) translate([2.52, 0.25]) circle(0.025, $fn = 12);
        for (b = PIL) at(b, 2.38) cb([-0.018, -0.15, 0.228], [0.018, 0.02, 0.262]);
        for (s = [-1, 1]) at(s * (AR - 5), 2.52, 0.25) sphere(0.034, $fn = 12);
    }
    P("rubber") for (b = PIL) at(b, 2.34) cb([-0.06, -0.06, 0.08], [0.06, 0.025, 0.14], 0.012);   // pilaster feet
    // raised violet panels in the five bays, each with a hero medallion (Ember, Tide, Team, Grove, Spark)
    for (i = [0 : 4]) let(bc = -60 + i * 30) {
        P("paintSteel") sector(bc - 12, bc + 12, 180) polygon([[2.32, 0.2], [2.35, 0.2], [2.366, 0.228], [2.366, 0.812], [2.35, 0.84], [2.32, 0.84]]);
        at(bc, 2.366) {
            P("cream") translate([0, 0.012, 0.52]) rotate([90, 0, 0]) cylinder(r = 0.15, h = 0.034, $fn = 24);
            P("gold") translate([0, 0.006, 0.52]) rotate([90, 0, 0]) difference() { cylinder(r = 0.172, h = 0.034, $fn = 24); translate([0, 0, -0.01]) cylinder(r = 0.15, h = 0.06, $fn = 24); }
            P("paintTeam") fp2(-0.036, 0.016) translate([0, 0.52]) scale(0.6) emblem_i([0, 1, 4, 2, 3][i]);
        }
    }
    // worktop: travertine, rounded front edge in 30-degree steps, flat top r 1.965..2.475
    P("accent") sector(-AR - 1.2, AR + 1.2, 54) polygon(concat([[RI, 1.0]], arcpts([2.475, 1.025], 0.025, -90, 0), arcpts([2.475, TOP - 0.025], 0.025, 0, 90),
        arcpts([RI + 0.015, TOP - 0.015], 0.015, 90, 180)));
}

// ============================ back bar + halo ============================
module hb_backbar() {
    P("rubber") cylz(RB + 0.01, 0, 0.08, 36);                                            // plinth
    P("suitDark") cylz(0.86, 0.06, 1.0, 36);                                             // walnut cabinet
    P("gold") cylz(0.872, 0.08, 0.11, 36);
    for (b = [-54 : 36 : 54]) P("cream") sector(b - 15, b + 15, 144) polygon([[0.85, 0.2], [0.866, 0.2], [0.876, 0.218], [0.876, 0.882], [0.866, 0.9], [0.85, 0.9]]);
    // travertine ledge all round (dispensers, blender, cups)
    P("accent") rotate_extrude($fn = 48) polygon([[0.4, 0.995], [RB - 0.015, 0.995], [RB, 1.006], [RB, 1.035], [RB - 0.01, 1.05], [0.4, 1.05]]);
    // slim violet column, cream band behind the shelves, two walnut shelves with brass edges (front half)
    P("paintSteel") cylz(0.5, 1.0, 2.06, 36);
    P("cream") cylz(0.512, 1.05, 2.0, 36);
    for (z = [1.55, 1.85]) { P("suitDark") sector(-80, 80, 72) rz(0.5, 0.86, z, z + 0.03); P("gold") sector(-80, 80, 72) rz(0.86, 0.872, z - 0.004, z + 0.036); }
    // hologram projector collar (warm lens ring on top), upper column, hub
    P("gold") cylz(0.6, 2.04, 2.11, 36);
    P("rubber") cylz(0.585, 2.11, 2.15, 36);
    P("ledWhite") rotate_extrude($fn = 36) rz(0.5, 0.57, 2.148, 2.16);
    P("paintSteel") { cylz(0.42, 2.15, 2.98, 24); for (z = [2.4, 2.7]) cylz(0.428, z, z + 0.014, 24); }
    P("gold") for (z = [2.4, 2.7]) cylz(0.432, z + 0.002, z + 0.012, 24);
    P("paintTeam") rotate_extrude($fn = 36) polygon([[0, 2.95], [0.44, 2.95], [0.52, 2.996], [0.52, 3.05], [0.45, 3.09], [0, 3.09]]);
    P("gold") rotate_extrude($fn = 36) rz(0.515, 0.53, 3.0, 3.045);
    // six swept fins (deep violet, brass leading edge) lift the halo; none at the front, where the light is
    for (b = [30 : 60 : 330]) {
        P("paintTeam") radial(b, 0.032) polygon([[0.4, 2.97], [0.5, 3.07], [1.32, 3.31], [1.4, 3.31], [1.4, 3.24], [0.86, 3.08], [0.5, 2.95]]);
        P("gold") radial(b, 0.036) polygon([[0.5, 3.07], [0.52, 3.09], [1.33, 3.33], [1.34, 3.31]]);
    }
    // the halo: violet ring with a brass top inlay, its underside one warm light band
    P("paintSteel") rotate_extrude($fn = 60) polygon([[1.3, 3.225], [1.52, 3.225], [1.56, 3.25], [1.56, 3.285], [1.53, 3.31], [1.3, 3.31], [1.28, 3.295], [1.28, 3.24]]);
    P("gold") rotate_extrude($fn = 60) rz(1.36, 1.5, 3.306, 3.318);
    P("ledWhite") rotate_extrude($fn = 60) rz(1.34, 1.48, 3.214, 3.228);
    // finial: the Team emblem in brass on the hub
    P("gold") translate([0, 0.02, 3.3]) rotate([90, 0, 0]) linear_extrude(0.04) scale(1.1) e_team();
}

// ============================ hologram icons (hb_holo: no collider, spun by HoloSpin) ============================
module cup_icon() { polygon([[-0.1, 0.1], [0.1, 0.1], [0.075, -0.16], [-0.075, -0.16]]); translate([0.02, 0.1]) rotate(-20) square([0.022, 0.12]); }
module fruit_icon() { circle(0.12, $fn = 18); translate([0.02, 0.1]) rotate(30) scale([1, 0.45]) circle(0.07, $fn = 12); }
module holo_icon(k) { if (k < 5) emblem_i(k); else if (k == 5) cup_icon(); else fruit_icon(); }
module hb_holo() {
    for (k = [0 : 5]) at(k * 60, 0.66, 2.42) {
        P("screen") fp2(0, 0.01) {
            scale(0.62) holo_icon(k < 5 ? k : 5);
            difference() { circle(0.16, $fn = 6); circle(0.145, $fn = 6); }                  // hex frame
        }
    }
}

// ============================ clutter ============================
module dispenser(c) {
    P("metal") { cb([-0.1, -0.1, 0], [0.1, 0.1, 0.07], 0.02); cylz(0.094, 0.352, 0.378, 16); cylz(0.02, 0.37, 0.4, 12); }
    P("gold") { cb([-0.016, -0.14, 0.03], [0.016, -0.09, 0.062]); cb([-0.009, -0.134, 0.06], [0.009, -0.118, 0.11]); }
    P("glassClear") cylz(0.09, 0.07, 0.354, 16);
    P(c) cylz(0.078, 0.075, 0.29, 16);
}
module syrup(c, cap) { P(c) cylz(0.032, 0, 0.17, 12); P("cream") cylz(0.0335, 0.05, 0.1, 12); P(cap) cylz(0.026, 0.168, 0.2, 12); }
module cups(n) { P("cream") for (k = [0 : n - 1]) cone(0.036, 0.046, k * 0.03, k * 0.03 + 0.09, 12); P("red") cylz(0.0465, (n - 1) * 0.03 + 0.07, (n - 1) * 0.03 + 0.085, 12); }
module fruit(c, r, sx = 1) { P(c) scale([sx, 1, 1]) sphere(r, $fn = 12); P("plant") translate([0, 0, r * 0.9]) rotate([0, 30, 0]) scale([1, 0.5, 0.2]) sphere(r * 0.5, $fn = 10); }
module hb_clutter() {
    Z = 1.05;
    // ledge: three juice dispensers, a blender, cup stacks
    for (k = [0 : 2]) at([-40, 0, 40][k], 0.72, Z) dispenser(["heroEmber", "heroSpark", "heroGrove"][k]);
    at(-78, 0.72, Z) {
        P("rubber") cb([-0.075, -0.075, 0], [0.075, 0.075, 0.11], 0.025);
        P("gold") translate([0, -0.074, 0.055]) rotate([90, 0, 0]) cylinder(r = 0.02, h = 0.012, $fn = 12);
        P("glassClear") cone(0.055, 0.072, 0.11, 0.33, 16);
        P("heroTide") cone(0.047, 0.062, 0.115, 0.27, 16);
        P("rubber") cylz(0.075, 0.325, 0.35, 16);
    }
    at(72, 0.7, Z) cups(5); at(84, 0.76, Z) cups(4);
    // shelves: straight syrup bottles with cream labels
    for (z = [1.58, 1.88], i = [0 : 6]) let(b = -63 + i * 21 + (z > 1.7 ? 10 : 0))
        at(b, 0.7, z) syrup(["heroEmber", "heroGrove", "red", "heroTide", "heroSpark", "paintTeam", "heroEmber"][(i + (z > 1.7 ? 3 : 0)) % 7], i % 2 == 0 ? "gold" : "metal");
    // counter ends: fruit bowl, straw caddy, service bell (the front of the worktop stays free)
    at(76, 2.22, TOP) {
        P("gold") rotate_extrude($fn = 24) polygon([[0, 0], [0.07, 0], [0.08, 0.015], [0.17, 0.07], [0.16, 0.08], [0.07, 0.03], [0, 0.03]]);
        for (f = [[0, 0, 0.07, "heroEmber", 0.05, 1], [0.07, 0.04, 0.065, "heroSpark", 0.04, 1.3], [-0.06, 0.05, 0.068, "red", 0.045, 1],
                  [0.02, -0.08, 0.065, "heroGrove", 0.045, 1], [-0.07, -0.05, 0.066, "heroEmber", 0.045, 1]])
            translate([f[0], f[1], f[2]]) fruit(f[3], f[4], f[5]);
    }
    at(-77, 2.22, TOP) {
        P("paintSteel") cb([-0.08, -0.06, 0], [0.08, 0.06, 0.1], 0.02);
        P("cream") cb([-0.07, -0.05, 0.095], [-0.005, 0.05, 0.13], 0.012);
        for (k = [0 : 4]) P(k % 2 == 0 ? "red" : "cream") translate([0.02 + (k % 3) * 0.02, -0.03 + k * 0.015, 0.05]) rotate([k * 3 - 6, 4, 0]) cylinder(r = 0.009, h = 0.2, $fn = 10);
    }
    at(-67, 2.25, TOP) { P("metal") cylz(0.055, 0, 0.014, 16); P("gold") { translate([0, 0, 0.012]) intersection() { sphere(0.05, $fn = 16); cylz(0.06, 0, 0.06, 16); } cylz(0.01, 0.055, 0.075, 12); } }
}

// ============================ stool ============================
module hb_stool() {
    P("rubber") rotate_extrude($fn = 24) polygon([[0, 0], [0.23, 0], [0.23, 0.014], [0.214, 0.032], [0.07, 0.048], [0, 0.048]]);
    P("gold") { cylz(0.05, 0.04, 0.1, 16); translate([0, 0, 0.3]) torus(0.17, 0.015, 20, 10); cylz(0.212, 0.7, 0.728, 24); }
    P("metal") { cylz(0.026, 0.09, 0.71, 16); for (a = [0 : 120 : 240]) rotate(a) rod([0.02, 0, 0.3], [0.165, 0, 0.3], 0.011, 10); cylz(0.15, 0.69, 0.705, 16); }
    P("rubber") cylz(0.04, 0.33, 0.52, 16);
    P("fabricTeal") translate([0, 0, 0.726]) softcyl(0.21, 0.08, 0.03, 2, 24);
    P("cream") translate([0, 0, 0.77]) torus(0.205, 0.009, 24, 6);
}

// ============================ hall lobby decor (BlockoutBuilder.HallDecor.cs) ============================
// Replaces the two river stones: a pair of hero monuments the visitors sit round, two big hero banners on each side wall,
// two Team banners either side of the HQ screen, and a flat floor medallion at the entrance. Paints = the bar's
// (HallBarMaterial) except heroEmber / heroTide / heroGrove / heroSpark, which HallDecorMaterial maps to the HERO colours
// (a step less saturated than the items) here. No lettering. Nothing that looks like a tidyable family.
HP = ["heroEmber", "heroTide", "heroGrove", "heroSpark", "paintTeam"];
module hexp(r) circle(r, $fn = 6);                                  // flat faces toward +-Y (front / back)
// trapezoid seat pad k of a hexagonal ring between r0 and r1 (circumradius), gap g degrees each side
module hexpad(k, r0, r1, g) intersection() {
    difference() { hexp(r1); hexp(r0); }
    rotate(k * 60) polygon([[0, 0], [3 * cos(g), 3 * sin(g)], [3 * cos(60 - g), 3 * sin(60 - g)]]);
}

// Hero monument island, hexagon 2.7 m across flat to flat: six violet leather pads round a travertine back wall (seat 0.47,
// back 0.85 m), a planter with low shrubs, and a tapered soft-violet hexagon column (3.3 m with its brass cap) carrying a
// hero medallion on its front (-Y) and back (+Y) face.
MR = 1.55;
module hb_monument(front, back) {
    P("rubber") linear_extrude(0.07) hexp(MR - 0.07);                                           // recessed plum kick
    P("suitDark") translate([0, 0, 0.07]) linear_extrude(0.29) difference() { hexp(MR); hexp(0.98); }   // walnut seat body
    P("gold") translate([0, 0, 0.255]) linear_extrude(0.03) difference() { hexp(MR + 0.014); hexp(MR - 0.04); }
    P("fabricTeal") for (k = [0 : 5]) hull() {                                                  // six seat pads
        translate([0, 0, 0.36]) linear_extrude(0.08) hexpad(k, 1.0, MR - 0.05, 1.6);
        translate([0, 0, 0.36]) linear_extrude(0.11) offset(delta = -0.03) hexpad(k, 1.0, MR - 0.05, 1.6);
    }
    P("accent") translate([0, 0, 0.07]) linear_extrude(0.765) difference() { hexp(1.0); hexp(0.86); }  // travertine back wall
    P("gold") translate([0, 0, 0.835]) linear_extrude(0.035) difference() { hexp(1.025); hexp(0.84); } // brass cap rail
    P("rubber") translate([0, 0, 0.07]) linear_extrude(0.71) hexp(0.87);                        // plum soil (top 0.78)
    P("plant") for (k = [0 : 5]) rotate(k * 60 + 30) translate([0.68, 0, 0.78]) scale([1, 0.8, 0.62]) sphere(0.15, $fn = 12);
    // stepped plinth + column
    P("accent") { translate([0, 0, 0.77]) linear_extrude(0.2) hexp(0.5); translate([0, 0, 0.97]) linear_extrude(0.08) hexp(0.41); }
    P("gold") translate([0, 0, 0.93]) linear_extrude(0.03) difference() { hexp(0.515); hexp(0.45); }
    CZ0 = 1.05; CZ1 = 2.98; CR0 = 0.33; CR1 = 0.245;
    function cr(z) = CR0 + (CR1 - CR0) * (z - CZ0) / (CZ1 - CZ0);
    P("paintSteel") translate([0, 0, CZ0]) cylinder(r1 = CR0, r2 = CR1, h = CZ1 - CZ0, $fn = 6);
    P("gold") {
        for (z = [1.3, 2.72]) translate([0, 0, z]) cylinder(r1 = cr(z) + 0.016, r2 = cr(z + 0.05) + 0.016, h = 0.05, $fn = 6);
        translate([0, 0, CZ1 - 0.01]) linear_extrude(0.05) hexp(0.3);                          // cap ledge
        translate([0, 0, CZ1 + 0.04]) cylinder(r1 = 0.24, r2 = 0.012, h = 0.3, $fn = 6);        // pointed cap
    }
    // medallions: deep violet hexagon plate, brass rim, the hero emblem raised in its colour
    for (m = [[front, 0], [back, 180]]) rotate(m[1]) {
        a = cr(2.0) * cos(30);
        P("paintTeam") fp2(-a - 0.035, 0.05) translate([0, 2.0]) rotate(30) hexp(0.27);
        P("gold") fp2(-a - 0.042, 0.03) translate([0, 2.0]) rotate(30) difference() { hexp(0.29); hexp(0.245); }
        P(HP[m[0]]) fp2(-a - 0.05, 0.03) translate([0, 2.0]) scale(0.92) emblem_i(m[0]);
    }
}
module hb_monument_a() hb_monument(0, 1);   // Ember front, Tide back
module hb_monument_b() hb_monument(2, 3);   // Grove front, Spark back

// Big hall banner (wall piece: back at y = 0, front -Y), origin = the rod's middle at the top; 1.5 x 3.3 m, swallowtail.
BW = 1.5; BH = 3.3;
module pennant() polygon([[-BW / 2, -0.03], [BW / 2, -0.03], [BW / 2, -BH], [0, -BH + 0.42], [-BW / 2, -BH]]);
module hb_banner(i) {
    P("gold") {
        for (s = [-1, 1]) cb([s * 0.6 - 0.03, -0.13, -0.04], [s * 0.6 + 0.03, 0, 0.04], 0.012);    // wall brackets
        xcyl([0, -0.12, 0], 0.028, BW + 0.22, 16);
        for (s = [-1, 1]) translate([s * (BW / 2 + 0.13), -0.12, 0]) sphere(0.055, $fn = 12);   // finials
    }
    P(HP[i]) fp2(-0.115, 0.018) pennant();
    P(i == 4 ? "rubber" : "paintTeam") fp2(-0.123, 0.009) polygon([[-BW / 2 + 0.03, -0.06], [BW / 2 - 0.03, -0.06], [BW / 2 - 0.03, -0.44], [-BW / 2 + 0.03, -0.44]]);
    P("gold") {
        fp2(-0.126, 0.007) polygon([[-BW / 2 + 0.03, -0.47], [BW / 2 - 0.03, -0.47], [BW / 2 - 0.03, -0.51], [-BW / 2 + 0.03, -0.51]]);
        fp2(-0.127, 0.007) translate([0, -0.25]) scale(0.75) e_team();
    }
    P("cream") {
        fp2(-0.121, 0.006) difference() { intersection() { offset(delta = -0.07) pennant(); translate([-1, -4]) square([2, 3.42]); }
                                            offset(delta = -0.11) pennant(); }
        fp2(-0.122, 0.008) translate([0, -1.55]) circle(0.52, $fn = 36);
    }
    P(HP[i]) fp2(-0.13, 0.008) translate([0, -1.55]) scale(i == 1 ? 1.95 : 2.15) emblem_i(i);
}
module hb_banner_ember() hb_banner(0);
module hb_banner_tide() hb_banner(1);
module hb_banner_grove() hb_banner(2);
module hb_banner_spark() hb_banner(3);
module hb_banner_team() hb_banner(4);

// Floor medallion at the entrance (flat, 7 mm, no collider): a plum hexagon with a brass ring, a cream ring, the Team
// emblem in the middle with its chevron pointing north (+Y = into the hall) and the four hero emblems round it.
module hb_inlay() {
    P("rubber") linear_extrude(0.004) rotate(30) hexp(2.0);
    P("gold") linear_extrude(0.007) rotate(30) difference() { hexp(1.92); hexp(1.8); }
    P("cream") linear_extrude(0.0055) difference() { circle(1.5, $fn = 48); circle(1.42, $fn = 48); }
    P("paintTeam") linear_extrude(0.0065) scale(3.0) e_team();
    for (k = [0 : 3]) let(a = 45 + 90 * k) P(HP[k]) linear_extrude(0.006) translate([1.05 * cos(a), 1.05 * sin(a)]) scale(0.7) emblem_i(k);
}

// ============================ lounge (round 30: replaces lounge_dais / curved_sofa / round_table) ============================
// Owner: "a more detailed, nicer sofa like the other models, fitting the setting". Same footprint: dais r 4.6 / 4.0 with tops at
// 0.15 / 0.30, the sofa a 220-degree ring open to the front (-Y = the arch) between r 2.5 and 3.52, a low table in the middle.
// Origin = dais centre on the floor (sofa / table: on the dais top, origin at z 0 = 0.30 m in the hall).
// Paint: travertine (accent), brass (gold), walnut (suitDark), deep plum (rubber), light lavender-violet sofa fabric (fabric,
// own paint so the bar stools / monument pads keep fabricTeal), deep violet buttons / emblem (paintTeam), cream piping, four hero-colour throw cushions (heroEmber/Tide/Grove/Spark).
// No wells: cushion gaps are 15 mm, the seat / back crevice stays open and shallow, the table top is flat.
LA = 220; LB0 = 180 - LA / 2; LB1 = 180 + LA / 2;          // sofa bearings 70..290 (0 = front)
NSEG = 10; SEGA = LA / NSEG;                              // ten seat / back cushions
module lo_ring(r0, r1, z0, z1, b0 = 0, b1 = 360, fn = 128) sector(b0, b1, fn) rz(r0, r1, z0, z1);

module hb_dais() {
    // two travertine tiers with a set-in deep plum toe and a brass nosing on each step edge (no light strip: thin emissive
    // lines flicker into dashes from across the hall), a brass ring inlaid 3 mm proud on the upper tier round the sofa
    for (t = [[4.6, 0], [4.0, 0.15]]) let(r = t[0], z = t[1]) {
        P("accent") { lo_ring(0, r - 0.03, z + 0.04, z + 0.15); lo_ring(0, r - 0.09, z, z + 0.04); }
        P("rubber") lo_ring(r - 0.11, r - 0.07, z + 0.002, z + 0.04);
        P("gold") sector(0, 360, 128) polygon([[r - 0.045, z + 0.04], [r - 0.004, z + 0.04], [r + 0.002, z + 0.05], [r + 0.002, z + 0.144],
                                               [r - 0.004, z + 0.152], [r - 0.045, z + 0.152]]);   // 2 mm proud of the tread
    }
    P("gold") lo_ring(3.62, 3.68, 0.298, 0.303);
    P("paintTeam") lo_ring(3.68, 3.8, 0.296, 0.302);
}

module lo_cushion_seat(b0, b1) sector(b0, b1, 24) polygon([[2.52, 0.3], [3.2, 0.3], [3.2, 0.43], [2.6, 0.445], [2.545, 0.44], [2.52, 0.42]]);
module lo_cushion_back(b0, b1) sector(b0, b1, 24) polygon([[3.04, 0.44], [3.22, 0.43], [3.31, 0.86], [3.2, 0.9], [3.12, 0.89], [3.07, 0.86]]);
module hb_sofa() {
    // walnut plinth set in over a deep plum toe, a brass kick strip on its front
    P("rubber") lo_ring(2.62, 3.42, 0, 0.05, LB0 + 1, LB1 - 1);
    P("suitDark") { lo_ring(2.56, 3.5, 0.05, 0.13, LB0, LB1); lo_ring(3.22, 3.52, 0.13, 0.78, LB0, LB1); }   // plinth, back shell
    P("gold") { lo_ring(2.545, 2.565, 0.07, 0.1, LB0 + 0.5, LB1 - 0.5);                                     // kick strip
        lo_ring(3.34, 3.4, 0.833, 0.838, LB0 + 1, LB1 - 1); }                                                 // inlay on the cap rail
    P("suitDark") sector(LB0, LB1, 128) polygon([[3.18, 0.78], [3.54, 0.78], [3.54, 0.81], [3.52, 0.834], [3.2, 0.834], [3.18, 0.81]]);   // cap rail
    // upholstered seat base, then ten seat cushions and ten back cushions with 15 mm gaps and cream piping on the seat fronts
    P("fabric") {
        lo_ring(2.53, 3.23, 0.13, 0.3, LB0 + 0.4, LB1 - 0.4);
        for (k = [0 : NSEG - 1]) let(b0 = LB0 + k * SEGA) { lo_cushion_seat(b0 + 0.18, b0 + SEGA - 0.18); lo_cushion_back(b0 + 0.18, b0 + SEGA - 0.18); }
    }
    P("cream") for (k = [0 : NSEG - 1]) let(b0 = LB0 + k * SEGA) sector(b0 + 0.25, b0 + SEGA - 0.25, 24) rz(2.512, 2.526, 0.405, 0.42);
    // tufting: two deep violet buttons per back cushion
    P("paintTeam") for (k = [0 : NSEG - 1], f = [0.33, 0.67]) let(b = LB0 + (k + f) * SEGA) at(b, 3.062, 0.68) scale([1, 0.55, 1]) sphere(0.022, $fn = 10);
    // rolled arm ends (v2, owner: "round the arm ends"): one soft upholstered bolster - a round nose in plan (vertical
    // r 0.13 drum at the inner end), a round top roll (r 0.145 along the arm) and a ball-round front-top corner, on a walnut
    // base with the same round nose; a brass disc set into the roll's round front
    for (s = [-1, 1]) let(b = 180 + s * (LA / 2 + 3.4)) rotate(b) {
        P("fabric") hull() {
            translate([0, -2.65, 0.13]) cylinder(r = 0.13, h = 0.2, $fn = 32);
            translate([-0.13, -3.5, 0.13]) cube([0.26, 0.05, 0.2]);
            translate([0, -2.66, 0.46]) sphere(0.145, $fn = 32);
            translate([0, -2.66, 0.46]) rotate([90, 0, 0]) cylinder(r = 0.145, h = 0.84, $fn = 32);
        }
        P("suitDark") hull() {
            translate([0, -2.65, 0.05]) cylinder(r = 0.14, h = 0.085, $fn = 32);
            translate([-0.14, -3.52, 0.05]) cube([0.28, 0.05, 0.085]);
        }
        P("gold") translate([0, -2.508, 0.46]) rotate([90, 0, 0]) cylinder(r = 0.06, h = 0.03, $fn = 24);
    }
    // four big hero-colour throw cushions leaning on the back (plain rounded squares)
    for (i = [0 : 3]) let(b = 180 + [-66, -22, 22, 66][i]) at(b, 2.93, 0.44) rotate([18, 0, 0])
        P(["heroEmber", "heroTide", "heroGrove", "heroSpark"][i]) hull() for (x = [-0.17, 0.17], z = [0.06, 0.36]) translate([x, 0, z]) scale([1, 0.55, 1]) sphere(0.06, $fn = 12);
}

module hb_table() {
    // hexagonal travertine top (flats to the front) with the Team emblem inlaid in violet in a brass ring, a brass band under
    // it, a fluted walnut hexagonal drum, a brass foot ring; top at 0.42 (dais-relative)
    P("accent") hull() { translate([0, 0, 0.376]) linear_extrude(0.03) rotate(30) circle(0.9, $fn = 6);
        translate([0, 0, 0.404]) linear_extrude(0.016) rotate(30) circle(0.875, $fn = 6); }
    P("gold") { translate([0, 0, 0.35]) linear_extrude(0.03) rotate(30) difference() { circle(0.6, $fn = 6); circle(0.56, $fn = 6); }
        translate([0, 0, 0.4185]) linear_extrude(0.0045) difference() { circle(0.33, $fn = 36); circle(0.3, $fn = 36); }
        translate([0, 0, 0]) linear_extrude(0.04) rotate(30) circle(0.64, $fn = 6); }
    P("paintTeam") translate([0, 0, 0.4185]) linear_extrude(0.0035) scale(1.25) e_team();
    P("suitDark") { translate([0, 0, 0.04]) linear_extrude(0.31) rotate(30) circle(0.58, $fn = 6);
        for (a = [0 : 60 : 300]) rotate(a) translate([0.5, -0.07, 0.07]) cube([0.035, 0.14, 0.25]); }
}
