// big_shelf - 2.4 x 2.1 x 0.62. Deep glass cabinet with tall gaps for big gear (shields, bows, spears).
// Board tops at 0.12 and 1.07 (0.9 clear above each).
include <../lib/rounded.scad>
include <../lib/glass_shelf.scad>
part = "all";

glass_unit(2.4, 0.62, 2.1, [0.09, 1.04], plinth = 0.09);
