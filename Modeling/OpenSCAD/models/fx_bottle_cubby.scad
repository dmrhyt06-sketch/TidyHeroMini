// fx_bottle_cubby - 1.1 x 2.0 x 0.36. Locker-style bottle cubbies: a 5 x 5 grid of compartments behind a
// hero-color face plate with rounded openings; each cubby has a light bar under its ceiling and a lit ring
// on its floor. Dark body on a recessed plinth.
// Item: water_bottle (modeled standing, up to 0.16 x 0.26 x 0.16). itemEuler (0,0,0), anchor bottom = cubby floor.
include <fx_lib.scad>
part = "all";

ID = "fx_bottle_cubby"; FAMILY = "water_bottle"; ANCHOR = "bottom"; IE = [0, 0, 0];
IB = [0.16, 0.26, 0.16]; SIZE = [1.1, 2.0, 0.36];
W = 1.1; H = 2.0; D = 0.36;
PX = 0.21; PZ = 0.33; YI = -0.01; YF = -0.165; YB = 0.15;
FL = [for (k = [0 : 4]) 0.30 + k * PZ];        // cubby floors
SLOTS = [for (k = [4 : -1 : 0]) for (i = [0 : 4]) [[(i - 2) * PX, YI, FL[k]], [0, 0, 0]]];

module item() translate([0, 0, e]) cylinder(r = 0.08 - e, h = 0.26 - 2 * e, $fn = 24);

module fixture() {
    P("suitDark") {
        difference() {
            boxab([-W / 2, YF, 0.08], [W / 2, D / 2, H]);
            for (s = SLOTS) boxab([s[0][0] - PX / 2 + 0.01, YF - 0.01, s[0][2]], [s[0][0] + PX / 2 - 0.01, YB, s[0][2] + PZ - 0.022]);
        }
        boxab([-W / 2 + 0.04, YF + 0.04, 0], [W / 2 - 0.04, D / 2 - 0.02, 0.08]);     // recessed plinth
    }
    P("accent") translate([0, YF, 0]) rotate([90, 0, 0]) linear_extrude(0.012) difference() {
        translate([-W / 2, 0.08]) square([W, H - 0.08]);
        for (s = SLOTS) translate([s[0][0], s[0][2] + (PZ - 0.022) / 2]) rr2(PX - 0.035, PZ - 0.05, 0.035, $fn = 12);
    }
    P("glow") for (s = SLOTS) {
        translate([s[0][0], YI + 0.02, s[0][2] + PZ - 0.022 - 0.004]) cube([PX - 0.06, 0.04, 0.008], center = true);   // ceiling bar
        translate([s[0][0], YI, s[0][2]]) ring(0.085, 0.092, 0.003, 20);                                                // floor ring
    }
}

fx_main();
