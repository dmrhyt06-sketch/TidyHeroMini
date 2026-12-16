// fx_arm_sword_rack v2 - the SWORD rack of the polearm family (Ember / Spark / Team), round 29 (owner: "like the hammer
// hangers, hanging downward from the handle"). In the hammer rack's language: thick square rails between the posts, one
// fork per sword, hero-colour strips on the back wall, plates and a red pipe, the status LED and the stepped crest.
// Every sword hangs blade-down by its cross-guard on a two-pronged fork (prongs straddle the blade, an upturned lip at the
// front of each prong); front row hooks 1.62 m, back row 1.74 m so the back hilts show above the front ones.
// Slots: anchor "top", itemEuler [0, 0, -90] (blade down), slot height = hook top + the kind's pommel-end-to-guard distance
// (fixtures.json). Prong centres +-0.066 m from the slot, +-0.079 m for the greatsword band (clear of its pistons).
include <arm_lib.scad>
part = "all";

ID = "fx_arm_sword_rack"; FAMILY = "polearm"; ANCHOR = "top"; IE = [0, 0, -90];
IB = [0.17, 1.22, 0.08]; SIZE = [2.4, 2.3, 0.62];
W = 2.4; D = 0.62; H = 2.3;
PX = 0.175; YF = -0.13; YB = 0.14; ZB = 0.33;
HF = 1.62; HB = 1.74;                  // hook tops (front / back row)
function yaw(x) = x < -0.01 ? 75 : x > 0.01 ? -75 : 90;
function prong(x) = abs(x) < 0.2 ? 0.079 : 0.066;   // greatsword band in the middle
SLOTS = concat([for (i = [0 : 12]) let(x = (i - 6) * PX) [[x, YF, HF], [0, yaw(x), 0]]],
               [for (i = [0 : 11]) let(x = (i - 5.5) * PX) [[x, YB, HB], [0, yaw(x), 0]]]);

module item() translate([0, 0, -0.6]) cube([0.11 - 2 * e, 0.03 - 2 * e, 1.2 - 2 * e], center = true);

// one fork: two prongs from the rail behind the slot to an upturned lip in front of it
module fork(x, y, top) {
    p = prong(x);
    for (s = [-1, 1]) {
        P("metal") {
            boxab([x + s * p - 0.007, y - 0.066, top - 0.024], [x + s * p + 0.007, y + 0.070, top]);
            boxab([x + s * p - 0.007, y - 0.078, top - 0.024], [x + s * p + 0.007, y - 0.066, top + 0.016]);
        }
        P("rubber") boxab([x + s * p - 0.0078, y - 0.060, top - 0.004], [x + s * p + 0.0078, y + 0.050, top + 0.0012]);
    }
}

module fixture() {
    IW = W - 0.2;
    arm_plinth(IW, D, 0.25, 0, true);
    P("suitDark") cb([-IW / 2, 0.0, 0.23], [IW / 2, D / 2, ZB], 0.03);
    P("accent") fplate(-IW / 2 + 0.05, ZB - 0.07, IW / 2 - 0.05, ZB - 0.014, -0.004, 0.016, 0.006);

    // rails (between the side posts) and forks
    P("suitDark") {
        cb([-1.15, YF + 0.068, HF - 0.074], [1.15, YF + 0.116, HF - 0.012], 0.012);
        cb([-1.15, YB + 0.068, HB - 0.074], [1.15, YB + 0.116, HB - 0.012], 0.012);
    }
    for (s = SLOTS) fork(s[0][0], s[0][1], s[0][2]);
    // hero-colour strips on the back wall above each hook level (painted trim)
    P("glow") for (z = [HF + 0.30, 0.60]) cb([-1.04, D / 2 - 0.038, z - 0.025], [1.04, D / 2 - 0.0295, z], 0);

    // back wall: light panels between mid ribs, plates, feed pipe with clamps
    P("paintSteel") cb([-1.09, D / 2 - 0.03, ZB], [1.09, D / 2, H - 0.14], 0.006);
    P("suitDark") for (x = [-0.76, 0, 0.76]) cb([x - 0.05, D / 2 - 0.04, ZB], [x + 0.05, D / 2, H - 0.14], 0.016);
    P("metal") for (x = [-0.38, 0.38], z = [0.48, 1.30]) fplate(x - 0.07, z, x + 0.07, z + 0.09, D / 2 - 0.036, 0.012, 0.006);
    P("red") cable([[-0.92, 0.268, ZB], [-0.92, 0.268, 0.94], [-0.74, 0.268, 1.0]], 0.026);
    P("metal") clamp([-0.92, 0.27, 0.62], 0.08, 0.08, 0.05);

    for (s = [-1, 1]) {
        post(s * 1.145, 0.055, -D / 2, D / 2, 1.44, 0, [0.3, 1.02], s);
        post(s * 1.174, 0.026, -D / 2, D / 2, H - 0.1, 1.40, [], s);
        P("paintSteel") hull() {
            cb([s * 1.145 - 0.055 + (s < 0 ? LAYER : 0), -D / 2 + LAYER, 1.40], [s * 1.145 + 0.055 - (s > 0 ? LAYER : 0), D / 2, 1.42], 0);
            cb([s * 1.174 - 0.026 + (s < 0 ? LAYER : 0), -D / 2 + LAYER, 1.40], [s * 1.174 + 0.026 - (s > 0 ? LAYER : 0), D / 2, 1.52], 0);
        }
        arm_side(s, s * W / 2, -D / 2, D / 2, H - 0.18, s > 0 ? 1 : 3);
    }
    status(-1.145, 0.86, -D / 2 - 0.0 + 0.004, 0.04);
    crest("step", W, D, 2.14, H, [2.16, 2.27], 0, -0.98);
}

fx_main();
