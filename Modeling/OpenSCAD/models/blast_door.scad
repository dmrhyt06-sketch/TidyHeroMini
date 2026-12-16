// blast_door - the automatic door between the armory and the training hall (opening 6.0 x 2.6, wall 0.2 thick).
// Each leaf is two slabs back to back (armory front arm_blast_*, training front tr_blast_* turned 180 degrees), so every
// room sees its own paint. Origin: floor, middle of the opening, wall middle (y 0); front -Y. Nothing is further out than
// FR (94 mm): an open leaf disappears inside the 0.2 m wall. The leaf goes 3 cm into lintel and jamb (no gaps) and 1 cm
// into the floor. m = +1 / -1 picks the seam's direction so both faces share one seam; lip = shiplap (no see-through).
// Parts: suitDark body, rubber recess / gasket, paintSteel plates, metal steel, gold hazard, red, ledCyan status lights.
include <arm_kit.scad>

FR = -0.094;
WX = 3.05; ZT = 2.63; ZB = -0.01;
LZ = 1.38;                       // lock middle
HZ0 = 0.30; HZ1 = 2.34;          // hazard band / panels
SEAM = [[0, -1], [0, 0.28], [0.17, 0.44], [0.17, 0.68], [0, 0.84], [0, 1.92], [-0.17, 2.06], [-0.17, 2.26], [0, 2.42], [0, 3.2]];

function seam(m, d = 0) = [for (p = SEAM) [p[0] * m + d, p[1]]];
module leaf2(m, d = 0, x0 = -WX, z0 = ZB, z1 = ZT) intersection() {
    polygon(concat(seam(m, d), [[-9, 3.2], [-9, -1]]));
    translate([x0, z0]) square([WX * 2, z1 - z0]);
}
module between2(m, d0, d1, z0, z1) difference() { leaf2(m, d1, -WX, z0, z1); translate([0, -0.001]) leaf2(m, d0, -WX - 1, z0 - 1, z1 + 1); }
module hexr(r) rotate(0) circle(r = r, $fn = 6);

module blast_leaf(m, lip) {
    g = 0.0012;                                                   // half the seam gap
    // body: 45 mm plate with a 28 mm deep bay, shiplap lip at the back
    P("suitDark") {
        fp2(-0.046, 0.026) difference() { leaf2(m, -g); bay2(0); }
        fp2(-0.0205, 0.020) leaf2(m, lip ? 0.03 - g : 0.03 + g);
        // chunky rim
        fplate(-WX, 0.02, -2.66, 2.6, -0.074, 0.03, 0.006);
        fp2(-0.0735, 0.03) intersection() { leaf2(m, -0.36); translate([-WX, 2.36]) square([WX, 0.235]); }
        fp2(-0.0735, 0.03) intersection() { leaf2(m, -0.36); translate([-WX, 0.16]) square([WX, 0.2]); }
    }
    P("rubber") {
        fp2(-0.026, 0.006) offset(delta = 0.01) bay2(0);
        fp2(-0.0885, 0.05) intersection() { leaf2(m, -0.02); translate([-WX, ZB]) square([WX, 0.2]); }        // kick
        fp2(-0.072, 0.03) intersection() { leaf2(m, -g); translate([0, LZ]) hexr(0.56); }                       // lock bay
    }
    // plates in the bay: upper and lower, hex-cut, with the bar channel between them
    P("paintSteel") for (u = [0, 1]) fp2(-0.066, 0.042) offset(delta = -0.055) bay2(u == 0 ? -1 : 1);
    P("suitDark") for (u = [0, 1]) fp2(-0.0725, 0.02) difference() { offset(delta = -0.055) bay2(u == 0 ? -1 : 1); offset(delta = -0.105) bay2(u == 0 ? -1 : 1); }
    // lower plate: two fat chevrons that point the way the leaf goes
    P("gold") for (i = [0 : 1]) fp2(-0.077, 0.02) translate([-1.9 + i * 0.36, 0.79]) chev(0.22, 0.24);
    P("red") fp2(-0.077, 0.02) translate([-1.9 + 2 * 0.36, 0.79]) chev(0.22, 0.24);
    // upper plate: fat louvre and a warning plate
    P("rubber") fplate(-2.17, 1.72, -1.39, 2.12, -0.0705, 0.02, 0);
    P("metal") louvre(-2.14, 1.74, -1.42, 2.10, -0.088, 3, 0.03);
    P("red") fplate(-1.27, 1.80, -1.01, 2.06, -0.0765, 0.02, 0.006);
    P("metal") bolts([[-1.14, 1.93]], -0.0855, 0.06, 0.012);
    // lock bar: steel bolt from the jamb into the lock, in a dark channel
    P("metal") { fp2(FR + 0.004, 0.03) clip2(-2.80, LZ - 0.075, -0.47, LZ + 0.075, 0.03); }
    P("gold") for (x = [-2.2, -0.78]) fp2(FR, 0.034) clip2(x - 0.07, LZ - 0.125, x + 0.07, LZ + 0.125, 0.03);
    P("rubber") for (x = [-1.72, -1.49, -1.26]) fp2(FR - 0.0005, 0.02) translate([x, LZ]) polygon([[-0.05, 0], [0.03, 0.05], [0.07, 0.05], [-0.01, 0], [0.07, -0.05], [0.03, -0.05]]);
    // rim details: red knuckles, bolts, status light in a dark bezel
    P("red") for (z = [0.5, 1.98]) fp2(-0.0875, 0.02) clip2(-2.98, z, -2.72, z + 0.2, 0.03);
    P("metal") { bolts([[-2.85, 0.6], [-2.85, 2.08]], FR, 0.04, 0.012); bolts([for (x = [-2.4, -1.7, -1.0]) [x, 0.26]], -0.0865, 0.032, 0.014); bolts([for (x = [-2.4, -1.7, -1.0]) [x, 2.475]], -0.0865, 0.032, 0.014); }
    P("rubber") fp2(-0.082, 0.02) clip2(-2.93, 0.92, -2.77, LZ - 0.14, 0.03);
    P("ledCyan") fp2(-0.088, 0.008) clip2(-2.885, 0.97, -2.815, LZ - 0.19, 0.02);
    P("rubber") fp2(-0.082, 0.02) clip2(-2.93, LZ + 0.14, -2.77, 1.86, 0.03);
    P("ledCyan") fp2(-0.088, 0.008) clip2(-2.885, LZ + 0.19, -2.815, 1.81, 0.02);
    // hazard edge along the seam, steel lip on the seam itself
    P("gold") fp2(-0.082, 0.04) hz2(m, -0.36, -0.055);
    P("rubber") fp2(-0.0865, 0.03) intersection() {
        hz2(m, -0.335, -0.075);
        for (i = [-3 : 12]) translate([0, i * 0.26]) polygon([[-0.75, 0], [-0.75, 0.13], [0.4, 0.13 + 0.66], [0.4, 0.66]]);
    }
    P("metal") fp2(-0.0905, 0.05) hz2(m, -0.06, -g);
    // lock: the half of the team emblem plate (the ring around it is its own model, it spins)
    P("paintSteel") fp2(-0.0835, 0.02) half2(g) hexr(0.315);
    P("red") fp2(-0.0905, 0.012) half2(g) difference() { hexr(0.285); hexr(0.228); }
    P("red") fp2(-0.0905, 0.012) half2(g) scale(1.42) polygon([[0, 0.09], [0.09, -0.01], [0.09, -0.08], [0, 0.015], [-0.09, -0.08], [-0.09, -0.01]]);
}
// the hazard strip stays clear of the lock bay
module hz2(m, d0, d1) difference() { between2(m, d0, d1, 0.2, 2.6); translate([0, LZ]) hexr(0.575); }
module half2(g) translate([0, LZ]) intersection() { children(); translate([-2, -2]) square([2 - g, 4]); }
// the recessed bay (side -1 lower plate, +1 upper plate, 0 the whole)
module bay2(side) {
    z0 = side > 0 ? LZ + 0.1 : 0.42; z1 = side < 0 ? LZ - 0.1 : 2.3; x0 = -2.6; x1 = -0.56; k = 0.16;
    polygon([[x0, z0 + (side > 0 ? 0 : k)], [x0 + (side > 0 ? 0 : k), z0], [x1 - (side > 0 ? 0 : k), z0], [x1, z0 + (side > 0 ? 0 : k)],
             [x1, z1 - (side < 0 ? 0 : k)], [x1 - (side < 0 ? 0 : k), z1], [x0 + (side < 0 ? 0 : k), z1], [x0, z1 - (side < 0 ? 0 : k)]]);
}
module chev(w, h) polygon([[-w, 0], [0, h], [w * 0.62, h], [-w * 0.38, 0], [w * 0.62, -h], [0, -h]]);

// half lock ring, origin = lock middle; six-fold symmetric, so a 120 degree spin ends where it began
module blast_ring() {
    module ring2() difference() { union() { hexr(0.43); for (a = [30 : 60 : 330]) rotate(a) translate([0.37, 0]) square([0.06, 0.2], center = true); } hexr(0.345); }
    module cut() intersection() { children(); translate([-2, -2]) square([2 - 0.0012, 4]); }
    P("gold") fp2(-0.0905, 0.024) cut() ring2();
    P("rubber") fp2(-0.0935, 0.01) cut() for (a = [30 : 60 : 330]) rotate(a) translate([0.36, 0]) square([0.035, 0.13], center = true);
    P("metal") for (a = [120 : 60 : 240]) rotate([0, -a, 0]) bolts([[0.385, 0]], -0.0937, 0.03, 0.01);
}

// slot liner: steel lips on both sides of the leaf slot, dark slot faces, floor track, head
module arm_blast_frame() {
    for (s = [-1, 1]) {
        P("metal") for (x = [-1, 1]) boxab([x > 0 ? 2.955 : -3.004, s > 0 ? 0.0985 : -0.132, 0.0], [x > 0 ? 3.004 : -2.955, s > 0 ? 0.132 : -0.0985, 2.6]);
        P("metal") boxab([-2.96, s > 0 ? 0.099 : -0.131, 2.56], [2.96, s > 0 ? 0.131 : -0.099, 2.604]);
        P("metal") boxab([-2.96, s > 0 ? 0.0995 : -0.17, -0.004], [2.96, s > 0 ? 0.17 : -0.0995, 0.012]);
    }
    P("rubber") { for (x = [-1, 1]) boxab([x > 0 ? 2.985 : -3.003, -0.0985, 0.0], [x > 0 ? 3.003 : -2.985, 0.0985, 2.6]);
        boxab([-2.99, -0.099, 2.585], [2.99, 0.099, 2.603]);
        boxab([-2.99, -0.099, -0.004], [2.99, 0.099, 0.005]); }
}

// training side surround (the armory side has arm_door_trim_6); back at y 0 = wall face, header under the door sign
module tr_blast_trim() {
    for (s = [-1, 1]) let(x = s * 3.14) {
        P("suitDark") cb([x - 0.14, -0.1, 0.2], [x + 0.14, 0, 2.8], 0.03);
        P("rubber") cb([x - 0.14, -0.124, 0], [x + 0.14, 0, 0.24], 0.03);
        P("paintSteel") fplate(x - 0.09, 0.34, x + 0.09, 2.46, -0.118, 0.026, 0.016);
        P("metal") for (z = [0.82, 1.84]) { fplate(x - 0.125, z, x + 0.125, z + 0.15, -0.124, 0.04, 0.016); bolts([[x - 0.08, z + 0.075], [x + 0.08, z + 0.075]], -0.124, 0.024, 0.004); }
        P("ledCyan") fplate(x - 0.024, 1.08, x + 0.024, 1.74, -0.122, 0.008, 0);
        P("red") fplate(x - 0.11, 2.55, x + 0.11, 2.72, -0.118, 0.026, 0.012);
        P("metal") bolts([[x, 2.635]], -0.124, 0.03, 0.01);
        P("paintSteel") gusset(s * 3.0, 2.6, -s * 0.2, -0.2, -0.112, 0.024);
        P("suitDark") gusset(s * 3.0, 2.6, -s * 0.28, -0.28, -0.098, 0.05);
    }
    P("suitDark") cb([-3.28, -0.1, 2.6], [3.28, 0, 2.8], 0.03);
    P("ledCyan") fplate(-2.95, 2.63, 2.95, 2.67, -0.106, 0.01, 0);
    P("gold") fplate(-2.8, 2.70, 2.8, 2.775, -0.112, 0.016, 0.004);
    P("rubber") intersection() { hazard(-2.85, 2.70, 2.85, 2.775, -0.117, 0.012, 0.2); boxab([-2.78, -0.2, 2.708], [2.78, 0, 2.767]); }
}

module arm_blast_l() blast_leaf(1, true);
module arm_blast_r() mirror([1, 0, 0]) blast_leaf(-1, false);
module tr_blast_l() blast_leaf(-1, true);
module tr_blast_r() mirror([1, 0, 0]) blast_leaf(1, false);
module arm_blast_ring_l() blast_ring();
module arm_blast_ring_r() mirror([1, 0, 0]) blast_ring();
module tr_blast_ring_l() blast_ring();
module tr_blast_ring_r() mirror([1, 0, 0]) blast_ring();