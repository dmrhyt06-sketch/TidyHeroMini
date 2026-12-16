// metal_shelf - 1.8 x 2.1 x 0.62. Gear display cabinet. Board tops at 0.15, 0.65, 1.15, 1.65.
include <../lib/rounded.scad>
include <../lib/glass_shelf.scad>
part = "all";

glass_unit(1.8, 0.62, 2.1, [0.12, 0.62, 1.12, 1.62], plinth = 0.12);
