// Family: wrist_launcher — wrist gadgets standing on their cuff (forearm axis = Z, device on the -Y side).
// Units: meters. Z up, front = -Y, origin = bottom-center.
// Demo variants (7, 4, 0, 5, 1) are hand-shaped: a sculpted cuff (rolled rims, recessed middle band,
// riveted hinge clasp on the back) carrying a chamfered, layered device on the front.
// Non-demo variants (2, 3, 6) keep the old plain cuff and devices.
include <../../lib/rounded.scad>
part = "all";
v = 0;

// [inner r bottom, inner r top, height, wall]
V = [
    [0.036, 0.034, 0.07, 0.008],   // 0 line launcher with spool
    [0.040, 0.034, 0.12, 0.008],   // 1 cartridge bracer (long, tapered)
    [0.036, 0.034, 0.07, 0.008],   // 2 grappling hook cuff
    [0.034, 0.034, 0.042, 0.007],  // 3 comm wristband
    [0.036, 0.035, 0.08, 0.009],   // 4 shield emitter
    [0.036, 0.034, 0.075, 0.008],  // 5 twin dart blaster
    [0.040, 0.035, 0.11, 0.008],   // 6 finned armor bracer
    [0.036, 0.035, 0.08, 0.008],   // 7 coil bracer
];
R1 = V[v][0]; R2 = V[v][1]; H = V[v][2]; T = V[v][3];
FN = 36;

module cuff() difference() {
    cylinder(r1 = R1 + T, r2 = R2 + T, h = H, $fn = FN);
    translate([0, 0, -0.01]) cylinder(r1 = R1 + 0.0005, r2 = R2 - 0.0005, h = H + 0.02, $fn = FN);
}
module band(z, h = 0.01, g = 0.003) {
    rr = R1 + T + (R2 - R1) * (z + h / 2) / H;
    translate([0, 0, z]) difference() {
        cylinder(r = rr + g, h = h, $fn = FN);
        translate([0, 0, -0.01]) cylinder(r = rr - 0.003, h = h + 0.02, $fn = FN);
    }
}
RO = (R1 + R2) / 2 + T;   // mean outer radius

// ---------------------------------------------------------------------------------------------
// Hand-shaped helpers (demo variants)
// ---------------------------------------------------------------------------------------------
RIMX = v == 0 || v == 1 ? 0.0025 : 0;              // thicker wall where the old cuff had proud trim bands (keeps the width)
function ro(z) = R1 + T + RIMX + (R2 - R1) * z / H; // outer radius at height z
LIP = 0.012;                                        // rim height
REC = 0.0035;                                       // recess depth of the middle band

// cuff: rolled rims top and bottom, recessed middle band, chamfered inner edges
module cuff2() rotate_extrude($fn = 12) polygon([
    [R1 + 0.002, 0], [ro(0) - 0.003, 0], [ro(0.003), 0.003], [ro(LIP - 0.003), LIP - 0.003],
    [ro(LIP) - REC, LIP], [ro(H - LIP) - REC, H - LIP],
    [ro(H - LIP + 0.003), H - LIP + 0.003], [ro(H - 0.003), H - 0.003], [ro(H) - 0.003, H], [R2 + 0.002, H],
    [R2, H - 0.002], [R1, 0.002]]);

// chamfered box centered on the origin
module cbox(w, d, h, c) hull() {
    cube([w - 2 * c, d, h - 2 * c], center = true);
    cube([w, d - 2 * c, h - 2 * c], center = true);
    cube([w - 2 * c, d - 2 * c, h], center = true);
}
// riveted hinge clasp on the back (+Y), sitting in the recessed band
module clasp() {
    zc = H / 2; y0 = ro(zc) - REC;
    for (s = [-1, 1]) translate([s * 0.009, y0 + 0.0012, zc]) cbox(0.014, 0.006, H - 2 * LIP - 0.002, 0.002);
    translate([0, y0 + 0.002, zc]) cylinder(r = 0.0042, h = H - 2 * LIP, center = true, $fn = 6);   // hinge pin
    for (s = [-1, 1], z = [-1, 1]) translate([s * 0.009, y0 + 0.0032, zc + z * (H / 2 - LIP - 0.008)]) rotate([-90, 0, 0])
        cylinder(r1 = 0.0038, r2 = 0.0026, h = 0.0026, $fn = 6);
}
// chamfered hexagon plate facing -Y
module hexp(r, t, c) rotate([90, 0, 0]) rotate([0, 0, 30]) hull() {
    cylinder(r = r, h = t - c, $fn = 6); cylinder(r = r - c, h = t, $fn = 6); }
// device mount surface: front of the recessed band
function yf(z) = -(ro(z) - REC);

// ---------------------------------------------------------------------------------------------
if (v == 7 || v == 4 || v == 0 || v == 5 || v == 1) armory_launcher();

// Non-demo variants (unchanged)
// ---------------------------------------------------------------------------------------------
if (v == 2) {
    P("body") cuff();
    P("steel") {
        translate([0, -RO - 0.01, H / 2]) cube([0.032, 0.026, 0.05], center = true);
        translate([0, -RO - 0.016, H / 2]) cylinder(r = 0.008, h = 0.06, $fn = 14);
    }
    P("gold") translate([0, -RO - 0.016, H / 2 + 0.06]) {
        sphere(0.012, $fn = 16);
        for (a = [0, 120, 240]) rotate([0, 0, a]) {
            rod([0, 0, 0], [0.022, 0, 0.012], 0.0045, 8);
            rod([0.022, 0, 0.012], [0.026, 0, 0.03], 0.0045, 8);
            rod([0.026, 0, 0.03], [0.017, 0, 0.038], 0.0045, 8);
        }
    }
    P("trim") band(0.01, 0.012);
}
if (v == 3) {
    P("body") cuff();
    P("dark") translate([0, -RO + 0.004, H / 2]) rotate([90, 0, 0]) linear_extrude(0.012) rr2(0.056, 0.042, 0.01);
    P("screen") translate([0, -RO - 0.008, H / 2]) rotate([90, 0, 0]) linear_extrude(0.002) rr2(0.044, 0.03, 0.006);
    P("trim") for (a = [-35, 35]) rotate([0, 0, a]) translate([0, -RO - 0.002, H / 2]) rotate([90, 0, 0]) cylinder(r = 0.006, h = 0.008, $fn = 12);
}
if (v == 6) {
    P("body") cuff();
    P("trim") for (i = [0 : 2]) translate([0, -RO + 0.004, 0.012 + i * 0.033]) rotate([90, 0, 0])
        linear_extrude(0.012) polygon([[-0.03, 0], [0.03, 0], [0.024, 0.018], [0, 0.03], [-0.024, 0.018]]);
    P("steel") for (a = [90, 270, 0, 180]) if (a != 270) rotate([0, 0, a]) translate([RO - 0.004, 0, 0.012])
        rotate([90, 0, 90]) linear_extrude(0.01) polygon([[-0.012, 0], [0.012, 0], [0.004, 0.085], [-0.004, 0.085]]);
}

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
// Armory restyle of demo variants 7, 4, 0, 5, 1: faceted cuff with thick lips and a big bolted
// device. No nozzle-on-the-wrist look: v0 is a winch drum, v5 two square pods.
// ---------------------------------------------------------------------------------------------
module armory_launcher() {
    zc = H / 2;
    P("body") { cuff2(); clasp(); }
    if (v == 7) {
        yc = -0.049;
        P("dark") {
            translate([0, yf(zc) + 0.002, zc]) cbox(0.050, 0.016, H - 0.010, 0.005);
            for (z = [0.0085, H - 0.0085]) hull() {
                translate([0, yf(z) + 0.002, z]) cbox(0.046, 0.010, 0.016, 0.004);
                translate([0, yc, z]) a_zo(-0.0075, 0.0075, 0.0235, 0.0235, 0.004, 8);   // 0.5 mm inside the cuff ends (flush, they z-fought)
            }
        }
        P("glowYellow") translate([0, yc, 0.012]) a_zo(0, H - 0.024, 0.0115, 0.0115, 0.002, 8);
        P("gold") for (i = [0 : 2]) translate([0, yc, 0.0255 + i * 0.0155]) rotate_extrude($fn = 8) translate([0.0165, 0]) circle(r = 0.0066, $fn = 6);
    }
    if (v == 4) {
        y0 = yf(zc) + 0.004;
        P("steel") {
            translate([0, y0, zc]) hexp(0.0400, 0.012, 0.004);
            for (s = [-1, 1]) translate([s * 0.0295, y0 - 0.012, zc]) rotate([90, 0, 0]) cylinder(r1 = 0.0065, r2 = 0.0045, h = 0.003, $fn = 6);
        }
        P("trim") difference() {
            translate([0, y0 - 0.009, zc]) hexp(0.0290, 0.007, 0.002);
            translate([0, y0 - 0.006, zc]) hexp(0.0205, 0.02, 0);
        }
        P("glowCyan") translate([0, y0 - 0.008, zc]) rotate([90, 0, 0]) rotate([0, 0, 30]) cylinder(r1 = 0.0215, r2 = 0.0135, h = 0.0078, $fn = 6);
    }
    if (v == 0) {
        y0 = yf(zc); yd = -0.053;
        P("steel") {
            translate([0, y0 - 0.006, zc]) cbox(0.060, 0.022, 0.066, 0.007);
            for (s = [-1, 1]) translate([s * 0.0235, yd, zc]) rotate([0, 90, 0]) rotate(22.5) a_disc([0, 0, 0.0225], 0.008, 0.002, 8);
        }
        P("trim") translate([0, yd, zc]) rotate([0, 90, 0]) rotate(22.5) a_disc([0, 0, 0.0170], 0.042, 0.002, 8);
        P("dark") {
            translate([0, yd, zc]) rotate([0, 90, 0]) a_disc([0, 0, 0.0085], 0.062, 0.002, 6);
            translate([0, y0 - 0.008, H - 0.002]) cbox(0.040, 0.026, 0.046, 0.006);
        }
    }
    if (v == 5) {
        y0 = yf(zc);
        P("dark") {
            translate([0, y0 - 0.008, zc - 0.006]) cbox(0.058, 0.024, 0.060, 0.007);
            for (s = [-1, 1]) translate([s * 0.014, -0.058, 0.086]) a_box(0.024, 0.017, 0.016, 0.004);   // front 0.5 mm behind the steel pods (was flush)
        }
        P("steel") {
            for (s = [-1, 1]) translate([s * 0.014, -0.0575, 0.056]) a_box(0.021, 0.019, 0.064, 0.004);
        }
        P("glowRed") for (s = [-1, 1]) translate([s * 0.014, -0.0655, 0.058]) a_box(0.010, 0.004, 0.030, 0.001);
    }
    if (v == 1) {
        P("dark") {
            hull() for (z = [LIP, H - LIP]) translate([0, yf(z) + 0.002, z]) cbox(0.064, 0.014, 0.012, 0.004);
        }
        P("glowYellow") for (i = [0 : 2]) let(z = 0.028 + i * 0.032) translate([0, yf(z) - 0.0085, z]) a_xo(-0.020, 0.020, 0.0108, 0.0108, 0.002, 8);
        P("trim") {
            for (i = [0 : 2], s = [-1, 1]) let(z = 0.028 + i * 0.032) translate([s * 0.024, yf(z) - 0.0085, z]) a_xo(-0.006, 0.006, 0.0125, 0.0125, 0.003, 8);
        }
    }
}
