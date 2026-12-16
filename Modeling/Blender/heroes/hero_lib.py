# TidyHero hero figures, built in Blender by code (run through the Blender MCP socket or `blender -b -P build_heroes.py`).
# Shared toolkit: skeleton from proportions, metaball body, face, hands, region shells, palette texture, rig + weights,
# glTF export. Units metres, Z up, the figure faces -Y, its RIGHT side is -X (Blender's convention, so "Right" bones
# sit at -X; the Unity reader mirrors x and the figure faces +Z with its right at +X).
import bpy, bmesh, math
from mathutils import Vector, Matrix, Quaternion

V = Vector
UP = V((0, 0, 1))
FWD = V((0, -1, 0))

# ------------------------------------------------------------------------------------------------ scene

def fresh_scene():
    """The current scene, emptied (the build runs in a background Blender: `blender -b -P build_heroes.py`)."""
    sc = bpy.context.scene
    for o in list(sc.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for coll in (bpy.data.meshes, bpy.data.metaballs, bpy.data.armatures, bpy.data.materials, bpy.data.images, bpy.data.curves):
        for d in list(coll):
            if d.users == 0:
                coll.remove(d)
    return sc


def link(sc, obj):
    sc.collection.objects.link(obj)
    return obj


def hexcol(h, a=1.0):
    h = h.lstrip('#')
    return (int(h[0:2], 16) / 255.0, int(h[2:4], 16) / 255.0, int(h[4:6], 16) / 255.0, a)

# ------------------------------------------------------------------------------------------------ proportions

class Body:
    """Joint positions from a few proportions. Feet at z = 0."""

    def __init__(self, **k):
        self.height = k.get('height', 1.85)           # top of the skull (no hair)
        self.head = k.get('head', 0.30)               # skull height
        self.headw = k.get('headw', 0.21)             # skull width
        self.neck = k.get('neck', 0.06)
        self.shoulder = k.get('shoulder', 0.42)       # shoulder joint spread
        self.chest = k.get('chest', (0.38, 0.24, 0.30))  # torso ellipsoid width, depth, height
        self.waist = k.get('waist', (0.27, 0.19))
        self.hips = k.get('hips', (0.33, 0.21))
        self.leg = k.get('leg', 0.47)                 # hip joint height / height
        self.legr = k.get('legr', (0.085, 0.065, 0.05))  # thigh, calf, ankle radius
        self.armr = k.get('armr', (0.055, 0.047, 0.038))  # shoulder/upper, elbow, wrist radius
        self.arml = k.get('arml', (0.27, 0.25))
        self.hand = k.get('hand', 1.0)
        self.foot = k.get('foot', (0.24, 0.095, 0.08))  # length, width, height
        self.delt = k.get('delt', 0.075)              # deltoid ball radius
        self.pecs = k.get('pecs', 0.08)
        self.female = k.get('female', False)
        self.belly = k.get('belly', 0.0)
        self.armdir = k.get('armdir', (0.616, -0.788))   # A-pose (the game rig's rest)
        self.legspread = k.get('legspread', 0.095)
        self.trap = k.get('trap', 1.0)
        self.jaw = k.get('jaw', 1.0)
        self.neckr = k.get('neckr', 1.0)
        self.nose = k.get('nose', 1.0)
        self.face = k.get('face', {})          # crown, jaww, cleft, nose_len, nose_w, cheek, brow, ears
        self.compute()

    def compute(self):
        H = self.height
        self.head_top = H
        self.head_c = V((0, 0, H - self.head * 0.5))
        self.chin_z = H - self.head * 0.98
        self.neck_top = V((0, 0.005, self.chin_z + 0.04))
        self.sh_z = self.chin_z - self.neck
        self.hip_z = H * self.leg
        hz = self.hip_z
        self.hips_p = V((0, 0, hz + 0.05))
        torso = self.sh_z - self.hips_p.z
        self.spine_p = V((0, 0.0, self.hips_p.z + torso * 0.22))
        self.spine1_p = V((0, 0.0, self.hips_p.z + torso * 0.45))
        self.spine2_p = V((0, 0.005, self.hips_p.z + torso * 0.66))
        self.neck_p = V((0, 0.01, self.sh_z + 0.02))
        self.head_p = self.neck_top.copy()
        ad = V((self.armdir[0], 0, self.armdir[1])).normalized()
        self.arm = {}
        for side, s in (('Left', 1), ('Right', -1)):
            d = V((ad.x * s, 0, ad.z))
            sh = V((self.shoulder * 0.5 * s, 0.0, self.sh_z - 0.03))
            el = sh + d * self.arml[0]
            wr = el + d * self.arml[1]
            clav = V((0.03 * s, 0.0, self.sh_z - 0.0))
            self.arm[side] = dict(clav=clav, sh=sh, el=el, wr=wr, dir=d)
        self.leg_ = {}
        # legs always stand apart: thighs that touched merged into one blob down to the knees
        spread = max(self.legspread, self.legr[0] * 1.22)
        for side, s in (('Left', 1), ('Right', -1)):
            hip = V((spread * s, 0, hz))
            ankle = V(((spread + 0.03) * s, 0.012, self.foot[2] + 0.02))
            knee = (hip + ankle) * 0.5 + V((0.012 * s, -0.018, 0))
            toe = V((ankle.x + 0.004 * s, ankle.y - self.foot[0] * 0.62, 0.035))
            self.leg_[side] = dict(hip=hip, knee=knee, ankle=ankle, toe=toe)

# ------------------------------------------------------------------------------------------------ metaballs

SURF = 0.575   # a lone stiffness-2 ball's surface sits at ~0.575 r (threshold 0.6)


class MB:
    """One metaball object = one blended part; helpers take SURFACE radii."""

    def __init__(self, sc, name, res=0.011):
        self.data = bpy.data.metaballs.new(name)
        self.data.resolution = res
        self.data.render_resolution = res
        self.data.threshold = 0.6
        self.obj = link(sc, bpy.data.objects.new(name, self.data))

    def ball(self, c, r, stiff=2.0, neg=False):
        e = self.data.elements.new(type='BALL')
        e.co = c
        e.radius = r / SURF
        e.stiffness = stiff
        e.use_negative = neg
        return e

    def ell(self, c, rx, ry, rz, rot=None, stiff=2.0, neg=False):
        e = self.data.elements.new(type='ELLIPSOID')
        e.co = c
        m = max(rx, ry, rz)
        e.radius = m / SURF
        e.size_x, e.size_y, e.size_z = rx / m, ry / m, rz / m
        if rot is not None:
            e.rotation = rot
        e.stiffness = stiff
        e.use_negative = neg
        return e

    def cap(self, a, b, r, stiff=2.0):
        a, b = V(a), V(b)
        d = b - a
        e = self.data.elements.new(type='CAPSULE')
        e.co = (a + b) * 0.5
        e.radius = r / SURF
        e.size_x = d.length * 0.5                 # capsule half length is absolute
        e.rotation = V((1, 0, 0)).rotation_difference(d.normalized()) if d.length > 1e-6 else Quaternion()
        e.stiffness = stiff
        return e

    def taper(self, a, b, ra, rb, n=None, stiff=2.0, gap_a=False, gap_b=False):
        """A limb segment: one capsule of the mean radius. Where two segments meet, each stops 0.37 element radii short
        of the joint so the two fields add up to a single one there (no bulge, no neck)."""
        a, b = V(a), V(b)
        r = (ra + rb) * 0.5
        d = (b - a).normalized()
        g = 0.37 * r / SURF
        if gap_a:
            a = a + d * g
        if gap_b:
            b = b - d * g
        return self.cap(a, b, r, stiff)

    def to_mesh(self, sc, name):
        dg = bpy.context.evaluated_depsgraph_get()
        dg.update()
        ev = self.obj.evaluated_get(dg)
        me = bpy.data.meshes.new_from_object(ev)
        me.name = name
        ob = link(sc, bpy.data.objects.new(name, me))
        bpy.data.objects.remove(self.obj, do_unlink=True)
        return ob


def mesh_obj(sc, name, bm):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    return link(sc, bpy.data.objects.new(name, me))


def smooth(ob):
    for p in ob.data.polygons:
        p.use_smooth = True


def decimate(ob, ratio):
    if ratio >= 0.999:
        return
    m = ob.modifiers.new("dec", 'DECIMATE')
    m.ratio = ratio
    apply_mods(ob)


def apply_mods(ob):
    dg = bpy.context.evaluated_depsgraph_get()
    dg.update()
    ev = ob.evaluated_get(dg)
    me = bpy.data.meshes.new_from_object(ev)
    old = ob.data
    ob.modifiers.clear()
    ob.data = me
    bpy.data.meshes.remove(old)


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)

# ------------------------------------------------------------------------------------------------ materials (one swatch each)

class Palette:
    """Named flat colours; alpha < 1 marks glow (TripoFigure shader: glow = 1 - a)."""

    def __init__(self):
        self.names = []
        self.cols = {}

    def add(self, name, hexc, glow=0.0):
        if name not in self.cols:
            self.names.append(name)
        self.cols[name] = hexcol(hexc, 1.0 - glow)
        return name

    def mat(self, name):
        m = bpy.data.materials.get("TH_" + name)
        if not m:
            m = bpy.data.materials.new("TH_" + name)
        c = self.cols[name]
        m.diffuse_color = (c[0], c[1], c[2], 1.0)
        return m


def set_mat(ob, pal, name):
    ob.data.materials.clear()
    ob.data.materials.append(pal.mat(name))
    for p in ob.data.polygons:
        p.material_index = 0


def ensure_mat(ob, pal, name):
    m = pal.mat(name)
    for i, mm in enumerate(ob.data.materials):
        if mm == m:
            return i
    ob.data.materials.append(m)
    return len(ob.data.materials) - 1


def paint_faces(ob, pal, rule):
    """rule(center, normal) -> palette name or None (keep)."""
    mw = ob.matrix_world
    for p in ob.data.polygons:
        c = mw @ p.center
        nm = rule(c, (mw.to_3x3() @ p.normal).normalized())
        if nm:
            p.material_index = ensure_mat(ob, pal, nm)

# ------------------------------------------------------------------------------------------------ iso cuts (clean region borders)

def cut_iso(ob, f, passes=5):
    """Splits the mesh exactly along f(p) = 0 (p in object space = world for our parts at the origin), so regions
    painted / shelled by the sign of f get a clean border instead of a jagged run of whole triangles. Works on triangles
    (a triangle crossing the border always has exactly two crossing edges; quads from earlier cuts could have four and
    were left unsplit = teeth along visors and masks), repeated until no face straddles the border."""
    for _ in range(passes):
        bm = bmesh.new()
        bm.from_mesh(ob.data)
        bmesh.ops.triangulate(bm, faces=bm.faces[:])
        # vertices within EPS of the border count as ON it (else every pass re-split the border's own new vertices)
        EPS = 2e-4
        val = {v: f(v.co) for v in bm.verts}
        cross = [e for e in bm.edges if (val[e.verts[0]] > EPS and val[e.verts[1]] < -EPS) or (val[e.verts[0]] < -EPS and val[e.verts[1]] > EPS)]
        if not cross:
            bm.free()
            return
        newv = set()
        for e in cross:
            a, b = e.verts
            fa, fb = val[a], val[b]
            # always split (never snap a vertex onto the border: it may sit on an EARLIER border and would drag it into
            # a saw-tooth); slivers are harmless
            t = min(0.995, max(0.005, fa / (fa - fb)))
            _, nv = bmesh.utils.edge_split(e, a, t)
            newv.add(nv)
        for face in list(bm.faces):
            vs = [v for v in face.verts if v in newv or (v in val and abs(val[v]) <= EPS)]
            if len(vs) == 2 and not bm.edges.get(vs) and any(v in newv for v in vs):
                try:
                    bmesh.utils.face_split(face, vs[0], vs[1])
                except Exception:
                    pass
        bm.to_mesh(ob.data)
        bm.free()
    ob.data.update()


def paint_fields(ob, pal, fields):
    """fields: [(palette name, f), ...]: every f is cut in, then each face takes the LAST name whose f > 0 at its
    centre (faces where none is positive keep their material)."""
    for _, f in fields:
        cut_iso(ob, f)
    for p in ob.data.polygons:
        c = p.center
        nm = None
        for name, f in fields:
            if f(c) > 0:
                nm = name
        if nm:
            p.material_index = ensure_mat(ob, pal, nm)


def shell_f(sc, src, name, f, offset, pal=None, matname=None, solid=0.0, relax=3):
    """Shell over the region f > 0 of src, its border cut exactly along f = 0 first."""
    cut_iso(src, f)
    return shell(sc, src, name, lambda c: f(c) > 0, offset, pal, matname, solid, relax)

# ------------------------------------------------------------------------------------------------ cutting / shells

def bisect(ob, co, no):
    """Cut the mesh along a plane (adds edges so painted regions get clean borders)."""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
    bmesh.ops.bisect_plane(bm, geom=geom, plane_co=co, plane_no=no)
    bm.to_mesh(ob.data)
    bm.free()


def shell(sc, src, name, keep, offset, pal=None, matname=None, solid=0.0, relax=3):
    """Copy of the faces of src whose centre passes keep(c), pushed out along the vertex normals by offset (+ an
    optional thickness), as its own object: masks, boots, gloves, belts that stand off the suit."""
    bm = bmesh.new()
    bm.from_mesh(src.data)
    bm.transform(src.matrix_world)
    bm.normal_update()
    # push along the FULL body's smooth normals (a cut-out piece's own border normals lean outward: a jagged rim)
    nrm = {v: v.normal.copy() for v in bm.verts}
    kill = [f for f in bm.faces if not keep(f.calc_center_median())]
    bmesh.ops.delete(bm, geom=kill, context='FACES')
    loose = [v for v in bm.verts if not v.link_faces]
    bmesh.ops.delete(bm, geom=loose, context='VERTS')
    for v in bm.verts:
        v.co += nrm[v] * offset
    # relax the inside of the piece (the cuts leave slivers whose normals shade as a saw-tooth); the rim stays exact
    inner = [v for v in bm.verts if not v.is_boundary]
    for _ in range(relax):
        bmesh.ops.smooth_vert(bm, verts=inner, factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    bm.normal_update()
    ob = mesh_obj(sc, name, bm)
    if solid > 0:
        m = ob.modifiers.new("sol", 'SOLIDIFY')
        m.thickness = solid
        m.offset = -1.0
        m.use_rim = True
        apply_mods(ob)
    smooth(ob)
    if pal:
        set_mat(ob, pal, matname)
    return ob

# ------------------------------------------------------------------------------------------------ primitives

def prim_ellipsoid(sc, name, c, r, rot=None, seg=16, ring=10):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=ring, radius=1.0)
    m = Matrix.Diagonal((r[0], r[1], r[2], 1.0))
    if rot is not None:
        m = rot.to_matrix().to_4x4() @ m
    bmesh.ops.transform(bm, matrix=Matrix.Translation(c) @ m, verts=bm.verts)
    ob = mesh_obj(sc, name, bm)
    smooth(ob)
    return ob


def prim_box(sc, name, c, size, rot=None, bevel=0.0, seg=2):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    if bevel > 0:
        bmesh.ops.bevel(bm, geom=bm.edges[:] + bm.verts[:], offset=bevel / max(size), segments=seg, affect='EDGES', profile=0.5)
    m = Matrix.Diagonal((size[0], size[1], size[2], 1.0))
    if rot is not None:
        m = rot.to_matrix().to_4x4() @ m
    bmesh.ops.transform(bm, matrix=Matrix.Translation(c) @ m, verts=bm.verts)
    ob = mesh_obj(sc, name, bm)
    return ob


def prim_tube(sc, name, pts, radii, seg=10, cap=True, flat=None):
    """A tube through pts with per-point radius (radii may be (rx, ry) pairs relative to a frame)."""
    bm = bmesh.new()
    rings = []
    n = len(pts)
    for i, p in enumerate(pts):
        p = V(p)
        t = (V(pts[min(i + 1, n - 1)]) - V(pts[max(i - 1, 0)])).normalized()
        ref = UP if abs(t.dot(UP)) < 0.9 else V((1, 0, 0))
        a = t.cross(ref).normalized()
        b = t.cross(a).normalized()
        r = radii[i]
        rx, ry = (r, r) if not isinstance(r, (tuple, list)) else r
        ring = []
        for k in range(seg):
            ang = 2 * math.pi * k / seg
            ring.append(bm.verts.new(p + a * (math.cos(ang) * rx) + b * (math.sin(ang) * ry)))
        rings.append(ring)
    for i in range(n - 1):
        for k in range(seg):
            bm.faces.new((rings[i][k], rings[i][(k + 1) % seg], rings[i + 1][(k + 1) % seg], rings[i + 1][k]))
    if cap:
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(rings[-1])
    bm.normal_update()
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = mesh_obj(sc, name, bm)
    smooth(ob)
    return ob


def prim_extrude(sc, name, outline, depth, center, rot, bevel=0.0):
    """Flat shape from a 2D outline (list of (x, y)), extruded along local z, placed at center with rot (Quaternion)."""
    bm = bmesh.new()
    vs = [bm.verts.new((x, y, -depth * 0.5)) for x, y in outline]
    f = bm.faces.new(vs)
    bm.normal_update()
    if f.normal.z < 0:
        f.normal_flip()
    r = bmesh.ops.extrude_face_region(bm, geom=[f])
    top = [e for e in r['geom'] if isinstance(e, bmesh.types.BMVert)]
    for v in top:
        v.co.z += depth
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.transform(bm, matrix=Matrix.Translation(center) @ rot.to_matrix().to_4x4(), verts=bm.verts)
    ob = mesh_obj(sc, name, bm)
    return ob


def face_rot(normal, up=UP):
    """Rotation taking local +z to normal and local +y toward up (for decals / emblems lying on a surface)."""
    z = V(normal).normalized()
    x = V(up).cross(z)
    if x.length < 1e-5:
        x = V((1, 0, 0))
    x.normalize()
    y = z.cross(x).normalized()
    m = Matrix((x, y, z)).transposed()
    return m.to_quaternion()


def raycast_surface(ob, origin, direction):
    """Point on ob (world) hit by the ray, and its normal; falls back to origin."""
    tree = bvh(ob)
    loc, nor, _, _ = tree.ray_cast(V(origin), V(direction).normalized())
    if loc is None:
        # missed (a hole, an edge): the nearest surface point to where the ray passes the part
        loc, nor, _, _ = tree.find_nearest(V(origin) + V(direction).normalized() * 0.45)
        if loc is None:
            return V(origin), -V(direction).normalized()
    return loc, nor.normalized()


_BVH = {}


def bvh(ob):
    """World-space BVH of a mesh object (cached per mesh datablock)."""
    from mathutils.bvhtree import BVHTree
    key = (ob.name, ob.data.name, len(ob.data.vertices))
    t = _BVH.get(key)
    if t is None:
        bm = bmesh.new()
        bm.from_mesh(ob.data)
        bm.transform(ob.matrix_world)
        t = BVHTree.FromBMesh(bm)
        bm.free()
        _BVH.clear()
        _BVH[key] = t
    return t


def nearest_surface(ob, p):
    loc, nor, _, _ = bvh(ob).find_nearest(V(p))
    return loc, nor


def join(sc, objs, name, ranges=None):
    """Merges the objects into one mesh (materials kept). If ranges is a list, (o['wmode'], first vertex, count) is
    appended for every part in order (the skinning reads it)."""
    objs = [o for o in objs if o]
    bm = bmesh.new()
    mats = []
    for o in objs:
        if ranges is not None:
            ranges.append((o.get('wmode', 'skin'), len(bm.verts), len(o.data.vertices)))
        me = o.data
        idx_map = []
        for m in me.materials:
            if m not in mats:
                mats.append(m)
            idx_map.append(mats.index(m))
        tmp = bmesh.new()
        tmp.from_mesh(me)
        tmp.transform(o.matrix_world)
        for f in tmp.faces:
            f.material_index = idx_map[f.material_index] if idx_map else 0
        me2 = bpy.data.meshes.new("tmpjoin")
        tmp.to_mesh(me2)
        tmp.free()
        bm.from_mesh(me2)
        bpy.data.meshes.remove(me2)
    for o in objs:
        me = o.data
        bpy.data.objects.remove(o, do_unlink=True)
        if me.users == 0:
            bpy.data.meshes.remove(me)
    ob = mesh_obj(sc, name, bm)
    for m in mats:
        ob.data.materials.append(m)
    return ob
