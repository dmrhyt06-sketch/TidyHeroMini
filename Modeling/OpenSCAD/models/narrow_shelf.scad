// narrow_shelf - 0.8 x 2.1 x 0.62. Narrow glass display cabinet that fills short wall gaps between the
// wide ones. Same depth, height and board tops as wide_shelf (0.11, 0.53, 0.95, 1.37, 1.79) so they line up.
include <../lib/rounded.scad>
include <../lib/glass_shelf.scad>
part = "all";

glass_unit(0.8, 0.62, 2.1, [0.08, 0.50, 0.92, 1.34, 1.76], plinth = 0.08);
