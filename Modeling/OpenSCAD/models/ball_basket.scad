// ball_basket — 1.0 x 0.35 x 1.0. Round low basket; inner cushion top flat at 0.35 (ball dia 0.5 centered).
include <../lib/rounded.scad>
part = "all";

P("fabric") {
    softcyl(0.49, 0.28, 0.05, fn = 48);                                  // basket body
    translate([0, 0, 0.29]) torus(0.44, 0.06, 48, 12);                   // rolled rim, top at 0.35
    translate([0, 0, 0.1]) softcyl(0.39, 0.25, 0.04, fn = 40);           // cushion, top at 0.35
    for (a = [0 : 15 : 345])                                              // woven ribs
        translate([0.485 * cos(a), 0.485 * sin(a), 0.04]) cylinder(r = 0.014, h = 0.22, $fn = 8);
}
