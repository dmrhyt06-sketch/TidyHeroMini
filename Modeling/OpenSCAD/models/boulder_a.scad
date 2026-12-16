// boulder_a - about 1.7 x 1.0 x 1.2. Smooth river-stone boulder (hull of a few random ellipsoids), sitting on Z 0.
include <../lib/rounded.scad>
part = "all";

seed = 11;
r = rands(0, 1, 40, seed);
P("stoneDark") intersection() {
    hull() for (i = [0 : 6]) translate([(r[i] - 0.5) * 0.9, (r[i + 7] - 0.5) * 0.6, 0.15 + r[i + 14] * 0.35])
        scale([0.35 + r[i + 21] * 0.25, 0.3 + r[i + 28] * 0.2, 0.22 + r[i + 33] * 0.2]) sphere(1, $fn = 28);
    translate([-2, -2, 0]) cube(4);
}