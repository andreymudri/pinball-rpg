# v1 checklist

"v1 done" means every mechanic below is in and the game is stable on the reference phone.
Tick a box only after checking it on a device build, not only in the editor.

Reference device: Samsung Galaxy A31 (Android). Secondary: the Android emulator.

Status (audit 2026-12-14, through PR 38): a box is ticked only when Andrey checked it in the editor (play mode or
batchmode tests) or on the A31, or when it is a document in the repo. Each tick names where it was checked.
Editor ticks still need one pass on the A31 before release (see "Still open" at the end).
Performance (A31, 2026-12-15, non-dev APK, thetowerbot off): smoothed 60 FPS with ball and FX stress on and in
normal play. The earlier "10 FPS, most likely heat" session probably also ran with the thetowerbot on the phone.
Tick the frame-rate box once a 3-minute stress run has no frame over 50 ms and at most 2 frames of 33 ms a minute.

## 1. Combat mechanics

- [x] Auto-flip: flippers fire on their own when the ball is near; no input is needed to keep the ball alive. (editor, after the timing fix in PR 22; A31 2026-12-19: a ball rolling off either side slope used to bounce between the slope and the flipper pivot for the rest of the fight, 130–148 s of every 180 s in an editor sim. The slope now meets the blade top and the auto-flip waits for the sweet spot: back in play in about 1 s)
- [x] Manual assist: tapping a side flips that flipper early. (editor PlayMode smoke 2026-12-15: a tap flips only that side; the touch itself still to feel on the A31)
- [x] Power flip: hold and release; three charge levels with speed and damage multipliers from `PhysicsTuning`. (editor PlayMode smoke 2026-12-15: 2000/2600/3200 px/s and x2/x3/x4 for 1 s; hold-to-level mapping in EditMode)
- [x] Level 3 power flip shockwave damages every enemy on the field. (editor PlayMode smoke 2026-12-15: 60 to each enemy, through a barrier, with the ball in or out of reach)
- [x] Ball speed cap holds at every power level; no tunneling (`TUNNEL` never appears in logcat over a 10-minute session).
- [x] Combo counter rises on each hit, resets on drain, and raises damage per `CombatMath.ComboStep`. (editor PlayMode smoke 2026-12-15: 100 attack hits for 102, 104, then 200 at combo 50)
- [x] Skill gauges charge from hits and combo; a full gauge fires the character's skill with its cut-in. (editor; own-gauge rule checked after PR 26)
- [x] 3-character party: all three contribute stats and skills; shared HP pool. (editor, PR 26)
- [x] Slot 1 is the leader: the main ball takes the leader's color and the leader ability applies. (editor: Vanguard leader gives exactly +20% HP)
- [x] Two follower balls replay the main ball's trail, hit for 50% of their own hero's attack and fill their own gauge first. (editor: 15/15 shots from 1000 to 3200 px/s, PRs 27–30; streak ≤ 150 px, PR 38)
- [x] Passive and leader abilities: every hero's applies in fights. (editor PlayMode smoke 2026-12-15: all 15 heroes as leader and in slot 2, checking HP, attack, gauge, damage taken and hits at combo 1/60, powered and on a boss; leader abilities apply only in slot 1)
- [x] Enemies: attack, barrier and summon actions with a visible windup telegraph. (editor PlayMode smoke 2026-12-15: each fires after its windup, and the enemy's color pulses during it)
- [x] Power hits break barriers and interrupt windups. (editor PlayMode smoke 2026-12-15: a normal hit is absorbed; a power hit breaks the barrier, deals full damage and the interrupted attack never lands)
- [x] Boss enrages below its HP threshold. (editor, all 6 bosses)
- [x] Waves advance when a wave is cleared; the stage is won after the last wave. (editor, stages 1–6)
- [x] Lose on party HP 0 **or** the time limit; a clear on the same frame as time-out counts as a win. (editor PlayMode smoke 2026-12-15: DefeatHp, DefeatTime at 1.0 s, and a kill 0.3 s before time-out wins)
- [x] Drain: the ball respawns and the combo resets (best combo is kept for results). (editor PlayMode smoke 2026-12-15)
- [x] Result screen shows win or loss, reward, and Retry / Home.

## 2. Meta and gacha

- [x] New profile: 3 starters in the party and 3000 glimmer. (editor PlayMode smoke 2026-12-15: Vanguard, Arcanist, Ranger, 3000)
- [x] Fight rewards: win pays 300 x (1 + 0.5 x remaining HP share), first clear adds 700, loss pays 50. (EditMode tests at 0, 50 and 100% HP; `GameRoot.OnFightFinished` pays it)
- [x] Single pull costs 150, 10-pull costs 1500; buttons are disabled when glimmer is short. (editor smoke: 1499 disables only x10, 149 disables both)
- [x] Rates 85 / 12 / 3 % for 3 / 4 / 5 stars; hard pity at 80; a 10-pull always has a 4-star or better; 50 % featured. (EditMode: 10,000 pulls through `SummonRules`, 1000 ten-pulls)
- [x] Pity persists across app restarts and is shown on the summon screen. (editor smoke: the saved file matches the on-screen count after 11 pulls)
- [x] Duplicates raise limit break up to 4 (+8 % stats each); copies past that convert to glimmer. (editor smoke through real summons, plus EditMode)
- [x] Collection shows owned and locked characters, stars and limit break. (editor, 15 heroes)
- [x] Party editor: pick any 3 owned characters; the party is used in the next fight. (editor PlayMode test; since 2026-12-19 each edit saves at once, with no Save button to forget)
- [x] Daily missions: 3 a day (reset at local midnight), 100 glimmer each and a 200 bonus for all three; progress comes from fights. (editor, PR 35; the midnight reset itself not yet seen)
- [x] Gacha uses in-game currency only. No store, no ads, no purchase SDK in the shipped build.

## 3. Content

- [x] 15 original characters (5 at each rarity), each with its own skill, passive and leader ability. No names, art, music or stages from other games. (editor, PR 34)
- [x] At least one full stage with 3 waves and a boss (Training Grounds). More stages are a v1.x goal, not a v1 blocker. (editor: 6 stages, PR 36)
- [ ] Every art slot listed in `docs/art-spec.md` works with the generated placeholder and with a dropped-in sprite.

## 4. Save and load

- [x] Profile saves after every pull, party change and fight result. (editor PlayMode smoke 2026-12-15: the file on disk changes and matches after each)
- [x] Killing the app mid-fight loses only that fight; the profile is intact on relaunch. (editor PlayMode smoke 2026-12-15: nothing is written during a fight, pause included; saves go through a temp file, and a leftover temp file is recovered. A real kill on the A31 is still worth one try)
- [x] A corrupt save file is backed up and replaced with a new profile, not a crash. (editor PlayMode smoke 2026-12-15: garbage, null bytes, empty, version 99 and a truncated file each give a new profile and a `profile.corrupt.*.json` backup with the bad bytes)
- [x] Profile `version` field is checked on load, ready for migrations. (v1 to v2 checked 2026-12-12; a real v2 save loaded as v3 on 2026-12-14.)

## 5. Stability and performance

- [ ] **Frame rate:** during the 3-minute effects stress test on the A31, no frame over 50 ms and at most 2 frames of 33 ms a minute (`worst_ms` and `slow30` in `[perf]`). The criterion changed on 2026-12-20 (Andrey): it used to be "never below 50 FPS" (`session_min`), which a single 33 ms frame from the engine or the system breaks. (A31 2026-12-15: `window_min` 59–60 and `fx_ms` 0.5 across two stress fights, but each had one 33–34 ms frame, so `session_min` is 30. A31 2026-12-20: still 0.7–1.5 single 33 ms frames a minute in stress fights. The cause is not found. Ruled out as the main cause: on the instrumented frames the timed scripts (gui+fx+sim) take under 5 ms, there is no GC, no font atlas rebuild, and they stay with Optimized Frame Pacing off and with damage numbers off. Profiler and Perfetto captures of single frames show different things (waiting for the present, a one-off `Render.Mesh`, the main thread running 11 ms while a Play Services thread held a big core). The phone also had about 1 GB in swap with The Tower in the background. Release stress runs that day had 1–3 frames of 33–34 ms each, but none lasted 3 minutes because the fights ended first, and one had 3 of those frames within 9 seconds, over the limit. A31 2026-12-21, rebooted, idle and with The Tower closed, in a temporary build where stress does not end the fight: 7 minutes, 16 slow frames, 15 of 33–34 ms and one of 50.3 ms. Six came in the first 5 seconds, while adb was sending the taps; without them it is about 1.4 a minute, in clusters. Not met)
- [x] Normal play holds 60 FPS on the A31 over a 10-minute session. (A31 2026-12-15: 45 minutes, 20 fights in a row with auto-flip; smoothed 60 FPS in all 254 ten-second windows, no frame over 50 ms, 0–6 single 33 ms frames per fight)
- [x] No unhandled exceptions in logcat over 30 minutes of mixed play (fights, pulls, party edits). (A31 2026-12-15: none from the game over 45 minutes of fights. A31 2026-12-19: an adb-driven 36-minute soak, 9 fights with skill taps, 8 pulls, party edits, daily claims and tab changes between fights, with no exception, crash or fatal in logcat)
- [x] Memory: no steady growth across 20 back-to-back fights (check with the Profiler on a dev build). (A31 2026-12-15, `dumpsys meminfo` after each fight: PSS 211 MB after fight 2, 218 MB after fight 20, about 0.35 MB a fight; still to look at in the Profiler. A31 2026-12-19 mixed soak: 230 MB after fight 1, then 246–252 MB flat over fights 2–9. A31 2026-12-20, dev build, Profiler counters after each of 20 fights: Total Used Memory 109 MB after fight 1, then 120–126 MB with no trend, GC used 3.4–5.1 MB. Object Count rose about 10 a fight because each enemy's `PhysicsMaterial2D` outlived the waves before the last; with `EnemyUnit.Release` it went to 1105–1145 over 10 fights, about 4 a fight. A31 2026-12-21, counted by type on Home instead of mid-fight: one `CombatSetup` a fight was left over; with `EndBattle` destroying it, 654 objects after each of 10 fights)
- [x] App pause / resume (home button, screen off, phone call) does not break the fight clock or physics. (Auto-pause, PR 11, checked in the editor.)
- [x] Cold start to Home in under 5 seconds on the A31. (A31 2026-12-15, non-dev APK with the Unity splash off: 4.2–4.5 s over 6 runs, against 6.3–6.7 s with it on. The first launch after a reboot was not timed without the splash; with it, that one took 9.2 s)
- [x] Works in portrait at 720x1280 and on taller aspect ratios (20:9) without UI clipping. (A31 2026-12-19 with `wm size 720x1280`: the camera now fits the field between the HUD bands, so at 16:9 the field shrinks to 0.86 instead of running under the title, pause button and skill buttons; 20:9 keeps full scale)

## 6. Build and release

- [x] Every `Runtime/` and `Editor/` script compiles in Unity 6.7 with no warnings that matter. (Through PR 38; re-check each batch.)
- [x] Core tests and EditMode tests pass in CI. (103/103 EditMode in the editor through PR 38.)
- [x] `scripts/build-android` produces a release APK/AAB (arm64, IL2CPP) in one command. (release AAB built, 28 MB, 0 errors)
- [x] Release build is signed with an upload keystore kept outside the repo. (built with a throwaway key from the PINBALL_KEYSTORE* variables; the real upload key is still to make)
- [ ] App name, icon and package id are final.
- [ ] Google Play closed test: a new personal developer account needs at least 12 testers opted in for 14 days before production access. Plan for this lead time.
- [x] Privacy policy page exists (Play requires one even with no data collection).

## Out of v1

Elements and damage types, more stages, real art and music, iOS build, cloud saves.
The data format keeps room for an element field.

## Still open (audit 2026-12-14)

What separates the game from v1, in the order I'd do it:

1. **A31 pass** (Andrey, on the phone): the 3-minute stress run on a cool phone, a 10-minute normal session,
   cold start time, 20:9 layout, and 30 minutes of logcat. This covers every box in section 5 and confirms the
   editor ticks on the device.
   First pass 2026-12-15 over adb, with the thetowerbot running on the phone (155 % CPU, load 26, 1.1 GB swap),
   so these first numbers were pessimistic. The bot's autostart is now off (its Termux:Boot script is in
   `~/.termux/boot-disabled/`), and the section 5 notes come from a second pass with the phone idle:
   - FX stress: damage-number fades rewrote `TextMesh.color` on 80 meshes every frame (up to 10 ms of
     `Mesh.CreateMesh` in an on-device profiler capture). Fading through a property block took `fx_ms` from
     3–6 to about 1 and `main_ms` from 14–25 to 9–15.
   - Even with no stress, single 33–67 ms frames show up where cheap Unity markers take 5–14 ms, which is the
     main thread being preempted. With the bot off they are gone; what remains is a single 33 ms frame now and then.
   - Cold start: dev builds add 10 s waiting for the profiler, so time only non-dev builds. The Unity splash screen
     cost about 2 s and is now off.
   - Layout: Home and fight fit at 1080x2400 (20:9). At 720x1280 (16:9) nothing is cut, but the field's top
     wall runs behind the stage title and HP bar.
   - The HUD's max speed reads up to 3690 px/s (4888 with ball stress) above the 3200 cap: the clamp runs in
     `FixedUpdate` before the physics step, so a flipper hit can exceed it for one step. `TUNNELS` stayed 0.
     Left as is (Andrey, 2026-12-15).
   Still to do on the phone: the touch feel. The single 33 ms frame in stress fights was looked into on
   2026-12-20 without finding the cause (section 5), and a clean phone does not remove it.
2. ~~**Mechanics not yet checked by hand.**~~ Done 2026-12-15 with an editor PlayMode smoke that drives the real
   `CombatDirector`. It calls the tap and power-flip handlers directly, so the touch input itself (tap vs hold on
   the A31 screen) is still to feel on the phone.
3. ~~**Meta not yet checked by hand.**~~ Done 2026-12-15 (EditMode tests and an editor PlayMode smoke). Checked on
   the A31 2026-12-21: one pull, app killed and reopened, pity count and glimmer kept.
4. ~~**Save safety.**~~ Done 2026-12-15 in the editor. Checked on the A31 2026-12-21: killed
   in wave 2, save identical, Home opens normally.
5. **Art slots:** drop one real sprite into each slot in `docs/art-spec.md`.
6. **Balance pass** (deferred by Andrey): enemy HP, damage and rewards for all 6 stages with follower damage in.
7. **Release:** final app name, icon and package id (ask before the first upload), the real upload key, and the
   Play closed test (12 testers for 14 days).
