// Shared helpers for TidyHero furniture. Units: meters. Z up, front = -Y.
// All "soft" shapes have EXACT flat tops/bottoms and exact outer extents
// (edge rounding is approximated by a hull of inset layers).

$fn = 24;

// Part selector: each model sets `part`; wrappers override it after include.
module P(n) {
    cols = [["wood",[0.55,0.36,0.22]],["lightWood",[0.80,0.64,0.45]],["fabric",[0.93,0.89,0.80]],
            ["fabricTeal",[0.20,0.52,0.52]],["metal",[0.72,0.73,0.75]],["rod",[0.72,0.73,0.75]],["dark",[0.20,0.20,0.22]],
            ["white",[0.97,0.97,0.96]],["plant",[0.35,0.62,0.28]],["pot",[0.78,0.42,0.28]],
            ["rug",[0.90,0.52,0.25]],["screen",[0.35,0.65,1.0]],["lamp",[1.0,0.88,0.6]],
            ["mirror",[0.80,0.88,0.92]],["accentWall",[0.45,0.30,0.20]],
            // hero gear
            ["gold",[0.86,0.66,0.30]],["steel",[0.66,0.70,0.74]],["leather",[0.42,0.27,0.17]],
            ["cream",[0.95,0.90,0.80]],["gemRed",[0.90,0.20,0.20]],["gemBlue",[0.20,0.45,0.95]],
            ["gemGreen",[0.25,0.85,0.40]],["gemYellow",[1.0,0.85,0.20]],["glowCyan",[0.55,0.95,1.0]],
            ["glowYellow",[1.0,0.92,0.45]],["glowGold",[1.0,0.80,0.40]],["heroEmber",[0.95,0.47,0.27]],
            ["heroTide",[0.27,0.60,0.86]],["heroGrove",[0.42,0.74,0.36]],["heroSpark",[0.98,0.80,0.26]],
            // catalog items: recolored per item in Unity (preview colors only)
            ["body",[0.85,0.45,0.35]],["trim",[0.95,0.92,0.85]],["glass",[0.70,0.85,0.95]],["paper",[0.97,0.95,0.90]],
            ["rubber",[0.15,0.15,0.16]],["glowGreen",[0.5,1.0,0.6]],["glowRed",[1.0,0.45,0.4]],
            // bodyGlow: emissive in the owner color (crystals); stoneGrey: cool item stone that lets them pop
            ["bodyGlow",[0.95,0.55,0.45]],["stoneGrey",[0.58,0.56,0.66]],
            // lab category colour: Bio mint-teal (fixed part, matte)
            ["bioMint",[0.39,0.75,0.65]],
            // lab category colour: Hazard yellow (stripes, warning plates; fixed part, matte)
            ["hazardYellow",[0.88,0.70,0.24]],
            // armor gallery: suit paints, dark undersuit, display glass, workshop red
            ["paintEmber",[0.85,0.28,0.16]],["paintTide",[0.18,0.45,0.78]],["paintGrove",[0.30,0.58,0.30]],
            ["paintSpark",[0.96,0.76,0.18]],["paintTeam",[0.16,0.20,0.38]],["paintSteel",[0.70,0.72,0.76]],
            ["suitDark",[0.13,0.13,0.16]],["glassClear",[0.80,0.92,1.0]],["red",[0.72,0.12,0.12]],
            ["ledCyan",[0.55,0.95,1.0]],
            // hero-tower interior: travertine, dark rock, white and warm light lines
            ["stoneLight",[0.76,0.72,0.66]],["stoneDark",[0.30,0.29,0.29]],["ledWhite",[0.92,0.96,1.0]],
            ["ledWarm",[1.0,0.75,0.45]],["soffit",[0.80,0.78,0.74]],["holoBeam",[0.55,0.95,1.0]],
            // display fixtures: owner hero color band (recolored per fixture) and the "set complete" light
            ["accent",[0.95,0.47,0.27]],["glow",[1.0,0.78,0.55]]];
    idx = search([n], cols)[0];
    if (part == n || part == "all") color(cols[idx][1]) children();
}

// 2D rounded rectangle centered on origin
module rr2(w, d, rc = 0.02) {
    r = max(0.0001, min(rc, w / 2 - 0.0001, d / 2 - 0.0001));
    offset(r = r) square([w - 2 * r, d - 2 * r], center = true);
}

// Rounded slab: plan w x d (centered), z 0..h, plan corner radius rc, edge radius re.
module soft(w, d, h, rc = 0.03, re = 0.015, steps = 3) {
    e = max(0, min(re, h / 2 - 0.0001, w / 2 - 0.0002, d / 2 - 0.0002));
    c = max(rc, e + 0.0002);
    if (e <= 0.0001) linear_extrude(h) rr2(w, d, c);
    else hull() for (i = [0 : steps]) {
        a = 90 * i / steps;
        ins = e * (1 - cos(a));
        dz  = e * (1 - sin(a));
        translate([0, 0, dz]) linear_extrude(h - 2 * dz) rr2(w - 2 * ins, d - 2 * ins, c - ins);
    }
}

// Same as soft() but only the top edge is rounded (sharp bottom on the floor).
module softtop(w, d, h, rc = 0.03, re = 0.015, steps = 3) {
    e = max(0, min(re, h - 0.0001, w / 2 - 0.0002, d / 2 - 0.0002));
    c = max(rc, e + 0.0002);
    hull() for (i = [0 : steps]) {
        a = 90 * i / steps;
        ins = e * (1 - cos(a));
        dz  = e * (1 - sin(a));
        linear_extrude(h - dz) rr2(w - 2 * ins, d - 2 * ins, c - ins);
    }
}

// Rounded cylinder: radius r, z 0..h, edge radius re (exact extents)
module softcyl(r, h, re = 0.02, steps = 3, fn = 40) {
    e = max(0, min(re, h / 2 - 0.0001, r - 0.0002));
    if (e <= 0.0001) cylinder(r = r, h = h, $fn = fn);
    else hull() for (i = [0 : steps]) {
        a = 90 * i / steps;
        dz = e * (1 - sin(a));
        translate([0, 0, dz]) cylinder(r = r - e * (1 - cos(a)), h = h - 2 * dz, $fn = fn);
    }
}

// Convex 2D children extruded to height h with rounded top/bottom edges.
module softshape(h, re = 0.015, steps = 3) {
    hull() for (i = [0 : steps]) {
        a = 90 * i / steps;
        ins = re * (1 - cos(a));
        dz  = re * (1 - sin(a));
        translate([0, 0, dz]) linear_extrude(h - 2 * dz) offset(delta = -ins) children();
    }
}

// Upright panel in the XZ plane: width w (X, centered), height ht (Z 0..ht),
// thickness t (Y, centered on y = 0). Front face at y = -t/2.
module wallbox(w, ht, t, rc = 0.03, re = 0.01) {
    translate([0, t / 2, ht / 2]) rotate([90, 0, 0]) soft(w, ht, t, rc, re);
}

// Rod between two points
module rod(a, b, r = 0.015, fn = 16) {
    hull() { translate(a) sphere(r, $fn = fn); translate(b) sphere(r, $fn = fn); }
}

// Straight cylinder rod along X centered at origin
module xrod(len, r, fn = 24) { rotate([0, 90, 0]) cylinder(r = r, h = len, center = true, $fn = fn); }
module yrod(len, r, fn = 24) { rotate([90, 0, 0]) cylinder(r = r, h = len, center = true, $fn = fn); }

// Torus in the XY plane
module torus(R, r, fn = 32, fn2 = 12) {
    rotate_extrude($fn = fn) translate([R, 0]) circle(r, $fn = fn2);
}
