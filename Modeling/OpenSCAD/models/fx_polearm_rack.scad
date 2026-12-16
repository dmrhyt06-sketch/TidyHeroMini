// fx_polearm_rack - 2.4 x 2.3 x 0.62. Upright armory rack: 13 polearms in front and 12 behind on a step,
// butts in lit cups, shafts dropped through a perforated guide board at 1.1 m, heads above it in two
// staggered rows (turned 20 degrees toward the middle so the blades read). Side towers with light strips,
// hero-color header and fascias.
// Item: polearm (modeled lying along X, head at +X, up to 1.70 long, head 0.24 wide along Y).
// itemEuler (0,0,90) stands it head-up; slot yaw +-20 turns the heads; anchor bottom = butt in the cup.
include <fx_lib.scad>
part = "all";

ID = "fx_polearm_rack"; FAMILY = "polearm"; ANCHOR = "bottom"; IE = [0, 0, 90];
IB = [1.70, 0.088, 0.24]; SIZE = [2.4, 2.3, 0.62];
W = 2.4; D = 0.62; H = 2.3;
PX = 0.175; YF = -0.13; YB = 0.14; ZF = 0.25; ZB = 0.33; ZC = 1.13;
function yaw(x) = x < -0.01 ? 20 : x > 0.01 ? -20 : 0;
SLOTS = concat([for (i = [0 : 12]) let(x = (i - 6) * PX) [[x, YF, ZF], [0, yaw(x), 0]]],
               [for (i = [0 : 11]) let(x = (i - 5.5) * PX) [[x, YB, ZB], [0, yaw(x), 0]]]);

module item() {
    translate([0, 0, 0.044]) rotate([0, 90, 0]) cylinder(r = 0.022 - e, h = 1.7 - 2 * e, center = true, $fn = 12);
    translate([0.65, 0, 0.044]) cube([0.4 - 2 * e, 0.24 - 2 * e, 0.04 - 2 * e], center = true);
}

module fixture() {
    P("suitDark") {
        boxab([-W / 2 + 0.06, -D / 2 + 0.03, 0], [W / 2 - 0.06, 0.0, ZF]);          // front step
        boxab([-W / 2 + 0.06, 0.0, 0], [W / 2 - 0.06, D / 2 - 0.02, ZB]);           // back step
        // guide board with a hole per shaft
        difference() {
            translate([0, 0.005, ZC - 0.03]) soft(W - 0.1, D - 0.06, 0.03, 0.01, 0.005);
            for (s = SLOTS) translate([s[0][0], s[0][1], ZC - 0.05]) cylinder(r = 0.05, h = 0.1, $fn = 16);
        }
        // side towers
        for (sx = [-1, 1]) translate([sx * (W / 2 - 0.025), 0, 0]) soft(0.05, D, H - 0.12, 0.008, 0.004);
    }
    fx_header(W, D, H - 0.12, 0.12);
    P("accent") {
        translate([0, -D / 2 + 0.025, ZF * 0.55]) cube([W - 0.16, 0.012, 0.09], center = true);   // step fascia
        translate([0, -D / 2 + 0.032, ZC - 0.015]) cube([W - 0.14, 0.008, 0.022], center = true); // board edge
    }
    P("glow") {
        for (s = SLOTS) translate([s[0][0], s[0][1], s[0][2]]) ring(0.045, 0.06, 0.006, 16);      // butt cups
        translate([0, -D / 2 + 0.024, ZF - 0.02]) cube([W - 0.16, 0.008, 0.01], center = true);
        translate([0, -0.004, ZB - 0.02]) cube([W - 0.16, 0.008, 0.012], center = true);           // back step edge
        for (sx = [-1, 1]) translate([sx * (W / 2 - 0.025), -D / 2 - 0.002, H / 2]) cube([0.014, 0.006, H - 0.4], center = true);
    }
}

fx_main();
