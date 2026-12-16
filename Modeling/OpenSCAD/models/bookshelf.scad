// bookshelf - 2.0 x 1.2 x 0.5. Low glass-sided cabinet with a dark top (1.2) and leather books.
include <../lib/rounded.scad>
include <../lib/glass_shelf.scad>
part = "all";

glass_unit(2.0, 0.5, 1.2, [0.06, 0.42, 0.79], plinth = 0.06, post = true);

module books(x0, z, n, seed) {
    w = rands(0.045, 0.085, n, seed);
    h = rands(0.2, 0.29, n, seed + 1);
    for (i = [0 : n - 1]) translate([x0 + (i == 0 ? 0 : sum(w, i - 1)) + i * 0.004 + w[i] / 2, -0.04, z]) book(w[i], 0.3, h[i]);
}
module book(w, d, h, e = 0.006) hull() {
    translate([0, 0, h / 2]) cube([w, d - 2 * e, h - 2 * e], center = true);
    translate([0, 0, h / 2]) cube([w - 2 * e, d, h], center = true);
}
function sum(v, i) = i < 0 ? 0 : v[i] + sum(v, i - 1);

P("fabricTeal") {
    books(-0.95, 0.09, 7, 11);
    books( 0.45, 0.09, 6, 23);
    books(-0.6,  0.45, 5, 37);
    books( 0.05, 0.45, 8, 41);
    books(-0.95, 0.82, 6, 53);
    books( 0.3,  0.82, 5, 67);
}