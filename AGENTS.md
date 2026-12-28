# AGENTS.md

Guidance for AI agents and people working in this repository.

## Project

A Windows 11 program for flying a drone through a 3D Mandelbrot landscape with near-endless zoom.
Read `docs/DESIGN.md` before making design decisions; it holds the reasoning, the milestones and
their exit tests. `docs/M0-RESULTS.md`, once present, holds measured GPU speeds.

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

## Stack

- Godot 4.8 **.NET** build, C# on .NET 10, GLSL compute shaders. Zero cost: add no paid tools,
  assets or services.
- Godot lives in `tools/godot/` (not in git). See `README.md` for setup.

## Layout

| Path | Content |
|---|---|
| `src/Mandel.Core/` | Plain C# maths. Must not reference Godot |
| `src/Mandel.Core.Tests/` | Unit tests |
| `game/` | Godot project: scenes, shaders, Godot-facing C# |
| `docs/` | Design and measurements |
| `prototype/` | Early Python experiments; reference only, not shipped |

## Rules that are easy to break

- **Vulkan only.** Godot defaults to D3D12 for new Windows projects. Keep the driver pinned to
  `vulkan` in `game/project.godot`.
- **Height must scale with the distance estimate** (`d * f(nu)`). Raw iteration count as height turns
  into vertical walls when zoomed.
- **Zoom, flying and altitude are separate controls.** None may change another.
- **The perturbation reference must stay near the viewer** (`ZoomFlight.Update`), or deep terrain loses
  precision.
- **No GPU read-back in the frame loop.** Collision uses the CPU implementation in `Mandel.Core`.
- **Two formulas exist twice**, in C# and GLSL: `Fractal.cs` with `fractal.glsl` (compared by `bench`)
  and `TerrainShape.cs` with `shape.glsl` (compared by `sync`). Change both together. The blending in
  `terrain.gdshader` is mirrored by `Terrain.GroundHeight`, also covered by `sync`.
- **Keep GPU jobs short.** Windows resets the driver after about 2 seconds in one job. `Terrain.cs`
  caps the iterations per frame; do not raise `MaxBudget` without measuring.
- Never store a world position in a single `float` or `double` once deep zoom is involved.

## Working style

- Finish a milestone's exit test before starting the next one.
- Report measured numbers, and label targets as targets.
- Do not commit binaries, `.godot/`, `bin/`, `obj/` or `tools/`.

## Commands

See "Commands" in `README.md`. After changing a `.glsl` file, run the import command before starting
the game. Run `bench` and `dive` with nothing else using the GPU. Run `sync=7` and `sync=8` in parallel after
any change to terrain, zoom or shaders. In checks, remember that comparisons with NaN are always false.
