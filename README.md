# Tidy Hero (Mini)

A cozy first-person game where you tidy up the messy main hall of a superhero team's tower, putting each hero's gear back on its own display stand while the city hums outside the windows.

## Team

| Name | Student No | GitHub | Role |
|------|------------|--------|------|
| Demir Hayıt | 240404016 | [dmrhyt06-sketch](https://github.com/dmrhyt06-sketch) | Sound design & recording |
| Emir Kilik | 240404205 | [MagarasGamelock](https://github.com/MagarasGamelock) | Unity integration |

Level & gameplay design is shared between both members.

> This course project is a much smaller, self-contained version of *TidyHero*, a bigger game the two of us are making. Everything in this repository (code, scene, sounds) is made for this project; only the idea, the heroes and the art style come from the bigger game.

---

## 1. Concept

You are the new caretaker of a superhero team's skyscraper headquarters. After last night's victory party, the Great Hall is a mess: the four heroes' gear lies in a big pile on the floor. You pick items up one by one and carry them to the right hero's display stand. Every hero has a colour and a sound of their own, so the hall slowly fills with fire, water, leaves and electricity as the stands fill up. When all four stands are full, the team's victory fanfare plays and the hall is clean.

**The heroes (our own original characters):**
- **Ember:** fire, red, flame emblem
- **Tide:** water, blue, wave emblem
- **Grove:** nature, green, leaf emblem
- **Spark:** electricity, yellow, bolt emblem

## 2. Genre & Mood

**Genre:** Cozy first-person tidying / sorting game (a relaxing puzzle with no fail state).

**Mood:** Warm, calm and satisfying, like a Saturday-morning cartoon. There are no enemies and no timer. The fun is the small reward of every item clicking into place and the growing feeling that the room is getting cleaner. The city outside should feel big and alive, while the hall feels safe and homely.

## 3. Core Loop

Look at the pile → pick up an item (soft pickup sound) → read its colour and shape → walk to the matching hero stand → place it (satisfying "click" + the hero's own sound) → the stand fills up and its light turns on → … → all four stands full → victory fanfare.

A small **combo** rewards quick play: placing items one after another without a long pause raises the pitch of the placing sound, like climbing a musical scale.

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
| T | Call Freckles, the team's dog |
| Esc | Pause menu |

Headphones are recommended: the stands and the dog can be found by ear.

## 5. Scope

**How big:** One room (the Great Hall) with one pile of about **40 items** (4 heroes × 10 items) and **4 display stands**, about **8–12 minutes** of play. One scene, one player, one dog that follows you, one TV on the wall, and one ending (all stands full).

**What is NOT in the game:**
- No combat, enemies, health or fail state
- No other rooms, floors or elevator. Only the Great Hall.
- No shop, upgrades, super powers or save slots (those are in the bigger game)
- No story cutscenes or spoken dialogue. Only a short text intro.
- No gamepad support, no multiplayer
- No well-known superhero characters, names or logos. All heroes are our own.

## 6. Audio Vision

**What does the world sound like?**
A quiet, warm room high above a busy city. Through the big windows you hear a soft city bed: far-away traffic, wind at the top of the tower, the odd siren or helicopter passing by. Inside, the hall has a gentle room tone with a big, soft reverb, because it is a tall stone-and-glass room. Your footsteps change between carpet and hard floor. Freckles the dog trots, pants and barks happily near you. A TV on the wall plays a short news jingle now and then. Calm, light background music plays softly and steps back when something important happens.

**The 3 most important sounds and why:**
1. **Item placed on the right stand ("click" + hero sound):** This is the main reward of the game. It must feel satisfying every single time, so it has a few random variations and rises in pitch during a combo. Each hero adds a tiny layer of their own (a fire whoosh, a water drop, a leaf rustle, an electric zap), so the player *hears* which stand they filled.
2. **Hero stand hum (3D loop per stand):** Each stand plays a quiet loop in its hero's style. It tells the player where each stand is without looking, and it grows richer as the stand fills up. A full stand plays a short "complete" chord.
3. **Item pickup / drop (Foley by material):** Every item sounds like what it is made of (metal, cloth, wood, plastic). Dropping or throwing an item makes a matching impact sound whose volume follows the hit speed. This makes the objects feel real and helps the player know what they are holding.

**How does sound help the player play?**
- **Right or wrong:** A bright click with the hero's layer means correct. A soft, low "bonk" means the item does not belong on that stand.
- **Direction:** The 3D hums of the four stands guide the player through the room by ear.
- **Progress:** Stand hums get fuller as they fill, and a "complete" chord plays when a stand is done. The music adds an instrument for each finished stand.
- **Rhythm:** The rising combo pitch encourages the player to keep a steady, relaxed flow.
- **Company:** Freckles' footsteps and barks tell the player where the dog is, and he barks at the last items left on the floor.
- **The world outside:** City sounds and the TV jingle keep the room alive without asking anything of the player.

## 7. Sound List

Update this table as you work.

| # | Sound | Category | Trigger | Where / When | Source | Why | Status |
|---|-------|----------|---------|--------------|--------|-----|--------|
| 1 | City bed behind glass | Ambience | Always on (2D loop) | Whole level, muffled (low-pass) | Internet – Sonniss GDC Game Audio Bundle [file TBD] | A big, living city outside a safe room | Planned |
| 2 | High-rise wind | Ambience | Distance (3D) | Loops at each big window | Own recording (wind on a balcony / blowing over a bottle) | Feeling of height | Planned |
| 3 | Hall room tone | Ambience | Always on (2D loop) | Whole level, very quiet | Own recording (empty large room) | Stops the room from feeling dead and silent | Planned |
| 4 | Distant siren / helicopter | Ambience | Game state (random every 40–90 s) | Outside, panned to a random window | Internet – Freesound [link TBD] | Small life events in the city | Planned |
| 5 | Footsteps (carpet / hard floor) | Foley | Movement | Every step, changes with floor type; faster when running | Own recording (shoes on carpet and tiles) | Grounds the player in the room | Planned |
| 6 | Item pickup | Foley | Key press (Left Mouse / E) | When an item is picked up, one set per material | Own recording (handling metal, cloth, wood, plastic objects) | Tells the player what they are holding | Planned |
| 7 | Item impact | Foley | Collision | When a dropped/thrown item hits something, volume follows speed | Own recording (dropping the same objects) | Makes objects feel physical | Planned |
| 8 | Correct place "click" | SFX | Key press (Left Mouse / E) | Item placed on the right stand, 4 random variations, pitch rises with combo | Own recording (latch / buckle clicks) + AI layer | Main reward of the game | Planned |
| 9 | Hero layer: Ember fire whoosh | SFX | Key press | Played with #8 on Ember's stand | AI – ElevenLabs SFX, prompt: "short soft fire whoosh, cartoon, 0.5 seconds" | Hear which hero you helped | Planned |
| 10 | Hero layer: Tide water drop | SFX | Key press | Played with #8 on Tide's stand | Own recording (water drop in a glass) | Hear which hero you helped | Planned |
| 11 | Hero layer: Grove leaf rustle | SFX | Key press | Played with #8 on Grove's stand | Own recording (shaking a branch of leaves) | Hear which hero you helped | Planned |
| 12 | Hero layer: Spark electric zap | SFX | Key press | Played with #8 on Spark's stand | AI – ElevenLabs SFX, prompt: "tiny friendly electric zap, cartoon, bright, 0.4 seconds" | Hear which hero you helped | Planned |
| 13 | Wrong stand "bonk" | SFX | Key press | Item does not belong on the stand | Own recording (knock on a cardboard box) | Gentle "no", not a punishment | Planned |
| 14 | Hero stand hum (×4) | SFX | Distance (3D) | Loop on each stand, gets fuller as it fills | AI – code-generated in Unity (procedural synthesis written with Claude), prompt: "soft warm hum in the hero's style, loopable" | Find stands by ear, show progress | Planned |
| 15 | Stand complete chord | SFX | Game state | When a stand gets its last item | AI – code-generated in Unity (procedural chord) | Milestone reward | Planned |
| 16 | Combo rise | SFX | Speed | Each quick placement, notes climb a scale | AI – code-generated in Unity (marimba-like tones) | Encourages a steady flow | Planned |
| 17 | Freckles footsteps & panting | Foley | Movement | Dog follows the player | Internet – Freesound [link TBD] | Know where the dog is | Planned |
| 18 | Freckles bark | Voice | Key press (T) / Game state | When called, and near the last items left | Internet – Freesound [link TBD] | Fun and a hint for the last items | Planned |
| 19 | TV news jingle | Music | Distance (3D) | Wall TV, every 2–3 minutes | AI – code-generated in Unity (short brass-style jingle) | Small life event in the room | Planned |
| 20 | Background music | Music | Game state | Whole level, soft; one instrument added per finished stand | AI – Suno, prompt: "cozy cartoon lo-fi, light marimba and soft bass, loopable, 90 bpm" | Relaxed mood that grows with progress | Planned |
| 21 | Victory fanfare | Music | Game state | All 4 stands full | AI – Suno, prompt: "short heroic cartoon brass fanfare, happy, 6 seconds" | Big ending reward | Planned |
| 22 | Menu hover & click | UI | UI click | Main menu and pause menu buttons | Own recording (pen click, pitched) | Menu feedback | Planned |
| 23 | Pause in / out | UI | Key press (Esc) | Opening / closing the pause menu; music goes low-pass | Own recording (soft paper swoosh) | Clear pause state | Planned |

**Category:** Ambience / Foley / SFX / UI / Music / Voice
**Trigger:** UI click · Distance (3D) · Enter area · Key press · Collision · Movement · Speed · Game state
**Source:** Own recording / Internet (link) / AI (tool + prompt)
**Status:** Planned / Implemented / Final

## 8. Credits & Licences

List every sound or asset you didn't make yourselves, with its link and licence.

| Asset | Author | Link | Licence |
|-------|--------|------|---------|
| *(none yet, add each Internet / AI sound here when it is added to the project)* | | | |
