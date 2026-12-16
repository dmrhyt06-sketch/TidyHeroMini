// fx_jar_shelf - 1.2 x 2.05 x 0.4. Specimen wall: five glass shelves in a dark frame; behind every jar a round
// glowing backlight disc (the jars read as silhouettes against light), a light ring on the glass under each
// jar and light lines up the posts. Hero-color side bands and nameplate.
// Item: specimen_jar "Creature Jar" (modeled standing, up to 0.164 x 0.27 x 0.164). itemEuler (0,0,0), anchor bottom = shelf top.
include <fx_lib.scad>
part = "all";

ID = "fx_jar_shelf"; FAMILY = "specimen_jar"; ANCHOR = "bottom"; IE = [0, 0, 0];
IB = [0.165, 0.27, 0.165]; SIZE = [1.2, 2.05, 0.4];
W = 1.2; H = 2.05; D = 0.4;
PX = 0.22; PZ = 0.34; YI = -0.03; PB = 0.09; SD = 0.24;
SZ = [for (k = [0 : 4]) 0.30 + k * PZ];
SLOTS = [for (k = [4 : -1 : 0]) for (i = [0 : 4]) [[(i - 2) * PX, YI, SZ[k]], [0, 0, 0]]];

module item() translate([0, 0, e]) cylinder(r = 0.0825 - e, h = 0.27 - 2 * e, $fn = 24);

module fixture() {
    for (z = SZ) {
        P("glassClear") translate([0, YI + 0.005, z - 0.02]) soft(W - 0.1, SD, 0.02, 0.006, 0.003);
        P("glow") for (i = [0 : 4]) translate([(i - 2) * PX, YI, z]) ring(0.085, 0.093, 0.0025, 20);
        P("suitDark") translate([0, YI + 0.005 - SD / 2 + 0.006, z - 0.026]) cube([W - 0.1, 0.012, 0.012], center = true);
    }
    P("glow") for (s = SLOTS) translate([s[0][0], PB - 0.004, s[0][2] + 0.14]) rotate([-90, 0, 0]) cylinder(r = 0.1, h = 0.004, $fn = 24);
    P("suitDark") {
        boxab([-W / 2 + 0.04, PB, 0.06], [W / 2 - 0.04, PB + 0.04, H - 0.1]);
        boxab([-W / 2 + 0.04, -D / 2, 0], [W / 2 - 0.04, D / 2, 0.06]);
        for (sx = [-1, 1]) translate([sx * (W / 2 - 0.025), -0.025, 0]) soft(0.05, 0.3, H - 0.1, 0.006, 0.003);
    }
    fx_header(W, 0.3, H - 0.1, 0.1, -0.025);
    P("accent") for (sx = [-1, 1]) translate([sx * (W / 2 - 0.025), -0.175 - 0.004, (H - 0.1) / 2]) cube([0.03, 0.008, H - 0.3], center = true);
    P("glow") for (sx = [-1, 1]) translate([sx * (W / 2 - 0.05) - sx * 0.002, -0.03, (H - 0.1) / 2]) cube([0.004, 0.012, H - 0.4], center = true);
}

fx_main();
