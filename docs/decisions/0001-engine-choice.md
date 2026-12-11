# 0001: Engine choice

- **Status:** open. Decide after running the prototypes in `docs/prototype-spec.md`.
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

## Decision

To be filled in from the scorecard.
