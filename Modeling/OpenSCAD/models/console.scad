// console - 4.0 x 1.0 x 0.6. Long low glass display cabinet with a dark top at 1.0 (items stand on top).
include <../lib/rounded.scad>
include <../lib/glass_shelf.scad>
part = "all";

glass_unit(4.0, 0.6, 1.0, [0.08, 0.52], plinth = 0.08, post = true);
