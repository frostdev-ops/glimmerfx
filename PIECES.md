# The effects

Made by `tools/catalog.py` from `mod/catalog` and `mod/blocks`: change those, not this file. "More Spells" is the name the effect has there, where it differs.

**135 effects**, 42 of them run until stopped, and 19 sequence(s). **79 pictures**: 45.4 MB in the package, 125.9 MB in memory. The game has one definition for each effect.

## cast-: at the hand

| Name | More Spells | What it looks like | Class | Metres | Length | Sprites | Pictures | Limits |
|---|---|---|---|---|---|---|---|---|
| `cast-berries` |  | Red berries swell in the palm and drop into it, surrounded by green leaves. | small | 0.4 | 1.6 s | 93 | 0.7 MB | no tint: berries and leaves keep their own colours; size 1 to 4; speed 0.5 to 1.25; brightness 0.55 to 1.3 |
| `cast-flame` | `cast-ember` | Sparks are drawn into the fist, then a flame stands up out of it. | small | 0.8 | 0.8 s | 40 | 11.2 MB | speed 0.5 to 1.5; warm tints burn like real fire |
| `cast-frost` |  | Needles of ice grow out of the fist and cold breath sinks from it. | small | 0.8 | 1.4 s | 51 | 1.5 MB |  |
| `cast-gather` | `cast-gift` | Bright streaks pull inward from around the hand into a brief flash. | small | 0.6 | 0.5 s | 15 | 0.0 MB |  |
| `cast-leaf` |  | Leaves and motes spiral upward out of the palm. | small | 0.9 | 1.4 s | 46 | 0.4 MB |  |
| `cast-rune` |  | A ringed star sign opens before the hand, turns, then bursts into sparks. | small | 0.8 | 0.9 s | 27 | 2.8 MB | size 0.4 to 2; speed 0.75 to 1.25 |
| `cast-shadow` | `cast-veil` | Black fire takes the fist, smoke peels off it and the edge glows. | small | 1 | 1.5 s | 47 | 7.0 MB | brightness 0.4 to 1.3; count 0.5 to 2 |
| `cast-spark` |  | Small arcs crawl over the fist and jump off it. | small | 0.7 | 1 s | 49 | 1.4 MB | speed 0.75 to 2 |
| `cast-star` | `cast-dawn` | Rays open from the hand as if a small sun rose in it. | small | 0.9 | 1.1 s | 51 | 1.4 MB | size 0.4 to 2 |
| `cast-thunder` | `cast-press` | Clouds and sharp streaks pull inward from all round the hand into a bright core. | small | 1.2 | 0.7 s | 49 | 0.5 MB |  |
| `cast-water` | `cast-dew` | Wobbling drops drift into the hand and join into one larger drop. | small | 0.7 | 1 s | 30 | 0.4 MB | speed 0.75 to 2 |
| `cast-wind` | `cast-gale` | Torn bands of dust and fine bright threads whirl around the arm. | small | 1 | 1.1 s | 191 | 2.8 MB |  |

## bolt-: in flight

| Name | More Spells | What it looks like | Class | Metres | Length | Sprites | Pictures | Limits |
|---|---|---|---|---|---|---|---|---|
| `bolt-boulder` | `bolt-meteor` | A burning stone with a long tail of flames and smoke that hangs in the air. | event | 3 | until stopped | 138 | 24.1 MB | count 0.4 to 2; warm tints burn like real fire |
| `bolt-comet` |  | A small comet with one clean thread behind it that ends in a point. | small | 0.7 | until stopped | 116 | 0.0 MB | speed 0.5 to 1.3; count 0.4 to 2 |
| `bolt-drop` |  | A wobbling ball of liquid that sheds drops. | small | 0.6 | until stopped | 82 | 0.5 MB | count 0.4 to 2 |
| `bolt-flame` |  | A ball of fire that sheds flames on its way, where they grow, tear and burn out. | small | 1.2 | until stopped | 133 | 23.8 MB | size 0.4 to 3; speed 0.5 to 1.3; count 0.75 to 2; warm tints burn like real fire |
| `bolt-frost` |  | A turning lump of ice that smokes with cold and leaves a thin line and fine grit. | small | 0.8 | until stopped | 120 | 2.8 MB | count 0.4 to 2 |
| `bolt-hand` |  | An open hand of bone in flight, fingers up, cold smoke torn off its wrist. | small | 0.9 | until stopped | 62 | 2.8 MB | size 0.4 to 1.5; count 0.4 to 2 |
| `bolt-iron` | `bolt-forge` | A piece of white-hot iron that sheds sparks and a little dark smoke. | small | 0.6 | until stopped | 113 | 1.8 MB | count 0.4 to 2 |
| `bolt-rift` |  | A ragged lance of darkness with a bright rim and arcs that tear at its edges. | small | 3.5 | until stopped | 136 | 11.2 MB | size 0.4 to 2; count 0.4 to 1.3 |
| `bolt-shadow` | `bolt-shroud` | A hole in the air with a bright rim that burns black. | small | 0.8 | until stopped | 118 | 8.5 MB | size 0.4 to 3; count 0.4 to 2 |
| `bolt-shard` |  | A long splinter that flies point first and turns slowly, light on its edges. | small | 0.9 | until stopped | 275 | 0.1 MB | speed 0.5 to 1.5; count 0.6 to 2 |
| `bolt-spark` |  | A knot of arcs that never holds still. | small | 0.8 | until stopped | 50 | 1.4 MB | count 0.6 to 2 |
| `bolt-star` |  | A bright point with two threads of light wound round its way. | small | 0.8 | until stopped | 97 | 0.0 MB | speed 0.5 to 1.3; count 0.75 to 2 |
| `bolt-venom` | `bolt-gob` | A heavy, glossy drop of venom that wobbles, drips and tears off strings. Green, or the colour of the tint. | small | 1.3 | until stopped | 40 | 2.5 MB | size 0.4 to 3; brightness 0.4 to 1.6 |
| `bolt-water` | `bolt-wave` | A body of blue water in flight, torn and foaming. | small | 1.4 | until stopped | 83 | 12.6 MB | no tint: the water stays blue; the spray and the light take the colour; count 0.4 to 2 |

## hit-: where something is struck

| Name | More Spells | What it looks like | Class | Metres | Length | Sprites | Pictures | Limits |
|---|---|---|---|---|---|---|---|---|
| `hit-ash` | `ash-fall` | A dark cloud of ash stands up, embers in it, and leans away on the wind. | strong | 2.5 | 6.2 s | 303 | 3.2 MB | size 0.9 to 1.5; speed 0.5 to 1.5; brightness 0.4 to 1.5; count 0.4 to 2 |
| `hit-blow` |  | A blunt blow on a body: dust is beaten out of the cloth and a quick hard spray flies off. | small | 1.6 | 1.1 s | 53 | 2.2 MB | brightness 0.85 to 1.5 |
| `hit-chill` |  | Cold is drawn in and then sinks down the body. | small | 1.2 | 2.3 s | 91 | 1.8 MB | size 0.4 to 2; count 0.4 to 2 |
| `hit-earth` | `hit-grit` | Earth is thrown up: stones, crumbs, and dust that runs out low and hangs. | small | 2.2 | 1.7 s | 62 | 11.5 MB | count 0.4 to 2 |
| `hit-flame` |  | A ball of fire tears open, throws tongues and sparks, goes black and dissolves. | small | 2 | 0.9 s | 25 | 11.2 MB | count 0.4 to 2; warm tints burn like real fire |
| `hit-frost` |  | Ice shoots out in needles and breaks, and the splinters fall to the ground. | small | 1.8 | 1.1 s | 75 | 2.9 MB | count 0.4 to 2 |
| `hit-grasp` |  | A hand of bones reaches out of black smoke, closes and falls to smoke. | small | 1.2 | 1.7 s | 33 | 2.8 MB | size 0.4 to 2; count 0.4 to 2 |
| `hit-iron` | `hit-forge` | A hammer blow on hot iron: a white point and a shower of sparks that bounces. | small | 2 | 1.5 s | 108 | 2.8 MB | count 0.4 to 2 |
| `hit-rift` |  | A lance of darkness tears open: black and bright flames shoot out. | small | 2.6 | 1.7 s | 130 | 8.4 MB | size 0.4 to 2; count 0.5 to 2 |
| `hit-shadow` | `hit-shroud` | The light falls in, then black smoke bursts out with a burning edge. | small | 1.8 | 1.6 s | 79 | 4.3 MB | size 0.4 to 3; speed 0.5 to 1.5; brightness 0.4 to 1.5; count 0.4 to 2 |
| `hit-slash` | `slash` | A cut that hangs in the air for a moment. | small | 1.8 | 0.6 s | 158 | 0.1 MB |  |
| `hit-spark` |  | Arcs stand in the air for a blink and rain sparks. | small | 1.8 | 1.1 s | 82 | 2.8 MB | count 0.4 to 2 |
| `hit-star` |  | A star flares: long thin rays, a ring that opens and dust that hangs. | small | 4.2 | 1.1 s | 82 | 1.4 MB | count 0.4 to 2 |
| `hit-venom` | `hit-gob` | A thick drop bursts: a low crown, strings, drops and a hiss of vapour. | small | 1.4 | 1.6 s | 58 | 9.8 MB | count 0.4 to 2 |
| `hit-water` | `hit-splash` | Water bursts on what it hits: threads fly, break into drops and fall. | small | 1.6 | 0.9 s | 41 | 7.0 MB | size 0.4 to 2; count 0.4 to 2 |

## blast-: a big impact

| Name | More Spells | What it looks like | Class | Metres | Length | Sprites | Pictures | Limits |
|---|---|---|---|---|---|---|---|---|
| `blast-clap` |  | One hard, flat ring of pressure: the air shivers twice and the dust jumps. | strong | 6 | 1 s | 235 | 18.6 MB | brightness 0.4 to 1.5 |
| `blast-dusk` |  | Night runs out over the ground as a dark cloud with a bright edge; stars light up in it and sink. | event | 20 | 3.1 s | 536 | 0.4 MB | count 0.6 to 2 |
| `blast-flame` | `blast-fire` | Fire bursts out of the ground, rolls up into itself and leaves a drift of smoke. | strong | 8 | 3.4 s | 116 | 33.6 MB | brightness 0.4 to 1.5; warm tints burn like real fire |
| `blast-frost` |  | Ice stands out of the blow in long needles, then breaks and falls glittering. | strong | 8 | 1.9 s | 183 | 3.3 MB | brightness 0.4 to 1.5 |
| `blast-glass` |  | Dust is pulled in, then cracks stand in the air and glass falls. | strong | 6 | 2.2 s | 441 | 17.1 MB | speed 0.75 to 1.4; brightness 0.4 to 1.5 |
| `blast-stomp` |  | A heavy stomp: a low ring of dust runs out, stones skip ahead, earth jumps up and a cloud hangs. | strong | 6.3 | 2.6 s | 179 | 13.3 MB | brightness 0.85 to 1.5 |
| `blast-thunder` |  | A breath of light races out and drags dust off the ground. The middle is empty. | strong | 8 | 1.4 s | 73 | 10.2 MB | brightness 0.6 to 1.5 |
| `blast-water` |  | A body of water bursts: a crown opens, breaks into drops and leaves the ground wet. | strong | 6 | 6.5 s | 59 | 12.9 MB | brightness 0.4 to 1.5 |

## wave-: a ring that runs out over the ground

| Name | More Spells | What it looks like | Class | Metres | Length | Sprites | Pictures | Limits |
|---|---|---|---|---|---|---|---|---|
| `wave-dust` |  | A wall of dust rolls out over the ground, tears open and hangs. It is dust coloured: a tint only stains it. | strong | 17 | 4.2 s | 388 | 13.3 MB | brightness 0.6 to 1.5 |
| `wave-light` |  | A wave of light runs out along the ground in streaks and leaves motes standing. | strong | 19 | 1.9 s | 272 | 2.8 MB | size 0.4 to 3.3; brightness 0.4 to 1.5 |
| `wave-shadow` | `wave-shroud` | A black wave runs over the ground: tongues of black fire and rolling smoke. | strong | 20 | 2.2 s | 581 | 7.4 MB | size 0.4 to 2.5 |
| `wave-wind` | `wave-air` | A front rolls out and curls over higher than a person, earth and grass thrown ahead. | strong | 10 | 1.8 s | 324 | 12.2 MB | brightness 0.6 to 1.5 |

## beam-: a line from one point to another

| Name | More Spells | What it looks like | Class | Metres | Length | Sprites | Pictures | Limits |
|---|---|---|---|---|---|---|---|---|
| `beam-bolt` |  | Forked lightning that strikes again twice; the last path glows on and smokes. | strong | 1 | 1.9 s | 121 | 4.2 MB | size 0.4 to 2; speed 0.5 to 1; a line |
| `beam-draw` |  | Sagging threads of light with dark edges and glowing drops, pulled from the far end to the start. | strong | 0.7 | until stopped | 415 | 1.8 MB | size 0.4 to 2; count 0.7 to 1; a line |
| `beam-earth` | `beam-crumbs` | Torn earth and dust stream from the far end back to the start, clods fall out. A tint stains the dust. | small | 1.1 | 1.1 s | 324 | 3.2 MB | size 0.4 to 3; brightness 0.4 to 1.6; a line |
| `beam-hold` |  | A held beam with winding strands, sinking mist and bright spray thrown back from the far end. | strong | 1.1 | until stopped | 155 | 4.7 MB | size 0.4 to 2; a line |
| `beam-lattice` |  | A bright line freezes into a crackling lattice of crystals, hangs, then breaks and falls. | small | 0.8 | 1.6 s | 202 | 6.0 MB | size 0.4 to 2; a line |
| `beam-ray` |  | A white-hot thread that throws licks and sparks, then breaks into glowing pieces. | small | 0.8 | 1.6 s | 120 | 2.8 MB | size 0.4 to 2; a line |
| `beam-rot` |  | Two thin threads wind about each other and burn out; soot and embers rain from the line. | strong | 0.9 | 1.8 s | 460 | 2.1 MB | size 0.4 to 2; a line |
| `beam-shaft` |  | A widening shaft of soft, streaked light with glittering motes that fades from the start. | small | 1.6 | 0.9 s | 65 | 1.4 MB | size 0.4 to 2; speed 0.5 to 1; a line |
| `beam-siphon` |  | Dark-edged tendrils and glowing drops wind from the far end back to the start. | strong | 0.8 | until stopped | 119 | 2.1 MB | size 0.4 to 2; a line |
| `beam-stream` |  | Bright motes and faint wisps arch in curved streams from the start into the far end. | small | 0.5 | 1.5 s | 370 | 1.4 MB | size 0.4 to 2; speed 0.5 to 1; a line |
| `beam-thread` |  | One thin bowed thread of light flies across behind a sparkling head and draws in behind it. | small | 0.4 | 0.8 s | 188 | 0.0 MB | size 0.7 to 4; a line |
| `beam-vine` |  | A thorny vine shoots out in coils, opens its leaves, is pulled taut, dries, breaks and falls. | strong | 0.7 | 1.45 s | 309 | 0.7 MB | brightness 0.4 to 1.6; count 0.7 to 2; a line |

## cone-: forward from one point

| Name | More Spells | What it looks like | Class | Metres | Length | Sprites | Pictures | Limits |
|---|---|---|---|---|---|---|---|---|
| `cone-earth` |  | Dirt is torn loose at one point and flies ahead: clods, crumbs and the dust that hung on them. | small | 3.5 | 2 s | 72 | 13.3 MB | brightness 0.85 to 1.5 |
| `cone-flame` |  | Fire pours forward in torn tongues, opens into a rolling cloud and fades in the air. | strong | 8 | 2.8 s | 145 | 23.8 MB | size 0.4 to 3; count 0.7 to 2; warm tints burn like real fire |
| `cone-frost` | `cone-breath` | A pale breath of frost with long threads in it. A tint colours the threads, the breath stays pale. | strong | 10 | 1.9 s | 206 | 6.0 MB | count 0.7 to 2 |
| `cone-mist` |  | One breath of mist from a mouth: it comes strong, slows, rises a little and is gone. | small | 0.9 | 1.7 s | 34 | 1.8 MB | size 0.7 to 4; brightness 0.7 to 1.3; count 0.7 to 2 |
| `cone-wind` | `cone-gust` | A gust seen by what it carries: sandy dust, leaves and streaks of air. A tint colours only the streaks. | strong | 8 | 2.3 s | 148 | 3.5 MB | brightness 0.6 to 2; count 0.7 to 2 |

## aura-: around a body

| Name | More Spells | What it looks like | Class | Metres | Length | Sprites | Pictures | Limits |
|---|---|---|---|---|---|---|---|---|
| `aura-burst` |  | Flames spring off a body in its own shape, a low ring of fire runs out from the feet, sparks fly. | strong | 2.8 | 1.8 s | 288 | 18.2 MB | speed 0.5 to 1.5; count 0.8 to 2; warm tints burn like real fire |
| `aura-burst-beast` |  | Flames spring off a body on four legs in its own shape, a low ring of fire runs out, sparks fly. | strong | 4.4 | 1.8 s | 308 | 18.2 MB | speed 0.5 to 1.5; count 0.8 to 2; warm tints burn like real fire |
| `aura-chain` | `bind-chain` | A loop of chain snaps shut round a body and stays, a glint running round it. | small | 1.2 | until stopped | 168 | 0.2 MB | size 0.9 to 4; count 0.7 to 2 |
| `aura-drip` |  | Liquid runs down the body in thin threads, drips off and splashes at the feet. | small | 1.2 | until stopped | 85 | 7.0 MB | size 0.8 to 1.3 |
| `aura-feathers` |  | Down feathers sink round somebody and rock from side to side. Faint at night. | small | 1.6 | until stopped | 10 | 0.3 MB | size 0.8 to 4; brightness 0.6 to 2; count 0.7 to 2 |
| `aura-flame` |  | Small flames lick up the body and shed embers. | small | 1.2 | until stopped | 28 | 11.2 MB | size 0.8 to 2; warm tints burn like real fire |
| `aura-gather` |  | Fire runs in low over the ground and climbs: after half a second a figure stands there, all in flames. | strong | 6 | 2.1 s | 380 | 18.2 MB | speed 0.5 to 1.5; count 0.8 to 2; warm tints burn like real fire |
| `aura-gather-beast` |  | Fire runs in low over the ground: after half a second an animal on four legs stands there, all in flames. | strong | 9.2 | 2.1 s | 396 | 18.2 MB | speed 0.5 to 1.5; count 0.8 to 2; warm tints burn like real fire |
| `aura-guardians` |  | Three hooded guardians of light walk round somebody, each with a veil behind it. | strong | 9 | until stopped | 147 | 2.8 MB | speed only 1, 2, 3 |
| `aura-heal` | `heal-bloom` | Ribbons of light spiral round the body while petals and motes rise from the feet. | small | 1.6 | 2 s | 257 | 0.5 MB | size 0.7 to 2; speed 0.5 to 1.5 |
| `aura-heat` |  | Glowing orange seams creep over the body, spitting sparks under rising smoke and haze. | small | 1.4 | until stopped | 108 | 2.8 MB | no tint: the glowing seams stay orange; sparks, smoke and light take the colour; size 0.7 to 1.3; brightness 0.4 to 1.3 |
| `aura-mark` | `mark` | A glowing ring with a bright star at its centre turns above the head. | small | 0.8 | until stopped | 75 | 0.1 MB | size 0.7 to 1.3; count 0.7 to 2 |
| `aura-motes` |  | Points of light climb slowly round the body. | small | 1.6 | until stopped | 66 | 0.0 MB | size 0.7 to 4 |
| `aura-plates` | `shell-plates` | Thin splinters of light close round a body, a line runs along their seams. | small | 1.4 | 1.5 s | 198 | 1.4 MB | size 0.8 to 1.3; speed 0.5 to 1.5; brightness 0.4 to 1.4 |
| `aura-rise` |  | Two tongues of fire run round the feet and close a ring of flames, embers climb round the body. | strong | 2.2 | 2.8 s | 318 | 18.2 MB | speed 0.5 to 1.5; count 0.8 to 2; warm tints burn like real fire |
| `aura-scatter` |  | A body turns to a charred husk, crumbles from the head down, and its embers run off over the ground. | strong | 4 | 2 s | 369 | 20.3 MB | count 0.8 to 2; warm tints burn like real fire |
| `aura-scatter-beast` |  | An animal on four legs turns to a charred husk and crumbles, its embers run off over the ground. | strong | 6.4 | 2 s | 439 | 20.3 MB | count 0.8 to 2; warm tints burn like real fire |
| `aura-shadow` | `aura-veil` | Dark smoke hangs about the body and trails upward, with small bright motes in it. | small | 1.4 | until stopped | 63 | 7.0 MB | size 0.7 to 2; brightness 0.4 to 1.3 |
| `aura-shield` | `shell-ward` | A round honeycomb shell encloses the body, with waves of light running through its cells. | small | 2 | until stopped | 15 | 1.4 MB | size 0.8 to 2; brightness 0.4 to 1.3; count 0.7 to 1.4 |
| `aura-silk` |  | A spider's web holds the legs: webs and threads from shin to ground sag, tear and stick again, with dew. | small | 1.8 | until stopped | 73 | 2.5 MB | brightness 0.6 to 2 |
| `aura-spark` |  | Forked arcs jump from place to place on the body and throw off small sparks. | small | 1.4 | until stopped | 14 | 1.4 MB | size 0.7 to 2 |
| `aura-swords` | `ring-swords` | Two rings of swords fly round somebody, point first, against each other. | strong | 4.1 | until stopped | 170 | 0.3 MB | speed only 0.5, 1 |
| `aura-wind` |  | Swirling bands of dust, bright threads and leaves race round the body and sweep the feet. | small | 1.8 | until stopped | 372 | 3.2 MB | size 0.8 to 1.3 |

## ground-: lies on or grows out of the ground

| Name | More Spells | What it looks like | Class | Metres | Length | Sprites | Pictures | Limits |
|---|---|---|---|---|---|---|---|---|
| `ground-bite` |  | A lump of earth lifts as one body and breaks in dust, then crumbs trickle. A tint stains it. | small | 0.9 | 2.6 s | 120 | 5.9 MB | speed 0.5 to 1.3 |
| `ground-bloom` |  | A breath of light spreads over the ground; stalks, leaves and glowing tips rise from it. | small | 6 | 8.1 s | 270 | 0.5 MB | speed 0.75 to 1.3 |
| `ground-briar` |  | Thorns and brambles burst from the ground in dust and clods and stand long. A tint only stains them. | strong | 10 | 15.1 s | 148 | 7.7 MB |  |
| `ground-crack` |  | The ground tears open from the middle, throwing dust and clods, with a glow deep in the cracks. | strong | 5 | 7.5 s | 48 | 10.1 MB | size 0.4 to 4 |
| `ground-dial` |  | A clock on the ground whose hands tick later and later until they stand still. | strong | 10 | 3.9 s | 4 | 2.1 MB | speed 0.5 to 1.3; no count: made of single pictures; laid flat by the library |
| `ground-embers` |  | Small fires burn here and there on beds of ash and coals, embers rise in their warmth. | small | 2 | until stopped | 173 | 19.9 MB | warm tints burn like real fire |
| `ground-flame` | `volume-flame` | A standing wall of fire six metres long, shedding rising embers and dark smoke. | strong | 6 | 5.8 s | 85 | 12.6 MB | speed 0.75 to 1.3; brightness 0.4 to 1.4; count 0.7 to 2; warm tints burn like real fire |
| `ground-frost` |  | A circular crust of rime spreads over the ground with small upright needles, mist and sparkles. | small | 4 | 8 s | 120 | 2.9 MB | size 0.4 to 4; speed 0.75 to 1.3; brightness 0.4 to 1.4; count 0.4 to 1.4 |
| `ground-land` |  | Somebody lands from a jump: dust springs up round the feet, runs out low and hangs. | small | 3.3 | 2.1 s | 63 | 13.3 MB | brightness 0.85 to 1.5 |
| `ground-pool` |  | A dark puddle on the ground where drops raise bright rings, small splashes and faint mist. | small | 3 | 8.1 s | 21 | 9.8 MB | size 0.4 to 4; speed 0.75 to 1.3; brightness 0.4 to 1.4 |
| `ground-rim` |  | A thin, broken seam of light creeping round a circle, with soft wisps and motes rising off it. | small | 2 | until stopped | 292 | 1.5 MB | size 0.7 to 4; count 0.7 to 2; laid flat by the library |
| `ground-roots` | `ground-sap` | Branching root lines glimmer briefly on the ground and shed a few rising motes. | small | 2.6 | 1.1 s | 13 | 1.4 MB |  |
| `ground-scorch` |  | Ash with embers in its cracks and threads of smoke climbing from it. | small | 4 | 8 s | 34 | 3.2 MB | speed 0.5 to 1.3; brightness 0.4 to 1.4 |
| `ground-sigil` | `sigil` | A sign of light is laid on the ground: the ring, then the star, gusts round it. | strong | 6.5 | 4.4 s | 56 | 4.2 MB | speed 0.5 to 1.3 |
| `ground-silk` |  | Torn silk stands off the ground in peaks for 13 seconds, spun from the middle outwards. | strong | 8 | until stopped | 66 | 0.7 MB | speed 0.5 to 1.2 |
| `ground-skid` |  | A foot slides ahead for a metre: the ground smokes behind it and stones roll on. | small | 2 | 1.9 s | 57 | 7.7 MB | brightness 0.85 to 1.5 |
| `ground-smoke` |  | Grey smoke rises from a patch of hot ground. Dark tints colour it, pale ones hardly do. Faint at night. | small | 2 | 5.2 s | 61 | 1.4 MB | brightness 0.6 to 2; count 0.7 to 2 |
| `ground-snare` |  | Threads that run taut from the ground to a body. | small | 1.6 | 11.6 s | 9 | 0.7 MB | speed 0.5 to 1.5 |
| `ground-spikes` |  | Spears of ice or stone shoot up and stay. | strong | 4 | 7.5 s | 78 | 2.9 MB | speed 0.5 to 1.5 |
| `ground-step` |  | One soft puff of dust under a foot: it runs out a hand's breadth and hangs for a moment. | small | 0.7 | 1.1 s | 17 | 12.9 MB | brightness 0.85 to 1.5; count 0.6 to 2 |
| `ground-stride` |  | Dust and clods thrown back from a running foot. A thin veil hangs where it was. | small | 2.5 | 1.6 s | 59 | 13.3 MB | brightness 0.85 to 1.5 |
| `ground-tether` |  | Chains break out of the ground, close round a body the size of a person, hold it and are dragged back. | strong | 4.4 | 4.4 s | 336 | 3.4 MB | brightness 0.6 to 1.6; count 0.7 to 2 |
| `ground-thorns` |  | Dark thorns push up through the soil, bent outwards. A tint shows mostly in their small leaves. | small | 2 | 8 s | 168 | 0.5 MB |  |
| `ground-web` |  | A web spun from the middle outwards, a smaller one hung over it on taut threads. | strong | 8 | 12.6 s | 68 | 1.5 MB | speed 0.5 to 1.2 |
| `ground-wolves` | `ground-pack` | Two wolves of light run in, leave prints and come to rest in the middle. | strong | 8 | 2 s | 147 | 0.7 MB | speed 0.5 to 1.3 |

## cloud-: fills a place

| Name | More Spells | What it looks like | Class | Metres | Length | Sprites | Pictures | Limits |
|---|---|---|---|---|---|---|---|---|
| `cloud-creep` | `volume-creep` | A heavy gas that creeps over the ground, hip to chest high, frayed at its edge. | strong | 10 | until stopped | 372 | 7.4 MB | brightness 0.4 to 1.5 |
| `cloud-front` | `volume-front` | A bank of gas as high as two men that rolls forward. | strong | 10 | until stopped | 246 | 7.4 MB |  |
| `cloud-gas` | `volume-gas` | A slow, thick cloud that swells and rolls in place. | strong | 6 | 5 s | 72 | 7.3 MB | speed 0.4 to 1.3; brightness 0.4 to 1.5 |
| `cloud-heavy` | `volume-lull` | Streaks race round, are braked and hang as motes, as if the air got thick. | strong | 10 | 3.7 s | 152 | 1.8 MB | speed 0.4 to 1.3 |
| `cloud-mist` | `volume-mist` | Thin mist that wells out of the ground, knee to hip high, and is gone again. | small | 8 | 2.4 s | 26 | 7.0 MB |  |

## hole-: a hole that eats light

| Name | More Spells | What it looks like | Class | Metres | Length | Sprites | Pictures | Limits |
|---|---|---|---|---|---|---|---|---|
| `hole-maw` | `volume-maw` | A hole over the ground that eats the light round it and draws things in. | strong | 9 | until stopped | 556 | 5.1 MB | count 0.7 to 2 |
| `hole-void` | `volume-void` | A black sun hangs in the air and everything bends into it. | strong | 4 | 3.6 s | 144 | 2.9 MB | speed 0.5 to 1.5 |

## column-: stands on a place

| Name | More Spells | What it looks like | Class | Metres | Length | Sprites | Pictures | Limits |
|---|---|---|---|---|---|---|---|---|
| `column-light` |  | Light comes down in soft veils that turn past each other, motes hanging in it. | strong | 2.5 | 2.4 s | 79 | 1.4 MB |  |
| `column-shaft` |  | A soft shaft of light that stays: veils slide past each other, dust hangs in it. | strong | 5 | until stopped | 64 | 1.4 MB |  |

## sky-: comes from above

| Name | More Spells | What it looks like | Class | Metres | Length | Sprites | Pictures | Limits |
|---|---|---|---|---|---|---|---|---|
| `sky-fire` |  | The sky opens and glows: a storm of ash with a hot middle, cinders falling from it. | event | 30 | 6.7 s | 304 | 6.0 MB | speed 0.75 to 1.25 |
| `sky-hail` |  | Lumps of ice driven aslant by the wind, that jump twice and melt where they lie. | strong | 12 | 6 s | 543 | 2.2 MB |  |
| `sky-rain` |  | A downpour in two gusts: heavy streaks, curtains of rain, crowns and rings on the ground, driven spray. | strong | 18 | 5 s | 506 | 15.5 MB | brightness 0.6 to 2; count 0.6 to 2 |
| `sky-storm` |  | A dark thunderhead gathers high up and turns, lit from inside by flashes and forked lightning. | event | 30 | 6.2 s | 227 | 7.4 MB | speed 0.75 to 1.25 |

## orb-: a thing of its own

| Name | More Spells | What it looks like | Class | Metres | Length | Sprites | Pictures | Limits |
|---|---|---|---|---|---|---|---|---|
| `orb-blade` | `spirit-blade` | A sword of light hovers point down, sways and bobs over a small sign. | strong | 2.1 | until stopped | 83 | 2.1 MB | speed only 1, 2, 3 |
| `orb-flame` | `orb-roll` | A rolling ball of fire that leaves burning ground behind. Set a larger one higher: its place is its middle. | strong | 1.6 | until stopped | 155 | 29.7 MB | warm tints burn like real fire |
| `orb-lamp` | `lamp` | A small steady light in a soft halo with a few motes about it. | small | 0.8 | until stopped | 18 | 0.0 MB | count 0.7 to 2 |
| `orb-sun` |  | A small sun: dark cells drift over a glowing crust and flares leap off it. | strong | 1.6 | until stopped | 91 | 23.8 MB | size 0.4 to 2; brightness 0.4 to 1.4; warm tints burn like real fire |

## Sequences

| Name | What happens | Class | Steps |
|---|---|---|---|
| `blessing` | A seam of light closes round the feet, warmth spirals up the body, and a sign and motes stay. | strong | `ground-rim tint=#ffcf70 size=0.85 for=1200`, `aura-heal tint=#ffd98a at=150`, `aura-mark tint=#ffe2a0 at=550 for=2400`, `aura-motes tint=#ffd98a at=650 for=2400` |
| `chain-bind` | A sign opens at the feet, three crossed chains snap shut round the body and sparks fly. | strong | `ground-sigil size=0.5 tint=#a8bcdc brightness=0.7`, `aura-chain up=0.8 pitch=16 yaw=15 at=150 for=2700`, `aura-chain up=1.1 pitch=-20 yaw=110 at=350 for=2500`, `aura-chain up=1.4 pitch=14 yaw=215 at=550 for=2300`, `hit-iron up=1.1 size=0.5 at=900 brightness=0.6` |
| `dawn-sanctuary` | A warm shaft of light opens over a spot, ripples outward and brings glowing stalks from the ground. | strong | `column-shaft tint=#ffe08a size=0.85 for=4200`, `wave-light at=150 tint=#ffe08a size=0.35 brightness=0.7`, `ground-bloom at=250 tint=#e8f080 size=0.9` |
| `fire-arrival` | Fire runs in over the ground and climbs into a figure, bursts off it, and leaves the ground scorched. | strong | `aura-gather tint=#ff7a2e`, `ground-scorch tint=#ff6820 size=0.75 at=300 brightness=0.9`, `aura-burst tint=#ff7a2e at=480` |
| `flame-fissure` | The ground splits with glowing heat, dust blows out and a wall of fire erupts over scorched ash. | strong | `ground-crack tint=#ff7a2e size=1.1`, `wave-dust tint=#ff9a50 size=0.35 at=60 brightness=0.7`, `ground-flame tint=#ff7a2e size=0.95 yaw=40 at=220 brightness=0.75`, `ground-scorch tint=#ff6820 size=1.35 at=350` |
| `frost-breath` | Cold breath sweeps forward, frost shatters in the air, and rime and ice spikes stay on the ground. | strong | `cone-frost up=1.2 tint=#a8dcff`, `ground-frost ahead=4.5 size=1.3 at=260 tint=#a8dcff`, `hit-frost ahead=5.0 up=0.9 size=1.0 at=340 tint=#a8dcff brightness=0.8`, `ground-spikes ahead=4.8 size=1.1 at=440 tint=#9cd2ff` |
| `ground-slam` | Somebody comes down hard: the ground cracks, a ring of dust runs out low, stones skip and a cloud hangs. | strong | `ground-land size=1.5`, `blast-stomp`, `ground-crack tint=#2c2a28 size=0.8` |
| `portal-open` | A violet sigil draws on the ground, pulses out and opens a dark portal above it. | strong | `ground-sigil tint=#6a3dff size=0.85`, `wave-light tint=#6a3dff size=0.3 at=250 brightness=0.8`, `hole-void tint=#6a3dff size=0.85 at=450`, `hit-star tint=#b090ff size=0.75 up=1.6 at=480 brightness=0.9` |
| `rune-shatter` | A sign of light is drawn on the ground, glass bursts out of it with a clap and motes stay behind. | strong | `ground-sigil tint=#8c6bff size=0.8 speed=2`, `blast-glass tint=#8c6bff at=850`, `blast-clap tint=#8c6bff at=990 size=1.1 brightness=0.9`, `aura-motes tint=#b090ff at=1150 size=2.2 for=2000` |
| `shadow-cloak` | Violet light falls inward, then dark smoke with small motes wraps the body and thins out. | small | `hit-shadow tint=#8a5cff size=0.85`, `aura-shadow tint=#9a70ff size=1.15 up=1.35 count=1.6 at=180 for=2800` |
| `solar-lance` | Rays open in the hand, a fiery lance and shaft of light shoot across, and a star flares at the end. | strong, a line | `cast-star tint=#ffd070 size=0.8`, `beam-ray at=120 tint=#ffb84d size=1.15`, `beam-shaft at=140 tint=#ffe08a size=0.75 brightness=0.8`, `hit-star along=1 at=180 tint=#ffe08a size=0.7` |
| `soul-draw` | Shadow bursts at the far end, and dark red tendrils draw it back until motes ring the caster. | strong, a line | `hit-shadow along=1 tint=#c83250 size=0.9`, `beam-siphon at=120 for=2400 tint=#a01838 size=1.2`, `cast-gather along=0 at=950 tint=#ff6080`, `aura-motes along=0 at=950 for=1900 tint=#ff6080 size=0.85 count=1.5` |
| `star-fall` | A shaft of light shoots down, a star bursts where it lands and a ring of light runs out. | strong | `column-light tint=#ffe6a0 size=0.5 speed=1.8`, `hit-star tint=#fff0c0 up=0.5 at=300 size=2`, `wave-light tint=#ffe08a size=0.5 at=340 brightness=1.1` |
| `stone-trap` | Dirt bursts up and tall stone spears shoot out of the ground, with dust and smoke between them. | strong | `hit-earth tint=#b89c78 size=1.3`, `ground-spikes tint=#a89478 size=1.5 at=60`, `ground-smoke tint=#a89880 size=1.4 at=180 brightness=0.8` |
| `storm-charge` | Arcs leap from the fist, wind circles the body, lightning bursts out of it and sparks stay on it. | strong | `cast-spark tint=#8ab8ff size=1.3`, `aura-wind tint=#b0ccff at=60 for=700`, `wave-light tint=#8ab8ff size=0.18 at=520 brightness=0.7`, `hit-spark tint=#a8ccff at=500 size=0.8`, `aura-spark tint=#8ab8ff at=500 for=1800 count=1.5` |
| `tidal-burst` | A crown of water bursts up, a wave runs out, the drops splash down and a puddle stays under thin mist. | strong | `blast-water tint=#7cc8ff`, `wave-light tint=#66c8ff size=0.5 at=90 brightness=0.9`, `cloud-mist tint=#cdeaff size=0.9 at=620`, `hit-water tint=#a8dcff side=1.9 ahead=0.4 up=0.1 size=0.8 at=760`, `hit-water tint=#a8dcff side=-1.6 ahead=1.2 up=0.1 size=0.7 at=850`, `hit-water tint=#a8dcff side=-0.7 ahead=-1.8 up=0.1 size=0.75 at=940` |
| `time-freeze` | A clock turns ever slower, the air round it thickens and hangs still, then a flash locks the hands. | strong | `ground-rim tint=#7fb0ff size=4 for=2800`, `ground-dial tint=#cfe2ff size=0.92 at=100`, `cloud-heavy tint=#b8d0ff size=0.8 at=900`, `hit-star tint=#dfeaff up=0.3 size=1.6 at=2500`, `wave-light tint=#8fb8ff size=0.7 at=2520 brightness=0.9` |
| `venom-cloud` | A venom drop bursts into a bubbling puddle and swells into a thick rolling cloud. | strong | `hit-venom up=0.7 tint=#9ccf4a size=1.3`, `ground-pool at=150 tint=#7a9a48 size=1.15`, `cloud-gas at=350 tint=#9aae5c size=0.85 brightness=0.85` |
| `ward-cast` | A sign turns over a ground seam, breaks into rays and closes a shield round the body. | strong | `cast-rune tint=#6fb0ff`, `ground-rim tint=#6fb0ff at=80 size=0.75 for=1100`, `cast-star tint=#c0dcff at=480 size=0.7 brightness=0.8`, `aura-shield tint=#6fb0ff at=480 for=1800` |
