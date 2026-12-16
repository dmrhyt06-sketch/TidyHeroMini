// fx_plate_tree - 1.5 x 1.42 x 0.6. Weight-plate tree: a dark pyramid backboard on splayed feet with five steel
// horns (three low, two high), five plates per horn stacked face-out; a light halo ring on the board behind
// every horn rims the plates, a hero-color emblem plate crowns the top.
// Item: weight_plate (modeled lying flat, up to 0.45 dia x 0.05, center hole >= 3 cm radius needed for the
// 2.2 cm horn). itemEuler (-90,0,0) stands it face-front; anchor center = hole center on the horn axis.
include <fx_lib.scad>
part = "all";

ID = "fx_plate_tree"; FAMILY = "weight_plate"; ANCHOR = "center"; IE = [-90, 0, 0];
IB = [0.45, 0.05, 0.45]; SIZE = [1.5, 1.42, 0.6];
W = 1.5; H = 1.42; D = 0.6;
HORNS = [[-0.5, 0.52], [0, 0.52], [0.5, 0.52], [-0.25, 1.02], [0.25, 1.02]];   // [X, Z] of each horn axis
BF = 0.2;                                  // board front face (OpenSCAD Y)
STACK = [for (k = [0 : 4]) BF - 0.045 - 0.065 * k];     // plate centers along the horn, back to front
SLOTS = [for (h = HORNS) for (y = STACK) [[h[0], y, h[1]], [0, 0, 0]]];

module item() translate([0, 0, e]) difference() {
    cylinder(r = 0.225 - e, h = 0.05 - 2 * e, $fn = 40);
    translate([0, 0, -0.01]) cylinder(r = 0.03, h = 0.1, $fn = 16);
}

module board2d() offset(r = 0.06) offset(delta = -0.06) polygon([[-0.75, 0.2], [0.75, 0.2], [0.75, 0.8], [0.5, 1.3], [0.12, 1.42], [-0.12, 1.42], [-0.5, 1.3], [-0.75, 0.8]]);
module fixture() {
    P("suitDark") {
        translate([0, BF, 0]) rotate([90, 0, 0]) translate([0, 0, -0.05]) linear_extrude(0.05) board2d();
        for (sx = [-1, 1]) {
            translate([sx * 0.6, 0, 0]) soft(0.09, D, 0.05, 0.01, 0.005);                     // feet
            translate([sx * 0.6, BF + 0.03, 0]) soft(0.09, 0.08, 0.25, 0.006, 0.003);          // legs to the board
        }
        translate([0, BF + 0.035, 0.2]) soft(1.3, 0.07, 0.05, 0.006, 0.003);
    }
    P("metal") for (h = HORNS) translate([h[0], BF, h[1]]) {
        rotate([90, 0, 0]) cylinder(r = 0.022, h = BF - STACK[4] + 0.06, $fn = 20);             // horn
        translate([0, STACK[4] - BF - 0.06, 0]) rotate([90, 0, 0]) cylinder(r1 = 0.032, r2 = 0.026, h = 0.012, $fn = 20);   // tip collar
        rotate([90, 0, 0]) cylinder(r = 0.06, h = 0.012, $fn = 28);                              // back flange
    }
    P("glow") {
        for (h = HORNS) translate([h[0], BF, h[1]]) rotate([90, 0, 0]) ring(0.236, 0.248, 0.004, 64);
        translate([0, BF - 0.002, 0.24]) cube([1.3, 0.006, 0.012], center = true);
    }
    P("accent") translate([0, BF - 0.006, 1.32]) rotate([90, 0, 0]) translate([0, 0, -0.006]) linear_extrude(0.012) {
        difference() { circle(0.075, $fn = 6); circle(0.05, $fn = 6); }
        polygon([[-0.03, -0.02], [0, 0.015], [0.03, -0.02], [0.03, 0.005], [0, 0.04], [-0.03, 0.005]]);   // team chevron
    }
}

fx_main();
