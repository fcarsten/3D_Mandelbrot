# AGENTS.md

Guidance for AI agents and people working in this repository.

## Project

A Windows 11 program for flying a drone through a 3D Mandelbrot landscape with near-endless zoom.
Read `docs/DESIGN.md` before making design decisions; it holds the reasoning, the milestones and
their exit tests. `docs/M0-RESULTS.md`, once present, holds measured GPU speeds.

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
- **Zoom follows horizontal distance to the focus point.** Altitude must never change the zoom.
- **No GPU read-back in the frame loop.** Collision uses the CPU implementation in `Mandel.Core`.
- **The height formula exists twice**, in C# and GLSL. Change both together and run the comparison.
- **Keep GPU jobs short.** Windows resets the driver after about 2 seconds in one job.
- Never store a world position in a single `float` or `double` once deep zoom is involved.

## Working style

- Finish a milestone's exit test before starting the next one.
- Report measured numbers, and label targets as targets.
- Do not commit binaries, `.godot/`, `bin/`, `obj/` or `tools/`.

## Commands

See "Commands" in `README.md`. After changing a `.glsl` file, run the import command before starting
the game. Run `bench` with nothing else using the GPU.
