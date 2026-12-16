// arm_lib - shared shapes of the armory restyle (fx_arm_*, arm_*). Not a model itself (not in models.json).
// Style: chunky built equipment with 4-5 clear values per object:
//   paintSteel = light body, suitDark = mid steel blue, rubber = dark plum recess, red = accent, gold = brass detail,
//   metal = bare steel, accent = hero band (recolored), glow = lights when the fixture is full.
// Details stay >= ~2.5 cm so the ink pass holds at 2-3 m. Big 3-6 cm chamfers stay under its crease threshold and
// read as a flat value step; ink lands on the real steps between layers.
include <fx_lib.scad>

LAYER = 0.012;

function _ck(a, b, c) = min(c, (b[0] - a[0]) / 2.01, (b[1] - a[1]) / 2.01, (b[2] - a[2]) / 2.01);

// chamfered box between corners a and b
module cb(a, b, c = 0.03) {
    k = _ck(a, b, c);
    // Below 2 cm: a plain box (a clean 90-degree crease). Above: two facets per edge, 30 degrees apart. A single
    // 45-degree chamfer sits exactly on the ink pass's crease threshold and comes out as a dashed line.
    if (k < 0.02) boxab(a, b);
    else hull() for (t = [0, 30, 60, 90]) {
        p = k * (1 - cos(t)); q = k * (1 - sin(t));
        boxab([a[0] + k, a[1] + p, a[2] + q], [b[0] - k, b[1] - p, b[2] - q]);
        boxab([a[0] + q, a[1] + k, a[2] + p], [b[0] - q, b[1] - k, b[2] - p]);
        boxab([a[0] + p, a[1] + q, a[2] + k], [b[0] - p, b[1] - q, b[2] - k]);
    }
}

// plate on a front face: x0..x1, z0..z1, front at y = yf, t deep
module fplate(x0, z0, x1, z1, yf, t = 0.026, c = 0.01) cb([x0, yf, z0], [x1, yf + t, z1], c);
// 2D children (x, z) extruded on a front face
module fp2(yf, t = 0.02) translate([0, yf + t, 0]) rotate([90, 0, 0]) linear_extrude(t) children();
// prism along X from a 2D profile (y, z)
module xprism(x0, x1) translate([x0, 0, 0]) rotate([90, 0, 90]) linear_extrude(x1 - x0) children();
// rectangle with clipped corners (2D)
module clip2(x0, z0, x1, z1, k = 0.04)
    polygon([[x0 + k, z0], [x1 - k, z0], [x1, z0 + k], [x1, z1 - k], [x1 - k, z1], [x0 + k, z1], [x0, z1 - k], [x0, z0 + k]]);
// open picture frame on a front face
module frame4(x0, z0, x1, z1, yf, t = 0.028, w = 0.05) {
    fplate(x0, z0, x1, z0 + w, yf, t); fplate(x0, z1 - w, x1, z1, yf, t);
    fplate(x0, z0, x0 + w, z1, yf, t); fplate(x1 - w, z0, x1, z1, yf, t);
}
// big hex bolts facing -Y
module bolts(l, yf, r = 0.026, t = 0.014)
    for (p = l) translate([p[0], yf + t, p[1]]) rotate([90, 0, 0]) cylinder(r = r, h = t, $fn = 6);
// fat slanted louvers, front at yf
module louvre(x0, z0, x1, z1, yf, n = 3, t = 0.04) {
    s = (z1 - z0) / n;
    for (i = [0 : n - 1]) let(z = z0 + i * s)
        xprism(x0, x1) polygon([[yf, z + s * 0.66], [yf + t, z + s * 0.96], [yf + t, z + s * 0.16], [yf + 0.008, z + s * 0.1]]);
}
// fat pipe / cable through points
module cable(pts, r = 0.03, fn = 6)
    for (i = [0 : len(pts) - 2]) hull() {
        translate(pts[i]) sphere(r, $fn = fn);
        translate(pts[i + 1]) sphere(r, $fn = fn);
    }
// pipe clamp: a chunky block around a point
module clamp(p, w = 0.09, h = 0.1, d = 0.08) translate(p) cb([-w / 2, -d / 2, -h / 2], [w / 2, d / 2, h / 2], 0.018);
// wide diagonal bars
module hazard(x0, z0, x1, z1, yf, t = 0.012, pitch = 0.13) {
    h = z1 - z0; n = max(0, floor((x1 - x0 - h - pitch * 0.5) / pitch));
    fp2(yf, t) for (i = [0 : n]) let(x = x0 + i * pitch)
        polygon([[x, z0], [x + pitch * 0.5, z0], [x + pitch * 0.5 + h, z1], [x + h, z1]]);
}
// brass warning plate with dark bars
module warn_plate(x0, z0, x1, z1, yf, t = 0.024) {
    P("gold") fplate(x0, z0, x1, z1, yf + 0.006, t, 0.01);
    P("rubber") intersection() {
        hazard(x0 - 0.03, z0 - 0.002, x1 + 0.03, z1 + 0.002, yf, 0.012, 0.11);
        boxab([x0 + 0.008, yf - 0.01, z0 + 0.008], [x1 - 0.008, yf + 0.04, z1 - 0.008]);
    }
}
// chunky status light: brass housing, lamp in the given part
module status(x, z, yf, r = 0.05, lamp = "glow") {
    P("gold") translate([x, yf + 0.04, z]) rotate([90, 0, 0]) cylinder(r = r, h = 0.03, $fn = 6);
    P("rubber") translate([x, yf + 0.042, z]) rotate([90, 0, 0]) cylinder(r = r * 1.25, h = 0.012, $fn = 6);
    P(lamp) translate([x, yf + 0.016, z]) rotate([90, 0, 0]) cylinder(r = r * 0.58, h = 0.016, $fn = 6);
}
// knee brace: right angle at (xo, zo)
module gusset(xo, zo, dx, dz, yf, t = 0.036) fp2(yf, t) polygon([[xo, zo], [xo + dx, zo], [xo + dx * 0.34, zo + dz * 0.34], [xo, zo + dz]]);

// Upright: light body, mid inset strip, dark foot, steel knuckles with bolts. `out` (+-1) leaves room for side plates.
module post(xc, hw, y0, y1, z1, z0 = 0, knuckles = [0.5, 1.4], out = 0, strip = "suitDark") {
    k = min(0.04, hw * 0.62);
    P("paintSteel") cb([xc - hw + (out < 0 ? LAYER : 0), y0 + LAYER, z0], [xc + hw - (out > 0 ? LAYER : 0), y1, z1], k);
    if (hw >= 0.04) P(strip) fplate(xc - hw * 0.5, max(z0, 0.16), xc + hw * 0.5, z1 - 0.1, y0 + 0.004, 0.02, 0.006);
    if (z0 < 0.01) P("rubber") cb([xc - hw, y0, 0], [xc + hw, y1, 0.13], min(0.03, hw * 0.5));
    P("metal") for (z = knuckles) {
        cb([xc - hw, y0, z], [xc + hw, y0 + 0.07, z + 0.13], min(0.024, hw * 0.45));
        if (hw >= 0.05) bolts([[xc, z + 0.065]], y0 - 0.0, 0.024, 0.003);
    }
}

// crest outline (2D x, z), half width w, from z0 to H
function crest_pts(s, w, z0, H) =
    s == "arch"      ? [[-w, z0], [-w, H - 0.11], [-w * 0.72, H - 0.04], [-w * 0.34, H], [w * 0.34, H], [w * 0.72, H - 0.04], [w, H - 0.11], [w, z0]] :
    s == "step"      ? [[-w, z0], [-w, H - 0.12], [-w * 0.66, H - 0.12], [-w * 0.6, H - 0.06], [-w * 0.28, H - 0.06], [-w * 0.22, H], [w * 0.22, H], [w * 0.28, H - 0.06], [w * 0.6, H - 0.06], [w * 0.66, H - 0.12], [w, H - 0.12], [w, z0]] :
    s == "shoulder"  ? [[-w, z0], [-w, H - 0.03], [-w + 0.03, H], [-w * 0.74, H], [-w * 0.64, H - 0.09], [w * 0.64, H - 0.09], [w * 0.74, H], [w - 0.03, H], [w, H - 0.03], [w, z0]] :
    s == "gable"     ? [[-w, z0], [-w, H - 0.12], [-w * 0.2, H], [w * 0.2, H], [w, H - 0.12], [w, z0]] :
    s == "wedge"     ? [[-w, z0], [-w, H - 0.13], [-w * 0.2, H - 0.13], [w * 0.08, H], [w - 0.04, H], [w, H - 0.04], [w, z0]] :
    s == "twin"      ? [[-w, z0], [-w, H - 0.1], [-w * 0.86, H - 0.03], [-w * 0.62, H], [-w * 0.3, H], [-w * 0.1, H - 0.09], [w * 0.1, H - 0.09], [w * 0.3, H], [w * 0.62, H], [w * 0.86, H - 0.03], [w, H - 0.1], [w, z0]] :
    [[-w, z0], [-w, H], [w, H], [w, z0]];

// Top crest: shaped mid-blue shell, light cap plate that follows the outline, big hero nameplate, brass status light.
// bandZ = [z0, z1] of the hero band.
module crest(style, w, d, z0, H, bandZ, y0 = 0, lamp_x = undef) {
    f = y0 - d / 2; b = y0 + d / 2;
    pts = crest_pts(style, w / 2, z0, H);
    if (d > 0.3) {       // open roof between two fascias: dark tray, cross ribs, one fat feed pipe
        P("suitDark") { translate([0, f + 0.12, 0]) rotate([90, 0, 0]) linear_extrude(0.12 - LAYER) polygon(pts);
                        translate([0, b, 0]) rotate([90, 0, 0]) linear_extrude(0.09) polygon(pts); }
        P("rubber") boxab([-w / 2 + 0.03, f + 0.11, z0 + 0.012], [w / 2 - 0.03, b - 0.08, z0 + 0.04]);
        P("paintSteel") for (x = [-0.34, 0, 0.34]) cb([x * w - 0.055, f + 0.11, z0 + 0.012], [x * w + 0.055, b - 0.08, z0 + 0.075], 0.018);
        P("red") translate([-w * 0.42, y0 + 0.015, z0 + 0.07]) rotate([0, 90, 0]) rotate(22.5) cylinder(r = 0.028, h = w * 0.84, $fn = 8);
        P("gold") translate([w * 0.17 - 0.04, y0 + 0.015, z0 + 0.07]) rotate([0, 90, 0]) rotate(22.5) cylinder(r = 0.038, h = 0.08, $fn = 8);
    } else P("suitDark") translate([0, b, 0]) rotate([90, 0, 0]) linear_extrude(b - f - LAYER * 2) polygon(pts);
    P("paintSteel") translate([0, f + LAYER + 0.03, 0]) rotate([90, 0, 0]) linear_extrude(0.03) difference() {
        polygon(pts);
        offset(delta = -0.045) polygon(pts);
        translate([-w, z0 - 1]) square([2 * w, 1 + 0.001]);
    }
    P("rubber") translate([0, f + LAYER + 0.012, 0]) rotate([90, 0, 0]) linear_extrude(0.012) intersection() {
        offset(delta = -0.04) polygon(pts);
        translate([-w, z0]) square([2 * w, H - z0]);
    }
    P("accent") fp2(f, 0.03) clip2(-w / 2 + 0.2, bandZ[0], w / 2 - 0.2, bandZ[1], (bandZ[1] - bandZ[0]) * 0.3);
    P("glow") fplate(-w / 2 + 0.1, z0 + 0.006, w / 2 - 0.1, z0 + 0.03, f + 0.01, 0.012, 0);
    P("metal") for (s = [-1, 1]) bolts([[s * (w / 2 - 0.1), (bandZ[0] + bandZ[1]) / 2]], f + 0.012, 0.03, 0.014);
    if (lamp_x != undef) status(lamp_x, (bandZ[0] + bandZ[1]) / 2, f, 0.042);
}

// Base: dark set-in toe kick, mid body with a big chamfer, fat louver on one side, brass warning plate on the other.
module arm_plinth(w, d, h, y0 = 0, flip = false) {
    f = y0 - d / 2; s = flip ? -1 : 1;
    P("rubber") cb([-w / 2 + 0.05, f + 0.06, 0], [w / 2 - 0.05, y0 + d / 2 - 0.02, 0.09], 0.006);
    P("suitDark") cb([-w / 2, f + LAYER, 0.07], [w / 2, y0 + d / 2, h], 0.04);
    if (h > 0.17) {
        lx0 = s > 0 ? -w / 2 + 0.1 : w / 2 - 0.6;
        P("rubber") fplate(lx0, 0.1, lx0 + 0.5, h - 0.025, f + 0.004, 0.014, 0.006);
        P("paintSteel") louvre(lx0 + 0.03, 0.11, lx0 + 0.47, h - 0.035, f, 2, 0.022);
        wx0 = s > 0 ? w / 2 - 0.5 : -w / 2 + 0.12;
        warn_plate(wx0, 0.105, wx0 + 0.38, min(0.21, h - 0.025), f);
        P("metal") bolts([[s > 0 ? w / 2 - 0.07 : -w / 2 + 0.07, (h + 0.1) / 2]], f + 0.002, 0.026, 0.012);
    }
}

// Run-end face: stepped frame, dark bay, fat louvers, red tag, brass light, hero stripe. kind 0/1 mirrors the layout.
module arm_side(s, xo, y0, y1, z1, kind = 0) {
    a = s > 0 ? xo - LAYER : xo; b = s > 0 ? xo : xo + LAYER;
    ra = s > 0 ? xo - LAYER : xo + 0.006; rb = s > 0 ? xo - 0.006 : xo + LAYER;
    d = y1 - y0; m = (y0 + y1) / 2; q = kind == 0 ? 1 : -1;
    P("paintSteel") xprism(a, b) difference() { clip2(y0 + 0.03, 0.14, y1 - 0.03, z1, 0.06); clip2(y0 + 0.085, 0.2, y1 - 0.085, z1 - 0.06, 0.04); }
    P("rubber") xprism(ra, rb) clip2(y0 + 0.08, 0.195, y1 - 0.08, z1 - 0.055, 0.04);
    // four layouts, so run ends differ between fixture types
    vent = kind == 0 ? z1 - 0.42 : kind == 1 ? 0.27 : kind == 3 ? (z1 + 0.2) / 2 - 0.15 : -1;
    if (vent > 0) P("metal") for (i = [0 : 2]) let(z = vent + i * 0.11) cb([a, y0 + 0.115, z], [b, y1 - 0.115, z + 0.07], 0.006);
    if (kind == 0) { P("red") cb([a, m + d * 0.12 - 0.08, 0.27], [b, m + d * 0.12 + 0.08, 0.43], 0.006);
        P("gold") cb([a, m - d * 0.2 - 0.04, 0.3], [b, m - d * 0.2 + 0.04, 0.38], 0.006);
        P("accent") cb([a, m - 0.04, 0.54], [b, m + 0.04, z1 - 0.52], 0.006); }
    if (kind == 1) { P("red") cb([a, m - d * 0.12 - 0.08, z1 - 0.3], [b, m - d * 0.12 + 0.08, z1 - 0.14], 0.006);
        P("gold") cb([a, m + d * 0.2 - 0.04, z1 - 0.26], [b, m + d * 0.2 + 0.04, z1 - 0.18], 0.006);
        P("accent") cb([a, m - 0.04, 0.66], [b, m + 0.04, z1 - 0.38], 0.006); }
    if (kind == 2) {       // gauge on top, bent feed pipe, hero stripe beside it
        P("gold") xprism(a, b) translate([m, z1 - 0.26]) difference() { circle(0.125, $fn = 8); circle(0.08, $fn = 8); }
        P("glow") xprism(ra, b) translate([m, z1 - 0.26]) circle(0.08, $fn = 8);
        P("red") xprism(a, b) polygon([[m - 0.03, z1 - 0.4], [m + 0.03, z1 - 0.4], [m + 0.03, z1 * 0.56], [m + d * 0.2, z1 * 0.5], [m + d * 0.2, 0.34], [m + d * 0.2 - 0.06, 0.34], [m + d * 0.2 - 0.06, z1 * 0.48], [m - 0.03, z1 * 0.54]]);
        P("metal") cb([a, m + d * 0.2 - 0.075, 0.46], [b, m + d * 0.2 + 0.015, 0.54], 0.006);
        P("accent") cb([a, m - d * 0.26 - 0.035, 0.3], [b, m - d * 0.26 + 0.035, z1 * 0.62], 0.006); }
    if (kind == 3) {       // two hero stripes around a center vent, warning tag at the foot
        P("accent") { cb([a, m - 0.04, vent + 0.4], [b, m + 0.04, z1 - 0.14], 0.006); cb([a, m - 0.04, 0.5], [b, m + 0.04, vent - 0.08], 0.006); }
        P("gold") cb([a, y0 + 0.13, 0.26], [b, y1 - 0.13, 0.4], 0.006);
        P("red") cb([a, m - 0.05, 0.285], [b, m + 0.05, 0.375], 0.006); }
}
