# 3D Mandelbrot Flyer

Fly a dragonfly through the Mandelbrot set as a landscape with forests, rivers, clouds and a day and night, and zoom in practically
without end, up to 3·10^29 times. All land is computed while you fly. Two craft, calm or sport handling, views from behind and from the
cockpit, landing, a map, pictures and videos.

The program starts with **Courier**, a game in the making: deliver parcels between settlements, and soon dive for treasures on the way. Free
flight, the small game **Descent**, and the experiments Roam and Tunnels are in a menu for development (`menu`).

![Small dragonfly: in flight with the map, standing, and at night](docs/dragonfly.jpg)
![Large dragonfly: standing, in flight, at night, and the view from its cockpit with instruments and map](docs/large-dragonfly.jpg)

| Document | Content |
|---|---|
| [docs/DESIGN.md](docs/DESIGN.md) | How it works and why, roadmap |
| [docs/TODO.md](docs/TODO.md) | Open work and parked ideas |
| [docs/Courier-Game-Idea.md](docs/Courier-Game-Idea.md), [docs/COURIER-PROTOTYPE.md](docs/COURIER-PROTOTYPE.md) | Courier: idea, design and plan |
| [docs/GAME-IDEAS.md](docs/GAME-IDEAS.md), [docs/DESCENT-NEXT.md](docs/DESCENT-NEXT.md) | Where the games might go |
| [docs/VEHICLES.md](docs/VEHICLES.md) | Designs of the craft |
| [docs/MEASUREMENTS.md](docs/MEASUREMENTS.md) | Speed of the graphics card |

## Download

The program for Windows 11 is a zip file on the [releases page](https://github.com/fcarsten/3D_Mandelbrot/releases). Extract it and start
`MandelbrotFlyer.exe`; nothing is installed. Windows may warn about an unknown publisher, as the program is not signed.

## Controls

A gamepad, or keyboard and mouse. H shows this list in the program.

| Gamepad | Keyboard, mouse | |
|---|---|---|
| Left stick | W A S D | Fly |
| Right stick | Arrows, or mouse with the right button held | Look |
| RT / LT | E / Q | Up / down; down at the ground lands |
| RB / LB | X / Z | Zoom in / out |
| L3 | Shift | Boost |
| A | F | Calm or sport handling. Courier: A or Enter takes a job on a landing pad, D-pad or arrows up and down choose |
| B | C | View from behind or from the cockpit |
| Y | V | Small or large dragonfly (free flight). Courier: Y or Space shows the map of the world |
| D-pad left / right, Back | , / . and Enter | Choose a destination, jump there (free flight). Courier: answer a call by radio with help or refuse; Back or Enter twice calls the rescue |
| D-pad up / down | N / L | Map / colours |
| X | Tab | Settings, for the mouse |
| R3, hold R3 | F12, F11 | Picture, video |
| Start | H | Show or hide the controls |
| | T (hold) | Time flies (not in Courier) |
| | R / M / U / F3 | Ridge or valley (not in Courier) / sound / hide all displays / debug display, with the version |
| | F4 | Fit the cockpit of the large dragonfly: seat, view and instruments |
| | Alt+Enter | Full screen or window |
| | Esc twice | Back to the start, where Esc quits |

## More pictures

Places and looks: three times Natural, then Natural inland, Desert and Neon night

![Places and looks](docs/looks.jpg)

Zooming in at Seahorse valley, from 3 to 10^9.5 times

![A dive into Seahorse valley](docs/dive.jpg)

Descent, the first small game: each layer has another look

![Descent](docs/descent.jpg)

## Setup for development

To only run the program, no setup is needed: see "Download".

1. Windows 11, a dedicated GPU with Vulkan, .NET SDK 10 or later.
2. Download `Godot_v4.8-stable_mono_win64.zip` from the
   [official release](https://github.com/godotengine/godot/releases/tag/4.8-stable) and place the
   contents of its inner folder in `tools/godot/`.

## Commands

Run from the repository root in PowerShell:

```powershell
$godot = "tools/godot/Godot_v4.8-stable_mono_win64_console.exe"
dotnet test src/Mandel.Core.Tests          # maths tests
dotnet test src/Mandel.Engine.Tests        # flight, world state and game rules
dotnet build game                          # build the game code
& $godot --path game --headless --import   # once, and after shader changes
& $godot --path game                       # choice of a saved game of Courier, or free flight
& $godot --path game -- menu               # menu with all games
& $godot --path game -- game=explore       # one of them directly, here free flight; also game=courier, game=descent, game=roam,
                                           # game=tunnels, game=tunnelflight
                                           # "quiet": no sound and no rumble; tests always run that way
& $godot --path game -- bench              # GPU speed and accuracy tables
& $godot --path game -- shot=<folder>      # captures all places and looks (absolute path)
& $godot --path game -- pictures=<folder>  # flights and cockpit with the small map, for the pictures above
& $godot --path game -- plants=<folder>    # plants and shores from close by; "bare" leaves plants out, to compare GPU times
& $godot --path game -- sun=<folder>       # eight times of day, towards the sun or moon and away from it
& $godot --path game -- day                # a whole day: no sudden changes of light; exit code 1 on failure
& $godot --path game -- steady             # land ahead must not change its shape or material on approach; exit code 1 on failure
& $godot --path game -- stay               # plants must stay in place while flying past; exit code 1 on failure
& $godot --path game -- dive=<folder>      # automated dive to 10^12x with frame times (absolute path)
& $godot --path game -- capture=<folder>   # picture and videos, frame times while recording; look at the last video, which
                                           # was running when the program ended
& $godot --path game -- mist=<folder>      # three places at six mist settings
& $godot --path game -- smooth             # sudden changes of the picture while zooming; exit code 1 on failure
& $godot --path game -- steps=<folder>     # one place at three zoom steps, tall and tamed hills
& $godot --path game -- low=<folder>       # shorter dive, reports height above ground
& $godot --path game -- deep=<folder>      # dive to the zoom limit
& $godot --path game -- trip=<folder>      # flies to a spiral and back with the calm drone
& $godot --path game -- sporttrip=<folder> # the same with sport handling
& $godot --path game -- courier=<folder>   # Courier: pictures of the settlements; "only=storm,map" just those; with "legs" a bot travels between them; exit code 1 on failure
& $godot --path game -- descent=<folder>   # a bot plays Descent for three layers
& $godot --path game -- menu=<folder>      # menu, game started with button A, and back, three times
& $godot --path game -- slots=<folder>     # saved games: start, go on, start anew, in a new empty folder; exit code 1 on failure
& $godot --path game -- quit               # Esc ends the program only when pressed twice; must print "ok"
& $godot --path game -- screen=<folder>    # Alt+Enter: full screen and back; exit code 1 on failure
& $godot --path game -- levels=<folder>    # quality levels: pictures, GPU times, automatic choice; exit code 1 on failure
                                           # "quality=<0 to 4>" runs other tests with a level; they use the highest otherwise
& $godot --path game -- panel=<folder>     # the settings fit into small windows; exit code 1 on failure
& $godot --path game -- cycle=<folder>     # zooming in and out again must not lower the drone
& $godot --path game -- cockpit=<folder>   # views from the seat of the large dragonfly, and of its head
& $godot --path game -- turn=<folder>      # banking in turns, both styles and cameras
& $godot --path game -- land=<folder>      # landing on flat, sloping and steep ground and on water; feet must touch the ground
& $godot --path game -- players=<folder>   # drones of other players at other scales
& $godot --path game -- unfold=<folder>    # trees must not change visibly between simple and detailed shape; exit code 1 on failure
& $godot --path game -- materials=<folder> # Roam: rock, grass and snow must stay in place while zooming
& $godot --path game -- roam=<folder>      # Roam: heights while zooming, and two trips along the ground
& $godot --path game -- tunnel=<folder>    # wanders through tunnels; also with game=tunnelflight
& $godot --path game -- walls=<folder>     # tunnels: through the rock with walls off, and back; also with game=tunnelflight
& $godot --path game -- map=<folder>       # compares the map with the ground, in the tunnels or with game=...; "flat" without the lens
& $godot --path game -- sync=<seed>        # drawn against collision heights; exit code 1 on failure. Also with game=roam or game=tunnels
```

## Package for Windows

```powershell
./packaging/package.ps1 -Templates <folder>   # makes build/MandelbrotFlyer-windows.zip
```

The folder is that of Godot's export templates for 4.8, .NET edition (`Godot_v4.8-stable_mono_export_templates.tpz`, a zip file, from the
official release). The script downloads nothing; the .NET 10 runtime installed on this PC goes into the package. The read-me for
players is `packaging/README.txt`. The version comes from `config/version` in `game/project.godot`.

The icon is drawn by `prototype/icon.py`.

## Quality levels

![Highest, medium, lowest](docs/quality.jpg)

Five levels, chosen automatically so that the graphics card keeps up 60 pictures per second, or fixed in the settings (Tab). The picture
shows the highest, medium and lowest. What each level does is in `game/Engine/Quality.cs`.

## Full screen

Alt+Enter changes between full screen and a window, and the choice is remembered. At first the packaged program uses full screen, and a
start from the project a window.

## Licence

[MIT](LICENSE). Godot, .NET and the libraries in them have licences of their own, which go into the package.

## Choosing the craft

In free flight, V (or Y on the gamepad) changes between the small and the large dragonfly, also while standing. The large one tilts more
slowly and has a cockpit to look out of (C or B), with instruments for speed, attitude, height, zoom, heading and time. F4 shows sliders
to move the seat, the view and the instruments; they are remembered. The other games use the small one. In tests, `large` flies the
large one.

## Landing

Go down to the lowest height, let go of the stick and keep "down" pressed (LT or Q). Climbing or flying off takes off again. Steep
ground and water are refused. Standing, the right stick looks around, and the camera comes closer.

## Pictures and videos

F12 (or pressing the right stick) takes a picture, F11 (or holding the right stick) starts and ends a video. In the tunnels the
right stick switches the walls, so only the keys work there. They go to the folder "Mandelbrot Flyer" in the user's
Pictures and Videos. If Windows protects these against unknown programs ("Controlled folder access" in Windows Security), they go to
Downloads or the user's own folder instead; if nothing works, a dialog asks for a folder and remembers it. Both show what is on the screen; U hides all displays, for a view of the land alone.

## Debugging together

In the tunnels (`menu`), G or pressing the right stick switches the walls off and on. While recording, the right stick is taken by
the marks, so only G does.

F3 shows frame times and the exact position of the drone, as does the last slider (X on the gamepad), which can be saved.
The GPU time leaves out the computing of land, which the frame time includes.

`debug=<folder>` records while someone plays: exact states, pictures, and moments marked with F9 or by pressing the
right stick. It also carries out commands from a file, so that an AI agent can follow and take part. `replay=<folder>`
shows a recording again after a change. Details are in `game/Testing/Recorder.cs`. A new recording in the same folder
replaces the old one; pictures cost a short hitch every two seconds.

```powershell
& $godot --path game -- debug=D:/some/folder
& $godot --path game -- replay=D:/some/folder from=20 to=35   # seconds; without them, everything
```

## Adding a game

1. Rules: a class derived from `GameMode` in `src/Mandel.Games/`, see `Explore.cs` for a small and `Descent.cs` for a
   larger example.
2. Display: a class derived from `GameView` in `game/Games/`, see `ExploreView.cs`.
3. An entry in the list in `game/Main.cs`.
