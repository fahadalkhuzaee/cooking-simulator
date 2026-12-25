# How the simulation compares with published experiments

Run by `ValidationTests` on 25 December 2026, after shrinking and oil were added. "Fitted" means the number was used to set the model, so it proves nothing. This is not a check against our own kitchen; that is phase P8.

| Experiment | Published | Simulated | Verdict |
|---|---|---|---|
| Middle of a cube turns tender at 99.5 C, 10 / 20 / 30 / 40 mm (Kasai 1998, the authors' own calculation, checked by a taste panel) | 8.5 / 12.6 / 19.1 / 27.7 min | 8.3 / 12.2 / 18.6 / 27.0 min | Within 3%. Same softening formula, so this tests heat and timing, not the formula |
| Middle of a 30 mm cube heated from cold (Kasai 1998, thermometer) | curve | typical miss 8.5 C, worst 15.9 C too cold | **Known miss** |
| Water left in 12 mm sticks after 6 min at 150 / 170 / 190 C (Dehghannya 2026) | 0.63 / 0.45 / 0.35 | 0.47 / 0.37 / 0.30 | Too dry. **Known miss** at 150 C (before shrinking: 0.49 / 0.39 / 0.32) |
| Water left in 5 mm slices at 150 C (Sahin 1999) | 0.36 at 2 min | 0.67 at 2 min | **Known miss**, far too slow |
| 10 mm slab in 51 C air, 1 / 2 / 4 h (Boutelba 2018) | 0.72 / 0.51 / 0.31 | 0.64 / 0.45 / 0.26 | Fair. Used to choose the water movement |
| Factory fries golden at 177.5 C (Schuten 2004) | 5.84 min | 5.9 min | Fitted |
| Same at 185 C | 3.0 min | 4.6 min | 53% too slow |
| Same at 160 C | 20 min | 11.3 min | 43% too fast |
| Same at 140 C | never | not within 15 min | Agrees |
| Raw 10 mm fries, 8 min at 180 C (Gikundi 2024) | darkening 0.15 to 0.35 | 0.22 | Agrees, not fitted |
| **Size.** Discs 58 x 20 mm, 180 C, 4 / 8 / 12 / 16 / 20 min (METU thesis 2015) | volume lost 14 / 23 / 27 / 32 / 28% | 16 / 23 / 27 / 31 / 33% | Agrees. The number was chosen on crisps, but with this result in view |
| Crisps, 1.6 mm slices, 4 min at 165 C (Zheng 2020) | volume lost about 47%, 5.1% narrower | 47%, 1.6% narrower | Volume fitted. Width: too little |
| Pieces of 10 x 10 x 5 mm, 170 C, 40 / 120 / 240 s (Huang 2023) | volume lost 48 / 53 / 63% | 17 / 36 / 43% | **Known miss**, too little |
| **Oil.** Factory fries, gain per kg of solids, 140 / 175 / 185 C 4 min, 185 C 3 min (Schuten 2004) | 0.109 / 0.116 / 0.121 / 0.107 kg | 0.096 / 0.103 / 0.106 / 0.100 kg | Fitted |
| Share of the oil taken in while still frying (Jia 2017) | 37% | 38% | Fitted |
| Total oil in the same 8 mm fries, per kg of solids | 0.46 kg | 0.21 kg | **Known miss**, less than half |
| Oil in the thick discs, 4 to 20 min, share of weight (METU 2015) | 2.2 to 3.3% | 1.9 to 4.3% | Fitted. Rises too steeply |
| Oil in crisps, per kg of solids (Zheng 2020) | 0.39 kg | 0.54 kg | 37% too much, not fitted |

## What the misses mean

- **Cold start.** An independent calculation of plain conduction also lags: 7.4 C typical with our heat strengths, 4.6 C with perfect contact. The real cube warmed faster than conduction allows. Not explained.
- **Thin slices.** The published drying needs about twice the heat our oil gives, and more than the same author measured (300 to 335 W/m2K). The published figures also count absorbed oil in the weight, which explains a small part.
- **Browning and oil temperature.** Real fries react more strongly to oil temperature than the simulation. Sugar varies a lot between potatoes, so real browning can be several times faster or slower.
- Other frying studies (Chan, Shah, Lioumbas) miss in both directions, so the drying was not tuned to any one of them.
- **Sticks at 150 C** dry too fast, and a little more so now that they shrink, because the heat has a shorter way in. All thick pieces in oil show it. This belongs to phase P2.
- **Small pieces (Huang)** lost half their volume in 40 s, about three times what the simulation gives. The water they still held then does not explain that much shrinking. These pieces were blanched first.
- **Oil** differs about threefold between studies when divided by surface. One pair of numbers cannot fit them all, so read the simulated oil as good to about a factor of two.
