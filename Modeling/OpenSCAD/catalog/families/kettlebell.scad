// Family: kettlebell — hero-gym kettlebells, 5-step size series (demo family).
// Units: meters. Z up, front = -Y, origin = bottom-center, standing on its foot.
// Look: smooth painted bell (owner color, slightly flattened front-to-back) with a raised trim band
// below the belly, rounded shoulder bosses where the polished steel handle enters, a curved trim
// hexagon badge with the raised team chevron on the front, a curved trim plaque with the embossed
// weight number on the back, and a chamfered rubber foot ring.
// Parts: body (bell, bosses, chevron, number), trim (band, badge, plaque), steel (handle), rubber (foot).
include <../../lib/rounded.scad>
part = "all";
v = 0;

// size factor per variant (1.0 = spec envelope 0.26 x 0.34 x 0.22), weight label
V = [[0.60, "8"], [0.70, "12"], [0.80, "16"], [0.90, "20"], [1.00, "24"]];
f = V[v][0]; KG = V[v][1];

R   = 0.128 * f;           // bell radius (width 2R)
SY  = 0.80;                // front-to-back flattening
ph  = 0.012 * f;           // foot ring height
cz  = ph + R * 0.8125;     // bell center height
hr  = 0.0115 + 0.0085 * f; // handle bar radius
zt  = 0.34 * f - hr;       // handle bar center at the top
FN  = 28;

// bell profile: flat base -> belly -> rounded crown
A0 = -56;
function bp(a) = [R * cos(a), cz + R * sin(a)];
module profile(grow = 0) offset(delta = grow) polygon(concat(
    [[0, ph + 0.0001], [R * cos(A0) - 0.008 * f, ph + 0.0001]],
    [for (a = [A0 + 4 : 13 : 52]) bp(a)],
    [[R * 0.55, cz + R * 0.85], [R * 0.30, cz + R * 0.925], [0, cz + R * 0.945]]));
module bell(grow = 0) scale([1, SY, 1]) rotate_extrude($fn = FN) intersection() {
    profile(grow); translate([0, -1]) square(2);
}

// handle center line: squared-off arch (superellipse) whose feet sink into the bell shoulders
HA = R * 0.66;                            // half width of the window
z0 = cz + R * 0.48;                       // arch base
function hp(t) = let(c = cos(t), s = sin(t)) [HA * (c < 0 ? -1 : 1) * pow(abs(c), 0.55), z0 + (zt - z0) * pow(abs(s), 0.45) * (s < 0 ? -1 : 1)];
HPTS = [for (t = [-14, 0, 14, 30, 48, 68, 90, 112, 132, 150, 166, 180, 194]) hp(t)];

P("body") {
    bell();
    // shoulder bosses around the handle feet
    for (s = [-1, 1]) translate([s * HA * 1.02, 0, cz + R * 0.70]) scale([1, 1, 0.8]) sphere(r = hr * 1.55, $fn = 12);
}

P("rubber") difference() {
    rotate_extrude($fn = 24) polygon([[R * 0.40, 0], [R * cos(A0) - 0.004 * f, 0], [R * cos(A0) + 0.001, ph * 0.55], [R * cos(A0) - 0.002, ph + 0.002], [R * 0.40, ph + 0.002]]);
    translate([0, 0, -0.01]) cylinder(r = R * 0.30, h = 0.1, $fn = 12);
}

P("trim") {
    // raised band below the belly
    intersection() {
        bell(0.0035);
        translate([0, 0, cz - R * 0.47]) cylinder(r = 2 * R, h = R * 0.10, $fn = 8);
    }
    // front badge: hexagon following the curve of the bell
    intersection() {
        bell(0.004);
        translate([0, 0, cz + R * 0.06]) rotate([90, 0, 0]) rotate([0, 0, 30]) cylinder(r = R * 0.40, h = R, $fn = 6);
    }
    // back plaque for the weight number
    intersection() {
        bell(0.004);
        translate([0, 0, cz + R * 0.04]) rotate([-90, 0, 0]) linear_extrude(R) rr2(R * 0.84, R * 0.52, R * 0.12);
    }
}
P("body") {
    // raised chevron on the badge
    translate([0, -SY * R * 0.985 + 0.001, cz + R * 0.06]) rotate([90, 0, 0]) linear_extrude(0.0085) scale(R * 0.26)
        polygon([[-0.9, -0.55], [0, 0.35], [0.9, -0.55], [0.9, -1.05], [0, -0.15], [-0.9, -1.05]]);
    // embossed weight number on the back plaque
    translate([0, SY * R * 0.985 - 0.001, cz + R * 0.04]) rotate([-90, 0, 0]) rotate([0, 0, 180]) linear_extrude(0.0085)
        text(KG, size = R * 0.34, font = "Liberation Sans:style=Bold", halign = "center", valign = "center", $fn = 4);
}

// polished handle: hulled sphere chain along the arch
P("steel") for (i = [0 : len(HPTS) - 2]) hull() {
    translate([HPTS[i][0], 0, HPTS[i][1]]) sphere(r = hr, $fn = 11);
    translate([HPTS[i + 1][0], 0, HPTS[i + 1][1]]) sphere(r = hr, $fn = 11);
}
