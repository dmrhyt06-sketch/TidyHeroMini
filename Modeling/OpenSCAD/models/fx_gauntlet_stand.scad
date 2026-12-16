// fx_gauntlet_stand - 1.2 x 2.2 x 0.4. Trophy niche wall: 5 x 5 niches, each with a backlit panel and a
// round steel pedestal ringed with light; the gauntlets stand on their cuffs, back of the hand to the front.
// Hero-color outer frame and nameplate.
// Item: power_gauntlet (modeled upright on its cuff, up to 0.147 x 0.308 x 0.126). itemEuler (0,0,0),
// anchor bottom = cuff bottom on the pedestal top.
include <fx_lib.scad>
part = "all";

ID = "fx_gauntlet_stand"; FAMILY = "power_gauntlet"; ANCHOR = "bottom"; IE = [0, 0, 0];
IB = [0.147, 0.308, 0.126]; SIZE = [1.2, 2.2, 0.4];
W = 1.2; H = 2.2; D = 0.4;
PX = 0.228; PZ = 0.37; PED = 0.02;
YF = -0.17; YBK = 0.10; YI = -0.03;           // niche front, back wall, item center (OpenSCAD Y)
FL = [for (k = [0 : 4]) 0.26 + k * PZ];        // niche floor tops
SLOTS = [for (k = [4 : -1 : 0]) for (i = [0 : 4]) [[(i - 2) * PX, YI, FL[k] + PED], [0, 0, 0]]];

module item() translate([0, 0, e]) scale([0.147 / 0.126, 1, 1]) cylinder(r = 0.063 - e, h = 0.308 - 2 * e, $fn = 20);

module fixture() {
    P("suitDark") {
        boxab([-W / 2, YF, 0.06], [W / 2, 0.15, FL[0]]);                                  // plinth
        boxab([-W / 2 + 0.03, -D / 2, 0], [W / 2 - 0.03, D / 2, 0.06]);                     // base
        boxab([-W / 2, YBK, FL[0]], [W / 2, 0.15, H - 0.1]);                                // back wall
        for (k = [1 : 4]) boxab([-W / 2, YF, FL[k] - 0.025], [W / 2, YBK, FL[k]]);         // shelves
        boxab([-W / 2, YF, FL[4] + PZ - 0.025], [W / 2, YBK, H - 0.1]);                     // top
        for (i = [0 : 5]) let(x = (i - 2.5) * PX) boxab([x - 0.011, YF, FL[0]], [x + 0.011, YBK, H - 0.1]);
    }
    fx_header(W, 0.33, H - 0.1, 0.1, -0.01);
    P("accent") translate([0, YF - 0.004, (FL[0] + H - 0.1) / 2]) rotate([90, 0, 0]) translate([0, 0, -0.004])
        linear_extrude(0.008) difference() { square([W, H - 0.1 - FL[0] + 0.03], center = true); square([W - 0.05, H - 0.1 - FL[0] - 0.02], center = true); }
    P("metal") for (s = SLOTS) translate([s[0][0], s[0][1], s[0][2] - PED]) cylinder(r = 0.07, h = PED, $fn = 20);
    P("glow") for (s = SLOTS) {
        translate([s[0][0], YBK - 0.004, s[0][2] + 0.155]) cube([0.17, 0.008, 0.3], center = true);   // backlight
        translate([s[0][0], s[0][1], s[0][2] - PED]) ring(0.074, 0.084, 0.004, 20);                   // pedestal ring
        translate([s[0][0], YF - 0.003, s[0][2] - PED - 0.008]) cube([0.18, 0.008, 0.008], center = true);  // shelf lip
    }
}

fx_main();
