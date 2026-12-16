// fx_shield_rack - 2.4 x 2.2 x 0.7. Two-tier shield rack: 13 + 12 round shields stand on their rim in lit
// grooves, angled 55 degrees like a dish rack so every dome shows (lower tier faces left-front, upper tier
// right-front: herringbone). Steel tines between the shields hold them upright; dark frame, hero-color tray
// fascias and nameplate, light lines in every groove, along the trays, up the posts and in the header.
// Item: round_shield (modeled lying dome-up, up to 0.81 dia x 0.095). itemEuler (-90,0,0) stands it on its
// rim with the dome facing front; slot yaw +-55 turns it; anchor bottom = lowest rim point on the groove.
include <fx_lib.scad>
part = "all";

ID = "fx_shield_rack"; FAMILY = "round_shield"; ANCHOR = "bottom"; IE = [-90, 0, 0];
IB = [0.81, 0.095, 0.81]; SIZE = [2.4, 2.2, 0.7];
W = 2.4; D = 0.7; H = 2.2;
PITCH = 0.144; YAW = 55;
Z1 = 0.27; Z2 = 1.16;                 // groove heights of the two tiers
TIERS = [[Z1, 13, YAW], [Z2, 12, -YAW]];
SLOTS = [for (t = TIERS) for (i = [0 : t[1] - 1]) [[(i - (t[1] - 1) / 2) * PITCH, 0, t[0]], [0, t[2], 0]]];

// direction of a shield's plane in plan (OpenSCAD X, Y) for Unity yaw a: front-right for +55
function pdir(a) = [cos(a), -sin(a)];

module item() translate([0, 0, e]) cylinder(r = 0.405 - e, h = 0.095 - 2 * e, $fn = 40);

module tier(z, n, a) {
    gx = [for (k = [0 : n]) (k - n / 2) * PITCH];          // gap lines between (and outside) the shields
    d = pdir(a);
    P("suitDark") difference() {
        translate([0, 0, z - 0.05]) soft(W - 0.08, D - 0.02, 0.05, 0.01, 0.006);
        for (s = [0 : n - 1]) translate([(s - (n - 1) / 2) * PITCH, 0, z - 0.008]) rotate(-a) cube([0.6, 0.022, 0.02], center = true);
    }
    P("glow") for (s = [0 : n - 1]) translate([(s - (n - 1) / 2) * PITCH, 0, z - 0.012]) rotate(-a) cube([0.56, 0.012, 0.008], center = true);
    P("accent") translate([-(W - 0.1) / 2, -D / 2 + 0.003, z - 0.05]) cube([W - 0.1, 0.012, 0.04]);
    P("glow") translate([-(W - 0.12) / 2, -D / 2 + 0.005, z - 0.06]) cube([W - 0.12, 0.01, 0.01]);
    // tines: short at the front end of each gap line, tall at the back end
    P("metal") for (x = gx) {
        f = [x, 0] + 0.26 * d; b = [x, 0] - 0.26 * d;
        translate([f[0], f[1], z]) cylinder(r = 0.0065, h = 0.1, $fn = 8);
        translate([b[0], b[1], z]) cylinder(r = 0.0065, h = 0.40, $fn = 8);
    }
}
module fixture() {
    tier(Z1, 13, YAW);
    tier(Z2, 12, -YAW);
    P("suitDark") {
        translate([0, 0.03, 0]) soft(W - 0.14, D - 0.14, Z1 - 0.05, 0.01, 0.004);           // plinth / toe kick
        for (sx = [-1, 1], sy = [-1, 1]) translate([sx * (W / 2 - 0.025), sy * (D / 2 - 0.025), 0]) soft(0.05, 0.05, H, 0.006, 0.003);
        for (sx = [-1, 1]) translate([sx * (W / 2 - 0.025), 0, 0]) soft(0.05, D, 0.04, 0.006, 0.003);   // feet
        for (sx = [-1, 1]) translate([sx * (W / 2 - 0.025), 0, H - 0.06]) soft(0.05, D, 0.04, 0.006, 0.003);
        translate([0, 0, H - 0.17]) soft(W, D, 0.17, 0.01, 0.006);                            // header beam
    }
    P("accent") translate([0, -D / 2 - 0.004, H - 0.145]) rotate([90, 0, 0]) translate([0, 0, -0.004]) linear_extrude(0.008) rr2(W - 0.3, 0.09, 0.02);
    P("glow") {
        translate([-(W - 0.1) / 2, -D / 2 - 0.002, H - 0.165]) cube([W - 0.1, 0.006, 0.01]);   // under the header
        for (sx = [-1, 1]) translate([sx * (W / 2 - 0.025) - 0.006, -D / 2 - 0.004, 0.06]) cube([0.012, 0.006, H - 0.24]);   // post strips
    }
}

fx_main();
