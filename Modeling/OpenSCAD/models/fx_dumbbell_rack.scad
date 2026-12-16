// fx_dumbbell_rack - 2.4 x 1.45 x 0.7. Pro gym five-tier dumbbell rack (5 x 5: one weight per tier, heaviest at
// the bottom), tiers stepping back and up, rubber-lined trays with steel saddle dividers, heavy side frames,
// hero-color tray fascias and a lit header bar across the side frames. Dumbbells lie handle front-to-back,
// heads facing the player. Tier gaps follow the weights (the 0.156 m heads at the bottom, 0.095 m on top).
// Item: dumbbell (modeled lying along X, up to 0.42 x 0.18 x 0.18). itemEuler (0,90,0) turns the handle to
// point front-back; anchor bottom = under the heads, on the rubber tray.
include <fx_lib.scad>
part = "all";

ID = "fx_dumbbell_rack"; FAMILY = "dumbbell"; ANCHOR = "bottom"; IE = [0, 90, 0];
IB = [0.42, 0.18, 0.18]; SIZE = [2.4, 1.45, 0.7];
W = 2.4; H = 1.45; D = 0.7;
PX = 0.36; TD = 0.44;                                   // slot pitch, tray depth
TIERS = [[0.30, -0.11, 5], [0.55, -0.05, 5], [0.78, 0.01, 5], [0.99, 0.07, 5], [1.18, 0.13, 5]];   // [tray top, tray center Y, count]
TOP = TIERS[len(TIERS) - 1];
SLOTS = [for (t = TIERS) for (i = [0 : t[2] - 1]) [[(i - (t[2] - 1) / 2) * PX, t[1], t[0]], [0, 0, 0]]];

module item() {
    for (sx = [-1, 1]) translate([sx * 0.17, 0, 0.09]) rotate([0, 90, 0]) cylinder(r = 0.09 - e, h = 0.08 - 2 * e, center = true, $fn = 24);
    translate([0, 0, 0.09]) rotate([0, 90, 0]) cylinder(r = 0.02, h = 0.3, center = true, $fn = 12);
}

module fixture() {
    for (t = TIERS) {
        z = t[0]; y = t[1]; n = t[2];
        P("suitDark") translate([0, y, z - 0.05]) soft(W - 0.1, TD, 0.04, 0.01, 0.005);
        P("rubber") translate([0, y, z - 0.012]) soft(W - 0.14, TD - 0.04, 0.012, 0.008, 0.003);
        P("metal") for (k = [0 : n]) translate([(k - n / 2) * PX, y, z]) {
            translate([0, 0, 0.0215]) cube([0.014, TD - 0.06, 0.045], center = true);
        }
        P("accent") translate([0, y - TD / 2 - 0.004, z - 0.03]) cube([W - 0.12, 0.012, 0.045], center = true);
        P("glow") translate([0, y - TD / 2 - 0.006, z - 0.058]) cube([W - 0.14, 0.008, 0.01], center = true);
    }
    P("suitDark") for (sx = [-1, 1]) translate([sx * (W / 2 - 0.03), 0, 0]) rotate([90, 0, 90]) linear_extrude(0.06, center = true)
        polygon([[-D / 2, 0], [-D / 2 + 0.06, 0.0], [-D / 2 + 0.06, 0.12], [TOP[1] - TD / 2 + 0.03, TOP[0]], [D / 2 - 0.06, H - 0.13], [D / 2, H - 0.13], [D / 2, 0]]);
    fx_header(W, 0.08, H - 0.13, 0.13, D / 2 - 0.04);
    P("glow") for (sx = [-1, 1]) translate([sx * (W / 2 - 0.03), 0, 0]) rotate([90, 0, 90]) linear_extrude(0.066, center = true)
        polygon([[-D / 2 + 0.07, 0.1], [-D / 2 + 0.07, 0.12], [TOP[1] - TD / 2 + 0.04, TOP[0] + 0.01], [TOP[1] - TD / 2 + 0.04, TOP[0] - 0.01]]);
}

fx_main();
