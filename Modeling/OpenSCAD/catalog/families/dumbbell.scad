// Family: dumbbell — hero-gym hex dumbbells, a 5-step size series (demo family).
// Units: meters. Z up, front = -Y, origin = bottom-center. Lies on its side along X,
// resting on a flat face of the two hex heads.
// Look: rubber-coated hex heads (owner color) with double-chamfered ends and a sunken waist groove,
// the weight number embossed on the top and bottom flats, a chamfered steel end plate with the
// raised team chevron on each outer face, chunky steel collar flanges and a knurled steel grip
// (a few raised rings and a bulged center).
// Parts: body (hex heads), trim (weight numbers, chevrons, waist bands), steel (handle, collars, end plates).
include <../../lib/rounded.scad>
part = "all";
v = 0;

// size factor per variant (1.0 = spec envelope 0.42 x 0.18 x 0.18), weight label
V = [[0.60, "5"], [0.70, "10"], [0.80, "15"], [0.90, "20"], [1.00, "25"]];
f = V[v][0]; KG = V[v][1];

R   = 0.0875 * f;            // hex head circumradius (corner-to-corner = 2R along Y)
HL  = 0.126 * f;             // head length along X
GL  = 0.128;                 // grip length between the collars (a hand does not shrink)
CT  = 0.010 * f + 0.002;     // inner collar thickness
EC  = 0.006;                 // end plate thickness
gr  = 0.0135 + 0.0035 * f;   // grip radius
b   = 0.010 * f + 0.003;     // head bevel
fz  = R * cos(30);           // flat-to-flat half height -> axis height
hx  = GL / 2 + CT + HL / 2;  // head center x
fn6 = 6;

// hex prism along X (flat faces up/down) from x0 to x1, circumradius r, end chamfer c
module hexSeg(x0, x1, r, c) hull() {
    translate([x0, 0, 0]) rotate([0, 90, 0]) rotate([0, 0, 30]) cylinder(r1 = r - c, r2 = r, h = c, $fn = fn6);
    translate([x0 + c, 0, 0]) rotate([0, 90, 0]) rotate([0, 0, 30]) cylinder(r = r, h = x1 - x0 - 2 * c, $fn = fn6);
    translate([x1 - c, 0, 0]) rotate([0, 90, 0]) rotate([0, 0, 30]) cylinder(r1 = r, r2 = r - c, h = c, $fn = fn6);
}
// round disc along X, chamfered both sides
module disc(x0, x1, r, c, fn = 14) hull() {
    translate([x0, 0, 0]) rotate([0, 90, 0]) cylinder(r1 = r - c, r2 = r, h = c, $fn = fn);
    translate([x1 - c, 0, 0]) rotate([0, 90, 0]) cylinder(r1 = r, r2 = r - c, h = c, $fn = fn);
}
// team chevron, 2D, unit size ~1
module chevron2d() polygon([[-0.9, -0.3], [0, 0.42], [0.9, -0.3], [0.9, -0.78], [0, -0.06], [-0.9, -0.78]]);

// one head on the +X side (inner face at x = a, outer at x = a + HL)
module head(sx) {
    a = GL / 2 + CT;
    w = HL * 0.16;                       // waist groove width
    g = 0.0035 + 0.002 * f;              // groove depth
    xm = a + HL * 0.36;                  // groove center (closer to the grip)
    P("body") {
        hexSeg(a, xm - w / 2 + 0.002, R, b);
        hexSeg(xm + w / 2 - 0.002, a + HL, R, b);
        hexSeg(xm - w / 2 - 0.002, xm + w / 2 + 0.002, R - g, 0.001);
    }
    P("trim") hexSeg(xm - w * 0.3, xm + w * 0.3, R - g + 0.0018, 0.0008);       // painted band in the groove
    // weight number on the top flat of the outer block
    P("trim") translate([a + HL * 0.69, 0, fz - 0.0006]) mirror([sx < 0 ? 1 : 0, 0, 0])
        linear_extrude(0.0026) text(KG, size = min(0.6 * R, HL * (len(KG) > 1 ? 0.30 : 0.42)), font = "Liberation Sans:style=Bold",
            halign = "center", valign = "center", $fn = 4);
    // steel end plate (chamfered hexagon) + raised chevron
    P("steel") translate([a + HL - 0.001, 0, 0]) rotate([0, 90, 0]) rotate([0, 0, 30]) hull() {
        cylinder(r = R * 0.66, h = EC - 0.0025, $fn = 6);
        cylinder(r = R * 0.66 - 0.0025, h = EC, $fn = 6);
    }
    P("trim") translate([a + HL + EC - 0.0015, 0, 0]) rotate([0, 90, 0]) rotate([0, 0, 90])
        linear_extrude(0.0028) scale(R * 0.36) chevron2d();
    // collar flange
    P("steel") disc(GL / 2 - 0.002, a + 0.002, R * 0.52, 0.0025, 20);
}

translate([0, 0, fz]) {
    head(1);
    mirror([1, 0, 0]) head(-1);
    P("steel") {
        // grip: slightly bulged in the center
        hull() {
            rotate([0, 90, 0]) cylinder(r = gr, h = GL + 0.004, center = true, $fn = 14);
            rotate([0, 90, 0]) cylinder(r = gr + 0.0018, h = GL * 0.45, center = true, $fn = 14);
        }
        // knurl rings: two pairs framing the hand
        for (x = [-0.046, -0.036, 0.036, 0.046]) translate([x, 0, 0]) disc(-0.003, 0.003, gr + 0.0035, 0.0015);
        // neck rings against the collars
        for (s = [-1, 1]) translate([s * (GL / 2 - 0.007), 0, 0]) disc(-0.005, 0.005, gr + 0.005, 0.002);
    }
}
