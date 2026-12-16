// storage_shelf - 1.6 x 2.1 x 0.62. Tall glass display cabinet. Board tops at 0.09, 0.53, 0.97, 1.41.
include <../lib/rounded.scad>
include <../lib/glass_shelf.scad>
part = "all";

glass_unit(1.6, 0.62, 2.1, [0.06, 0.50, 0.94, 1.38], plinth = 0.06);
// a few static leather-bound volumes on the top board's right end so empty cabinets look lived-in
P("fabricTeal") for (i = [0 : 3]) translate([0.5 + i * 0.055, -0.15, 1.41]) cube([0.045, 0.3, 0.24 - (i % 2) * 0.03]);