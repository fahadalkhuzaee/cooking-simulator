# How the simulation compares with published experiments

Run by `ValidationTests` on 25 December 2026. "Fitted" means the number was used to set the model, so it proves nothing. This is not a check against our own kitchen; that is phase 5.

| Experiment | Published | Simulated | Verdict |
|---|---|---|---|
| Middle of a cube turns tender at 99.5 C, 10 / 20 / 30 / 40 mm (Kasai 1998, the authors' own calculation, checked by a taste panel) | 8.5 / 12.6 / 19.1 / 27.7 min | 8.3 / 12.2 / 18.6 / 27.0 min | Within 3%. Same softening formula, so this tests heat and timing, not the formula |
| Middle of a 30 mm cube heated from cold (Kasai 1998, thermometer) | curve | typical miss 8.5 C, worst 15.9 C too cold | **Known miss** |
| Water left in 12 mm sticks after 6 min at 150 / 170 / 190 C (Dehghannya 2026) | 0.63 / 0.45 / 0.35 | 0.49 / 0.39 / 0.32 | A little too dry |
| Water left in 5 mm slices at 150 C (Sahin 1999) | 0.36 at 2 min | 0.69 at 2 min | **Known miss**, far too slow |
| 10 mm slab in 51 C air, 1 / 2 / 4 h (Boutelba 2018) | 0.72 / 0.51 / 0.31 | 0.63 / 0.46 / 0.26 | Fair |
| Factory fries golden at 177.5 C (Schuten 2004) | 5.84 min | 5.8 min | Fitted |
| Same at 185 C | 3.0 min | 4.5 min | 50% too slow |
| Same at 160 C | 20 min | 11.3 min | 43% too fast |
| Same at 140 C | never | not within 15 min | Agrees |
| Raw 10 mm fries, 8 min at 180 C (Gikundi 2024) | darkening 0.15 to 0.35 | 0.23 | Agrees, not fitted |

## What the misses mean

- **Cold start.** An independent calculation of plain conduction also lags: 7.4 C typical with our heat strengths, 4.6 C with perfect contact. The real cube warmed faster than conduction allows. Not explained.
- **Thin slices.** The published drying needs about twice the heat our oil gives, and more than the same author measured (300 to 335 W/m2K). The published figures also count absorbed oil in the weight, which explains a small part.
- **Browning and oil temperature.** Real fries react more strongly to oil temperature than the simulation. Sugar varies a lot between potatoes, so real browning can be several times faster or slower.
- Other frying studies (Chan, Shah, Lioumbas) miss in both directions, so the drying was not tuned to any one of them.
