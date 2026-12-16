# Tidy Hero (Mini)

A cozy first-person game where you tidy up the messy main hall of a superhero team's tower, putting each hero's gear back on its own display stand while the city hums outside the windows.

## Team

| Name | Student No | GitHub | Role |
|------|------------|--------|------|
| Demir Hayıt | 240404016 | [dmrhyt06-sketch](https://github.com/dmrhyt06-sketch) | Sound design & recording |
| Emir Kilik | 240404205 | [MagarasGamelock](https://github.com/MagarasGamelock) | Unity integration |

Level & gameplay design is shared between both members.

> This course project is a much smaller, self-contained version of *TidyHero*, a bigger game the two of us are making. Everything in this repository (code, scene, sounds) is made for this project. Only the idea, the heroes and the art style come from the bigger game.

---

## 1. Concept

You are the new caretaker of a superhero team's skyscraper headquarters. After last night's victory party, the Great Hall is a mess, and the four heroes' gear lies in a pile on the rug. You pick items up one by one and carry them to the right hero's display stand. Every hero has a colour and a sound of their own, so the hall slowly fills with fire, water, leaves and electricity as the stands fill up. When all four stands are full, the victory fanfare plays and the hall is clean.

**The heroes (our own original characters):**
- **Ember:** fire, red
- **Tide:** water, blue
- **Grove:** nature, green
- **Spark:** electricity, yellow

## 2. Genre & Mood

**Genre:** Cozy first-person tidying and sorting game. It is a relaxing puzzle with no fail state.

**Mood:** Warm, calm and satisfying, like a Saturday-morning cartoon. There are no enemies and no timer. The fun is the small reward of every item clicking into place and the feeling that the room is getting cleaner. The city outside should feel big and alive, while the hall feels safe and homely.

## 3. Core Loop

Look at the pile → pick up an item (pickup sound by material) → read its colour → walk to the matching hero stand (follow its hum) → place it (latch click + the hero's own sound + a combo note) → the stand's lamps light up one by one → stand full (complete chord + a new music layer) → … → all four stands full → victory fanfare.

**Combo:** placing items quickly one after another (within 5 s) plays the next note of a rising musical scale.

## 4. Controls

| Key | Action |
|-----|--------|
| W A S D | Walk |
| Mouse | Look around |
| Left Shift | Run |
| Left Mouse / E | Pick up / place item |
| Right Mouse (hold) | Rotate the held item |
| Mouse Wheel | Hold the item closer / further |
| G | Drop the held item |
| Esc | Pause menu (with Music / Sound effects / Ambience volume sliders) |
| Enter / Space | Start from the title screen |

Headphones are recommended, because you can find the stands by ear.

## 5. Scope

**How big:** One room (the Great Hall) with one pile of **40 items** (4 heroes × 10 items) and **4 display stands**. It takes about **5–10 minutes** to play. One scene, one player, one TV on the wall, a title screen, a pause menu and one ending (all stands full).

**What is NOT in the game:**
- No combat, enemies, health or fail state
- No other rooms, floors or elevator. Only the Great Hall.
- No shop, upgrades, super powers, pets or save files (those are in the bigger game)
- No cutscenes or spoken dialogue. Only a short text intro.
- No gamepad support and no multiplayer
- No well-known superhero characters, names or logos. All heroes are our own.

## 6. Audio Vision

**What does the world sound like?**
A quiet, warm room high above a busy city. Through the big windows you hear a soft city bed: far-away traffic, wind at the top of the tower, and now and then a siren or a helicopter passing far outside. Inside there is a gentle room tone. Your footsteps change between the rug and the hard floor. A TV on the wall plays a short news jingle every couple of minutes. Calm music plays softly, and it grows by one instrument every time a stand is finished.

**The 3 most important sounds and why:**
1. **Item placed on the right stand (click + hero sound + combo note):** This is the main reward of the game, so it must feel satisfying every single time. It has 4 random click variations, and each hero adds a small sound of their own: a fire whoosh, a water drop, a leaf rustle or an electric zap. The player *hears* which stand they filled, and quick placements climb a musical scale.
2. **Hero stand hum (3D loop per stand):** Each stand plays a quiet loop in its hero's style. It tells the player where each stand is without looking, and it gets louder and fuller as the stand fills up. A full stand plays a short "complete" chord.
3. **Item pickup and impact (Foley by material):** Every item sounds like what it is made of: metal, cloth, wood or plastic. Dropping an item plays an impact sound whose volume follows the hit speed. This makes the objects feel real and tells the player what they are holding.

**How does sound help the player play?**
- **Right or wrong:** A bright click with the hero's layer means correct. A soft, low "bonk" means the item does not belong on that stand.
- **Direction:** The 3D hums of the four stands guide the player through the room by ear.
- **Progress:** Stand hums get fuller as the stands fill, a "complete" chord plays when a stand is done, and the music adds a new layer for each finished stand (marimba → drums → bells → strings).
- **Rhythm:** The rising combo notes encourage a steady, relaxed flow.
- **Pause:** The music goes muffled (low-pass) while the game is paused.
- **The world outside:** City sounds, sirens, the helicopter and the TV jingle keep the room alive without asking anything of the player.

### Audio Mixer

`Assets/TidyMini/Audio/TidyMini.mixer` has three groups under Master: **Music**, **SFX** and **Ambience**. Their volumes are exposed as `MusicVol`, `SFXVol` and `AmbienceVol` and are controlled by the sliders in the pause menu.

| Group | What goes there |
|-------|-----------------|
| Music | Music layers, victory fanfare |
| SFX | Footsteps, pickup, impact, place, hero sounds, bonk, stand hums, complete chord, combo, TV, UI |
| Ambience | City bed, room tone, window wind, siren, helicopter |

## 7. Sound List

Update this table as you work.

| # | Sound | Category | Trigger | Where / When | Source | Why | Status |
|---|-------|----------|---------|--------------|--------|-----|--------|
| 1 | City bed behind glass (stereo loop) | Ambience | Game state (always on, 2D) | Whole level, low-pass "behind glass" | AI – code-generated in Unity (C# synthesis written with Claude), prompt: "distant city traffic bed heard through a window, loopable" | A big, living city outside a safe room | Implemented |
| 2 | High-rise wind | Ambience | Distance (3D) | Loop at each of the 3 windows | AI – code-generated (Claude), prompt: "soft wind at the top of a tower, slow gusts, faint whistle" → **to be replaced by own recording** (blowing over a bottle) | Feeling of height | Implemented |
| 3 | Hall room tone | Ambience | Game state (always on, 2D) | Whole level, very quiet | AI – code-generated (Claude) | Stops the room from feeling dead and silent | Implemented |
| 4 | Distant siren | Ambience | Game state (random every 35–80 s) | Far outside a random window (3D) | AI – code-generated (Claude), prompt: "distant two-tone siren with city echo" | Small life events in the city | Implemented |
| 5 | Distant helicopter | Ambience | Game state (random every 35–80 s) | Far outside a random window (3D) | AI – code-generated (Claude), prompt: "helicopter passing far away" | Small life events in the city | Implemented |
| 6 | Footsteps on hard floor (6 variations) | Foley | Movement / Speed | Every step on the floor; faster and louder when running | AI – code-generated placeholder → **Own recording planned** (shoes on tiles) | Grounds the player in the room | Implemented |
| 7 | Footsteps on the rug (6 variations) | Foley | Movement / Speed | Every step on the rug | AI – code-generated placeholder → **Own recording planned** (shoes on carpet) | Floor type is heard | Implemented |
| 8 | Item pickup: metal / cloth / wood / plastic (3 variations each) | Foley | Key press (E / Left click) | When an item is picked up | AI – code-generated placeholder → **Own recording planned** (handling real objects) | Tells the player what they are holding | Implemented |
| 9 | Item impact: metal / cloth / wood / plastic (3 variations each) | Foley | Collision | Dropped item hits something; volume and pitch follow the hit speed | AI – code-generated placeholder → **Own recording planned** (dropping the same objects) | Makes objects feel physical | Implemented |
| 10 | Correct place "click" (4 variations) | SFX | Key press (E / Left click) | Item placed on the right stand (3D at the stand) | AI – code-generated (Claude), prompt: "satisfying latch click, two clicks and a soft settle" | Main reward of the game | Implemented |
| 11 | Hero layer: Ember fire whoosh | SFX | Key press | With #10 on Ember's stand | AI – code-generated (Claude), prompt: "short soft fire whoosh with crackles, cartoon" | Hear which hero you helped | Implemented |
| 12 | Hero layer: Tide water drop | SFX | Key press | With #10 on Tide's stand | AI – code-generated (Claude) → **Own recording planned** (water drop in a glass) | Hear which hero you helped | Implemented |
| 13 | Hero layer: Grove leaf rustle | SFX | Key press | With #10 on Grove's stand | AI – code-generated (Claude) → **Own recording planned** (shaking leaves) | Hear which hero you helped | Implemented |
| 14 | Hero layer: Spark electric zap | SFX | Key press | With #10 on Spark's stand | AI – code-generated (Claude), prompt: "tiny friendly electric zap, cartoon" | Hear which hero you helped | Implemented |
| 15 | Wrong stand "bonk" (2 variations) | SFX | Key press | Item does not belong on the stand | AI – code-generated (Claude) → **Own recording planned** (knock on a cardboard box) | Gentle "no", not a punishment | Implemented |
| 16 | Hero stand hum (×4, one per hero) | SFX | Distance (3D) | Loop on each stand, louder as it fills | AI – code-generated (Claude), prompt: "soft warm hum in the hero's style (fire flicker / water swell / leafy tremolo / electric buzz), loopable" | Find stands by ear, shows progress | Implemented |
| 17 | Stand complete chord | SFX | Game state | When a stand gets its last item | AI – code-generated (Claude), prompt: "bright bell arpeggio with a soft pad" | Milestone reward | Implemented |
| 18 | Combo notes (8-note pentatonic scale) | SFX | Speed | Quick placements climb the scale | AI – code-generated (Claude), prompt: "marimba notes, C major pentatonic" | Encourages a steady flow | Implemented |
| 19 | TV news jingle | SFX | Distance (3D) / Game state | Wall TV, first after 25 s, then every 90–150 s | AI – code-generated (Claude), prompt: "short brass news jingle with timpani" | Small life event in the room | Implemented |
| 20 | Music: base loop (pad + bass) | Music | Game state | Whole level, 90 bpm, 8 bars | AI – code-generated (Claude), prompt: "cozy cartoon loop, C–Am–F–G, soft pad and bass" | Relaxed mood | Implemented |
| 21 | Music layers: marimba, drums, bells, strings | Music | Game state | One more layer fades in for every finished stand; low-pass while paused | AI – code-generated (Claude) | Music grows with progress | Implemented |
| 22 | Victory fanfare | Music | Game state | All 4 stands full | AI – code-generated (Claude), prompt: "short heroic cartoon brass fanfare with timpani roll and cymbal" | Big ending reward | Implemented |
| 23 | Menu click (2 variations) | UI | UI click | Every menu button | AI – code-generated (Claude) → **Own recording planned** (pen click) | Menu feedback | Implemented |
| 24 | Pause in / out swoosh | UI | Key press (Esc) | Opening / closing the pause menu | AI – code-generated (Claude) | Clear pause state | Implemented |

**Category:** Ambience / Foley / SFX / UI / Music / Voice
**Trigger:** UI click · Distance (3D) · Enter area · Key press · Collision · Movement · Speed · Game state
**Source:** Own recording / Internet (link) / AI (tool + prompt)
**Status:** Planned / Implemented / Final

**Trigger types used in the game:** UI click, Distance (3D), Key press, Collision, Movement, Speed, Game state.

### Replacing a sound with your own recording

1. Record the sound (phone or microphone), trim it and save it as `.wav`.
2. Name it with the sound's key and a number, for example `step_hard_01.wav`, `step_hard_02.wav`, … Keys are the file names in `Assets/TidyMini/Audio/Generated` without the `_00` number.
3. Put the files in `Assets/TidyMini/Audio/Own/`.
4. Run **TidyMini → Build Scene** in Unity. Own recordings replace the generated sounds with the same key (the console says "Own recording replaces ...").
5. Change the row's **Source** to "Own recording" in the table above.

## How to open and play

1. Open the project with **Unity 6000.6.7f1**.
2. Run **TidyMini → Build Scene** once. It creates the sounds, the Audio Mixer and `Assets/TidyMini/Scenes/GreatHall.unity`.
3. Open `GreatHall.unity` and press Play.

To build a Windows version, use **File → Build Profiles** (the scene is already in the build list).

## 8. Credits & Licences

List every sound or asset you didn't make yourselves, with its link and licence.

| Asset | Author | Link | Licence |
|-------|--------|------|---------|
| All current sounds (code-generated synthesis in `Assets/TidyMini/Editor/SoundSynth.cs`) | Written by the team with Claude (Anthropic AI) | https://claude.ai | Our own code. The generated audio is used in this project only. |
| Game code and the scene builder | Written by the team with Claude (Anthropic AI) | https://claude.ai | Our own code |
| LegacyRuntime font (3D text labels) | Unity Technologies | https://unity.com | Built into Unity |
