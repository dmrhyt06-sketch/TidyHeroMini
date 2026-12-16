// weight_stand — 0.7 x 0.9 x 0.6. Top at 0.9 flat for a dia 0.42 disc centered (no peg).
include <../lib/rounded.scad>
part = "all";

P("dark") {
    soft(0.7, 0.6, 0.06, 0.06, 0.02);                                    // base
    translate([0, 0, 0.85]) soft(0.5, 0.5, 0.05, 0.08, 0.015);           // top plate 0.85..0.9
}
P("metal") {
    translate([0, 0, 0.05]) soft(0.12, 0.12, 0.81, 0.03, 0.01);          // column
    for (s = [-1, 1]) translate([s * 0.22, 0, 0.06]) rod([0, 0, 0], [-s * 0.15, 0, 0.3], 0.015, 10); // braces
}
