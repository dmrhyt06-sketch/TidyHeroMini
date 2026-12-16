// fx_disc_rack - 1.35 x 1.9 x 0.4. Hazmat store: five flat steel-plum shelves on a back panel, the canisters
// standing upright, biggest row at the bottom (gas cylinders) up to the mini canisters on top; each shelf has a raised
// front lip (nothing rolls off) with a painted trim line and a trim dash under every slot. Hero-color frame + nameplate.
// Item: data_disc "Hazmat Canister" (modeled standing in its red carry cage, up to 0.194 x 0.265 x 0.122). itemEuler (0,0,0),
// anchor bottom = shelf top. Shelf heights follow the row heights (0.265 / 0.244 / 0.192 / 0.163 / 0.133 m items).
include <fx_lib.scad>
part = "all";

ID = "fx_disc_rack"; FAMILY = "data_disc"; ANCHOR = "bottom"; IE = [0, 0, 0];
IB = [0.194, 0.265, 0.122]; SIZE = [1.35, 1.9, 0.4];
W = 1.35; H = 1.9; D = 0.4;
PX = 0.245; YI = -0.068; PB = 0.035; SF = -0.17; ST = 0.03;   // pitch, item centre Y, back panel face, shelf front, shelf thickness
LZ = [0.30, 0.62, 0.93, 1.20, 1.45];                           // shelf tops, bottom (g0) to top (g4)
SLOTS = [for (k = [4 : -1 : 0]) for (i = [0 : 4]) [[(i - 2) * PX, YI, LZ[k]], [0, 0, 0]]];

module item() translate([0, 0, e]) linear_extrude(0.265 - 2 * e) square([0.194 - 2 * e, 0.122 - 2 * e], center = true);

module fixture() {
    for (z = LZ) {
        P("suitDark") {
            boxab([-W / 2 + 0.05, SF, z - ST], [W / 2 - 0.05, PB + 0.005, z]);                                  // shelf
            boxab([-W / 2 + 0.05, SF, z], [W / 2 - 0.05, SF + 0.012, z + 0.014]);                               // front lip
        }
        P("glow") {
            translate([0, SF - 0.003, z - ST / 2]) cube([W - 0.12, 0.006, 0.010], center = true);              // nose line
            for (i = [0 : 4]) translate([(i - 2) * PX, SF + 0.006, z + 0.014 + 0.0015]) cube([0.10, 0.008, 0.003], center = true);   // slot dash on the lip
        }
    }
    P("suitDark") {
        boxab([-W / 2 + 0.04, PB, 0.06], [W / 2 - 0.04, PB + 0.04, H - 0.1]);
        boxab([-W / 2 + 0.04, -D / 2, 0], [W / 2 - 0.04, D / 2, 0.06]);
        for (sx = [-1, 1]) translate([sx * (W / 2 - 0.025), -0.025, 0]) soft(0.05, 0.25, H - 0.1, 0.006, 0.003);
    }
    fx_header(W, 0.25, H - 0.1, 0.1, -0.025);
    P("accent") for (sx = [-1, 1]) translate([sx * (W / 2 - 0.025), -0.15 - 0.004, (H - 0.1) / 2]) cube([0.03, 0.008, H - 0.3], center = true);
}

fx_main();
