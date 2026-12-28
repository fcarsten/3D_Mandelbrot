# Game ideas

Brainstorm, 2026-12-28. The leading candidate is **Descent**, the action RPG.
Decided: single player first, but multiplayer stays possible. All games share one engine, so several
ideas can be tried; see "Engine and games" in [DESIGN.md](DESIGN.md).

## What makes this world special

Ideas are worth more if they use something only this world has:

- **Zoom is a real dimension.** Every place contains endless smaller places, down to 3·10^29×.
- **It is the same for everyone.** A short coordinate describes a place exactly, so challenges can be
  shared without a server.
- **It has real structure.** Spirals with countable arms, and hidden mini-Mandelbrots ("islands"), each
  with its own number, the *period*. The code can already find islands.
- **Scale is relative.** Something can be a giant at one depth and a speck at another.

## Descent: an action RPG where zoom is the dungeon

*Owner's idea, a variation of Island Hunter.*

Players gather energy by defeating monsters and finding treasure, and spend it to zoom in, the
equivalent of going down a dungeon level. Descending may only be possible at special spots, which could
later be guarded.

### Core loop

1. Arrive on a layer: a landscape at a fixed scale.
2. Explore, fight and collect energy.
3. Find a gate, a special spot where descent is possible.
4. Later: defeat its guardian.
5. Spend energy to dive through the gate to the next layer. Enemies are tougher, rewards better.

### How it fits the world

| Game element | In this world |
|---|---|
| Dungeon level | A band of zoom. At 100× per descent there are about 14 layers, at 1000× about 9 |
| Gate | An island or the eye of a spiral: findable by computation, and the same for all players |
| Loading screen | None. The descent is a real, continuous dive |
| Choosing a path | Each layer has several gates, leading to truly different places |
| Level number | The island's period could set the theme, difficulty or guardian |
| Returning | Zooming out is cheap or free, so the way back to a base is always open |

### What already exists

- Flying already keeps the scale fixed, which is how a layer would be played. Only the zoom buttons
  would have to depend on gates and energy.
- An automatic dive towards a point existed until commit f8e90a9 and could return for gates.
- The island finder can place gates. Island Hunter's sonar would be a natural way to search for them.
- Collision heights are available on the CPU, so enemies can move on the ground without extra GPU work.

### Consequences

- Free zooming would be **switched off** in this mode, or limited to a small range. It should remain
  as a separate free-flight mode.
- A layer needs an edge, since the land goes on forever. Possible: energy drains with distance from
  the entry gate, or haze and storms close in.
- Combat needs enemies, effects, sound and balancing. It is by far the largest item here, and free
  artwork must be found or generated in code.
- Land looks similar at many depths. Layers need their own palette, light, water level and enemies to
  feel different.

The current proposal for the next step is in [DESCENT-NEXT.md](DESCENT-NEXT.md).

### Open questions

1. Does the player fly a drone, control a character on the ground, or both?
2. Is energy only for descending, or also health, weapons and shields? One shared pool forces
   interesting choices.
3. What happens on defeat: lose energy, return to the last gate, or start over?
4. What carries over: equipment, skills, a collection?
5. Does descending cost more with depth, and is there a goal at the bottom?
6. Are enemies tied to one scale, or can some follow you through a gate?

### Smallest useful test

No combat: energy orbs to collect, three gates per layer, a sonar to find them, and an energy cost to
dive. If searching and diving are already fun, monsters will add to it. If not, they will not save it.

## Other ideas

### Exploration

- **Island Hunter:** find islands with a sonar that pings faster as you approach. Each has its own
  period, which makes a collection.
- **Postcards:** you see a picture and must find where it was taken. Similar spirals are natural
  decoys. Friends can exchange codes.
- **Expedition:** depth costs fuel and islands refill it. How deep can you get, and can you return?

### Skill

- **Dive Racing:** rings lead through canyons and down through scales. Race ghosts of earlier runs, or
  a daily coordinate that is the same for everyone.
- **Canyon Run:** score for flying low and fast through river valleys.

### Action

- **Scale Combat:** enemies live at different depths. Zoom out and a giant becomes harmless; dive into
  a crack and it cannot follow.
- **Rising Tide:** the sea keeps rising and only diving deeper reveals new land.

### Calm

- **Zen Flight:** an autopilot tour with music driven by the terrain. Well suited to VR.

## Comparison

Effort is a rough judgement relative to the other ideas.

| Idea | Uses the zoom | Effort | Needs the drone (M3) |
|---|---|---|---|
| Descent (action RPG) | Core | Very high | Yes, or a character |
| Island Hunter | Core | Low | Yes |
| Postcards | Core | Low | Yes |
| Expedition | Core | Low | Yes |
| Dive Racing | Core | Medium | Yes |
| Canyon Run | Little | Low | Yes |
| Scale Combat | Core | High | Yes |
| Rising Tide | Core | Medium | Yes |
| Zen Flight | Core | Low | No |

## How they combine

Several ideas are building blocks of Descent, so it can grow in playable steps:

1. **Island Hunter:** sonar and gates.
2. **Expedition:** energy as the cost of depth. Together with step 1, this is the smallest useful test.
3. **Scale Combat:** the first enemies.
4. **Guardians, equipment and progress:** the full action RPG.

Each step is a game in itself, and stopping after any of them still leaves something worth playing.
