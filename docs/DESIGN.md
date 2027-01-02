# 3D Mandelbrot Flyer: design

How the program works and why. Setup and commands are in the [README](../README.md), GPU speeds in
[MEASUREMENTS](MEASUREMENTS.md), game concepts in [GAME-IDEAS](GAME-IDEAS.md), open work in [TODO](TODO.md).

## 1. Decisions

| Topic | Decision |
|---|---|
| Platform | Windows 11, dedicated GPU. Shared as a zip, under the MIT licence; costs nothing to build or run |
| Technology | Godot 4.8 .NET (MIT licence), Forward+ renderer on **Vulkan**, C#, GLSL compute shaders |
| Height | Distance estimate × iteration-count modulation (section 2) |
| Orientation | Valley: the set is the sea, land rises around it. Ridge is available as an option. Each keeps its own mist, off for ridges at first, as it hides the land below them |
| Look | Natural by default, others as presets |
| Start | Straight into Courier, the main game, standing on the pad of a settlement. The menu with all games is for development (`menu`) |
| Zoom | Direct control, separate from flying and from height (section 3) |
| Depth | View width 4 to 10^-29, a magnification of 3·10^29 |
| Players | Single player first. Multiplayer must stay possible |
| Games | One shared engine, several games on top of it (section 6) |
| Input | Gamepad first, keyboard and mouse supported |
| VR | Quest 3 through the PC, later |

## 2. Terrain

### Height

    d = 2 |z| ln|z| / |dz/dc|                     distance estimate at escape
    ν = n + 1 - log2( ln|z| / ln R )              smooth iteration count, R = 10^6
    H = ± k · d · (1 + a · sin(2πν / p))          + valley, - ridge

`d` shrinks along with the view, so slopes stay the same at every depth. The iteration count alone cannot
serve as height: its slopes grow without limit and turn into vertical walls when zooming in. As
a factor it is harmless, because the gradient of ν grows like 1/d. **Any** smooth, bounded function of ν
could replace the sine.

- `k` is steepness, `a` terraces, `p` terrace spacing; all are sliders.
- **Water level** is a small height in view units. It floods the lowest land, so that filaments become
  rivers and the finest noise is hidden. The inside of the set is deep water.
- **Far outside the set** `d` levels off, otherwise the land would rise forever.
- **Tall hills are drawn lower** (`Rules.Flattened`, slider "Tame tall hills"). Endless zoom makes every
  hill grow from nothing; this slows the growth down with size.
- **Detail finer than the grid** is averaged out (`TerrainShape.SmoothedHeight`).

![Valley above, ridge below](terrain-preview.png)

### Appearance

Colour follows ν, so palettes can change without touching the height. Snow and rock also follow properties of the
terrain, not the height in the view, and therefore stay in place on a hill while zooming. Water, beaches
and mist follow the view. A look (`Look.cs`) is a set of colours, sky and light.

**Surface** (`terrain.gdshader`). `bumps` returns the height and slope of a relief made of the noise octaves below. Every octave is
equally steep, so the surface looks alike at every scale. It tilts the normals only. Layers in the rock follow the iteration count, with finer ones towards the shore, so they stay in
place while zooming. The sky is a shader (`sky.gdshader`), which also lights the land and is mirrored in the water.

**Rocks and ledges** (`Crags.cs`, `shape.glsl`) are part of the height, so collisions match. They are noise on the lattice of
the plane, in sizes from about 1/2 to 1/60 of the distance to the shore. So they belong to a place, not to a scale, and finer ones
appear towards the shore without end. Whole-number arithmetic makes both versions agree. Tunnels do without them.
Small ledges are as steep as large ones, and each finer grid adds some. So rock, grass, snow and plants follow the steepness of
the large ones only, which all grids near the drone show alike (`steady` test); otherwise the land would change on approach.

**Plants and stones** (`Scatter.cs`, `scatter.glsl`, `scatter.gdshader`) stand on lattices of the plane, too. While zooming, a lattice grows out of the
ground as the previous one shrinks. In each frame a compute shader finds place,
height and chance of growth, and passes on only those that may be in view or cast a shadow into it (indirect drawing). That takes
less than 0.1 ms. They are decoration: nothing collides with them.
Whether something grows is read from one grid that covers all of its lattice, not from the finest, or plants would vanish on
approach (`stay` test). Conifers and snow share the same regions of iteration counts, broadleaf trees take the rest, and autumn colours come in rings
around the set. Below a height of about 60 pixels, trees and bushes have a simple shape with a
fraction of the corners. So that the change is not seen, it is made from the detailed shape: each corner of that also has a place for the
view from far away (`CUSTOM0`), where most leaves and twigs have no size and a few are large. The detailed shape starts out like
this and unfolds until the plant is twice as large on the screen (`unfold` test). Small leaves and needles are cut out of larger faces, close by only.

**Water** is opaque for the engine; `terrain.gdshader` works out what lies below. It follows the line of sight, bent by the waves, to
the ground in the height grid, and mixes sand, light patterns and the colour of the water by the way the light has travelled.
Water outside the set is at most as deep as the water level, 0.4 m. It is drawn deeper than that, and the set itself deeper still,
so that it stands out in dark blue.

**Clouds** (`clouds.gdshaderinc`) are one field of noise octaves tied to the plane. The sky draws it as a volume, by steps along the line
of sight, at half the resolution; the land takes its shadows from it, and the haze its shafts of light. So all three fit together, and
clouds move past while flying. They stay 300 m above the drone, so nobody flies into them. "Cloud quality" is the number of
steps.

**Time of day** (`Daylight.cs`, `GameHost.ShowTime`). The sun moves as on a day in late spring at 48 degrees north, a day taking 24
minutes by default; the sun sets at about 19:10. The moon is always full, opposite the sun and a little higher, so that one of them is up at
any time. One light serves both, as its shadows are expensive: it changes over at dusk, when neither shines. Clouds catch the sun
longer than the land. At night, light of a fixed blue colour replaces most of the light from the sky, as the land would be black
otherwise, and the eyes of the dragonfly are headlights. Stars turn with the sky. Looks with a light of their own (Neon night, Relief model) have no
time of day. A game may make the time part of its rules (`GameMode.Hour`), as Courier does for its daily
contract; otherwise each display has a clock of its own. Tests stop the clock.

**Mist and haze** (`mist.gdshaderinc`) are the same for land and plants. Whatever stands on the land needs them, or it seems to float.

**Waves** are noise octaves tied to the plane, like those below. Waves are at most 0.3 m high, less than the
least height of a drone, and calm at the shore.

**Noise octaves** give the ground, the waves and the mist their texture. They are tied to the plane. An
octave changes its index each time the scale doubles, so nothing may depend on the index, only on the
size, or the pattern jumps while zooming (`smooth` test). Ground seen from close by, as when standing, gets four finer octaves; pixels
farther away skip them.

**Mist** lies over the sea at a fixed height in the view and hides hills while they are small. It is
calculated per pixel along the line of sight, on terrain only. Amount 0 uses a shader without it.

## 3. Zoom and scale

Flying keeps the scale; zooming scales the world around the drone. Everything is measured in **units**: a view is
100 units wide at any depth, and the display calls a unit a metre. Speed, height and mist therefore feel the
same everywhere.

- **Position** is a 256-bit fixed-point number (`BigComplex`), together with a scale (`Viewpoint`). The drone is always
  at the origin of the 3D scene, and the world moves.
- **Zooming in stops** where no coast is in reach, over open land or water, because nothing finer exists
  there. The display says so.
- **The limit of 10^-29** comes from the exponent range of 32-bit GPU floats.

## 4. Level of detail

`Terrain` is a geometry clipmap: 9 nested square grids of 512×512 cells around the drone, each with twice
the cell size of the one inside it.

- Cell sizes are powers of two in the complex plane, so samples stay valid while zooming: grids are only stretched,
  a finer one is added and the coarsest dropped, or the reverse.
- Textures wrap around. Moving computes only the newly exposed strips.
- Flying low adds finer grids. They stay for some seconds after climbing, or they would come and go over every hill.
- Until a grid is ready the next coarser one is shown; then detail fades in. Grids blend into the coarser one
  towards their edge, so that no seams show.
- Heights are stored in cells of their own grid, so 32-bit floats suffice at any depth.
- While a new outermost grid is still being computed, the finer ones are drawn without it, so there is always land.
- The work per frame is capped (`MaxBudget`). This keeps far away from the time after which Windows resets
  the graphics driver.

## 5. Computing the fractal

The GPU uses **perturbation**: one high-precision orbit on the CPU, and 32-bit offsets per sample on the GPU, with
rebasing. The orbit's reference point must stay near the viewer (`ReferenceTracker`); it is renewed in the background.
64-bit GPU floats are slower and not available everywhere, so only the benchmark uses them. Points in the
main cardioid and the period-2 disc are skipped.

**Collision** evaluates the same formulas on the CPU at a few points, with the same grid, blending and
smoothing as drawn, so the drone touches exactly what is visible (`sync` test). Nothing is read back from the
GPU.

## 6. Engine and games

    Pilot ─> PilotInput ─> World.Step (60 per second) ─> state between two ticks ─> Terrain, camera, HUD
                             │        ^                                                │
                             v        └────────── CPU height query (collision) ────────┘
                        GameMode (rules) ─────────── read by ───────────> GameView (display)

| Component | Responsibility |
|---|---|
| `Mandel.Core` | Position and scale, orbits, CPU evaluation, height formula, island finder |
| `Mandel.Engine` | `World`, players, `Flight`, ticks, reading and writing state, `GameMode` |
| `Mandel.Games` | Rules of each game |
| `game/Engine` | `GameHost` runs any game on this computer; terrain, camera, HUD, input, `GameView` |
| `game/Games` | Display of each game |

The three `Mandel.*` libraries do not refer to Godot, and the engine does not refer to any game. A unit test
checks both.

Besides `Step`, a `GameMode` can limit the scales a player may zoom to (`ZoomRange`), take over the controls (`Steer`),
for example for an automatic dive, and let a wind carry players along (`Wind`). All three run where the drone is flown.

Other features for games: a start standing on the ground (`StartPoint.Standing`), a scale that can always be returned to (`ZoomRange.Open`), a fixed shape of the
land (`Tuning.LockLand`), areas without plants (`Scatter.Clearings`), things on the land in its mist and light (`GameView.Materials`), a list of choices
(`ChoicePanel`), and warnings (`Hud.Warn`) and dangerous areas on the round map (`MapView.Dangers`).
Whatever a game searches for by calculation, such as places for settlements, is found by the host alone and kept as state, as the last digit may differ between
computers.

- **Fixed ticks.** The world advances 60 times per second, whatever the display does. The display blends
  between the last two ticks; only the view direction is newer, so that turning feels immediate.
- **One entrance.** Players act only through `PilotInput`, a small value that can come from a gamepad,
  a test or a network.
- **State is data.** `World.Write` and `World.Read` cover everything, for saved games and other computers.
- **Every player has their own position and scale.** A player who zoomed out 8 times further appears 8 times
  as large.

### Multiplayer

Not built, but the structure follows this plan: each computer flies its own drones and sends their state; the
host runs the rules and sends the world.

- Drones collide with the ground exactly as drawn, which depends on the grids around each viewer. Hence
  the owner of a drone has to simulate it.
- Flying is free of network delay, and results need not be identical to the last bit on all computers.
- Players could cheat. That is acceptable among friends.
- When the game moves a drone, its `Jumps` count rises, and the host's state wins.
- What follows from the time alone, such as weather and time of day, is computed in `GameMode.Advance` on every computer, so it goes on
  between two messages of the host.
- Each player has a lasting `Key`, a random number in `user://saves/player.id`, besides the number in the session. The game keeps what
  belongs to those who leave, under their key, and gives it back when they return. Only the host knows the keys, as whoever knows one
  can take the place of its owner.
- Loading a saved game is the same: everybody in it has left, and those who are there join again. So any of the players can go on alone.
  If the game knows nobody who is there, the first one takes the place of who saved, so a file can be moved to another computer.

A unit test runs two worlds that exchange only bytes, with a delay. Missing: network transport, joining,
smoothing of late drones, sending only changes. `ComputedGround` gives heights without graphics, for
things away from every camera or for a server; it differs slightly from the drawn grids.

### Flight

| | Calm | Sport |
|---|---|---|
| Height | Held above the land; climbs over obstacles by itself | Level flight |
| Obstacles | Cannot hit any | Slides along with a slight bounce, gamepad rumbles |
| Top speed | 16 units per second, more with height | 32 |
| Letting go | Stops soon | Coasts |
| Turning | Slides briefly | Carves: the path follows 90% of the turn |

The numbers are in `FlightStyle.cs`.

- **Zooming keeps the height above the land** in both styles. Land that grows lifts the drone along.
- **Zooming out never lowers the drone into the mist.** Low above a hill, it would otherwise sink as the hill
  shrinks into the sea. It stops at `Rules.SafeHeight`. Flying lower by choice remains possible.
- **Banking** in turns is appearance only. It grows with speed and turn rate, and is reversed when flying backwards.

### Landing

`Landing.cs` is part of the flight model, so landing works in every game and for several players. Pressing down at the lowest
height, slow and with the stick released, starts it. `DroneState.Phase` is then Landing, and Landed when the body is
`Craft.Stand` above the ground.

- **Where:** not on water, nor on slopes above 0.7 (35 degrees). A standing drone accepts slopes up to 1, as zooming changes the
  ground below it; if the ground gets steeper or sinks into the sea, the drone flies again.
- **Looking around** does not turn a standing body. `Twist` is its direction relative to the view and fades out after taking off.
- **Taking off without a leap:** `Sunk` says how much lower than the usual least height the drone is, and shrinks gradually.
- In sport style, gentle ground does not push sideways while the pilot presses down; the drone would slide downhill forever.

### Dragonflies

`Craft.cs` lists the vehicles and what their size means for flight: height above the ground, reach of the legs, room needed in
tunnels, agility, camera distance. Top speeds are equal, so that players stay together. The choice is part of `PilotInput` and
`DroneState`, so others see it. A game fixes the craft with `GameMode.FixedCraft`; only free flight leaves the choice. Changing
to a larger one near the ground raises it smoothly.

`DragonflyShape` and its two kinds, `SmallDragonfly` and `LargeDragonfly`, build the meshes from calculated shapes
(`MeshMaker.cs`), without model files. `Dragonfly.cs` moves either of them from the state alone. The designs are in
[VEHICLES.md](VEHICLES.md).

- **Large one:** head and chest are smooth blends of ellipsoids, found by searching the surface along rays, as in the sketch. Places on
  an eye are given as angles around the middle of its window, so that glass, frames and the edge of the hull fit exactly.
- **Cockpit view:** the camera sits at the eyes of the pilot, who is hidden then, while the head, frames and passenger stay visible.
  The panes are drawn only from outside, so the view is clear. The small one has no cockpit and disappears. Frames and post of the
  windows exist twice: strong ones for the looks from outside, slim ones to look through.
- **Instruments** (`Instruments.cs`): speed, attitude, height above the ground, zoom, heading, time, and whether the craft lands or why it
  cannot. They are drawn into a picture of their own at 30 Hz, only while the pilot sits in front of it. The dials spread small
  values, as heights and speeds reach from a few metres to hundreds. The stick follows the tilt.
- **Fitting the cockpit:** sliders behind F4 (`CockpitFit.cs`) move eyes, view and panel. The built-in places were found with them by the owner. Sitting
  down, and after a jump, the pilot looks 27 degrees down, so that the instruments are in sight; outside, the earlier angle returns.
- **Shadows of the wings** made the whole cockpit flicker in its view. There, invisible copies cast them instead, moved 3.5 m along the
  light past the craft: as sunlight is parallel, the shadow on the ground is the same. It is missing only on ground nearer than that.

- **Legs** follow real dragonflies. Hips sit close together behind the head. In flight the thighs point back and the shins forwards
  again below them. Standing, the front feet are before the head, the middle ones to the side, the long hind legs reach back, and
  knees are high. Bones have a fixed length; each foot looks for the drawn ground below it, and the knee follows from hip and foot.
  The legs come half out when the drone is slow and close to the ground.
- **Wings** beat at 7 to 13 strokes per second, those of the large one at 4 to 8, far slower than real ones, which a display could not show. The pairs beat against each
  other when hovering and nearly together with full power. They rest flat and slightly forwards.
- **Head** turns to where the pilot looks, that of the large one only a little. **Tail** bends in turns and when climbing. The body springs on its legs on touching down.
- Drones of other players stand on a plane given by their state, as their ground may not be known here.

### Map

`MapView` shows the surroundings from above, for every game: off, small or large (key N, D-pad up; on by default only in
the tunnels). The drone is in the middle and its heading points up. The map is a lens: the distance is
`reach · r · (r² + m²)^(k/2)`, scaled to be `reach` at the rim, for a radius r. The scale is even within m = 0.05 and shrinks
towards the rim. Shapes are squeezed along the radius by 1 + k everywhere; an exponential lens squeezes them by 5 near the rim, which
turns distant land into rings. "Map lens" is 5 · k, with 0 for one scale everywhere, "Map reach" the distance at the rim. The textures of
the grids start again beyond their edges, so both grids mixed at a place must reach it, or land from the other side appears. `map.gdshader` reads the grids of the terrain, choosing the
level by the size of a pixel, so no fractal has to be computed. That limits the reach to a few kilometres. What games mark
in the HUD also appears on the map, at the rim if it is further away.

### Pictures and videos

Videos (`Capture.cs`, `VideoFile.cs`) are MP4 with H.264 at up to 60 pictures per second, written by Media Foundation: it is part of
Windows, so nothing has to be shipped, and it uses the encoder of the graphics card. A compute shader turns the picture into the
encoder's format, which is fetched two or three frames later without waiting. Above a height of 1440 pixels videos are scaled down.
A change of the window size ends a video.

## 7. Descent

The goal is to get as deep as possible. A game consists of **layers**, each a landscape at one fixed scale.

| Element | Rule |
|---|---|
| Energy | At most 100, starts at 25. Drains by 0.5 per second, or 4 when more than 240 m from the entry |
| Orbs | 5 energy each, in trails along the rivers, so collecting means flying low. Return after 90 seconds |
| Gates | Up to three per layer, 50 to 240 m from the entry. Visible once a player has been within 60 m |
| Sonar | Always pings, faster and higher near a gate. An active ping costs 5 energy and shows all gates for 6 seconds |
| Dive | At a gate, holding zoom in. Costs 30 energy plus 5 per depth. About 6 seconds, up to 100 times deeper |
| No energy | Back to the entry of the layer above, with 25 energy |
| Bottom | After about 13 layers the number format ends. There are no more gates |

- **Everything follows from the entry point** of a layer, so the same dive leads to the same place for everyone.
  Players in the same layer share its orbs and gates.
- **Gates are islands**, found by `Nucleus`. A step of 100 times passes them long before they fill the view:
  islands within islands have periods that multiply and would soon need too many iterations.
- Layers are computed in the background during the dive, in a few tenths of a second.
- Each layer has its own look.
- `DescentBot` plays through the normal controls, for tests.

Not included yet: enemies, guardians, choice of start, saving a game, and a stored record. Orbs do not move if the
terrain sliders are changed during a game.

## 8. Roam

An experiment: the player stays on the ground, and zoom is the way to travel. Zoomed out, a few steps cover great
distances; zoomed in, there is detail to explore. There is no goal yet, only the destinations of free flight.

- **Zooming stretches the land only sideways** (`Rules.Plateau`): `H' = P · q · (1 + 0.35 · q · sin(2πν / 3))` with
  `q = H / (H + P)`. Away from the shore, this depends only on the place, not on the scale.
- **Near the shore, land still rises** up to the plateau. Without new relief there, the world would become an empty
  plain after a few zoom steps. Zooming in 100 times changes land more than about 60 m from the shore by less than
  3 m, land beside it by up to the height of the plateau.
- **Rock at the foot of the hills, grass above, no snow line** (`materials` test). A hill shrinks when zooming out, so a
  snow line at a fixed height would cross it, and one tied to the iteration count would draw stripes around it. The
  "Snow" slider is 0 here by default; higher values cover whole regions. Only sand and rock move, along with the shore.
- **Style "Ground"** (`FlightStyle.Hover`): 1.2 m above land or water, no climbing, zoom 1.75 times as fast as in flight.
  The game fixes the style (`GameMode.FixedStyle`).
- **The sliders have their own defaults and file** (`Tuning.Profile`), so other games keep their terrain.

![Before and after zooming in 8 times](roam.jpg)

## 9. Tunnels

An experiment: the relief hangs upside down above a flat floor, and players walk or fly below it. There is no goal yet,
only the destinations of free flight. Two menu entries, on the ground and flying, share one class (`Tunnels`).

- **Ceiling** (`Rules.Cave`): `C · (1 − (H / W)²)`, with C = 9 m, W = 10 m and H the raw height, which grows with the
  distance to the set. Rivers and shores become tunnels about 20 m wide, hills become solid rock. Zooming in keeps the
  size of the tunnels, so wide ones split into new, finer ones.
- **Inside the set** there is solid rock as well (`Rules.Solid`, slider "Rock inside the set"), ending in cliffs.
  It is taken from the grids with cells of about 1.2 m (`Rules.RockCell`), on all detail levels alike. So tiny copies of
  the set average out instead of becoming thin poles, and larger ones grow down from the ceiling. Without it, the inside is a wide, bare hall.
- **Inside or not** is decided by the derivative when the iterations run out: it stays bounded inside and explodes at the
  edge (`EDGE` in `fractal.glsl`). Few points still differ between CPU and GPU; `sync` allows for one of the
  25 samples around a grid point.
- **Walls push back** (`Flight.KeepInTunnel`): where headroom falls below 1.9 m, the drone is moved towards the middle
  of the tunnel, or to the nearest open place where a cliff closed over it, and its body is kept 1 m from walls. The same rule carries it along when zooming moves the walls. If there is no way out, the move or zoom
  is undone.
- **Walls can be switched off** for testing (`Buttons.Ghost`, key G). Drone and camera then pass through rock, and may rise
  above the ceiling; the floor stays. It is part of the pilot's input, so it holds for one player only, and a multiplayer
  game with something at stake has to filter it out in `GameMode.Steer`. Switched on again inside rock, the walls put the
  drone into the nearest tunnel.
- **Light** (`CaveLights`): a headlight, dimmed in front of walls, and up to 28 lamps below the ceiling at places fixed
  in the plane, on lattices that fade in and out with the zoom. Lines of equal iteration count glow, so that distant
  walls can be made out. No lamp casts shadows, so light passes through rock.
- **The camera** comes closer where it would be in the rock or would lose sight of the drone.
- **Lines and shading on walls** (`on_wall` in `terrain.gdshader`): a grid cell spans several metres of a steep wall, too coarse
  for straight triangles, which would make the lines jagged. So each pixel finds its exact place on the wall from its height,
  and reads the grids there with a cubic curve. Not at the cliffs around the inside of the set.

![On the ground, and flying](tunnels.jpg)

## 10. Speed

| | |
|---|---|
| Reference PC | RTX 4070, i7-13700K, 1440p at 144 Hz |
| Measured there | Dive from the full set to 10^12× at 1280×720: median 6.9 ms (the limit of the screen), 99% of frames within 7.4 ms, usually one of 16 to 30 ms, detail never late. GPU time at rest 4.5 to 6 ms, at 2560×1440 8 to 11.5 ms; there, clouds cost up to 2 ms, clear water 1.4 ms, plants 0.5 ms |
| Target, minimum | GTX 1660 class, 6 GB: 1080p, 60 fps, reduced detail. Not verified |
| Target, recommended | RTX 3060 class: 1440p, 60 fps. Not verified |

Only the reference PC has been measured. Integrated GPUs are best effort.

### Quality levels

`Quality.cs` has five levels. The highest is the full picture; the lowest needs about a quarter of its time. Lowering the resolution alone would
not do, as the triangles of the land cost as much as the pixels ([MEASUREMENTS](MEASUREMENTS.md)). So the levels also differ in:

- **Land:** all but the highest draw every second grid point, a quarter of the triangles. Colours and light still come from the full
  grids. The drone stands on the full ones, too; close by, its cells
  are only 5 to 20 cm wide, so the difference is small.
- **Shadows:** each shadow map draws all the land again. Four maps, two, or none.
- **Smoothing of edges, shading of corners, light between slopes, reflections, steps through the clouds.** The resolution goes down to half, with
  texts always sharp. Plants change to their simple shape earlier, as they have fewer pixels.

**The automatic choice** measures for 1.5 seconds at a time. It goes down if fewer than 57 pictures per second are shown and the graphics card
is the reason, by several levels at once if need be, and up if the card needs less than 9 ms. Both values together matter, as a card with little to
do slows down to save power. A level that was too slow is tried again after the card has been idle for a while, longer each time, so that the
picture does not go back and forth. The level found is stored for the next start. It does not change during a video. Tests always use the highest
level, unless `quality=` says otherwise.

**Land is computed faster or slower** depending on whether frames arrive in time. What counts as late follows from the refresh rate of the
screen; with a fixed limit, screens with 60 Hz would always get the slowest.

## 11. Roadmap

| Step | Content | Status |
|---|---|---|
| M0 to M2 | Technology, look, endless zoom | Done |
| M3 | Drone, cameras, HUD, engine for games | Done |
| Courier | Main game: deliveries, daily contract, emergencies, treasures, one tank ([idea](Courier-Game-Idea.md), [prototype](COURIER-PROTOTYPE.md)) | Steps 1 to 3 built: ten settlements, tank, several parcels, map of the world |
| Descent | First step: energy, gates, sonar | Built, parked; replaced by Courier as the main game |
| Roam | Ground-bound, zoom as fast travel | Experiment, to be judged by playing |
| Tunnels | Below an upside-down landscape | Experiment, to be judged by playing |
| Graphics | Free flight as good-looking as possible: plants, water, clouds, time of day, dragonflies, landing | Built |
| Tech demo | Map, pictures and videos, quality levels, full screen, package for Windows | Built, to be tried on other PCs |
| M4 | Bookmarks, more settings, wind and wing sound | Later |
| VR | Quest 3 by Link or Virtual Desktop; 90 fps in stereo, eye distance in units, comfort options | Later |

### Package

`packaging/package.ps1` makes a zip that runs without installation and contains the .NET runtime, a read-me for players, and the licences
of this program, Godot, .NET and their libraries. An unsigned `.exe` triggers a SmartScreen warning; signing costs money, so the read-me
explains it. The demo is complete when it has run on another Windows 11 PC.

## 12. Risks

| Risk | Response |
|---|---|
| Deep terrain feels repetitive | Palette, light and `f(ν)` that depend on depth |
| Weaker GPUs | Quality levels, chosen automatically (section 10). Not yet tried on one |
| Zoom in VR causes discomfort | Cockpit frame, vignette, limited zoom rate |
