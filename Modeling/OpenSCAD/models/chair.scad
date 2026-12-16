// chair — 0.55 x 1.0 x 0.63. Seat at 0.5, back at +Y up to 1.0.
include <../lib/rounded.scad>
part = "all";

P("fabricTeal") {
    translate([0, -0.045, 0.44]) soft(0.55, 0.54, 0.06, 0.06, 0.025);          // seat 0.44..0.5, y -0.315..0.225
    translate([0, 0.27, 0.58]) wallbox(0.55, 0.42, 0.09, 0.07, 0.03);          // back 0.58..1.0, y 0.225..0.315
}
P("metal") {
    translate([0, -0.03, 0.42]) soft(0.48, 0.48, 0.025, 0.03, 0.008);          // seat pan
    for (x = [-0.22, 0.22]) {
        rod([x, -0.25, 0.014], [x, -0.24, 0.43], 0.014, 12);                   // front legs
        rod([x, 0.27, 0.014], [x, 0.2, 0.43], 0.014, 12);                      // rear legs
        rod([x, 0.2, 0.43], [x, 0.27, 0.66], 0.014, 12);                       // back posts
    }
}
