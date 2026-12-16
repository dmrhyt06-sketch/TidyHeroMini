// suitpart_team_helmet - one piece of the team gallery suit, in assembled suit coordinates (TidyHero re-centers it).
include <../lib/rounded.scad>
include <../lib/hero_suit.scad>
part = "all";

hero_suit("team", "paintTeam", "gold", "glowCyan", "helmet");
