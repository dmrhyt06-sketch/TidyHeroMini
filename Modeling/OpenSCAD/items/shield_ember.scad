// shield_ember — 0.76 x 0.08 x 0.76. Ember's round throwing shield, lying face-up.
// Archetype: domed round hero shield with concentric rings. Original palette
// (bronze / charcoal / ember orange / cream) and Ember's own flame emblem — no star.
include <../lib/rounded.scad>
part = "all";

R = 0.38;      // radius
H = 0.058;     // dome rise
T = 0.012;     // plate thickness
function dz(r) = H * (1 - pow(r / R, 2));

// A ring of the domed plate between radii r0..r1 (lift = tiny step so rings read as separate bands)
module band(r0, r1, lift = 0, n = 4) rotate_extrude($fn = 72) polygon(concat(
    [for (i = [0 : n]) let(r = r0 + (r1 - r0) * i / n) [r, dz(r) + T + lift]],
    [for (i = [n : -1 : 0]) let(r = r0 + (r1 - r0) * i / n) [r, dz(r) + lift]]));

// Flame emblem (2D, ~0.17 tall)
module flame2d() scale(0.85) polygon([
    [0, 0.10], [0.025, 0.055], [0.06, 0.03], [0.07, -0.01], [0.055, -0.055], [0.02, -0.08],
    [0, -0.085], [-0.03, -0.075], [-0.06, -0.045], [-0.068, 0.0], [-0.05, 0.035],
    [-0.035, 0.015], [-0.03, 0.05], [-0.01, 0.07]]);

P("gold")      band(0.335, R);                      // bronze rim
P("dark")      band(0.255, 0.335, 0.002);           // charcoal ring
P("heroEmber") band(0.12, 0.255, 0.004);            // ember ring
P("cream")     band(0, 0.12, 0.006);                // center disc
P("gold") translate([0, 0, dz(0) + T + 0.002]) linear_extrude(0.008) flame2d();

// Leather arm straps underneath (hidden when it lies on its back)
P("leather") {
    for (y = [-0.07, 0.07]) translate([0, y, 0.034]) cube([0.3, 0.035, 0.01], center = true);
    for (x = [-0.14, 0.14], y = [-0.07, 0.07]) translate([x, y, 0.034]) cylinder(r = 0.012, h = 0.02, $fn = 12);
}
