# TODO

Open work and parked ideas. Finished and rejected items are removed; git keeps the history.

## Waiting for the owner

- [ ] Canyons (`feature/canyons`, branched off `feature/tunnels`): the other side of the rock. More promising than the tunnels?
- [ ] Tunnels (`feature/tunnels`, branched off `feature/ground-zoom`): does flying through tunnels have promise?
- [ ] Roam (`feature/ground-zoom`, branched off `feature/descent`): first impression "quite nice". Develop it further?
- [ ] Free flight and Descent still colour the land by iteration count, so snow and grass around the player change with
      depth. Change it there too? Hills grow in those games, so it needs another solution than in Roam
- [ ] Merge `feature/descent` into `main`?
- [ ] Descent: the four questions in [DESCENT-NEXT.md](DESCENT-NEXT.md)
- [ ] Descent: drone only, with no character on the ground to begin with? (Suggested: yes)
- [ ] Descent: are the sounds good? They have only been generated, never judged
- [ ] Licence for the project, needed before sharing. MIT is a common, simple choice

## Descent (parked)

- [ ] Prototype: hearts, gates that show their heart, rising mist, scarcer energy ([DESCENT-NEXT.md](DESCENT-NEXT.md))
- [ ] Saved games and a stored record
- [ ] Orbs follow the land when terrain sliders or ridge/valley change during a game, or lock these settings
- [ ] Choice of the starting place
- [ ] Hide the layer below in mist that clears during the dive
- [ ] Later: enemies, guardians at gates, equipment and character progress

## Roam (experiment)

- [ ] Something to find or do when zoomed in, so that there is a reason to stop and explore
- [ ] Crossing open water is dull and takes most of a trip. Ideas: higher camera when zoomed out, faster at large scale
- [ ] Zooming in inland ends after a while, as nothing finer is there. Idea: point to the nearest shore

- [ ] `game=roam smooth` sometimes finds a jump of 2.5 times the usual in its first pass, near width 6e-3 (1 of 4 runs)
- [ ] Ridge mode and snow above 0 were not looked at since the last change of materials

## Tunnels (experiment)

- [ ] Rare hitches of up to about 27 ms remain, from collision checks close to walls while zooming
- [ ] Tighter passages: along the set, neighbouring tunnels merge into caves 50 to 90 m wide. Try "Tunnel width" 5
- [ ] Fancier look: shadows, crystals, water, fog in the tunnels, sound. Only if the idea has promise
- [ ] Very close to a wall, the camera sometimes shows black behind the edge of the rock
- [ ] Guidance to destinations points straight through the rock. Idea: a way along the tunnels
- [ ] Walls can be switched off by anyone (G). Hide this in a finished game, or keep it as a cheat?
- [ ] Ridge / valley and the mist, water and snow sliders do nothing here; hide them

## Canyons (experiment)

- [ ] Judge by playing: are they better than the tunnels? Wall width, ceiling height, height of the hills
- [ ] The walls themselves are still made of coarse triangles, which may show at their outlines with a high ceiling
- [ ] Try the ceiling fixed at sea level (`Rules.Hung`, slider "Ceiling fixed at sea level"): better than the ceiling that
      stays 8 m up? There, zooming keeps the distance to the ceiling in metres (tried before, in 407cf6a: the same share of the
      way from ground to ceiling), so the height above the ground changes, unlike everywhere else. If kept: improve the camera on steep slopes,
      which hide the drone in 1 to 3% of frames on foot (`tunnel=` allows 2%), and adapt `smooth`, which reports tiny brightness changes there as jumps
- [ ] Wide canyons are bare in the middle. Ideas: higher hills, pillars, something to find
- [ ] The destinations lie on the edge of the set, so inside walls. One arrives next to them

## Map

- [ ] Judge it by playing: size, lens, reach, heading up or fixed? On by default in the other games, too?
- [ ] In Descent, the map shows more than sonar does. Decide whether it is allowed there
- [ ] Idea: a reach beyond a few kilometres, up to the whole set. Needs its own fractal computation

## Program (M4)

- [ ] Exported `.exe` that runs on another Windows 11 PC, with licence notices and an explanation of the SmartScreen warning
- [ ] Quality presets for weaker graphics cards, chosen automatically
- [ ] Measure on other hardware: GTX 1660 and RTX 3060 class are unverified targets
- [ ] Settings, bookmarks
- [ ] Wind and motor sound

## Small things

- [ ] Tiny white dots were once seen along a border between detail levels. Mostly fixed; watch for them
- [ ] `bench` prints four harmless `ERROR` lines about leaked resources when it ends
- [ ] Measure speed in places with much open water, which cost the most

## Parked

- [ ] Multiplayer: network connection and joining a game. The engine is prepared for it
- [ ] VR with Quest 3 through the PC
- [ ] Zoom beyond 3·10^29. Limited by 32-bit numbers on the graphics card; probably no game needs it
- [ ] Experiment: iteration count alone as height, for an endless climb or descent while zooming in
- [ ] Other flight models besides the drone
- [ ] Other games, described in [GAME-IDEAS.md](GAME-IDEAS.md): Island Hunter, Postcards, Expedition, Dive Racing,
      Canyon Run, Scale Combat, Rising Tide, Zen Flight
