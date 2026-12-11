# Combat design (v1)

This is the rulebook the code implements. The rules live in `unity/Assets/Game/Core` and are covered by
edit-mode tests. Numbers live in data assets (`PhysicsTuning`, `CharacterDef`, `EnemyDef`, `StageDef`).

## Win and lose

- **Win:** clear every wave of the stage.
- **Lose:** party HP reaches 0, **or** the stage timer (default 3:00) runs out.
- Clearing the last wave on the same frame the timer ends counts as a win. Running out of HP beats running out of time.
- **Pause:** the II button, or the app going to the background (home button, screen off, a call), pauses the fight: the timer, physics and enemies stop until Resume. A charge in progress is dropped. Give up returns Home with no reward.

## Party

- 3 characters share **one HP pool** (the sum of their max HP).
- Base hit damage is the party's average `attack`, multiplied by the combo bonus and by any power multiplier.
- Every enemy hit adds 1 to **each** character's skill gauge. A full gauge lets you tap that character's skill.
  - `DamageAllEnemies` ignores barriers.
  - `PowerBoost` grants the top power multiplier for the skill's duration.
  - `HealParty` restores HP. It can't revive a defeated party.

## Combo

- +1 per enemy hit, and each 50 combo adds +100% damage.
- Draining the ball (between the flippers) resets the combo. The best combo is kept for results.

## Power flip

- Hold anywhere on the field to charge. Releasing at level 1 to 3 flips both flippers. If the ball is within reach,
  it launches at that level's speed and hits deal that level's multiplier for `powerDuration` seconds.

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

## Default stage: Training Grounds

1. Three Blobs (each attacks for 25 every ~7 s).
2. Two Shellbacks (barrier, then attack for 45) and a Blob.
3. **Warden** boss with 1500 HP: attack 70, summon 2 Blobs, barrier 5 s, then a heavy attack of 110.
   It enrages below 50% HP.

Not in v1: elements and damage types. These were decided against for v1; the data is ready for an `element` field later.
