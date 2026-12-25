# Research: microwave, grill, pressure cooker and warm bath

Collected 2026-12-25 for phase P4. Labels: FT = full text read, AB = abstract only, FIG = numbers read off a figure by eye, about 3 to 5% error.

## The idea

1. **Microwave.** Waves go into the food and turn into heat inside it. In potato they lose about two thirds of their strength in the first 9 to 10 mm. They also slow down and bend towards the middle, so a small ball gets hottest at its centre. Every piece is lit from all sides by 60 spots on its surface, and pieces that stand in front of others shade them.
2. **Grill.** The oven's element glows under the roof and heats only what faces up. Everything else is the ordinary oven.
3. **Pressure.** With the lid locked, steam builds up until the valve lets it out, at about twice normal pressure. Water then boils at 120 C instead of 100. When the pressure drops, food that is hotter than 100 C boils by itself.
4. **Warm bath.** Food sealed in a bag in warm water. Heat gets in, water stays in.
5. **Firming.** Between about 50 and 80 C, an enzyme in potato changes the glue between its cells, so it softens more slowly later. Food remembers how long it was warm.

## Numbers used

| What | Value | Where from | Status |
|---|---|---|---|
| How potato slows and absorbs waves, 2.45 GHz | 60.4 and 16.2 | Shah and Takhar 2025, doi 10.1111/1750-3841.70441 | literature |
| The same for bone-dry food | 2.5 and 0 | Assumed, straight line in between | estimated |
| Share of waves bounced back inside at the surface | 0.60 | Fresnel's formula with the values above | literature |
| Smoothing of the heat pattern | 2.6 mm | Chosen by comparing with the exact answer for balls | estimated |
| Share of the power that food takes in | 1 - exp(-14.7 x litres of water) | Housova and Hoke 2002, Czech J Food Sci 20:117-124. FT. Four ovens, 11.8 to 17.8 | literature |
| Microwave power | up to 1000 W | Assumed | estimated |
| Grill, share of power radiated down | 60%, 10.5 kW/m2 on the shelf | Assumed | estimated |
| Pressure at the valve | 100 kPa above normal | Usual for home cookers. Kawaguchi: up to 2 kg/cm2 in all, 120 C | literature |
| Time for the steam to rush out | 20 s | Assumed. Opening the lid takes longer, because the water keeps boiling | estimated |
| Steam pressure at each temperature | Buck's formula | Within 0.4% of the steam tables from 20 to 120 C. The old formula was made for lower temperatures | literature |
| Heat into bagged food | 150 W/m2K | Assumed | estimated |
| Firming speed, best between 55 and 72 C | 0.105 per minute | Set so that 10 minutes at 70 C halve the softening speed, as in Sato 2016, FSTR 22(2):193, doi 10.3136/fstr.22.193. FT | estimated |
| The most that firming can slow softening | 77% | Same paper, after 7 hours | literature |

## Published experiments used as checks

| Source | What | Label |
|---|---|---|
| Mie's exact solution for a ball in waves from all sides | Heat pattern in balls of 19 and 40 mm radius, calculated by us | calculation |
| Deivasigamani, MSc thesis, University of Guelph | 15 baby potatoes, 445 g, 774 W, in one, two and three layers. Times to 100 C, firmness | FT, FIG |
| Kirmaci 2015, thesis, University of Georgia | Frozen fries in an oven that heats by radiation, walls 294 to 369 C, twelve runs. Water, temperatures | FT, FIG |
| Food Science and Technology Research 29(3), J-STAGE FSTR-D-22-00181, Table 1 | Potato warmed at 1, 2, 5 and 10 C per minute, then boiled. Softening speed | FT |
| Shibukawa and Suzuki 1985, J Cookery Sci 18(1):58 | 150 g of potato in a pressure cooker, 3 minutes plus 5 of standing, as soft inside as steamed, softer outside, about half the time | AB |

Two tests are not independent of the numbers above: the ball pattern was used to choose the smoothing, and Sato's ten minutes at 70 C to set the firming speed.

## Known weaknesses

- **Shading is too weak.** The waves are 12 cm long and bend around things in ways this method cannot follow. Only their straight-line shadow is counted.
- **Large pieces get too hot in the middle**, 3.5 times the average instead of 2.1 in a ball of 80 mm.
- **Pieces under about 20 mm** can catch waves much better or worse than their size suggests. Not simulated.
- **How much food absorbs does not change with temperature** here. One study gives a formula (Peng 2024, doi 10.1109/LMWT.2024.3493234), but it only makes sense up to about 40 C.
- **Steam pressure inside food is not simulated.** Microwaved potatoes were measured at 104 to 110 C inside. Ours stop at 100 until they are dry, so they stay firmer.
- **The hot spots of a real oven, and its turntable, are left out.** Waves arrive equally from all sides.
- **No published temperature curve for potato under a home grill could be opened.** The grill rests on physics and on Kirmaci's radiant oven.
- The dish in the Guelph experiment is only roughly known, so how the potatoes lay is our assumption.
