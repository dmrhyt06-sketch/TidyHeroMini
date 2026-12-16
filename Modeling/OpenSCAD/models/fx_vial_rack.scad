// fx_vial_rack - 1.45 x 1.75 x 0.42. Backlit serum rack: five glass shelves in front of one tall glowing backlight
// panel (the whole wall lights up when the set is complete), each slot a recessed light ring in the glass with
// a steel test-tube clip bar in front of each shelf; hero-color frame and nameplate.
// Item: serum_vial "Bubbling Flask" (modeled standing, up to 0.11 x 0.207 x 0.11). itemEuler (0,0,0), anchor bottom = shelf top.
include <fx_lib.scad>
part = "all";

ID = "fx_vial_rack"; FAMILY = "serum_vial"; ANCHOR = "bottom"; IE = [0, 0, 0];
IB = [0.11, 0.207, 0.11]; SIZE = [1.45, 1.75, 0.42];
W = 1.45; H = 1.75; D = 0.42;
PX = 0.265; PZ = 0.25; YI = -0.04; SD = 0.25; PB = 0.1;          // pitch, item Y, shelf depth, backlight face
SZ = [for (k = [0 : 4]) 0.40 + k * PZ];
SLOTS = [for (k = [4 : -1 : 0]) for (i = [0 : 4]) [[(i - 2) * PX, YI, SZ[k]], [0, 0, 0]]];

module item() translate([0, 0, e]) cylinder(r = 0.055 - e, h = 0.207 - 2 * e, $fn = 24);

module fixture() {
    for (z = SZ) {
        P("glassClear") difference() {
            translate([0, YI, z - 0.02]) soft(W - 0.12, SD, 0.02, 0.006, 0.003);
            for (i = [0 : 4]) translate([(i - 2) * PX, YI, z - 0.004]) ring(0.05, 0.06, 0.01, 16);
        }
        P("glow") for (i = [0 : 4]) translate([(i - 2) * PX, YI, z - 0.0035]) ring(0.0505, 0.0595, 0.0025, 16);
        P("metal") translate([0, YI - SD / 2 + 0.006, z + 0.03]) xrod(W - 0.12, 0.006, 10);           // front clip bar
        P("metal") for (sx = [-1, 1]) translate([sx * (W / 2 - 0.06 - 0.006), YI - SD / 2 + 0.006, z - 0.01]) cylinder(r = 0.006, h = 0.04, $fn = 10);
    }
    P("glow") translate([0, PB, 0.3]) rotate([90, 0, 0]) translate([0, 0, -0.006]) linear_extrude(0.006) translate([0, (H - 0.5) / 2]) rr2(W - 0.14, H - 0.5, 0.04);
    P("suitDark") {
        boxab([-W / 2 + 0.04, PB, 0.06], [W / 2 - 0.04, PB + 0.04, H - 0.1]);                       // back
        boxab([-W / 2 + 0.04, -D / 2, 0], [W / 2 - 0.04, D / 2, 0.06]);                              // base
        for (sx = [-1, 1]) translate([sx * (W / 2 - 0.03), -0.04, 0]) soft(0.06, 0.32, H - 0.1, 0.008, 0.004);
    }
    fx_header(W, 0.3, H - 0.1, 0.1, -0.03);
    P("accent") for (sx = [-1, 1]) translate([sx * (W / 2 - 0.03), -0.2 - 0.004, (H - 0.1) / 2]) cube([0.04, 0.008, H - 0.3], center = true);
}

fx_main();
