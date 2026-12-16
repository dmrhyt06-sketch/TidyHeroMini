// capsule_bed — 2.6 x 1.7 x 1.5. Rounded sleeping pod, open at -Y, roof Z 1.6..1.7,
// mattress top at exactly 0.5; interior kept clear above 0.5 (pillows at X ~ -0.8).
include <../lib/rounded.scad>
part = "all";

// 2D profile in XZ (x, z) with separate top/bottom corner radii
module prof(w, h, rt, rb) hull() {
    for (s = [-1, 1]) {
        translate([s * (w / 2 - rb), rb]) circle(rb, $fn = 24);
        translate([s * (w / 2 - rt), h - rt]) circle(rt, $fn = 48);
    }
}
// extrude a profile along Y from y0 to y1
module alongY(y0, y1) translate([0, y1, 0]) rotate([90, 0, 0]) linear_extrude(y1 - y0) children();

P("lightWood") {
    difference() {
        alongY(-0.75, 0.75) prof(2.6, 1.7, 0.5, 0.08);
        alongY(-0.8, 0.65) translate([0, 0.1]) prof(2.4, 1.5, 0.4, 0.05);
        // soften the front opening edge with a shallow chamfer ring
        translate([0, -0.75, 0]) rotate([90, 0, 0]) linear_extrude(0.03, center = true)
            offset(delta = 0.025) translate([0, 0.1]) prof(2.4, 1.5, 0.4, 0.05);
    }
    translate([0, -0.03, 0.08]) soft(2.42, 1.4, 0.2, 0.04, 0.02);       // bed platform 0.08..0.28
}
P("fabric") translate([0, -0.045, 0.28]) soft(2.36, 1.36, 0.22, 0.08, 0.06); // mattress top 0.5
P("lamp") translate([0.45, 0.35, 1.585]) soft(0.7, 0.07, 0.02, 0.03, 0.008); // reading light strip under roof
