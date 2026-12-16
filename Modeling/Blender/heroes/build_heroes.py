# TidyHero: builds the seven hero figures and exports them for Unity (TidyHero -> Build Tripo Figures bakes them).
#   "C:\Program Files (x86)\Steam\steamapps\common\Blender\blender.exe" -b --factory-startup -P Modeling/Blender/heroes/build_heroes.py -- [names...] [--preview DIR]
# Writes Assets/_TidyHero/Models/Characters/Heroes/<Name>.glb.bytes + <Name>_Palette.png and out/heroes.blend.
import bpy, sys, os, math
HERO_DIR = os.path.dirname(os.path.abspath(__file__)) + os.sep
ROOT = os.path.abspath(os.path.join(HERO_DIR, "..", "..", ".."))
OUT = os.path.join(ROOT, "Assets", "_TidyHero", "Models", "Characters", "Heroes")
g = globals()
for f in ("hero_lib.py", "hero_body.py", "hero_rig.py", "hero_parts.py", "hero_cast.py", "hero_preview.py"):
    exec(open(HERO_DIR + f, encoding="utf-8").read(), g)

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
preview_dir = None
if "--preview" in argv:
    i = argv.index("--preview"); preview_dir = argv[i + 1]; argv = argv[:i] + argv[i + 2:]
want = set(argv)
os.makedirs(OUT, exist_ok=True)
sc = fresh_scene()
roots = []
for name, fn in HEROES:
    if want and name not in want:
        continue
    B, parts, pal, cape_chain = fn(sc)
    arm, mesh, info = finish_hero(sc, B, name, parts, pal, OUT, cape=cape_chain)
    arm['th_root'] = 1
    color_preview(mesh, os.path.join(OUT, name + "_Palette.png"))
    roots.append((name, arm, mesh))
    print("RESULT", info["name"], "tris", info["tris"], "verts", info["verts"], "swatches", len(info["swatches"]))
row(sc, [r[1] for r in roots], spacing=1.5)
os.makedirs(os.path.join(HERO_DIR, "out"), exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERO_DIR, "out", "heroes.blend"))
if preview_dir:
    for name, arm, mesh in roots:
        print("PREVIEW", sheet(sc, arm, mesh, os.path.join(preview_dir, "sheet_" + name)))
    for f in preview(sc, os.path.join(preview_dir, "heroes"), views=('front',), res=(2600, 800), ortho=2.4, spacing=1.5):
        print("PREVIEW", f)
