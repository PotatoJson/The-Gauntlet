# Hellbent

*A third-person, melee roguelike about a knight with no sword.* (Repository name: **The Gauntlet**, the game's first title.)

A knight comes home the night Hell breaks through the ground. His sword shatters against the Demon King, and by morning his family is gone. With no blade left, he takes the gauntlets of the knights who went down before him and goes after them: through the Dungeon, the Caves and Hell itself. Every punch is one of his two hands, every hand can carry its own element, and the two react.

| | |
|---|---|
| **Genre** | Third-person action roguelike, melee first |
| **Engine** | Unity 6.3 (6000.3.12f1), URP 17.3 |
| **Platform** | Windows, Steam (app 4694770) |
| **Input** | Keyboard and mouse, or a controller. Everything can be rebound |
| **Languages** | English, German, Japanese, Simplified Chinese, Korean |
| **Build version** | 0.1.4 (development) |

This file describes the **design as it is now**, with the numbers the game actually uses, and how it got here. The full story script is in [Docs/Story.md](Docs/Story.md). Numbers were read from the code, prefabs and scenes on 23 November 2026; when they disagree with the game, the game is right and this file needs updating.

---

## Contents

1. [Design pillars](#1-design-pillars)
2. [The loop](#2-the-loop)
3. [Controls](#3-controls)
4. [The knight: movement, stamina, health](#4-the-knight-movement-stamina-health)
5. [Combat: two buttons, two hands](#5-combat-two-buttons-two-hands)
6. [Gauntlets](#6-gauntlets)
7. [Elements](#7-elements)
8. [Element reactions](#8-element-reactions)
9. [Guard and Swift gauntlets](#9-guard-and-swift-gauntlets)
10. [Gems](#10-gems)
11. [Skills](#11-skills)
12. [Enemies](#12-enemies)
13. [Bosses](#13-bosses)
14. [Levels and encounters](#14-levels-and-encounters)
15. [Rewards and the run's economy](#15-rewards-and-the-runs-economy)
16. [The Library: between runs](#16-the-library-between-runs)
17. [Story](#17-story)
18. [Teaching the player](#18-teaching-the-player)
19. [Interface](#19-interface)
20. [Look, effects and feel](#20-look-effects-and-feel)
21. [Sound](#21-sound)
22. [Settings and accessibility](#22-settings-and-accessibility)
23. [Saving](#23-saving)
24. [Steam](#24-steam)
25. [How the project is laid out](#25-how-the-project-is-laid-out)
26. [Editor tools](#26-editor-tools)
27. [Debug menu](#27-debug-menu)
28. [How the design got here](#28-how-the-design-got-here)
29. [Why it works this way](#29-why-it-works-this-way)
30. [Known gaps and next steps](#30-known-gaps-and-next-steps)

---

## 1. Design pillars

1. **Your hands are the build.** There is no weapon list. There is a left hand and a right hand, what each one wears, and what happens when the two meet. Each attack button *is* a hand.
2. **Two elements are a conversation.** Any two different elements react, and you choose the pair. Alternating your hands is both the fastest way to fight and the way to set a reaction off.
3. **Read, then answer.** Enemies wind up visibly, attack in turns and can be rolled, blocked, parried or stepped through. Big attacks mark the floor before they land.
4. **A run is a gamble; the Library is progress.** Gear dies with the knight. Soul Ink, Codex pages and accessories don't.
5. **The story never stops a fight.** Dialogue waits for a safe moment or plays along without taking control.
6. **Low resolution, loud effects.** The world is drawn small and chunky; feedback (hit pauses, slow beats, sparks, numbers) is sharp and readable.

---

## 2. The loop

```mermaid
flowchart LR
    M[Main menu] -->|New game| P[Prologue pages] --> T[Arrival tutorial] --> L
    M -->|Continue| R[Last checkpoint]
    L[The Library] -->|Hellgate: Descend| D[Dungeon<br/>Brutus]
    D --> C[Caves<br/>Pergius] --> H[Hell<br/>The Unfinished Knight]
    H -->|Ending| L
    D & C & H -->|Death, or giving up| L
    L -->|Spend Soul Ink| L
```

**Inside a level:** enter a chamber → the doors shut → fight (big rooms come in waves) → the room clears: one potion back, an autosave, the doors open, nearby chests and shrines glow → collect a stat gem or skill gem → chest, shrine or peddler if there is one → next chamber → boss.

**Lost on death:** gauntlets, gems, level, XP, Obols, the checkpoint.
**Kept forever:** Soul Ink, Codex ranks, accessories and their ranks, the Compendium, lifetime numbers.

---

## 3. Controls

All of these can be rebound in Settings → Controls. A rebind that clashes with another action is refused with a message naming both.

| Action | Keyboard & mouse | Controller |
|---|---|---|
| Move / look | WASD or arrows / mouse | Left stick / right stick |
| **Left hand** (tap: punch, hold: charged heavy) | Left mouse button | LB |
| **Right hand** (tap: punch, hold: charged heavy) | Right mouse button | RB |
| **Twin Strike** | Both mouse buttons together | LB + RB |
| Left gauntlet's skill / right gauntlet's skill | Q / E | LT / RT |
| Roll (tap), sprint (hold) | Shift | B / Circle |
| Jump | Space | A / Cross |
| Lock on | Middle mouse button | Press right stick |
| Drink a potion | R | X / Square |
| Interact | F | Y / Triangle |
| Character screen | C | D-pad up |
| Level-up rewards | Tab | Select / View |
| Pause | Esc | Start |

With a **Guard** gauntlet on, the roll button blocks and parries. With a **Swift** gauntlet on, it is a quick step. With the **Spirit Bow** out, the left hand's button fires quick arrows and the right hand's draws a charged one.

---

## 4. The knight: movement, stamina, health

| Stat | Base value |
|---|---|
| Health | 100 |
| Damage | 10, plus the hand's own gauntlet (10 plain, 15 elemental) |
| Stamina | 100, back at 60 per second after 1.5 s without spending |
| Mana | 100, back at 1.2 per second |
| Poise | Breaks at 100; drains at 15 per second after 10 s without a hit |
| Potions | 5, each heals 35. Every cleared room gives one back |

**Movement.** Walk 5 m/s, sprint 9 m/s (hold the roll button for 0.2 s). Jump 2 m high with 0.15 s of coyote time. Roll lasts 0.75 s; it's safe from 0.10 s to 0.45 s and can be cancelled into other actions near its end. Rolling and jumping have an input buffer. A fall out of the map puts him back on the last solid ground, not at the start of the level.

**Stamina only matters in a fight.** For 5 s after combat, punches, rolls (15), jumps (10) and sprinting (15 per second) cost stamina; out of combat everything is free. He can act with any stamina left at all, but not with none.

**Poise and knockdown.** Hits fill his poise meter: each makes him flinch, a full one staggers him, and a single hit of 50 poise damage or more knocks him down (with a short slow motion). Being hit gives 0.5 s of safety.

**Locking on** holds the camera on an enemy, keeps punches facing it and turns movement into strafing. It can be switched between targets and lets go when the enemy is out of sight for too long.

**Hazards.** Spikes kill on boss platforms and return him to a checkpoint elsewhere; lava burns a third of his health a second and can be climbed out of; grabbers and traps hold him until he mashes free.

---

## 5. Combat: two buttons, two hands

The rule of the whole game: **the left button is the left fist, the right button is the right fist.**

| Attack | How | Damage | Stamina |
|---|---|---|---|
| Punch | Tap a hand | 1× that hand's damage | 6 |
| Heavy (right: hook, left: uppercut) | Hold a hand | 2×, up to **+50%** at full charge | 15 |
| Running punch | Tap while sprinting | 1.6× | 10 |
| Running heavy | Hold while sprinting | 2× | 10 |
| Jump attack | Tap in the air | 2× | 10 |
| **Twin Strike** | Both hands within 0.12 s | 1× from **each** fist | 18 |
| Swift jab | Tap a Swift hand | 0.7× | 2 |

Every attack exists for both hands; the ones that don't have their own animation are mirrored.

- **No delay on a tap.** The punch starts as the button goes down. Still held 0.16 s later, before it has landed, it is drawn back into that hand's heavy. The punch's stamina is given back, so only the heavy is paid for.
- **Charging.** The pose is drawn back and *held* until the button is let go, or until a full charge (about 1 s) swings on its own. Uncharged to fully charged is 50 → 75 damage with a 25-damage hand.
- **Alternating is the rhythm.** Each hand cycles its own three punches (left 1-3-5, right 2-4-6). Alternating, a punch lands about every 0.55 s. The **same hand twice within 1.2 s plays at 85% speed**: its arm isn't back yet. Swift hands ignore this.
- **Buffering.** A press during an attack waits up to 0.5 s for the combo window; a held heavy waits as long as it is held.
- **Damage is per hand.** Each fist uses its own gauntlet's damage, so the weaker glove hits weaker.
- **Twin Strike** raises both fists and brings them down together. Each fist carries its own element, and it is what sets off a primed reaction on a tough enemy (section 8). With nothing primed it is simply a strong two-handed hit.
- **Punches fade straight into each other** rather than waiting for the previous animation to finish blending.

### Spirit Bow at a glance
A skill gem, not a weapon slot: it toggles a bow of that gauntlet's element. See [Skills](#11-skills).

---

## 6. Gauntlets

A run starts with two plain (Physical) gauntlets. Chests hold two different gauntlets to choose from, and you pick which hand it replaces. Hovering a choice shows the reaction it would make with the other hand, or the resonance if it is the same element.

| Gauntlet | Damage | What it is |
|---|---|---|
| Plain | 10 | No element |
| Fire, Ice, Earth, Wind, Lightning | 15 | That element on every blow |
| **Guard** | 15 | No roll: block and parry. No element of its own |
| **Swift** | 15 | Quick cheap jabs and a quick step, no heavy. No element of its own |

**Rarity** decides the stat-gem sockets: 3 / 4 / 5 on the primary (right) gauntlet and 1 / 2 / 3 on the secondary (left), for Common / Rare / Ultra Rare. Each gauntlet also has one skill-gem slot.

| Chest found in | Common | Rare | Ultra Rare |
|---|---|---|---|
| Dungeon | 70% | 30% | – |
| Caves | 40% | 40% | 20% |
| Hell | 10% | 50% | 40% |

Guard and Swift can't be worn together.

---

## 7. Elements

An element does a little by itself. The **Attunement** gem in that gauntlet brings it out. **Resonance** is the bonus for wearing the same element on both hands, which can't react.

| Element | On its own | With Attunement | Resonance (both hands) |
|---|---|---|---|
| **Fire** | Light punches burn: 10% of the hit per second for 2 s | 30% per second for 4 s | Burns stack to 3 |
| **Ice** | A frost stack every 2 hits | 1 stack per punch, 2 per heavy | Freezes at 7 stacks instead of 10 |
| **Lightning** | Heavies leap to one more enemy for 30% (6 m) | Punches leap to 2 for 40% (6 m), heavies to 3 for 60% (9 m) | One more leap |
| **Earth** | Takes 80% of incoming poise damage while punching | Punching takes 40%; a heavy takes 160% and charges 1.5× slower | Nothing breaks a charge |
| **Wind** | Heavies charge 1.2× faster | Charge 2× faster, full charge is +100%, quicker wind-up | Light punches 10% faster |

**Statuses.**
- **Burn:** ticks once a second, without making the enemy flinch. A new burn keeps the hotter and the longer of the two.
- **Frost:** each stack slows by 3%. Ten freeze the enemy for 2.5 s (bosses 40% of that), then it can't be frozen for 3 s. Stacks drop after 5 s without ice.
- **Shocked (Jolted):** locked in place for a moment.
- Each shows over the enemy as a small box whose rim is a clock running down, with the stack count in its corner.

Gem tiers push Attunement's effects up by 50% per tier above the first.

---

## 8. Element reactions

Two *different* elements, one on each hand, react. Every elemental hit builds its element up on the enemy, shown over its head as **one row of pips**: the left hand's element fills it from the left, the right hand's from the right, and they meet in the middle.

### The seven reactions

Sizes are shares of **the damage that built the reaction up**, so a slow heavy hitter and a quick one get the same value, and it grows with the player.

| Pair | Reaction | What it does |
|---|---|---|
| Fire + Ice | **Shatter** | 40% burst on the target |
| Fire + Lightning | **Overload** | 25% explosion, 4 m |
| Fire + Wind | **Firestorm** | Everything within 5 m burns at 7% per second for 4 s |
| Ice + Lightning | **Superconduct** | 20%, and locks the target up 1.8 s (bosses 0.8 s) |
| Ice + Wind | **Blizzard** | 12% and 4 frost stacks to everything within 5 m |
| Lightning + Wind | **Tempest** | 18%, leaping to five enemies, 8 m apart |
| Earth + any | **Crystallise** | 20%, and a crystal shield that takes the player's next hit (6 s) |

### Building it up

| Hit | Counts as |
|---|---|
| Punch | 1 |
| Heavy | 2 |
| Swift jab | 0.5 |
| Each fist of a Twin Strike | 1 |
| A skill's direct hit / its splash or ticks | 2 / 1 |
| Arrow | 1, fully drawn 2 |

| Enemy | Needs | How it goes off |
|---|---|---|
| **Small** (Grunt, Eyeball, Biter, Spinner) | 3 hits in total, at least 1 of each element | By itself |
| **Tough** (Elite, Shield, Caster) | 3 of each | Waits, primed, for a **Twin Strike** or a fully drawn arrow |
| **Boss** | 5 of each | The same |

- **Primed** enemies show a gold double-fist sign over the counter. The first time it happens, a key hint teaches the Twin Strike. The Twin's own hits count, so it can place the last pip and set the reaction off in one blow.
- **Nothing is wasted on a kill.** What an enemy dies with flies to the nearest living enemy within 5 m and is added to what it has.
- **Left alone** for 6 s (14 s once primed) the build-up drains. After a reaction there is a 1 s rest before it can build again.

### Strength
Reactions are ×**0.6** with no Attunement. Each attuned gauntlet adds 0.4 / 0.6 / 0.8 (its gem's tier I / II / III), to a most of ×**2**. An infusion gem adds only what its tier is worth above the first.

### Catalyst
A Swift gauntlet with **no** element primes instead: each bare jab adds a catalyst stack (up to 5, 4 s). The other hand's next elemental hit spends them: +10% per stack on a reaction it sets off, or +20% per stack on the hit itself if it doesn't.

---

## 9. Guard and Swift gauntlets

Both take over the roll button, have no element of their own and can carry **one infusion gem** that gives them one. They can't be worn together.

### Guard: block and parry

| | |
|---|---|
| Hold | Arms up: hits do 35% of their damage and poise damage. Grabs can't be blocked |
| Parry | A hit within **0.22 s** of raising it does nothing, and the world slows to 5% for 1 s while the knight keeps full speed. Grabs can be parried |
| No mashing | Raised again within 0.5 s, it only blocks |
| Cost | 10 stamina to raise, 18 per second to hold; a parry gives 25 back. At none, the guard breaks |
| Attunement | A parry bursts (5 m, 1.5× a punch) with the **other** gauntlet's element |
| Infusion | A parry builds its element up on everything near |
| Spirit Bow out | A parry looses three arrows at whoever was parried |

### Swift: jabs and a quick step

| | |
|---|---|
| Jab | 0.7× damage, 2 stamina, no slowdown for repeating the same hand, no heavy |
| Only that hand | The other hand keeps its own punches and heavy |
| Quick step | 0.28 s, safe for 0.22 s, 9 stamina, leaves after-images |
| Attunement | The first jab after a step hits twice as hard and bursts with the other gauntlet's element |
| Infusion | Two jabs build up as much as one punch |
| Spirit Bow | Faster quick shots, no drawn shot |

**Attunement's burst by element (both gauntlets):** Fire, Ice and Lightning do to everything caught what their own Attunement does to one enemy; Earth raises a 4 s crystal shield; Wind (or no element) staggers.

---

## 10. Gems

Gems are crystallised courage in the story, and the build in the game. Five tiers: **Rough → Polished → Flawless → Radiant → Perfect** (I to V). Two identical gems of the same tier merge into the next: drop one on the other. A stat gem's value is multiplied by its tier; a skill gem gains 50% per tier.

| Stat gem | Per tier |
|---|---|
| Strength | +5 damage |
| Vitality | +25 health |
| Endurance | +20 stamina |
| Windwalker | Stamina returns 0.5 s sooner and 15 per second faster |
| Executioner | +15 stamina per kill |
| Berserker | 1.4× damage at 30% health or less |
| Arcane | +20 mana |
| Wellspring | +2 mana per second |
| Siphon | +8 mana per kill |

**Infusion gems** (Fire, Ice, Earth, Wind, Lightning) go in a stat socket of a Guard or Swift gauntlet, one per gauntlet. They only turn up for a player wearing one, and never in the other hand's element.

**Skill gems:** Attunement (passive), Projectile and Spirit Bow.

**The gem pouch** holds 1 gem of any kind without wearing it (up to 3 with the Codex). It is carried between levels and saved.

**Where gems come from:** level-ups, room rewards, the peddler's cache, tutorial and shrine upgrades. A reward board offers 3 gems and you take one (more with the Gilded Bookmark).

---

## 11. Skills

A skill gem sits in a gauntlet and takes that gauntlet's element. Casting costs 20 mana. Skill hits build reactions up like any other hit.

### Projectile

| Element | Projectile | Damage | Extras |
|---|---|---|---|
| Physical | Bolt | 1.8× | Pierces 2 |
| Fire | Fireball that swells and homes in | 2.2× | 5 m explosion, burn 10% per second for 4 s |
| Ice | Icicle | 1.8× | 4 frost stacks |
| Earth | Boulder, thrown in an arc at the target | 3.0× | Knockback, 30% splash in 2.5 m |
| Wind | Slow whirlwind | 0.5× per tick (every 2 s, 9 s) | Pulls enemies within 5 m; heavier enemies resist |
| Lightning | Spear of lightning | 1.0× | Leaps 3 times (8 m), 0.5 s shock (bosses 40%) |

The boulder aims at the locked-on enemy, or the nearest within 20 m and 40° of straight ahead.

### Attunement
Passive. Brings the gauntlet's element out (section 7), strengthens reactions (section 8), and gives the Guard and Swift gauntlets their bursts (section 9).

### Spirit Bow
- The gauntlet's skill key toggles a bow of its element. 6 mana per second while out (per bow), 10 to bring it out.
- **Left button:** quick arrow, 0.6× damage. **Right button:** drawn arrow, 0.9 s to full, up to 2.5×, **pierces** at full draw and sets off a primed reaction.
- Raised, the knight turns side-on, strafes and can't sprint, but can still roll. An arrow of light forms on the string as it draws.
- **Both hands with the gem:** one two-toned bow whose arrows alternate elements, so pairs react at range too.
- Arrows carry that gauntlet's Attunement and count as its fist.

---

## 12. Enemies

Base values, before the level's multipliers (Dungeon 1× / 1×, Caves 1.25× health and 1.15× damage, Hell 1.5× and 1.3×).

| Enemy | Health | XP | Cost* | Behaviour |
|---|---|---|---|---|
| **Grunt** | 100 | 10 | 1 | Light, heavy and charging attacks. Attacks in turns |
| **Eyeball** (Peeper) | 100 | 10 | 1 | Hovers about 10 m away, charges a fireball (0.9 s, can be interrupted). Dies in a small black hole |
| **Biter** | 100 | 10 | 1 | Lunges from a distance to bite |
| **Spinner** (Beyblade) | 100 | 15 | 2 | Whirls with an axe, then tires |
| **Caster** | 100 | 15 | 2 | Keeps away, drops fireballs on marked circles, buffs two allies (+25% damage, +20% speed) |
| **Shield Skelly** | 100 | 15 | 2 | Blocks from the front, bashes; its shield can be broken |
| **Elite** | 150 | 20 | 3 | Sword swings (15), slams (25), leaping charge, buffs allies |
| **Grabber / trap** (Hell) | – | – | – | Holds the knight until he mashes out |

\*Cost is how much of a room's budget it takes (section 14).

**They fight as a pack (Combat Director).** Only 2 to 4 enemies may attack at once (at least 3 in Hell), the number wandering every 8-12 s; the rest circle at about 6 m and wait. Tokens rotate, flankers get priority, and no two start on the same frame. One more attacker presses while the player drinks a potion, charges a heavy or runs low on stamina, and swings aren't thrown into a roll.

**Awareness.** They see, lose sight of and search for the player (3 s), alert each other within 14 m, and wander when idle. When only a handful are left and none has died for a while, the rest glow through walls until one is in sight.

**Hit stun** builds and then gives immunity, so nothing can be locked forever. Heavier enemies resist wind.

---

## 13. Bosses

All bosses enter in a cutscene as an **untextured statue that paints itself in**; holding Esc skips it. They can't be staggered, have their own health bar with their name, and change at a health threshold. The full move list is in [Docs/Story.md](Docs/Story.md).

### Brutus, the Demon King (Dungeon, 1500 health)
- **Arena:** a platform over a spike pit, ringed with fire **wards**. Each pane takes two blows: it cracks, then shatters and leaves a gap. His phase-two roar breaks them all.
- **Charge:** when the player is 5 m or further away and 4 s have passed, a burning stripe marks the line and he charges at 26 m/s. Rolled clear, he smashes into a ward and is dazed for 2 s. Caught, he spins the player round and throws them (55).
- **Grabs:** 30% of attacks in reach, at most every 8 s. One hand comes up and swings diagonally across; the raised arm's side is safe, or use i-frames or a parry. Caught: hurled into the ward (45), or over the edge where it is broken.
- **Phase two (50%):** crimson hellfire, 30% faster, shorter cooldowns. He runs the player through (20) and flings them off the blade (40). A throw off the platform is now death.
- **Damage beats:** the fast spin and the throw slow time for an instant.

### Pergius, Lord of Ruin (Caves, 1500 health, 1875 with the level)
- Sword combos (30), a chasing **beam** (12 per quarter second), and meteors on marked circles, one wave in two aimed where the player is heading.
- **Hides in the fog** at the start and again at 40%: five banks, three waves of demons, lasers from every bank. Red eyes give him away. Find him: he is stunned 3 s. Wrong bank: the player is stunned 2 s. Left alone 35 s, he steps out.

### The Unfinished Knight (Hell, 1400 health, 2100 with the level)
- The knight's reflection, stepped out of a mirror as a shadow of ink, with the sword he lost.
- **Phase one:** rising cut, horizontal cut, three-hit combo, slam, lunge, turning backhand, a claw grab that can't be blocked, and a thrown sword it catches out of the air next to the player in slow motion. It reads a released charged heavy and hops back 40% of the time.
- **Phase two (half health, "the ink spills"):** 20% faster, and every 6 s or so an ink or mirror power: the **dive** (a hunting pool), **break the mirror** (6 punches before its reflection forms), **which one is real** (three mirrors, two cracked), or the **mirror ambush** (two copies and a leap).

---

## 14. Levels and encounters

| Level | Chambers | Boss | Enemy health / damage |
|---|---|---|---|
| **Arrival** (tutorial) | 2 | – | Tutorial enemies |
| **Dungeon** | 6 (including the spawn chamber) | Brutus | 1× / 1× |
| **Caves** | 4 | Pergius | 1.25× / 1.15× |
| **Hell** | 4 | The Unfinished Knight | 1.5× / 1.3× |

**Encounters are rolled each run** (`EncounterRoller`). The scene's spawn points decide how many enemies a room has, where they stand and how hard it is. The roll fills every point again with a new mix whose total cost stays within 15% of what was placed, leaning towards the types that room was built with. Rooms of more than about 9 come in waves of about 7 (at most 3), and the next wave starts when one enemy is left. A room can opt out and keep its placed enemies (one in the Dungeon does).

**Layouts vary too.** A room's props can have several versions, one picked per run (`RandomLayout`).

**In the rooms:** breakable barrels, vases and crates; gates that open on a clear; torches; spikes; lava; portals that twist the screen when entered.

---

## 15. Rewards and the run's economy

| Source | What it gives |
|---|---|
| **Kill** | XP, Obols (2, elites 6, bosses 30), Soul Ink (2, elites 8, bosses 60) |
| **Cleared room** | +1 potion, 4 Obols, 6 Soul Ink, an autosave, its reward |
| **Room reward** | A stat-gem board (pick 1 of 3) or a skill gem. The first chamber's is always a Projectile gem |
| **Level-up** | A stat-gem board. 100 XP for the first level, 15% more each time |
| **Gauntlet chest** | Two gauntlets, choose one (section 6) |
| **Shrine of Upgrade** | Raise one equipped gem a tier, once per shrine |
| **Peddler** | Once per level, somewhere different each run |

**The peddler** takes Obols, the run's money. Each ware sells once; prices climb 30% per level.

| Ware | Dungeon price | |
|---|---|---|
| Draught | 20 | +1 potion |
| Salve | 25 | Heals half |
| Cache | 55 | A stat-gem reward |
| Polish | 85 | One gem up a tier |

When a room clears, usable chests and shrines nearby glow and a banner says what's there.

---

## 16. The Library: between runs

Hell's library, the hub. Arriving closes the run that ended and opens its **chapter summary**: how deep, what was slain, the Soul Ink carried home, what the accessory learned.

### The Scribe: the Codex (permanent upgrades, Soul Ink)

| Page | Each rank | Costs |
|---|---|---|
| Vitality | +15 health | 40, 70, 110, 160, 220 |
| Ferocity | +6% damage | 50, 90, 140, 200, 270 |
| Endurance | +15 stamina | 40, 80, 130 |
| Wellspring | +15 mana | 40, 80, 130 |
| Satchel | +1 potion | 120, 260 |
| Inkwell | +15% Soul Ink | 60, 120, 200 |
| Fortune | +12% chance a found gauntlet is a rarity better | 80, 150, 240 |
| Gem Pouch | +1 pouch slot | 350, 700 |
| Epilogue | One revive per run, at half health | 250, 500 |

### The Binder: accessories (one worn per run)
Bought once, then ranked up by rooms cleared while worn (8 for II, 20 for III). Each bends **one** roll of the run.

| Accessory | Price | Effect (I / II / III) |
|---|---|---|
| Fletcher's Quill / Ember Seal / Glass Locket | 120 | The first skill gem is Spirit Bow / Projectile / Attunement, at that tier |
| Sigil of Cinders, Rime, Storms, Gales, Stone | 90 | The first chest offers that element, at least Common / Rare / Ultra Rare |
| Gambler's Die | 150 | 20 / 25 / 33% on each cleared room for 30 / 45 / 60 Soul Ink |
| Gilded Bookmark | 180 | +1 gem on each level's first reward / on every reward / +2 on every reward |
| Ferryman's Purse | 110 | Start with 40 / 80 / 130 Obols |

### The rest
- **The Compendium:** gems, gauntlets and a bestiary. Entries fill in the first time something is met, with kill counts.
- **The hellgate:** shows what goes down with the knight, then starts the run.

---

## 17. Story

The full bible, with every line and its localization key, is [Docs/Story.md](Docs/Story.md). In short:

- **Theme:** revenge, then (in a later update) the grief under it. The Narrator speaks like a storybook; the knight barely speaks.
- **Layer 1** (in the game): the prologue pages, the descent, three bosses, and an ending that feels hollow: *"...Is that it?"*
- **Layer 2** (planned, free update): the story is being told by someone who lost their own family and can't stop telling it. Layer 1 plants hints that also make sense without it.
- **The family is never named, shown or counted**, only heard as whispers.
- **How it is told:** illustrated pages, narration lines with voice blips per speaker, cutscene subtitles, and a death line from a shuffled deck of 12 (with special ones for bosses). Moments play once per run; nothing stops a fight.

---

## 18. Teaching the player

- **Arrival** (`ArrivalTutorial`), played on New Game and from the menu's Tutorial button: he falls into Hell, finds a chest with one plain gauntlet, fights a grunt, is shot in the back by an eyeball (time stops until he drinks a potion), kills it and takes a portal out.
- **Key hints** (`KeyHints`): a small panel of keycaps read from the player's actual bindings and device, ticked off as they are done. Used for moving, the two hands, potions, the Guard's block and parry, Swift, and the Twin Strike.
- **Notifications** when a new kind of thing is picked up.
- **Codex descriptions** say what a gauntlet does in the player's language, and chests preview the reaction.

---

## 19. Interface

- **HUD:** health, stamina and mana bars (pixel art), potions, skill cooldowns, XP with a level-up badge, Obols when they change, boss bars, a crosshair for the bow. It fades out when nothing is happening and the player is at full health.
- **Character screen** (C): a painted 3D hand for each gauntlet with sockets on its fingers, gem cards, drag and drop or full controller navigation, merging, swapping and the gem pouch.
- **Reward board, gauntlet choice, shrine and peddler** share the hell look: obsidian frames, skull corners, gold titles, altars that catch fire.
- **Pause menu:** torn slabs on a diagonal, a red claw-slash behind the choice, the knight cut in on the right, the run at a glance.
- **Main menu:** layered title art (the knight, demons, hands and rays) with particles.
- **Loading screen:** the knight chasing demons over story lines.
- **Death:** the screen cracks like glass and a death line plays.
- **Text is drawn at screen resolution** even though the world is not (`WorldLabel`), so Chinese, Japanese and Korean prompts stay readable.

---

## 20. Look, effects and feel

- **Low-res world:** the 3D scene is drawn into a small texture and scaled up at any aspect ratio; the HUD is not. Unlit, toon-shaded, low-poly characters; pixel-art UI.
- **HellFx kit:** effects made in code from shaders in `Assets/Resources/HellFx` (flames, trails, splinters, ground rings, rock, wards, shields, lanes), with each boss and gauntlet given its own: `BrutusFx`, `GuardFx`, the reactions, the Twin Strike, build-up passing on.
- **Hit feel:** a short enemy pause (0.05 s light, 0.1 s heavy, 0.12 s kill), a white flash, a camera nudge, controller rumble, a slow beat on the last kill and on big boss throws.
- **The floor warns first:** marked circles, lanes and rings before anything heavy lands.
- **Status boxes and reaction words** appear over the enemy (SHATTER!, OVERLOAD!), bigger for stronger reactions.
- **Motion:** roll streaks, sprint lines, quick-step after-images, attack trails, charge pulses in the hand's colour, screen effects for low health and no stamina.
- **Fracture:** breakable props and the death screen shatter into pieces.
- The knight's bow, guard and Twin Strike poses are **baked on his own rig** by editor tools, so the hands really meet the bow and each other.

---

## 21. Sound

FMOD Studio (project in `HellBent-FMOD`, banks in `Assets/StreamingAssets`). Music per level, for bosses and the menu, with game-over and victory stingers; ambience for the dungeon, caves and Hell; footsteps, whooshes and impacts; per-element skills; the bow; bosses; gems and the UI; the hub. Voice blips in code give each speaker a pitch. Audio settings have separate volumes and can mute in the background.

---

## 22. Settings and accessibility

- **Gameplay / Controls:** mouse and controller sensitivity, full rebinding for both devices with conflict warnings, prompts that show the device in use.
- **Video:** resolution, fullscreen, frame-rate limit, FPS counter, any aspect ratio.
- **Audio:** volumes, mute in background.
- **Accessibility:** high-contrast mode (outlines for the player, enemies and structures), **reduce motion**, controller rumble, glow on the last hidden enemies, subtitles for all story lines, five languages with fonts for each (Galmuri11 for Korean).

---

## 23. Saving

- **One run checkpoint** (`gauntlet_save.json` with a `.bak` copy), written when a chamber is cleared (once doors have finished moving) and on arriving in a level. It holds the level, cleared rooms and unclaimed rewards, the knight's level, vitals and position, both gauntlets with their gems and tiers, the pouch, used shrines, and the run's Obols and seed.
- **Meta progress** (`meta.json`) is separate and survives death.
- Saves are written to a temporary file and swapped in, so a crash can't truncate them. Continue is greyed out with no save. An "Auto-saving" mark shows when one is written.
- Both files live in the player's persistent data folder, which the editor and the build **share**: back them up before testing.

---

## 24. Steam

Achievements unlock through `SteamAchievements` and quietly do nothing when Steam isn't running.

| ID | For |
|---|---|
| `FIRST_MERGE` | Merging two gems |
| `MAX_TIER_GEM` | A tier V gem |
| `ULTRARARE_GAUNTLET` | Wearing an Ultra Rare gauntlet |
| `BOSS_DEMON` | Beating Brutus |
| `BOSS_HELL_LORD` | Beating Pergius |
| `FLAWLESS_CHAMBER` | Clearing a chamber unhurt |
| `RUN_COMPLETE` | Finishing a run |

---

## 25. How the project is laid out

```
Assets/
  Scenes/               MainMenu, Lobby (the Library), Arrival, Dungeon / Cave / Hell Level, Tutorial, test scenes
  Scripts/
    Player/             Movement, combat, gauntlet stats, bow, guard, elements and reactions, skills
    Enemy/              BaseEnemy and every enemy, bosses, cutscenes, the combat director, the spawner
    StatusEffects/      Burn, frost, shock, the icons over enemies
    Meta/               The Library, runs, Soul Ink, accessories, Compendium, peddler, hub screens
    Story/              Story dialogue and pages
    Tutorial/           Arrival and key hints
    LevelScripts/       Chamber rewards, hazards, layouts, banners
    Fx/ HitFeel/        Effects kit and hit feedback
    Steam/ Localization/ Audio/
  Gem Upgrades/         Character screen, gems, sockets, merging, reward board, pouch
  ScriptableObjects/    AttackNodes, Gauntlets, SkillGems, StatGems, Infusions
  Prefabs/              Player, enemies, levels, UI
  UI/                   HUD, menus, settings, saving, fonts
  VFX/ Resources/       Effects and shaders, story pictures, icons
  Localization/         String tables (Gem, Meta, Story, UIStrings, Enemy, Credits) in five languages
  Editor/               Builders and bakers (section 26)
Docs/                   Story bible, reaction sheet, source art
HellBent-FMOD/          FMOD Studio project
SteamAssets/            Store and achievement art
```

**Where the important rules live**

| Rule | File |
|---|---|
| Hands, charging, Twin Strike | `Assets/Scripts/Player/PlayerCombat.cs` |
| Reactions, build-up, passing on | `Assets/Scripts/Player/ElementReactions.cs` (the thresholds are in `RuleFor`) |
| Element effects, resonance | `Assets/Scripts/Player/AttackPassive.cs` |
| The counter over enemies | `Assets/Scripts/Player/ReactionMeter.cs` |
| Block and parry, slowing the world | `PlayerGuard.cs`, `WorldSlow.cs` |
| Enemy groups / encounters | `CombatDirector.cs` / `EncounterRoller.cs`, `EnemySpawner.cs` |
| What the hub sells | `Assets/Scripts/Meta/MetaCatalog.cs` |
| Attack numbers | `Assets/ScriptableObjects/AttackNodes` |

**Main packages:** URP, Input System, Cinemachine, AI Navigation, Localization, Addressables, Timeline, ProBuilder, OpenFracture, Steamworks.NET, FMOD, DOTween, TextMesh Pro, Cartoon FX Remaster, Toony Colors Pro.

### Getting it running
1. Open the folder in **Unity 6000.3.12f1** and let it import.
2. Open `Assets/Scenes/MainMenu.unity` and press Play. (Any level scene can be played on its own; it counts as a run.)
3. Build with the **Windows** build profile (`Assets/Settings/Build Profiles/Windows.asset`). Its scene list includes the Library; the project-wide list does not.
4. FMOD Studio is only needed to change sounds; built banks are already in the project.
5. Steam runs only in builds (add `STEAM_IN_EDITOR` to test it in the editor).

---

## 26. Editor tools

| Menu | What it does |
|---|---|
| Tools > Player > Build Hand Attacks | Mirrored running and jump attacks, the Twin Strike clip, its animator states and attack nodes |
| Tools > Bow / Guard / Brutus > Bake… | Bakes poses on the characters' own rigs |
| Tools > Gems > Build Infusions | Infusion gem assets, prefabs and icons |
| Tools > Lobby > … | Library scene and props, hub art import, bestiary portraits, ink counter, pause menu, main menu, title art, peddler spots |
| Tools > Lobby > Write Meta Strings | English, German, Japanese and Chinese hub strings |
| Tools > Localization > Write Korean | All Korean strings |

Text is edited in **Window > Asset Management > Localization Tables**. Hub strings and Korean should be changed in their writer scripts, or they will be overwritten.

---

## 27. Debug menu

Press **0** to cycle hidden → open → minimised. Levels, teleports, full heal, kill the room, level up, spawn any gauntlet or gem, fly, invincible, infinite stamina or mana, enemy outline, meta progress (add or reset).

---

## 28. How the design got here

| When (2026) | What changed |
|---|---|
| **April** | Project starts as *The Gauntlet*: Dungeon level, rolling movement, light and heavy combos with charging, a lock-on camera, the first enemies (Demon Grunt, Elite, Boss, Caster, Spinner), settings with localization and high contrast |
| **May** | Renamed **Hellbent**. Stat and skill gems, gauntlets, XP and the upgrade menu, stamina only in combat, the Cave level, elemental projectile skills, status effects, FMOD audio, the first tutorial, metrics |
| **June** | Shield, Trap and Biter enemies, gauntlet rarity and chests, hit stop, weight, **Hell level**, persistence and i-frame fixes |
| **July – August** | Hell chamber 4 and its boss room, save and load, vital effects, a big controller pass on the gem menu, playtest fixes |
| **October** | Mana, gem tiers and **merging**, Attunement, hit feedback, spawn intro, redesigned gauntlet UI |
| **Early November** | Boss intro cutscenes that paint themselves in, boss reworks, Steam and achievements, low-res fit to any aspect ratio, difficulty rebalance, the **story bible**, the final boss and dialogue |
| **Mid November** | A new **Arrival tutorial**, the **Spirit Bow** with its own rig poses, **element reactions** and the basic elemental gauntlets |
| **22 November** | The **Library hub**: Codex, accessories, Compendium, Obols and peddler, a new pause menu, autosave rework |
| **23 November** | Korean; new main menu and title art; **Guard** and **Swift** gauntlets with infusion gems; reactions rebuilt on build-up and the damage that built them; per-hand damage and resonance; status boxes and pip counters; gem pouch; Brutus rework (grabs, wards, effects, slow beats); hell-themed confirm screens; and the **two-hands combat rework** with the Twin Strike |

### Combat's path, in one line each
1. One light button and one heavy button, with the combo choosing the hand.
2. Reactions by alternating hands (a mark from one fist, detonated by the other), which happened by accident or not at all.
3. Build-up meters per element, which made reactions readable but too slow against enemies that died first.
4. Swift gauntlet: *its* buttons were hands, and it felt right.
5. **Everyone's buttons are hands.** Alternating is the player's choice, small enemies react early, tough ones are primed and set off on purpose.

---

## 29. Why it works this way

- **Why buttons are hands.** With the combo choosing the hand, players couldn't aim an element. With a button per hand they can plan the pair, and alternating is rewarded by speed instead of demanded.
- **Why a hold starts as a punch.** Waiting to see whether a press was a tap would put a delay on every punch. Starting the punch and pulling it back costs nothing.
- **Why small enemies react after three hits.** They used to die before a reaction could finish. Three in any mix, plus passing the leftover to the next enemy, means no hit is wasted.
- **Why tough enemies hold it.** So the player chooses the moment, and the Twin Strike has a job.
- **Why reactions scale with the damage that built them.** Fixed damage made quick or slow builds wrong at different times; a share of what was dealt is fair to both and grows with the run.
- **Why an element does something before Attunement.** A gauntlet that only mattered once a gem was found felt broken. Attunement still makes it strong.
- **Why resonance.** Two of the same element can't react, so they need their own reason to be worn.
- **Why Guard and Swift take a whole hand.** They change how the player defends, so they cost an element, and an infusion gem (a normal gem, not a skill) buys it back.
- **Why enemy health wasn't simply raised.** It makes everything slower and favours the build that already wins. The build-up rules and the bosses' own health were changed instead.
- **Why the floor is marked and the counters are small.** Fights get crowded; everything that can hurt is shown on the ground, and everything about an enemy fits over its head.

---

## 30. Known gaps and next steps

**Needs playing**
- The two-hands combat was tested with scripted inputs, not yet with a real controller or mouse, nor against Brutus and Pergius, nor in a finished build. Boss build-up (5 of each) is the first number to check: `RuleFor` in `ElementReactions.cs`.
- Balance of Guard, Swift, infusions and the Twin Strike across a whole run.

**Not built yet**
- Layer 2 of the story and the true ending. The launch ending plays at Hell's exit, not the moment the final boss falls.
- Recorded narration, and native-speaker checks of the German, Japanese, Chinese and Korean text.
- New Game+ (the "tell it again" choice).

**Housekeeping**
- `Docs/Story.md` lists the gem tiers in a different order from the game (the game: Rough, Polished, Flawless, Radiant, Perfect).
- `Assets/Project_Overview.md` is an early overview; this file replaces it.
- Two `HellBent-FMOD.mcp-backup-*` folders (about 13 MB each) are checked in and are only backups.
