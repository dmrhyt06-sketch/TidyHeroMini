// fx_kettlebell_rack - 2.3 x 2.0 x 0.7. Heavy kettlebell stair: five steel shelves stepping back and up
// (5 x 5: one weight per shelf, heaviest at the bottom; shelf gaps follow the bell heights 0.34 .. 0.204 m),
// each bell on a round rubber pad with a recessed light ring; thick side plates, hero-color shelf fascias and
// a lit header on the back frame.
// Item: kettlebell (modeled standing, up to 0.26 x 0.34 x 0.22). itemEuler (0,0,0), anchor bottom = base on pad.
include <fx_lib.scad>
part = "all";

ID = "fx_kettlebell_rack"; FAMILY = "kettlebell"; ANCHOR = "bottom"; IE = [0, 0, 0];
IB = [0.26, 0.34, 0.22]; SIZE = [2.3, 2.0, 0.7];
W = 2.3; H = 2.0; D = 0.7;
PX = 0.38; SD = 0.27; PAD = 0.008;
TIERS = [[0.27, -0.205, 5], [0.69, -0.105, 5], [1.08, -0.005, 5], [1.43, 0.095, 5], [1.75, 0.195, 5]];   // [shelf top, center Y, count]
SLOTS = [for (t = TIERS) for (i = [0 : t[2] - 1]) [[(i - (t[2] - 1) / 2) * PX, t[1], t[0] + PAD], [0, 0, 0]]];

module item() {
    translate([0, 0, 0.12]) scale([0.13 - e, 0.11 - e, 0.12 - e]) sphere(1, $fn = 24);
    translate([0, 0.015, 0.27]) rotate([90, 0, 0]) ring(0.045, 0.07 - e, 0.03, 20);
}
module fixture() {
    for (t = TIERS) {
        z = t[0]; y = t[1]; n = t[2];
        P("suitDark") difference() {
            translate([0, y, z - 0.045]) soft(W - 0.1, SD, 0.045, 0.008, 0.004);
            for (i = [0 : n - 1]) translate([(i - (n - 1) / 2) * PX, y, z - 0.004]) ring(0.14, 0.152, 0.01, 24);
        }
        P("rubber") for (i = [0 : n - 1]) translate([(i - (n - 1) / 2) * PX, y, z - 0.001]) cylinder(r = 0.125, h = PAD + 0.001, $fn = 24);
        P("glow") for (i = [0 : n - 1]) translate([(i - (n - 1) / 2) * PX, y, z - 0.0035]) ring(0.1405, 0.1515, 0.0025, 24);
        P("accent") translate([0, y - SD / 2 - 0.004, z - 0.025]) cube([W - 0.12, 0.01, 0.04], center = true);
        P("glow") translate([0, y - SD / 2 - 0.005, z - 0.052]) cube([W - 0.14, 0.008, 0.01], center = true);
    }
    P("suitDark") {
        for (sx = [-1, 1]) translate([sx * (W / 2 - 0.03), 0, 0]) rotate([90, 0, 90]) linear_extrude(0.06, center = true)
            polygon(concat([[-D / 2, 0]], [for (t = TIERS) each [[t[1] - SD / 2, t[0] - 0.06], [t[1] - SD / 2, t[0] + 0.02]]], [[D / 2 - 0.06, H - 0.12], [D / 2, H - 0.12], [D / 2, 0]]));
        boxab([-W / 2 + 0.05, D / 2 - 0.03, 0.06], [W / 2 - 0.05, D / 2, 0.30]);           // lower back brace
    }
    fx_header(W, 0.07, H - 0.12, 0.12, D / 2 - 0.035);
}

fx_main();
