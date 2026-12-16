// hall_tree_round - 1.67 x 2.45 x 1.69 (W x H x D). Potted round-canopy tree (ficus / olive type) for the Great Hall:
// travertine 12-sided planter with gold bands and plum soil, a leaning walnut trunk with root flares that splits
// into three branches, and a canopy of ten layered leaf clumps in three greens.
include <tree_lib.scad>
part = "all";

H0 = 0.62;          // planter rim
planter(0.3, 0.38, H0, "stoneLight", "gold", "stoneDark", seed = 5);

soil = H0 - 0.05;
// trunk: slight S-curve, wide at the soil
limb([[0, 0, soil - 0.06], [0.02, 0.01, 0.85], [-0.03, 0.02, 1.12], [0.0, 0.0, 1.34]], [0.105, 0.085, 0.072, 0.066], "wood");
// root flares into the soil
for (a = [20, 140, 250]) limb([[0, 0, soil + 0.1], [0.19 * cos(a), 0.19 * sin(a), soil - 0.005]], [0.065, 0.03], "wood");
// three main branches and a few twigs up into the clumps
B = [[0.36, 0.08, 1.75], [-0.3, 0.26, 1.8], [-0.08, -0.36, 1.72]];
for (b = B) limb([[0, 0, 1.3], (b + [0, 0, 1.3]) / 2 + [0, 0, 0.05], b], [0.05, 0.04, 0.03], "wood");
limb([[0, 0, 1.32], [0.02, 0.02, 1.7], [0.0, 0.0, 2.05]], [0.05, 0.04, 0.03], "wood");

// canopy: crown, a ring of five, two low clumps that hang over the trunk line
clump3([0.0, 0.0, 2.17], [0.44, 0.42, 0.33], seed = 1, L = 0.26, W = 0.17, n = 11);
for (k = [0 : 4]) let(a = k * 72 + 18, rr = 0.42 + 0.06 * rnd(k + 40))
    clump3([rr * cos(a), rr * sin(a), 1.82 + 0.1 * rnd(k + 9)], [0.34, 0.33, 0.27], seed = k + 2, L = 0.25, W = 0.165, n = 10);
for (k = [0 : 1]) let(a = k * 170 + 75)
    clump3([0.48 * cos(a), 0.48 * sin(a), 1.56], [0.27, 0.27, 0.22], seed = k + 11, L = 0.21, W = 0.14, n = 8);
