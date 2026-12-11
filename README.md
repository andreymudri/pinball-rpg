# pinball-rpg

An original mobile pinball action RPG: auto-flip pinball combat, 3-character parties,
power flips, skills charged by combo, and gacha with in-game currency only.
Android comes first.

## Roadmap

1. **Pick the engine:** done. Unity 6, see [ADR 0001](docs/decisions/0001-engine-choice.md) and [the bake-off spec](docs/prototype-spec.md). The Godot prototype is still in git history.
2. **Combat vertical slice** (current):
   - **2a, structure:** done. Pure combat rules with tests, data files, and the speed cap.
   - **2b, combat loop:** done. power flip levels, enemy attacks against party HP, and a boss with patterns.
   - **2c, feel and effects (this step):** particles, damage numbers, skill cut-ins, and an effects stress test on the A31.
   - **2d, pipeline:** a one-command Android build, and CI running the tests.
3. **Gacha and roster:** banners, rates, pity, earned currency, collection, and 6 to 9 original characters.
4. **v1:** a written v1 checklist, a performance target, save/load, and a bug-fixing pass.

The rules are in [docs/combat-design.md](docs/combat-design.md). Design decisions so far: a fight is lost when party HP hits 0 **or** the time limit runs out.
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
3. Optional: **PinballRpg > Create Default Content** saves the characters, enemies, stage and tuning as assets
   under `Assets/Game/Content`, plus `Assets/Game/Resources/CombatSetup.asset`, which then loads automatically.
   Edit those assets to tune the game without touching code.
4. Tests: install **Test Framework** from the Package Manager if your project doesn't already have it, then go to
   **Window > General > Test Runner > EditMode > Run All**.
5. Android: in **File > Build Profiles**, switch to Android, add your scene, and **Build And Run**.
   Or from the command line: `Unity -batchmode -projectPath unity -executeMethod ProtoBuild.Android -quit`
   builds `build/unity/pinball-proto-unity.apk` from `Assets/Prototype/Main.unity`.

Input uses the legacy Input Manager. If Player Settings > Active Input Handling is set to "Input System Package (New)"
only, set it to **Both**.

`adb logcat | grep -E "combat|perf|TUNNEL"` shows fight results, frame-rate lines every 10 s, and any tunneling.

## Effects performance test (A31)

1. Turn on **Stress** (ball) and **FX stress** (8 bursts and 8 damage numbers every 0.1 s, plus shake). Then tap **Reset min**.
2. Play for 3 minutes, using skills and level 3 power flips.
3. Read `min` on the HUD, or `session_min` in the `[perf]` log lines. **Target: never below 50 FPS.**
   If it dips, note the `particles` count at the time.
