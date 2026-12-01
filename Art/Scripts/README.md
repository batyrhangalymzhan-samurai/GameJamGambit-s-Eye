# Horse art: Blender build scripts

Every model is generated from scratch by a Python script (Blender 5.2, `bpy`). Re-running
a script wipes the open file, rebuilds the asset deterministically (fixed seeds) and writes:

| Output | Where |
|---|---|
| FBX for Unity | `Unity/Assets/_Project/Art/Models/<asset>.fbx` |
| Blender source | `Art/Source/<asset>.blend` |
| Preview (camera from above at 60°, in-game light) | `Art/Source/<asset>_preview.png` |

## Running

```bash
/Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup -P Art/Scripts/build_all.py
```

```bash
/Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup -P Art/Scripts/SM_Tile_Mimic.py -- --theme crypt
```

Options after `--`: `--theme dungeon|crypt|frost`, `--no-render`, `--no-export`, `--no-save`
(the `HORSE_THEME` environment variable also sets the theme). A script can also be opened
in Blender's Text Editor and run with **Run Script**.

Check the exports (re-imports every FBX, exit code 1 on failure):

```bash
/Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup -P Art/Scripts/check_exports.py
```

## Assets

| Script | Objects in the FBX | Tris | Budget |
|---|---|---|---|
| `SM_Tile_Floor.py` | `SM_Tile_Floor_00` whole, soft chips only, single material: the main tile (~70% of the floor); rarer cracked `_01` worn corner, `_02` split, `_03` shattered (one FBX each) | 240 / 210 / 240 / 316 | 200–500 |
| `SM_Tile_Rune.py` | `SM_Tile_Rune` (plate) → `SM_Tile_Rune_Glyph` (raised rune, own mesh + `M_Rune`) | 188 + 112 | 200–500 |
| `SM_Tile_Mimic.py` | `SM_Tile_Mimic` (frame + throat) → `_JawFar`, `_JawNear`, `_Tongue`; take `A_Mimic_Bite` | 1210 | 1–2k |
| `SM_Wall.py` | `SM_Wall`: 1 m modular segment, 1.6 m tall, tiles seamlessly in X | 782 | ≤ 1k |
| `SM_Torch.py` | `SM_Torch` → `SM_Torch_Flame` (separate, pivot at the flame base) | 318 + 72 | ≤ 1k |
| `SM_Knight.py` | `SM_Knight` (empty root) → `SM_Knight_Body` (whole piece); take `A_Knight_Land` | 3344 | 3–5k |
| `Themes_Preview.py` | preview only: the whole set in every theme → `Art/Source/Themes_preview.png` | | |

`horse_art.py` is the shared toolkit (themes/materials, mesh primitives, export, preview).

## Standard

* Metres. Tile 1 × 1 m, 0.3 m thick. Blender is Z-up; a model's front faces **-Y**.
* Pivot at the bottom centre; rotation/scale are identity (nothing to apply). Exception:
  `SM_Torch`'s pivot is its bottom, centred in X, **on the wall plane** in Y (y = 0 is the
  back of the mounting plate). On `SM_Wall` the brick face is 0.25 m in front of the pivot.
* FBX: Apply Scalings = FBX Units Scale, Forward -Z, Up Y, triangulated, flat normals.
  The axis conversion is baked into the data ("Apply Transform"), so every object arrives
  in Unity with a (0, 0, 0) rotation and scale 1. Blender -Y becomes Unity +Z.
* The in-game camera looks along Unity +Z, i.e. toward Blender **-Y**. Previews use that
  view (yaw 0). That is why the rune is drawn with its top at -Y, and why the mimic's
  `JawFar` (the -Y jaw, Unity +Z side) opens wider and shows its teeth to the camera.

## Materials and themes

Materials are named by **role**, never by colour: `M_Stone`, `M_StoneDark` (crack floor,
mortar), `M_Rune`, `M_Flesh`, `M_Throat`, `M_Teeth`, `M_Eye`, `M_Wood`, `M_Metal`, `M_Cloth`,
`M_Flame`, `M_Knight_Body`, `M_Knight_Accent`. Each is a Principled BSDF with base colour + roughness only. Rune, eye and flame
also have emission; metal is metallic. Colours live in `horse_art.THEMES`:

* `dungeon` (default): teal stone and amber runes, matching the in-game "Dusk" palette
* `crypt`: sandstone, mint runes, green fire
* `frost`: pale blue stone, violet runes, blue fire

To change a theme: run with `--theme`, or inside an open `.blend` run
`import horse_art; horse_art.apply_theme("crypt")`. Add a theme by adding a dict with the
same roles. In Unity the role names stay stable, so the FBX materials can be remapped
project-wide (Model importer → Materials → Search and Remap) to per-theme `.mat` assets.

## Mimic animation

`A_Mimic_Bite`: 60 fps, frames 0–24 = 0.4 s: closed → jaws open (f0–8) → hold (f8–10) →
bite snap (f10–13) → rebound (f13–15) → settle closed (f15–24). The tongue lifts and
drops back before the teeth meet. Rigid transform animation on the three children only;
the root is never keyed, so the clip doesn't move the tile. In Unity: Rig → Generic (or
Legacy), Loop Time off.

Closed (first and last frame) the mimic is exactly the rune tile's plate: top 0.300 m,
same outer bevel, inside 1 × 1 × 0.3 m. The jaws rise above it only in frames 1–21.
`check_exports.py` verifies that, and that teeth, tongue and jaws never pass through each
other or the throat over the whole bite.

## Knight

`SM_Knight`: a chess knight 1.24 m tall to the ear tips, head toward -Y (Unity +Z). It's a
spline side profile, extruded with bevels; the flanks are bulged into facets; the muzzle
is narrower than the neck. On top: two ears, an accent mane along the crest (what the
camera behind the hero sees) and accent eyes, all on a turned pedestal with an accent
collar. Pivot is the centre of the pedestal base; the muzzle overhangs it toward -Y.

`A_Knight_Land`: 60 fps, frames 0–9 = 0.15 s: squash (1.14, 1.14, 0.78) at f2 → rebound
(0.95, 0.95, 1.07) at f5 → settle. Keys are on `SM_Knight_Body` only, scaling round the
base. The root `SM_Knight` is never keyed, so game code can move and jump it freely.

## Unity integration notes

* Tiles have their top at y = 0.3 (pivot at the bottom). `RibbonView` currently builds its
  tile strip with the top at y ≈ 0 and marks at y = 0.05, so a tile prefab needs a -0.3
  offset (or the row needs raising).
* `RibbonView.ApplyOverride` assigns **one** material to every renderer of
  `ThemeData.tileModel`. That would flatten the floor's dark crack material and the rune
  glyph to the tile material. Keep per-role materials when wiring these models in.
