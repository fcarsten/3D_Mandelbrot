# Courier: prototype

Solution design, plan and task list for the first playable version of [Courier](Courier-Game-Idea.md). Work happens on the branch
`feature/courier`. **Status: steps 1 to 4 are built.** The program starts with it.

## 1. What the prototype must show

One question: **is it fun to decide, with a parcel on board, whether to dive for a treasure?** It succeeds if the owner

- sometimes takes a detour for a treasure during a delivery, and sometimes decides against it,
- wants "just one more delivery" after the third one.

After step 2 the owner found that the loop works but offers few choices, which make little difference. So a second question comes before the
treasures: **does planning a route make a difference?** The steps 3 to 6 are about that.

| In | Not in |
|---|---|
| Ten settlements made of simple shapes | Shops, museum, characters besides voices on the radio, story, communities that grow |
| Four kinds of cargo, several parcels in a small hold | Combat, pirates, monsters |
| One energy tank for travel, dives and boost | The large dragonfly (the next step after the prototype) |
| Sonar and one kind of treasure | Maps to treasures, museum pieces |
| Three upgrades, rescue, a saved game | Desert that turns green |

## 2. How it plays

1. Standing on the pad of a settlement, the player sees a board with four jobs and a map of the world, takes as many as fit into the hold, and plans a route.
2. They fly slowly for free, or zoom out to travel fast, which drains the tank.
3. On the way the sonar chimes: a treasure lies nearby. Following it costs time, diving costs energy that fast travel would need.
4. They land on the pad of the destination. Pay depends on the distance, the time and the state of the cargo.
5. They sell treasures, fill the tank, perhaps buy an upgrade, and take the next job.

## 3. Measured basis

Measured with the project's own maths and flight code around Seahorse valley, with a home scale of width 0.01 (300 times zoom),
where 1 unit of the plane is 10 km. It is 10 times deeper now, which changes none of the times, but the size of the world. Flights were simulated by a bot that flies straight, so players will take longer.

**Flying time, calm style, 10 m above the land**

| Distance | At home scale | With boost | 150 m high | Zoomed out 4× | 10× | 30× |
|---|---|---|---|---|---|---|
| 670 m | 32 s | 13 s | 7 s | 10 s | 7 s | 7 s |
| 1604 m | 75 s | 30 s | 17 s | 21 s | 11 s | 10 s |
| 2174 m | 102 s | 41 s | 23 s | 27 s | 14 s | 10 s |

| Finding | Consequence |
|---|---|
| About 21 m/s at home scale | Deliveries of 1 to 5 minutes are 1.3 to 6.4 km long |
| **Height and boost are nearly as fast as zooming out, and free** | Nobody would pay for fast travel. Height is limited to 30 m, and boost costs energy |
| Zooming out further than 10× gains little below 2 km | Larger limits are for longer ways, so they are upgrades |
| 38 of 1500 random places within 3 km suit a settlement: dry, gentle, 32 m around. Nine of them at least 600 m apart | Enough to choose by looks |
| **Zooming in is blocked at 54 to 77% of random places** when 1.2× to 4× out, as no coast is near | The engine must always allow the return to the home scale |
| Treasures exist only near coasts: at 8 of 40 random places, but there by the dozen. Along straight lines between sites, 29 to 100% of stretches of 150 m have one | The way along the coast is longer but richer, a second decision. Only some are used, or the sonar would never be silent |
| The whole set would be 25 by 22 km. Crossing it takes 2 minutes at 10× with four tanks (calculated) | Too small: the owner saw all of it in moments. Hence the deeper home scale and areas |
| At least 94 cells of 1 km hold a site that suits a settlement, all along the coast; 7 within 3 km of Seahorse Landing, 16 within 5, 43 within 8. Searching takes 4 ms per cell, 39 at worst | A program can choose sites, also during a game |
| A dive of 20 to 300× takes the bot 5 to 9 s | With searching, 30 to 60 s for a player (estimate) |
| Finding the treasures beside one route takes 9 to 150 ms | Can be done in the background while flying |

## 4. Solution design

### World, areas and wings

The home scale has a width of 0.001 (zoom 3000), which makes the whole set 250 km across. At first the player can zoom out only a little and knows one area;
better wings open more. **Both are needed:** at 10× out, 10 km take 48 s whatever the depth, so a deep world alone would still be crossed in moments.

| Wings | Zoom out | Area around the first settlement | Settlements with seed 1 | Range of a tank | Felt of a storm | Price |
|---|---|---|---|---|---|---|
| First | 4× | 6.5 km | 6 | 4.2 km | All | |
| Better | 12× | 17 km | 5 more | 12.6 km | 60% | 600 |
| Best | 40× | No limit, up to 45 km used | 5 more | 42 km | 45% | 2000 |

- Wings are the last line on the board of every settlement.
- Jobs lead to areas that the wings can reach. Only the fourth line of a board may offer more, marked "needs better wings", as something to look forward to.
- The map shows the settlements of the areas that are open. So it grows from a peninsula in the Seahorse valley to the whole bay. Nobody is stopped from flying
  further on their own.

### Scales

| Zone | Scale | Rules |
|---|---|---|
| **Home** | Width 0.001, fixed | Settlements, cargo, sonar. Flying is free, so nobody can be stranded |
| **Travel** | Zoomed out, up to 4× at first | Drains the tank, more the further out |
| **Dive** | Zoomed in, up to 50× at first | Drains the tank, more the deeper. Not within 150 m of a settlement |

- The zone follows from the scale. Zooming always stops at the home scale; to go on to the other side, the player releases
  the button and presses again. So nobody slips from travel into a dive, and returning needs no care.
- **Domes:** around each settlement stands a translucent dome (`DomeView`), 45 m in radius and 18 m high as the player sees it, at any scale from home outwards. **Who flies into it is
  brought to home scale, who flies above it passes over.** The largest scale allowed at its edge is the distance divided by its radius at the height of the player, so the scale shrinks gradually
  and nobody can land in a settlement while zoomed out. Who is too fast to zoom in time is slowed down, and who comes from above waits at that height until the scale has followed.
  Zooming out is possible outside the dome or above it. The dome also keeps storms out. Flying to a settlement in a dive ends the dive.
- Zooming keeps the place, so a dive ends where it began.
- **Empty tank:** the game zooms back to the home scale by itself, at the same place. Cargo and treasures stay on board.
- Travel and dives need energy for a few seconds at least (5 units); otherwise the zoom does not start. Nor does it while standing.

### Energy, one tank

Starting values, to be tuned by playing. A doubling is a factor of 2 in scale: 50× is 5.6 doublings.

| | Cost |
|---|---|
| Flying at home scale | Free |
| Boost | 1 per second |
| Travel | 2 per second at the largest scale of the wings, less below it. So a tank lasts for 50 s with any wings, and better ones make short ways cheaper |
| Dive | 0.3 per doubling and second. About 50 for a dive of half a minute to 50× |
| Tank | 100, filled at settlements for 0.2 credits per unit, by itself while standing there, as far as the money lasts |

So one short trip and one dive just fit into a tank, but not two dives. That is the intended choice. Longer ways need a stop or a part at home scale, and leave
nothing for a dive.

### Settlements

- Sixteen. Three were chosen by hand, the others come from a seed, see below. The first three: Seahorse Landing, Fernhook and Spiral Reach. They were found by searching for level pads with room for houses and
  water in sight. The ways between them are 1.4, 2.0 and 3.2 km. With the first wings the bot takes 28 s for 1.4 km, landing
  included, and 30 units of energy.
- **The others** (`SettlementFinder`): the plane is divided into cells of 1 km. The search finds the best level, dry site of a cell with room for houses and water in
  sight. The seed chooses among the cells in rings from 1.5 to 45 km around the first settlement, at least 1.3 km apart, and also name and size. All take 0.1 to 0.7 s.
- **They are state**, written by `Courier.Write`. Only the host searches, as the last digit of the results might differ between computers.
  `SettlementFinder.Find` also works during a game, so founding a settlement only means adding one to the list.
- Everybody gets the same seed for now, so that players can talk about places. Another one for a new world on request is planned.
- The first three stay chosen by hand, as rules can check that a place is flat, but not that it is beautiful.
- Only the destinations and the two nearest settlements are marked with their names; all have a beam.
- Display: a landing pad, up to 10 simple houses, a mast with a light and a wind wheel. Each stands on the drawn land (`Host.Surface`) and is scaled by
  `home unit / view unit`. From 90 m on, a beam of light with name and distance
  marks them; in a dive they sink away. Houses stand where the land is dry and gentle (`Settlement.Houses`), and nothing but grass and
  flowers grows among them (`Scatter.Clearings`).
- Players start standing on the pad of Seahorse Landing, facing Fernhook.
- The shape of the land and the water level are locked (`Tuning.LockLand`), as the places were chosen for them.
- The pad is paint on the land (a decal that covers only the land, drawn by `PadPaint`) with a ring of stones and lamps, so it fits uneven ground,
  and the dragonfly still stands on the land itself. No plants grow on it.
- Nothing collides with houses, as with trees today.

### Jobs and cargo

Four offers per settlement, the first always small and ordinary and to one of the three nearest, so that nobody is ever without work. The others go up to 12 km
far, more often to near places, and the last one up to 40 km. An offer waits for 3 to 8 minutes, then another takes its place, but never while somebody reads the board. What was taken
is replaced after 1 to 2.5 minutes. So the map can show what really waits elsewhere.

**Hold:** 4 places. Parcels take 1 to 3; larger ones pay up to 1.7 times as much, but less per place. The kinds get in each other's way: an urgent parcel wants fast
travel, a living one on the same flight cannot stand it.

| Cargo | Rule | Effect on flying |
|---|---|---|
| Ordinary | None | Time for detours |
| Urgent | Short time, pays twice as much | Needs fast travel, so a dive is a gamble |
| Living | Suffers while zoomed out, 3% per doubling and second. Pays 1.5 times as much | The long way at home scale, where the sonar chimes. Goes 6 km at most |
| Fragile | Suffers above 25 m/s and from bumps. Pays 1.3 times as much. Fast travel does no harm | Calm flying, low and without boost |

- Diving is allowed with every cargo. The game never forbids a bad idea; it only costs money.
- **Pay** = 20 + 25 per km, beyond 12 km 10 per km, times the factor of the kind (2 for urgent ones), times the state of the cargo (1 down to 0.2). Late parcels lose pay
  gradually, down to half, which they reach when they are late by the whole time allowed.
- **Time:** 60 s plus twice the calm flight; for urgent ones 30 s plus a third of it. For 1.4 km that is 3:11 minutes, or 53 s;
  for 12 km about 20 minutes, or 230 s. At most 25 and 5 minutes.
- **Delivery** is landing within 15 m of the pad. Landing exists in the engine already.
- **Board:** opens by itself on the pad. D-pad or arrows up and down choose, A or Enter accepts (Next, Previous and Action in the rules).
- **Map of the world** (`CourierMap`): beside the board, and in flight with Y or Space. Shows settlements, parcels on board with the time left, the circle that
  the energy allows at the largest scale, and for the offer being read the way to it, and the jobs that wait there with their pay.
- The destination is marked in gold, the other settlements faintly.

### Storms and winds

They follow from the seed and the time alone (`Weather.cs`), so they are not part of the state, and everybody sees the same. Winds and weak storms are felt when
zoomed out only, fully from 5 times out. Storms have five levels:

| Level | Name | Force | Reaches up to | Flown over with | Felt at home scale | Share of storms |
|---|---|---|---|---|---|---|
| 1 | Shower | 0.35 | 90 m | First wings, at 23 m in the display | No | 28% |
| 2 | Squall | 0.6 | 200 m | Better wings | No | 27% |
| 3 | Storm | 0.8 | 350 m | Better wings, almost at the highest flight | Yes | 22% |
| 4 | Severe storm | 1 | 700 m | Best wings | Yes | 15% |
| 5 | Hurricane | 1.3 | 1100 m | Best wings, almost at the highest flight | Yes | 8% |

- **Up to eight at a time**, for 7 minutes each, between settlements, with a radius of 310 m (level 1) to 820 m (level 5). Weak ones drift by 2 to 6 m/s, those from level 3
  on by 9 to 13, so that waiting for one to pass takes about a minute.
- **Calm start:** no storm begins in the first 3 minutes of a game, and only levels 1 and 2 until 8 minutes.
- **Inside,** gusts push to all sides, and a **downdraft** presses the craft to the ground; both are gentle at the rim. Contact with the ground costs **hull**, more with the level, and
  with no hull left the craft **crashes**. Every pad repairs the hull for free. Travel costs up to 5 times as much energy, fragile cargo suffers, boost is impossible, and zooming is slower.
- **Ways to deal with one:** go around; climb above it, if the wings reach that high; below level 3, zoom in and pass under it for free, but slowly.
- **From level 3 on a storm reaches the ground,** so zooming in does not help. Who stands on the ground is safe, anywhere, and so is everyone in the dome of a settlement. Of 24 bots
  that landed after the warning, all stayed unharmed at any level; of those caught at home scale above dry land who then landed at once, about one in ten crashed.
- **After a crash** the craft lies at home scale and nothing helps but the rescue, for 30 credits more than usual. All cargo is damaged, fragile cargo most.
- **How much a player feels depends on the wings.** Crashes of 16 flights by a bot, zoomed out as far as possible through the middle of a storm of 500 m, and the hull left to the others:

| Level | First wings, straight on | First, full climb | First, zooming in | First, turning back | Better, straight on | Best, straight on |
|---|---|---|---|---|---|---|
| 1 | 0, 62% | 0 | 0 | 0 | 0 | 0 |
| 2 | 16 | 0 | 0 | 0 | 0, 90% | 0 |
| 3 | 16 | 9 | 16 | 0, 94% | 0, 75% | 0 |
| 4 | 16 | 16 | 16 | 0, 83% | 0, 50% | 0 |
| 5 | 16 | 16 | 16 | 0, 60% | 8, 21% | 0, 99% |

- **Winds:** up to four at a time, for 11 minutes each, 760 m wide, along a curve from one settlement to another. In the middle they carry a player with 13 units per
  second of their own scale, where calm flight has 21. So with the wind one is about 1.6 times as fast, against it less than half.
- **Warnings:** storms can be seen from afar as clouds, higher and darker with the level, from level 3 on with lightning; winds as white streaks. The sign of a storm is a triangle with
  its level, from pale yellow over orange and red to violet. Both maps show it, the map of the world also where storms will be in two minutes, and the winds. In flight it appears with
  advice 7 s before entering a storm, 20 s at home scale, and blinks with an alarm inside. On the ground it tells when the storm will have passed. The HUD names the wind and the energy per second.
- On average, a strong storm lies on 10 to 45% of the ways below 6 km. A unit test keeps it there.

### Days and the contract

A day takes 24 minutes, from 7:00 to 7:00. The time is part of the rules (`GameMode.Hour`), so the slider and the key for it are locked in Courier. Code: `Courier.Days.cs`, `CourierContract.cs`.

- **In the morning** the board of any settlement shows four choices instead of jobs. Who has chosen none by the next morning has taken a day off.

| Choice | Deliveries | Pay | For a complete list | Done by the bot after |
|---|---|---|---|---|
| Light | 2 | 70% of the usual | +2 reputation | 2 to 3 min |
| Normal | 4 | Usual | 10% bonus, +4 | 3 to 5 min, once 11 |
| Demanding | 6 | 120% | 30% bonus, +6 | 4 to 7 min |
| Day off | None | Costs 30 credits | | |

- **The lists are made for the player:** from the settlement where they are, within the area of their wings, with at most three parcels waiting in one place. A simple route, counted 2.2 times as long as
  planned, must take about a quarter, half or three quarters of the day. Unit tests check that lists can be completed, and a bot that plays whole days.
- **The parcels wait** until they are fetched, and have time until the next morning. They take room in the hold like others. Everything about the contract is blue: lines on the board, places to fetch from on
  the map, in the land and as dome.
- **At the end of the day** each missing delivery costs 40 credits and 5 reputation; parcels of the contract still on board go back. What the player cannot pay becomes debt within its limit of 100.
- **Reputation with the franchise** goes from 0 to 100 and starts at 50. Each delivery brings 1. It decides about the pay of the next lists, from 75% to 125%.
- **Rest until morning** is the last line on every board. With deliveries missing it asks twice. Time jumps ahead, other parcels age, and all offers are renewed. With several players it needs everybody.
- Days off may follow each other. Fees or quotas that make this less attractive are an open idea.

### Emergencies and reputation

`Courier.Calls.cs`. Settlements call for help by radio, 2.5 minutes after the start of a game and then every 4 to 7 minutes, never two at once, not in a storm, without a contract, or in the last 5
minutes of a day. In the air, D-pad right (period) accepts and D-pad left (comma) refuses; on a pad, the call is the first line of the board. No answer within 30 s counts as refusing.

| Call | What to do |
|---|---|
| Illness, fire, roofs torn by a storm | Fetch serum (1 place), a fire engine (3) or tarpaulins (2) from another settlement |
| Lost hiker, stranded pilot | Find them 500 to 1200 m from the settlement, where a beam, a tent and somebody waving mark the place. Land within 25 m, and bring them back. They take 2 places and, as living cargo, suffer in fast travel |

- **Only what the player can manage:** both ways fit the energy on board, or a full tank after the stop on the way, and take at most 150 s of flying. The time limit is 2.2 times what the flight needs with
  stops. Measured with a bot: it needs 17% to 57% of the limit with any wings. Pay is about 100 to 220 credits with the first wings.
- **Storms as the cause:** a settlement that a storm from level 3 on has left within two minutes is the one to call in 3 of 4 cases. Nobody calls from below such a storm.
- **No room in the hold:** pressing twice leaves behind what is worth least. It costs 30% of the pay of each parcel; those of the contract are free and wait again where they came from. Passengers are never left behind.
- **Too late,** or brought back by the rescue: the call has failed. What is on board becomes an ordinary, late parcel.

**Reputation at each settlement,** 0 to 100, starts at 50, apart from that with the franchise. It decides about the pay of its offers (75% to 125%) and the price of its energy (150% to 50%).

| Event | Change |
|---|---|
| Helped | +15 |
| Delivery there, late | +2, -1 |
| Refused, or no answer | -1 |
| Accepted and failed | -15 |

### Saved games

- **Three places**, chosen at the start, where free flight can be chosen, too. Esc twice leads back there. X or Delete, pressed twice, starts one anew.
- **Saved at every landing on a pad** and after everything done there, also when leaving. A flight that is cut short starts again from the last pad.
- `SavedGame` (engine, no Godot) holds a description, the whole state and a checksum; `SaveFile` writes it to `user://saves`: to a new file first, then the one before becomes `.bak`, which is used if the newer
  one is damaged. Nothing is deleted: starting anew renames the old one to `.old`. Files of another version of the state are recognised and left alone.
- **Several players:** who is absent neither pays nor is waited for when resting, and time stands still for their parcels. If they come back on another day, their contract has
  ended without costs, and they choose a new one. How players are recognised: "Multiplayer" in [DESIGN.md](DESIGN.md).

### Treasures and sonar

- A treasure is the **heart** of a tiny Mandelbrot set, found by `Nucleus`. The land announces it, so players can learn to find one.
- The plane is divided into cells of 500 m. Each holds at most one treasure, chosen by a random number that follows from the cell, so
  everybody finds the same ones. Cells around a player are searched in the background, as layers are in Descent.
- **Sonar:** within 150 m it chimes by itself, faster and higher when nearer, also in a dive. It gives distance but not direction; the
  Special button shows the direction for a few seconds and costs 5 energy.
- Each has a depth of 20 to 1000×. Too deep ones sound different: a reason to come back with better diving gear.
- **Taking it:** at its scale, within 10 m. It is then gone for everyone.
- **Value** = 12 per doubling of depth: about 50 credits at 20×, 100 at 300×. Sold at any settlement.

### Upgrades and rescue

| Upgrade | Steps | Price |
|---|---|---|
| Tank | 100, 140, 200 | 150, 400 |
| Wings *(built)* | 4×, 12×, 40× | 600, 2000 |
| Diving | 50×, 250×, 1000× | 200, 500 |

**Rescue** is called by the player, never forced, by pressing Back or Enter twice: it brings them to the last settlement with a full tank for 40 credits, and the cargo
counts as late. Without money it becomes a debt to the franchise, at most 100, paid back with half of each pay. Ordinary jobs need
no energy, so there is always a way out of debt.

### Where it goes in the code

| Part | Place | Content |
|---|---|---|
| Rules | `src/Mandel.Games/Courier.cs`, `CourierJobs.cs`, `Settlement.cs`, `SettlementFinder.cs`, `Weather.cs`, `Courier.Days.cs`, `CourierContract.cs`, `Courier.Calls.cs`; planned: `CourierTreasures.cs` | Zones, energy, jobs, treasures, upgrades, `Write` / `Read` |
| Bot | `src/Mandel.Games/CourierBot.cs` | Plays through the normal controls, for tests |
| Display | `game/Games/CourierView.cs`, `CourierMap.cs`, `WeatherView.cs`, `SettlementView.cs`, `DomeView.cs`, `SettlementShape.cs`, `PadPaint.cs` | Board, map, houses, parcel, treasure, texts, sounds |
| Entry | `game/Main.cs` | `game=courier`, with its own file for sliders (`Tuning.Profile`) |

**State**

- *Per player:* energy, whether the zoom has been released at home scale, credits, debt, parcels with their state and deadline, treasures on board, upgrades, last settlement.
- *Shared:* settlements, offers of each settlement, treasures found near players, cells already emptied.

All of it is written by `Courier.Write`. Rules run on the host, and each player has parcels of their own, so several players stay possible. They share the offers.

**What the existing hooks do**

| Hook | Use |
|---|---|
| `ZoomRange` | Limits by zone, upgrades and nearness of settlements |
| `Wind` | Storms and winds |
| `Hour` | Time of day as part of the rules |
| `Joined`, `Left`, `WriteAbsent` | Coming back, also with a saved game: on the last pad with everything one had. Absent players are only in saved games |
| `Advance` | Time and weather, on every computer |
| `Summary` | Description of a saved game in the list |
| `Steer` | Zooms back with an empty tank, keeps height below 30 m, removes boost without energy |
| `Place` | Rescue, and loading a game |
| `Player.Impact`, `DroneState.Phase` | Fragile cargo, delivery. The impact is known only where the drone is flown; over a network it would have to be sent along |

**New in the engine,** all without knowledge of the game:

1. *(built)* `ZoomRange.Open`: a width down to which zooming in is never blocked for lack of a coast.
2. Mixing two looks by a share, and a factor for plants, set by the game (`Host.UseLook`). No new Godot objects per frame.
3. *(built)* `ChoicePanel`: a panel with a list of choices for the board, readable from a sofa.
4. *(built)* `GameView.Materials` and `building.gdshader`: things on the land in the same mist and light. `Scatter.Clearings`: areas without trees.
5. *(built)* `SavedGame`, `SaveFile`: see "Saved games".

### Looks of the zones

| Zone | First version |
|---|---|
| Home | Natural, with plants |
| Travel | Paler, hazier, no plants, settlements as lights |
| Dive | Dark and glowing, no plants |

Plants fade within the first doubling of scale, and colours change with the zoom, not in a leap. The land itself stays the same.

## 5. Plan

Each step ends with something to play. Size is relative.

| Step | Result | Size |
|---|---|---|
| 1. World | Fly between three settlements, zoom out to travel, tank, return | Large |
| 2. Deliveries | Board, cargo, pay, filling the tank, rescue | Medium |
| 3. Routes | Ten settlements from a seed, several parcels, map of the world | Large |
| 4. Travel | Storms and winds when zoomed out, seen on the map | Medium |
| 5. Daily contract | Lists of mandatory deliveries, time of day as part of the rules, saved game | Large |
| 6. Emergencies | Calls by radio, deliveries, stranded pilots, reputation, dropping parcels | Medium |
| 7. Treasures | Sonar, dive, take, sell; rescue of lost divers | Medium |
| **Decision** | **The owner plays. Is the choice between parcel and treasure fun?** If not, change the rules before building more | |
| 8. Progress | Upgrades | Medium |
| 9. Mood | Looks of the zones, sounds, parcel between the legs | Medium |
| 10. Balance | Values tuned by playing, merge into `main` decided | Small |

The order of travel, emergencies, treasures and lost divers is decided. The place of the daily contract is a suggestion: before the emergencies, as
these are meant to upset a plan, and the contract gives the player one.

**Risks**

| Risk | How it is met |
|---|---|
| Flying between settlements is dull | Seen in step 2: the loop works, but there were few choices. Hence steps 3 to 6. Cargo that changes the flying, a way along the coast |
| The tank does not force a choice | All values in one place, and a bot that reports pay and energy per minute for different ways of playing |
| Players cannot find the treasure in a dive | The sonar goes on in the dive; the direction can be bought |
| Houses float or sink on uneven land | Choose flat places; foundations reach into the ground |
| Zones change the picture with a leap | Blend with the zoom; `smooth` with `game=courier` |

## 6. Tasks

### Step 1: world

- [x] Engine: `ZoomRange.Open`, with unit tests: return possible far from any coast, other games unchanged
- [x] `Settlement.cs`: look at the candidates in the program, choose three, name them; unit test for dry and flat pads
- [x] `Courier.cs`: start, zones, stop at the home scale, limits near settlements
- [x] Energy: travel, dive, boost; height limit; return with an empty tank
- [x] `Write` / `Read` with checks for bad data, and the test with two worlds
- [x] `SettlementView.cs`: pad, houses, mast; light and name when zoomed out; direction and distance in the HUD and on the map
- [x] Gauge of the tank, zone and warnings in the HUD
- [x] Entry in `Main.cs`, sliders with a file of their own
- [x] Test `courier=<folder>`: bot flies between all settlements; pictures of each at home scale and zoomed out

### Step 2: deliveries

- [x] Jobs: offers, four kinds of cargo, state, deadline, pay; unit tests for each kind
- [x] Engine: panel with choices; board, with gamepad and keyboard
- [x] Filling the tank, credits
- [x] Rescue and debt; unit test that a player without money and energy can always earn some
- [x] HUD: destination, time left, state of the cargo
- [x] Bot takes jobs and delivers them

### Step 3: routes

- [x] `SettlementFinder`: search by cells, choice by seed, names; unit tests for level pads, distances and the same result each time
- [x] Settlements as state; drawing of any number of them, also added later
- [x] Hold, several parcels, offers that come and go
- [x] Map of the world with parcels, range and offers elsewhere
- [ ] **The owner plays:** does planning a route make a difference?

### Step 4: travel

Dangers come from the world itself, and the map warns of them. Monsters later, if still needed.

- [x] Storms at travel scale: drift, seen from afar and on the map, drain the tank. Fly around, or zoom in and pass below slowly. They follow from seed
      and time, so they need no state of their own
- [x] Winds that carry along or hold back, shown on the map, as a reason for other ways than the straight one
- [x] A way to pass over a settlement without being taken in: a visible dome to fly into or above
- [x] Bot that flies around storms, and tests
- [x] Storms that can bring a player down, depending on the wings; hull, crash, warnings; areas that open with better wings
- [x] Five levels of storms, from 3 on down to the ground; safe when landed; calm start
- [ ] **The owner plays:** are the five levels fair and different enough? Are the domes intuitive?

### Step 5: daily contract

Idea and decisions in [Courier-Game-Idea.md](Courier-Game-Idea.md), "The daily contract".

- [x] Time of day as state of the world; slider and key for it locked in Courier
- [x] Lists to choose from in the morning, checked for being possible; unit tests, also by bot
- [x] Parcels that wait at settlements, apart from the offers; marked on the map
- [x] Reckoning at the end of the day: pay, bonus, penalty within the limit of debt; rest until morning
- [x] Engine: saving and loading; Courier saves at each landing in a settlement. Test: damaged file, file of an older version
- [ ] **The owner plays:** are the lists right in number and pay? Does a day feel too long or too short?

### Step 6: emergencies

- [x] Radio: calls with a time limit to answer; only ones that can be managed, never two at once
- [x] Emergency deliveries, stranded pilots at home scale
- [x] Leaving parcels behind, at a price
- [x] Reputation per settlement: pay, price of energy; shown above the board
- [x] Storms as the cause of calls
- [ ] **The owner plays:** do calls come too often or too rarely? Are they worth interrupting a plan?

### Step 7: treasures

- [ ] `CourierTreasures.cs`: cells, search in the background, the same result for everyone; unit tests
- [ ] Sonar with direction for energy; other sound for too deep ones
- [ ] Display at depth, taking, selling
- [ ] Measure the frame time near a treasure, where the land needs more iterations
- [ ] Bot dives during a delivery; report of pay and energy per minute with and without dives
- [ ] Rescue of lost divers, found by sonar
- [ ] **The owner plays and decides**

### Step 8: progress

- [x] Wings on the board
- [ ] Tank and diving gear on the board

### Step 9: mood

- [ ] Engine: mixing looks, factor for plants; looks of the three zones
- [ ] Parcel between the legs, sounds for job, delivery, sonar and warnings

### Step 10: balance

- [ ] Tune the values; update this document with the final ones
- [ ] Section in `DESIGN.md`
- [ ] Full checks, and the decision about `main`

## 7. After the prototype

The large dragonfly with a cargo hold as an upgrade (the craft is fixed per game today and must become a choice per player), more
settlements, communities that grow and turn the desert around them green, characters, museum. Settlements founded during the game
are possible already (`SettlementFinder.Find`).
