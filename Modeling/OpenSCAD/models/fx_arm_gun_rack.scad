// fx_arm_gun_rack - the BLASTER rack of the energy_bow family (Ember / Spark / Team; round 30, owner: "guns replace three of the
// bow cabinets"). Same box as fx_arm_bow_rail (the run spaces both by its size), same frame language: side posts with accent
// strips, plinth, twin crest (canopy for the rack light), status LED. A gun wall: five rows, one gun kind per row, biggest at the
// bottom; each row a dark pegboard plate with a hero-colour strip under it; every gun shows its side and hangs on two steel pegs
// with rubber caps - one under the barrel / slide front, one through the trigger guard (the derringer: under the frame).
// Slots (fixtures.json): anchor "back" (the gun's back face on the board), itemEuler [-90, 0, 0] (side to the aisle, barrel
// right, grip down); peg points = slot + the kind's contact points (measured on the exported STLs: round30/GUNS/pegs.ps1, lowest surface over the peg's width; blaster.scad BB = the true bounds, so the centred coords match the slot). Carbines alternate a front layer
// (slot 8 cm forward on long pegs) so their ends can overlap.
include <arm_lib.scad>
part = "all";

ID = "fx_arm_gun_rack"; FAMILY = "energy_bow"; ANCHOR = "back"; IE = [-90, 0, 0];
IB = [0.524, 0.05, 0.197]; SIZE = [2.4, 2.22, 0.5];
W = 2.4; H = 2.22; D = 0.5;
BOARD = 0.185;                         // pegboard front face (depth)
COLX = [-0.88, -0.44, 0, 0.44, 0.88];
// per group (row, biggest first): [row centre height, gun thickness, peg contact points (centred), front-layer step]
// (guns are modelled 1.2x real size; contact points measured on the exported STLs with round30/GUNS/pegs.ps1, already scaled; comment-only change, no re-export needed)
ROWS = [[0.47, 0.0603, [[0.1000, -0.0029], [-0.0360, -0.0029]], 0.08],  // g0 Sunforge Carbine (receiver behind the foregrip | inside the guard; x <= 0.10 so a front-layer peg clears the next back-layer stock)
        [0.80, 0.0499, [[0.0763, 0.0550], [-0.1043, 0.0529]], 0],       // g1 Longshot Duelist (coil rings | inside the guard)
        [1.11, 0.0702, [[0.1351, 0.0493], [-0.0869, 0.0145]], 0],       // g2 Arc Drum Revolver (barrel | inside the guard)
        [1.43, 0.0394, [[0.1067, 0.0181], [-0.0457, 0.0061]], 0],       // g3 Hexsight Smart Pistol (compensator | inside the guard)
        [1.74, 0.0642, [[0.0470, 0.0092], [-0.0328, 0.0011]], 0]];      // g4 Pocket Zapper (under the fins | under the body)
HH = [0.136, 0.123, 0.128, 0.131, 0.080];   // pegboard plate half heights (gun height / 2 + ~1.5 cm)
function layer(g, k) = (ROWS[g][3] > 0 && k % 2 == 1) ? ROWS[g][3] : 0;
SLOTS = [for (g = [0 : 4]) for (k = [0 : 4]) [[COLX[k], BOARD - 0.002 - layer(g, k), ROWS[g][0]], [0, 0, 0]]];

module item() translate([0, 0, 0.0]) cube([0.30 - 2 * e, 0.03 - 2 * e, 0.15 - 2 * e], center = true);

PR = 0.010;                            // peg radius (round 30 v2: thicker, read as pegs on an empty rack)
module peg(x, z, y0, y1) {
    P("metal") translate([x, y0, z]) rotate([90, 0, 0]) rotate(15) cylinder(r = PR, h = y0 - y1 + 0.004, $fn = 12);
    P("rubber") translate([x, y1 - 0.004, z]) rotate([90, 0, 0]) rotate(15) cylinder(r = PR + 0.003, h = 0.010, center = true, $fn = 12);
}

module fixture() {
    // back wall, ribs, conduit
    P("paintSteel") cb([-1.17, 0.2, 0.06], [1.17, D / 2, H - 0.12], 0.012);
    P("suitDark") for (x = [-1.10, 1.10]) cb([x - 0.04, 0.172, 0.07], [x + 0.04, 0.23, H - 0.12], 0.018);
    // per row: pegboard plate, hero strip under it, pegs
    for (g = [0 : 4]) {
        zc = ROWS[g][0]; hh = HH[g];
        P("rubber") cb([-1.06, BOARD, zc - hh], [1.06, 0.2005, zc + hh], 0.006);
        P("glow") cb([-1.04, BOARD - 0.006, zc - hh - 0.022], [1.04, 0.2, zc - hh - 0.006], 0);
        // pegs end 4 mm (+ the 8 mm cap) in front of the gun: the back-layer carbines' pegs stay 8 mm behind the front layer
        for (k = [0 : 4]) let(y0 = BOARD, face = BOARD - 0.002 - layer(g, k), y1 = face - ROWS[g][1] - 0.004)
            for (q = ROWS[g][2]) peg(COLX[k] + q[0], zc + q[1] - PR, y0, y1);
    }
    P("metal") for (x = [-1.10, 1.10], z = [0.34, 1.16, 1.84]) cb([x - 0.05, 0.164, z], [x + 0.05, 0.2, z + 0.09], 0.01);
    // plinth + accent
    P("suitDark") cb([-W / 2 + 0.01, -D / 2 + LAYER, 0], [W / 2 - 0.01, D / 2, 0.08], 0.024);
    P("accent") fplate(-W / 2 + 0.08, 0.016, W / 2 - 0.08, 0.066, -D / 2, 0.018, 0.008);
    for (s = [-1, 1]) {
        x = s * (W / 2 - 0.017);
        P("paintSteel") cb([x - 0.017 + (s < 0 ? LAYER : 0), -D / 2 + LAYER, 0], [x + 0.017 - (s > 0 ? LAYER : 0), D / 2, H - 0.1], 0.008);
        arm_side(s, s * W / 2, -D / 2, D / 2, H - 0.16, s > 0 ? 2 : 1);
        P("accent") fplate(x - 0.016, 0.14, x + 0.016, H - 0.2, -D / 2, 0.014, 0.004);
        P("metal") for (z = s > 0 ? [0.08, 1.06, 1.92] : [0.08, 0.72, 1.52]) cb([x - 0.017, -D / 2, z], [x + 0.017, -D / 2 + 0.07, z + 0.1], 0.008);
    }
    crest("twin", W, D, 2.09, H, [2.11, 2.19], 0, 0);
}

fx_main();
