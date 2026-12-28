# 3D Mandelbrot Flyer

Fly a drone through an endlessly detailed 3D Mandelbrot landscape. Early development: the
terrain can be explored with a free camera (M1); the drone comes later. See [docs/DESIGN.md](docs/DESIGN.md) for the design and plan.

![Terrain and looks](docs/m1-looks.png)

## Setup

1. Windows 11, a dedicated GPU with Vulkan, .NET SDK 10 or later.
2. Download `Godot_v4.8-stable_mono_win64.zip` from the
   [official release](https://github.com/godotengine/godot/releases/tag/4.8-stable) and place the
   contents of its inner folder in `tools/godot/`.

## Commands

Run from the repository root in PowerShell:

```powershell
$godot = "tools/godot/Godot_v4.8-stable_mono_win64_console.exe"
dotnet test src/Mandel.Core.Tests          # maths tests
dotnet build game                          # build the game code
& $godot --path game --headless --import   # once, and after shader changes
& $godot --path game                       # explore; controls are shown on screen
& $godot --path game -- bench              # GPU speed and accuracy tables
& $godot --path game -- shot=<folder>      # captures all places and looks (absolute path)
& $godot --path game -- zoom=<folder>      # frame times while zooming (absolute path)
```
