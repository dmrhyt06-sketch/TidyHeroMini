// sign_kit - room name signs, hung on the OUTSIDE of each doorway (hall / neighbour side) so the player reads where a
// door leads before going in. Each sign_<name>.scad includes this and calls one module (see gen_rooms.ps1).
// Same rules as tr_kit / arm_kit: origin bottom center, back at y = 0 (on the wall face), front -Y, 30-degree facets.
// Paint (SignPaint in Unity, per destination room): gold = frame, suitDark = name plate, cream = letters, red = motif.
// Names = the rooms' display names (BuildRooms, the HUD room card). tw = measured Bangers text width at that size.
include <tr_kit.scad>

// motifs, about 0.42 m tall, centered: 0 team hexagon, 1 shield (armory), 2 dumbbell (training), 3 flask (lab), 4 dome (hall)
module m_shield() {
    module sh() polygon([[-0.16, 0.19], [0.16, 0.19], [0.16, 0.03], [0.09, -0.11], [0, -0.21], [-0.09, -0.11], [-0.16, 0.03]]);
    difference() { sh(); offset(delta = -0.04) sh(); }
    translate([0, 0.01]) polygon([[0, 0.08], [0.09, -0.01], [0.09, -0.08], [0, 0.0], [-0.09, -0.08], [-0.09, -0.01]]);
}
module m_dumbbell() {
    square([0.3, 0.05], center = true);
    for (s = [-1, 1]) { translate([s * 0.12, 0]) square([0.07, 0.3], center = true); translate([s * 0.19, 0]) square([0.05, 0.2], center = true); }
}
module m_flask() {
    difference() {
        polygon([[-0.045, 0.2], [0.045, 0.2], [0.045, 0.06], [0.17, -0.17], [0.17, -0.2], [-0.17, -0.2], [-0.17, -0.17], [-0.045, 0.06]]);
        polygon([[-0.012, 0.16], [0.012, 0.16], [0.012, 0.045], [0.12, -0.16], [-0.12, -0.16], [-0.012, 0.045]]);
    }
    polygon([[-0.105, -0.13], [0.105, -0.13], [0.12, -0.16], [-0.12, -0.16]]);
    for (p = [[-0.03, -0.05], [0.04, -0.09]]) translate(p) circle(0.022, $fn = 10);
}
module m_dome() {
    difference() { translate([0, -0.12]) circle(0.22, $fn = 24); translate([0, -0.12]) circle(0.17, $fn = 24); translate([-0.3, -0.42]) square([0.6, 0.3]); }
    for (a = [60, 90, 120]) translate([0, -0.12]) rotate(a) translate([0, -0.02]) square([0.19, 0.03]);
    translate([0, -0.15]) square([0.5, 0.05], center = true);
}
module motif(i) { if (i == 1) m_shield(); else if (i == 2) m_dumbbell(); else if (i == 3) m_flask(); else if (i == 4) m_dome(); else scale(1.1) e_team(); }

module name_board(s, tw, m, h = 0.72, size = 0.36) {
    w = tw + 1.4 * size / 0.36;
    board(w, h, "gold", "suitDark", 0.06);
    P("cream") T(s, size, 0, h / 2, -0.096, 0.03);
    P("red") for (sx = [-1, 1]) fp2(-0.094, 0.028) translate([sx * (w / 2 - 0.36 * size / 0.36 - 0.02), h / 2]) scale(size / 0.36) motif(m);
}

module sign_armory() name_board("ARMOR GALLERY", 2.74, 1);
module sign_training() name_board("TRAINING HALL", 2.32, 2);
module sign_lab() name_board("LABORATORY", 2.13, 3);
// the reception side of the hall arch: one on each pier beside it (the arch reaches the soffit, no room above)
module sign_hall() name_board("GREAT HALL", 1.84 * 0.3 / 0.36, 4, 0.62, 0.3);
// the armory side of the blast door: lower header room (arm_door_trim_6 is 3.1 m tall, the soffit starts at 3.65)
module sign_training_low() name_board("TRAINING HALL", 2.32 * 0.28 / 0.36, 2, 0.5, 0.28);
// closed rooms (under maintenance), a size smaller
module sign_briefing() name_board("COMMAND CENTER", 3.02 * 0.3 / 0.36, 0, 0.62, 0.3);
module sign_lounge() name_board("LOUNGE", 1.29 * 0.3 / 0.36, 0, 0.62, 0.3);
module sign_wc() name_board("RESTROOM", 1.83 * 0.3 / 0.36, 0, 0.62, 0.3);
