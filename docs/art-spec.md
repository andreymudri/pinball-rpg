# Art slots

Every character currently uses a generated placeholder portrait: a gradient in their colour, a silhouette shape,
and a frame tinted by rarity (`Runtime/PortraitFactory.cs`). Real art replaces it without code changes.

## Character portrait

| | |
|---|---|
| Size | 512x512 px PNG, sRGB, transparent background allowed |
| Framing | Bust or waist-up, centred, head in the top third. Keep 24 px clear at the edges; the UI draws the rarity frame there. |
| Import settings | Texture Type: Sprite (2D and UI). Max Size 512. Compression: ASTC 6x6 (Android). Generate Mip Maps off. |
| Where it goes | `Assets/Game/Art/Portraits/<character id>.png`, then drag it into the **Portrait** field of the character's `CharacterDef` asset |

Run **PinballRpg > Create Default Content** once first, so each character exists as an editable asset under `Assets/Game/Content/Characters`.

## Planned slots (not wired yet)

- **Field sprite:** 128x128 px of the character's in-battle icon, used on the skill buttons. It will be `CharacterDef.icon`.
- **Skill cut-in:** 1024x256 px, a horizontal banner behind the skill name. It will be `SkillDef.cutIn`.
- **Enemies:** 256x256 px per `EnemyDef`, and 512x512 px for bosses.

## Rules

- All art must be original or properly licensed for this project. Do not use or trace characters, logos, or assets from existing games.
- Keep each character's main colour close to `CharacterDef.color`, because the UI uses it for buttons and cut-ins.
