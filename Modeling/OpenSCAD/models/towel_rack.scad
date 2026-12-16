// towel_rack — 0.7 x 0.25 x 0.35. Wall shelf; origin bottom center; flat top at Z 0.05,
// wall bracket goes up at the +Y edge.
include <../lib/rounded.scad>
part = "all";

P("metal") {
    translate([0, -0.015, 0.03]) soft(0.7, 0.32, 0.02, 0.02, 0.006);            // shelf 0.03..0.05, y -0.175..0.145
    translate([0, 0.165, 0]) wallbox(0.6, 0.25, 0.02, 0.02, 0.005);             // wall plate y 0.155..0.175
    for (x = [-0.3, 0.3]) translate([x, 0, 0]) rotate([90, 0, 90])
        linear_extrude(0.015, center = true) polygon([[0.158, 0.0], [0.158, 0.031], [-0.12, 0.031]]); // gussets
    // towel bar below the front edge
    translate([0, -0.15, 0.012]) xrod(0.66, 0.012, 14);
    for (x = [-0.33, 0.33]) rod([x, -0.15, 0.012], [x, -0.15, 0.031], 0.01, 10);
}
