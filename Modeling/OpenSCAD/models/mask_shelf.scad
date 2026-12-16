// mask_shelf - 3.0 x 1.1 x 0.6. Low glass display cabinet, dark top at 1.1 (masks stand on top at X +-0.9).
include <../lib/rounded.scad>
include <../lib/glass_shelf.scad>
part = "all";

glass_unit(3.0, 0.6, 1.1, [0.08, 0.55], plinth = 0.08, post = true);
