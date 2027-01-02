# TODO

Open work and parked ideas. Finished and rejected items are removed; git keeps the history.

## Courier (main game, on `feature/courier`)

All tasks are in [COURIER-PROTOTYPE.md](COURIER-PROTOTYPE.md), section 6.

- [ ] Before the next release: controls of Courier in `packaging/README.txt`
- [ ] Names of two settlements in the same direction overlap in the display
- [ ] In a small window the list of controls covers the lower part of the map
- [ ] To judge by playing step 3: does planning a route make a difference? Pay of long ways, size of the hold, time limits
- [ ] A new world with another seed on request (`Courier(seed)`); where to choose it
- [ ] Deeper world: prices of wings
- [ ] In a small window, messages can cover the list of parcels
- [ ] To judge by playing step 4: are the five levels of storms fair, and different enough; are the domes intuitive?
- [ ] Storms: rain can only be seen and not heard; thunder is a simple tone. The view does not shake, only the craft is pushed
- [ ] To judge by playing step 5: number and pay of the deliveries, length of a day. One normal list with the first wings pays about as much as the better wings cost (600), so progress may be too fast
- [ ] Contract: something against too many days off, such as franchise fees, or quotas per week or month
- [ ] Saved games of an older version cannot be converted; they are only recognised. Needed once the program with Courier has been released
- [ ] Several players: the whole state is 3.0 kB, plus 0.3 kB per player. Send the 2.6 kB of settlements and offers only when they change. Messages and sounds (`WorldEvent`) and the
      key presses that are set for one tick need a reliable way to the other side
- [ ] Several players: who joins has to send their `Player.Key` to the host, and only to the host. The host has to refuse a key that is already in the game
- [ ] To judge by the owner: a contract ends without costs when its owner leaves and comes back on another day, so leaving avoids the penalty
- [ ] To judge by playing step 6: number, time limits and pay of emergencies; weight of the reputation at settlements
- [ ] Emergencies: should helping excuse a missing delivery of the contract on that day? Should a good reputation also bring better offers, not only better pay?
- [ ] Emergencies: there are five kinds of calls; more kinds and words later, with step 9
- [ ] Parcels can only be left behind for an emergency, not at any time
- [ ] Step 7: treasures and sonar, rescue of lost divers
- [ ] Step 8 to 10: progress, mood, balance

## Waiting for the owner

- [ ] Tunnels: does flying through tunnels have promise?
- [ ] Roam: first impression "quite nice". Develop it further?
- [ ] Free flight and Descent still colour the land by iteration count, so snow and grass around the player change with
      depth. Change it there too? Hills grow in those games, so it needs another solution than in Roam
- [ ] Descent: the four questions in [DESCENT-NEXT.md](DESCENT-NEXT.md)
- [ ] Descent: drone only, with no character on the ground to begin with? (Suggested: yes)
- [ ] Descent: are the sounds good? They have only been generated, never judged

## Graphics

Goal: free flight as good-looking as Godot allows. Built: surface relief, rock layers and ledges,
conifers, broadleaf trees, bushes, flowers, grass and stones, two dragonflies that can land, clouds with volume, their shadows and shafts of light, a day with sunset, moon and stars, waves, clear
shallow water with surf, reflections, indirect light.

To judge by playing:

- [ ] Clouds: they grow and move apart while zooming in, as the land does. Pleasant or distracting? Are shafts of light strong enough?
- [ ] Water: is it calm enough, does the surf look right in motion, do the light patterns on the ground flicker?
- [ ] Do plants flicker?
- [ ] The default mist went from 0.4 to 0.2, as it hid the water
- [ ] Shadows of plants with a very low sun
- [ ] Time of day: is a day of 24 minutes right? Is the night bright enough, and the headlight pleasant? Should the clock run in
      Roam, too, as it does now? It stands still in Descent

Later:

- [ ] Phases of the moon, shooting stars, fireflies, crickets at night; glowing plants or windows
- [ ] Free flight: each player has a clock of their own. With several players, the time of day must become part of the world, as in Courier
- [ ] Flying above or through clouds. They keep a height of 300 m above the drone now
- [ ] The drone gets no mist, unlike land and plants
- [ ] Once, a frame of 137 ms was seen in a dive. The usual hitches of about 20 ms were memory clean-ups and are gone; watch
      whether a long one comes back
- [ ] Stones and plants do not show under water, nor do they stand in it
- [ ] Stones on steep slopes stick out on the lower side. They only seemed to float because mist did not reach them; look again
- [ ] Plants: several shapes for each kind, bark, crystals. Leaves of bushes are too large, and crowns still look a little like cards
- [ ] Debug display: copy the position, and start or jump to one, to return to a spot where something was wrong
- [ ] The drone flies through trees and stones. Let it collide, or keep plants out of its way?
- [ ] Roam and Descent have the same plants and rocks now. Do they suit those games?
- [ ] Far shadows and shading from the height grids, beyond the 350 m of the shadow maps
- [ ] Dragonfly: is the beat of the wings pleasant, or should they blur? Wind and wing
      sounds are missing
- [ ] Cockpit: is the view free enough now, and are the instruments of use? The passenger still sits stiffly, and there is no switch or lamp besides
      the instruments
- [ ] Large dragonfly: is its handling right? The cargo door does not
      open yet, and nothing can be carried
- [ ] The large dragonfly in Descent, and choosing the craft in the menu?
- [ ] Ground seen from close by, as when standing, shows a fine pattern in the shade
- [ ] Motion blur; sharper anti-aliasing
- [ ] Measure at 4K
- [ ] Shadows from coarser land on the highest quality level, too? They cost up to 2 ms
- [ ] Tune the looks besides Natural; Neon night is still dark over water

## Descent (parked)

Courier has replaced it as the main game. The code stays for later ideas.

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

## Tests

- [ ] `stay` sometimes fails when run together with others: a few tufts of grass and flowers vanish or appear. Find out whether this can
      happen in the game at low frame rates, or only in the test

## Map

- [ ] Judge it by playing: size, lens, reach, heading up or fixed? On by default in the other games, too?
- [ ] In Descent, the map shows more than sonar does. Decide whether it is allowed there
- [ ] Idea: a reach beyond a few kilometres, up to the whole set. Needs its own fractal computation

## Program (M4)

- [ ] Try the Windows demo on other PCs, above all with slower graphics cards and ones by AMD and Intel.
- [ ] Quality levels: do they choose well on a slower card? Is the change visible enough to disturb? So far only tried by loading the RTX 4070
      with other work
- [ ] Size of texts on screens with a high resolution; they keep their size in pixels
- [ ] Linux build: videos use Media Foundation of Windows, so switch them off there. Untested
- [ ] Measure on other hardware: GTX 1660 and RTX 3060 class are unverified targets
- [ ] Bookmarks; settings that can be used with a gamepad, and ordered by subject
- [ ] Videos: choice of size and quality; the sound has only been tested as silence, not with the tones of Descent

## Small things

- [ ] Tiny white dots along the horizon: the cause was found (values out of range at the edges of triangles seen edge-on). Watch
      whether any are left
- [ ] `bench` prints a few harmless `ERROR` lines about leaked resources when it ends
- [ ] Measure speed in places with much open water, which cost the most

## Parked

- [ ] Canyons, the other side of the tunnels' rock below a flat ceiling: judged by the owner to have little promise. Kept on
      `feature/canyons`, with its own notes in the documents there; its general fixes are in `main`
- [ ] Multiplayer: network connection and joining a game. The engine is prepared for it
- [ ] VR with Quest 3 through the PC
- [ ] Zoom beyond 3·10^29. Limited by 32-bit numbers on the graphics card; probably no game needs it
- [ ] Experiment: iteration count alone as height, for an endless climb or descent while zooming in
- [ ] Two looks in one landscape, blended by place, as needed for Terraforming. Try it on a feature branch
- [ ] Other flight models besides the drone
- [ ] Other games, described in [GAME-IDEAS.md](GAME-IDEAS.md): Island Hunter, Postcards, Expedition, Dive Racing,
      Canyon Run, Scale Combat, Rising Tide, Zen Flight, Terraforming
