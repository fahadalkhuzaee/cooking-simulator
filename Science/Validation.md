# How the simulation compares with published experiments

Run by `ValidationTests`, `OvenTests` and `InsideHeatTests` on 25 December 2026, after phase P4. "Fitted" means the number was used to set the model, so it proves nothing. "Typical miss" is the root mean square difference. This is not a check against our own kitchen; that is phase P8.

## Microwave, grill, pressure and warm bath (phase P4)

The numbers and what was fitted are described in `Research - microwave, grill, pressure and bath.md`. Rows marked * come from a separate calculation with the same code; the rest is run by the tests.

| Experiment | Published | Simulated | Verdict |
|---|---|---|---|
| **Microwave, heat pattern** in a ball of 38 mm, middle to outside, against the average (exact calculation) | 8.2 / 4.2 / 1.4 / 1.1 / 0.7 | 7.6 / 3.9 / 1.5 / 0.9 / 0.7 | Within 18% everywhere. The smoothing was fitted here |
| * Same in a ball of 80 mm, middle | 2.1 | 3.5 | **Known miss**, too hot in the middle |
| **15 small potatoes, 774 W, one layer**, time to 100 C (Guelph thesis) | 80 s outside, 89 s in the middle of the dish | first 64 s, last 82 s | Fair, a little too fast. Not fitted |
| * Two layers, the slowest | 147 s | 96 s | **Known miss**, too fast |
| Three layers, the slowest | 308 s | 190 s | **Known miss**. Right that shaded potatoes take much longer, but the shade is too weak |
| * Firmness after 6 min | about 0.1 of raw | 0.37 | **Known miss**. Steam pressure inside the food is not simulated |
| **Strong radiated heat.** Water left in fries, 12 runs, walls 294 to 369 C (Kirmaci 2015) | 49 to 62% | typical miss 2.4 points, 0.4 too dry on average | Agrees. Measured to about 1.2 points. Not fitted. The fries were frozen, which we could only imitate |
| * Their surface when leaving the oven | 114 to 133 C | 55 to 71 C | **Known miss** |
| * Their middle in the hottest run | reaches 60 C after 61 cm of the belt | after 98 cm | **Known miss**, too slow, as in the very hot oven below |
| **Warmed first, then boiled.** Softening speed after warming at 1 / 2 / 5 / 10 C per minute, against no warming (FSTR 29) | 0.31 / 0.40 / 0.56 / 0.81 | 0.29 / 0.44 / 0.70 / 0.85 | Agrees at 1, 2 and 10. At 5 it firms too little. Not fitted |
| Held 10 min at 70 C first (Sato 2016) | 0.50 | 0.53 | Fitted |
| **Pressure cooker**, boiling point at twice normal pressure | 120.2 C | 120.5 C | Agrees with the steam tables |
| Time to the same softness in the middle as steaming (Shibukawa 1985, abstract only) | about half, outside softer | 12.2 against 15.4 min, 40 g potato, outside softer | Right direction, **saves too little** time. Whether their 150 g was one potato is not known |
| **Grill** | no published curve could be opened | top dark at 194 C after 13 min, underside pale at 100 C | Physics only, **not compared** |
| **Warm bath** | nothing compared but the firming above | | Heat transfer through the bag is assumed |

**What got worse.** Firming also delays large cubes in boiling water, because their middle passes slowly through 55 to 80 C: a 30 mm cube is tender 6% later than published, a 40 mm cube 10% later. Two papers measured firming directly, and the cube times are a calculation that leaves it out, so firming stays in. The taste panel's limit suggests it may be a little too strong in large pieces.

**An error found on the way.** A cell that had dried out completely could be left with a tiny negative amount of water by rounding, and the calculation then broke down. It was there before this phase and only showed under the grill. It is fixed and has a test.

The change from the old steam formula to a better one moved a few results of phase P3 by up to 0.2 points. The overall score of the older comparisons stayed the same.

## Oven, air fryer and steam (phase P3)

The published numbers and what was fitted are described in `Research - oven, air fryer and steam.md`. Changing how food meets the air left every frying and boiling comparison below as it was.

| Experiment | Published | Simulated | Verdict |
|---|---|---|---|
| **Oven with and without steam.** Discs of 50 x 20 mm, weight change after 15 min in dry air at 100 / 150 / 250 C (Yamada 2002) | -17 / -21 / -33% | -17 / -22 / -36% | Agrees. Typical miss over all times 1.7% of the raw weight. Not fitted |
| Same with 58% steam | -4.5 / -15.5 / -33% | -1 / -16 / -35% | Agrees. Typical miss 1.8%. Not fitted |
| Same with 85% steam | -3 / -15 / -32.5% | +2 / -13 / -35% | Typical miss 2.1%. The weight gained in the first minutes was used to set how much water clings |
| Middle of the disc heating up, C per minute, dry air at 100 / 150 / 200 / 250 C | 1.7 / 3.6 / 6.2 / 9.6 | 1.9 / 3.2 / 4.3 / 5.2 | Good up to 150 C. **Known miss** above: about half as fast at 250 C |
| Same with 85% steam | 9.7 / 19.5 / 17.0 / 14.0 | 10.1 / 10.1 / 10.0 / 9.8 | Good at 100 C. **Known miss** above. The published values jump about |
| Edge of the disc in dry air at 200 / 250 C | 19.7 / 25.5 | 6.5 / 8.3 | **Known miss**, far too slow. The published edge does not fit the paper's own weight and heat figures. Perhaps heat travelled along the thermometer; that is our guess |
| Disc steamed at 100 C for 15 min | loses 3% | gains 2% | **Known miss**. Real potato starts to lose water, the simulated one does not |
| **Air fryer.** 300 g of frozen fries, water after 12 / 18 / 24 min at 180 C (Dong 2022) | 61 / 52 / 35% | 52 / 44 / 35% | Too dry early, right at the end. Typical miss 6.0 / 4.8 / 4.8 points at 180 / 190 / 200 C. **Fitted**: one number, the air flow, for all fifteen values |
| Their lightness after 24 min at 180 / 190 / 200 C | 69 / 69 / 65 | 77 / 73 / 67 | Fair at 200 C, too pale at 180 C. Not fitted |
| 100 g of fries, 8 min at 200 C, in a machine that stirs (Coria-Hernandez 2023) | 53% of the weight lost | 26% | **Known miss**, half as much. So one air flow does not suit every machine |
| **Single fries hung in moving air**, water left after 1000 / 2000 / 3000 / 4000 s at 120 C (Somashekar 2020) | 0.54 / 0.31 / 0.19 / 0.11 | 0.41 / 0.20 / 0.09 / 0.02 | **Known miss**, dries too fast. Typical miss 0.11 at 120 C and 0.06 at 100 C. Middle within 10 C |
| **Whole potato in its skin**, one hour in the oven (Wilson 2002, seen only in a search result, size and temperature unknown) | 15 to 20% lost | 23% at 200 C, 244 g, middle 95 C | Only a loose check |

The heating speeds and the Coria-Hernandez row come from a separate calculation with the same code; the rest is run by the tests.

**Never checked:** how different the top and the bottom of a full basket are. In the simulation 260 g of chips, not turned, are golden on top and nearly raw underneath after 15 minutes at 180 C. The idea is right, the size of the difference is a guess.

## What phase P2 changed

**One rule, and one pair of numbers.**

- **Crust.** A layer that is half dry has its dry side towards the heat and its wet side behind it. Heat must cross both, one after the other. The old rule let heat slip past the dry side, so the crust protected the food too late. No number was tuned for this.
- **Bubbling oil** now gives at most 650 W/m2K instead of 570, and reaches it at 0.009 kg of steam per m2 per second instead of 0.013. The first is a published value, the second was worked out from the raw fries in the table below.

Water left, typical miss as a share of the first water. Both rules were run with exactly the same handling (starting temperature, cooling before weighing), so the columns can be compared.

| Experiment | Before | Now | |
|---|---|---|---|
| Raw 8 mm fries in steady oil, 140 to 185 C (Ziaiifar 2008) | 0.083 | 0.064 | Better. Partly fitted |
| Factory 10 mm fries, 140 to 185 C (Schuten 2004) | 0.144 | 0.100 | Better |
| Sticks of 12 mm, 150 to 190 C (Dehghannya 2026) | 0.175 | 0.143 | Better |
| Thick discs, 20 mm, 180 C (METU thesis 2015) | 0.270 | 0.219 | Better, still far off |
| Fries 10 x 12 mm, 190 C (Lioumbas 2024) | 0.346 | 0.286 | Better, still far off |
| Cylinders of 6 mm, 160 and 190 C (Huang and Fu 2014) | 0.200 | 0.190 | About the same |
| Slices of 5 mm, 150 C (Sahin 1999) | 0.257 | 0.256 | The same |
| Fries of 9.5 mm, 180 C (Shah 2025) | 0.270 | 0.286 | Slightly worse |
| Fries of 8.5 mm, 170 C (Chan 2020) | 0.045 | 0.106 | **Worse** |

Five got better, two stayed about the same and two got worse. **The studies contradict each other**, so no model can fit them all: after 2 minutes in 150 C oil, Sahin's slices had lost 1.09 kg of water per square metre and Dehghannya's sticks 0.28. The most weight goes to Ziaiifar, who used a hundred times more oil than food and held it within 1 C. The rows for Lioumbas, Shah, Chan and the thick discs' water come from a separate calculation with the same code; the others are also run by the tests.

## All comparisons

| Experiment | Published | Simulated | Verdict |
|---|---|---|---|
| **Heat.** Middle of a cube turns tender at 99.5 C, 10 / 20 / 30 / 40 mm (Kasai 1998, the authors' own calculation, checked by a taste panel) | 8.5 / 12.6 / 19.1 / 27.7 min | 8.3 / 12.2 / 18.6 / 27.0 min with the authors' formula | Within 3%. Tests heat and timing, not the formula |
| The same cubes with everything the simulation does, share softened at those times. The taste panel called 85 to 97% cooked | 90% | 90 / 89 / 86 / 83% | **Worse since P4.** Slowly warmed potato now firms, which the authors left out. 10 to 30 mm still count as cooked, 40 mm is a **known miss**: 90% comes 10% late |
| Middle of a raw cube put into still, hot water (Vidaurre 2015): 30 mm at 80 / 90 C after 5 min | 44.6 / 49.0 C | 46.1 / 52.6 C | Typical miss 0.9 / 2.2 C. Not fitted |
| 20 mm at 80 / 90 C after 4.5 min | 65.9 / 73.7 C | 68.7 / 79.1 C | Typical miss 2.8 / 4.6 C, a little too fast. Not fitted |
| Middle of a 30 mm cube heated from cold (Kasai 1998, thermometer) | curve | typical miss 8.5 C, worst 15.9 C too cold | **Known miss**, but see below |
| Surface of 8.5 mm fries after 9 min in 150 / 170 C oil (Gokmen 2006) | up to 120 / 148 C | 141 / 162 C | **Known miss**, too hot, if the probe really read the surface |
| **Water.** Raw 8 mm fries after 4 min at 140 / 155 / 170 / 185 C (Ziaiifar 2008) | 0.54 / 0.46 / 0.41 / 0.39 left | 0.56 / 0.43 / 0.36 / 0.31 | Agrees within 0.08. The bubbling was fitted here |
| Factory fries after 4 min at 140 / 160 / 175 / 180 / 185 C (Schuten 2004) | 0.62 / 0.52 / 0.47 / 0.50 / 0.45 left | 0.54 / 0.44 / 0.39 / 0.37 / 0.36 | Too dry by about 0.10. The real ones came with a crust, the simulated ones without |
| Sticks of 12 mm after 6 min at 150 / 170 / 190 C (Dehghannya 2026) | 0.63 / 0.45 / 0.35 left | 0.47 / 0.39 / 0.34 | Good at 170 and 190 C. **Known miss** at 150 C |
| Slices of 5 mm at 150 C (Sahin 1999) | 0.36 left at 2 min | 0.67 | **Known miss**, far too slow |
| Cylinders of 6 mm after 10 s at 160 / 190 C (Huang and Fu 2014) | 0.82 / 0.76 left | 1.00 / 0.99 | **Known miss**, drying starts too late |
| 10 mm slab in 51 C air, 1 / 2 / 4 h (Boutelba 2018) | 0.72 / 0.51 / 0.31 left | 0.65 / 0.45 / 0.26 | Fair. Used to choose the water movement |
| **Colour.** 20 readings of factory fries, 2 to 6 min at 160 to 185 C (Schuten 2004) | grade 2.1 to 3.7 | one straight line fits all, correlation 0.92 | Agrees. By temperature the line is off by 0.01 / 0.03 / 0.12 / 0.15 of a grade |
| Time to the wanted colour at 177.5 C, same report | 5.84 min | 5.3 min | Fitted |
| Same at 185 C | 3.0 min | 4.0 min | 33% too slow (before: 53%) |
| Same at 160 C | 20 min | 10.6 min | Cannot be judged: nobody fried longer than 6 min, the 20 is an extended curve |
| Raw 10 mm fries, 8 min at 180 C (Gikundi 2024) | darkening 0.15 to 0.35 | 0.27 | Agrees, not fitted |
| **Size.** Discs 58 x 20 mm, 180 C, 4 / 8 / 12 / 16 / 20 min (METU thesis 2015) | volume lost 14 / 23 / 27 / 32 / 28% | 15 / 21 / 25 / 28 / 31% | Agrees. The number was chosen on crisps, but with this result in view |
| Crisps, 1.6 mm slices, 4 min at 165 C (Zheng 2020) | volume lost about 47%, 5.1% narrower | 47%, 1.6% narrower | Volume fitted. Width: too little |
| Pieces of 10 x 10 x 5 mm, 170 C, 40 / 120 / 240 s (Huang 2023) | volume lost 48 / 53 / 63% | 17 / 34 / 42% | **Known miss**, too little |
| **Oil.** Factory fries, gain per kg of solids, 140 / 175 / 185 C 4 min, 185 C 3 min (Schuten 2004) | 0.109 / 0.116 / 0.121 / 0.107 kg | 0.093 / 0.098 / 0.101 / 0.097 kg | Fitted in P1, now 9 to 17% low (before: 6 to 12%) |
| Share of the oil taken in while still frying (Jia 2017) | 37% | 35% | Fitted |
| Total oil in the same 8 mm fries, per kg of solids | 0.46 kg | 0.20 kg | **Known miss**, less than half |
| Oil in the thick discs, 4 to 20 min, share of weight (METU 2015) | 2.2 to 3.3% | 1.8 to 3.6% | Fitted. Rises a little too steeply |
| Oil in crisps, per kg of solids (Zheng 2020) | 0.39 kg | 0.54 kg | 37% too much, not fitted |

## What became of the five misses

- **Thick pieces dried too fast: smaller.** The crust now protects them. At 150 C they still end too dry, but Dehghannya's oil was not steady: at the bottom of the fryer it fell by 15 to 40% when the food went in.
- **Browning reacted too weakly to oil temperature: mostly a wrong yardstick.** The report's times to equal colour come partly from curves extended past what was fried. Against its measured colours, one line fits all temperatures. A real shortfall remains at 185 C.
- **A cold cube warmed too slowly: probably not our error.** Kasai's thermometer began to rise within the first minute, which heat travelling through 15 mm of potato cannot do. If a fifth of the reading came along the thermometer itself, plain conduction would match much better (typical miss 2.5 C). In a second, independent experiment the simulation is close, and slightly too fast. So nothing was changed. The first experiment stays in the list as a miss.
- **Thin slices dry too slowly: not solved.** They would need more heat than anyone has measured in oil, and more than the same author measured (300 to 335 W/m2K).
- **Small pieces shrink too little: not solved.** They lost half their volume in 40 s. By our arithmetic the heat measured in the same study can boil off only about a quarter of the volume in that time, so either they shrank for another reason or the blanching before frying matters.

Thin and small pieces share one pattern: real ones lose water in the first 10 to 30 s, the simulated ones start later. That is the clue for the next attempt.

## Also good to know

- **Sugar** varies a lot between potatoes, so real browning can be several times faster or slower.
- **Oil** differs about threefold between studies when divided by surface. One pair of numbers cannot fit them all, so read the simulated oil as good to about a factor of two.
