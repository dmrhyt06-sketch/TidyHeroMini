// dumbbell_rack — 3.0 x 0.8 x 0.8. Top tray flat at 0.8 (items rest at X -0.8 and +0.8).
include <../lib/rounded.scad>
part = "all";

W = 3.0; D = 0.8;

P("metal") {
    for (x = [-1.47, 0, 1.47]) {
        for (y = [-0.27, 0.27]) translate([x, y, 0]) soft(0.06, 0.06, 0.76, 0.012, 0.006);
        translate([x, 0, 0]) soft(0.06, D, 0.04, 0.012, 0.006);        // floor feet
    }
    // dumbbell handles on lower shelf
    for (x = [-1.05, -0.35, 0.35, 1.05]) translate([x, 0, 0.47]) yrod(0.36, 0.016, 12);
}
P("dark") {
    translate([0, 0, 0.75]) soft(W - 0.04, 0.62, 0.05, 0.03, 0.012);    // top tray 0.75..0.8
    translate([0, 0, 0.35]) soft(W - 0.04, 0.62, 0.04, 0.03, 0.012);    // lower tray
    // small dumbbells resting on the lower tray (heads)
    for (x = [-1.05, -0.35, 0.35, 1.05], y = [-0.15, 0.15])
        translate([x, y + 0.03, 0.47]) rotate([90, 0, 0]) softcyl(0.075, 0.06, 0.012, fn = 20);
}
