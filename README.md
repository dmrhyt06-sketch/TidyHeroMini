# Tidy Hero (Mini)

A cozy first-person game: you tidy up the messy top floor of a superhero team's skyscraper HQ. You put every piece of hero gear back on the right display rack while the city hums outside the windows.

## Team

| Name | Student No | GitHub | Role |
|------|------------|--------|------|
| Demir Hayıt | 240404016 | [dmrhyt06-sketch](https://github.com/dmrhyt06-sketch) | Unity integration |
| Emir Kilik | 240404205 | [MagarasGamelock](https://github.com/MagarasGamelock) | Sound design & recording |

Both members share the level and gameplay design.

> This project is a small, playable slice of *TidyHero*, the bigger game we are making. It keeps the same 3D models, textures, shaders and code. The scope is cut down to one level: the elevator ride up, the Great Hall with the heap of gear, and the Armory with 10 racks (250 items). The other rooms are closed for maintenance. For the course we added an Audio Mixer (Music / SFX / Ambience), our own Foley recordings (footsteps, metal on the racks, landing hits and cracks, tossing swishes), random take / pitch / volume variation and proper 2D / 3D settings.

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
- **Outside events (three, voiced by our own Foley):** a hero flies up to the window and **knocks on the glass** (our hit takes), waves and swings away (our swing take); **heroes rush past** the tower (swing take as the whoosh); a **sky duel** between a hero and a villain over the city (our sword-clash takes on every clash and parry, hit takes on every blow, the bone-crack take on the final blow, swing takes on dodges and the knock-out). They start on their own every few minutes, picked by a scheduler (timer), on the side of the tower the player is looking at.
- **Cut for this project:** the companion dog and the other city events (birds, sky ship, helicopter, weather, giant creature, hall TV news).
- **Length:** about 15–25 minutes from the elevator to a full Armory.

## 6. Audio Vision

Every sound should make tidying feel good and should tell the player something without a word of text:

- **Foley (our own recordings):** the physical side. Footsteps (wood in the hall, stone in the Armory), metal ringing on the rack when gear is hung, a hit when an item lands, a crack on hard landings and a swish when you toss something. These ground the cartoon world in real, weighty sound.
- **SFX:** short, soft and bouncy. The place and combo sounds are musical, so a fast tidying streak becomes a little melody. Bigger moments (a full rack, a full room) get bigger, brighter chords, and the music ducks under them.
- **UI:** soft clicks and ticks on menu focus and press.
- **Ambience:** the city far below: a wind-and-traffic bed (2D) and the odd distant car horn placed in 3D in the streets. It reminds the player how high up they are.
- **Music:** a warm, slow lo-fi track (felt piano, Rhodes, kalimba, brushes) at 84 BPM. It stays in the background and never hurries the player. The elevator has its own lift muzak, and the title screen its own theme.
- **Silence and dynamics:** the elevator ride is quiet except for the hum, the floor ticks and the muzak, so the doors opening onto the busy hall is the first big moment. Big rewards duck the music for 1.6–3 s so they cut through.

### Audio Mixer

`Assets/_TidyHero/Resources/Audio/TidyHeroMixer.mixer`. The editor script `Scripts/Editor/MixerMaker.cs` creates it (menu **TidyHero → Build Audio Mixer**):

| Group | Exposed volume | What goes there |
|-------|----------------|-----------------|
| Master | — | everything |
| Music | `MusicVol` | shift music, title music, elevator muzak |
| SFX | `SFXVol` | all our own Foley (also when it plays in the outside events), item and reward SFX, combo, powers, shop, UI, elevator bell and doors |
| Ambience | `AmbienceVol` | city bed, distant horns, elevator hum, and the outside events' synthesised sounds (sky duel beams and blasts, hero flight whoosh and wind) |

Every AudioSource in the game is sent to one of these groups in code with `GameAudio.Route(source, Bus)` (`Scripts/Runtime/Audio/GameAudio.cs`), right where the source is created.

### 2D / 3D

- **3D, mono (sounds in the world):** footsteps (at the player's feet), rack clang (at the slot), item hits, cracks and swishes (at the item), distant horns (in the streets), elevator bell and doors (in the cab).
- **2D:** music, ambience beds (city bed, elevator hum), UI, and the player-centred reward sounds (place chord, combo notes, rack / room complete, shop, powers).
- All sound effects are mono; only the music tracks are stereo.

### Variation

- Every Foley sound has several takes (4–7). The game picks a random take each time and never the same one twice in a row (`Scripts/Runtime/Audio/OwnFoley.cs`, `Player/Footsteps.cs`).
- On top of that, pitch is randomised (±5–8 %) and volume slightly (−12 % to 0 %). Item hits also follow the hit speed: harder hits are louder and lower, and very hard ones add a crack take.
- Code-made sounds also vary: pick-up pitch ±7 %, place notes climb with the combo.

## 7. Sound List

**Trigger types used (8):** UI click · key press / interaction · collision · movement (footsteps) · entering an area (the footstep set changes from wood to stone in the Armory) · distance (3D sounds) · game state · timer.

**Categories:** Foley (own recordings) · SFX · UI · Ambience · Music.

**Sources:** "Own recording" = recorded by the team (name given). "Procedural (AI-assisted code)" = synthesised at runtime by C# code that the team wrote with the AI tool **Claude (Anthropic)**; the table gives a short summary of the prompt for each sound. There are no downloaded sounds.

| # | Sound | Category | Trigger | Where / When | Source | Why | Status |
|---|-------|----------|---------|--------------|--------|-----|--------|
| 1 | Footsteps, wood (`foley_footstep_wood_01–05`) | Foley | Movement | Every stride in the Great Hall; faster and louder when running. 3D | **Own recording** – Emir Kilik | Grounds the player | Implemented |
| 2 | Footsteps, stone (`foley_footstep_stone_01–04`) | Foley | Movement · entering an area | Every stride in the Armory (the set switches when you walk in). 3D | **Own recording** – Emir Kilik | Tells the rooms apart | Implemented |
| 3 | Rack clang (`foley_rack_clang_01–07`) | Foley | Interaction | An item is hung on its rack: metal rings at the slot, under the place chord. 3D. Also every clash and parry of the sky duel outside (far away, 3D) | **Own recording** – Emir Kilik (sword clash) | Weight of real metal gear | Implemented |
| 4 | Item hit (`foley_item_hit_01–07`) | Foley | Collision | A dropped / tossed item hits the floor or a wall; louder and lower when harder. 3D. Also the hero knocking on the window and every blow in the sky duel | **Own recording** – Demir Hayıt (hits) | Physical weight | Implemented |
| 5 | Item crack (`foley_item_crack_01–05`) | Foley | Collision (hard) | Only on very hard landings, on top of the hit. 3D. Also the final blow of the sky duel | **Own recording** – Demir Hayıt (bone crack) | Dynamics: rare and strong | Implemented |
| 6 | Toss swish (`foley_item_swish_01–06`) | Foley | Key press (G) / interaction | Letting an item go away from a rack. 3D at the item. Also heroes rushing past the tower, dodges in the duel and the hero leaving the window | **Own recording** – Demir Hayıt (sword swing) | Movement of the throw | Implemented |
| 7 | Item pick-up | SFX | Interaction | Click / E on an item. 2D | Procedural (AI-assisted code) – prompt: "a soft, short cartoon 'bloop' pick-up sound, a sine pluck with a quick upward pitch glide" | Confirms the grab | Implemented |
| 8 | Place chord | SFX | Interaction | An item snaps into its slot. 2D | Procedural (AI-assisted code) – prompt: "a comic 'tok-bloop-pling' reward: a woodblock tok and a bright two-note bell" | The core reward | Implemented |
| 9 | Combo notes | SFX | Game state | Each quick placement plays the next note of a scale; a falling tone when the combo ends. 2D | Procedural (AI-assisted code) – prompt: "rising pentatonic marimba notes for a combo counter, and a soft falling two-note 'combo lost'" | Turns a streak into a melody | Implemented |
| 10 | Row chime / Team-up | SFX | Game state | A full row of one variant / every hero's version of one variant. 2D | Procedural (AI-assisted code) – prompt: "a three-note celesta chime and a bigger four-note team-up arpeggio" | Bonus feedback | Implemented |
| 11 | Rack complete | SFX | Game state | The 25th item on a rack; music ducks. 2D | Procedural (AI-assisted code) – prompt: "a warm major chord swell with a bell on top, about one second" | Milestone | Implemented |
| 12 | Room complete fanfare | SFX | Game state | The last Armory rack is full: end of the level. 2D | Procedural (AI-assisted code) – prompt: "a short, cozy brass-and-bell victory fanfare, not loud or epic" | The finish | Implemented |
| 13 | Shop purchase | UI | UI click | Buying a power in the shop (U). 2D | Procedural (AI-assisted code) – reuses the chord of #12 | Reward for spending | Implemented |
| 14 | UI click / tick | UI | UI click | Buttons, sliders, menu focus. 2D | Procedural (AI-assisted code) – prompt: "a tiny soft click for button press and a quieter tick for focus" | Menu feedback | Implemented |
| 15 | Lightning zap | SFX | Key press (Q) | The lightning power. 2D | Procedural (AI-assisted code) – prompt: "a cartoon electric zap: noise burst with a crackle, under half a second" | Power voice | Implemented |
| 16 | Vine whip + pop | SFX | Key press (F) | The vine lasso throws out and pulls an item in. 2D | Procedural (AI-assisted code) – prompt: "a leafy whip swish and a soft pop when the vine grabs" | Power voice | Implemented |
| 17 | Power not ready / fizzle | SFX | Key press (cool-down) | Pressing a power while it recharges. 2D | Procedural (AI-assisted code) – prompt: "a short, low 'nope' buzz and a fizzle, never harsh" | Tells the player to wait | Implemented |
| 18 | Super vision hum | SFX | Key press (hold X) | While X is held. 2D | Procedural (AI-assisted code) – prompt: "a gentle shimmering scanner hum loop" | A feeling of scanning | Implemented |
| 19 | Floor ticks | SFX | Timer | Each floor the elevator passes, faster as it speeds up. 3D in the cab | Procedural (AI-assisted code) – prompt: "a soft mechanical tick for an elevator floor counter" | Builds up to the reveal | Implemented |
| 20 | Elevator bell | SFX | Game state | Arrival at the top floor. 3D in the cab | Procedural (AI-assisted code) – prompt: "a classic two-tone elevator ding" | Arrival | Implemented |
| 21 | Elevator doors | SFX | Game state | The doors slide open. 3D in the cab | Procedural (AI-assisted code) – prompt: "a smooth sliding door with a soft thump at the end" | Start of the shift | Implemented |
| 22 | Elevator hum | Ambience | Game state | Loop during the ride. 2D | Procedural (AI-assisted code) – prompt: "a low, steady elevator motor hum loop, seamless" | The ride up | Implemented |
| 23 | City ambience bed | Ambience | Game state (always on) | The whole level, under everything. 2D loop | Procedural (AI-assisted code) – prompt: "a distant city bed from a skyscraper: soft wind and far traffic, seamless loop" | Height and scale | Implemented |
| 24 | Distant car horns | Ambience | Timer · distance | Every 14–45 s somewhere in the streets below. 3D | Procedural (AI-assisted code) – prompt: "short far-away car horns with a street echo" | A living city | Implemented |
| 25 | Elevator muzak | Music | Game state | During the elevator ride. 2D | Procedural (AI-assisted code) – prompt: "a light bossa-nova lift muzak loop" | Humour, cozy tone | Implemented |
| 26 | Shift music | Music | Game state | From the doors opening to the end. 2D, stereo, 137 s loop | Procedural (AI-assisted code) – prompt: "a calm lo-fi track in F major, 84 BPM: felt piano, Rhodes chords, kalimba, warm bass, brushes" | Calm, steady mood | Implemented |
| 27 | Title music | Music | Game state | Title screen. 2D, stereo | Procedural (AI-assisted code) – prompt: "a hopeful cartoon hero title theme, gentle and short" | First impression | Implemented |
| 28 | Sky duel beams and blasts | SFX | Game state (event scheduler, timer) · distance | The duel outside: charge-ups, beam shots and hits, the final blast, under our own Foley; 3D far away with a low-pass | Procedural (AI-assisted code) – prompt: "cartoon energy-beam charge, shot and impact sounds for a far-away superhero fight, with a distance low-pass" | The scale of the fight | Implemented |
| 29 | Hero flight whoosh / wind gust | SFX | Game state · distance | Heroes rushing past the tower; a hero arriving at and leaving the window. 3D, follows the hero | Procedural (AI-assisted code) – prompt: "a jet-like wind whoosh for a flying hero passing by, and a soft wind gust" | Movement in the sky | Implemented |

**Totals:** 29 sounds · 6 own Foley recordings (34 takes) · 8 trigger types · all four categories (Ambience, Foley, SFX, UI) plus Music.

### Own recordings: how we made them

- Recorded on a phone, one long take per sound with several hits / swings / steps.
- In the project the takes were cut into single hits (onset detection), the silence at the start removed, converted to **WAV 48 kHz, 16-bit, mono**, normalised to **−1 dBFS** with an 8 ms fade-out at the end. Takes with clipping in the source were left out.
- Files: `Assets/_TidyHero/Resources/Audio/Own/<Folder>/category_object_action_NN.wav` (folders `Footsteps/Wood`, `Footsteps/Stone`, `RackClang`, `ItemHit`, `ItemCrack`, `ItemSwish`). The game loads every take in a folder, so more takes can be added without code changes.

## 8. Gameplay video

2 min 20 s gameplay video: [`Video/TidyHeroMini_Gameplay.mp4`](Video/TidyHeroMini_Gameplay.mp4) (1920×1080, 30 fps, game audio, 94 MB; rendered at 3840×2160 and scaled down for clean edges, kept under GitHub's 100 MB file limit).

It shows one short shift: the elevator ride (muzak, floor ticks, bell, doors), the Great Hall on wood, a toss (swish, hit), tidying into the Armory on stone (place chord + rack clang, combo notes), the three outside events (knock on the glass, flyby, sky duel), the shop (UI ticks, purchase) and the finish (rack and room fanfares, end screen).
It was recorded inside the Unity Editor by `Assets/_TidyHero/Scripts/Editor/CourseVideo.cs` (menu-free batch tool): an autopilot plays the shift with the real game systems, frames and the game's mixed audio are written at a fixed 30 fps so picture and sound stay in sync.

## How to open and play

1. Use Unity **6000.6.7f1** (URP). Open the project folder in Unity Hub. The first import takes a while.
2. Open `Assets/_TidyHero/Scenes/Main.unity` and press Play. The title screen opens; choose **Play**.
3. To rebuild the scene after a code change, use the menu **TidyHero → Build Blockout Scene**. Code generates the scene, so don't edit it by hand.
4. For a Windows build, use the menu **TidyHero → Course → Build Windows Player** (it writes to `Builds/Windows/`).

## 9. Credits & Licences

| Asset | Author | Link | Licence |
|-------|--------|------|---------|
| Own Foley recordings: footsteps (wood, stone), rack clang | Emir Kilik | — | Our own recordings |
| Own Foley recordings: item hit, item crack, toss swish | Demir Hayıt | — | Our own recordings |
| All other sounds and the music (synthesised at runtime, `Scripts/Runtime/Audio/`) | The team, code written with Claude (Anthropic AI); prompts in the sound list | https://claude.ai | Our own code |
| Game code and scene builder | The team, written with Claude (Anthropic AI) | https://claude.ai | Our own code |
| Furniture, racks, items, architecture (OpenSCAD sources in `Modeling/OpenSCAD`) | The team, with Claude | — | Our own models |
| Hero figure models | The team (Tripo AI generations and our own Blender scripts) | https://www.tripo3d.ai | Our own generated content |
| Bangers font | Vernon Adams | https://fonts.google.com/specimen/Bangers | SIL Open Font License 1.1 |
| Inter font | Rasmus Andersson | https://fonts.google.com/specimen/Inter | SIL Open Font License 1.1 |
| Chakra Petch font | Cadson Demak | https://fonts.google.com/specimen/Chakra+Petch | SIL Open Font License 1.1 |
| Liberation Sans (TextMesh Pro default) | Red Hat | https://unity.com | SIL Open Font License 1.1 |

All heroes, emblems and names are our own. The game uses no characters or logos from existing superhero brands, and no downloaded sound effects.
