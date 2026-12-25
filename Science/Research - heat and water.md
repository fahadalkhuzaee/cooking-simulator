# Research: heat transfer, water movement and raw potato

Collected 2026-12-25 by a research assistant that opened the pages itself. Labels as in the browning file: **FT** full text, **AB** abstract,
**2nd** opened paper citing another, **SN** snippet only (never a source for a value), **CALC** our arithmetic, **EST** our judgement.
wb = share of total mass, db = kg water per kg dry matter.

## Heat transfer at the surface, W/m2K

| Situation | Value | Source |
|---|---|---|
| Potato in still water at 85 / 90 C | 400-500 / 500-750 | Nguyen Trong 2022, MSc thesis, Lund University (lup.lub.lu.se 9089746). FT |
| Simmering 97-99 C | 2000-3000 | same |
| Full boil | above 3000 (method cannot see above about 3700) | same |
| Oil 170 C, 10x10x5 mm strips, at 10/20/40/80/160/240 s | 250 / 345 / 570 / 440 / 313 / 212 | Huang 2023, Food Chem X 100605, Table 3. FT |
| Oil 150-190 C, slices, top face | 300-335 | Sahin 1999, LWT 32:19-24. AB |
| same, bottom face before / after crust | 450-480 / 70-150 | same |
| Oil, fries, strongest bubbling, 140 / 180 C | 443 / 650 | Costa 1999, 2nd, in Ziaiifar 2008. **650 is used** |
| Oil 185 C, raw 8 mm fries, at 30 s, then falling | 670, down to 85 | Ziaiifar 2008, pastel-00003693. FT |
| Oil, thick cylinder, highest | 1100 | Hubbard and Farkas, 2nd, same thesis |
| Oil 170-190 C, no bubbles | 250-300 | Miller 1994, Tseng 1996, 2nd, same thesis |
| Pan with / without oil | 512 / 198 | Vine 2020, J Food Eng 275:109868. SN only, so **estimated** here |
| Still air, whole effect incl. radiation, blocks of about 28 / 48 / 98 mm, 10 C difference | 16.9 / 14.9 / 12.9 | Hoke 2008, Czech J Food Sci 26:199-210. FT |

## Water moving through potato (drying, not frying: frying values already include boiling), m2/s

- 3.93-8.63e-10 at 40-60 C, shrinkage included: Rahman & Kumar 2011, Int J Food Eng 7(1). AB.
- 3.0-6.2e-10 at 51 C: CALC from raw drying curves of Boutelba 2018, Data in Brief 18:1567. FT.
- Activation energy about 24-34 kJ/mol (Bakal 2010; CALC).
- **Chosen before food could shrink (now 4e-10, see `Research - shrinking and oil.md`):** D = 6e-10 exp(-(27000/R)(1/T - 1/323.15)). Uncertain by about a factor of 2.

## Crust

- Conductivity 0.10-0.11 W/mK, measured on fried 5 mm discs at 180 C: Gholamibozanjani 2021, Foods 10:1679, doi 10.3390/foods10081679. FT.
- **How a half-dry layer conducts** (phase P2): dry and wet part one behind the other, 1/k = wet/raw + (1 - wet)/crust. EST, follows from the crust growing inwards from the surface.
- Crust 0.33 / 0.45 / 0.63 mm thick after 2 / 4 / 6 min at 185 C (Ziaiifar 2008). FT, FIG. Our cells are 1 mm, so the crust is always inside one or two of them.
- Density 386 kg/m3, heat 1790 J/kgK: same, citing Farid & Chen 1998. 2nd.
- Centre plateau while boiling 103 C; temperature starts to rise with 21 +- 5% of the first water left (about 0.6 db, average over the disc): same. FT.
- Whole 5 mm slice in 150 C oil: conductivity 0.58 at 0 s, 0.42 at 120 s, 0.36 at 300 s: Sahin 1999, Int J Food Prop 2:151-161. FT.
- GAB monolayer 0.042-0.062 db (Cheng 2023, Sun 2020). FT. No complete sorption set was found.

## Dry matter and density

- Table from US rule 7 CFR 51.3417: SG 1.0638 = 17.2% solids, 1.0753 = 19.7, 1.0799 = 20.7, 1.0893 = 22.7, 1.0941 = 23.8, 1.0989 = 24.9. FT.
- 20 UK varieties, Food Chem 2015, doi 10.1016/j.foodchem.2015.02.103, Table 1. FT: Harmony (boiling) 17.7%, Desiree 23.7, Maris Piper and King Edward 24.1, Russet Burbank 25.2.
- **Chosen:** waxy 17.7% solids and 1066 kg/m3; floury 24.1% and 1095 kg/m3 (density read from the table).

## Raw potato

- Yamada 1970, Nippon Nogeikagaku Kaishi 44:587-590. FT: conductivity at 76% water 0.485 (10 C) to 0.556 (75 C) W/mK; 0.207 + 0.407 W by water share; heat 0.904 + 3.266 W kJ/kgK (above 50% water), 1.645 + 1.830 W (20-50%).
- Sahin 1999: conductivity 0.58-0.61 at 80% water. Lund thesis: 0.562. Choi-Okos components: 0.550 at 20 C, 0.615 at 80 C; dry solids 1600-1730 J/kgK.

## Oil

- Rapeseed at 180 C: 808 kg/m3, 0.145 W/mK, 2470 J/kgK. Zongo 2019, Adv Chem Eng Sci 9:44-64, Table 6. FT.
- Density check: sunflower 816, soybean 819 at 180 C (Esteban 2012, extrapolated). FT.

## Boiling and weight

- 57 boiled potatoes: weight change -0.45 +- 0.53% on average, single ones from about -9 to +10%. Chappell 1954, Br J Nutr 8:325-340. FT.

## Data to check the simulation against

- **Frying, 5 mm slices, 150 C** (Sahin 1999, IJFP). Water % wb every 30 s from 0 to 300 s: 79.90, 75.71, 70.38, 64.67, 58.96, 55.28, 52.64, 51.45, 50.33, 49.43, 49.12. Oil 6.56% at 300 s. FT.
- **Frying, raw 8x8x60 mm fries, oil within 1 C, food to oil 1:100** (Ziaiifar 2008, Figure 3). Water per kg of oil-free solids, 5.25 at the start, then at 60 / 120 / 180 / 240 s: 4.64 3.54 3.19 2.85 (140 C), 3.97 3.23 2.77 2.41 (155), 3.60 2.95 2.48 2.15 (170), 3.55 2.93 2.41 2.06 (185). FT, FIG. Volume falls by 35 to 39%, then stops.
- **Frying, raw 6x6 mm cylinders** (Huang and Fu 2014, Czech J Food Sci 32:11). Water per kg of solids at 0 / 10 / 20 / 30 / 60 / 120 / 240 s: 3.97 3.25 2.7 2.3 1.7 1.5 1.0 (160 C), 3.9 2.95 2.1 1.6 1.25 1.1 0.3 (190 C). FT, FIG.
- **Cubes in still, hot water, middle, C** (Vidaurre 2015, thesis, repositorio.lamolina.edu.pe). From 21.5 C, at 60 / 120 / 180 / 240 / 300 s: 21.76 23.82 28.98 36.76 44.55 (30 mm, 80 C), 21.85 24.12 30.54 39.83 49.02 (30 mm, 90 C). At 60 / 120 / 180 / 240 / 270 s: 23.59 37.28 51.85 62.15 65.93 (20 mm, 80 C), 25.13 42.36 58.53 69.69 73.71 (20 mm, 90 C). FT. The probe was 3 mm thick. The column for 30 mm at 70 C does not look like raw readings and is not used.
- **Heat spreading through potato** changes only a few percent from 40 to 90 C (1.40 to 1.46e-7 m2/s, same thesis), so cooking does not make potato conduct much better.
- **Frying, 10x10x5 mm, 170 C** (Huang 2023): see the browning file.
- **Fries 10x12x30 mm, 190 C** (Lioumbas 2024): just over 35% of the first water lost at 4 min, over 38% at 6 min. FT.
- **Air drying, 51 C, 1 m/s, about 8% humidity, slabs about 30x40 mm** (Boutelba 2018). Grams at minutes:
  5.16 mm: 0 6.80, 30 5.45, 60 4.35, 90 3.43, 120 2.78, 180 2.02, 240 1.54, 300 1.35, 390 1.27.
  10.15 mm: 0 14.47, 60 11.14, 120 8.67, 240 6.38, 360 4.87, 480 3.78, 600 3.08, 720 2.77, 990 2.70.
  15.15 mm: 0 20.06, 60 16.47, 120 13.75, 240 10.28, 360 7.93, 480 6.15, 600 4.97, 720 4.42, 1050 3.82.
  The surface stays at 25-28 C for the first 60-90 min. FT.

## Not found

Pan contact values in an opened paper; weight against time for cut potato in boiling water; dry matter of named salad varieties; emissivity of browned food.
