# Tidy Hero (Mini)

A cozy first-person game: you tidy up the messy top floor of a superhero team's skyscraper HQ. You put every piece of hero gear back on the right display rack while the city hums outside the windows.

## Team

| Name | Student No | GitHub | Role |
|------|------------|--------|------|
| Demir Hayıt | 240404016 | [dmrhyt06-sketch](https://github.com/dmrhyt06-sketch) | Sound design & recording |
| Emir Kilik | 240404205 | [MagarasGamelock](https://github.com/MagarasGamelock) | Unity integration |

Both members share the level and gameplay design.

> This project is a small, playable slice of *TidyHero*, the bigger game we are making. It keeps the same 3D models, textures, shaders and code. The scope is cut down to one level: the elevator ride up, the Great Hall with the heap of gear, and the Armory with 10 racks (250 items). The other rooms are closed for maintenance. For the course we added an Audio Mixer (Music / SFX / Ambience), footsteps with our own recordings, and impact sounds.

---

## 1. Concept

You are the new caretaker of the hero team's tower. After a wild night, all the heroes' gear lies in one big heap in the Great Hall. You pick the items up, carry them into the Armory and hang each one on its rack. A rack holds one kind of item (polearms / blades or hammers) in one hero's colour. Every placed item earns credits. You spend them in the upgrade shop on hero powers that make tidying faster. When every rack is full, the Armory is done and the shift ends with a fanfare.

**The heroes (our own original characters):** Ember (fire, red), Tide (water, blue), Grove (nature, green), Spark (electricity, yellow) and the Team (violet).

## 2. Genre & Mood

**Genre:** Cozy first-person tidying and sorting game. It has no fail state and no timer.

**Mood:** Warm, calm and satisfying, in a Saturday-morning cartoon comic style. The fun is the small reward of each item clicking into place and seeing the room get cleaner. Outside, the city feels big and busy. Inside, the tower feels safe.

## 3. Core Loop

The elevator ride ends and the doors open. Then:

1. Look at the heap and pick up an item.
2. Read its kind and colour, then carry it into the Armory.
3. Hang it on the matching rack. You hear a place sound and earn credits.
4. Place items quickly to build a combo with rising notes. A full row or a team-up gives a bonus.
5. A full rack lights up its status lamp and plays a chime.
6. Buy powers in the shop (U).
7. When every rack is full, the Armory complete fanfare plays.

## 4. Controls

| Action | Keyboard / mouse | Gamepad |
|--------|------------------|---------|
| Move / look | WASD / mouse | Left / right stick |
| Run | Left Shift | Left stick press |
| Crouch | Ctrl or C | Right stick press |
| Pick up / place | Left mouse or E | Right trigger |
| Rotate held item | Right mouse | Left trigger |
| Hold closer / further | Mouse wheel | LT + d-pad |
| Switch held item | R | RB |
| Drop item | G | B |
| Powers: vine lasso / lightning / super vision | F / Q / X | X / LB / Y |
| Album | Tab | D-pad right |
| Upgrade shop | U | Select |
| Floor status / find strays | M / H | D-pad up / down |
| Pause | Esc | Start |

All keys can be rebound in the settings. A power works only after you buy it in the shop.

## 5. Scope

- **One level:** the elevator intro, the Great Hall (where the heap lands) and the Armory (10 racks, 50 item variants, 250 items).
- **Closed rooms:** the Training Hall, the Lab, the Briefing Room, the Lounge and the WC are taped off ("Under maintenance").
- **Systems kept:** pick up / carry / place, Hero Combo, credits and the upgrade shop with hero powers, album, saves (3 slots), settings, help tips.
- **Cut for this project:** the companion dog and the city events (birds, sky ship, helicopter, weather, hero flyby, hall TV news). Only the city ambience and distant car horns remain.
- **Length:** about 15–25 minutes from the elevator to a full Armory.

## 6. Audio Vision

Every sound should make tidying feel good and should tell the player something without a word of text:

- **SFX:** short, soft and bouncy. Pick-up, place and combo sounds are musical, so a fast tidying streak becomes a little melody. Bigger moments (a full rack, a full room, a power) get bigger, brighter chords.
- **Music:** a warm, slow lo-fi track (felt piano, Rhodes, kalimba, brushes) at 84 BPM. It stays in the background and never hurries the player. The elevator has its own lift muzak.
- **Ambience:** the city far below: a wind-and-traffic bed and the odd distant car horn, placed in 3D outside the windows. It reminds the player how high up they are.
- **Footsteps:** our own recordings. They are wood in the hall and stone in the Armory, and come faster and louder when you run.

### Audio Mixer

`Assets/_TidyHero/Resources/Audio/TidyHeroMixer.mixer`. The editor script `Scripts/Editor/MixerMaker.cs` creates it (menu **TidyHero → Build Audio Mixer**):

| Group | Exposed volume | What goes there |
|-------|----------------|-----------------|
| Master | — | everything |
| Music | `MusicVol` | shift music, title music, elevator muzak |
| SFX | `SFXVol` | items, footsteps, impacts, combo, powers, shop, UI, elevator doors and bell |
| Ambience | `AmbienceVol` | city bed, distant horns, elevator hum |

Code sends every AudioSource to its group with `GameAudio.Route(source, Bus)` (`Scripts/Runtime/Audio/GameAudio.cs`).

## 7. Sound List

Trigger types used: **Interaction** (player action), **Collision**, **Movement**, **Game event / state**, **Timer / 3D world**, **UI**.

| # | Sound | Category | Trigger | Where / When | Source | Why | Status |
|---|-------|----------|---------|--------------|--------|-----|--------|
| 1 | Footsteps (wood / stone) | SFX | Movement | Every stride while walking; faster and louder when running; wood in the hall, stone in the Armory | **Own recording** (Foley) on wood; stone still uses a code placeholder until its recording is in | Grounds the player, tells the floors apart | Implemented (wood: own recording; stone: placeholder) |
| 2 | Item pick-up | SFX | Interaction | Click / E on an item | Procedural (code) | Confirms the grab | Implemented |
| 3 | Item drop | SFX | Interaction | G, or letting go away from a rack | Procedural | Confirms the release | Implemented |
| 4 | Item impact thud | SFX | Collision | A dropped item hits the floor or a wall; louder and lower on hard hits | Procedural, pitched by hit speed | Gives the gear weight | Implemented |
| 5 | Place on rack | SFX | Interaction | An item snaps into its slot | Procedural comic "pop" chord | The core reward | Implemented |
| 6 | Combo notes | SFX | Game event | Each quick placement plays the next note; a falling tone when the combo ends | Procedural | Turns a streak into a melody | Implemented |
| 7 | Row chime / Team-up | SFX | Game event | A full row of one variant / every hero's version of one variant | Procedural | Bonus feedback | Implemented |
| 8 | Rack complete | SFX | Game state | The 25th item on a rack | Procedural chord | Milestone | Implemented |
| 9 | Room complete fanfare | SFX | Game state | The last Armory rack is full | Procedural fanfare | End of the level | Implemented |
| 10 | Shop purchase | SFX | UI / Interaction | Buying a power in the shop (U) | Procedural | Reward for spending | Implemented |
| 11 | Hero powers (lightning zap, vine whip and pop, fizzle, "not ready" buzz) | SFX | Interaction | Q / F; the buzz plays while a power is cooling down | Procedural | Each power has its own voice | Implemented |
| 12 | Super vision hum | SFX | Interaction (hold) | While X is held | Procedural loop | A feeling of "scanning" | Implemented |
| 13 | UI click / tick | SFX | UI | Buttons, sliders, menu focus | Procedural | Menu feedback | Implemented |
| 14 | Elevator hum | Ambience | Game state | During the elevator intro | Procedural loop | The ride up | Implemented |
| 15 | Floor ticks + arrival bell | SFX | Timer / Game event | Each floor passed; the bell on arrival | Procedural | Builds up to the reveal | Implemented |
| 16 | Elevator doors | SFX | Game event | The doors slide open at the top | Procedural | Start of the shift | Implemented |
| 17 | Elevator muzak | Music | Game state | During the elevator ride | Procedural (composed in code) | Humour; sets the cozy tone | Implemented |
| 18 | Shift music (lo-fi loop) | Music | Game state | From the doors opening to the end | Procedural (composed in code, 137 s loop) | Calm, steady mood | Implemented |
| 19 | Title music | Music | Game state | Title screen | Procedural | First impression | Implemented |
| 20 | City ambience bed | Ambience | Always on, 3D outside the windows | Whole level | Procedural loop | Height and scale of the city | Implemented |
| 21 | Distant car horns | Ambience | Timer (random 14–45 s), 3D | Somewhere in the streets below | Procedural | A living city | Implemented |
| 22 | Footstep takes (wood, stone) | SFX | Movement | Replace the placeholder in #1 | **Own recording** (phone / mic, Foley on wood and stone) | Course requirement; more natural steps | Implemented (wood); stone planned |

### Adding our own recordings

1. Record several short takes (~0.3 s each): steps on a wooden floor, and steps on stone or tiles.
2. Trim them, export them as mono 44.1 kHz `.wav` files and normalise them to about −3 dB.
3. Put the wood takes in `Assets/_TidyHero/Resources/Audio/Own/Footsteps/Wood/` and the stone takes in `.../Footsteps/Stone/`. Any file names work.
4. Press Play. The console prints `Footsteps (Wood): N own recordings`. The code placeholder plays only while a folder is empty.

## How to open and play

1. Use Unity **6000.6.7f1** (URP). Open the project folder in Unity Hub. The first import takes a while.
2. Open `Assets/_TidyHero/Scenes/Main.unity` and press Play. The title screen opens; choose **Play**.
3. To rebuild the scene after a code change, use the menu **TidyHero → Build Blockout Scene**. Code generates the scene, so don't edit it by hand.
4. For a Windows build, use the menu **TidyHero → Course → Build Windows Player** (it writes to `Builds/Windows/`).

## 8. Credits & Licences

| Asset | Author | Link | Licence |
|-------|--------|------|---------|
| Game code, scene builder, all current sounds and music (synthesised in code: `Scripts/Runtime/Audio/`) | The team, written with Claude (Anthropic AI) | https://claude.ai | Our own code |
| Furniture, racks, items, architecture (OpenSCAD sources in `Modeling/OpenSCAD`) | The team, with Claude | — | Our own models |
| Hero figure models | The team (Tripo AI generations and our own Blender scripts) | https://www.tripo3d.ai | Our own generated content |
| Footstep recordings | The team (Demir Hayıt) | — | Our own recordings |
| Bangers font | Vernon Adams | https://fonts.google.com/specimen/Bangers | SIL Open Font License 1.1 |
| Inter font | Rasmus Andersson | https://fonts.google.com/specimen/Inter | SIL Open Font License 1.1 |
| Chakra Petch font | Cadson Demak | https://fonts.google.com/specimen/Chakra+Petch | SIL Open Font License 1.1 |
| Liberation Sans (TextMesh Pro default) | Red Hat | https://unity.com | SIL Open Font License 1.1 |

All heroes, emblems and names are our own. The game uses no characters or logos from existing superhero brands.
