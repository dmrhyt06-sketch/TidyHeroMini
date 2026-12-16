// wide_shelf - 2.4 x 2.1 x 0.62. Wide glass display cabinet for tidy-up items, split by a center post.
// Board tops at 0.11, 0.53, 0.95, 1.37, 1.79. Same depth/height as every wall cabinet so they line up.
include <../lib/rounded.scad>
include <../lib/glass_shelf.scad>
part = "all";

glass_unit(2.4, 0.62, 2.1, [0.08, 0.50, 0.92, 1.34, 1.76], plinth = 0.08, post = true);
