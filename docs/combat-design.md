# Combat design (v1)

This is the rulebook the code implements. The rules live in `unity/Assets/Game/Core` and are covered by
edit-mode tests. Numbers live in data assets (`PhysicsTuning`, `CharacterDef`, `EnemyDef`, `StageDef`).

## Win and lose

- **Win:** clear every wave of the stage.
- **Lose:** party HP reaches 0, **or** the stage timer (default 3:00) runs out.
- Clearing the last wave on the same frame the timer ends counts as a win. The timer stops as soon as the last
  wave is down. Running out of HP beats running out of time.
- **Pause:** the II button, or the app going to the background (home button, screen off, a call), pauses the fight: the timer, physics and enemies stop until Resume. A charge in progress is dropped. Give up returns Home with no reward.

## Party

- 3 characters share **one HP pool** (the sum of their max HP).
- **Slot 1 is the leader.** The leader is the main ball (drawn in the leader's color), and the leader's
  **leader ability** is in effect on top of every hero's passive ability.
- The other two heroes are **follower balls**: smaller ghosts that replay the main ball's trail 0.12 s and
  0.24 s behind it (`Core/TrailBalls.cs`). They have no physics. A follower hits an enemy when it reaches
  where the main ball touched it, at most once per pass (0.3 s cooldown per follower and enemy).
  Followers vanish when the main ball drains and come back with it. One leader hit can become up to 3 hits.
- Hit damage uses the hitting ball's hero: the leader at full `attack`, a follower at 50% of its own hero's
  `attack`, then the combo bonus, the power multiplier and ability bonuses.
- Every hit, from any ball, adds 1 to the combo.
- A hit adds 1 to the hitting hero's skill gauge and 0.25 to each other hero's. A full gauge lets you tap
  that character's skill.
- While a power flip is active, follower hits also break barriers and interrupt windups.
  - `DamageAllEnemies` ignores barriers.
  - `PowerBoost` grants the top power multiplier for the skill's duration.
  - `HealParty` restores HP. It can't revive a defeated party.
  - `StrikeStrongest` hits the enemy with the most HP left for `amount`, ignoring barriers.
  - `Guard` blocks all damage to the party for `duration` seconds.
  - `Echo` makes the follower balls hit at full attack (not 50%) for `duration` seconds.
  - `ComboSurge` adds `amount` to the combo at once.

### Abilities

Each character has one passive ability that is always on while they're in the party (rules in `Core/Abilities.cs`).
Party-wide bonuses from different members add up.

| Kind | Effect | Scope |
|---|---|---|
| `ComboDamage` | +X% damage while the combo is at least the threshold | party |
| `PowerDamage` | +X% damage on power hits | party |
| `BossDamage` | +X% damage to bosses | party |
| `DamageReduction` | the party takes X% less damage (floor: 30% of the hit) | party |
| `GaugeBoost` | this character's gauge fills X% faster | own |
| `StartCharged` | this character's gauge starts X% full | own |

Skill damage gets combo and boss bonuses, but not power-hit bonuses.

Each hero also has a **leader ability**, in effect only while that hero is in slot 1. Leader abilities use
the same kinds plus two party-wide ones: `PartyHp` (+X% max HP) and `PartyAttack` (+X% attack for every hero).
Each hero differs in skill, passive ability and leader ability.

## Combo

- +1 per enemy hit, and each 50 combo adds +100% damage.
- Draining the ball (between the flippers) resets the combo. The best combo is kept for results.

## Power flip

- The flippers fire on their own when the ball is near. A quick tap (released before level 1) flips the flipper on
  that half of the screen early.
- Hold anywhere on the field to charge. Releasing at level 1 to 3 flips both flippers. If the ball is within reach,
  it launches at that level's speed and hits deal that level's multiplier for `powerDuration` seconds.
  The level 3 shockwave fires on release wherever the ball is.

| Level | Hold | Launch speed | Damage multiplier | Extra |
|---|---|---|---|---|
| 1 | 0.35 s | 2000 px/s | x2 | none |
| 2 | 0.70 s | 2600 px/s | x3 | none |
| 3 | 1.10 s | 3200 px/s | x4 | shockwave: 60 damage to every enemy |

- While powered, a hit **interrupts** an enemy's wind-up (the action restarts from its cooldown) and **breaks** its barrier.

## Enemies

Each enemy repeats a pattern of actions. Each action has a cooldown, then a **wind-up** telegraph
(the enemy pulses and shows `! seconds`), and then it fires:

- **Attack:** damages the party.
- **Barrier:** normal hits deal 0 for N seconds. Power hits and skills get through.
- **Summon:** spawns N minions (`EnemyDef.summon`), with at most 6 enemies alive.

**Enrage:** at or below `enrageBelowHpFraction` of max HP, the whole pattern runs `enrageSpeedMultiplier` times faster.

## Stages

Stages are played in order, and each one unlocks when the one before it is cleared. Home has arrows to browse all of
them, and locked stages show which stage unlocks them. After a first clear, Home opens on the newly unlocked stage.
Retry replays the same stage.

### 1. Training Grounds (3:00)

1. Three Blobs (each attacks for 25 every ~7 s).
2. Two Shellbacks (barrier, then attack for 45) and a Blob.
3. **Warden** boss with 1500 HP: attack 70, summon 2 Blobs, barrier 5 s, then a heavy attack of 110.
   It enrages below 50% HP.

### 2. Mirelight Hollow (3:20)

1. Three Sprigs (fast, weak: 18 every ~4 s) and a Blob.
2. Two Lanternmoths (short barrier, then attack 35) and a Sprig.
3. Two Lanternmoths and a Shellback.
4. **Mire Queen** boss with 2200 HP: summon 3 Sprigs, attack 80, barrier 4 s, heavy attack 120. Enrages below 40% at 1.6x.

### 3. Cinder Spire (3:40)

1. Two Emberlings (attack 40 every ~4.5 s) and a Shellback.
2. A Basalt Golem (barrier 5 s, then attack 70) and two Emberlings.
3. Two Basalt Golems and a Lanternmoth.
4. **Pyre Tyrant** boss with 3000 HP: attack 90, barrier 6 s, summon 2 Emberlings, heavy attack 160.
   Enrages below 50% at 1.7x.

Not in v1: elements and damage types. These were decided against for v1; the data is ready for an `element` field later.

### 4. Glasswind Reach (3:50)

1. Four Shardlings (fast: 28 every ~3 s).
2. A Prism Warden (barrier 4 s, then attack 55) and two Shardlings.
3. Two Prism Wardens and a Lanternmoth.
4. **Gale Matriarch** boss with 3600 HP: barrier 5 s, summon 3 Shardlings, attack 110. Enrages below 45% at 1.6x.

### 5. Hollowdeep Mines (4:00)

1. Two Gravel Mites (32 every ~3 s) and a Basalt Golem.
2. A Lode Sentinel (barrier 6 s, then attack 85) and two Gravel Mites.
3. Two Lode Sentinels and an Emberling.
4. **Deep Engine** boss with 4300 HP: barrier 7 s, attack 130, summon 2 Gravel Mites, heavy attack 190.
   Enrages below 40% at 1.8x. Power flips matter here: most of the field is shielded at once.

### 6. Starless Vault (4:20)

1. Two Void Wisps (36 every ~3 s), a Shardling and a Gravel Mite.
2. An Eclipse Knight (attack 70, then barrier 4 s) and two Void Wisps.
3. An Eclipse Knight, a Prism Warden and a Lode Sentinel.
4. **The Hollow Crown** boss with 5200 HP: summon 3 Void Wisps, attack 140, barrier 6 s, heavy attack 220.
   Enrages below 50% at 1.8x.

Stages 4 to 6 are a first pass on numbers; balancing comes later.
