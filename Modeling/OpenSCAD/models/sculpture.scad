// sculpture - 0.6 x 2.15 x 0.6. Tall twisted gold form on a travertine plinth.
include <../lib/rounded.scad>
part = "all";

P("stoneLight") soft(0.6, 0.6, 0.5, 0.02, 0.01);
P("gold") translate([0, 0, 0.5]) linear_extrude(height = 1.65, twist = 140, scale = 0.35, slices = 60)
    offset(r = 0.03) square(0.26, center = true);