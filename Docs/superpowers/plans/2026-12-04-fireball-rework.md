# Fireball rework — implementation plan

**Goal:** a small, fast fireball cast four ways (standing, moving, out of a roll, cancelling a melee swing).

**Spec:** `docs/superpowers/specs/2026-12-04-fireball-rework-design.md`

**Execution:** native (the user said "build it now"), verified by play test in Dungeon Level.

## Decisions the spec left open

- **Palm throw clip** = UAL1's `Spell_Simple_Enter` → `Shoot` → `Exit` (a left-hand open-palm push), resampled into one
  0.5 s humanoid clip. The release is at 0.13 s. The right hand is the same clip on a **mirrored** animator state.
- **Roll-throw clip** = the body from `Roll.anim` 0.7 s → end (upright, rising out of the tuck), with the left arm
  from the palm throw, 0.55 s long. A cast during a roll makes the roll end early at `_combatRollCancel` (the same exit a
  buffered attack takes), then plays it with a small forward slide.
- **Release by code timer, not animation events.** Every fire cast sets `_fireReleaseAt`/`_fireEndAt` in
  `PlayerCombat`. A stagger or death in between cancels the cast. This is robust to cancels and crossfades.
- **Moving cast** plays the same clip on a new `Cast` layer (mask `BowUpperBody`, weight 0 until a cast); the state
  stays Walking/Running.
- **Splash** hits the others at 40%; the **burn** goes only on the direct hit. Lifetime is 1.5 s.

## Tasks

1. **Clips**: `Assets/Animation/Player Animations/SkillAnims/Fire/Fire_PalmThrow.anim` and `Fire_RollThrow.anim`,
   built by an editor script (one-off, via execute_code) that samples the source clips' muscle curves.
   Check: a rendered pose strip shows wind-up → palm out → recover.
2. **Animator**: in the Base Layer add `Fire_PalmThrow_L/R` and `Fire_RollThrow_L/R` (the R states mirrored), each
   with an exit-time transition to Locomotion. Add a `Cast` layer with an empty default state and `Fire_PalmThrow_L/R`.
3. **VFX + prefab** under `Assets/Prefabs/Skills/Fire/`: `Fireball_Small.prefab` (core, flame trail, embers, trail
   renderer, light), `Fire_PalmFlash.prefab`, `Fire_Impact.prefab`.
4. **Code**:
   - `FireballProjectile`: straight at `Speed` (28), lock-on homing only, with `SplashRadius` 1.5, `SplashShare`
     0.4, `BurnShare` 0.06 and `BurnDuration` 3.
   - `PlayerCombat`: the fire path (`TryFireCast`), per-hand 0.5 s cooldown, and the timers.
   - `PlayerManager`: a `ThrowQueued` flag.
   - `PlayerMovement.HandleRoll`: exit early on `ThrowQueued` as well as on a buffered attack.
5. **Data**: point the Fire variation of `Projectile.asset` at `Fireball_Small` and the new clips.
6. **Play test** (save backed up first): each of the four casts with each hand; damage, splash and burn numbers in the
   log; other elements still cast.

## Review focus

- A cast pressed during the 0.06 s blend out of a swing: the old clip's late `EndAttack` must not end the throw
  (`_comboQueued` stays true during the throw).
- Getting hit mid-throw: no projectile is released, and the state isn't stuck in Attacking.
- Both gauntlets hold fire: each key casts from its own hand with its own cooldown.
- A moving cast, then a roll or attack straight after: the `Cast` layer must drop to weight 0.
- A Swift gauntlet's quick step (not a roll): the throw still happens after it.
