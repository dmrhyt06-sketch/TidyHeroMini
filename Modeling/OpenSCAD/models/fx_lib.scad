// fx_lib - shared helpers for the 20 display fixtures (fx_*.scad). Not a model itself (not in models.json).
// Each fixture file defines:
//   ID, FAMILY, ANCHOR ("bottom" | "top" | "back" | "center"), IE (itemEuler, Unity degrees),
//   IB = [W, H, D] item bounds in Unity axes (largest variant, origin bottom-center),
//   SIZE = [W, H, D] fixture size (Unity axes), SLOTS = [[[X, Y, Z] (OpenSCAD), [rx, ry, rz] (Unity Euler)], ...],
//   module fixture() (all material parts) and module item() (stand-in of the largest item in its modeled
//   resting pose, OpenSCAD item coordinates: Z up, front -Y, origin bottom-center; inset by `e` in check mode),
// and ends with fx_main().
// Flags (set with -D, all OFF for exports):
//   preview_items = true  -> also draws a stand-in item at every slot, posed exactly like the runtime does;
//   check = 1             -> outputs only (fixture INTERSECT items): must be empty;
//   check = 2             -> outputs only the pairwise item/item intersections: must be empty.
// The slot table is echoed as "FIXTURE = [...]" in Unity fixture-local coordinates: unity (x, y, z) = scad (X, Z, Y).
include <../lib/rounded.scad>

preview_items = false;
check = 0;
e = check > 0 ? 0.002 : 0;      // stand-in inset in check mode, so resting contacts don't count as overlaps

// ---- Unity rotations (Quaternion.Euler(x, y, z) = Ry * Rx * Rz, applied to column vectors) ----
function uRx(a) = [[1, 0, 0], [0, cos(a), -sin(a)], [0, sin(a), cos(a)]];
function uRy(a) = [[cos(a), 0, sin(a)], [0, 1, 0], [-sin(a), 0, cos(a)]];
function uRz(a) = [[cos(a), -sin(a), 0], [sin(a), cos(a), 0], [0, 0, 1]];
function uEuler(v) = uRy(v[1]) * uRx(v[0]) * uRz(v[2]);
SW = [[1, 0, 0], [0, 0, 1], [0, 1, 0]];          // swaps y and z: OpenSCAD <-> Unity
function u2s(v) = [v[0], v[2], v[1]];

// rotated item box (Unity) -> anchor point
function corners(b) = [for (x = [-b[0] / 2, b[0] / 2], y = [0, b[1]], z = [-b[2] / 2, b[2] / 2]) [x, y, z]];
function vmin(l, k) = min([for (p = l) p[k]]);
function vmax(l, k) = max([for (p = l) p[k]]);
function anchor_pt(M, b, a) = let(c = [for (p = corners(b)) M * p],
    lo = [vmin(c, 0), vmin(c, 1), vmin(c, 2)], hi = [vmax(c, 0), vmax(c, 1), vmax(c, 2)], m = (lo + hi) / 2)
    a == "bottom" ? [m[0], lo[1], m[2]] : a == "top" ? [m[0], hi[1], m[2]] : a == "back" ? [m[0], m[1], hi[2]] : m;

// pose children (an item in OpenSCAD item coords) at slot s, exactly as the runtime does
module fx_place(s) {
    Mu = uEuler(s[1]) * uEuler(IE);
    t = u2s(s[0]) - anchor_pt(Mu, IB, ANCHOR);          // s[0] is OpenSCAD -> Unity via u2s (same swap)
    Ms = SW * Mu * SW;
    tt = u2s(t);
    multmatrix([[Ms[0][0], Ms[0][1], Ms[0][2], tt[0]], [Ms[1][0], Ms[1][1], Ms[1][2], tt[1]],
                [Ms[2][0], Ms[2][1], Ms[2][2], tt[2]], [0, 0, 0, 1]]) children();
}
module fx_items() for (s = SLOTS) fx_place(s) item();

module fx_main() {
    echo(FIXTURE = [ID, FAMILY, ANCHOR, IE, SIZE, [for (s = SLOTS) [u2s(s[0]), s[1]]]]);
    assert(len(SLOTS) == 25, str(ID, ": ", len(SLOTS), " slots"));
    for (s = SLOTS) assert(s[0][2] >= 0.25 && s[0][2] <= 2.05, str(ID, ": slot height ", s[0][2]));
    if (check == 1) intersection() { fixture(); fx_items(); }
    else if (check == 2) for (i = [0 : len(SLOTS) - 2], j = [i + 1 : len(SLOTS) - 1])
        intersection() { fx_place(SLOTS[i]) item(); fx_place(SLOTS[j]) item(); }
    else {
        fixture();
        if (preview_items) color([1.0, 0.55, 0.15]) fx_items();
    }
}

// ---- small shared shapes ----
// ring lying in the XY plane (z 0..h)
module ring(r0, r1, h, fn = 32) difference() { cylinder(r = r1, h = h, $fn = fn); translate([0, 0, -0.01]) cylinder(r = r0, h = h + 0.02, $fn = fn); }
// ring standing in the XZ plane, facing -Y, front face at y = 0 (extends to +y by t)
module vring(r0, r1, t, fn = 32) rotate([-90, 0, 0]) ring(r0, r1, t, fn);
// axis-aligned box from min corner a to max corner b
module boxab(a, b) translate(a) cube(b - a);
// header beam (z0..z0+h, centered on y0) with a hero-color nameplate on its front and a light line under it
module fx_header(w, d, z0, h = 0.12, y0 = 0) {
    P("suitDark") translate([0, y0, z0]) soft(w, d, h, 0.01, 0.006);
    P("accent") translate([0, y0 - d / 2 - 0.004, z0 + h * 0.55]) cube([w - 0.2, 0.008, h * 0.5], center = true);
    P("glow") translate([0, y0 - d / 2 - 0.003, z0 + 0.012]) cube([w - 0.06, 0.006, 0.012], center = true);
}
// square post from the floor, with an optional light strip on its front face
module fx_post(x, y, h, s = 0.05, strip = true, z0 = 0) {
    P("suitDark") translate([x, y, z0]) soft(s, s, h, 0.006, 0.003);
    if (strip) P("glow") translate([x, y - s / 2 - 0.002, z0 + h / 2]) cube([0.012, 0.006, h - 0.16], center = true);
}
