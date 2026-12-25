# Cooking Simulator

A cooking simulation tool where the result comes from physics, not from a script. Cut a potato into any shape, boil, steam, bake, grill, microwave, air-fry, pan-fry or deep-fry it, and see how heat and water move through that exact shape.

**[Open it in your browser](https://fahadalkhuzaee.github.io/cooking-simulator/)** (desktop computer with a mouse recommended)

![Two potato cubes in boiling water, opened to show the heat inside](images/heat-inside.png)

> ## Made by AI
> The code, the simulation, the interface and the text of this project were written by **Claude**, an AI model made by Anthropic, using Claude Code. A person chose the goals and directed the work.
>
> AI makes mistakes. The code and the science have **not** been checked by an independent expert. Do not rely on this tool for food safety: a simulated temperature says nothing about whether real food is safe to eat.

## What it does

- **Cut, scoop and peel** freely. Weight is counted exactly, so nothing appears or disappears.
- **Cook** in a pot, a pan, an oven with a grill, an air fryer, a steamer that locks into a pressure cooker, a microwave or a warm bath. Heat, water loss, shrinking, oil uptake, crust, softening and browning are calculated through the food on a 1 mm grid.
- **Measure** with a heat view, a look inside, up to four thermometers, a comparison table and graphs.
- **Repeat** nine ready-made experiments, such as equal weights in three shapes.

## How accurate is it?

Boiled cubes up to 30 mm became tender within about 6% of published times, a 40 mm cube 10% late. Other comparisons are worse: fries keep roughly the right amount of water (typically within a tenth of what they started with in the two best-controlled studies), but thin slices in oil dry much too slowly and small pieces shrink too little. In an oven, dry or steamy, the weight lost is within about 2% of the raw weight, but in very hot air the middle warms too slowly. One number of the air fryer was fitted to one published experiment; another machine lost twice as much weight. In the microwave a single layer of small potatoes heats about as fast as measured, but potatoes in the shade of others heat too fast and stay too firm. The pressure cooker saves less time than published, and nothing could be found to check the grill against. Simulated oil is good to about a factor of two, because the published studies differ that much. All comparisons, including the misses, are in [Science/Validation.md](Science/Validation.md). The research notes behind the numbers are in the same folder.

For now it only simulates potato, and it does not predict taste. More foods and more ways of cooking are planned, one step at a time.

## Controls

| To do this | Do this |
|---|---|
| Look around | Right mouse drag to circle, wheel to zoom, middle mouse drag to slide |
| Choose a tool | 1 hand, 2 knife, 3 scoop, 4 peeler, 5 thermometer |
| Move food | Drag it with the hand |
| Cut | Draw a line across the food with the knife |
| Go to the stove, the oven or the microwave | V |
| Undo | Backspace |
| Save, load | F5, F9 (kept in your browser, on your computer) |

The browser version needs a recent Chrome, Edge, Firefox or Safari. It uses one processor core, so with a lot of food the 60× clock runs slower than 60×; the screen tells you when that happens. The results are the same.

## Build it yourself

Open the `Game` folder with Unity 6000.7.1f1, then choose `Cooking Simulator > Build Web Version` or `Build Windows Game`. The web version needs Unity's Web Build Support.

## Not affiliated

This is an independent project. It is not connected to the commercial video game of the same name or to its publisher.
