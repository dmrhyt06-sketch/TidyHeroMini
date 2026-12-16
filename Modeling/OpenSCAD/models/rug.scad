// rug — 1 x 0.02 x 1. Rounded-corner rug with a slightly inset border band.
// Scaled non-uniformly in Unity, so corner radius stays small.
include <../lib/rounded.scad>
part = "all";

P("rug") linear_extrude(0.016) rr2(1.0, 1.0, 0.03);
P("fabric") linear_extrude(0.02) difference() {
    rr2(0.92, 0.92, 0.025);
    rr2(0.88, 0.88, 0.02);
}
