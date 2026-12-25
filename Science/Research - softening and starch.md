# Research: softening and starch in potato

Collected 2026-12-25 by a research assistant that opened the pages itself. Labels as in the browning file. "Digitised" = read off a figure, about 3-5% error.
x = softening ratio: 0 raw, 1 fully soft.

## Softening

| Source | Sample | Result | Label |
|---|---|---|---|
| Kasai & Shimada 1985, doi 10.3136/nskkk1962.32.360 | Danshaku, 1 cm cubes, 70-99.5 C, flat plunger | k = 7.49e19 exp(-1.74e4/T) per min, 145 kJ/mol; raw 11.0 kgf, final 0.75 (6.8% of raw) | FT |
| Matsuura 1989, doi 10.3136/nskkk1962.36.2_97 | same variety, 10x10x5 mm | 145 kJ/mol, A 6.99e19 per min, k(99.5) 0.300 per min; best at x 0.87 | FT |
| Kasai 1998, doi 10.11428/jhej1987.49.373 | cubes, simulation on a 1 mm grid plus tests | same kinetics; cooked = x 0.85-0.97 by panel | FT |
| Sato 2016, FSTR 22:193 | supermarket potato | k(99.5) 0.229 per min, 173 kJ/mol; final 3.3% of raw | FT |
| Okazaki 1992, doi 10.3136/nskkk1962.39.295 | cylinders 7x30 mm, 85-105 C | 160 kJ/mol; the only data above 100 C | FT |

**Chosen (literature, Matsuura and Kasai):** dx/dt = k (1-x), k = 5.51e-3 per s x exp(-(145000/R)(1/T - 1/372.65)). Measured at 80-99.5 C, extrapolated outside.
Firmness / raw = 0.068 + 0.932 (1-x). Cooked: x 0.85-0.97, aim 0.90. Between potatoes k(99.5) varies from 0.23 to 0.40 per min.

**It stops short below boiling** (Kasai & Shimada 1985, digitised): lowest firmness reached, share of raw: 70 C 0.96, 75 C 0.61, 80 C 0.26, 85 C 0.195, 90 C 0.114, 95 C 0.077, 99.5 C 0.068. At or below 85 C it never counted as cooked, even after 40 min.

Modelled since P4: the slower softening after a stay at 50-80 C (Sato 2016: half as fast after 10 min at 70 C), see `Research - microwave, grill, pressure and bath.md`. Not modelled: the slight firming itself at 50-70 C (up to about 1.4 x raw, Kasai 1994).

## Starch

- Shiotsubo 1983 and 1984, doi 10.1080/00021369.1983.10865974 and 10.1271/bbb1961.48.1. Potato starch in water: at each temperature it stops at a limit. Half at 61.1 C (turbidity), van 't Hoff 490 kJ/mol; 92 +- 25 kJ/mol for the rate. FT.
- Alvani 2011: ten cultivars, onset 58.7-62.5, peak 62.5-66.1, end 68.7-72.3 C, 15.1-18.4 J per g starch. AB.
- **Chosen:** limit = 1/(1+exp(-(490000/R)(1/334.25 - 1/T))) (literature); dG/dt = k max(0, limit - G), k = 1.67e-2 per s x exp(-(92000/R)(1/T - 1/338.15)) (**estimated**: refitted to their digitised points because the printed rate describes only the slow end).

## Data to check the simulation against

- **Time for the centre to reach x = 0.9**, water 99.5 C, start 20 C, calculated by the authors and checked with a taste panel. Cubes of 1/2/3/4 cm: 8.5 / 12.6 / 19.1 / 27.7 min (Kasai 1998). Spheres of 2 and 4 cm: 11.05 / 22.9 min. Cube 2.71 cm 17.6; slab 5.85x5.85x0.59 cm 8.4; bar 1.71x1.71x6.84 cm 12.9 (Kasai 1999, doi 10.11402/cookeryscience1995.32.4_296). FT.
- **Measured centre of a 3 cm cube heated from cold** (Kasai 1998, Fig. 2, digitised). Minutes: water C / centre C. 0: 22.5/22.5, 1: 33/23.5, 2: 43/25.5, 3: 55.5/29, 4: 68/33.5, 5: 80/40, 6: 91/48, 7: 99.5/57, 8: 99.5/65, 9: 99.5/73, 10: 99.5/79, 11: 99.5/84, 11.6 heat off/86, 12.8: 98/90, 14.8: 95/93.5, 16.8: 93/94, 20: 90/93, 25: 84/89, 30: 80/84.5, 35: 76/80, 40: 72/75.5. The authors' own calculation lagged by about 1 min too.
- **Whole peeled potato, 3.9-4.1 cm**, boiling water, start 21.3 C: centre 95 C at 1510 s (Amare 2016, Lund thesis). Much slower than plain conduction allows (about 1000-1100 s). Unexplained, so only a loose check.
- **1 cm cube** dropped into boiling water: 99 C within 2 min (Sato & Fujimoto 2023, doi 10.3136/fstr.FSTR-D-22-00181).
- **Hardness of 1 cm cubes** in kgf by minutes (Kasai & Shimada 1985, digitised, raw 11.0). 90 C: 2 8.6, 5 5.4, 10 3.35, 14 2.4, 18 1.75, 22 1.3, 34 1.25. 99.5 C: 1 8.0, 3 4.5, 5 2.4, 7 1.5, 9 1.2, 11 1.0, 15 0.85, 19 0.7.
- Overcooking cannot be read from x because it levels off; 1 cm cubes collapsed in boiling water: 8% at 10 min, 21% at 20 min, 33% at 45 min (Sato & Fujimoto 2023).

## Not found

A starch rate measured inside potato tissue; softening above 105 C; centre temperatures of several whole potato sizes.
