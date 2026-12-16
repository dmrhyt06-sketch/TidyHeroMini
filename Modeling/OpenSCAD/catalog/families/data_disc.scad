// Family: data_disc - demo: "Hazmat Canister" (lab, Hazard). Family id kept from the old data discs.
// Units: meters. Z up, front = -Y, origin = bottom-center, standing upright (fx_disc_rack itemEuler 0).
// ONE object: a hazmat container in the owner's hero colour (body) with the Hazard kit on every variant:
//   - a modelled stripe band: hazard-yellow ring with raised ink-navy diagonal stripes (geometry, no UVs)
//   - a big warning plate on the front: red raised frame, hazard-yellow ground, ink-navy relief symbol (our own
//     generic trefoil / biohazard marks drawn in our line style, or our cartoon skull with hexagon eye sockets)
//   - a red cap / valve / lid on top,
//   - a red carry cage (side rails on skid feet + carry bar over the top, `cage`): the family's silhouette hook. Jars,
//     flasks and tube racks are plain bodies in silhouette; the cage frames every canister in a red "n" with holes.
// "No near-black": the stripes and marks are suitDark (#4E4A6E ink-navy), never black.
// Variants (fx_disc_rack groups g0..g4 = v0, v3, v1, v2, v4), biggest first (heights incl. the cage: 0.265 / 0.244 /
// 0.192 / 0.163 / 0.133; widths 0.18-0.19 / 0.12):
//   v0 Gas Cylinder 0.25 (dome shoulder, red valve wheel) / v3 Hazard Drum 0.22 (rolling hoops, red bung)
//   / v1 Lead Box 0.19 (red lid, the cage's bar is its handle) / v2 Poison Bottle 0.15 (skull plate, red screw cap)
//   / v4 Mini Canister 0.12 (biohazard plate, big red cap).
// Parts: body, hazardYellow, suitDark, red.
include <../../lib/rounded.scad>
part = "all";
v = 0;

function ctop(r, z, c) = [[r, z - c], [r - 0.366 * c, z - 0.366 * c], [r - c, z]];
function cbot(r, z, c) = [[r - c, z], [r - 0.366 * c, z + 0.366 * c], [r, z + c]];
function arcp(cx, cz, r, a0, a1, n) = [for (i = [0 : n]) let(a = a0 + (a1 - a0) * i / n) [cx + r * cos(a), cz + r * sin(a)]];
// box with two-facet (30 / 60 deg) edges, bottom at z = 0
module cb(w, d, h, c) hull() {
    translate([0, 0, h / 2]) cube([w, d, h - 2 * c], center = true);
    translate([0, 0, h / 2]) cube([w - 0.732 * c, d - 0.732 * c, h - 0.732 * c], center = true);
    translate([0, 0, h / 2]) cube([w - 2 * c, d - 2 * c, h], center = true);
}
function sector(r0, r1, a) = concat([for (j = [0 : 2]) [r1 * cos(a * j / 2), r1 * sin(a * j / 2)]], [for (j = [2 : -1 : 0]) [r0 * cos(a * j / 2), r0 * sin(a * j / 2)]]);

// ---- hazard stripe band round a cylinder of radius r, z0..z0+h ----
module band(r, z0, h, n = 10) {
    tw = 57.3 * h * tan(40) / r;
    P("hazardYellow") translate([0, 0, z0]) rotate_extrude($fn = 24) polygon([[r - 0.002, 0], [r + 0.0010, 0], [r + 0.0010, h], [r - 0.002, h]]);
    P("suitDark") translate([0, 0, z0 + 0.0005]) for (i = [0 : n - 1]) stripe(r + 0.0002, r + 0.0023, i * 360 / n, 180 / n, tw, h - 0.001);
}
// one helical stripe on a cylinder (polyhedron, nl height steps): angles a0..a0+w at the bottom, turned by tw at the top
module stripe(r0, r1, a0, w, tw, h, nl = 3) {
    pts = [for (l = [0 : nl]) let(b = a0 + tw * l / nl, z = h * l / nl)
           each [[r1 * cos(b), r1 * sin(b), z], [r1 * cos(b + w), r1 * sin(b + w), z], [r0 * cos(b + w), r0 * sin(b + w), z], [r0 * cos(b), r0 * sin(b), z]]];
    faces = concat([for (l = [0 : nl - 1]) for (e = [0 : 3]) let(a = 4 * l + e, b = 4 * l + (e + 1) % 4) each [[a, a + 4, b + 4], [a, b + 4, b]]],
                   [[4 * nl + 3, 4 * nl + 2, 4 * nl + 1, 4 * nl], [0, 1, 2, 3]]);
    polyhedron(pts, faces);
}
// ---- hazard stripe band round a box (w x d), z0..z0+h ----
module boxband(w, d, z0, h, p = 0.026) {
    P("hazardYellow") translate([0, 0, z0]) difference() {
        translate([0, 0, h / 2]) cube([w + 0.002, d + 0.002, h], center = true);
        translate([0, 0, h / 2]) cube([w - 0.004, d - 0.004, h + 0.002], center = true);
    }
    sl = h * tan(40);
    module face(L) intersection() {
        translate([-L / 2 + 0.003, 0]) square([L - 0.006, h - 0.001]);
        for (x = [-L / 2 - sl : p : L / 2]) polygon([[x, 0], [x + p / 2, 0], [x + p / 2 + sl, h], [x + sl, h]]);
    }
    P("suitDark") translate([0, 0, z0 + 0.0005]) for (f = [[0, w, d], [90, d, w], [180, w, d], [270, d, w]]) rotate(f[0])
        translate([0, -f[2] / 2 - 0.0002, 0]) rotate([90, 0, 0]) linear_extrude(0.0020) face(f[1]);
}

// ---- warning plate: drawn in the XZ plane facing -Y, back embedded behind y = 0 (sits on a surface at y = 0) ----
module tref(s) { circle(0.17 * s, $fn = 14); for (a = [90, 210, 330]) rotate(a - 30) polygon(sector(0.27 * s, 0.82 * s, 60)); }
module bio(s) difference() {
    union() { for (a = [90, 210, 330]) rotate(a) translate([0.36 * s, 0]) difference() { circle(0.44 * s, $fn = 18); translate([0.10 * s, 0]) circle(0.32 * s, $fn = 18); }
              difference() { circle(0.34 * s, $fn = 18); circle(0.20 * s, $fn = 18); } }
    circle(0.09 * s, $fn = 12);
}
module skull(s) {
    difference() {
        union() {
            translate([0, 0.12 * s]) circle(0.50 * s, $fn = 20);                                     // cranium
            translate([0, -0.30 * s]) offset(r = 0.08 * s, $fn = 12) square([0.48 * s, 0.30 * s], center = true);   // jaw
        }
        for (sx = [-1, 1]) translate([sx * 0.20 * s, 0.10 * s]) rotate(30) circle(0.15 * s, $fn = 6);  // hexagon eye sockets
        polygon([[-0.06 * s, -0.10 * s], [0.06 * s, -0.10 * s], [0, 0.02 * s]]);                     // nose
        for (x = [-0.12, 0, 0.12]) translate([x * s, -0.40 * s]) square([0.045 * s, 0.17 * s], center = true);   // tooth gaps
    }
    for (a = [-35, 35]) rotate(a) {                                                                  // cross bones
        translate([0, -0.62 * s]) square([1.25 * s, 0.10 * s], center = true);
        for (sx = [-1, 1]) for (sy = [-1, 1]) translate([sx * 0.62 * s, -0.62 * s + sy * 0.055 * s]) circle(0.075 * s, $fn = 12);
    }
}
module plate(w, h, sym, back = 0.006) {
    f = 0.0055;
    module xz(y0, t) translate([0, y0, 0]) rotate([90, 0, 0]) linear_extrude(t) children();
    P("red") {
        xz(back, back + 0.0020) offset(r = 0.004, $fn = 12) square([w - 0.008, h - 0.008], center = true);
        xz(-0.0020, 0.0015) difference() { offset(r = 0.004, $fn = 12) square([w - 0.008, h - 0.008], center = true); square([w - 2 * f, h - 2 * f], center = true); }
    }
    P("hazardYellow") xz(-0.0015, 0.0013) square([w - 2 * f - 0.001, h - 2 * f - 0.001], center = true);
    s = 0.95 * (0.5 * min(w, h) - f) / 0.82;     // symbol fills the yellow ground
    P("suitDark") xz(-0.0024, 0.0016) if (sym == 0) tref(s); else if (sym == 1) bio(0.98 * s); else translate([0, 0.08 * s]) skull(0.68 * s);
}

// ---- the shared silhouette hook: a chunky red carry cage (a jar, flask or tube rack never has one) ----
// Two upright side rails `out` beyond the wall from the floor (with skid feet) up to a carry bar over the top, tied to
// the body by two arms each (z0 / z1). It stands in the XZ plane, so in the front view the item reads as a container
// framed by a red "n" with holes either side, from the heap as a red handle bar across the top. Plain boxes (under 2 cm:
// no chamfer), so the red part's hull and the triangle count stay small. top = upper face of the carry bar.
module cage(r, z0, z1, top, out = 0.024, t = 0.012) P("red") {
    x = r + out - t / 2;                                                                                         // rail centre
    for (sx = [-1, 1]) {
        for (z = [z0, z1]) translate([sx * (r - 0.006 + (out + 0.006) / 2), 0, z + t / 2]) cube([out + 0.006, t, t], center = true);   // arms
        translate([sx * x, 0, top / 2]) cube([t, t + 0.002, top], center = true);                                       // rail
        translate([sx * x, 0, 0.004]) cube([t + 0.006, 0.044, 0.008], center = true);                                   // skid foot
    }
    translate([0, 0, top - t / 2]) cube([2 * x + t, t + 0.002, t], center = true);                                     // carry bar
    translate([0, 0, top - t - 0.002]) cube([0.6 * x, t + 0.006, 0.004], center = true);                                // grip pad
}
// [kind, height]
V = [
    [0, 0.250],   // v0 Gas Cylinder   (g0)
    [2, 0.180],   // v1 Lead Box       (g2)
    [3, 0.150],   // v2 Poison Bottle  (g3)
    [1, 0.220],   // v3 Hazard Drum    (g1)
    [4, 0.120],   // v4 Mini Canister  (g4)
];
k = V[v][0];

if (k == 0) {   // Gas Cylinder: tall cylinder, dome shoulder, red valve with a wheel
    r = 0.045; zs = 0.178; rn = 0.013; zn = 0.214;
    P("body") rotate_extrude($fn = 24) polygon(concat([[0, 0.010], [r, 0.010]], arcp(rn, zs, r - rn, 0, 90, 5), [[rn, zn], [0, zn]]));
    P("suitDark") rotate_extrude($fn = 24) polygon(concat([[0, 0]], cbot(r + 0.002, 0, 0.003), [[r + 0.002, 0.014], [r - 0.004, 0.014], [0, 0.014]]));   // foot ring
    band(r, 0.026, 0.032);
    translate([0, -r, 0.118]) plate(0.056, 0.060, 0);
    cage(r, 0.100, 0.165, 0.265, 0.043, 0.016);
    P("red") {
        translate([0, 0, zn - 0.003]) rotate_extrude($fn = 16) polygon(concat([[0, 0], [0.0125, 0]], ctop(0.0125, 0.020, 0.003), [[0, 0.020]]));   // valve body
        translate([0, -0.012, zn + 0.010]) rotate([90, 0, 0]) cylinder(r = 0.0055, h = 0.010, $fn = 12);                                     // outlet
        translate([0, 0, zn + 0.017]) cylinder(r = 0.0035, h = 0.012, $fn = 12);                                                              // stem
        translate([0, 0, zn + 0.029]) {
            rotate_extrude($fn = 20) translate([0.0185, 0]) circle(0.0045, $fn = 12);                                                         // valve wheel
            for (a = [0, 120, 240]) rotate(a) translate([0.009, 0, 0]) cube([0.019, 0.005, 0.005], center = true);
            cylinder(r = 0.006, h = 0.008, center = true, $fn = 12);
        }
    }
}
if (k == 1) {   // Hazard Drum: wide drum, top/bottom chimes, two rolling hoops, red bung on the lid
    r = 0.056; H = 0.218;
    P("body") {
        rotate_extrude($fn = 24) polygon([[0, 0.004], [r, 0.004], [r, H - 0.006], [0, H - 0.006]]);
        for (z = [0, H - 0.012]) translate([0, 0, z]) rotate_extrude($fn = 24) polygon(concat([[r - 0.003, 0]], cbot(r + 0.004, 0, 0.003), ctop(r + 0.004, 0.012, 0.003), [[r - 0.003, 0.012]]));   // chimes
        for (z = [0.074, 0.146]) translate([0, 0, z]) rotate_extrude($fn = 24) polygon([[r - 0.002, -0.006], [r + 0.0015, -0.006], [r + 0.0050, -0.002], [r + 0.0050, 0.002], [r + 0.0015, 0.006], [r - 0.002, 0.006]]);   // hoops
    }
    band(r, 0.020, 0.040, 10);
    translate([0, -r, 0.110]) plate(0.058, 0.054, 0);
    cage(r + 0.004, 0.088, 0.140, 0.244, 0.028, 0.016);
    P("red") translate([0.028, 0.008, H - 0.008]) {
        cylinder(r = 0.0135, h = 0.010, $fn = 16);
        translate([0, 0, 0.009]) hull() { cube([0.020, 0.006, 0.002], center = true); translate([0, 0, 0.006]) cube([0.016, 0.005, 0.002], center = true); }
    }
    P("red") translate([-0.026, 0.014, H - 0.008]) cylinder(r = 0.008, h = 0.0085, $fn = 12);               // vent plug
}
if (k == 2) {   // Lead Box: chunky chamfered box, red lid with a carry handle, stripe band, warning plate
    w = 0.128; d = 0.100; hb = 0.126; hl = 0.022;
    P("body") cb(w, d, hb, 0.006);
    boxband(w, d, 0.014, 0.026);
    translate([0, -d / 2, 0.074]) plate(0.072, 0.054, 0, 0.004);
    cage(w / 2, 0.050, 0.104, 0.192, 0.030, 0.016);
    P("red") {
        translate([0, 0, hb - 0.004]) cb(w + 0.006, d + 0.006, hl, 0.005);                                       // lid

    }
}
if (k == 3) {   // Poison Bottle: shouldered bottle, skull plate, red screw cap
    r = 0.036; zs = 0.088; rn = 0.0135; zn = 0.116;
    P("body") rotate_extrude($fn = 24) polygon(concat([[0, 0]], cbot(r, 0, 0.004), arcp(rn + 0.004, zs, r - rn - 0.004, 0, 80, 4), [[rn, zs + 0.020], [rn, zn], [0, zn]]));
    band(r, 0.008, 0.020, 8);
    translate([0, -r, 0.056]) plate(0.054, 0.054, 2);
    cage(r, 0.034, 0.078, 0.163, 0.024, 0.013);
    P("red") translate([0, 0, zn - 0.004]) {
        rotate_extrude($fn = 20) polygon(concat([[0, 0]], cbot(rn + 0.0045, 0, 0.002), ctop(rn + 0.0045, 0.026, 0.004), [[0, 0.026]]));    // screw cap
        for (i = [0 : 11]) rotate(i * 30) translate([rn + 0.0045, 0, 0.004]) cube([0.003, 0.0035, 0.016]);                              // grip ribs
        translate([0, 0, 0.024]) cylinder(r1 = 0.008, r2 = 0.006, h = 0.010, $fn = 12);
    }
}
if (k == 4) {   // Mini Canister: squat round canister, biohazard plate, oversized red cap
    r = 0.034; zt = 0.084;
    P("body") rotate_extrude($fn = 24) polygon(concat([[0, 0]], cbot(r, 0, 0.005), ctop(r, zt, 0.006), [[0, zt]]));
    band(r, 0.010, 0.018, 8);
    translate([0, -r, 0.054]) plate(0.046, 0.040, 1);
    cage(r, 0.032, 0.066, 0.133, 0.022, 0.013);
    P("red") translate([0, 0, zt - 0.004]) {
        rotate_extrude($fn = 20) polygon(concat([[0, 0]], cbot(0.027, 0, 0.002), ctop(0.027, 0.030, 0.005), [[0, 0.030]]));
        for (i = [0 : 11]) rotate(i * 30 + 15) translate([0.027, 0, 0.004]) cube([0.003, 0.004, 0.020]);
        translate([0, 0, 0.029]) cylinder(r = 0.009, h = 0.007, $fn = 12);
    }
}
