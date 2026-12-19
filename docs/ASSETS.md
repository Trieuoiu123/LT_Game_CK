# Asset provenance

All artwork/audio actually referenced by the runtime is checked into the repository. No paid Unity Asset Store package, external asset downloader or account is required at runtime.

| Files | Creator / source | License | Usage |
|---|---|---|---|
| `Resources/Art/kenney_*.png` | Kenney Vleugels, [Tower Defense (Top-Down)](https://kenney.nl/assets/tower-defense-top-down); downloaded from [author-attributed OpenGameArt distribution](https://opengameart.org/content/tower-defense-top-down) | CC0; original `Kenney-License.txt` alongside artwork | Tree canopy, shrubs, rocks, vehicles/drones, flame, projectile glint |
| `Resources/Art/{thorn,frost,bloom,bomb,poison,ancient}.png` | Original programmatic illustrations created for this project | CC0 dedication below | Distinct plant silhouettes and Ancient Tree |
| `Resources/Fonts/GuardianSans.ttf` | Noto Sans Regular, [Noto fonts](https://github.com/notofonts/noto-fonts/tree/main/hinted/ttf/NotoSans) | SIL OFL 1.1; bundled `OFL.txt` | Vietnamese UI typography. Filename alias only; the font is unmodified. |
| `Resources/Audio/*.wav` | Original synthesized ambient chord bed and feedback cues created for this project | CC0 dedication below | Looping ambient bed, planting, enemy destruction, wave start |

Downloaded 2026-11-17. The Kenney download contains a CC0 license with personal/commercial use permission. Selected images keep their original pixels; filenames map directly to the original `towerDefense_tileNNN.png`. The official site returned HTTP 403 in this environment, so the listed OpenGameArt distribution was used. The original archive is not required in the repository.

## Art direction

A dark jade forest, muted ochre routes, warm gold for economy/traps, cool cyan for frost and soft lilac for poison. Original plant art uses clear silhouettes and transparent backgrounds to sit beside Kenney's simple overhead shapes. UI distinguishes traps from normal pads and communicates lock/cooldown states numerically.

**Quality status:** file integrity, transparency, dimensions and references were checked; final in-engine composition, animation, legibility and sound mix still need review in Unity. Upgrade levels currently increase scale and pip markers; they do not have three separate animated sprite sets. One ambient musical bed is shared across levels. Those are art-polish tasks, not finished bespoke campaign art/audio.

## Original asset dedication

To the extent possible under law, the original plant/tree illustrations and synthesized WAV audio created for this repository are dedicated to the public domain under [CC0 1.0 Universal](https://creativecommons.org/publicdomain/zero/1.0/). This dedication does not alter third-party font or Kenney licenses. The project name and source document are not included in this dedication.

## Nocturne visual revision

Original CC0 procedural artwork now replaces the six plant/tree sprites and adds nine industrial enemy sprites (`enemy_*.png`) plus `dark-forest.jpg`. The new direction uses angular silhouettes, weathered metal, root/stone bases, restrained cyan and amber illumination, and no cartoon eyes on the towers. These assets are shared by Unity and BrowserDemo. Original dedicated assets retain the CC0 dedication above; Kenney artwork still used for rocks/flames remains under its bundled license.

## Painted turret atlas

`turrets-painted.png` is an original AI-generated transparent 2172×724 atlas made for this project, replacing the five procedural plant sprites in browser and Unity rendering. It is not a third-party asset pack and is not represented as human-painted or as a copy of the reference illustration. Browser Canvas, CSS and Unity IMGUI select one of five equal source regions at runtime; the original PNG is preserved. Individual upgrade/attack animation frames are not included.

`battlefield-painted.png` is an original AI-generated enchanted forest environment with an unobstructed center, used as the browser battlefield and menu backdrop. Runtime waypoint roads and tower pads are drawn over it so gameplay still uses actual route data.

## Visual & VFX polish pass (2026-12-18)

- `Resources/Art/battlefield-painted.png`: Converted from the browser asset to RGBA (`1691×930`) and shared directly with the Unity runtime so Unity and BrowserDemo share the same painted forest arena.
- `Resources/Art/ancient.png` & `BrowserDemo/wwwroot/assets/ancient.png`: Replaced the earlier geometric tree placeholder with an AI-generated, flood-fill matted `512×512` RGBA painted Ancient Mother Tree matching `turrets-painted.png`.
- `Resources/Art/enemy_*.png` & `BrowserDemo/wwwroot/assets/enemy_*.png`: Replaced all nine flat geometric enemy placeholders (`enemy_scout`, `enemy_lumber`, `enemy_drone`, `enemy_bulldozer`, `enemy_jammer` at `256×256` RGBA; `enemy_heavy`, `enemy_toxic`, `enemy_fire`, `enemy_titan` at `384×384` RGBA) with cohesive painted industrial logging robots and bosses.
- `Resources/Art/props-painted.png` & `BrowserDemo/wwwroot/assets/props-painted.png`: Original AI-generated `1024×512` RGBA 4×2 sheet of painted forest props (mossy boulders, rune pillars, gnarled stumps, glowing mushrooms, ferns, canopies, stone portal arch, and corrupted violet crystal/sludge patch).
- `Resources/Art/fx-spritesheet.png` & `BrowserDemo/wwwroot/assets/fx-spritesheet.png`: Programmatically generated `1024×1024` RGBA 4×4 animation sprite sheet (Row 0: 4-frame flickering wildfire, Row 1: 4-frame Bomb explosion, Row 2: 4-frame Frost crystal shatter, Row 3: 4-frame Poison splash).
- Procedural UI/HUD textures (`GuardianVfx.cs`): Runtime-generated anti-aliased rings, soft contact shadow discs, rounded Nature/Forest panel frames, star icons, ice-crystal root badge, armor shield badge, and Sinh Khí orb.
