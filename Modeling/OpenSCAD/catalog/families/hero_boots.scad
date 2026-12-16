// Family: hero_boots — a single hero boot, standing (toe toward -Y).
// Units: meters. Z up, front = -Y, origin = bottom-center.
include <../../lib/rounded.scad>
part = "all";
v = 0;

// [shaft top height, sole height]
V = [
    [0.33, 0.022],   // 0 tall boot with folded cuff
    [0.13, 0.022],   // 1 ankle boot with straps
    [0.27, 0.026],   // 2 armored boot
    [0.21, 0.034],   // 3 rocket boot (heel nozzle)
    [0.24, 0.022],   // 4 winged boot
    [0.20, 0.05],    // 5 hover boot (glowing platform)
    [0.26, 0.022],   // 6 flame-cuff boot
    [0.16, 0.04],    // 7 chunky tread boot with buckles
];
TOP = V[v][0]; SH = V[v][1];
TY = -0.12; HY = 0.05;     // toe / heel centers
SX = 0.052; SY = 0.058;    // shaft radii

module solePlan(g = 0) hull() { translate([0, TY]) scale([1, 1.15]) circle(0.05 + g, $fn = 24); translate([0, HY]) circle(0.054 + g, $fn = 24); }
module sole() linear_extrude(SH) solePlan(0.003);
module footUpper() translate([0, 0, SH - 0.001]) intersection() {
    hull() {
        translate([0, TY, 0.0]) scale([0.047, 0.055, 0.05]) sphere(1, $fn = 18);
        translate([0, HY - 0.005, 0]) scale([SX, SY, 1]) cylinder(r = 1, h = 0.1, $fn = 22);
    }
    translate([-0.2, -0.3, 0]) cube([0.4, 0.6, 0.3]);
}
module shaft(top = TOP, fl = 1.08) translate([0, HY - 0.005, SH]) linear_extrude(top - SH, scale = fl) scale([SX, SY]) circle(1, $fn = 22);
module cuffBand(z, h, g = 0.004, fl = 1.08) {
    k = 1 + (fl - 1) * (z - SH) / (TOP - SH);
    translate([0, HY - 0.005, z]) linear_extrude(h) difference() {
        scale([SX * k + g, SY * k + g]) circle(1, $fn = 22);
        scale([SX * k - 0.006, SY * k - 0.006]) circle(1, $fn = 22);
    }
}
module boot() difference() {
    union() { footUpper(); shaft(); }
    translate([0, HY - 0.005, TOP - 0.06]) linear_extrude(0.1) scale([SX - 0.002, SY - 0.002]) circle(1, $fn = 22);
}

translate([0, 0.034, 0]) {
    if (v == 0) {
        P("body") boot();
        P("trim") cuffBand(TOP - 0.05, 0.05, 0.006, 1.08);
        P("dark") sole();
    }
    if (v == 1) {
        P("body") boot();
        P("dark") sole();
        P("trim") { cuffBand(0.06, 0.016, 0.004); cuffBand(0.1, 0.016, 0.004); }
        P("steel") for (z = [0.068, 0.108]) translate([SX + 0.004, HY - 0.005, z]) cube([0.008, 0.02, 0.014], center = true);
    }
    if (v == 2) {
        P("body") boot();
        P("dark") sole();
        P("steel") {
            translate([0, TY - 0.004, SH]) intersection() {
                scale([0.052, 0.06, 0.056]) sphere(1, $fn = 18);
                translate([-0.1, -0.1, 0]) cube([0.2, 0.08, 0.1]);
            }
            // shin + knee plates on the front of the shaft
            translate([0, HY - 0.005 - SY - 0.002, 0.1]) rotate([90, 0, 0]) linear_extrude(0.012)
                polygon([[-0.04, 0], [0.04, 0], [0.046, 0.1], [0, 0.125], [-0.046, 0.1]]);
            translate([0, HY - 0.005 - SY - 0.012, TOP - 0.05]) rotate([90, 0, 0]) cylinder(r = 0.032, h = 0.01, $fn = 6);
        }
        P("trim") cuffBand(TOP - 0.02, 0.02, 0.005);
    }
    if (v == 3) {
        P("body") boot();
        P("dark") sole();
        for (s = [-1, 1]) translate([s * (SX + 0.016), HY + 0.005, 0.045]) {
            P("steel") {
                cylinder(r = 0.018, h = 0.07, $fn = 18);
                translate([0, 0, -0.012]) cylinder(r1 = 0.022, r2 = 0.016, h = 0.014, $fn = 18);
                translate([-s * 0.012, 0, 0.035]) cube([0.016, 0.02, 0.03], center = true);
            }
            P("glowGold") translate([0, 0, -0.016]) cylinder(r = 0.016, h = 0.006, $fn = 16);
        }
    }
    if (v == 4) {
        P("body") boot();
        P("dark") sole();
        P("trim") for (s = [-1, 1]) translate([s * (SX + 0.003), HY - 0.02, 0.11]) rotate([90, 0, 90]) scale(1.6)
            linear_extrude(0.01, center = true) polygon([[-0.02, -0.02], [0.02, 0.0], [0.07, 0.05], [0.05, 0.05], [0.07, 0.07], [0.035, 0.06],
                                                        [0.045, 0.08], [0.0, 0.04], [-0.02, 0.0]]);
    }
    if (v == 5) {
        P("body") boot();
        P("dark") translate([0, 0, 0.012]) linear_extrude(SH - 0.012) solePlan(0.005);
        P("glowCyan") linear_extrude(0.014) solePlan(0.009);
        P("trim") cuffBand(TOP - 0.03, 0.012, 0.004);
    }
    if (v == 6) {
        P("body") difference() {
            boot();
            for (a = [0 : 60 : 300]) translate([0, HY - 0.005, TOP]) rotate([0, 0, a]) translate([0.06, 0, 0]) rotate([0, 0, 15]) scale([1.2, 0.7, 1])
                rotate([45, 0, 0]) cube(0.05, center = true);
        }
        P("trim") cuffBand(TOP - 0.075, 0.018, 0.005);
        P("dark") sole();
    }
    if (v == 7) {
        P("body") boot();
        P("dark") sole();
        P("trim") for (i = [0 : 4]) translate([0, TY - 0.03 + i * 0.048, SH / 2 + 0.002]) cube([0.116, 0.014, 0.02], center = true);
        P("gold") for (z = [0.07, 0.12]) {
            cuffBand(z, 0.014, 0.003);
        }
    }
}
