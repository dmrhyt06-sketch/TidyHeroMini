// reception_desk — 5.2 x 1.15 x 1.4 (W x H x D). Curved front at -Y, open knee space at +Y.
include <../lib/rounded.scad>
part = "all";

W = 5.2; H = 1.15; D = 1.4;
R = 22.6; C = 21.9;           // front arc: y = C - sqrt(R^2 - x^2)  (y=-0.7 at x=0, ~-0.55 at ends)
topT = 0.06;

module plan() {               // convex plan footprint
    offset(r = 0.08) offset(delta = -0.08)
    intersection() {
        square([W, D], center = true);
        translate([0, C]) circle(r = R, $fn = 720);
    }
}

// top (lightWood): flat at Z = 1.15 over the whole plan
P("lightWood") translate([0, 0, H - topT]) softshape(topT, 0.015) plan();

// front accent band (lightWood)
P("lightWood") translate([0, 0, 0.55])
    linear_extrude(0.05) difference() { offset(delta = -0.03) plan(); offset(delta = -0.12) plan(); }

// body (wood): curved front panel + side panels, back/knee space open
P("wood") {
    translate([0, 0, 0.07]) linear_extrude(H - topT - 0.07 + 0.001)
        difference() {
            offset(delta = -0.04) plan();
            offset(delta = -0.16) plan();
            translate([0, 0.4]) square([W - 0.32, 1.0], center = true);   // open back
        }
    // recessed plinth (toe kick)
    linear_extrude(0.071) difference() {
        offset(delta = -0.09) plan();
        offset(delta = -0.16) plan();
        translate([0, 0.4]) square([W - 0.32, 1.0], center = true);
    }
    // under-top work shelf inside the knee space
    translate([0, 0.05, 0.74]) soft(W - 0.4, 0.5, 0.03, 0.02, 0.008);
}
