// Family: energy_bow — recurve / long / compound / energy bows and a quiver of arrows (hero gear), lying flat.
// Units: meters. Z up, front = -Y, origin = bottom-center. Bows lie in the XY plane, string on the -Y side.
// Parts: body (owner hero color limbs / quiver), grip material, string (white or glow), accent metal.
include <../../lib/rounded.scad>
part = "all";
v = 0;

// [type, half length LH, depth D, recurve RC, limb width at riser W0, at tip W1, string part, grip part, accent part]
// type: 0 arc bow, 1 compound, 2 wing bow, 3 quiver with arrows; extras below by variant index
V = [
    [0, 0.50, 0.20, 0.08,  0.020, 0.010, "white",     "leather", "gold"],   // 0 Kıvrık Uçlu Yay
    [0, 0.56, 0.16, 0.0,   0.017, 0.009, "white",     "leather", "steel"],  // 1 Uzun Yay
    [1, 0.40, 0.17, 0.0,   0.020, 0.012, "white",     "dark",    "steel"],  // 2 Makaralı Yay
    [0, 0.48, 0.22, 0.03,  0.022, 0.010, "glowCyan",  "dark",    "steel"],  // 3 Enerji Yayı
    [2, 0.46, 0.20, 0.05,  0.022, 0.010, "white",     "leather", "gold"],   // 4 Kanatlı Yay
    [0, 0.44, 0.26, 0.0,   0.045, 0.008, "glowYellow","leather", "gold"],   // 5 Hilal Yay
    [3, 0.30, 0.0,  0.0,   0.0,   0.0,   "white",     "leather", "gold"],   // 6 Oklu Sadak
    [0, 0.36, 0.17, 0.06,  0.018, 0.010, "white",     "leather", "steel"],  // 7 Oklu Kısa Yay
];
p = V[v];
TY = p[0]; LH = p[1]; D = p[2]; RC = p[3]; W0 = p[4]; W1 = p[5]; SP = p[6]; GP = p[7]; AP = p[8];
$fn = 10;
N = 7;
ZL = 0.005; TL = 0.018;          // limb z range
yoff = -RC / 2;                  // keep the bow centered in Y

function lp(t) = [LH * t, D / 2 - D * t * t + RC * pow(max(0, (t - 0.7) / 0.3), 2) + yoff];
function lw(t) = W0 * (1 - t) + W1 * t;
module limb2d() for (i = [0 : N - 1]) hull() {
    translate(lp(i / N)) circle(r = lw(i / N), $fn = 8);
    translate(lp((i + 1) / N)) circle(r = lw((i + 1) / N), $fn = 8);
}
module both() { children(); mirror([1, 0, 0]) children(); }
module arrow(len, glow = false) {   // along +Y from origin (nock) at z = zc
    P(SP) translate([0, len / 2, 0]) yrod(len, 0.0045, 6);
    P(AP) translate([0, len, 0]) rotate([-90, 0, 0]) cylinder(r1 = 0.013, r2 = 0.004, h = 0.04, $fn = 6);
    P("body") for (a = [0, 90]) rotate([0, a, 0]) translate([0, 0.012, -0.0015]) linear_extrude(0.003)
        polygon([[0, 0], [0.018, 0.0], [0.0, 0.07], [-0.018, 0]]);
}

// ---------------------------------------------------------------------------------------------
// Hand-shaped bows (demo variants 0, 1, 3, 4, 5). Same outline, string line and string plane as
// before (they hang face-on on fx_bow_rail), but: limbs with chamfered edges that thin toward the
// tips, an inlay strip along each limb, a sculpted riser with an arrow shelf and a raised team chevron
// on both faces, a chunky wrapped grip, teardrop tip caps with nocks, and a served string with a
// nocking point. Per variant: v0 gold limb bolts, v1 steel horn tips, v3 glowing inlays + crystal
// node, v4 layered feathers with gold ribs, v5 gold edge ridge on the crescent.
// ---------------------------------------------------------------------------------------------
NEW = (TY == 0 || TY == 2) && v != 7;
ZM = ZL + TL / 2;                                       // string / limb mid plane
NS = 6;                                                 // limb segments
function th(t) = TL * (1 - 0.38 * t);                   // limb thickness
function tang(t) = let(a = lp(min(t, 0.999)), b = lp(min(t, 0.999) + 0.001)) (b - a) / norm(b - a);

module ldisc(p, w, h, c = 0.004) {   // chamfered disc at 2D point p, mid plane ZM
    cc = min(c, h * 0.3, w * 0.45);
    translate([p[0], p[1], ZM - h / 2]) {
        cylinder(r = w - cc, h = h, $fn = 8);
        translate([0, 0, cc]) cylinder(r = w, h = h - 2 * cc, $fn = 8);
    }
}
module limb3d() for (i = [0 : NS - 1]) hull() {
    ldisc(lp(i / NS), lw(i / NS) * 1.18, th(i / NS) * 1.08);
    ldisc(lp((i + 1) / NS), lw((i + 1) / NS) * 1.18, th((i + 1) / NS) * 1.08);
}
// raised strip on both faces along the limb, from t0 to t1, width factor k
module inlay(t0, t1, k = 0.46, dz = 0.0024) for (i = [0 : 2 : 4]) let(a = t0 + (t1 - t0) * i / 6, b = t0 + (t1 - t0) * (i + 1) / 6)
    for (s = [-1, 1]) hull() for (t = [a, b]) translate(concat(lp(t), [ZM + s * th(t) / 2 - (s > 0 ? 0.0004 : dz - 0.0004)]))
        cylinder(r = max(0.004, lw(t) * k), h = dz, $fn = 6);
// edge ridge along the back (+Y side away from the string) of a limb: used by the crescent
module ridge(t0, t1) for (i = [0 : 5]) let(a = t0 + (t1 - t0) * i / 6, b = t0 + (t1 - t0) * (i + 1) / 6)
    hull() for (t = [a, b]) let(n = [-tang(t)[1], tang(t)[0]]) translate(concat(lp(t) + n * (lw(t) - 0.002), [ZM]))
        scale([1, 1, 1.1]) sphere(r = max(0.0035, min(th(t) / 2 + 0.0012, 0.0105)), $fn = 8);
module riser2d(ry) hull() {
    for (s = [-1, 1]) translate([s * 0.088, ry - 0.004]) circle(r = W0 * 0.85, $fn = 10);
    translate([0, ry + 0.006]) circle(r = W0 + 0.009, $fn = 14);
}
module chev2d() polygon([[-0.9, -0.3], [0, 0.42], [0.9, -0.3], [0.9, -0.78], [0, -0.06], [-0.9, -0.78]]);

if (NEW) armory_bow();

if (TY == 0 && v == 7) translate([0, v == 7 ? -0.2 : 0, 0]) {
    P("body") translate([0, 0, ZL]) linear_extrude(TL) both() limb2d();
    if (TY == 2) P("body") translate([0, 0, ZL + 0.003]) linear_extrude(TL - 0.006) both()   // feather plates
        for (t = [0.1, 0.27, 0.44, 0.61]) let(a = lp(t), b = lp(t + 0.15))
            polygon([a, b, [a[0] - 0.035, a[1] + 0.11 * (1.15 - t)], [a[0] - 0.01, a[1] + 0.02]]);
    // riser + grip
    P(AP) translate([0, D / 2 + yoff, 0]) linear_extrude(0.03) hull() {
        for (s = [-1, 1]) translate([s * 0.085, -0.004]) circle(r = W0 * 0.9);
        translate([0, 0.01]) circle(r = W0 + 0.01, $fn = 12);
    }
    P(GP) translate([0, D / 2 + yoff + 0.002, 0.015]) rotate([0, 90, 0]) scale([1, 1.1, 1]) cylinder(r = 0.02, h = 0.08, center = true, $fn = 10);
    // tip caps
    P(AP) both() translate(concat(lp(1), [ZL + TL / 2])) sphere(r = W1 + 0.004, $fn = 8);
    // string
    sy = lp(1)[1];
    P(SP) translate([0, sy, ZL + TL / 2]) xrod(2 * LH, SP == "white" ? 0.003 : 0.0045, 6);
    if (v == 3) P(SP) translate([0, D / 2 + yoff + 0.006, 0.032]) sphere(r = 0.014, $fn = 10);  // energy node
    if (v == 7) translate([0, sy, ZL + TL / 2]) arrow(0.56);
}
if (TY == 1) {   // compound: straight riser, short limbs, cams
    ry = D / 2;
    P(AP) translate([0, ry, 0]) linear_extrude(0.03) hull() {
        for (s = [-1, 1]) translate([s * 0.2, 0]) circle(r = 0.016);
        translate([0, 0.018]) circle(r = 0.026, $fn = 12);
    }
    P(AP) translate([0, ry - 0.03, 0]) linear_extrude(0.03) difference() {   // sight window frame
        hull() for (s = [-1, 1]) translate([s * 0.12, 0]) circle(r = 0.012);
        hull() for (s = [-1, 1]) translate([s * 0.09, 0]) circle(r = 0.004);
    }
    P("body") translate([0, 0, ZL]) linear_extrude(TL) both() {
        hull() { translate([0.2, ry]) circle(r = 0.018); translate([LH - 0.03, -ry + 0.035]) circle(r = 0.012); }
        hull() { translate([0.12, ry - 0.03]) circle(r = 0.008); translate([0.2, ry]) circle(r = 0.008); }
    }
    P(AP) both() translate([LH - 0.03, -ry + 0.03, 0.002]) difference() {
        cylinder(r = 0.03, h = 0.024, $fn = 14);
        translate([0.008, 0, -0.01]) cylinder(r = 0.008, h = 0.05, $fn = 8);
    }
    P(GP) translate([0, ry + 0.006, 0.015]) rotate([0, 90, 0]) cylinder(r = 0.02, h = 0.08, center = true, $fn = 10);
    P(SP) for (k = [0, 1]) translate([0, -ry + 0.0 + k * 0.012, 0.012 + k * 0.004]) xrod(2 * LH - 0.06, 0.003, 6);
}
if (TY == 3) {   // quiver lying along X with arrows sticking out of the +X end
    QL = 0.46; QR = 0.05;
    translate([-0.08, 0, QR + 0.012]) {
        P("body") difference() {
            rotate([0, 90, 0]) translate([0, 0, -QL / 2]) cylinder(r1 = QR * 0.85, r2 = QR, h = QL, $fn = 16);
            translate([QL / 2, 0, 0]) rotate([0, 90, 0]) cylinder(r = QR - 0.009, h = 0.08, center = true, $fn = 16);
        }
        P(AP) for (x = [-QL / 2 + 0.01, QL / 2 - 0.012]) translate([x, 0, 0]) rotate([0, 90, 0]) difference() {
            cylinder(r = (x > 0 ? QR : QR * 0.86) + 0.005, h = 0.024, center = true, $fn = 16);
            if (x > 0) cylinder(r = QR - 0.009, h = 0.05, center = true, $fn = 16);
        }
        P(AP) translate([-QL / 2 - 0.006, 0, 0]) rotate([0, 90, 0]) cylinder(r = QR * 0.86, h = 0.012, center = true, $fn = 16);
        P(GP) for (x = [-0.1, 0.12]) translate([x, 0, 0]) rotate([0, 90, 0]) torus(QR * 0.94 + 0.006, 0.006, 16, 4);
        P(GP) translate([0.01, QR + 0.012, 0]) cube([0.24, 0.012, 0.03], center = true);   // strap along the side
        // arrows: nock end out of the +X opening
        for (a = [[0.018, 0.012, 0.12], [-0.02, 0.016, 0.15], [0.0, -0.02, 0.105], [-0.012, -0.004, 0.17]])
            translate([QL / 2 - 0.1, a[0], a[1]]) rotate([0, 0, -90]) arrowtail(0.1 + a[2]);
    }
}
module arrowtail(len) {   // shaft + fletching + nock along +Y, from origin
    P("lightWood") translate([0, len / 2, 0]) yrod(len, 0.0045, 6);
    P("body") for (r = [0, 120, 240]) rotate([0, r, 0]) translate([-0.0015, len - 0.085, 0]) cube([0.003, 0.06, 0.018]);
    P(AP) translate([0, len, 0]) sphere(r = 0.007, $fn = 6);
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
// Armory restyle of demo variants 5, 4, 3, 0, 1: thick segmented limbs with metal collars, a chunky
// riser with a real block grip, blocky tips and a thick string. Same outline and string plane.
// v4's wing is two big layered plates (no feathers).
// ---------------------------------------------------------------------------------------------
A_K = v == 5 ? 1.30 : v == 1 ? 2.10 : 2.25;
A_ZM = 0.015; A_T = 0.040;
function a_w(t) = lw(t) * A_K * (1 - t * t) + (W1 + 0.004) * t * t;
function a_c(t) = v == 5 ? lp(t) : lp(t) - [0, (a_w(t) - lw(t)) * (1 - t)];
A_TS = [0, 0.2, 0.4, 0.6, 0.8, 1];

module a_limb() for (i = [0 : 4]) let(a = A_TS[i] + (i > 0 ? 0.014 : 0), b = A_TS[i + 1] - 0.014) hull() {
    a_disc(concat(a_c(a), [a_w(a)]), A_T - 0.002, 0.008, 6);
    a_disc(concat(a_c(b), [a_w(b)]), A_T - 0.002, 0.008, 6);
}
module a_wing(k, up) let(q = [lp(0.10), lp(0.64), lp(0.58) + [0, up * 0.42], lp(0.42) + [0, up * 0.80], lp(0.27) + [0, up], lp(0.12) + [0, up * 0.92]]) a_poly(q, A_T * k, 0.006);

module armory_bow() translate([0, 0, A_ZM]) {
    ry = D / 2 + yoff;
    sy = lp(1)[1];
    P("body") {
        both() a_limb();
        if (v == 4) both() a_wing(0.62, 0.125);
    }
    if (v == 4) P(AP) both() a_wing(0.84, 0.060);
    P(AP) {
        both() for (t = [0.2, 0.4, 0.6, 0.8]) let(c = a_c(t)) translate([c[0], c[1], 0]) rotate(atan2(tang(t)[1], tang(t)[0]))
            a_box(0.026, 2 * a_w(t) + 0.006, A_T, 0.006);
        a_poly([[-0.118, ry - 0.020], [0.118, ry - 0.020], [0.136, ry - 0.002], [0.104, ry + 0.022], [-0.104, ry + 0.022], [-0.136, ry - 0.002]], A_T, 0.009);
        both() let(c = a_c(0.985)) translate([c[0], c[1], 0]) rotate(atan2(tang(0.98)[1], tang(0.98)[0])) a_box(0.040, 2 * a_w(1) + 0.006, A_T - 0.004, 0.006);   // 2 mm wider than the limb end per side (side faces z-fought)
        for (s = [-1, 1]) translate([s * 0.052, ry + 0.001, 0]) a_box(0.014, 0.050, A_T, 0.005);
    }
    P(GP) translate([0, ry + 0.001, 0]) a_box(0.092, 0.044, A_T + 0.002, 0.010);   // stands 1 mm proud of the riser / collar faces (flush faces z-fought)
    P(SP) {
        translate([0, sy, 0]) rotate([0, 90, 0]) rotate(30) cylinder(r = 0.0065, h = 2 * LH, center = true, $fn = 6);
        translate([0, sy, 0]) rotate([0, 90, 0]) rotate(30) cylinder(r = 0.0100, h = 0.120, center = true, $fn = 6);
        if (v == 3) {
            both() for (i = [0 : 4]) let(a = A_TS[i] + 0.04, b = A_TS[i + 1] - 0.04) hull() {
                a_disc(concat(a_c(a), [a_w(a) * 0.42]), A_T - 0.001, 0.002, 6);   // under the collar faces
                a_disc(concat(a_c(b), [a_w(b) * 0.42]), A_T - 0.001, 0.002, 6);
            }
            translate([0, ry - 0.002, 0.014]) a_disc([0, 0, 0.018], 0.028, 0.006, 6);
        }
    }
}
