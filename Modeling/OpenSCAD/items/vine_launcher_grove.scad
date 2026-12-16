// vine_launcher_grove — 0.12 x 0.08 x 0.12. Grove's wrist vine launcher, standing on its cuff.
// Archetype: wrist line-shooter. Own design: green bracer, a seed-pod nozzle on top,
// three glowing seed cartridges and a leather strap.
include <../lib/rounded.scad>
part = "all";

RI = 0.036; RO = 0.044; H = 0.065;

P("heroGrove") difference() {
    cylinder(r = RO, h = H, $fn = 48);
    translate([0, 0, -0.01]) cylinder(r = RI, h = H + 0.02, $fn = 48);
}
P("leather") for (z = [0.008, H - 0.018]) translate([0, 0, z]) difference() {
    cylinder(r = RO + 0.003, h = 0.01, $fn = 48);
    translate([0, 0, -0.01]) cylinder(r = RO - 0.002, h = 0.03, $fn = 48);
}
// Launcher body on the back of the wrist (-Y side = top of the forearm when worn)
P("steel") {
    translate([0, -RO - 0.008, H / 2]) hull() {
        cube([0.04, 0.02, 0.05], center = true);
        translate([0, -0.006, 0]) cube([0.03, 0.02, 0.04], center = true);
    }
    // nozzle pointing toward the hand (+Z)
    translate([0, -RO - 0.012, H / 2]) cylinder(r1 = 0.009, r2 = 0.006, h = 0.04, $fn = 16);
}
P("gemGreen") for (a = [-38, 0, 38]) rotate([0, 0, a]) translate([0, -RO - 0.004, 0.016])
    rotate([90, 0, 0]) cylinder(r = 0.007, h = 0.024, center = true, $fn = 14);
