# pinball-rpg

An original mobile pinball action RPG: auto-flip pinball combat, 3-character parties,
power flips, skills charged by combo, and gacha with in-game currency only.
Android comes first.

## Roadmap

1. **Pick the engine** (current): the same flipper prototype in Godot and Unity, scored on a real phone.
   See [docs/prototype-spec.md](docs/prototype-spec.md) and [docs/decisions/0001-engine-choice.md](docs/decisions/0001-engine-choice.md).
2. **Combat vertical slice:** one stage with full combat, waves, and a boss. Characters are defined as data.
3. **Gacha and roster:** banners, rates, pity, earned currency, collection, and 6 to 9 original characters.
4. **v1:** a written v1 checklist, tests for the combat simulation, a performance target, save/load, and a bug-fixing pass.

## Running the prototypes

Both prototypes build their scene in code, so there is nothing to wire up in the editor.

### Godot (4.5 or newer)

1. Open the Godot editor, choose **Import**, and select `godot/project.godot`.
2. Press **F5** to run it on desktop. The mouse acts as touch.
3. Android: **Editor > Manage Export Templates**, install them, then **Project > Export > Add > Android**.
   Point Godot at your Android SDK and a debug keystore, then use **Remote Debug / One-click deploy**
   with the phone on USB (USB debugging on).

### Unity (Unity 6)

1. In Unity Hub choose **Add > Add project from disk**, select the `unity/` folder, and open it with Unity 6.
2. Open any scene (a new empty one is fine), save it as `Assets/Prototype/Main.unity`, and press **Play**.
   The prototype spawns itself.
3. Android: install the Android Build Support module in Hub. In **File > Build Profiles**, switch to Android,
   add `Main.unity`, set orientation to Portrait in Player Settings, then **Build And Run** with the phone on USB.

Logs: `adb logcat | grep proto` shows the stats line every 10 s on both engines.
