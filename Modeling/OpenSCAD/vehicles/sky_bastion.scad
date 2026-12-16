// sky_bastion - ORIGINAL flying battleship of the hero team ("88"). Generic archetype only: a long, angular armoured
// warship hull with a raked prow, stepped deckhouses, a bridge tower with a tripod mast, a raked exhaust stack and
// gun turrets (two forward, two aft, two hanging under the keel). It flies on six hexagonal lift pods (spinning fans
// inside, see sky_bastion_fan) on short pylons along the lower flanks, four hex keel thrusters, swept aft wings with
// jet nacelles and a three-nozzle stern engine block. NO runway / flight deck, no island-on-a-carrier layout, no big
// exposed rotors on outriggers. Markings: red boot stripe, hull code "88" on the bow, the Team hexagon + chevron.
// Parts (materials set in the scene): metal = steel blue-grey hull, dark = plum slate (lower hull, deck, guns),
// fabricTeal = red accents, plant = green starboard light, lamp = warm windows / lights, screen = cyan thruster glow.
// Units: meters, Z up, bow = +Y. Origin = the old hull centre (fan anchors unchanged, see vehicles.json).
include <../lib/rounded.scad>
part = "all";

// ---------------- hull stations: [y, half beam, deck z, side bottom z, keel half width, keel z] ----------------
HS = [
    [ 123.0,  0.6, 9.2,  7.6, 0.4,   7.0],
    [ 114.0,  4.2, 8.8,  3.0, 1.2,  -0.5],
    [ 100.0,  8.6, 8.2, -1.5, 2.6,  -7.5],
    [  60.0, 18.0, 7.0, -4.0, 6.0, -15.0],
    [ -62.0, 18.0, 7.0, -4.0, 6.0, -15.0],
    [ -92.0, 16.5, 7.0, -3.5, 6.0, -13.0],
    [-112.0, 14.5, 7.0, -2.5, 6.0, -10.0]
];
function bev(s) = min(0.8, s[1] * 0.4);
// upper hull: deck with a two-facet edge, vertical side down to the boot stripe
function upperSec(s) = [[-s[1] + bev(s), s[2]], [s[1] - bev(s), s[2]], [s[1], s[2] - 1.4 * bev(s) / 0.8],
                        [s[1], s[3]], [-s[1], s[3]], [-s[1], s[2] - 1.4 * bev(s) / 0.8]];
// lower hull: knuckle then a flat keel
function lowerSec(s) = let(k = min(2.2, (s[1] - s[4]) * 0.5), dz = min(4.5, (s[3] - s[5]) * 0.5))
    [[-s[1], s[3]], [s[1], s[3]], [s[1] - k, s[3] - dz], [s[4], s[5]], [-s[4], s[5]], [-(s[1] - k), s[3] - dz]];
function stripeSec(s) = [[-s[1] - 0.3, s[3] + 0.7], [s[1] + 0.3, s[3] + 0.7], [s[1] + 0.3, s[3] - 0.5], [-s[1] - 0.3, s[3] - 0.5]];
function deckSec(s) = let(w = s[1] - 2.6) [[-w, s[2] + 0.3], [w, s[2] + 0.3], [w, s[2] - 0.6], [-w, s[2] - 0.6]];

module sec(y, pts) translate([0, y, 0]) rotate([90, 0, 0]) linear_extrude(0.02, center = true) polygon(pts);
module loftUpper(a = 0, b = len(HS) - 1) for (i = [a : b - 1]) hull() { sec(HS[i][0], upperSec(HS[i])); sec(HS[i + 1][0], upperSec(HS[i + 1])); }
module loftLower() for (i = [0 : len(HS) - 2]) hull() { sec(HS[i][0], lowerSec(HS[i])); sec(HS[i + 1][0], lowerSec(HS[i + 1])); }
module loftStripe() for (i = [1 : len(HS) - 2]) hull() { sec(HS[i][0], stripeSec(HS[i])); sec(HS[i + 1][0] - (i + 2 == len(HS) ? 0.4 : 0), stripeSec(HS[i + 1])); }
module loftDeck() for (i = [2 : len(HS) - 2]) hull() { sec(HS[i][0] - (i == 2 ? 2 : 0), deckSec(HS[i])); sec(HS[i + 1][0] + (i + 1 == len(HS) - 1 ? 1.5 : 0), deckSec(HS[i + 1])); }

// ---------------- lift pods (fan anchors, fan axis = Z) ----------------
FANS = [[30, 52], [-30, 52], [31, 6], [-31, 6], [22, -40], [-22, -40]];
POD_TOP = -3.0; POD_BOT = -12.4; DUCT = 6.9;
module hexc(r, h) rotate([0, 0, 30]) cylinder(r = r, h = h, $fn = 6);
module ducts(r = DUCT, z0 = POD_BOT - 0.4, z1 = POD_TOP + 0.01) for (f = FANS) translate([f[0], f[1], z0]) cylinder(r = r, h = z1 - z0, $fn = 24);
module podBody() for (f = FANS) translate([f[0], f[1], 0]) hull() {
    translate([0, 0, POD_TOP - 0.01]) hexc(8.4, 0.01);
    translate([0, 0, -5.2]) hexc(9.4, 4.2 - 5.2 + 5.2 - 4.2 + 0.01);   // widest belt at z -5.2 .. -9.4
    translate([0, 0, -9.4]) hexc(9.4, 0.01);
    translate([0, 0, POD_BOT]) hexc(7.9, 0.01);
}
// short pylon from the hull side into the pod's inner face
module pylons() for (f = FANS) let(s = sign(f[0]), x0 = 10 * s, x1 = f[0] - 7.6 * s) hull() {
    translate([min(x0, x1), f[1] - 5.5, -8.2]) cube([abs(x1 - x0), 11, 0.01]);
    translate([min(x0, x1), f[1] - 4.0, -3.6]) cube([abs(x1 - x0), 8, 0.01]);
}

// ---------------- helpers ----------------
// beveled block: plan +-x, y0..y1 at z0; top inset bt at the sides/back and bf at the front (raked face)
module blk(x, y0, y1, z0, z1, bt = 0.6, bf = 2) hull() {
    translate([-x, y0, z0]) cube([2 * x, y1 - y0, 0.01]);
    translate([-(x - bt), y0 + bt, z1 - 0.01]) cube([2 * (x - bt), y1 - y0 - bt - bf, 0.01]);
}
// a z-band of a grown block (windows, stripes)
module band(x, y0, y1, z0, z1, bt, bf, za, zb, g = 0.25) intersection() {
    blk(x + g, y0 - g, y1 + g, z0, z1, bt, bf);
    translate([-60, -200, za]) cube([120, 400, zb - za]);
}
module stackShape(g = 0) hull() {
    translate([-6.0 - g, -26 - g, 18.9]) cube([12.0 + 2 * g, 20 + 2 * g, 0.01]);
    translate([-4.8 - g, -30 - g, 34.5]) cube([9.6 + 2 * g, 18 + 2 * g, 0.01]);
}
module strut(a, b, r) hull() { translate(a) sphere(r, $fn = 6); translate(b) sphere(r, $fn = 6); }

// gun turret, origin = centre of its base ring, barrels to +Y
module turret(len = 15, n = 3, sc = 1.25) scale(sc) turret0(len / sc, n);
module turret0(len, n) {
    P("dark") translate([0, 0, -0.6]) cylinder(r = 4.7, h = 1.7, $fn = 12);
    P("metal") hull() {
        translate([-5.2, -4.8, 1.0]) cube([10.4, 9.6, 0.01]);
        translate([-4.3, -4.5, 4.0]) cube([8.6, 7.1, 0.01]);
    }
    P("fabricTeal") translate([-0.9, -4.0, 3.95]) cube([1.8, 6.2, 0.35]);          // roof stripe
    P("dark") {
        translate([-3.6, 2.8, 1.4]) cube([7.2, 1.6, 2.0]);                           // mantlet
        for (i = [0 : n - 1]) translate([(i - (n - 1) / 2) * 2.2, 3.4, 2.4]) rotate([-90, 0, 0]) {
            cylinder(r = 0.62, h = len, $fn = 8);
            translate([0, 0, len - 1.3]) cylinder(r = 0.82, h = 1.3, $fn = 8);       // muzzle
        }
    }
}

// hull code "88" (block stencil digits), 2D, origin bottom-left, 8.2 x 6.4
module digit8() difference() { square([3.6, 6.4]); translate([1.1, 1.0]) square([1.4, 1.75]); translate([1.1, 3.65]) square([1.4, 1.75]); }
module code88() { digit8(); translate([4.6, 0]) digit8(); }
// Team emblem: flat-top hexagon ring + upward chevron, 2D, centred
module hex2(r) rotate(0) circle(r = r, $fn = 6);
module chevron2() polygon([[-2.5, -0.9], [0, 1.7], [2.5, -0.9], [2.5, -2.5], [0, 0.1], [-2.5, -2.5]]);

// on a +X side wall: 2D (u, v) -> (y, z), extruded outward from x0 by t
module onSide(x0, y, z, t) translate([x0, y, z]) rotate([90, 0, 90]) linear_extrude(t) children();

// ---------------- superstructure numbers ----------------
L1 = [12.0, -40, 44, 6.9, 13.0, 0.8, 3.0];
L2 = [9.5, -30, 34, 12.9, 19.0, 0.7, 3.0];
TW = [7.0, 0, 24, 18.9, 30.5, 0.6, 3.5];
module blkv(v) blk(v[0], v[1], v[2], v[3], v[4], v[5], v[6]);
module bandv(v, za, zb, g = 0.25) band(v[0], v[1], v[2], v[3], v[4], v[5], v[6], za, zb, g);

// =====================================================================
// HULL
P("metal") difference() {
    union() {
        loftUpper();
        pylons();
        podBody();
        // stern engine block
        hull() {
            translate([-14.6, -111, -9.0]) cube([29.2, 1, 15.4]);
            translate([-13.0, -118, -7.6]) cube([26.0, 1, 12.0]);
        }
        // superstructure
        blkv(L1); blkv(L2); blkv(TW);
        // exhaust stack, raked aft
        stackShape();
        // aft wings (root inside the hull) + jet nacelles
        for (s = [-1, 1]) {
            hull() {
                translate([s > 0 ? 12 : -13, -104, -4.8]) cube([1, 44, 3.0]);
                translate([s > 0 ? 45 : -46, -106, -3.7]) cube([1, 16, 1.3]);
            }
            translate([s * 48.5, -80, -3]) rotate([90, 0, 0]) cylinder(r = 3.6, h = 34, $fn = 12);
        }
        // bow cutwater fin under the prow
        hull() {
            translate([-0.5, 100, -7.5]) cube([1, 0.01, 2]);
            translate([-0.5, 118, -1.5]) cube([1, 0.01, 2]);
            translate([-0.5, 98, -10.5]) cube([1, 0.01, 1]);
        }
    }
    ducts();
}
P("dark") difference() {
    union() {
        loftLower();
        loftDeck();
        // duct liners
        for (f = FANS) translate([f[0], f[1], POD_BOT]) difference() {
            cylinder(r = DUCT + 0.01, h = POD_TOP - POD_BOT - 0.4, $fn = 24);
            translate([0, 0, -1]) cylinder(r = DUCT - 0.4, h = 20, $fn = 24);
        }
    }
    ducts(DUCT - 0.4);
}
P("dark") {
    // pod bottom rims (two-facet lower belt) as a dark band
    for (f = FANS) translate([f[0], f[1], 0]) difference() {
        hull() { translate([0, 0, -9.45]) hexc(9.65, 0.01); translate([0, 0, POD_BOT - 0.25]) hexc(8.05, 0.01); }
        translate([0, 0, POD_BOT - 1]) cylinder(r = DUCT - 0.2, h = 12, $fn = 24);
        translate([0, 0, -9.4]) cylinder(r = 30, h = 10);
    }
    // intake grilles over the fans and a stator cross under them
    for (f = FANS) translate([f[0], f[1], 0]) {
        for (k = [-2 : 2]) translate([-DUCT + 0.2, k * 2.4 - 0.35, POD_TOP - 0.75]) cube([2 * DUCT - 0.4, 0.7, 0.5]);
        translate([-DUCT + 0.3, -0.35, POD_TOP - 0.95]) rotate([0, 0, 0]) cube([2 * DUCT - 0.6, 0.7, 0.2]);
        for (a = [0, 120, 240]) rotate([0, 0, a]) translate([0, -0.35, -11.0]) cube([DUCT - 0.2, 0.7, 0.7]);
        translate([0, 0, -11.4]) cylinder(r = 1.3, h = 1.5, $fn = 12);
    }
    // keel thruster pods (hex)
    for (y = [42, 22, 2, -18]) translate([0, y, -18.4]) hull() {
        translate([0, 0, 0]) hexc(3.0, 0.01);
        translate([0, 0, 1.2]) hexc(3.6, 2.4);
    }
    // stern nozzles
    for (n = [[0, -1.6, 5.0], [10.2, -2.0, 3.5], [-10.2, -2.0, 3.5]]) translate([n[0], -116.5, n[1]]) rotate([90, 0, 0]) difference() {
        cylinder(r1 = n[2] + 1.1, r2 = n[2] + 0.7, h = 5.5, $fn = 12);
        translate([0, 0, -1]) cylinder(r = n[2], h = 8, $fn = 12);
    }
    // nacelle intakes + nozzles
    for (s = [-1, 1]) translate([s * 48.5, 0, -3]) {
        translate([0, -78.5, 0]) rotate([90, 0, 0]) difference() { cylinder(r = 3.95, h = 2.2, $fn = 12); translate([0, 0, -1]) cylinder(r = 3.0, h = 5, $fn = 12); }
        translate([0, -79.6, 0]) rotate([90, 0, 0]) cylinder(r = 3.1, h = 0.5, $fn = 12);                 // intake face
        translate([0, -113.6, 0]) rotate([90, 0, 0]) difference() { cylinder(r1 = 3.75, r2 = 3.2, h = 3.4, $fn = 12); translate([0, 0, -1]) cylinder(r = 2.7, h = 6, $fn = 12); }
    }
    // bridge wings, director, rangefinder, radar
    translate([-11.0, 14.5, 26.0]) cube([22.0, 4.5, 0.8]);
    blk(4.0, 6, 16, 30.4, 33.6, 0.5, 1.5);
    translate([-7.6, 9.6, 31.3]) cube([15.2, 1.4, 1.1]);
    translate([-5.0, 4.0, 44.5]) cube([10.0, 1.0, 3.6]);
    // stack cap
    hull() {
        translate([-5.0, -30.3, 34.4]) cube([10.0, 18.6, 0.01]);
        translate([-4.6, -30.0, 35.9]) cube([9.2, 18.0, 0.01]);
    }
    // point-defence mounts on the deckhouse corners
    for (p = [[9.6, 38], [-9.6, 38], [9.6, -34], [-9.6, -34]]) translate([p[0], p[1], 12.9]) {
        blk(1.7, -1.7, 1.7, 0, 1.9, 0.3, 0.8);
        for (x = [-0.6, 0.6]) translate([x, 0.5, 1.0]) rotate([-90 * sign(p[1]), 0, 0]) cylinder(r = 0.3, h = 5, $fn = 6);
    }
}
P("metal") {
    // tripod mast + yard + top pole, aft mast
    for (a = [[4.0, 1.0, 30.4], [-4.0, 1.0, 30.4], [0, 13.5, 33.5]]) strut(a, [0, 5.5, 48.5], 0.8);
    translate([-9.0, 5.0, 42.6]) cube([18.0, 0.9, 0.9]);
    strut([0, 5.5, 48], [0, 5.5, 57.0], 0.45);
    strut([0, -34, 12.9], [0, -34, 33.0], 0.7);
    translate([-5.5, -34.45, 29.0]) cube([11.0, 0.9, 0.8]);
    // forward / aft barbettes (superfiring turrets)
    translate([0, 66, 6.5]) cylinder(r = 6.2, h = 5.5, $fn = 12);
    translate([0, -60, 6.5]) cylinder(r = 6.2, h = 5.5, $fn = 12);
    // nacelle tail fins, canted out
    for (s = [-1, 1]) translate([s * 48.5, 0, -0.2]) rotate([0, s * 16, 0]) rotate([90, 0, 90]) linear_extrude(0.9, center = true)
        polygon([[-100, 0], [-111, 0], [-116, 7.5], [-109, 7.5]]);
    // nacelle spinners
    for (s = [-1, 1]) translate([s * 48.5, -79.3, -3]) rotate([-90, 0, 0]) cylinder(r1 = 1.3, r2 = 0.2, h = 2.6, $fn = 12);
}
// turrets: A, B (superfiring) forward; Y, X aft; two ventral turrets hanging under the keel
translate([0, 88, 7.6]) turret(17);
translate([0, 66, 12.0]) turret(19);
translate([0, -60, 12.0]) rotate([0, 0, 180]) turret(19);
translate([0, -82, 6.9]) rotate([0, 0, 180]) turret(17);
translate([0, 72, -13.2]) mirror([0, 0, 1]) turret(14, 2, 1.15);
translate([0, -52, -14.7]) mirror([0, 0, 1]) rotate([0, 0, 180]) turret(14, 2, 1.15);

P("fabricTeal") {
    difference() { loftStripe(); ducts(DUCT + 0.45); }
    // hull code "88" on both bow flanks (bow side is one plane from y 100 to 60, 13.2 deg)
    for (s = [-1, 1]) mirror([s < 0 ? 1 : 0, 0, 0]) translate([13.3, 80, -1.0]) rotate([0, 0, atan(0.235)])
        translate([-0.2, 0, 0]) rotate([90, 0, 90]) linear_extrude(0.55) translate([-4.1, 0]) code88();
    // Team emblem rings + chevrons (on dark hex plates) on both flanks
    for (s = [-1, 1]) mirror([s < 0 ? 1 : 0, 0, 0]) onSide(18.2, 30, 1.1, 0.5) {
        difference() { hex2(4.4); hex2(3.5); }
        scale(0.95) chevron2();
    }
    // stack band, port nav light, wing fin tips
    intersection() { stackShape(0.3); translate([-20, -40, 31.2]) cube([40, 40, 1.4]); }
    translate([-11.6, 15.5, 26.15]) cube([0.8, 1.6, 1.1]);
    translate([-48.5 - 1.4, -78.0, -0.9]) cube([1.2, 1.6, 1.0]);
}
P("dark") for (s = [-1, 1]) mirror([s < 0 ? 1 : 0, 0, 0]) {
    onSide(17.9, 30, 1.1, 0.45) hex2(5.0);
    // armour plate seams on the flat midships side
    for (y = [-54, -40, -26, -12, 2, 16, 44]) translate([17.85, y - 0.2, -3.2]) cube([0.3, 0.4, 8.6]);
}
P("plant") {
    translate([10.8, 15.5, 26.15]) cube([0.8, 1.6, 1.1]);
    translate([48.5 + 0.2, -78.0, -0.9]) cube([1.2, 1.6, 1.0]);
}
P("lamp") {
    // bridge window band (front + sides), deckhouse window rows
    bandv(TW, 26.9, 28.3);
    for (v = [[L1, 9.8, 10.6], [L2, 15.6, 16.4]]) intersection() {
        bandv(v[0], v[1], v[2], 0.2);
        for (y = [v[0][1] + 3 : 4.2 : v[0][2] - 6]) translate([-30, y, 0]) cube([60, 2.4, 40]);
    }
    // mast-head and stern lights
    translate([-0.6, 4.9, 57.0]) cube([1.2, 1.2, 1.2]);
    translate([-1.0, -118.4, 4.4]) cube([2.0, 0.6, 0.8]);
}
P("screen") {
    // cyan lift glow: bottom lip ring + a band inside each duct right above the fan
    for (f = FANS) translate([f[0], f[1], 0]) {
        translate([0, 0, POD_BOT - 0.4]) difference() { cylinder(r = DUCT + 0.9, h = 0.3, $fn = 24); translate([0, 0, -1]) cylinder(r = DUCT - 0.32, h = 3, $fn = 24); }
        translate([0, 0, -7.4]) difference() { cylinder(r = DUCT - 0.35, h = 1.0, $fn = 24); translate([0, 0, -1]) cylinder(r = DUCT - 0.7, h = 3, $fn = 24); }
    }
    // keel thruster glow discs
    for (y = [42, 22, 2, -18]) translate([0, y, -18.6]) hexc(2.4, 0.3);
    // stern + nacelle exhaust glow (recessed in the nozzles)
    for (n = [[0, -1.6, 5.0], [10.2, -2.0, 3.5], [-10.2, -2.0, 3.5]]) translate([n[0], -118.0, n[1]]) rotate([90, 0, 0]) cylinder(r = n[2] + 0.05, h = 0.6, $fn = 12);
    for (s = [-1, 1]) translate([s * 48.5, -114.4, -3]) rotate([90, 0, 0]) cylinder(r = 2.75, h = 0.5, $fn = 12);
    // vent on top of the stack
    translate([-3.4, -28.0, 35.85]) cube([6.8, 13.0, 0.25]);
}
