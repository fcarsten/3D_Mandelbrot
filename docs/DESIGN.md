# 3D Mandelbrot Flyer: solution design and implementation plan

Status: agreed design, 2026-12-28. **M0 complete**; measurements in
[M0-RESULTS.md](M0-RESULTS.md). **M1 complete**. **M2 built**, awaiting the
owner's verdict on how it flies.

## 1. Verdict

Feasible, at zero cost, on Windows 11. Reference PC: RTX 4070, i7-13700K, 32 GB.
The program is meant to be shared, so quality scales down to lesser GPUs (section 6).

| Decision | Choice |
|---|---|
| Engine | Godot 4.8 .NET (MIT licence), Forward+ renderer, **Vulkan** driver |
| Languages | C# for the app and maths, GLSL compute for fractal generation |
| Height | **Distance estimate × iteration-count modulation** (section 2) |
| Detail | GPU-generated geometry clipmap, centred on the aircraft |
| Zoom | Flying *towards a focus point* zooms into it; altitude is only for flying (section 3) |
| Depth | At least 10^12× magnification; M0 already rendered past 10^28×, via perturbation |

## 2. Terrain

### 2.1 Why not plain iteration count

Flying towards a point zooms into it, so terrain must look like terrain at *every* scale. A prototype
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

## 3. Focus zoom

Zoom depends on **horizontal distance to a focus point**, not on altitude.

- **Focus point P:** the spot you are flying towards, snapped to the nearest part of the set's
  boundary, where the endless detail is. A marker shows it in the world and on the HUD.
- **Scale s:** proportional to the horizontal distance from the drone to P. Halve the distance and
  the world doubles in size around you. P is never quite reached; new detail keeps unfolding.
- **Everything is measured in s:** speed, altitude, drone size, fog. Holding the stick forward
  gives a steady exponential zoom. Flying away from P zooms back out.
- **Altitude** is a free control for clearing hills and choosing a view. It never changes the zoom.
  It is held above the general lie of the land, not above sea level: hills grow while zooming, and a
  fixed height above the sea felt like sinking.
- **Growing hills:** endless zoom means every hill starts as nothing and grows, which cannot be avoided.
  Tall hills are drawn lower (`Terrain.Flatten`, slider "Tame tall hills"), so growth slows with size and
  the skyline stays calm. Snow and rock follow properties of the terrain, not height in the view, so they
  stay in place ([comparison](hill-growth.png), top without, bottom with). Water and beaches still follow the view: new land rises from the sea near the focus.
- **Limits:** the full set down to a view width of 10^-29, a magnification of 3·10^29. Beyond that the
  exponent range of 32-bit GPU floats runs out (see M5).

### Why snapping is needed

On a smooth hillside there is nothing to find, and the hill grows without limit relative to the
drone. At the boundary, hill heights shrink in step with s. Tested at eight random start points,
diving from s = 10^-2 to 10^-10:

- Snapping reached the boundary in 5 to 10 steps, moving about half to 0.7 of the distance estimate.
- Terrain in view had a median height of 0.2 to 0.5 s and a maximum of 3 to 4.5 s, at all depths.
  So obstacles stay the same apparent size, and climbing over them always works.

The simple snap favours sharp tips. M2 should also offer spirals and minibrots as snap targets.

### Changing focus and cruising

- **Acquire:** fly forward for a third of a second with no focus within about 25° of the view, and a
  new one is chosen ahead. Otherwise the focus stays, so flying backwards zooms out.
- **Direct zoom:** the shoulder buttons move towards or away from the focus without steering.
- **Lock / release button:** lock keeps the current focus. Release gives *cruise*: constant scale,
  for exploring sideways.
- **No jumps:** s changes only through movement, `d(ln s)/dt = (rate of change of distance) / distance`,
  plus a slow drift towards its ideal value. Switching focus therefore never jolts the view.

These rules are a starting point to tune by playing in M2.

### What 10^12× means

- If the view is 100 m wide, the complete set is 10^14 m wide, about eleven times the diameter of
  Neptune's orbit.
- Closing at half the focus distance per second gives 10× every 4.6 s, so 10^12× takes about a
  minute of steady flight.

### Implementation

Grid levels have cell sizes that are powers of two in the complex plane, so their data stays valid
while zooming: the grids are only stretched, and a finer level is added when needed. Nothing is rescaled
in a jump. The viewer stays at the render origin and the world moves. Position is a 256-bit fixed-point
number (`BigComplex`). P is also a natural reference point for perturbation (section 5).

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

    Input ─> Flight model ─> Deep position + scale ─> Clipmap manager ─> GPU compute jobs
                  ^                                                          │
                  └── CPU height query (collision)      Terrain shader <── texture arrays

| Component | Responsibility |
|---|---|
| `Mandel.Core` (plain C#, no Godot) | Deep position, focus and scale, reference orbits, CPU evaluation, height formula, flight models |
| `Clipmap` | Levels in use, dirty strips, job priority, frame budget |
| `fractal.glsl` | Writes `d` and ν on the main rendering device, with no read-back to the CPU |
| `terrain.gdshader` | Vertex displacement, level morphing, normals, palette, water, fog |
| `IFlightModel` | Drone first; plane or free-fly later |
| UI | HUD, terrain tuning panel, bookmarks, settings |

- **Collision** evaluates the height formula directly on the CPU at a few points around the
  aircraft. No Godot physics terrain is needed, and there is no GPU read-back delay.
- **Drone model:** kinematic. Tilt gives acceleration, plus drag, yaw, climb and auto-level, with an
  altitude-hold assist. Gamepad first (an Xbox-type pad is connected
  and detected), keyboard and mouse supported.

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

**M2. Focus zoom and clipmap**
Focus snapping, lock and cruise, deep position, power-of-two rescaling, nested levels, strip updates, morphing, frame budget.
*Exit:* continuous dive from the full set to 10^12× at 1440p on the reference PC, 60 fps or better, no visible seams or
rescale jumps. 144 fps is the stretch target.
*Status:* built. Automated dive from the full set to 10^12× in a 2560×1440 window: 50 s, median frame 6.9 ms
(the monitor's 144 Hz), 99% under 7.1 ms, worst 14.8 ms, finest detail never late. Still to be judged
by flying: smoothness of motion, seams, and how the focus is chosen.
*Not done:* minibrots as focus targets. The finder prefers boundary points with intricate surroundings.

**M3. Drone (first playable version)**
Flight model, collision, gamepad and keyboard, chase and cockpit cameras, HUD.
*Exit:* fly from orbit to a chosen spiral, clear the hills on the way, and
back out again, without using any debug control.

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
| Detail arrives late in fast dives | Coarse fallback and morphing; cap closing speed if a level is late |
| Godot's compute API limits batching | Isolated behind the clipmap's job interface; tested in M0 |
| Deep terrain feels repetitive | Depth-dependent palette, light and `f(ν)`; bookmarks to varied regions |
| Focus picks the wrong spot | Visible marker, manual lock, several snap types; tuned in M2 |
| Zoom in VR causes discomfort | Cockpit frame, vignette, capped zoom rate |
| Players get lost | Minimap, magnification readout, "return to surface" control |

The slope table covers one location and the focus test eight, all computed on the CPU. GPU speed is measured
for single grids only; frame-rate targets for the full clipmap are goals, not results.

## 9. Decisions

| Topic | Decision |
|---|---|
| Orientation | Valley, with live toggle |
| Zoom | By approaching a focus point; altitude independent |
| Depth | Aim for 10^12×, then judge look and speed |
| Look | Natural first, others as presets |
| Input | Gamepad first, keyboard and mouse supported |
| VR | Quest 3 through the PC, after the first playable version |
| Audience | Shareable; Windows 11, dedicated GPU |

## Sources

- [Godot 4.8 C# requirements](https://docs.godotengine.org/en/4.8/tutorials/scripting/c_sharp/c_sharp_basics.html)
- [Godot 4.8 Vulkan driver source](https://github.com/godotengine/godot/blob/4.8-stable/drivers/vulkan/rendering_device_driver_vulkan.cpp)
- [Godot compute texture demo](https://godotengine.org/asset-library/asset/2764)
- [Perturbation methods, R. Munafo](https://www.mrob.com/pub/muency/perturbationmethods.html)

Prototype: `prototype/proto.py` (slope table) `prototype/view.py` (previews)
and `prototype/zoom.py` (focus test); needs NumPy and Pillow.
