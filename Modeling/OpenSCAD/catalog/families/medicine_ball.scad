// Family: medicine_ball — hero-gym medicine balls, 5 sizes, each its own design (demo family).
// Units: meters. Z up, front = -Y, origin = bottom-center. A small flat spot keeps it from rolling away
// on a shelf; the balls stay round enough to roll in the heap.
// v0 piped 8-panel ball + team badge, v1 slam ball with two side grip handles + bolt badge,
// v2 stitched wide belt + flame patch + top cap, v3 six-rib ball + pole cap + wave patch,
// v4 heavy ball with a rubber tread belt, bolted steel top plate + leaf.
// Parts: body (ball, owner color), trim (seams, belts, emblems), steel / leather / rubber (one or two per ball).
include <../../lib/rounded.scad>
part = "all";
v = 0;

// size factor per variant (1.0 = spec envelope 0.36 x 0.36 x 0.36)
V = [0.60, 0.70, 0.80, 0.90, 1.00];
f = V[v];

R0  = 0.176 * f;          // nominal ball radius
FN  = 36;                 // ball / ring segments
NS  = 14;                 // ball profile segments

// ---- helpers --------------------------------------------------------------------------------
// Ball with a flat resting spot (cut deep); center at z = r - cut
module mb_ball(r, cut) let(cz = r - cut, a0 = -asin(cz / r))
    rotate_extrude($fn = FN) polygon(concat([[0, 0]],
        [for (i = [0 : NS]) let(a = a0 + (90 - a0) * i / NS) [max(0, r * cos(a)), cz + r * sin(a)]]));
// Keep everything above the shelf, 0.5 mm above the ball's flat spot (cut rings flush with it z-fought)
module above() intersection() { children(); translate([0, 0, 0.5005]) cube(1, center = true); }
// Raised ring band on a sphere of radius r (axis = local Z): width w, height h, chamfered top
module mb_ring(r, w, h, ch = 0.0025, fn = 30) rotate_extrude($fn = fn) polygon([
    [r - 0.005, -w / 2], [r + h, -w / 2 + ch], [r + h, w / 2 - ch], [r - 0.005, w / 2]]);
// Place children on the sphere surface: azimuth az (deg from +X), elevation el; local Z = outward,
// local +Y = "up" along the surface. d = distance from the ball center.
module on_ball(cz, az, el, d) translate([0, 0, cz]) rotate([0, 0, az]) rotate([0, 90 - el, 0])
    translate([0, 0, d]) rotate([0, 0, 90]) children();
// Chamfered plate from 2D children: z 0..t, top edge chamfered by ch
module plate(t, ch) hull() { linear_extrude(t - ch) children(); linear_extrude(t) offset(delta = -ch) children(); }
// Same for concave outlines (emblems): a stepped bevel instead of a hull
module eplate(t, ch) { linear_extrude(t - ch) children(); linear_extrude(t) offset(delta = -ch) children(); }

// Emblem shapes, unit size ~1 (own emblems only)
module e_flame() polygon([[0.05, 1.0], [0.24, 0.62], [0.30, 0.36], [0.50, 0.64], [0.64, 0.08], [0.58, -0.46], [0.32, -0.84], [0, -0.95],
    [-0.32, -0.84], [-0.58, -0.46], [-0.64, 0.02], [-0.50, 0.44], [-0.36, 0.16], [-0.22, 0.50], [-0.06, 0.74]]);
module e_wave() for (o = [0.36, -0.36]) translate([0, o]) polygon(concat(
    [for (i = [0 : 10]) let(x = -0.9 + 1.8 * i / 10) [x, 0.22 * sin(x * 280) + 0.13]],
    [for (i = [10 : -1 : 0]) let(x = -0.9 + 1.8 * i / 10) [x, 0.22 * sin(x * 280) - 0.13]]));
module e_leaf() rotate(-30) difference() {
    union() {
        intersection() { translate([0.62, 0]) circle(r = 1.0, $fn = 20); translate([-0.62, 0]) circle(r = 1.0, $fn = 20); }
        translate([-0.06, -1.0]) square([0.12, 0.3]);
    }
    translate([-0.04, -0.55]) square([0.08, 1.0]);
}
module e_bolt() polygon([[0.2, 1.0], [-0.5, 0.0], [-0.08, 0.0], [-0.3, -1.0], [0.52, 0.16], [0.1, 0.16], [0.38, 1.0]]);
module e_chevron() polygon([[-0.62, -0.22], [0, 0.36], [0.62, -0.22], [0.62, -0.58], [0, -0.02], [-0.62, -0.58]]);

// ---- v0: piped 8-panel ball, steel hex badge with a team chevron -----------------------------
module ball0() {
    r = R0; cut = 0.010 * f; cz = r - cut;
    P("body") mb_ball(r, cut);
    P("trim") above() translate([0, 0, cz]) {
        mb_ring(r, 0.011 * f + 0.004, 0.0035);                                      // equator piping
        for (a = [45, -45]) rotate([0, 0, a]) rotate([90, 0, 0]) mb_ring(r, 0.011 * f + 0.004, 0.0035);
    }
    for (az = [-90, 90]) on_ball(cz, az, 0, r - 0.007) {                            // badge front + back
        P("steel") plate(0.0100, 0.003) rotate(30) circle(r = 0.052 * f, $fn = 6);
        P("trim") translate([0, 0, 0.003]) plate(0.0095, 0.002) rotate(30) circle(r = 0.040 * f, $fn = 6);
        P("body") translate([0, 0, 0.006]) eplate(0.0085, 0.0018) scale(0.040 * f) e_chevron();
    }
}

// ---- v1: slam ball with two leather side handles, team ring, bolt badge -----------------------
module ball1() {
    r = R0 * 0.955; cut = 0.010 * f; cz = r - cut;
    hw = 0.024 * f;                                     // handle half-span (along Z)
    P("body") mb_ball(r, cut);
    P("trim") {
        above() translate([0, 0, cz]) rotate([0, 90, 0]) mb_ring(r, 0.016 * f, 0.004);   // ring through front/top/back
        for (sx = [-1, 1]) for (sz = [-1, 1])                                             // handle mounts
            on_ball(cz, sx > 0 ? 0 : 180, sz * 28, r - 0.006) plate(0.0105, 0.003) rr2(0.050 * f, 0.034 * f, 0.008 * f, $fn = 8);
    }
    P("leather") for (sx = [-1, 1]) translate([0, 0, cz]) rotate([0, 0, sx > 0 ? 0 : 180]) {
        // bowed grip bar standing off the ball side, ends sunk into the mounts
        pts = [for (e = [-28, -14, 0, 14, 28]) let(d = r + 0.002 + 0.010 * f * cos(e * 3.2)) [d * cos(e), 0, d * sin(e)]];
        for (i = [0 : len(pts) - 2]) hull() for (q = [pts[i], pts[i + 1]]) translate(q) scale([0.75, 1.9, 1]) sphere(r = 0.008 * f + 0.0015, $fn = 8);
    }
    for (az = [-90, 90]) on_ball(cz, az, 0, r - 0.006) {
        P("steel") plate(0.0125, 0.003) circle(r = 0.046 * f, $fn = 20);
        P("trim") translate([0, 0, 0.006]) eplate(0.0095, 0.002) scale(0.036 * f) e_bolt();
    }
}

// ---- v2: wide stitched belt, flame patch, top cap -------------------------------------------
module ball2() {
    r = R0; cut = 0.010 * f; cz = r - cut;
    bw = 0.30 * r;                                       // belt width
    P("body") mb_ball(r, cut);
    P("trim") {
        translate([0, 0, cz]) mb_ring(r, bw, 0.004, 0.003);                          // belt
        on_ball(cz, 0, 90, r - 0.008) plate(0.0115, 0.0035) circle(r = 0.055 * f, $fn = 24);   // top cap
        on_ball(cz, -90, 0, r - 0.004) plate(0.0115, 0.003) rr2(0.10 * f, 0.10 * f, 0.026 * f, $fn = 8);  // flame patch
        on_ball(cz, 90, 0, r - 0.004) plate(0.0105, 0.003) rr2(0.085 * f, 0.05 * f, 0.016 * f, $fn = 8);  // back tag
    }
    P("body") {
        on_ball(cz, -90, 0, r - 0.004) translate([0, 0.002, 0]) eplate(0.0145, 0.0025) scale(0.042 * f) e_flame();
        on_ball(cz, 0, 90, r - 0.008) plate(0.0145, 0.003) circle(r = 0.024 * f, $fn = 6);
    }
    // stitches along both belt edges (body colored ticks), skipping the patches
    P("body") for (sz = [-1, 1]) for (i = [0 : 19]) let(az = i * 18 + 9) if (abs(az - 270) > 24 && abs(az - 90) > 18)
        on_ball(cz, az, sz * (asin(bw / 2 / r) - 3.2), r + 0.0015) rotate(90) plate(0.0035, 0.001) square([0.012 * f + 0.003, 0.0045], center = true);
}

// ---- v3: six raised ribs meeting at a steel pole cap, wave patch ----------------------------
module ball3() {
    r = R0; cut = 0.010 * f; cz = r - cut;
    P("body") mb_ball(r, cut);
    P("trim") {
        above() translate([0, 0, cz]) for (a = [0, 60, 120]) rotate([0, 0, a]) rotate([90, 0, 0]) mb_ring(r, 0.013 * f + 0.004, 0.0045);
        on_ball(cz, -90, 0, r - 0.006) translate([0, 0, 0.005]) eplate(0.0125, 0.0022) scale(0.044 * f) e_wave();
    }
    P("steel") {
        on_ball(cz, 0, 90, r - 0.010) plate(0.017, 0.004) circle(r = 0.058 * f, $fn = 20);          // pole cap
        on_ball(cz, -90, 0, r - 0.006) plate(0.0115, 0.003) circle(r = 0.062 * f, $fn = 20);         // patch ring
    }
    P("body") on_ball(cz, -90, 0, r - 0.006) translate([0, 0, 0.003]) plate(0.0112, 0.002) circle(r = 0.052 * f, $fn = 20);
    P("trim") on_ball(cz, 0, 90, r - 0.010) plate(0.022, 0.004) rotate(30) circle(r = 0.030 * f, $fn = 6);
}

// ---- v4: heavy ball with a rubber tread belt and a bolted steel top plate --------------------
module ball4() {
    r = R0 * 0.975; cut = 0.010 * f; cz = r - cut;
    bw = 0.36 * r;
    P("body") mb_ball(r, cut);
    P("rubber") translate([0, 0, cz]) {
        mb_ring(r, bw, 0.003, 0.002);                                                 // belt base
        for (i = [0 : 13]) rotate([0, 0, i * 360 / 14]) for (sz = [-1, 1])                  // staggered tread blocks
            rotate([0, 0, sz * 6.4]) hull() {
                translate([r - 0.002, 0, sz * bw * 0.25]) cube([0.004, 0.044 * f, bw * 0.40], center = true);
                translate([r + 0.0085, 0, sz * bw * 0.25]) cube([0.003, 0.035 * f, bw * 0.32], center = true);
            }
    }
    P("steel") {
        on_ball(cz, 0, 90, r - 0.012) plate(0.019, 0.004) circle(r = 0.085 * f, $fn = 8);          // octagon top plate
        on_ball(cz, -90, 0, r - 0.009) plate(0.020, 0.003) rr2(0.13 * f, 0.075 * f, 0.016 * f, $fn = 8);   // front tag
    }
    P("trim") {
        on_ball(cz, 0, 90, r - 0.012) {
            plate(0.024, 0.004) circle(r = 0.050 * f, $fn = 24);
            for (i = [0 : 3]) rotate(i * 90 + 22.5) translate([0.069 * f, 0, 0.017]) cylinder(r1 = 0.0075 * f + 0.002, r2 = 0.005 * f + 0.0015, h = 0.0045, $fn = 8);
        }
        on_ball(cz, -90, 0, r - 0.009) translate([0, 0, 0.016]) plate(0.0075, 0.002) rr2(0.10 * f, 0.048 * f, 0.010 * f, $fn = 8);
    }
    P("body") {
        on_ball(cz, 0, 90, r - 0.012) eplate(0.0285, 0.0025) scale(0.036 * f) e_leaf();
        on_ball(cz, -90, 0, r - 0.009) translate([0, 0, 0.019]) for (i = [0 : 1]) translate([(i - 0.5) * 0.034 * f, 0, 0])
            eplate(0.0075, 0.0012) scale(0.016 * f) e_chevron();
    }
}

if (v == 0) ball0();
if (v == 1) ball1();
if (v == 2) ball2();
if (v == 3) ball3();
if (v == 4) ball4();
