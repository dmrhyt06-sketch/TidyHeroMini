// fx_capsule_tray - 1.2 x 1.95 x 0.62. Test-tube rack bleachers: five flat steps rising toward the back, each a
// 0.10 m tread holding five test-tube racks upright (front row = smallest variant, back row = the 6-tube racks),
// a painted trim line along every step nose, a back panel up to the header and hero-color stepped side cheeks
// and nameplate. Seen from the aisle (eye 1.65 m) every row shows over the one in front of it.
// Item: gadget_capsule "Test Tube Rack" (modeled standing, up to 0.186 x 0.150 x 0.072). itemEuler (0,0,0),
// anchor bottom = tread top. Groups: back row g0 ... front row g4.
include <fx_lib.scad>
part = "all";

ID = "fx_capsule_tray"; FAMILY = "gadget_capsule"; ANCHOR = "bottom"; IE = [0, 0, 0];
IB = [0.19, 0.15, 0.075]; SIZE = [1.2, 1.95, 0.62];
W = 1.2; H = 1.95; D = 0.62;
PX = 0.22;                                          // slot pitch
TD = 0.10; RISE = 0.12;                             // tread depth, step rise
YF = -0.29;                                         // front edge of the first tread
TZ = [for (k = [0 : 4]) 0.80 + RISE * k];           // tread tops, front (k = 0) to back
TY = [for (k = [0 : 4]) YF + TD * k];               // tread front edges
YB = YF + 5 * TD;                                   // back panel face (0.21)
SLOTS = [for (k = [4 : -1 : 0]) for (i = [0 : 4]) [[(i - 2) * PX, TY[k] + TD / 2 + 0.004, TZ[k]], [0, 0, 0]]];

module item() translate([0, 0, e]) translate([0, 0, (0.15 - 2 * e) / 2]) cube([0.19 - 2 * e, 0.075 - 2 * e, 0.15 - 2 * e], center = true);

// stepped side profile (Y, Z) for the cheeks, a little proud of the treads
module profile(lift = 0) polygon(concat([[YF - 0.01, 0]], [for (k = [0 : 4]) each [[TY[k] - (k == 0 ? 0.01 : 0), TZ[k] + lift], [TY[k] + TD, TZ[k] + lift]]],
                                        [[YB, H - 0.12], [D / 2, H - 0.12], [D / 2, 0]]));
module fixture() {
    P("suitDark") {
        for (k = [0 : 4]) boxab([-W / 2 + 0.04, TY[k], 0], [W / 2 - 0.04, (k == 4 ? YB + 0.01 : TY[k] + TD + 0.01), TZ[k]]);   // steps
        boxab([-W / 2 + 0.04, YB, 0], [W / 2 - 0.04, D / 2, H - 0.12]);                                                    // back panel
    }
    fx_header(W, 0.12, H - 0.12, 0.12, D / 2 - 0.06);
    P("glow") {
        for (k = [0 : 4]) translate([0, TY[k] - 0.003, TZ[k] - 0.016]) cube([W - 0.12, 0.006, 0.012], center = true);     // step nose lines
        translate([0, YB - 0.003, H - 0.19]) cube([W - 0.12, 0.006, 0.012], center = true);
    }
    P("accent") for (sx = [-1, 1]) translate([sx * (W / 2 - 0.02), 0, 0]) rotate([90, 0, 90]) linear_extrude(0.04, center = true) profile(0.03);
}

fx_main();
