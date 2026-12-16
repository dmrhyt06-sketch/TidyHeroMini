// hammer_spark — 0.27 x 0.52 x 0.17. Spark's storm hammer, standing head-down on its face.
// Archetype: short-handled thunder hammer with a wrist strap. Own design: octagonal steel head,
// bronze end caps, glowing zig-zag bolt inlays, Spark-yellow grip bands.
include <../lib/rounded.scad>
part = "all";

HL = 0.22;      // head length (X) without caps
HR = 0.085;     // octagon "radius"
CAP = 0.022;    // end cap thickness
HZ = HR * cos(22.5);   // half height of the flat-bottomed octagon
HANDLE = 0.31;

module octo(len, r) rotate([0, 90, 0]) rotate([0, 0, 22.5]) cylinder(r = r, h = len, center = true, $fn = 8);

// Head
P("steel") translate([0, 0, HZ]) octo(HL, HR);
P("gold") for (s = [-1, 1]) translate([s * (HL / 2 + CAP / 2), 0, HZ * 1.03]) octo(CAP, HR * 1.03);
// Zig-zag bolt inlay on both faces
module bolt2d() polygon([[-0.07, 0.012], [-0.02, 0.012], [-0.005, 0.03], [0.03, -0.004], [0.07, -0.004],
                         [0.07, -0.016], [0.02, -0.016], [0.005, -0.034], [-0.03, 0.0], [-0.07, 0.0]]);
P("glowYellow") for (s = [-1, 1]) translate([0, s * (HZ - 0.001), HZ]) rotate([-s * 90, 0, 0])
    linear_extrude(0.006) bolt2d();

// Handle with grip bands, collar and pommel
top = 2 * HZ;
P("leather") translate([0, 0, top]) cylinder(r = 0.021, h = HANDLE - 0.02, $fn = 24);
P("heroSpark") for (z = [0.05 : 0.055 : HANDLE - 0.06]) translate([0, 0, top + z]) cylinder(r = 0.0235, h = 0.018, $fn = 24);
P("gold") {
    translate([0, 0, top - 0.002]) cylinder(r1 = 0.04, r2 = 0.026, h = 0.03, $fn = 24);          // collar
    translate([0, 0, top + HANDLE - 0.03]) cylinder(r1 = 0.024, r2 = 0.03, h = 0.02, $fn = 24);  // pommel
    translate([0, 0, top + HANDLE - 0.01]) sphere(r = 0.03, $fn = 20);
}
// Wrist strap loop hanging off the pommel
P("leather") translate([0.0, 0, top + HANDLE - 0.035]) rotate([0, 70, 0]) scale([1, 0.55, 1])
    rotate_extrude($fn = 24) translate([0.045, 0]) square([0.006, 0.014], center = true);
