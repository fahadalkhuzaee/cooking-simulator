# Research: browning and frying of potato

Collected 2026-12-25 by a research assistant that opened the pages itself. Labels: **FT** full text read, **AB** abstract only,
**SN** search snippet only (never used as a source for a value), **FIG** read off a figure by eye, **CALC** our own arithmetic, **EST** our judgement.
Only FT and AB values may be marked `literature` in the game. No single published model gives potato browning from surface temperature and water.

## Browning rate, first order in lightness: L = L0 exp(-k t)

| Source | Value | Conditions | Label |
|---|---|---|---|
| Abduh 2021, Foods 10(10) 2307, doi 10.3390/foods10102307, Table 4 | Russet Burbank k = 0.94 / 1.63 / 2.87 e-3 per s at 150 / 170 / 190 C oil, Ea 45.4 kJ/mol. Low-sugar Crop77: 0.24 / 0.37 / 0.83 e-3 at 170 / 180 / 190 C, Ea 105.5 | 1 mm slices, blanched and pre-dried; T is oil, not surface | FT |
| Sahin 2000, Eur Food Res Technol 211:165-168 | Ea 94.85 kJ/mol for L (22.67 kcal/mol) | 25 x 5 mm disks, sunflower oil, 150-180 C | AB |
| WUR report 023, Schuten 2004, edepot.wur.nl/35103, Table 3 | apparent Ea 100-125 kJ/mol | 10 mm par-fried fries, times to equal colour | FT, Ea CALC |
| Purlis 2010, J Food Eng 99:239-249 (review, bakery) | browning starts above about 105-120 C surface and water activity below 0.4-0.7 | bread, biscuit | FT |

**First choice (now 2.5e-4, set on the WUR fries below):** dB/dt = S k150 exp(-(Ea/R)(1/T - 1/423.15)) x gate(aw), k150 = 9.4e-4 per s (Abduh), Ea = 94 850 J/mol (Sahin). Combining the two is **estimated**.
Gate: 0 above aw 0.75, 1 below 0.45, smooth between; **estimated** from Purlis's onset. S (sugar): 1.0 Russet Burbank, about 0.15 very low sugar, 1.2 very high.
Water activity in the crust: aw = 101325 / Psat(T) above 100 C (steam at 1 atm in the pores), CALC. Do not use the average water of a 1 mm cell.
Stages as L/L0 = exp(-B): golden B 0.128, golden brown 0.26, well browned 0.36, dark brown 0.51, very dark 0.92 (EST names).

## Colours measured on fries (HunterLab; do not mix scales between papers)

| Look | L* a* b* | sRGB (D65, CALC) | Source |
|---|---|---|---|
| Raw flesh | 57.5 -1.3 15.7 | 938A6F | Xiao 2020, Foods 9(1) 94 |
| Cooked, pale | 74.4 1.8 34.6 | D0B477 | Gikundi 2024, Foods 13(5) 652 (10 mm fries, 180 C, 8 min) |
| Golden | 64.1 5.5 39.9 | BA9654 | Gikundi |
| Golden brown | 56.8 8.9 35.7 | A9814A | Gikundi |
| Well browned | 52.4 8.4 32.5 | 9B7645 | Gikundi |
| Very dark | 31.5 5.6 15.4 | 5B4632 | Abduh |
| Nearly burnt | 17.4 4.5 9.2 | 36281E | Abduh |

## Data to check the fry simulation against

- **Colour (WUR, 10x10 mm par-fried chilled fries, palm fat).** Time to target colour 2.8: 185 C 3 min; 180 C 5.85; 175 C 5.83; 160 C 20; 140 C never. Too dark after 6 min at 185 C. FT.
  These times come partly from curves extended past the 2 to 6 min that were fried, above all the 20 min at 160 C.
- **Colour readings themselves (WUR, Figure 2, grade after 2 / 3 / 4 / 5 / 6 min).** 140 C: 2.57 2.67 2.0 2.0 1.95; 160: 2.16 2.10 2.21 2.40 2.48; 175: 2.17 2.2 2.61 2.68 2.85; 180: 2.4 2.28 2.55 2.68 2.95; 185: 2.2 3.0 3.15 3.2 3.7. FIG. **Used since P2.** The simulated darkening follows them as grade = 2.10 + 5.91 x darkening, correlation 0.92.
- **Fat (WUR, Figure 4)**, share of dry matter before frying and after 2 to 6 min: 10.7, 18.2 18.6 19.2 19.8 20.0%. FIG. The water percentages count it as weight.
- **Water, % of total mass (WUR, start 66.4%).** At 4 min: 52.3 (140 C), 48.3 (160), 45.9 (175), 47 (180), 44.5 (185). At 6 min: 49.6, 46, 41.5, 38, 38.5. FIG, some FT.
- **Dehghannya 2026, doi 10.1016/j.crfs.2026.101545.** Raw Agria 12x12x40 mm (we first noted 50), left some minutes at room temperature before weighing, sunflower oil. Water, dry basis: about 4.0 at start; at 360 s 2.5 (150 C), 1.8 (170), 1.4 (190); loss 37 / 55 / 65%, straight line in time. FT, partly FIG.
  1 mm below the surface: reaches boiling at about 35-50 s, holds about 90 / 65 / 50 s, then 123-137 C at 360 s on the lower side, 103-116 C on the upper. Centre boils at about 150 / 110 / 90 s, then about 100 C.
  The oil at the bottom of the fryer fell by 15 to 40% when the food went in, so this is not a test at constant temperature.
- **Shah 2025, doi 10.1111/1750-3841.70441.** Russet 9.5x9.5x60 mm, blanched, 180 C: dry basis 7.42 at 0, 2.75 at 1 min, 1.91 at 3, 1.83 at 5. Centre about 100 C within 100 s. FT.
- **Chan 2020, doi 10.3390/foods9020200.** 8.5x8.5x70 mm, 170 C: 77.2% to 32.4% (6 min) to 25.1% (9 min); surface 148 C at 9 min. Model values said to match Gokmen 2006. FT.
- **Gokmen 2006, J Food Eng 77:972-976.** In 150 C oil the surface stays below 120 C for 9 min; core never above 103-104 C. AB. At 170 C the surface is 148 C at 9 min (2nd). Simulated: 141 and 162 C.
- **More on browning speed (P2).** Fried potato, first order: about 130 kJ/mol (Marquez and Anon 1986, AB, does not say which temperature was used). Browning energy rises strongly below 20% water (Amrein 2006, doi 10.1021/jf060815c, AB) but falls with drying in Moyano 2002 (AB). They contradict each other, so the 94.85 kJ/mol stays.
- **Lioumbas 2024, doi 10.3390/foods13121896.** 10x12x30 mm, 190 C olive oil: just over 35% mass loss at 4 min, over 38% at 6. FT.
- **Huang 2023, doi 10.1016/j.fochx.2023.100605.** 10x10x5 mm, 170 C. Heat transfer 250 W/m2K at 10 s, 345 at 20 s, 570 at 40 s, 440 at 80 s, 313 at 160 s, 212 at 240 s. Core water 77.3% at 40 s, 62.1% at 240 s; crust 63.9% to 36.0%. FT.
- **Crust:** about 1 mm, about 80% pores, evaporation zone near 103 C, h 200-300 and up to 1200 W/m2K (van Loon 2005 thesis, edepot.wur.nl/121683). Grows with the square root of time (van der Sman & Schenk 2024, doi 10.1016/j.crfs.2024.100706). FT.

## Pan contact

- Vine 2019 (COMSOL conference poster): 15 mm thick, 22.5 mm radius slice, constant heat from below. Water lost in 900 s: 2.5 g at 3.2 kW/m2 and 3.8 g at 6.4 with oil; 2.15 and 2.95 g dry. FIG. Simulated crust about 1 mm, underside 125-130 C.
- No published colour data for pan-fried potato was found.

## Smoke and burning

- Smoke points (Wikipedia table, its books not checked): sunflower refined 252-254 C, soybean 234, corn 230-238, canola 204-230, peanut 227-232, butter 150, extra virgin olive 190.
- Starch chars above about 280 C in inert gas (Liu 2019, doi 10.3390/ma12050699). Food looks burnt from browning long before that.

## Not found

Crust thickness in mm against time; a potato browning law with water activity; charring temperature of potato; official L*a*b* for fry colour grades.
