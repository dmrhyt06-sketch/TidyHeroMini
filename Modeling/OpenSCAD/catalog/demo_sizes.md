# Demo item sizes (catalog package) — FINAL

The 20 demo families and their 5 demo variants (same order as `demo.json`), measured from the exported
STLs in `Assets/_TidyHero/Models/Catalog/`. Sizes are W x H x D in meters as modeled resting on the
ground (W = Unity x, H = Unity y, D = Unity z; origin bottom-center). **Max** = per-axis maximum over the
5 demo variants: design the fixture slots for it.

| # | family | room | demo variants (v: W x H x D) | Max W x H x D | resting pose |
|---|---|---|---|---|---|
| 1 | round_shield | armory | 0: .742x.076x.742, 1: .720x.066x.702, 2: .608x.091x.608, 3: .770x.071x.770, 4: .710x.076x.710 | **.770 x .091 x .770** | lies flat, face up |
| 2 | polearm (spears: Tide, Grove / swords "blade": Ember, Spark, Team) | armory | spears 6: 1.650 halberd, 1: 1.600, 2: 1.550 glaive, 0: 1.500 trident, 7: 1.450; swords 6: 1.220, 1: 1.155, 0: 1.124, 2: 1.067, 7: 0.981 | **1.650 x .080 x .168** | lies flat along X (racks: stands on butt / pommel) |
| 3 | war_hammer | armory | 7: .190x.472x.272, 6: .240x.479x.160, 0: .264x.481x.144, 1: .200x.520x.144, 3: .277x.546x.192 | **.280 x .549 x .272** | stands upright on its head, handle up |
| 4 | throwing_blade | armory | 1: .193x.018x.076, 2: .205x.018x.085, 5: .174x.018x.164, 3: .142x.018x.190, 0: .268x.018x.102 | **.268 x .018 x .190** | lies flat |
| 5 | power_gauntlet | armory | 1: .139x.207x.130, 7: .152x.232x.119, 0: .144x.262x.083, 3: .144x.274x.118, 5: .145x.289x.119 | **.152 x .289 x .130** | stands on the cuff, fingers up |
| 6 | energy_bow (bows: Tide, Grove / blasters "blaster": Ember, Spark, Team) | armory | bows 5: .902x.040x.336, 4: .946x.040x.276, 3: .986x.050x.245, 0: 1.026x.040x.176, 1: 1.144x.040x.209; blasters (v2) 1: .629x.060x.241, 0: .420x.050x.216, 3: .347x.070x.226, 4: .293x.039x.233, 5: .210x.064x.130 | **1.144 x .070 x .336** | lies flat, limbs / barrel along X (gun rack: on its side on pegs) |
| 7 | wrist_launcher | armory | 7: .088x.082x.121, 4: .090x.084x.104, 0: .093x.090x.121, 5: .088x.093x.116, 1: .101x.120x.113 | **.101 x .120 x .121** | stands on the cuff opening (axis vertical) |
| 8 | dumbbell | training | 0: .307x.095x.110, 1: .334x.110x.127, 2: .362x.126x.145, 3: .389x.141x.162, 4: .416x.156x.180 | **.416 x .156 x .180** | lies along X on a flat face of the hex heads |
| 9 | kettlebell | training | 0: .154x.204x.130, 1: .179x.238x.151, 2: .205x.272x.171, 3: .230x.306x.192, 4: .256x.340x.213 | **.256 x .340 x .213** | stands on its foot, flat badge face toward -Z |
| 10 | weight_plate | training | 0: .270x.030x.270, 1: .315x.035x.315, 2: .360x.040x.360, 3: .405x.045x.405, 4: .450x.050x.450 | **.450 x .050 x .450** | lies flat, hole axis = Y (center hole r 0.026) |
| 11 | medicine_ball | training | 0: .217x.210x.216, 1: .252x.244x.251, 2: .288x.279x.286, 3: .323x.313x.320, 4: .358x.347x.355 | **.358 x .347 x .355** | sits on a small flat spot |
| 12 | baton_staff | training | 0: .500x.037x.037, 6: .552x.041x.041, 5: .600x.045x.044, 1: .620x.031x.075, 2: 1.098x.044x.044 | **1.098 x .045 x .075** | lies flat along X |
| 13 | water_bottle | training | 2: .096x.185x.096, 4: .068x.190x.068, 0: .078x.200x.082, 6: .076x.210x.076, 1: .072x.240x.072 | **.096 x .240 x .096** | stands upright |
| 14 | power_cell | lab | 3: .100x.129x.100, 4: .140x.142x.100, 0: .110x.171x.068, 2: .097x.191x.112, 1: .088x.200x.088 | **.140 x .200 x .112** | stands upright |
| 15 | power_core | lab | 5: .141x.036x.141, 0: .146x.040x.160, 1: .150x.040x.150, 6: .152x.038x.152, 2: .171x.036x.152 | **.171 x .040 x .160** | lies flat, face up |
| 16 | serum_vial | lab | 11: .161x.156x.152, 10: .115x.184x.103, 9: .160x.190x.160, 7: .102x.194x.104, 8: .077x.211x.077 | **.161 x .211 x .160** | stands upright (vial series v7–v11, scaled x1.7 by `VIAL_SCALE` to fill fx_vial_rack's 0.265 x 0.25 m cells; 19 mm under the shelf above) |
| 17 | gadget_capsule | lab | 2: .068x.017x.068, 6: .087x.026x.100, 4: .094x.020x.094, 5: .084x.085x.086, 0: .048x.098x.048 | **.094 x .098 x .100** | stands / lies flat (as modeled) |
| 18 | energy_crystal | lab | 0: .167x.389x.145, 2: .167x.308x.145, 1: .167x.292x.151, 3: .167x.244x.163, 4: .167x.207x.145 | **.167 x .389 x .163** | stands on its hex plinth |
| 19 | specimen_jar | lab | 0: .127x.224x.128, 1: .091x.254x.091, 2: .135x.218x.135, 3: .141x.214x.124, 4: .149x.154x.150 | **.149 x .254 x .150** | stands upright |
| 20 | data_disc | lab | 0: .200x.024x.200, 1: .200x.026x.173, 2: .168x.028x.168, 3: .199x.026x.184, 4: .196x.030x.120 | **.200 x .030 x .200** | lies flat, glow ring up |

Notes for fixture / scene work
- New families (8–11, 18–20) stay inside the spec envelopes; size-series families step 60/70/80/90/100 %.
- Families 1–7 and 12–17 are existing models; their variants differ in shape, not in a clean size series.
- Dumbbell heads are hexagons: the axis is at height H/2; corner-to-corner is along Z (D = .180 max).
- Weight plates have a 0.052 m center hole (fits a 0.045 m peg) and a raised hub; stack-friendly.
- Kettlebell and medicine ball read best with their front (-Z) toward the player (badge / seam cross).
