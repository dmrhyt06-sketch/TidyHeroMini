// Family: weight_plate — hero-gym weight plates lying flat, 5 diameters (demo family).
// Units: meters. Z up (= Unity Y, through the center hole), front = -Y, origin = bottom-center.
// Look (both faces alike, it hangs on a plate tree): chamfered thick rim, recessed web with three
// kidney-shaped grip slots, the weight number and two team chevrons embossed on the web, a raised
// chamfered hexagon hub (trim) and a steel sleeve with flanged lips around the bar hole.
// Parts: body (plate), trim (hub, number, chevrons), steel (sleeve).
include <../../lib/rounded.scad>
part = "all";
v = 0;

// size factor per variant (1.0 = spec envelope 0.45 x 0.05 x 0.45), weight label
V = [[0.60, "5"], [0.70, "10"], [0.80, "15"], [0.90, "20"], [1.00, "25"]];
f = V[v][0]; KG = V[v][1];

R   = 0.225 * f;                       // outer radius
T   = 0.028 + 0.020 * (f - 0.6) / 0.4; // thickness 0.028 .. 0.048 (+2 mm sleeve)
rw  = 0.020 * f + 0.010;               // rim width
e   = T * 0.28;                        // web recess depth per face
c   = 0.0045 + 0.002 * f;              // rim chamfer
rh  = 0.026;                           // center hole radius (fixed bar size)
rs  = 0.036;                           // steel sleeve outer radius
rx  = 0.050 + 0.035 * f;               // hex hub circumradius
gr  = R - rw - (R - rw - rx * 0.87) * 0.45;   // slot / emblem circle radius
fnP = 40;
z0 = 0.001;                            // plate bottom (sleeve lips stick out 1 mm)

module slot2d() {   // kidney slot along the emblem circle, centered at angle 0
    sw = min(0.40 * (R - rw - rx * 0.87), 0.034);
    for (a = [-17, 0]) hull() for (b = [a, a + 17]) rotate(b) translate([gr, 0]) circle(r = sw / 2, $fn = 10);
}
module chevron2d() polygon([[-0.9, -0.3], [0, 0.42], [0.9, -0.3], [0.9, -0.78], [0, -0.06], [-0.9, -0.78]]);
// web decor on one face (z = web surface, pointing +Z)
module decor() {
    ts = min((R - rw - rx * 0.87) * 0.50, 0.05);
    rotate(270) translate([gr, 0]) rotate(90) text(KG, size = ts, font = "Liberation Sans:style=Bold", halign = "center", valign = "center", $fn = 4);
    for (a = [30, 150]) rotate(a) translate([gr, 0]) rotate(-90) scale(ts * 0.62) chevron2d();
}
SLOTS = [90, 210, 330];

P("body") difference() {
    translate([0, 0, z0]) rotate_extrude($fn = fnP) polygon([
        [rs - 0.001, e + 0.002], [R - rw, e], [R - rw * 0.55, 0], [R - c, 0], [R, c],
        [R, T - c], [R - c, T], [R - rw * 0.55, T], [R - rw, T - e], [rs - 0.001, T - e - 0.002]]);
    for (a = SLOTS) rotate(a) translate([0, 0, -0.01]) linear_extrude(T + 0.02) slot2d();
}

P("trim") translate([0, 0, z0]) {
    // hexagon hub, chamfered, both faces
    difference() {
        for (s = [0, 1]) translate([0, 0, s * T]) mirror([0, 0, s]) hull() {
            translate([0, 0, e]) cylinder(r = rx, h = 0.001, $fn = 6);
            cylinder(r = rx - 0.004, h = e + 0.001, $fn = 6);
        }
        translate([0, 0, -0.01]) cylinder(r = rs - 0.002, h = T + 0.02, $fn = 20);
    }
    translate([0, 0, e + 0.002]) cylinder(r = rx * 0.866, h = T - 2 * e - 0.004, $fn = 6);   // hub core joins both faces
    // number + chevrons on the top web and (mirrored) on the bottom web
    translate([0, 0, T - e - 0.0008]) linear_extrude(0.0032) decor();
    translate([0, 0, e + 0.0008]) mirror([0, 0, 1]) linear_extrude(0.0032) mirror([1, 0, 0]) decor();
}

P("steel") difference() {
    union() {
        cylinder(r = rs, h = T + 2 * z0, $fn = 16);
        for (z = [0, T + 2 * z0 - 0.004]) translate([0, 0, z]) hull() {
            cylinder(r = rs + 0.003, h = 0.004 - 0.0015, $fn = 16);
            translate([0, 0, z == 0 ? 0 : 0.0015]) cylinder(r = rs + 0.0015, h = 0.0025, $fn = 16);
        }
    }
    translate([0, 0, -0.01]) cylinder(r = rh, h = 0.2, $fn = 16);
    for (z = [-0.001, T + 2 * z0 - 0.002]) translate([0, 0, z]) cylinder(r1 = rh + 0.0025, r2 = rh, h = 0.003, $fn = 16);   // chamfered hole edge
}
