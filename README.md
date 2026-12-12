# pinball-rpg

An original mobile pinball action RPG: auto-flip pinball combat, 3-character parties,
power flips, skills charged by combo, and gacha with in-game currency only.
Android comes first.

## Roadmap

1. **Pick the engine:** done. Unity 6, see [ADR 0001](docs/decisions/0001-engine-choice.md) and [the bake-off spec](docs/prototype-spec.md). The Godot prototype is still in git history.
2. **Combat vertical slice** (current):
   - **2a, structure:** done. Pure combat rules with tests, data files, and the speed cap.
   - **2b, combat loop:** done. power flip levels, enemy attacks against party HP, and a boss with patterns.
   - **2c, feel and effects:** done. particles, damage numbers, skill cut-ins, and an effects stress test on the A31.
   - **2d, pipeline (this step):** a one-command Android build, and CI running the tests.
3. **Gacha and roster:** banners, rates, pity, earned currency, collection, and 6 to 9 original characters.
4. **v1:** a written [v1 checklist](docs/v1-checklist.md), a performance target, save/load, and a bug-fixing pass.

The rules are in [docs/combat-design.md](docs/combat-design.md). Art slots and how to drop in real art: [docs/art-spec.md](docs/art-spec.md). Design decisions so far: a fight is lost when party HP hits 0 **or** the time limit runs out.
There are no elements or damage types in v1.

## Project layout (`unity/Assets/Game`)

| Folder | What lives there |
|---|---|
| `Core/` | Pure C# combat rules (damage, combo, gauges, HP, clock, outcome). No UnityEngine, fully unit-tested. |
| `Data/` | ScriptableObject types: `CharacterDef`, `EnemyDef`, `StageDef`, `PhysicsTuning`, `CombatSetup`, plus built-in defaults. |
| `Runtime/` | MonoBehaviours: `GameRoot` (entry), `CombatDirector`, `BallController`, `FlipperController`, `EnemyUnit`, `PowerFlipInput`, `CombatHud`. |
| `Editor/` | The **PinballRpg > Create Default Content** menu. |
| `Tests/EditMode/` | NUnit tests for `Core/`. |

All gameplay values are in field pixels (720x1280, y down). `PxSpace` converts them to Unity units.

## Running it (Unity 6)

1. Open the `unity/` folder in Unity Hub with Unity 6.
2. Open any scene (an empty one is fine) and press **Play**. `GameRoot` spawns itself and uses the built-in content.
   You start on **Home** (Battle), with **Summon**, **Collection** and **Party** tabs. A new profile has the 3 starters and 3000 glimmer.
3. Optional: **PinballRpg > Create Default Content** saves the characters, enemies, stage and tuning as assets
   under `Assets/Game/Content`, plus `Assets/Game/Resources/CombatSetup.asset`, which then loads automatically.
   Edit those assets to tune the game without touching code.
4. Tests: install **Test Framework** from the Package Manager if your project doesn't already have it, then go to
   **Window > General > Test Runner > EditMode > Run All**.
5. Android: **PinballRpg > Build Android APK** (or the development variant, which lets the Profiler attach), or from a terminal:
   - Windows: `.\scripts\build-android.ps1` (add `-Dev` for a development build)
   - macOS/Linux: `UNITY=/path/to/Unity scripts/build-android.sh [--dev]`

   Either one writes `build/android/pinball-rpg.apk` (arm64, IL2CPP) and prints the `adb install` command.
   The old bake-off build is still available: `-executeMethod ProtoBuild.Android`.
6. Play Store release (signed `.aab`): see [docs/release.md](docs/release.md).

Input uses the legacy Input Manager. If Player Settings > Active Input Handling is set to "Input System Package (New)"
only, set it to **Both**.

`adb logcat | grep -E "combat|perf|TUNNEL"` shows fight results, frame-rate lines every 10 s, and any tunneling.

## Effects performance test (A31)

1. Turn on **Stress** (ball) and **FX stress** (8 bursts and 8 damage numbers every 0.1 s, plus shake). Then tap **Reset min**.
2. Play for 3 minutes, using skills and level 3 power flips.
3. Read `min` on the HUD, or `session_min` in the `[perf]` log lines. **Target: never below 50 FPS.**
   If it dips, note the `particles` count at the time.
4. Also read `hitch` and `worst` (HUD) or `hitch20`, `slow30` and `worst_ms` (log). A low `min` with a handful of
   hitches is a one-off spike, such as GC or a first-time load. Hundreds of slow frames mean sustained lag.
5. The log also has `gui_ms`, `fx_ms` and `sim_ms`: average CPU time per frame in the HUD, effects and combat code.
   If they add up to much less than the frame time (1000 / fps), the cost is in rendering or the GPU.
6. `[perf2]` lines give Unity's own `main_ms`, `render_ms` and `gpu_ms` (development builds), the number of GC runs and
   the battery temperature. Each frame over 50 ms also logs a `[hitch]` line (up to 5 every 10 s) with that frame's split
   and whether a GC ran. If slowdowns grow with `temp_c`, the phone is throttling. Let it cool before comparing runs.

## CI

`.github/workflows/ci.yml` runs on every PR and on pushes to `main`:

- **Core rules tests (.NET):** compiles `Assets/Game/Core` and the EditMode tests with plain .NET (`tools/core-tests`)
  and runs them. It needs no Unity licence. Run it locally with `dotnet test tools/core-tests`.
- **Unity EditMode tests:** run through GameCI only when the repo has a `UNITY_LICENSE` secret (plus `UNITY_EMAIL`
  and `UNITY_PASSWORD`). Otherwise the job is skipped with a notice. To enable it, follow GameCI's activation guide for a
  Personal licence, then add the three values under **Settings > Secrets and variables > Actions**.

