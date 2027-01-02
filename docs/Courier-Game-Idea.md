# Game Idea: Professional Courier.

## Setting

* Small settlements in a to be determined zoom range of the Mandelbrot settlements
* Further zoomed out areas can only be used for fast travel. May contain some dangers (TBD). Have "fuel" cost to reach and use. Capability can be upgraded for in game currency.
* Further zoomed in areas can be dived into to locate and retrieve some types of treasure. 
* Distinct Graphical differences for those 3 zones. Rendering as well as content, e.g. vegetation only in settlement zone. 

## Story

* Player/ protagonist has graduated from pilot school and entered into a franchise contract taking over a small, derilict courier business in a mandelbrot settlement.
* Goal progression: Rebuild business and community to unlock new content and areas.
* Player can do transport missions between settlements to earn money.
* Money can buy better vehicles or improvements to current vehicles (range, enable and improve fast travel capabilities, enable and improve diving capabilities)
* Pilot hobby is diving for treasures. Treasures can be sold to get more money or donated to local community / museum to improve community. 
* Zoom out travel enhancements allow to reach areas/ settlements further away, new settlements unlock new content and more lucrative contracts.
* Zoom in travel enhancements allow to reach deeper and more valuable treasures, increase time player can stay at depth. 
* Player gradually improves their business (repair derilict building and features, better vehicles, ...)
* Player gradually improves communities (Unlock additional shops and servvices; additional items offered in shops)

## Fast Travel (Zoom out)
* Fast Travel costs energy. 
* The better the fast travel capability the more the player can zoom out and/ or remain in zoom out mode.
* Maybe some kind of increased danger with zoom level or duration of stay to make it entertaining. Maybe environmental dangers or things like pirates.

## Diving (Zoom in)

* Diving costs energy. The deeper the more. Staying at depth costs energy. After or as energy runs out player automatically gets zoomed out again to normal residence level. Depth areas may also contain other dangers / enemies.
* Deeper dive also increaeses value of treasures but also dangers.
* Progression by getting better diving capability, treasure location capability, potentially be able to buy maps to treasures in shop, special treasure missions.
* Maybe have monsters at depth and some form of combat to deal with them.

## Others

* Player can't permanently die, but may get in situations where they need to get retrieved by search and rescue. This can cause a financial penalty (rescue cost or insurance cost)
* Player can explicitly call Search & Rescue retrieval to get back home from anywhere. May incur costs, but less than emergency.
* Player gradually builds relationships with NPCs which can unlock additional content.

## The core: diving during a delivery

* A dive ends where it began, so the player can dive **while carrying a parcel**.
* Sonar goes off during a delivery when a treasure is nearby. The player decides whether to follow it.
* Fast travel and diving use **one shared tank**. Energy spent on a treasure is missing for the way to the customer.
* So the two halves of the game compete: parcel on board, a deadline, half a tank, and the sonar chimes. Dive?

## Decisions

| Question | Decision |
|---|---|
| One tank for travel and diving? | Yes |
| Start with the small dragonfly and earn the large one? | Yes, to be tried |
| Length of a delivery | 1 to 5 minutes. Longer in the worst case, above all later in the game and without fast travel |
| Relation to Descent | Courier replaces it as the main game. The code of Descent stays for later ideas |
| Start | The program starts with Courier, standing on a pad |
| Several jobs at once? | Yes, limited by the size of the parcels. This makes routes worth planning |
| How many settlements? | About ten to start with, at very different distances |
| How is the world made? | The first settlements by hand, the others by rules from a seed, kept as state. Entirely by hand, the game could not add any; entirely at random, no two players would share a world |
| What comes before the treasures? | Travel when zoomed out, as it may influence the design of dives |
| Dangers | Storms and winds first, with warnings on the map. Storms have five levels; strong ones reach the ground, where only landing protects. Better wings get through, or above. Monsters later, if still needed |
| Size of the world | So large that the player starts in a small area. Better wings, bought with earned money, reach further out and open more areas |
| Emergency missions and reputation? | Yes, see below |
| Faster time when zoomed out? | No. It adds mood but no new choice, as zooming out stays the quicker way, and players at different scales could not share a clock |

## Risks and how to treat them

| Risk | Treatment |
|---|---|
| Flying from A to B gets dull | Cargo changes how to fly: fragile, heavy, urgent, or unable to stand zooming out, which forces the long way through the land |
| The game is very large: economy, characters, shops, combat | No combat at first. Characters talk by radio or text, and nobody walks around |
| Being broke and then paying for a rescue is a downward spiral | Rescue creates a debt to the franchise, with a limit. Basic jobs are always available |
| Treasures feel random | They are the "hearts" from [DESCENT-NEXT.md](DESCENT-NEXT.md), tiny Mandelbrot sets. The land announces them, so players learn to find them |
| Settlements vanish when zoomed out and are huge when zoomed in | Lights from above; no dives inside them |
| Dangers need a lot of work | The world itself first: storms when zoomed out, growing energy drain at depth. Pirates and monsters later, if still needed |

## Emergency missions

Deliveries or rescues, offered by radio at any time. The player may refuse. The idea is accepted; the details are a first version.

- They interrupt a plan, which makes planning interesting: room in the hold, energy and time limits suddenly compete with something more important.
- Only calls that the player can manage with their energy, or with one stop on the way. At most one every few minutes, and never two at once.
- **Reputation** per settlement: better and better-paid offers, cheaper energy. Helping gains a lot, refusing costs little, and accepting and then failing costs the most.
  A punishment for a call at a bad moment would feel unfair.
- An emergency needs room in the hold, so parcels must be possible to drop, at a price.
- **Rescue:** a stranded pilot at home scale first. A lost diver needs the sonar, so it comes after the treasures. The rescued person travels as living cargo.
- Storms can be the cause: one passes a settlement, and shortly after it calls for help.
- Controls: D-pad right accepts, left refuses; no answer within half a minute counts as refusing.

## The daily contract

**Idea of the owner:** the franchise contract gives the player a list of mandatory deliveries every morning, with a penalty for those not completed. Perhaps there are
several lists to choose from, for a varying challenge and to gain time for other activities, such as hunting for treasures. Other jobs, emergencies and treasures come on top.

**Why it fits:** it gives each day a goal, a beginning and an end, and a reason to plan. Free jobs, emergencies and treasures then compete with a duty, not only with each other.

**Suggestions, not decided:**

| List | Deliveries | Effect |
|---|---|---|
| Light | 2 | Little pay, much free time: a day for treasures |
| Normal | 4 | Usual pay |
| Demanding | 6, far or difficult | Bonus, and reputation with the franchise |
| Day off | None | Costs a fee, and not on two days in a row |

- A day takes 24 minutes, as now. With 1 to 5 minutes per delivery, the normal list fills about half of it. To be measured with the bot.
- The parcels wait at their settlements until they are fetched, apart from the offers on the boards, and are marked on the map in a colour of their own. Several can
  be taken on one trip, within the size of the hold.
- Each list must be possible to complete in the day, with stops to fill the tank. The game checks this before offering it.
- **Penalty:** money for each missing delivery. What the player cannot pay adds to the debt, which keeps its limit, so a bad day is no downward spiral. Who accepted an
  emergency on that day is excused for one delivery.
- After finishing, the player may rest at a settlement until the next morning, or go on.
- **The time of day becomes part of the rules.** Today each player's display has a clock of its own, with a slider and a key (T) to move it. In Courier it must follow the world,
  and both must be locked. With several players, the day is the same for all, each has a list of their own, and resting needs everybody.
- A contract lasts longer than a session may, so saving the game should come with it.

## Next step

Design, plan and task list of the first playable version: [COURIER-PROTOTYPE.md](COURIER-PROTOTYPE.md).
