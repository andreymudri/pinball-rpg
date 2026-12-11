# Engine bake-off: flipper prototype spec and test protocol

The goal is to choose between Godot and Unity by building the **same** small scene in both,
running both on a real Android phone, and scoring them. The two code bases share every
tuning constant, so differences come from the engine, not from the tuning.

## What the prototype contains

- A 720x1280 portrait field: side walls, angled top corners and inlane slopes that feed two flippers.
- **Auto-flip:** a flipper fires on its own when the ball comes within reach over its blade.
- **Power flip:** hold anywhere on the field to charge (0.6 s; the bar turns orange when full).
  Release with the ball near a flipper to launch it at 2600 px/s. Hits deal 3x damage for 1 s afterwards.
- **3 enemies** with HP that bounce the ball like bumpers, die, and respawn after 2 s.
- **Combo:** every enemy hit adds 1. A drain (the ball falls between the flippers) resets it.
- **3-character party:** each skill gauge fills by 1 per combo hit (needs 12, 20 or 30). Tap the
  character button when it shows READY. Every skill damages all enemies; Ranger also grants 3 s of power.
- **Stress toggle:** fires the ball in a random direction at 4000 px/s every 1.5 s. This tests tunneling.
- **Assist toggle:** an engine-independent fix that gives the ball at least the flipper's surface
  speed. Turn it **off** to judge the engine's own flipper contact.
- **HUD stats:** FPS, physics time (Godot only; on Unity use the Profiler), speed, hits, combo, drains,
  and **TUNNELS** (times the ball ended up outside the walls). Stats are also printed to the log every 10 s.

## Test protocol (do it for each engine)

1. Build a release APK and install it on your phone (see README).
2. **Feel, assist OFF, 5 min:** play normally and use power flips. Note anything that feels floaty,
   sticky, or where the ball passes through a flipper.
3. **Feel, assist ON, 5 min:** same as step 2. If ON feels much better, the engine's kinematic
   contact is weak, and we would keep the assist code forever.
4. **Stress, 5 min:** turn stress ON and leave it running. Write down TUNNELS and the lowest FPS you see.
5. Record the APK size, the time from a code change to running on the phone, and any build friction.

## Scorecard

| Criterion | Weight | Godot | Unity |
|---|---|---|---|
| Ball/flipper feel, assist OFF (1 to 5) | 3 | | |
| Tunnels in 5 min of stress (fewer is better) | 3 | | |
| Lowest FPS during stress | 2 | | |
| Edit to phone iteration time | 2 | | |
| Release APK size (MB) | 1 | | |
| How much you enjoyed working in it (1 to 5) | 2 | | |

Physics behaviour that only shows on device (frame pacing, touch latency) counts more than desktop results.
