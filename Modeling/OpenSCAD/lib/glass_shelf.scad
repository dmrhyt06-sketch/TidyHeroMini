// Futuristic open display cabinet used by all storage shelving: dark metal frame (4 posts, top, plinth,
// back panel), clear glass side panels, glass boards with a light line under each board's front edge.
// Board BOTTOMS are given (boards are 0.03 thick) so the board tops match the game's StorageSurface table.
// Front = -Y, back against the wall (+Y). Parts: suitDark, glassClear, ledWhite.

module glass_unit(W, D, H, boards, plinth = 0.06, post = false, topSolid = true, sides = true) {
    P("suitDark") {
        for (x = [-1, 1], y = [-1, 1]) translate([x * (W / 2 - 0.015), y * (D / 2 - 0.015), 0]) soft(0.03, 0.03, H, 0.004, 0.002);
        if (topSolid) translate([0, 0, H - 0.035]) soft(W, D, 0.035, 0.01, 0.006);
        soft(W - 0.02, D - 0.02, plinth, 0.006, 0.003);                                    // plinth
        translate([0, D / 2 - 0.01, plinth]) wallbox(W - 0.03, H - plinth - 0.03, 0.012, 0.002, 0);   // back panel
        if (post) translate([0, D / 2 - 0.05, plinth]) soft(0.04, 0.06, H - plinth - 0.03, 0.006, 0.002);
        // slim rails under the glass boards (front and back)
        for (z = boards) for (y = [-1, 1]) translate([0, y * (D / 2 - 0.03), z - 0.012]) cube([W - 0.04, 0.012, 0.012], center = true);
    }
    P("glassClear") {
        for (z = boards) translate([0, -0.005, z]) soft(W - 0.05, D - 0.04, 0.03, 0.004, 0.002);
        if (sides) for (x = [-1, 1]) translate([x * (W / 2 - 0.015) - 0.004, -(D - 0.04) / 2, plinth]) cube([0.008, D - 0.04, H - plinth - 0.035]);
        if (!topSolid) translate([0, 0, H - 0.03]) soft(W - 0.02, D - 0.02, 0.03, 0.006, 0.002);
    }
    P("ledWhite") for (z = boards) translate([0, -(D / 2 - 0.035), z - 0.004]) cube([W - 0.08, 0.008, 0.006], center = true);
}
