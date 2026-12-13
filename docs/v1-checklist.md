# v1 checklist

"v1 done" means every mechanic below is in and the game is stable on the reference phone.
Tick a box only after checking it on a device build, not only in the editor.

Reference device: Samsung Galaxy A31 (Android). Secondary: the Android emulator.

Status (2026-12-12): a box is ticked only if it was checked on the A31 or in the editor, or is a document in the repo.
Done in code but not yet run: release AAB signing (PR 16), save recovery and corrupt backup (PR 11), uGUI menus (PR 18).
Performance: 60 FPS with ball and FX stress on in a fresh session (uGUI HUD, PR 14). A second back-to-back
session dropped to about 10 FPS, most likely heat. Re-check with the `[perf2]` temperature logs.
Tick the frame-rate box once a cool-phone run of the 3-minute stress test stays above 50 FPS.

## 1. Combat mechanics

- [ ] Auto-flip: flippers fire on their own when the ball is near; no input is needed to keep the ball alive.
- [ ] Manual assist: tapping a side flips that flipper early.
- [ ] Power flip: hold and release; three charge levels with speed and damage multipliers from `PhysicsTuning`.
- [ ] Level 3 power flip shockwave damages every enemy on the field.
- [x] Ball speed cap holds at every power level; no tunneling (`TUNNEL` never appears in logcat over a 10-minute session).
- [ ] Combo counter rises on each hit, resets on drain, and raises damage per `CombatMath.ComboStep`.
- [ ] Skill gauges charge from hits and combo; a full gauge fires the character's skill with its cut-in.
- [ ] 3-character party: all three contribute stats and skills; shared HP pool.
- [ ] Slot 1 is the leader: the main ball takes the leader's color and the leader ability applies.
- [ ] Two follower balls replay the main ball's trail, hit for 50% of their own hero's attack and fill their own gauge first.
- [ ] Passive abilities: every hero's ability applies in fights (checked 2026-12-12 for Kestrel and Vanguard + Sorrel).
- [ ] Enemies: attack, barrier and summon actions with a visible windup telegraph.
- [ ] Power hits break barriers and interrupt windups.
- [ ] Boss enrages below its HP threshold.
- [ ] Waves advance when a wave is cleared; the stage is won after the last wave.
- [ ] Lose on party HP 0 **or** the time limit; a clear on the same frame as time-out counts as a win.
- [ ] Drain: the ball respawns and the combo resets (best combo is kept for results).
- [x] Result screen shows win or loss, reward, and Retry / Home.

## 2. Meta and gacha

- [ ] New profile: 3 starters in the party and 3000 glimmer.
- [ ] Fight rewards: win pays 300 x (1 + 0.5 x remaining HP share), first clear adds 700, loss pays 50.
- [ ] Single pull costs 150, 10-pull costs 1500; buttons are disabled when glimmer is short.
- [ ] Rates 85 / 12 / 3 % for 3 / 4 / 5 stars; hard pity at 80; a 10-pull always has a 4-star or better; 50 % featured.
- [ ] Pity persists across app restarts and is shown on the summon screen.
- [ ] Duplicates raise limit break up to 4 (+8 % stats each); copies past that convert to glimmer.
- [ ] Collection shows owned and locked characters, stars and limit break.
- [ ] Party editor: pick any 3 owned characters; the party is used in the next fight.
- [ ] Daily missions: 3 a day (reset at local midnight), 100 glimmer each and a 200 bonus for all three; progress comes from fights.
- [x] Gacha uses in-game currency only. No store, no ads, no purchase SDK in the shipped build.

## 3. Content

- [ ] 15 original characters (5 at each rarity), each with its own skill, passive and leader ability. No names, art, music or stages from other games.
- [ ] At least one full stage with 3 waves and a boss (Training Grounds). More stages are a v1.x goal, not a v1 blocker.
- [ ] Every art slot listed in `docs/art-spec.md` works with the generated placeholder and with a dropped-in sprite.

## 4. Save and load

- [ ] Profile saves after every pull, party change and fight result.
- [ ] Killing the app mid-fight loses only that fight; the profile is intact on relaunch.
- [ ] A corrupt save file is backed up and replaced with a new profile, not a crash.
- [x] Profile `version` field is checked on load, ready for migrations. (v1 to v2 migration checked 2026-12-12.)

## 5. Stability and performance

- [ ] **Frame rate:** never below 50 FPS on the A31 during the 3-minute effects stress test (`session_min` in `[perf]`).
- [ ] Normal play holds 60 FPS on the A31 over a 10-minute session.
- [ ] No unhandled exceptions in logcat over 30 minutes of mixed play (fights, pulls, party edits).
- [ ] Memory: no steady growth across 20 back-to-back fights (check with the Profiler on a dev build).
- [x] App pause / resume (home button, screen off, phone call) does not break the fight clock or physics. (Auto-pause, PR 11, checked in the editor.)
- [ ] Cold start to Home in under 5 seconds on the A31.
- [ ] Works in portrait at 720x1280 and on taller aspect ratios (20:9) without UI clipping.

## 6. Build and release

- [x] Every `Runtime/` and `Editor/` script compiles in Unity 6.7 with no warnings that matter. (Through PR 25; re-check each batch.)
- [x] Core tests and EditMode tests pass in CI. (84/84 EditMode in the editor through PR 25.)
- [ ] `scripts/build-android` produces a release APK/AAB (arm64, IL2CPP) in one command.
- [ ] Release build is signed with an upload keystore kept outside the repo.
- [ ] App name, icon and package id are final.
- [ ] Google Play closed test: a new personal developer account needs at least 12 testers opted in for 14 days before production access. Plan for this lead time.
- [x] Privacy policy page exists (Play requires one even with no data collection).

## Out of v1

Elements and damage types, more stages, real art and music, iOS build, cloud saves.
The data format keeps room for an element field.
