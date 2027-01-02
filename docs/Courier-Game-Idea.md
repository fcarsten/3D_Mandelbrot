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

## Risks and how to treat them

| Risk | Treatment |
|---|---|
| Flying from A to B gets dull | Cargo changes how to fly: fragile, heavy, urgent, or unable to stand zooming out, which forces the long way through the land |
| The game is very large: economy, characters, shops, combat | No combat at first. Characters talk by radio or text, and nobody walks around |
| Being broke and then paying for a rescue is a downward spiral | Rescue creates a debt to the franchise, with a limit. Basic jobs are always available |
| Treasures feel random | They are the "hearts" from [DESCENT-NEXT.md](DESCENT-NEXT.md), tiny Mandelbrot sets. The land announces them, so players learn to find them |
| Settlements vanish when zoomed out and are huge when zoomed in | Lights from above; no dives inside them |
| Dangers need a lot of work | The world itself first: storms when zoomed out, growing energy drain at depth. Pirates and monsters later, if still needed |

## Ideas to consider

Owner's ideas of January 2027, with suggestions. Nothing here is decided.

### Time goes faster when zoomed out

Perhaps also when zoomed in. Flying on the ground must never be faster in game time, and a dive must not take too long.

- Suggested rule: the clock runs with the square root of the scale, about 3 times as fast at 10×. Distance grows 10 times, so fast travel still gains a factor of 3.
- In a dive the clock stays normal at first. Half a minute to a minute is already a real price with a parcel on board; slower would make dives free, faster would forbid them.
- It adds mood (the sun moves visibly) and a way to balance time limits, but hardly a new decision, as zooming out remains the quicker way.
- With several players, each at another scale, only what belongs to one player can run faster: time limits of parcels, daylight. Storms and
  offers follow the time of the world.

### Emergency missions by radio

Deliveries or rescues, offered at any time. Refusing may cost reputation.

- They interrupt a plan, which makes planning interesting: room in the hold, energy and time limits suddenly compete with something more important.
- Only calls that the player can manage with their energy, or with one stop on the way. At most one every few minutes, and never two at once.
- **Reputation** per settlement: better and better-paid offers, cheaper energy. Helping gains a lot, refusing costs little, and accepting and then failing costs the most.
  A punishment for bad luck would feel unfair.
- An emergency needs room in the hold, so parcels must be possible to drop, at a price.
- **Rescue:** a stranded pilot at home scale first. A lost diver needs the sonar, so it comes after the treasures. The rescued person travels as living cargo.
- Storms can be the cause: one passes a settlement, and shortly after it calls for help.
- Controls: D-pad right accepts, left refuses; no answer within half a minute counts as refusing.

## Next step

Design, plan and task list of the first playable version: [COURIER-PROTOTYPE.md](COURIER-PROTOTYPE.md).
