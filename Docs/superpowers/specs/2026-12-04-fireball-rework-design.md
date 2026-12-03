# Fireball rework — design

## Why

Players found the game too slow and Souls-like, and the projectile gems too strong next to melee
(Steam review, v0.1.6). The fireball is the first gem to rework: today it takes 3.3 s to summon,
grows in place for 2 s more, then a 5 m explosion at 2.2× damage plus burn wipes groups. The goal
is a quick, snappy spell that flows with movement and melee, and is strong per hit but no longer a
room-clearer. The other elements (wind, earth, lightning, ice) are reworked later, separately.

## Goals

- A **small, fast fireball**, the same projectile for every way of casting it.
- Thrown **from the palm** of the hand whose gauntlet holds the fire gem (left or right).
- Four ways to cast, each with its own animation:
  1. **Standing still**: a full-body palm throw (legs plant).
  2. **While moving**: the same throw on the arms only; the legs keep walking or running.
  3. **While rolling**: the roll turns into a roll-and-throw (comes up out of the roll into the
     throw, per the user's sketch).
  4. **During a melee swing**: the swing is cancelled and the player throws.
- **New VFX** (none of the old fireball effects reused) and **new animations**.
- **Lower total damage** than today.

## Non-goals

- Reworking the other elements' projectiles or animations (next, separately).
- Changing how mana works for skills (same cost per cast as every skill).
- Moving-while-casting for the other elements. The arms-only cast layer is built so they can use
  it later, but only fire uses it now.

## Anti-goals

- A cast that feels slower or heavier than a melee swing.
- A fireball that still clears a room by itself.
- Breaking the other elements' casting, which shares the cast states.

## How it works today (for the builder)

- `PlayerCombat.AttemptSkillCast` only casts from Idle/Walking, costs `Mana.SkillCost`, sets state
  Attacking, swaps the per-hand dummy clip (`CastLeft_Dummy` / `CastRight_Dummy`) in an override
  controller and fires `CastLeftSkill` / `CastRightSkill`. Animation events call
  `ExecuteSkillWindUpVFX` and `ExecuteSkillSpawn` (which spawns the prefab at
  `_left/_rightSkillSpawnPoint`).
- Fire's data is the Fire variation of `Assets/ScriptableObjects/SkillGems/Projectile.asset`:
  prefab `FireBallPF.prefab` (`FireballProjectile`, DamageMultiplier 2.2, speed 3 → 10, homing,
  ExplosionRadius 5, burn 10%/s for 4 s), clips `Fireball_Summon_Left/Right` (3.29 s).
- Melee opens a cancel window with `OpenComboWindow` (`CanCancelAttack = true`), which the roll
  already uses to cancel a swing.
- The roll is `Roll.anim` (1.47 s at speed 2, so about 0.73 s), with i-frames in `PlayerMovement`.
- The animator already has an arms-only override layer for the bow (`Bow`, mask `BowUpperBody`),
  driven by weight. That's the pattern for the moving cast.

## Approaches

- **A. Full-body casts.** New palm-throw and roll-throw clips; melee cancel blends into the throw.
  The player plants briefly. Fits the current cast system, lowest risk.
- **B. Move while casting.** The throw on an arms-only layer so the legs keep moving; the roll keeps
  its own clip. Fastest feel; needs an arms-only cast layer.
- **Chosen: both.** Standing still uses A's full-body throw; moving uses B's arms-only throw; the
  roll and melee cases as above. (User: "i want both".)

## Design

### The projectile (`FireballProjectile`, reworked)

- No summon, no growth: it leaves the palm at full size and full speed.
- Small (about a third of today's size), fast (**~28 m/s**, no acceleration), straight; light
  homing only onto the lock-on target. Without lock-on, flies where the player faces.
- Hits the first enemy or wall: **direct hit 1.3× player damage** (was 2.2×), a **small 1.5 m
  splash at 40%** (was 5 m at 100%), and a **lighter burn: 6%/s for 3 s** (was 10%/s for 4 s).
  Elemental build-up and reactions keep working through `Hit(...)`.
- Self-destructs after about 1.5 s of flight.
- *Numbers are a starting point for playtesting, all on the prefab/component.*

### Casting rules (`PlayerCombat`)

- Allowed when Idle or Walking/Running (the moving cast), while rolling, and during a melee swing
  once its cancel window is open (the same window the roll uses).
- A short per-hand cooldown (**~0.5 s**) so it can't be machine-gunned; same mana cost as now.
- Fire's casts bypass the generic `CastLeft/RightSkill` path; other elements keep it unchanged.

### The four casts

| Case | Animation | Release | Body |
|---|---|---|---|
| Standing | full-body palm throw, per hand | ~0.2 s in, total ~0.5 s | plants, can turn to the lock-on target |
| Moving | the same arms-only throw on a new cast layer (bow-layer pattern) | ~0.2 s | legs keep walking/running, no slowdown |
| Rolling | roll-and-throw: the rest of the roll comes up into a low palm thrust, per hand | at the end of the roll | keeps the roll's movement and its i-frames for the roll part |
| Melee | the swing is cut and blends (~0.06 s) into the standing throw | ~0.2 s | as standing |

- Left or right follows which gauntlet holds the fire gem (two gauntlets with fire: the key pressed).
- The projectile spawns from an animation event at the release frame, at that hand's spawn point.

### Animations (built in Unity, no downloads)

Made from the project's existing humanoid clips (`ThrowingSkills`, `Roll`, the casting clips under
`EnemiesSandbox`) and hand-posed keys via `HumanPoseHandler`: trimmed, retimed and combined, then
saved as `.anim` clips under `Assets/Animation/Player Animations/SkillAnims/Fire/`, mirrored for
the other hand. Clips needed: `Fire_PalmThrow_L/R`, `Fire_RollThrow_L/R`.

### VFX (new)

New particle prefabs under `Assets/Prefabs/Skills/Fire/`: a small palm flash at release, the
fireball (a bright core with a short flame trail and embers), and a tight impact burst sized to the
1.5 m splash. The old `FireBallPF` effects are not reused.

### Audio

Reuses the existing `event:/Skills/Skill_Fire`. New sounds only if the user asks (paid generation,
priced first).

## Left to the builder

- Exact clip timing and poses, layer weights and blend times.
- How the roll's remaining movement blends into the roll-throw.
- VFX look within the brief above.

## Testing

- Play mode in Dungeon Level: cast each of the four ways with each hand; the fireball comes from
  the right palm, flies straight and fast, and its damage, splash and burn match the numbers.
- Other elements still cast as before.
- The game save is backed up before testing and restored after.
