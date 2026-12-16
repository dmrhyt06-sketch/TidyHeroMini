// fx_bow_rail - 2.4 x 2.22 x 0.5. Bow wall: bows hang face-on (riser up, limbs arching down, string at the
// bottom) in two columns of nested arcs (13 + 12, the right column offset half a step). Rows cycle through
// three depth layers 10 cm apart, so each bow nests inside the curve of the ones above and below without
// touching. Every bow hangs on a steel clip behind its grip, fixed to a glowing rail that runs in the gap
// behind its layer - 25 light lines that backlight the silhouettes. Hero-color header, posts and base fascia.
// Item: energy_bow (modeled lying flat along X, riser at +Y, string at -Y; demo bows up to 1.144 x 0.05 x 0.336).
// itemEuler (-90,0,0) stands the bow face-on (its +Y riser goes up); anchor top = riser top at the slot point.
include <fx_lib.scad>
part = "all";

ID = "fx_bow_rail"; FAMILY = "energy_bow"; ANCHOR = "top"; IE = [-90, 0, 0];
IB = [1.144, 0.05, 0.336]; SIZE = [2.4, 2.22, 0.5];
W = 2.4; H = 2.22; D = 0.5;
CX = 0.585; PZ = 0.135;                       // column centers +-CX, row pitch
LY = [-0.1, 0.0, 0.1];                        // the three layer planes (OpenSCAD Y), front to back
COLS = [[-CX, 2.05, 13], [CX, 2.05 - PZ / 2, 12]];
SLOTS = [for (c = COLS) for (k = [0 : c[2] - 1]) [[c[0], LY[k % 3], c[1] - k * PZ], [0, 0, 0]]];

// stand-in: arched limbs (upper half of an elliptic band) + string, inside the 1.144 x 0.336 box
module item() translate([0, 0, e]) linear_extrude(0.05 - 2 * e) {
    intersection() {
        difference() {
            translate([0, -0.168]) scale([0.572 - e, 0.336 - e]) circle(1, $fn = 48);
            translate([0, -0.168]) scale([0.53, 0.29]) circle(1, $fn = 48);
        }
        translate([-1, -0.168 + e]) square([2, 1]);
    }
    translate([-0.555, -0.168 + e]) square([1.11, 0.006]);
}

module fixture() {
    for (s = SLOTS) let(x = s[0][0], y = s[0][1], z = s[0][2]) {
        P("glow") translate([x > 0 ? 0.01 : -1.175, y + 0.04, z - 0.046]) cube([1.165, 0.02, 0.012]);     // rail in the gap behind
        P("metal") boxab([x - 0.03, y + 0.028, z - 0.05], [x + 0.03, y + 0.042, z - 0.004]);               // clip behind the grip
    }
    P("suitDark") {
        for (g = LY) translate([-0.01, g + 0.04, 0.06]) cube([0.02, 0.02, H - 0.18]);                    // center mullions (in the gaps)
        for (sx = [-1, 1]) translate([sx * (W / 2 - 0.015), 0, 0]) soft(0.03, D, H - 0.12, 0.006, 0.003); // side posts
        boxab([-W / 2 + 0.03, 0.17, 0.06], [W / 2 - 0.03, 0.19, H - 0.12]);                               // back panel
        translate([0, 0, 0]) soft(W - 0.02, D, 0.06, 0.01, 0.005);                                         // base
    }
    fx_header(W, D, H - 0.12, 0.12);
    P("accent") {
        for (sx = [-1, 1]) translate([sx * (W / 2 - 0.015), -D / 2 - 0.004, (H - 0.12) / 2]) cube([0.022, 0.008, H - 0.3], center = true);
        translate([0, -D / 2 - 0.004, 0.03]) cube([W - 0.1, 0.008, 0.03], center = true);
    }
}

fx_main();
