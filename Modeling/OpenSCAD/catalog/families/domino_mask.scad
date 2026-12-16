// Family: domino_mask — hero eye masks, lying flat (gently arched like a worn mask, ends on the table).
// Units: meters. Z up, front = -Y, origin = bottom-center. Mask outline is drawn in XY (+Y = forehead)
// and then bent around a cylinder along Y.
include <../../lib/rounded.scad>
part = "all";
v = 0;

// [bend radius, half width of the outline]
V = [
    [0.13, 0.093],   // 0 domino
    [0.13, 0.096],   // 1 angular, white lenses
    [0.19, 0.136],   // 2 winged
    [0.13, 0.095],   // 3 flame-edged
    [0.13, 0.093],   // 4 wave-edged
    [0.10, 0.086],   // 5 half-face
    [0.14, 0.100],   // 6 visor strip
    [0.13, 0.096],   // 7 leaf-shaped
];
R = V[v][0]; W = V[v][1]; T = 0.006;
zc = -sqrt((R - T) * (R - T) - W * W);

module layer(r0, r1) render() intersection() {
    translate([0, 0, zc]) linear_extrude(0.5) children();
    translate([0, 0, zc]) rotate([90, 0, 0]) difference() {
        cylinder(r = r1, h = 0.3, center = true, $fn = 56);
        cylinder(r = r0, h = 0.31, center = true, $fn = 56);
    }
}
module base() layer(R - T, R) children();
module lens() layer(R - T + 0.0015, R - 0.0015) children();
module top() layer(R - 0.001, R + 0.0035) children();

module ell(x, y, rx, ry, a = 0) translate([x, y]) rotate(a) scale([rx, ry]) circle(1, $fn = 20);
module ovalEyes() for (s = [-1, 1]) ell(s * 0.042, 0.002, 0.022, 0.013, -s * 10);
module eyeRims() difference() { offset(r = 0.006) ovalEyes(); ovalEyes(); }
module noseNotch() ell(0, -0.048, 0.022, 0.03);
module ties() for (s = [-1, 1]) translate([s * (W - 0.012), 0, 0]) scale([s, 1, 1])
    linear_extrude(0.003) polygon([[0, 0.007], [0.035, 0.016], [0.07, 0.004], [0.075, -0.008], [0.05, -0.002], [0.03, 0.005], [0, -0.006]]);

module domino() difference() {
    hull() { ell(-0.045, 0, 0.048, 0.034); ell(0.045, 0, 0.048, 0.034); }
    noseNotch(); ovalEyes();
}
module angEyes() for (s = [-1, 1]) polygon([[s * 0.018, -0.004], [s * 0.068, 0.014], [s * 0.062, -0.01], [s * 0.03, -0.016]]);
module angular() difference() {
    polygon([[-0.096, 0.03], [-0.03, 0.036], [0, 0.016], [0.03, 0.036], [0.096, 0.03], [0.075, -0.02], [0.02, -0.032],
             [0, -0.014], [-0.02, -0.032], [-0.075, -0.02]]);
    angEyes();
}
module wing(s) polygon([[s * 0.06, 0.022], [s * 0.136, 0.07], [s * 0.118, 0.04], [s * 0.136, 0.03], [s * 0.108, 0.008],
                        [s * 0.126, -0.004], [s * 0.08, -0.018]]);
module winged() difference() {
    union() { hull() { ell(-0.04, 0, 0.042, 0.03); ell(0.04, 0, 0.042, 0.03); } wing(-1); wing(1); }
    ell(0, -0.044, 0.02, 0.026);
    for (s = [-1, 1]) ell(s * 0.038, 0.002, 0.02, 0.012, -s * 10);
}
module flame() difference() {
    polygon([[-0.09, -0.005], [-0.06, -0.032], [-0.02, -0.03], [0, -0.014], [0.02, -0.03], [0.06, -0.032], [0.09, -0.005],
             [0.095, 0.045], [0.07, 0.025], [0.055, 0.07], [0.033, 0.03], [0, 0.082], [-0.033, 0.03], [-0.055, 0.07],
             [-0.07, 0.025], [-0.095, 0.045]]);
    ovalEyes();
}
module wave() difference() {
    union() {
        hull() { ell(-0.048, -0.004, 0.045, 0.03); ell(0.048, -0.004, 0.045, 0.03); }
        for (x = [-0.06, -0.02, 0.02, 0.06]) ell(x, 0.026, 0.021, 0.021);
    }
    for (x = [-0.08, -0.04, 0, 0.04, 0.08]) ell(x + 0.008, 0.047, 0.013, 0.013);
    noseNotch(); ovalEyes();
}
module halfEyes() for (s = [-1, 1]) ell(s * 0.034, 0.0, 0.02, 0.011, -s * 12);
module half() difference() {
    hull() { ell(0, 0.03, 0.084, 0.05); for (s = [-1, 1]) ell(s * 0.06, -0.03, 0.026, 0.026); ell(0, -0.062, 0.014, 0.014); }
    halfEyes();
}
module strip() difference() { rr2(0.2, 0.034, 0.016); rr2(0.16, 0.012, 0.006); }
module leaf1(s) translate([s * 0.048, 0]) rotate(s * 14) intersection() {
    translate([0, -0.035]) circle(0.06, $fn = 40); translate([0, 0.035]) circle(0.06, $fn = 40);
}
module leaf() difference() {
    union() { leaf1(-1); leaf1(1); translate([0, 0.004]) square([0.03, 0.022], center = true); }
    for (s = [-1, 1]) ell(s * 0.044, 0.004, 0.019, 0.011, s * 14);
}

if (v == 0) { P("body") base() domino(); P("dark") ties(); }
if (v == 1) { P("body") base() angular(); P("white") lens() angEyes(); }
if (v == 2) {
    P("body") base() winged();
    P("trim") top() for (s = [-1, 1]) offset(delta = -0.009) wing(s);
}
if (v == 3) { P("body") base() flame(); P("trim") top() eyeRims(); }
if (v == 4) {
    P("body") base() wave();
    P("trim") top() eyeRims();
    P("dark") ties();
}
if (v == 5) {
    P("body") base() half();
    P("trim") top() polygon([[-0.05, 0.068], [0, 0.04], [0.05, 0.068], [0.05, 0.054], [0, 0.026], [-0.05, 0.054]]);
}
if (v == 6) {
    P("body") base() strip();
    P("glowCyan") lens() rr2(0.16, 0.012, 0.006);
    P("dark") top() for (s = [-1, 1]) translate([s * 0.088, 0]) square([0.014, 0.038], center = true);
}
if (v == 7) {
    P("body") base() leaf();
    P("trim") top() for (s = [-1, 1]) translate([s * 0.048, 0]) rotate(s * 14) translate([s * 0.034, 0]) square([0.03, 0.005], center = true);
}
