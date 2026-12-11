# 0001: Engine choice

- **Status:** proposed: Unity 6. Waiting on Andrey's confirmation.
- **Date:** 2026-12-11

## Context

This is a mobile pinball action RPG (auto-flip, 3-character party, power flips, skills charged
by combo, gacha with in-game currency only). It's a personal and portfolio project.
Android comes first. There is no Mac available, so iOS is later work.

## Facts gathered (checked 2026-12-11)

- **Google Play:** personal developer accounts created after 13 Nov 2023 must run a closed test
  with at least 12 testers opted in for 14 consecutive days before production access.
  Plan to recruit testers about a month before the public release.
  Source: https://support.google.com/googleplay/android-developer/answer/14151465
- **Unity licensing:** Unity Personal is free. The Runtime Fee was cancelled. Pro is required only
  above $200K in annual revenue or funding.
  Source: https://unity.com/products/pricing-updates
- **iOS:** both engines need Xcode to produce an iOS build, which means a Mac. Without one, use a
  cloud Mac build (Unity Build Automation, or CI macOS runners for Godot).
  Source: https://docs.godotengine.org/en/4.6/tutorials/export/exporting_for_ios.html

## Options

| | Godot 4.5+ | Unity 6 |
|---|---|---|
| Cost | Free, MIT | Free under $200K |
| 2D physics at pinball speeds | Unproven here: built-in 2D can tunnel; Box2D or Rapier add-ons exist | Box2D-based, Continuous CCD, widely used |
| Mobile tooling | Good, still maturing | Mature |
| APK size / editor speed | Small / fast | Larger / slower |
| Portfolio signal | Growing | Strongest for game jobs |

## On-device results (Samsung Galaxy A31, 2026-12-11, about 25 s per engine, no input)

| | Unity 6.7 | Godot 4.8 |
|---|---|---|
| Logged FPS | 60, 60 | 30 in the first window (includes loading), then 60 on screen |
| Physics time | not measured (needs the Profiler) | 4.15 to 4.85 ms per frame (0.2 ms on the PC emulator) |
| Tunnels | 0 | 2 (at about 4490 px/s) |
| Max ball speed | 4124 | 4509 |
| First release build | about 4.5 min (IL2CPP) | seconds |

Caveats: the runs are short and had no effects on screen. Godot's physics time counts 2 physics ticks per
rendered frame, and Unity's number wasn't captured, so the physics row is not like for like.
Both balls reached stress-level speeds without the stress toggle. The bumper kick adds energy on every hit,
so the real game needs a speed cap whichever engine is chosen.

## Decision

Proposed: **Unity 6**. Godot tunneled on the real phone even with cast-shape CCD, and fixing that means
swapping in a third-party physics add-on. Unity's Box2D-based 2D physics with Continuous detection held at
similar speeds. Unity also brings mature particle tooling, on-device profiling and the strongest portfolio
signal. What we give up: slower builds, no testing on the PC emulator, and a larger APK.

The feel items on the scorecard are still unscored. If Andrey's play-feel strongly favours Godot, revisit this decision.
