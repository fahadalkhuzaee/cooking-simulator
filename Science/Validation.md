# How the simulation compares with published experiments

Run by `ValidationTests` on 25 December 2026, after phase P2. "Fitted" means the number was used to set the model, so it proves nothing. "Typical miss" is the root mean square difference. This is not a check against our own kitchen; that is phase P8.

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
| **Heat.** Middle of a cube turns tender at 99.5 C, 10 / 20 / 30 / 40 mm (Kasai 1998, the authors' own calculation, checked by a taste panel) | 8.5 / 12.6 / 19.1 / 27.7 min | 8.3 / 12.2 / 18.6 / 27.0 min | Within 3%. Same softening formula, so this tests heat and timing, not the formula |
| Middle of a raw cube put into still, hot water (Vidaurre 2015): 30 mm at 80 / 90 C after 5 min | 44.6 / 49.0 C | 46.1 / 52.6 C | Typical miss 0.9 / 2.2 C. Not fitted |
| 20 mm at 80 / 90 C after 4.5 min | 65.9 / 73.7 C | 68.7 / 79.1 C | Typical miss 2.8 / 4.6 C, a little too fast. Not fitted |
| Middle of a 30 mm cube heated from cold (Kasai 1998, thermometer) | curve | typical miss 8.5 C, worst 15.9 C too cold | **Known miss**, but see below |
| Surface of 8.5 mm fries after 9 min in 150 / 170 C oil (Gokmen 2006) | up to 120 / 148 C | 141 / 162 C | **Known miss**, too hot, if the probe really read the surface |
| **Water.** Raw 8 mm fries after 4 min at 140 / 155 / 170 / 185 C (Ziaiifar 2008) | 0.54 / 0.46 / 0.41 / 0.39 left | 0.56 / 0.43 / 0.36 / 0.31 | Agrees within 0.08. The bubbling was fitted here |
| Factory fries after 4 min at 140 / 160 / 175 / 180 / 185 C (Schuten 2004) | 0.62 / 0.52 / 0.47 / 0.50 / 0.45 left | 0.54 / 0.44 / 0.39 / 0.37 / 0.36 | Too dry by about 0.10. The real ones came with a crust, the simulated ones without |
| Sticks of 12 mm after 6 min at 150 / 170 / 190 C (Dehghannya 2026) | 0.63 / 0.45 / 0.35 left | 0.47 / 0.39 / 0.34 | Good at 170 and 190 C. **Known miss** at 150 C |
| Slices of 5 mm at 150 C (Sahin 1999) | 0.36 left at 2 min | 0.67 | **Known miss**, far too slow |
| Cylinders of 6 mm after 10 s at 160 / 190 C (Huang and Fu 2014) | 0.82 / 0.76 left | 1.00 / 0.99 | **Known miss**, drying starts too late |
| 10 mm slab in 51 C air, 1 / 2 / 4 h (Boutelba 2018) | 0.72 / 0.51 / 0.31 left | 0.65 / 0.45 / 0.27 | Fair. Used to choose the water movement |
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
