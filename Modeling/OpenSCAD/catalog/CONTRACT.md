# TidyHero item catalog — family contract

TidyHero is a cozy first-person tidy-up game set on the top floor of an ORIGINAL superhero team's
skyscraper HQ (heroes: Ember = fire/orange, Tide = water/blue, Grove = nature/green, Spark = electric/yellow,
plus the whole team). The player picks up loose items and puts them on shelves, in drawers, on racks.
The demo needs ~750 distinct items. They come from ~40 parametric OpenSCAD *families*; each family has
~6–8 *geometry variants*; a generator multiplies those by colors/owners.

Reference example: `families/mug.scad` + `families/mug.json`. Copy its structure exactly.

## Files per family
- `families/<family>.scad` — starts with `include <../../lib/rounded.scad>`, then `part = "all";` and `v = 0;`
  (the exporter overrides both after including the file). Variant data lives in a table `V = [...]` indexed by `v`.
- `families/<family>.json` — UTF-8:
  `{ "family", "category" (Turkish, singular), "rooms": [...], "heroGear": bool, "variants": [ { "v", "name", "parts": [...] } ] }`
  - `name`: short Turkish noun phrase **without color words** (the generator prefixes a color, e.g. "Kırmızı " + name).
    For heroGear families the item is shown with its owner hero, so no hero name in `name` either.
  - `parts`: exactly the parts that are NON-EMPTY for that variant (an empty part fails the export).
  - `rooms` (pick 1–3 where the item would be tidied away): reception, hall, armory, training, briefing, costume, lounge, wc.

## Geometry rules
- Meters, real-world sizes. Z up, front = -Y, **origin = bottom-center** of the bounding box (x/y centered on 0, lowest point at z = 0).
- Resting pose = how it sits on a shelf/in a drawer (stable: lies flat or stands on its base).
- Size range: about 0.03 m to 1.2 m on the longest side; most items 0.08–0.5 m. Long items (staffs, swords) lie flat along X.
- Triangle budget: **≤ 1500 triangles per variant (all parts)**, aim for 300–900. Use `$fn` 12–32. Avoid minkowski; hull() of a few primitives is fine.
  Helpers in `lib/rounded.scad`: soft, softtop, softcyl, softshape, wallbox, rod, xrod, yrod, torus, rr2.
- Chunky, readable, toy-like cozy style (think Animal Crossing / Unpacking props). Small details must still be ≥ 5 mm.

## Parts (materials)
Wrap geometry in `P("<part>") { ... }`. Allowed parts:
- `body` — main color, **recolored per item** (any color, or the owner hero's color). Every variant must have `body`.
- `trim` — secondary color, also recolored per item (white/cream/black/gold-ish accents).
- fixed materials: `metal`, `steel`, `gold`, `dark`, `white`, `leather`, `wood`, `lightWood`, `fabric`, `glass` (light blue),
  `paper`, `rubber`, `cream`, `plant`, `pot`, `screen` (glowing blue), `glowCyan`, `glowYellow`, `glowGold`, `glowGreen`, `glowRed`,
  `gemRed`, `gemBlue`, `gemGreen`, `gemYellow`.
Keep to ≤ 4 parts per variant.

## Hero gear families (heroGear: true)
Items should make players think "ah, that's like <famous hero>'s gear" through the **archetype and silhouette**
(round throwing shield, storm hammer, trident, jeweled gauntlet, power ring, claw glove, visor, utility belt…),
but must NOT copy any real character's design: no stars on round shields, no red-white-blue shield, no exact
Mjolnir/Infinity Gauntlet/bat/spider/lantern shapes or logos, no real names. Use our own emblems
(flame, wave, leaf, lightning bolt, team chevron/hexagon, sun, gear) and our own proportions/details.
`body` gets the owner hero's color.

## Tools
- Export + report: `powershell -ExecutionPolicy Bypass -File "Modeling\OpenSCAD\catalog\export_catalog.ps1" -Family <family> -Force`
  (prints per-variant size, triangle count and CHK flags: tris over budget, below z=0, floating, off-center — fix all CHK lines).
- Visual check: same command with `-Preview` (no -Force needed) writes `catalog\previews\<family>.png` — open it with the Read tool and look at it.
- OpenSCAD: `C:\Program Files\OpenSCAD (Nightly)\openscad.com`. Shell is Windows PowerShell 5.1 (no `&&`).
- Write .scad/.json with UTF-8 (the Write tool is fine). Do not edit `lib/rounded.scad`, the exporter, or other people's families.
