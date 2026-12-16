// rest_pod - 1.5 x 2.75 x 1.5. Upright recovery pod in a cryo-tube style for the heroes: a white and
// steel tube on a round base with a cyan light pill, a tall glass window on the front (-Y), a padded
// backrest tilted slightly back inside, a cyan neon emitter under the top shining down (with a faint
// light cone), a domed top with a light ring, amber accent stripes and cables/pipes down the back.
// Headrest pillow hangs at about Z 1.75 just in front of the backrest (y ~ +0.15).
include <../lib/rounded.scad>
part = "all";

R = 0.66; z0 = 0.34; z1 = 2.42;     // tube radius, tube bottom/top
module tube(r, a, b) translate([0, 0, a]) cylinder(r = r, h = b - a, $fn = 96);

P("white") difference() {
    tube(R, z0, z1);
    tube(R - 0.06, z0 + 0.05, z1 - 0.02);
    window();
}
P("paintSteel") {
    // base drum with grooves, upper collar and domed cap
    difference() { tube(0.74, 0, z0); for (z = [0.1, 0.22]) translate([0, 0, z]) difference() { cylinder(r = 0.75, h = 0.02, $fn = 96); cylinder(r = 0.725, h = 0.02, $fn = 96); } }
    tube(0.7, z1 - 0.04, z1 + 0.1);
    translate([0, 0, z1 + 0.1]) scale([1, 1, 0.32]) difference() { sphere(0.7, $fn = 64); translate([-1, -1, -2]) cube([2, 2, 2]); }
    // window frame ring
    intersection() { difference() { tube(R + 0.025, z0, z1); tube(R - 0.01, z0, z1); } difference() { window(0.05); window(); } }
    // side pipes
    for (s = [-1, 1]) { translate([s * 0.69, 0.18, z0]) cylinder(r = 0.035, h = 2.0, $fn = 16); translate([s * 0.69, 0.18, z0 + 2.0]) sphere(0.045, $fn = 16); }
}
// front window: a rounded slot through the front half of the tube (grow = frame width)
module window(grow = 0) translate([0, -0.4, 1.36]) rotate([90, 0, 0]) linear_extrude(1.0, center = true)
    offset(r = 0.2 + grow, $fn = 32) square([0.78 - 0.4, 1.86 - 0.4], center = true);
P("glassClear") intersection() { difference() { tube(R - 0.02, z0, z1); tube(R - 0.035, z0, z1); } window(); }
P("fabric") translate([0, 0.36, z0 + 0.05]) rotate([-8, 0, 0]) translate([0, 0, 0]) soft(0.62, 0.14, 1.95, 0.08, 0.04);
P("suitDark") translate([0, 0, z0]) cylinder(r = R - 0.06, h = 0.05, $fn = 96);
// Ceiling emitter: a housing fixed under the top cap with a cyan neon ring shining down, and a faint
// cone of light falling to the floor of the pod.
eZ = 2.16;   // emitter underside, just inside the top of the window so the neon ring shows
P("paintSteel") {
    translate([0, 0, eZ]) cylinder(r = 0.34, h = 0.08, $fn = 64);
    translate([0, 0, eZ]) cylinder(r = 0.05, h = z1 - eZ, $fn = 16);      // stem to the top cap
}
P("holoBeam") translate([0, 0, z0 + 0.06]) difference() {
    cylinder(r1 = 0.52, r2 = 0.27, h = eZ - z0 - 0.06, $fn = 64);
    translate([0, 0, -0.01]) cylinder(r1 = 0.5, r2 = 0.25, h = eZ - z0, $fn = 64);
}
P("ledCyan") {
    translate([0, 0, eZ - 0.012]) difference() { cylinder(r = 0.29, h = 0.014, $fn = 64); translate([0, 0, -0.01]) cylinder(r = 0.23, h = 0.05, $fn = 64); }
    translate([0, -0.74, 0.17]) rotate([0, 90, 0]) hull() { translate([0, 0, -0.18]) sphere(0.045, $fn = 16); translate([0, 0, 0.18]) sphere(0.045, $fn = 16); }
    translate([0, 0, z1 - 0.03]) difference() { cylinder(r = 0.5, h = 0.012, $fn = 64); cylinder(r = 0.46, h = 0.03, $fn = 64); }
}
P("paintSpark") for (s = [-1, 1]) rotate(s * 38) translate([0, -R - 0.003, 0.6]) cube([0.03, 0.01, 0.5], center = true);
P("rubber") for (k = [-1, 1]) {
    rod([k * 0.2, 0.62, 2.3], [k * 0.25, 0.85, 1.6], 0.03, 12);
    rod([k * 0.25, 0.85, 1.6], [k * 0.3, 0.8, 0.03], 0.03, 12);
}
