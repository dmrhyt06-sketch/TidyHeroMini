// dog_bed — 1.20 x 0.235 x 1.44. Freckles' bed (reception), long axis front-to-back: he lies along it looking out over
// the dip (his lying pose is ~0.52 x 0.94 m incl. tail and cape; the 0.88 x 1.12 cushion leaves room and lets him turn
// on it about his middle, feet inside the bolster). Keep FrecklesBed.OuterHalf* / InnerHalf* in step with W, D and RIM. A low walnut base, a teal bolster ring (his cape colour)
// with a dipped front so he can step in, a cream cushion (the cape lining) and a gold Team plaque (hexagon + upward
// chevron) on the front of the bolster. Our own design. Origin bottom-centre, front = -Y.
include <../lib/rounded.scad>
part = "all";

W = 1.20;  D = 1.44;     // outer plan
BASE = 0.035;            // walnut base
RIM = 0.16;             // bolster width
RIM_H = 0.20;            // bolster height above the base (sides / back)
DIP_H = 0.085;           // bolster height at the front dip
PAD_H = 0.045;           // cushion above the base

// Bolster ring = rounded slab minus its inside, with a dip cut in the front.
module bolster()
{
    difference()
    {
        translate([0, 0, BASE]) soft(W, D, RIM_H, 0.28, 0.07);
        translate([0, 0, BASE - 0.01]) linear_extrude(RIM_H + 0.05) rr2(W - 2 * RIM, D - 2 * RIM, 0.22);
        // the front dip: a soft-edged notch (12-sided, never 45 deg facets)
        translate([0, -D / 2, BASE + DIP_H + 0.26]) rotate([90, 0, 0]) cylinder(r = 0.26, h = 0.5, center = true, $fn = 24);
        translate([0, -D / 2, BASE + DIP_H + 0.3]) cube([0.52, 0.5, 0.6], center = true);
    }
}

P("wood") softtop(W - 0.04, D - 0.04, BASE, 0.32, 0.012);

P("fabricTeal") bolster();

P("cream") translate([0, 0, BASE]) soft(W - 2 * RIM + 0.04, D - 2 * RIM + 0.04, PAD_H, 0.24, 0.02);

// Gold plaque on the front of the bolster, beside the dip: hexagon with an upward chevron cut out.
P("gold")
    translate([0.43, -D / 2 + 0.002, BASE + 0.085])
        rotate([90, 0, 0])
            linear_extrude(0.012)
                difference()
                {
                    circle(r = 0.055, $fn = 6);
                    polygon([[-0.034, -0.016], [0, 0.018], [0.034, -0.016], [0.034, -0.002], [0, 0.032], [-0.034, -0.002]]);
                }
