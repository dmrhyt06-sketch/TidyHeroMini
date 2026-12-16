# Rig (Mixamo bone names, so the game's TripoSkin retargets it), skin weights, palette texture and glTF export.
import os
import json
from mathutils.kdtree import KDTree

PFX = "mixamorig:"


def bone_layout(B, cape=None):
    """name -> (head, tail, parent). cape = dict(top_r, top_l, len) for the two cape / scarf chains, or None."""
    L = {}
    def add(n, h, t, p):
        L[n] = (V(h), V(t), p)
    add("Hips", B.hips_p, B.spine_p, None)
    add("Spine", B.spine_p, B.spine1_p, "Hips")
    add("Spine1", B.spine1_p, B.spine2_p, "Spine")
    add("Spine2", B.spine2_p, B.neck_p, "Spine1")
    add("Neck", B.neck_p, B.head_p, "Spine2")
    add("Head", B.head_p, V((0, 0.0, B.head_top)), "Neck")
    add("HeadTop_End", V((0, 0, B.head_top)), V((0, 0, B.head_top + 0.08)), "Head")
    for side in ('Left', 'Right'):
        a = B.arm[side]
        d = a['dir']
        add(side + "Shoulder", a['clav'], a['sh'], "Spine2")
        add(side + "Arm", a['sh'], a['el'], side + "Shoulder")
        add(side + "ForeArm", a['el'], a['wr'], side + "Arm")
        add(side + "Hand", a['wr'], a['wr'] + d * 0.07 * B.hand, side + "ForeArm")
        k1 = a['wr'] + d * 0.085 * B.hand
        add(side + "HandMiddle1", k1, k1 + d * 0.03 + FWD * 0.012, side + "Hand")
        k2 = k1 + d * 0.03 + FWD * 0.012
        add(side + "HandMiddle2", k2, k2 + d * 0.01 + FWD * 0.03, side + "HandMiddle1")  # curls to the palm (front)
        sfx = "_L" if side == 'Left' else "_R"
        add("TH_Fist" + sfx, a['wr'], a['wr'] + d * 0.05, side + "Hand")
        add("TH_OpenHand" + sfx, a['wr'], a['wr'] + d * 0.05, side + "Hand")
        add("TH_RelaxHand" + sfx, a['wr'], a['wr'] + d * 0.05, side + "Hand")
        l = B.leg_[side]
        add(side + "UpLeg", l['hip'], l['knee'], "Hips")
        add(side + "Leg", l['knee'], l['ankle'], side + "UpLeg")
        ball = V((l['ankle'].x, l['toe'].y * 0.55 + l['ankle'].y * 0.45, 0.03))
        add(side + "Foot", l['ankle'], ball, side + "Leg")
        add(side + "ToeBase", ball, l['toe'], side + "Foot")
    if cape:
        for sfx, top in (("R", cape['top_r']), ("L", cape['top_l'])):
            p = "Spine2"
            seg = cape['len'] / 3.0
            back = cape.get('back', 0.02)
            for k in range(3):
                h = V(top) + V((0, back * k, -seg * k))
                t = V(top) + V((0, back * (k + 1), -seg * (k + 1)))
                add("TH_Cape_%s%d" % (sfx, k), h, t, p)
                p = "TH_Cape_%s%d" % (sfx, k)
    return L


def build_armature(sc, name, layout):
    arm = bpy.data.armatures.new(name)
    ob = link(sc, bpy.data.objects.new(name, arm))
    vl = sc.view_layers[0]
    for o in sc.objects:
        o.select_set(False, view_layer=vl)
    vl.objects.active = ob
    ob.select_set(True, view_layer=vl)
    bpy.ops.object.mode_set(mode='EDIT')
    eb = {}
    for n, (h, t, p) in layout.items():
        b = arm.edit_bones.new(PFX + n)
        b.head = h
        b.tail = t
        b.roll = 0.0
        eb[n] = b
    for n, (h, t, p) in layout.items():
        if p:
            eb[n].parent = eb[p]
            eb[n].use_connect = False
    bpy.ops.object.mode_set(mode='OBJECT')
    return ob

# ------------------------------------------------------------------------------------------------ weights

def seg_dist(p, a, b):
    ab = b - a
    L2 = ab.length_squared
    t = 0.0 if L2 < 1e-12 else max(0.0, min(1.0, (p - a).dot(ab) / L2))
    return (p - (a + ab * t)).length, t


class Skinner:
    """Smooth skin weights by distance to each bone's SURFACE (axis distance minus the part's radius), soft-min blended
    over tau; torso bones measure against an elliptic cross-section so the chest side never follows the arm."""

    def __init__(self, B, layout, tau=0.022):
        self.B = B
        self.L = layout
        self.tau = tau
        r0, r1, r2 = B.armr
        t0, t1, t2 = B.legr
        self.limb = {}
        for side in ('Left', 'Right'):
            self.limb[side + "Arm"] = (r0 + r1) * 0.5
            self.limb[side + "ForeArm"] = (r1 + r2) * 0.5
            self.limb[side + "UpLeg"] = t0 * 0.9
            self.limb[side + "Leg"] = (t0 * 0.66 + t2) * 0.5
            self.limb[side + "Foot"] = B.foot[2] * 0.5
        self.limb["Neck"] = 0.05 * B.neckr
        self.limb["Head"] = B.headw * 0.42
        self.torso = ["Hips", "Spine", "Spine1", "Spine2"]
        self.bones = self.torso + ["Neck", "Head"] + [s + n for s in ('Left', 'Right') for n in ("Arm", "ForeArm", "UpLeg", "Leg", "Foot")]

    def torso_r(self, z):
        B = self.B
        cw, cd, ch = B.chest
        pts = [(B.hip_z - 0.05, B.hips[0] * 0.5, B.hips[1] * 0.5), (B.hip_z + 0.08, B.hips[0] * 0.5, B.hips[1] * 0.5),
               (B.spine_p.z + 0.02, B.waist[0] * 0.5, B.waist[1] * 0.5), (B.sh_z - ch * 0.42, cw * 0.5, cd * 0.5),
               (B.sh_z + 0.02, cw * 0.4, cd * 0.4)]
        if z <= pts[0][0]:
            return pts[0][1], pts[0][2]
        for i in range(len(pts) - 1):
            if z <= pts[i + 1][0]:
                t = (z - pts[i][0]) / (pts[i + 1][0] - pts[i][0])
                return pts[i][1] + (pts[i + 1][1] - pts[i][1]) * t, pts[i][2] + (pts[i + 1][2] - pts[i][2]) * t
        return pts[-1][1], pts[-1][2]

    def weights(self, p):
        p = V(p)
        ds = {}
        for n in self.bones:
            h, t, _ = self.L[n]
            d, u = seg_dist(p, h, t)
            if n in self.torso:
                wx, wy = self.torso_r(p.z)
                e = math.sqrt((p.x / wx) ** 2 + (p.y / wy) ** 2)
                ax = V((p.x, p.y, 0)).length
                dd = max(0.0, (e - 1.0)) * min(wx, wy) if ax > 1e-6 else 0.0
                # axial distance beyond the bone's ends still counts
                along = 0.0
                if u <= 0.0 or u >= 1.0:
                    along = abs((p - (h if u <= 0 else t)).dot((t - h).normalized()))
                d = math.hypot(dd, along)
            else:
                d = max(0.0, d - self.limb.get(n, 0.03))
            ds[n] = d
        # the legs never weigh the far side, the arms only beyond the armpit line
        dmin = min(ds.values())
        w = {n: math.exp(-(d - dmin) / self.tau) for n, d in ds.items() if d - dmin < 5 * self.tau}
        top = sorted(w.items(), key=lambda kv: -kv[1])[:4]
        s = sum(v for _, v in top)
        return [(n, v / s) for n, v in top if v / s > 0.01]


def assign_weights(ob, arm_ob, ranges, skinner, body_ref=None):
    """ranges: list of (mode, start, count). Modes: 'skin', 'copy' (from the nearest skinned body vertex), 'rigid:<bone>',
    'cape:<len>' (the two cape chains by height + side), 'blend:<boneA>:<boneB>:<z0>:<z1>'."""
    me = ob.data
    vg = {}
    def G(n):
        if n not in vg:
            vg[n] = ob.vertex_groups.new(name=PFX + n)
        return vg[n]
    for b in arm_ob.data.bones:
        G(b.name[len(PFX):])
    mw = ob.matrix_world
    # skin pass first (copy reads it back)
    skinw = {}
    for mode, start, count in ranges:
        if mode != 'skin':
            continue
        for i in range(start, start + count):
            ws = skinner.weights(mw @ me.vertices[i].co)
            skinw[i] = ws
            for n, w in ws:
                G(n).add([i], w, 'REPLACE')
    kd = None
    if skinw:
        kd = KDTree(len(skinw))
        for i in skinw:
            kd.insert(mw @ me.vertices[i].co, i)
        kd.balance()
    for mode, start, count in ranges:
        if mode == 'skin':
            continue
        for i in range(start, start + count):
            p = mw @ me.vertices[i].co
            if mode == 'copy':
                _, j, _ = kd.find(p)
                ws = skinw[j]
            elif mode.startswith('rigid:'):
                ws = [(mode[6:], 1.0)]
            elif mode.startswith('cape'):
                ws = cape_weights(p, skinner.L)
            elif mode == 'skirt':
                ws = skirt_weights(p, skinner)
            elif mode.startswith('blend:'):
                _, a, b, z0, z1 = mode.split(':')
                t = max(0.0, min(1.0, (p.z - float(z0)) / (float(z1) - float(z0))))
                ws = [(a, 1 - t), (b, t)] if 0 < t < 1 else [(a if t <= 0 else b, 1.0)]
            else:
                ws = skinner.weights(p)
            for n, w in ws:
                if w > 0.001:
                    G(n).add([i], w, 'REPLACE')
    mod = ob.modifiers.new("Armature", 'ARMATURE')
    mod.object = arm_ob
    ob.parent = arm_ob


def cape_weights(p, L):
    """Cape / scarf vertex: along the chain by height, between the R and L chains by x (right = -x), the top band
    held by the chest."""
    out = {}
    for sfx, side_w in (("R", smoothstep(0.04, -0.04, p.x)), ("L", smoothstep(-0.04, 0.04, p.x))):
        if side_w <= 0.001:
            continue
        chain = ["TH_Cape_%s%d" % (sfx, k) for k in range(3)]
        h0 = L[chain[0]][0]
        tails = [L[c][1] for c in chain]
        seg = (h0.z - tails[-1].z) / 3.0
        q = (h0.z - p.z) / seg      # 0 at the top, 3 at the hem
        hold = smoothstep(0.12, 0.0, q)           # top band stays on the chest
        q = max(0.0, min(2.999, q - 0.5))
        i0 = int(q)
        a = q - i0
        def put(n, w):
            out[n] = out.get(n, 0.0) + w
        put("Spine2", side_w * hold)
        put(chain[i0], side_w * (1 - hold) * (1 - a))
        if i0 + 1 < 3:
            put(chain[i0 + 1], side_w * (1 - hold) * a)
        else:
            put(chain[i0], side_w * (1 - hold) * a)
    top = sorted(out.items(), key=lambda kv: -kv[1])[:4]
    s = sum(v for _, v in top)
    return [(n, v / s) for n, v in top]


def skirt_weights(p, sk):
    """Short skirts / tunic hems: held by the hips at the waist, the lower edge shares in the thigh of its side (never
    split to the other leg: no web between the knees)."""
    B = sk.B
    t = max(0.0, min(1.0, (B.hip_z + 0.08 - p.z) / 0.32))
    side = 'Left' if p.x > 0 else 'Right'
    k = 0.55 * t * smoothstep(0.0, 0.05, abs(p.x))
    return [(n, w) for n, w in (("Hips", 1.0 - k), (side + "UpLeg", k)) if w > 0.001]


def smoothstep(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a))) if b != a else 0.0
    return t * t * (3 - 2 * t)

# ------------------------------------------------------------------------------------------------ palette texture + UVs

GRID = 16
CELL = 8


def bake_palette(ob, pal, png_path):
    """One swatch per material (a 16 x 16 grid of 8 px cells); every face's UVs go to its material's swatch centre.
    RGB = colour (sRGB), A = 1 - glow. Leaves the object with no materials."""
    names = [m.name[3:] for m in ob.data.materials]
    order = []
    for n in names:
        if n not in order:
            order.append(n)
    size = GRID * CELL
    img = bpy.data.images.get("TH_Palette_tmp")
    if img:
        bpy.data.images.remove(img)
    img = bpy.data.images.new("TH_Palette_tmp", size, size, alpha=True)
    px = [0.0] * (size * size * 4)
    for i, n in enumerate(order):
        c = pal.cols[n]
        cx, cy = i % GRID, i // GRID
        for y in range(cy * CELL, cy * CELL + CELL):
            for x in range(cx * CELL, cx * CELL + CELL):
                k = (y * size + x) * 4
                px[k:k + 4] = [c[0], c[1], c[2], c[3]]
    # (colour space / alpha mode changes regenerate the buffer: set nothing after the pixels)
    img.pixels.foreach_set(px)
    img.update()
    img.filepath_raw = png_path
    img.file_format = 'PNG'
    img.save()
    bpy.data.images.remove(img)
    me = ob.data
    uvl = me.uv_layers.get("UVMap") or me.uv_layers.new(name="UVMap")
    for p in me.polygons:
        n = names[p.material_index]
        i = order.index(n)
        u = ((i % GRID) + 0.5) / GRID
        v = ((i // GRID) + 0.5) / GRID
        for li in p.loop_indices:
            uvl.data[li].uv = (u, v)
    me.materials.clear()
    return order


def finish_hero(sc, B, name, parts, pal, out_dir, cape=None, root_x=0.0):
    """Joins the parts (each tagged with o['wmode']), bakes the palette, rigs, weights and exports
    <out_dir>/<name>.glb.bytes + <name>_Palette.png. Returns (armature, mesh, info)."""
    ranges = []
    mesh = join(sc, parts, name + "_Mesh", ranges)
    order = bake_palette(mesh, pal, os.path.join(out_dir, name + "_Palette.png"))
    layout = bone_layout(B, cape)
    arm = build_armature(sc, name + "_Rig", layout)
    assign_weights(mesh, arm, ranges, Skinner(B, layout))
    glb = os.path.join(out_dir, name + ".glb")
    export_glb(sc, arm, mesh, glb)
    dst = glb + ".bytes"
    if os.path.exists(dst):
        os.remove(dst)
    os.replace(glb, dst)
    info = {"name": name, "tris": tris(mesh), "verts": len(mesh.data.vertices), "swatches": order, "bones": len(layout)}
    info_dir = os.path.join(os.path.dirname(os.path.abspath(HERO_DIR)), "heroes", "out") if 'HERO_DIR' in globals() else out_dir
    os.makedirs(info_dir, exist_ok=True)
    with open(os.path.join(info_dir, name + "_info.json"), "w", encoding="utf-8") as f:
        json.dump(info, f, indent=1)
    arm.location.x = root_x
    return arm, mesh, info


def export_glb(sc, arm_ob, mesh_ob, path):
    vl = sc.view_layers[0]
    for o in sc.objects:
        o.select_set(False, view_layer=vl)
    arm_ob.select_set(True, view_layer=vl)
    mesh_ob.select_set(True, view_layer=vl)
    vl.objects.active = arm_ob
    bpy.ops.export_scene.gltf(filepath=path, export_format='GLB', use_selection=True, export_skins=True,
                              export_animations=False, export_morph=False, export_yup=True, export_texcoords=True,
                              export_normals=True, export_materials='NONE', export_influence_nb=4,
                              export_all_influences=False, export_def_bones=False, export_apply=False,
                              export_rest_position_armature=True)
