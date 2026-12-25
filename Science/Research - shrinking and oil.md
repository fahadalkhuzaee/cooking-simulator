# Research: shrinking and oil

Collected 25 December 2026 for potato phase P1. FT = read in the full text, AB = abstract only, CALC = worked out here from published numbers, EST = estimated or fitted here. Articles marked PubMed were retrieved from PubMed.

## Shrinking: what was measured

- **Thick discs.** Işık, MSc thesis, Middle East Technical University, 2015, Tables B.1 to B.3. FT. Cylinders 58 mm wide, 20 mm thick, 80% water, sunflower oil 180 C. After 4 / 8 / 12 / 16 / 20 min: volume lost 14 / 23 / 27 / 32 / 28%; water 76.0 / 75.6 / 74.4 / 72.6 / 68.7% of weight; oil 2.2 / 2.5 / 2.7 / 2.9 / 3.3% of weight. Crust pores 48 to 79%.
- **Small blanched pieces.** Huang 2023, [doi 10.1016/j.fochx.2023.100605](https://doi.org/10.1016/j.fochx.2023.100605), PubMed. FT. 10 x 10 x 5 mm, 170 C: volume lost 48 / 52 / 53 / 54 / 55 / 63% after 40 to 240 s. Heat transfer was worked out with the size of the fried piece, not the raw one.
- **Crisps.** Zheng 2020, [doi 10.1016/j.heliyon.2020.e05834](https://doi.org/10.1016/j.heliyon.2020.e05834). FT. 1.6 mm slices, 165 C, 4 min, under 2% water: 5.05% narrower, 74% pores, 0.393 kg oil per kg of solids. CALC: volume lost 47% if the pores include the space that oil fills, 11% if not.
- **Strips.** Salehi 2021, [doi 10.1002/fsn3.2583](https://doi.org/10.1002/fsn3.2583), PubMed. FT. 1 cm, 180 C, 1 to 12 min: seen from above, 11.7% smaller on average. Not simulated yet.
- **Fries.** van Loon, thesis, Wageningen 2005, [edepot.wur.nl/121683](https://edepot.wur.nl/121683). FT. Quotes another study: only 5 to 10% smaller, and only in the first stage.
- **Drying in air.** Nowak 1998, AB: shrinks until about a tenth of the water ratio is left. Hot-air-dried potato has 2% pores, freeze-dried 67% (Krokida and Maroulis, quoted in Trans ASABE 25(5):719-724).
- Volume falls mainly because water leaves, and can rise again late (Costa 2001, AB). Hotter oil and thicker pieces leave more pores (Krokida 2000, [doi 10.1016/S0260-8774(99)00143-0](https://doi.org/10.1016/S0260-8774(99)00143-0), AB).

The studies disagree widely: 5 to 10% for fries in one, half the volume in 40 s in another.

## Shrinking: what the simulation does (EST)

- Each cell shrinks by the volume of the water it has lost. When **45%** of its water is left it has gone stiff. It keeps that size, and further water leaves pores.
- 0.45 was chosen so that a crisp ends at the volume Zheng found. The thick discs then came out right too, but they were in view when choosing, so they are not independent proof.
- The whole piece is drawn in evenly: every side moves inward by the same distance, so a slice gets thinner but hardly narrower. Flat faces stay flat. Real fries also bend, puff up and blister. That is not simulated.
- Heat and water have a shorter way through thin, dried food. Oil meets the smaller surface.
- Water movement changed from 6e-10 to **4e-10 m2/s** at 50 C. The old value had made up for food that did not shrink. The new one is at the low end of Rahman and Kumar 2011 (3.93 to 8.63e-10, shrinkage included, AB) and suits the drying slab best.
- Browning at 150 C went from 2.3e-4 to **2.5e-4 1/s**, to meet the same single point as before (golden after 5.84 min at 177.5 C).

## Oil: what was measured

- **Factory fries fried again.** Schuten 2004, WUR report 023. FT. Fat gained, kg per kg of dry matter including the fat: 140 C 4 min, 175 C 4 min, 185 C 4 min, 185 C 3 min went from 10.7% to 18.6 / 19.1 / 19.4 / 18.5%. CALC: 0.109 / 0.116 / 0.121 / 0.107 kg per kg of fat-free solids. Time matters, oil temperature hardly does.
- **When it enters.** Jia 2017, [doi 10.3390/ijms18122700](https://doi.org/10.3390/ijms18122700). FT. 8 x 8 x 60 mm, 170 C, 6 min: 0.464 kg per kg of fat-free solids. 37% went in while frying, 60% after lifting out, 3% stayed on the surface.
- Yang 2020, [doi 10.1016/j.fochx.2020.100095](https://doi.org/10.1016/j.fochx.2020.100095), PubMed. FT. Only about a tenth went in while frying. Thicker oils give more.
- van Loon: finished fries hold 9 to 9.7% oil and 52 to 53% water, almost all the oil in the crust. FT.
- Dehghannya 2026, [doi 10.1016/j.crfs.2026.101545](https://doi.org/10.1016/j.crfs.2026.101545). FT. Sticks wiped after frying: 0.10 to 0.18 kg per kg of dry matter after 6 min, less in hotter oil.
- Moreno and Bouchon 2008, [doi 10.1111/j.1750-3841.2008.00669.x](https://doi.org/10.1111/j.1750-3841.2008.00669.x), AB: conclusions change with what the oil is divided by. So always compare on the same basis.
- CALC: divided by surface, the six studies give 0.05 to 0.16 kg of oil per m2.

## Oil: what the simulation does (EST)

1. While food is under hot oil, steam keeps most oil out. Oil fills **7%** of the pores.
2. When food is lifted out, a film of **0.07 kg/m2** clings to it.
3. As the crust cools below 100 C, steam in the pores turns back to water. The falling pressure draws the film in, and the oil spreads through neighbouring pores.
4. Food going back into the oil returns whatever is still on its outside.

Both numbers were fitted together to Schuten, Jia and the METU discs. Oil weighs 867 kg/m3 at 100 C here.

## Left out

- The heat that the oil itself carries into the food.
- Thicker or older oil, draining time, shaking and paper towels.
- Oil that puffs up or blocks the crust.
- Oil on its own does not colour the food.
