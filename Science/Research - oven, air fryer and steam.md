# Research: oven, air fryer and steam

Collected 2026-12-25 for phase P3. Labels: FT = full text read, AB = abstract only, SR = seen only in a search result, FIG = numbers read off a figure by eye, about 3 to 5% error.

## The idea

Three things act on the surface of food in hot air, all at once:

1. **Moving air** brings heat. Thin pieces get it faster than thick ones.
2. **Walls** radiate heat. At 200 C this is worth roughly as much as gentle moving air.
3. **Water vapour** crosses the air at the surface. If the food's surface has a higher vapour pressure than the air, water leaves and cools it. If the air holds more, steam turns to water on the food and gives it a great deal of heat. One formula does both, so steaming is not a special case.

This is why steam at 100 C cooks faster than dry air at 200 C at first, and why cold food gains weight in a steamer.

## Numbers used

| What | Value | Where from | Status |
|---|---|---|---|
| Heat from air flowing past a piece | Whitaker's formula | As printed in Somashekar 2020, Lund University MSc thesis, record 9027397. FT | literature |
| Air speed in an air fryer | 2.85 m/s | Coria-Hernandez 2023, doi 10.1002/fsn3.3617. FT. Li 2025, doi 10.1016/j.foodchem.2025.143664, tested 1.8 to 5.0 | literature |
| Hot air that reaches the food in an air fryer | 2.5 litres per second | **Fitted** to Dong 2022, doi 10.3389/fnut.2022.889901, Table 1 | estimated |
| Air speed in a fan oven | 1.0 m/s | Chosen to give about 16 W/m2K, SR | estimated |
| Water that stays on food in steam | 0.085 kg/m2 | Worked out from Yamada 2002, Figure 5. FIG. The rest runs off | literature |
| Water through potato skin | 2.8e-10 kg/(m2 s Pa) | Worked out from a potato storage figure, from memory, not opened | estimated |
| Radiated heat taken in by food | 0.95 | Usual textbook value, not opened | estimated |
| Steam under a steamer's lid | 95% | Assumed | estimated |
| Oven and air fryer power, warm-up, losses, leaks | see `KitchenData.cs` | Assumed. Air fryer: 3 minutes to 200 C, Coria-Hernandez 2023 | estimated |

## Why an air fryer dries fries so slowly

With as much 180 C air as they could use, simulated fries were far drier after 12 minutes than real ones. Dong's 300 g of fries and Coria's 100 g both took in only about 330 W by our arithmetic, though one load is three times the other. So it is the air that runs out of heat, not the fries that are slow. Limiting the air flow, and letting the top layer have the hot air first, gave the right amount of water and roughly the right colour with one fitted number.

## Published experiments used as checks

| Source | What | Label |
|---|---|---|
| Yamada, Sugiyama and Shibukawa 2002, J. Home Econ. Japan 53(4):331-337, doi 10.11428/jhej1987.53.331 | Potato discs 50 x 20 mm, 10 C, in an oven at 100 to 250 C with 0, 58 or 85% steam. Weight change at 5, 10 and 15 minutes, heating speed of the middle and edge. Heat transfer 62 W/m2K, measured by the authors | FT, FIG |
| Dong 2022, doi 10.3389/fnut.2022.889901 | 300 g of frozen 9 x 9 mm fries in an air fryer, 180, 190 and 200 C, 12 to 24 minutes. Water and lightness | FT |
| Somashekar 2020, Lund University, record 9027397 | Peeled 10 mm fries hung in a convection oven, 100 and 120 C, 3 m/s | FT, FIG |
| Coria-Hernandez 2023, doi 10.1002/fsn3.3617 | 100 g of fries in an air fryer that stirs them, 200 C, 8 minutes | FT |
| Wilson 2002 | Whole potatoes in an oven: 15 to 20% lost after 60 minutes. Oven temperature and size unknown | SR, so only a loose check |

Dong and Coria-Hernandez were found through PubMed.

## Left out, on purpose, for now

- **Frozen food.** Ice is not simulated. In the comparison with Dong the fries start as cold as the heat needed to thaw them makes up for.
- Steam streaming off food pushes hot air away a little. Not included.
- Opening the oven door, and water dripping back into the steamer.
- Fries in a basket shade each other by height only, not by how tightly they lie.
- Skin is taken as pricked or split: boiling steam gets out freely. A sealed potato that bursts is not simulated.
