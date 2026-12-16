// hero_cape — separate cape for hero_figure (attach at anchor capeTop).
// Origin = top center at the neck. Hangs down the back (-Y) to about knee height (0.88 m long),
// flaring from 0.30 m at the neck to 1.0 m at the hem, edges wrapping slightly forward, gentle wave.
// Closed solid 3 cm thick: outer half (-Y side) = suit, inner half (+Y side, toward the body) = fabric lining.
// Units: meters, Z up, front = +Y.
include <../lib/rounded.scad>
part = "all";

module HP(n) {
    cols = [["suit", [0.95, 0.55, 0.15]], ["white", [0.97, 0.97, 0.96]], ["dark", [0.18, 0.18, 0.22]],
            ["skin", [0.93, 0.74, 0.60]], ["fabric", [0.85, 0.30, 0.25]]];
    idx = search([n], cols)[0];
    if (part == n || part == "all") color(cols[idx][1]) children();
}

NU = 17; NV = 22;          // grid resolution (across x down)
L = 0.88;                  // vertical length
T = 0.03;                  // total thickness

function ss(t) = let(c = max(0, min(1, t))) c * c * (3 - 2 * c);
function wid(v)  = 0.30 + 0.70 * (1 - pow(1 - v, 1.6));
function yc(v)   = -0.20 * ss(v / 0.28) - 0.10 * v;          // drape back over the shoulders, trail slightly
function wrap(v) = 0.04 + 0.10 * min(v / 0.3, 1);            // edges curve forward
function wave(u, v) = 0.035 * v * sin(u * 450 + v * 140);
// Mid-surface point; off = offset along Y (thickness).
function S(u, v, off) = [u * wid(v) / 2,
                         yc(v) + wrap(v) * u * u + wave(u, v) + off,
                         -L * v + 0.025 * v * v * sin(u * 540 + 30)];

// Closed sheet between Y offsets a < b (a = back/outside face, b = front/inside face).
module sheet(a, b) {
    us = [for (i = [0 : NU - 1]) -1 + 2 * i / (NU - 1)];
    vs = [for (j = [0 : NV - 1]) j / (NV - 1)];
    pts = concat([for (j = [0 : NV - 1], i = [0 : NU - 1]) S(us[i], vs[j], a)],
                 [for (j = [0 : NV - 1], i = [0 : NU - 1]) S(us[i], vs[j], b)]);
    function A(i, j) = j * NU + i;
    function B(i, j) = NU * NV + j * NU + i;
    n = NU - 1; m = NV - 1;
    faces = concat(
        [for (j = [0 : m - 1], i = [0 : n - 1]) [A(i, j), A(i + 1, j), A(i + 1, j + 1), A(i, j + 1)]],
        [for (j = [0 : m - 1], i = [0 : n - 1]) [B(i, j), B(i, j + 1), B(i + 1, j + 1), B(i + 1, j)]],
        [for (i = [0 : n - 1]) [B(i, 0), B(i + 1, 0), A(i + 1, 0), A(i, 0)]],
        [for (i = [0 : n - 1]) [A(i, m), A(i + 1, m), B(i + 1, m), B(i, m)]],
        [for (j = [0 : m - 1]) [B(0, j), A(0, j), A(0, j + 1), B(0, j + 1)]],
        [for (j = [0 : m - 1]) [B(n, j), B(n, j + 1), A(n, j + 1), A(n, j)]]);
    polyhedron(pts, faces, convexity = 6);
}

HP("suit") sheet(-T / 2, 0);
HP("fabric") sheet(0, T / 2);
