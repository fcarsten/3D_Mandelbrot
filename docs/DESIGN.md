# 3D Mandelbrot Flyer: solution design and implementation plan

Status: agreed design, 2026-12-28. **M0 complete**; measurements in
[M0-RESULTS.md](M0-RESULTS.md). **M1 complete**. **M2 complete**.
**M3 built**, waiting for the owner's test flight.

## 1. Verdict

Feasible, at zero cost, on Windows 11. Reference PC: RTX 4070, i7-13700K, 32 GB.
The program is meant to be shared, so quality scales down to lesser GPUs (section 6).

| Decision | Choice |
|---|---|
| Engine | Godot 4.8 .NET (MIT licence), Forward+ renderer, **Vulkan** driver |
| Languages | C# for the app and maths, GLSL compute for fractal generation |
| Height | **Distance estimate × iteration-count modulation** (section 2) |
| Detail | GPU-generated geometry clipmap, centred on the aircraft |
| Zoom | Direct control, separate from flying (section 3) |
| Depth | At least 10^12× magnification; M0 already rendered past 10^28×, via perturbation |

## 2. Terrain

### 2.1 Why not plain iteration count

The view zooms in without limit, so terrain must look like terrain at *every* scale. A prototype
measured slopes around one boundary point (1 = 45°, median over a 384×384 window):

| Window width | Smooth iteration count / 100 | Distance estimate `d` | `d · f(ν)` |
|---|---|---|---|
| 1 | 0.3 | 1.5 | 1.4 |
| 10^-2 | 18 | 1.6 | 1.4 |
| 10^-4 | 11,000 | 1.1 | 1.3 |
| 10^-6 | 1,000,000 | 1.1 | 1.3 |
| 10^-10 | 10,000,000,000 | 1.1 | 1.3 |

Iteration-count height becomes vertical walls as you zoom, and no fixed gamma or log curve fixes
that at all depths. Distance estimate shrinks along with the view, so slopes stay constant.

### 2.2 Height formula

    d = 2 |z| ln|z| / |dz/dc|                     distance estimate at escape
    ν = n + 1 - log2( ln|z| / ln R )              smooth iteration count, R = 10^6
    H = ± k · d · f(ν),   f(ν) = 1 + a · sin(2πν / p)

Start with k = 0.6, a = 0.35, p = 4. The gradient of ν grows like 1/d, so multiplying by d
cancels it. **Any** smooth, bounded `f` is therefore safe: terraces, cliffs and ripples can all be
driven by iteration count without breaking at depth. This keeps the original idea (iteration count
shapes the ground) and is the main tuning knob for style.

- **Water level:** a small level proportional to the view floods the lowest land, so filaments become
  rivers and lagoons and the finest noise is hidden.
- **Set interior:** H = 0, drawn as deep water. Points wrongly classed as interior because of the
  iteration limit have tiny `d`, so their true height is near 0 anyway and they do not pop visibly.
- **Far exterior:** soft-clamp `d`, otherwise the land rises forever outside |c| > 2.
- **Colour:** palette lookup on ν (log-compressed or cyclic), blended with slope and `d`. Colour is
  independent of height, so palettes can change live.

### 2.3 Orientation

![Preview](terrain-preview.png)

Prototype renders. Top: **valley** (+), bottom: **ridge** (−). Left: 10^-2 view, right: 10^-7 view.

- **Valley (default):** the set is sea level, land rises between its filaments. Gives a
  skyline and cover to fly around, at every depth.
- **Ridge:** the set is a plateau, with basins between filaments. Shows spirals more clearly, but
  the horizon is flat.

It is one sign in the shader, so both ship as a live toggle.

The speckle along the filaments is undersampling in the prototype. The app needs band-limiting:
fade modulation and palette cycling where `d` is smaller than about two grid cells, and supersample
those cells when GPU time allows.

## 3. Zoom

Flying and zooming are **separate controls**. Flying keeps the scale; the zoom buttons scale the world
around the viewer. Holding both gives a dive.

- **Everything is measured in view units:** speed, height, fog. Controls feel the same at any depth.
- **Height** never changes the zoom. It is held above the general lie of the land, not above sea level.
- **Zooming out never lowers the drone into the mist.** Height is held above the land, so low above a hill the
  drone would otherwise sink as the hill shrinks into the sea. It stops at `Rules.SafeHeight` above the
  water: 10 units, or twice the mist height if that is more. Flying lower by choice remains possible.
- **Zooming in stops** where no coast is in reach, over open land or water, because nothing finer exists
  there. The display says so.
- **Growing hills:** endless zoom means every hill starts as nothing and grows, which cannot be avoided.
  Tall hills are drawn lower (`Terrain.Flatten`, slider "Tame tall hills"), so growth slows with size and
  the skyline stays calm. Snow and rock follow properties of the terrain, not height in the view, so they
  stay in place ([comparison](hill-growth.png), top without, bottom with). Water and beaches still follow the view: new land rises from the sea near the focus.
- **Limits:** the full set down to a view width of 10^-29, a magnification of 3·10^29. Beyond that the
  exponent range of 32-bit GPU floats runs out (see M5).

### Mist

A layer of mist over the sea, at a fixed height in the view. Land emerges from it while zooming in, which
hides hills while they are still small. Two sliders: amount (0 is off and uses the shader without mist)
and height. Calculated per pixel from the line of sight in `terrain.gdshader`, only on terrain.

The billows use the noise octaves of the surface texture. An octave changes its index each time the scale
doubles, so drift speed and weight must depend on its size and never on its index. The `smooth` test
checks this.

### History: focus zoom

M2 first zoomed by flying towards an automatically chosen focus point. In use, zooming directly while
flying at constant scale felt more natural, so the focus was removed. It is in the git history (commit
f8e90a9), including the search for intricate boundary points, and may be useful for gates in a game.

### What 10^12× means

- If the view is 100 m wide, the complete set is 10^14 m wide, about eleven times the diameter of
  Neptune's orbit.
- Holding zoom gives 10× about every 2.9 s, so 10^12× takes about 35 s.

### Implementation

Grid levels have cell sizes that are powers of two in the complex plane, so their data stays valid
while zooming: the grids are only stretched, and a finer level is added when needed. Nothing is rescaled
in a jump. The viewer stays at the render origin and the world moves. Position is a 256-bit fixed-point
number (`BigComplex`). The perturbation reference (section 5)
follows the viewer and is renewed in the background.

## 4. Level of detail

A **geometry clipmap**: nested square grids around the aircraft, each with twice the cell size of
the one inside it. Resolution follows distance, which is what "sharper as you get closer" requires.

- 512×512 samples per level, about 16 active levels; at 8 bytes per sample that is about 34 MB.
- Cells align to a fixed power-of-two grid, so samples stay valid as you move.
- Moving refreshes only the newly exposed strips. Zooming in adds a finer level and drops the
  coarsest; zooming out does the reverse.
- Clearance above ground also selects the finest level, so skimming low stays sharp without
  changing the zoom.
- Until a level is ready, the next coarser one is shown, then detail morphs in.
- Heights are stored in units of the level's own cell size, so 32-bit floats suffice at any depth.

Speed is proportional to s, so the number of refreshed samples per second is bounded at any depth.
Iterations per sample still vary by place and generally rise with depth.

**Chosen over** a quadtree of cached tiles, which suits revisiting places but has more seams,
bookkeeping and variable memory. It remains the fallback.

## 5. Computing the fractal

| Cell size | Method |
|---|---|
| down to about 10^-6 | Direct iteration, 32-bit GPU floats |
| everything smaller | Perturbation: one high-precision reference orbit on the CPU (`BigInteger` fixed point), 32-bit offsets per sample on the GPU, with rebasing to avoid glitches |

The 4070 runs 64-bit floats at 1/64 of its 32-bit rate, and some GPUs have no 64-bit support at all.
Perturbation needs only 32-bit on the GPU, and M0 measured it 2 to 6 times faster.
**The 64-bit path is therefore dropped** from the app and kept only in the benchmark. Below about 10^-30,
offsets need an extended exponent; bilinear approximation, which skips iterations, is optional.

- **Frame budget:** work is cut into small tiles, with a target of about 3 ms per frame. This also
  avoids the Windows GPU timeout. Long orbits save their state and resume in a later frame.
- **Skips:** closed-form test for the main cardioid and period-2 disc; periodicity check elsewhere.
- **Iteration limit:** adapts per level, based on how many samples escape near the limit.

## 6. Architecture

    Pilot ─> PilotInput ─> World.Step (60 per second) ─> state between two ticks ─> Terrain, camera, HUD
                             │        ^                                                │
                             v        └────────── CPU height query (collision) ────────┘
                        GameMode (rules) ─────────── read by ───────────> GameView (display)

| Component | Responsibility |
|---|---|
| `Mandel.Core` (plain C#, no Godot) | Deep position and scale, reference orbits, CPU evaluation, height formula |
| `Mandel.Engine` (plain C#, no Godot) | `World`, players, `Flight`, ticks, reading and writing state, `GameMode` |
| `Mandel.Games` (plain C#, no Godot) | Rules of each game |
| `GameHost` | Runs a game on this computer and displays it; the same for all games |
| `Terrain` | Levels in use, dirty strips, job priority, frame budget |
| `fractal.glsl` | Writes `d` and ν on the main rendering device, with no read-back to the CPU |
| `terrain.gdshader` | Vertex displacement, level morphing, normals, palette, water, fog |
| `Pilot`, `DroneCamera`, `Hud` | Gamepad, keyboard and mouse; chase and cockpit view; flight data and markers |

- **Collision** evaluates the height formula directly on the CPU at a few points around the
  aircraft. No Godot physics terrain is needed, and there is no GPU read-back delay.
- **Drone model:** kinematic. Tilt gives acceleration, plus drag, yaw, climb and auto-level, with an
  altitude-hold assist. Gamepad first (an Xbox-type pad is connected
  and detected), keyboard and mouse supported.

### Engine and games

Single player first, with multiplayer kept possible, and one engine for trying several game ideas.

- **Fixed ticks.** The world advances 60 times per second, whatever the display does. The display blends
  between the last two ticks; only the view direction is newer, so that turning feels immediate.
- **One entrance.** Players act only through `PilotInput`, a small value that can come from a gamepad,
  a test or a network.
- **State is data.** `World.Write` and `World.Read` cover everything. This serves for saved games and for
  other computers. Unit tests check that a copy is identical and that damaged data is rejected.
- **Absolute places.** Each player has their own deep position *and scale*. A player who zoomed out 8 times
  further appears 8 times as large.
- **Rules apart from display.** A game consists of a `GameMode` (rules, no graphics) and a `GameView`. The engine
  refers to neither; a unit test enforces this.

**Plan for several computers.** Each computer flies its own drones and sends their state; the host runs the
rules and sends the world. The reason: drones collide with the ground exactly as drawn, and that
depends on the grids around each viewer. It also makes flying free of network delay and does not require
identical floating-point results. The price is that players could cheat, which is acceptable among friends.
If the game moves a drone, its `Jumps` count rises and the host's state wins. A unit test runs two worlds
that exchange only bytes, with a delay.

**Not built yet:** network transport, joining a game, smoothing of late remote drones, sending only
changes. `ComputedGround` gives heights without any graphics, for enemies or a server; it differs
slightly from the drawn grids.

### Flight

| | Calm | Sport |
|---|---|---|
| Height | Held above the land; climbs over obstacles by itself | Level flight; land growing with the zoom lifts the drone along |
| Obstacles | Cannot hit any | Slides along with a slight bounce, gamepad rumbles |
| Top speed | 16 units per second, more with height | 32 |
| Letting go | Stops soon | Coasts |
| Turning | Slides briefly, drag soon ends it | Carves: the path follows 90% of the turn (`FlightStyle.Grip`) |

The drone banks into turns, more with speed (up to half of top speed) and turn rate, and the other way when flying backwards.
The lean is appearance only; how far the path follows the nose is set by the grip.

The display calls a unit a metre: the view is 100 m wide at any depth.

### Looks

A look is a data preset: palette, light, sky, fog, water and height-formula settings. **Natural** is
the first and the default. Others (psychedelic, neon night, monochrome relief) are added as presets.

### Hardware and sharing

| Tier | Example | Intent |
|---|---|---|
| Minimum | Dedicated GPU, 6 GB, GTX 1660 class | 1080p, 60 fps, reduced detail |
| Recommended | RTX 3060 class | 1440p, 60 fps |
| Reference | RTX 4070 | 1440p high detail, VR |

These are targets to verify, not measurements. Integrated GPUs are best effort.

- Presets vary grid size, compute time per frame, supersampling and maximum depth. A short
  benchmark on first start picks one.
- Release as a zip on GitHub or itch.io, both free. The export bundles the .NET runtime.
- An unsigned `.exe` triggers a Windows SmartScreen warning. Code signing usually costs money, so
  the zero-cost release documents the warning.
- Include Godot's MIT licence notice and those of its bundled libraries.

### Why Godot

| Option | Assessment |
|---|---|
| **Godot 4.8 .NET** | Free with no conditions; compute shaders, C#, OpenXR, input, audio and UI built in |
| Unity / Unreal | Capable, but licence terms and heavier tooling; built-in terrain is no use here |
| Custom (Silk.NET, wgpu) | Most control, but UI, audio, VR and game systems must all be built |

### Setup facts, checked 2026-12-28

- Godot 4.8 needs .NET SDK 10 or later. SDK 11 and the .NET 10 runtime are already installed.
  Only Godot itself has to be downloaded.
- New Godot projects default to **D3D12** on Windows. This project must select **Vulkan**, whose
  driver enables the 64-bit shader floats used by the benchmark.
- The integrated Intel GPU has none, so the app itself must not depend on them.

## 7. Implementation plan

Each milestone ends in something runnable. Do not start the next until the exit test passes.

**M0. Risk spike (done)**
Project, git repository, Vulkan. One compute shader (32-bit and 64-bit) feeding one displaced mesh.
*Exit:* heights appear without read-back; GPU matches CPU reference; iteration rates recorded for
32-bit, 64-bit and perturbation, and the deep-zoom method chosen.

**M1. Terrain look**
Free camera at fixed scale, live sliders for k, a, p, palette, fog and valley/ridge. Water, normals,
band-limiting. Check slopes at 10 or more varied locations.
*Exit:* you like the look at three or more very different depths.
*Status:* done, look approved. Slopes at 13 places, from width 3 to 10^-25: median 0.25 to 1.2, 99th percentile 1.6 to 2.7.
At 1280×720 on the reference PC every place holds the monitor's 144 Hz.

**M2. Zoom and clipmap (done)**
Deep position, power-of-two rescaling, nested levels, strip updates, morphing, frame budget.
*Exit:* continuous dive from the full set to 10^12× at 1440p on the reference PC, 60 fps or better, no visible seams or
rescale jumps. 144 fps is the stretch target.
*Status:* done. The first version, with focus zoom, dived from the full set to 10^12× in a 2560×1440 window
at the monitor's 144 Hz: 99% of frames under 7.1 ms, worst 14.8 ms, finest detail never late. The current
version gives 7.1 ms and 10.0 ms at 1280×720, and holds to 3·10^29×.

**M3. Drone (first playable version)**
Flight model, collision, gamepad and keyboard, chase and cockpit cameras, HUD.
*Exit:* fly from orbit to a chosen spiral, clear the hills on the way, and
back out again, without using any debug control.
*Status:* built. An automated pilot passes this with both styles, using only the player's controls and
guidance: 14 to 17 s to "Spiral, near" (20,000×) and 11 s back. Not yet confirmed by hand.

**M4. Polish and package**
Bookmarks, guided tour, extra looks, quality presets, minimap, wind and motor audio, settings, exported `.exe`.
*Exit:* runs on at least one other Windows 11 PC, without development tools.

**M5. Deeper zoom** (beyond 10^12×, if M2 shows it is worth it)
Perturbation exists since M0. Remaining: extended exponents below 10^-30, CPU collision at depth.
*Exit:* matches high-precision CPU reference samples; smooth dive past 10^25×.

**Later, in either order** (game concepts: [GAME-IDEAS.md](GAME-IDEAS.md))
- **Game:** ring races, "find this minibrot" navigation, scale-based enemies (they shrink to follow
  you), depth limits as fuel or pressure. Fixed coordinates make challenges shareable as a short code.
- **VR:** Quest 3 connected to the PC by Link or Virtual Desktop. Godot has OpenXR built in. Needs 90 fps in stereo, cockpit reference and comfort options.
  Eye separation must scale with `s`, so the world feels consistently sized.

### Testing

- Unit tests on `Mandel.Core`: known points, position arithmetic, CPU against high precision.
- GPU against CPU samples at fixed locations and depths.
- A scripted flight that records frame times and screenshots, run at every milestone.

## 8. Risks

| Risk | Response |
|---|---|
| Large interior areas cost full iterations | Interior skips and time-slicing in M2 |
| Shimmer along filaments | Band-limiting, multisampling; judged in M1 |
| Detail arrives late in fast dives | Coarse fallback and morphing; cap zoom speed if a level is late |
| Godot's compute API limits batching | Isolated behind the clipmap's job interface; tested in M0 |
| Deep terrain feels repetitive | Depth-dependent palette, light and `f(ν)`; bookmarks to varied regions |
| Zoom in VR causes discomfort | Cockpit frame, vignette, capped zoom rate |
| Players get lost | Minimap, magnification readout, "return to surface" control |

The slope table covers one location and the focus test eight, all computed on the CPU. GPU speed is measured
for single grids only; frame-rate targets for the full clipmap are goals, not results.

## 9. Decisions

| Topic | Decision |
|---|---|
| Orientation | Valley, with live toggle |
| Zoom | Direct control, separate from flying and altitude |
| Depth | Aim for 10^12×, then judge look and speed |
| Look | Natural first, others as presets |
| Input | Gamepad first, keyboard and mouse supported |
| VR | Quest 3 through the PC, after the first playable version |
| Players | Single player first; engine prepared for several, see "Engine and games" |
| Audience | Shareable; Windows 11, dedicated GPU |

## Sources

- [Godot 4.8 C# requirements](https://docs.godotengine.org/en/4.8/tutorials/scripting/c_sharp/c_sharp_basics.html)
- [Godot 4.8 Vulkan driver source](https://github.com/godotengine/godot/blob/4.8-stable/drivers/vulkan/rendering_device_driver_vulkan.cpp)
- [Godot compute texture demo](https://godotengine.org/asset-library/asset/2764)
- [Perturbation methods, R. Munafo](https://www.mrob.com/pub/muency/perturbationmethods.html)

Prototype: `prototype/proto.py` (slope table) `prototype/view.py` (previews)
and `prototype/zoom.py` (focus test); needs NumPy and Pillow.
