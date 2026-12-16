// sky_bastion_fan - lift fan inside one of the sky_bastion's six hexagonal lift pods (duct bore r 6.5 after the liner).
// One 9-blade stage near the bottom mouth (world z -8.5: under the cyan glow band at -7.4..-6.4, over the stator at
// -11), seen from below against the lit band; from above it turns under the static intake grille. Light steel blades
// on a dark plum hub with a spinner cone; spins about Z (WorldEventDirector: CityAudio.SkyBaseFanDegPerSec).
// Origin = the fan anchor (z -3 on the hull), on the shaft. Extents: X/Y -6..6, Z -7.4..-1.5.
include <../lib/rounded.scad>
part = "all";
FAN_STANDALONE = true;   // preview wrappers set it false and call fan_geom() at each anchor
if (FAN_STANDALONE) fan_geom();

module fan_geom() {
    Z = -5.5; R = 6.0; N = 9;
    P("dark") {
        translate([0, 0, Z - 0.7]) cylinder(r = 1.5, h = 1.4, $fn = 12);
        translate([0, 0, Z - 0.7]) mirror([0, 0, 1]) cylinder(r1 = 1.5, r2 = 0.35, h = 1.2, $fn = 12);   // spinner
        translate([0, 0, Z + 0.69]) cylinder(r = 0.45, h = 3.3, $fn = 6);                                 // shaft up to the grille
    }
    P("metal") for (i = [0 : N - 1]) rotate([0, 0, i * 360 / N])
        translate([(R + 1.3) / 2, 0, Z]) rotate([26, 0, 0]) cube([R - 1.3, 2.1, 0.3], center = true);
}
