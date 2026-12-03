"""
Rebuild every Horse art asset in one Blender run (same options as the single scripts).

  blender -b -P Art/Scripts/build_all.py [-- --theme crypt --no-render]
"""
import importlib
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.dont_write_bytecode = True
sys.path.insert(0, HERE)

ASSETS = ["SM_Tile_Floor", "SM_Tile_Rune", "SM_Tile_Mimic", "SM_Wall", "SM_Torch", "SM_Knight",
          "SM_Column", "SM_Bridge_Edge", "SM_Sarcophagus",
          "SM_Tile_Soft", "SM_Tile_Mimic_Dream", "SM_Cloud", "SM_Island", "SM_LevelMap",
          "SM_Knight_Hero", "Themes_Preview"]

for name in ASSETS:
    print("\n========== %s ==========" % name)
    module = importlib.import_module(name)
    importlib.reload(module)
    module.main()
