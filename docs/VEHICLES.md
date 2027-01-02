# Vehicle designs

Sketches for the craft that replaces the simple drone. The small solarpunk dragonfly (D3) with legs and
the large one with its head as the cockpit are built. See the last sections. All of them fit the
present flight model, as only the appearance changes. The sketches judge shape and character; finished models would have more detail.

The sketches are made by `prototype/vehicles/render.sh`; the head of that file explains its use.

## First round: ten ideas

![Overview](designs/first-overview.jpg)

Details, also while flying and at night: [technical](designs/first-technical.jpg), [biological](designs/first-biological.jpg),
[abstract](designs/first-abstract.jpg).

| | Design | Movement | Strength | Weakness |
|---|---|---|---|---|
| 1 | Ducted quadcopter | Rotors spin, whole craft tilts | Explains the flight controls at once | Least surprising |
| 2 | Ring wing | Two fans turn against each other inside the ring | Simple, strong outline | Hard to see which way it points |
| 3 | Twin-fan flyer | Fans swivel: level to hover, tilted to fly fast | Shows calm and sport flight visibly | Looks more like a vehicle with a pilot |
| 4 | Dragonfly | Wings whir, tail steers in turns | Real dragonflies hover and dart like the drone | A large insect is not for everyone |
| 5 | Manta ray | Slow wing beats, glides when fast, tail trails | Very graceful, glowing spots at night | Hovering needs a gentle wing beat |
| 6 | Jellyfish | Bell pulses, tentacles trail | Most beautiful at night | Less suited to sport flight; hides part of the view |
| 7 | Mandelbrot craft | Glowing rim reacts to speed and zoom | Unique to this game | Outline only clear from above |
| 8 | Armillary sphere | Rings turn with direction, tilt and zoom | Movement shows what the player does | Front and back look alike |
| 9 | Crystal swarm | Closes to an arrow when fast, spreads out when hovering | Most lively; could scatter on a collision | Restless; hardest to get right |
| 10 | Paper crane | Folded wings flap and bank | Charming, a lantern at night | Thin from behind |

Claude's suggestion from this round: 5, then 7. The user chose to explore 4, as a machine, and 9 further.

## Second round: dragonfly and crystal swarm in five styles

![Overview](designs/styles-overview.jpg)

Details, also as seen while flying: [dragonfly](designs/styles-dragonfly.jpg), [crystal swarm](designs/styles-swarm.jpg).

Each comes as a small explorer without a crew and as a craft with a pilot, about 5 m from wing tip to wing tip.

| Style | Materials | Dragonfly | Crystal swarm |
|---|---|---|---|
| 1 Steampunk | Walnut, brass, copper, amber | D1: canvas wings, gears, tail propeller; boiler behind the pilot | S1: amber crystals in brass caps around a glowing core; open boat in a brass ring |
| 2 Shinto pastoral | Red lacquer, paper, straw rope, dark roof tiles | D2: paper wings, lanterns as eyes, bells on the tail; roof on posts | S2: folded paper blades around a small shrine; open pavilion |
| 3 Solarpunk | White ceramic, light wood, glass, plants | D3: wings of solar cells, garden on the back | S3: leaves of solar glass around a plant; glass sphere with a garden |
| 4 Old-World cosy | Painted planks, roof tiles, patchwork, stained glass | D4: patchwork wings, tiled roof, flower boxes; cottage behind the pilot | S4: stained-glass panes around a lantern; boat with a cottage |
| 5 Iyashikei | Rounded shapes, cream and soft colours | D5: round windows, large calm eyes; cat on the roof | S5: sea-glass pebbles around a small round face; egg-shaped cabin, pilot with a cup of tea |

What holds for all styles:

- **Dragonfly:** clear direction, easy to read from behind, room below for cargo. One seat behind the pilot fits into the crewed size,
  more need a longer body. Ordinary animation: wings, tail, lean.
- **Crystal swarm:** the pieces are the wings, so their formation can show speed, zoom and damage. The cabin is free in shape, so it
  holds passengers most easily. More work, and seen level from the front the wings are thin.
- The roof of D2 hides the pilot from behind; S5 is a blank egg from behind and needs a window or a lamp there.
- Small and crewed craft share their parts, so building both costs clearly less than two designs.
- The style of the craft suggests a style for everything else that is built in the world, such as gates, menus and sounds.

Claude's suggestion was D4, then S2. The user chose D3.

## Solarpunk dragonfly (D3) in detail

![Small and large, four views each](designs/solarpunk-dragonfly.jpg)

- No plants on the craft. Wings of solar cells, white ceramic hull, wooden frames, tail fins shaped like a leaf.
- The eyes are the headlights: oval housings with reflector, bulb, ring of light and glass lens, turned slightly outwards and down.
- Large version: cockpit and cabin are one hull of full height. Pilot in front, two rows of two seats behind; the last row can take
  luggage. Windows at the height of the heads, a door with a step on each side, warm light inside at night.

### Variant with legs

![With legs, five views each](designs/solarpunk-dragonfly-legs.jpg)

Six jointed legs replace the skids, otherwise the craft is the same. They fold back along the belly in flight and come out near the
ground, which shows that the craft can land. They take away the likeness to a helicopter. On the large version the front and middle
legs sit before the door and the rear ones behind it, so that the door stays free. The version with skids is kept as the alternative.

In the game, the legs follow photographs of real dragonflies and differ from this sketch, see [DESIGN.md](DESIGN.md).

## Large dragonfly with the head as cockpit

![Eight views](designs/large-dragonfly.jpg)

The user's idea, closer to the insect than the large version with a cabin above, which is kept as the alternative.

- **Head:** the cockpit, with two seats side by side. The two compound eyes are its windows, six-sided panes in wooden
  frames. In the game they meet in one wide bubble with a slim post, as on small helicopters, since the thick beam between two domes of the
  sketch hid too much; the pilot sits far to the left. The cells are large, as small ones hide the crew and spoil the view from the seat.
  Stick and lever are those of a helicopter; the instruments are on a slim stalk in the middle, so that the view down stays free.
- **Headlights** sit on the face below the eyes, which are now windows. The three small eyes of the insect between the large ones are
  position lamps.
- **Chest:** the cargo hold, with a door that swings up on each side. It carries the wings and the legs.
- **Tail** of ten segments with leaf-shaped fins; legs, wings and materials as on the small one.
- From behind, as while flying, only the rims of the eyes show. The crew is seen from the side, when landed, and in turns.
