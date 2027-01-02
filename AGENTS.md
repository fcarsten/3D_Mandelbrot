# AGENTS.md

Guidance for AI agents and people working in this repository.

## Project

A Windows 11 program for flying a drone through a 3D Mandelbrot landscape with near-endless zoom, and
an engine for several games in that world. Read `docs/DESIGN.md` before making design decisions; it holds
the decisions, the reasoning and the roadmap. `docs/GAME-IDEAS.md` holds game concepts, and
`docs/MEASUREMENTS.md` GPU speeds.

## Safety rules for this PC (highest priority)

This is the user's main PC. **Operational stability comes first.**

- **Heavy load is fine.** Using a lot of RAM, CPU and GPU is acceptable, even if it slows other things
  down.
- **Risking a crash or reboot is not.** Do nothing that may crash or restart the computer. This includes
  GPU jobs long enough to trigger a driver reset, exhausting memory, and driver or firmware
  changes.
- **No internet content without explicit user consent.** Do not download and install, or execute,
  anything from the internet unless the user has agreed to it. This includes programs, scripts,
  NuGet, pip and npm packages, and Godot add-ons. Ask before adding or updating a dependency.
- **No system configuration changes without explicit user consent.** This includes the registry,
  environment variables, services, drivers, power and display settings, global tool settings, and
  anything needing administrator rights.
- **Deleting, moving and renaming files:** use `git rm` and `git mv`. Anything else needs the owner's consent first, including
  system commands, scripts that delete, `git clean`, `git reset --hard`, and discarding uncommitted changes.
  - Exception: files that the agent or the project's own scripts created in `out/tmp/`, `build/` or the agent's scratch folder.
    Name those by their full path, without wildcards or variables that could be empty.
  - Always check that whitespace and other special characters in file and path names are handled and escaped properly.
  - Check for junctions and symbolic links that could cause unintended changes to files or directories outside the project.

## Stack

- Godot 4.8 **.NET** build, C# on .NET 10, GLSL compute shaders. Zero cost: add no paid tools,
  assets or services.
- Godot lives in `tools/godot/` (not in git). See `README.md` for setup.

## Layout

| Path | Content |
|---|---|
| `src/Mandel.Core/` | Plain C# maths. Must not reference Godot |
| `src/Mandel.Engine/` | Game engine without graphics: world state, players, flight, ticks. No Godot, no knowledge of any game |
| `src/Mandel.Games/` | Rules of each game, built on the engine. No Godot |
| `src/*.Tests/` | Unit tests |
| `game/Engine/` | Godot side of the engine: terrain, camera, HUD, input. No knowledge of any game |
| `game/Games/` | Display of each game |
| `game/Testing/` | Automated runs |
| `game/Main.cs` | List of games, start-up |
| `packaging/` | Script and read-me for the Windows package |
| `docs/` | Design, measurements, game ideas, and `TODO.md` with all open work |
| `prototype/` | Early Python experiments and the sketches for `docs/VEHICLES.md`; reference only, not shipped |

## Rules that are easy to break

- **Vulkan only.** Godot defaults to D3D12 for new Windows projects. Keep the driver pinned to
  `vulkan` in `game/project.godot`.
- **Height must scale with the distance estimate** (`d * f(nu)`). Raw iteration count as height turns
  into vertical walls when zoomed.
- **Zoom, flying and height are separate controls.** None may change another. Height is held above the land, and
  zooming out must not sink the drone into the mist.
- **The perturbation reference must stay near the viewer** (`ReferenceTracker.Update`), or deep terrain loses
  precision.
- **Keep multiplayer possible** ("Engine and games" in `docs/DESIGN.md`). Single player has priority: several players need not work perfectly yet, as long as
  nothing gets much harder to fix later and no decision rules them out. Game state changes only in `World.Step`;
  players act only through `PilotInput`; all state that matters is written by `World.Write` or `GameMode.Write`;
  nothing assumes a single player or that all players share a scale. Displays read state, never change it.
- **The engine must not refer to a game.** What a game needs becomes a general feature of the engine.
- **Noise octaves:** nothing may depend on an octave's index, only on its size, or patterns jump while zooming.
- **Limit what the vertex shader hands over** before using it in `exp` or as a normal: triangles seen edge-on give values far out of
  range, which show as glowing dots near the horizon.
- **Lattices of plants start again every 1024 cells**, among others at zero. Patterns across cells need sizes that are powers of two.
- **No GPU read-back in the frame loop.** Collision uses the CPU implementation in `Mandel.Core`. Videos fetch their pictures
  asynchronously.
- **Create no Godot objects per frame** (names of shader parameters, uniform sets, `RDUniform`): cleaning them up stops the game
  for up to 20 ms. Use `SetParameter` from `ShaderNames.cs`, and keep uniform sets.
- **Some formulas exist twice**, in C# and GLSL: `Fractal.cs` with `fractal.glsl` (compared by `bench`)
  and `TerrainShape.cs`, `Crags.cs` with `shape.glsl` (compared by `sync`). Change both together. The blending in
  `terrain.gdshader` is mirrored by `Terrain.GroundHeight` and `Rules.Flattened`, also covered by `sync`, and by `scatter.glsl`, which
  no test compares: look whether plants stand on the ground.
- **Keep GPU jobs short.** Windows resets the driver after about 2 seconds in one job. `Terrain.cs`
  caps the iterations per frame; do not raise `MaxBudget` without measuring.
- Never store a world position in a single `float` or `double` once deep zoom is involved.

## Working style

- Documents describe the current state and the reasons that matter for it, not how it came about. Update them with
  every change of behaviour or decision.
- **Keep `docs/TODO.md` up to date without being asked.** It is the one list of open work, open questions and parked
  ideas. Add what is postponed, found on the way, or suggested and not rejected; remove what is done or rejected. Do it
  in the same commit as the work, or at the end of a discussion. Longer ideas get their own document, linked from there.
- Try uncertain ideas on a feature branch; merge when the user approves.
- Report measured numbers, and label targets as targets.
- Do not commit binaries, `.godot/`, `bin/`, `obj/` or `tools/`.

## Versions and releases

- The version is `config/version` in `game/project.godot`, and nowhere else. The program file and the debug display (F3) take it from there.
- It is always that of the **next** release. Each release gets an annotated tag `v<version>` on its commit, the one the package was built from.
- **Right after each release, without being asked:** increase the last number and commit, so that no later build carries the number of a
  release.
- `World.Version` must increase with every change of what `World.Write`, `GameMode.Write` or `GameMode.WriteAbsent` writes, or old saved games are misread.
- Increase the middle or first number instead, during development or just before a release, if the changes deserve it: middle for new
  features that players notice, first for a new stage of the project or saved data that no longer works. Say so in the report.
- Do not move or delete a tag that was pushed. Pushing and publishing need the owner's consent.
- Before a release, look whether the pictures in `README.md` still show the program as it is. Retake them with `pictures=`, `shot=`,
  `dive=`, `descent=` and `land=`, `quality.jpg` with `levels=`.

## Debugging with the user

When something is easier to show than to describe, offer to start the game with `debug=<absolute path>/out/debug` as a background
task and watch `log.txt` for `MARK` lines while the user plays. `README.md` and `Recorder.cs` have the details.

## Commands and checks

Commands are in `README.md`. After changing a shader or a `.glsl` file, run the import command before starting the game.

**How much to test** (the owner wants short waits after each change):

1. **After each change:** build, and only what shows that this change works: the one or two fastest tests that touch it, and the
   pictures it changes. Aim for about a minute in total. Add a short test of its own rather than using a long one. Say in the report
   what was left for later.
2. **Before merging into `main`**, or before committing there directly: unit tests, and the rows of the table below for everything that
   changed since the last such run.
3. **Before a release:** everything in the table, and the package.

Fix what a larger run finds before going on. A change that could crash the computer or damage stored settings is checked at once, in full.

| Changed since the last merge | Run before merging |
|---|---|
| anything in `src/` | both unit test projects |
| terrain, zoom or shaders | `sync=7` and `sync=8`, in parallel; `steady` |
| shaders, mist, water | also `smooth` |
| sky, clouds, light, time of day | `day`; `sun=`, look at the pictures |
| plants | `stay` (alone), `unfold=`; `plants=`, with and without `bare`; look at the pictures |
| flight or camera | `trip=`, `sporttrip=`, `cycle=`, `turn=`, `land=`; all but `cycle=` also with `large` |
| the dragonfly | `land=`, with and without `large`, `players=`; look at the pictures |
| the cockpit | `cockpit=`; look at the pictures |
| Courier, settlements | `courier=`, look at the pictures; `courier=` with `legs`; `menu=` |
| Descent or the engine hooks for games | `descent=`, `courier=` with `legs`, `menu=` |
| Roam, plateaus or the ground style | `roam=`, `materials=`, `game=roam sync=8`, `game=roam smooth` |
| Tunnels | `tunnel=`, `walls=`, both also with `game=tunnelflight`, `game=tunnels sync=8`, `game=tunnels smooth` |
| the settings, mist of ridge and valley | `panel=`, look at the pictures |
| start-up, leaving, window, saved games | `quit`, `screen=`, `menu=`, `slots=` |
| the package, or start-up | `package.ps1` (see `README.md`); extract the zip elsewhere and run it with an empty `APPDATA` |
| pictures and videos | `capture=`; look at the files |
| the map | `map=`, `game=explore map=` (also with `flat`), `game=roam map=` |
| `fractal.glsl`, `Fractal.cs` | also `bench` |
| anything that may cost speed | `dive=`, `levels=` |
| quality levels, the mesh of the land | `levels=`, look at the pictures; `sync=8`, `steady` and `smooth` with `quality=0` |

Tests run without sound and rumble. When starting the game yourself for another reason than letting the user play, add `quiet`.

Run `bench`, `dive`, `levels` and `smooth` with nothing else using the GPU; the others may run in parallel, about
four at a time, as with more `sync` can time out. Also look for
`ERROR` in the output: exceptions inside Godot callbacks do not fail a run. In checks, remember that comparisons with NaN are always
false.
