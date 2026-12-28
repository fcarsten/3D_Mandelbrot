# Descent: what comes next

**Status: parked proposal, nothing decided or built.** The current game is on the branch `feature/descent`; its rules
are in section 7 of [DESIGN.md](DESIGN.md) there. The owner's verdict after playing: the core is good, but it lacks a
reason to care, meaningful decisions with risk and reward, and a tie between the world and the rules.

## What is missing

Measured on six random routes from the start to the bottom:

| Finding | Consequence |
|---|---|
| Every layer has 50 to 54 orbs and, above the bottom, 3 gates. From the third layer, usually 40 to 55% is river | No layer is richer, harder or stranger |
| Gates of a layer are often near twins, and nothing tells them apart | Choosing one is a coin toss |
| A layer holds about 250 energy; a dive costs 30 to 90 | Energy is not scarce |
| Running out of energy costs one layer | Little to fear |
| Gates are islands, but after the first dives far too small to see on arrival | Players never see what they looked for |

Also: zoom is locked except in dives, good flying earns nothing, and there is no ending.

## Main idea: hunt for hearts

Each gate is centred on an island, a tiny complete Mandelbrot set: its **heart**. Diving on at the same centre reaches
it, and the land announces it: twofold symmetry, then fourfold, then rings, then the island.

![One gate, from the first view to its heart](heart-dive.png)

- **Reason to care:** a visible destination. Hearts reached go into a permanent atlas, and can be shared as places.
- **Decisions:** hearts of gates in one layer can be one to four further dives away. A near, small prize or a deep,
  valuable one?
- **Immersion:** players learn to read the land and know how close they are.

**Limit:** view widths end at 10^-29. On the measured routes, no gate from depth 8 on had a heart within reach, and at
depth 7 only some did. A hunt must therefore start higher up, and gates should show whether their heart can be reached.

## Pressure and risk

| Idea | Rule |
|---|---|
| **Rising mist** (preferred) | Mist slowly fills the valleys where the orbs are, and drains energy. One more trail, or leave? |
| Bank or gamble | What is collected counts only after reaching a heart or turning back |
| Risky riches | Narrow gorges hold more energy; collisions cost some |
| Zoom as a tool | Pay energy to zoom out for an overview, or shrink to slip into a crack |
| Enemies tied to a scale | Dangerous at one size, harmless at another. Later: most work, and they need choices worth guarding |

## Suggested prototype

1. Hearts as the goal, with an atlas.
2. Gates show the depth and value of their heart.
3. Rising mist, and scarcer energy.

It succeeds if the player sometimes hesitates at a gate, and wants another trip after losing.

**To check first:** frame rate near a heart, where the land needs more iterations (about 9,000 in the example), and
whether orbs can be placed well there.

## Questions for the owner

| Question | Suggestion |
|---|---|
| Is the heart hunt the core of the game? | Yes |
| Who is the player? | An explorer charting unknown land; or a salvager, or a rescuer |
| How long is a trip? | 10 to 15 minutes |
| What does failure cost? | What was collected on the trip; the atlas stays |
