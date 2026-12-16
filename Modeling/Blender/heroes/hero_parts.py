# Costume parts: shells (boots, gloves, belts, masks, helmets), hair, emblems, capes / scarves, fins, pads.
# Every part sets o['wmode'] for the skinning (see hero_rig.assign_weights).

def tag(o, mode):
    o['wmode'] = mode
    return o


def arm_t(B, side, p):
    """0 at the shoulder joint, 1 at the wrist (projection on the arm line)."""
    a = B.arm[side]
    d = a['wr'] - a['sh']
    return (V(p) - a['sh']).dot(d) / d.length_squared


def arm_radial(B, side, p):
    a = B.arm[side]
    d = (a['wr'] - a['sh']).normalized()
    q = V(p) - a['sh']
    return (q - d * q.dot(d)).length


def leg_side(p):
    return 'Left' if p.x > 0 else 'Right'


def on_arm(B, p, t0=0.0, t1=1.2, rmax=0.13):
    for side in ('Left', 'Right'):
        if (side == 'Left') != (p.x > 0):
            continue
        t = arm_t(B, side, p)
        if t0 <= t <= t1 and arm_radial(B, side, p) < rmax and abs(p.x) > B.shoulder * 0.42:
            return side, t
    return None, None


def on_head(B, p):
    return p.z > B.chin_z - 0.01


# ------------------------------------------------------------------------------------------------ shells

def boots(sc, B, body, pal, col, top_z, offset=0.007, cuff=None, cuff_h=0.03, flare=0.012, toe=None):
    """Boot shell over everything below top_z + a band at the top (a rolled cuff if cuff is a palette name)."""
    out = [tag(shell_f(sc, body, "boots", lambda p: min(top_z - p.z, (B.hip_z - 0.1) - p.z), offset, pal, col), 'copy')]
    for side in ('Left', 'Right'):
        L = B.leg_[side]
        axis = (L['knee'] - L['ankle']).normalized()
        k = (top_z - L['ankle'].z) / (L['knee'].z - L['ankle'].z)
        ctr = L['ankle'].lerp(L['knee'], k)
        h = cuff_h if cuff else 0.018
        out.append(tag(band(sc, body, "bootcuff", ctr + axis * (h * 0.5 - 0.004), axis, h, pal, cuff or col, offset=offset + 0.004,
                            thick=0.012, flare=flare if cuff else 0.004, max_r=B.legr[0] * 2.0), 'copy'))
    return out


def gloves(sc, B, body, pal, col, cuff_t=0.62, offset=0.006, cuff=None, flare=0.016, cuff_h=0.035):
    """Glove shell over the forearm beyond cuff_t (0 shoulder .. 1 wrist) + a band (flared cuff) at its edge."""
    def f(p):
        side = 'Left' if p.x > 0 else 'Right'
        return min((arm_t(B, side, p) - cuff_t) * 0.3, F_arm(B, 0.2)(p))
    out = [tag(shell_f(sc, body, "gloves", f, offset, pal, col), 'copy')]
    for side in ('Left', 'Right'):
        a = B.arm[side]
        d = (a['wr'] - a['sh']).normalized()
        ctr = a['sh'].lerp(a['wr'], cuff_t)
        h = cuff_h if cuff else 0.016
        out.append(tag(band(sc, body, "gcuff", ctr + d * (h * 0.5 - 0.004), d, h, pal, cuff or col, offset=offset + 0.004,
                            thick=0.011, flare=flare if cuff else 0.003, max_r=B.armr[1] * 2.4), 'copy'))
    return out


def belt(sc, B, body, pal, col, z, h=0.05, offset=0.008, buckle=None, buckle_shape=None, buckle_size=0.07, glow_buckle=False):
    out = [tag(band(sc, body, "belt", V((0, 0.0, z)), UP, h, pal, col, offset=offset, thick=0.014, max_r=0.4), 'copy')]
    if buckle:
        shape = buckle_shape or rect_outline(buckle_size, buckle_size * 0.7)
        out.append(tag(decal(sc, body, "buckle", shape, V((0, -0.6, z)), buckle_size, 0.012, pal, buckle, lift=offset + 0.002), 'copy'))
    return out


def band(sc, body, name, ctr, axis, h, pal, col, offset=0.008, thick=0.012, flare=0.0, seg=28, arc=None, max_r=0.5):
    """A band hugging the body round axis (belts, cuffs, collars, circlets): each corner is the surface point hit from
    outside, pushed out by offset (+ flare at the top edge). arc = (a0, a1) radians for a partial band (0 = front)."""
    axis = V(axis).normalized()
    a = (FWD - axis * FWD.dot(axis))
    if a.length < 1e-4:
        a = axis.orthogonal()
    a.normalize()
    b = axis.cross(a).normalized()
    tree = bvh(body)
    bm = bmesh.new()
    cols = []
    n = seg if arc is None else seg + 1
    for k in range(n):
        ang = (2 * math.pi * k / seg) if arc is None else arc[0] + (arc[1] - arc[0]) * k / seg
        d = a * math.cos(ang) + b * math.sin(ang)
        col_v = []
        for dz, extra in ((-h * 0.5, 0.0), (h * 0.5, flare)):
            o = ctr + axis * dz
            # from the axis OUTWARD: the first hit is this limb's own surface (rays from outside hit the other leg / the torso
            # first and bridged boot cuffs across both knees)
            loc, nor, _, _ = tree.ray_cast(o, d, max_r)
            r = (loc - o).length if loc is not None else 0.05
            col_v.append((o, d, r))
        cols.append(col_v)
    rings = [[], [], [], []]
    for k in range(n):
        (o0, d, r0), (o1, _, r1) = cols[k]
        rings[0].append(bm.verts.new(o0 + d * (r0 + offset)))
        rings[1].append(bm.verts.new(o1 + d * (r1 + offset + flare)))
        rings[2].append(bm.verts.new(o1 + d * (r1 + offset + flare - thick)))
        rings[3].append(bm.verts.new(o0 + d * (r0 + offset - thick)))
    m = seg if arc is None else seg
    for i in range(4):
        r0, r1 = rings[i], rings[(i + 1) % 4]
        for k in range(m):
            k1 = (k + 1) % n
            bm.faces.new((r0[k], r0[k1], r1[k1], r1[k]))
    if arc is not None:
        for k in (0, n - 1):
            bm.faces.new([rings[i][k] for i in range(4)])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = mesh_obj(sc, name, bm)
    smooth(ob)
    set_mat(ob, pal, col)
    return ob


def ring_radius(body, ctr, axis):
    """Mean distance from ctr to the body surface around axis (for cuff rings)."""
    a = axis.orthogonal().normalized()
    b = axis.cross(a).normalized()
    rs = []
    for k in range(8):
        ang = 2 * math.pi * k / 8
        dirv = a * math.cos(ang) + b * math.sin(ang)
        loc, nor, _, _ = bvh(body).ray_cast(ctr + dirv * 0.3, -dirv)
        if loc is not None:
            rs.append((loc - ctr).length)
    return sum(rs) / len(rs) if rs else 0.05


def ring(sc, name, ctr, axis, r, h, thick, pal, col, flare=0.0, seg=18):
    """A short tube (cuff, collar) around axis: radius r at the bottom, r + flare at the top, wall thickness thick."""
    axis = V(axis).normalized()
    a = axis.orthogonal().normalized()
    b = axis.cross(a).normalized()
    bm = bmesh.new()
    rings = []
    for (dz, rr) in ((-h * 0.5, r), (h * 0.5, r + flare), (h * 0.5, r + flare - thick), (-h * 0.5, r - thick)):
        rg = []
        for k in range(seg):
            ang = 2 * math.pi * k / seg
            rg.append(bm.verts.new(ctr + axis * dz + (a * math.cos(ang) + b * math.sin(ang)) * rr))
        rings.append(rg)
    for i in range(4):
        r0, r1 = rings[i], rings[(i + 1) % 4]
        for k in range(seg):
            bm.faces.new((r0[k], r0[(k + 1) % seg], r1[(k + 1) % seg], r1[k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = mesh_obj(sc, name, bm)
    smooth(ob)
    set_mat(ob, pal, col)
    return ob

# ------------------------------------------------------------------------------------------------ outlines (2D, unit-ish)

def rect_outline(w, h):
    return [(-w / 2, -h / 2), (w / 2, -h / 2), (w / 2, h / 2), (-w / 2, h / 2)]


def poly_round(pts, n=2):
    """Chaikin corner cutting."""
    for _ in range(n):
        q = []
        for i in range(len(pts)):
            a, b = pts[i], pts[(i + 1) % len(pts)]
            q.append((a[0] * 0.75 + b[0] * 0.25, a[1] * 0.75 + b[1] * 0.25))
            q.append((a[0] * 0.25 + b[0] * 0.75, a[1] * 0.25 + b[1] * 0.75))
        pts = q
    return pts


def hexagon(r, rot=math.pi / 6):
    return [(r * math.cos(rot + k * math.pi / 3), r * math.sin(rot + k * math.pi / 3)) for k in range(6)]


def scale_pts(pts, s, dx=0, dy=0):
    return [(x * s + dx, y * s + dy) for x, y in pts]


FLAME = [(0.0, -0.5), (0.3, -0.42), (0.42, -0.18), (0.36, 0.08), (0.22, 0.0), (0.24, 0.26), (0.08, 0.16),
         (0.04, 0.5), (-0.14, 0.2), (-0.26, 0.32), (-0.24, 0.04), (-0.38, 0.12), (-0.42, -0.18), (-0.3, -0.42)]
LEAF = [(0.0, -0.5), (0.18, -0.32), (0.3, -0.05), (0.27, 0.22), (0.12, 0.42), (0.0, 0.5), (-0.12, 0.42),
        (-0.27, 0.22), (-0.3, -0.05), (-0.18, -0.32)]
BOLT = [(0.08, 0.5), (-0.3, 0.0), (-0.04, 0.0), (-0.16, -0.5), (0.3, 0.06), (0.04, 0.06), (0.22, 0.5)]
WAVE = [(-0.5, -0.3), (-0.5, -0.05), (-0.3, 0.12), (-0.08, 0.1), (0.05, 0.3), (0.2, 0.45), (0.38, 0.42),
        (0.24, 0.3), (0.2, 0.12), (0.34, -0.02), (0.5, 0.05), (0.5, -0.3)]
CHEVRON = [(-0.5, -0.2), (0.0, 0.3), (0.5, -0.2), (0.5, -0.5), (0.0, 0.0), (-0.5, -0.5)]


def star_burst(r_in, r_out, n, rot=math.pi / 2):
    pts = []
    for k in range(n * 2):
        r = r_out if k % 2 == 0 else r_in
        a = rot + k * math.pi / n
        pts.append((r * math.cos(a), r * math.sin(a)))
    return pts

# ------------------------------------------------------------------------------------------------ decals (raised flat shapes hugging a surface)

def decal(sc, surf, name, outline, aim_from, size, depth, pal, col, lift=0.004, direction=None, up=UP, subdiv=3):
    """A raised shape: the 2D outline (units: fraction of size) projected onto surf from aim_from toward direction
    (default: toward the body centre line), standing lift above it, depth thick."""
    aim_from = V(aim_from)
    direction = V(direction) if direction is not None else V((0, 1, 0))
    centre, n = raycast_surface(surf, aim_from, direction)
    q = face_rot(n, up)
    m = q.to_matrix()
    bm = bmesh.new()
    vs = [bm.verts.new((x * size, y * size, 0)) for x, y in outline]
    edges = [bm.edges.new((vs[i], vs[(i + 1) % len(vs)])) for i in range(len(vs))]
    bmesh.ops.triangle_fill(bm, use_beauty=True, use_dissolve=False, edges=edges)
    bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=1, use_grid_fill=True) if subdiv else None
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    for f in bm.faces:
        if f.normal.z < 0:
            f.normal_flip()
    # project front verts onto the surface
    tree = bvh(surf)
    for v in bm.verts:
        w = centre + m @ V((v.co.x, v.co.y, 0))
        loc, nor, _, _ = tree.ray_cast(w + n * 0.08, -n)
        if loc is None:
            loc, nor = w, n
        v.co = loc + n * lift
    # extrude toward the viewer
    ret = bmesh.ops.extrude_face_region(bm, geom=bm.faces[:])
    top = [e for e in ret['geom'] if isinstance(e, bmesh.types.BMVert)]
    for v in top:
        v.co += n * depth
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = mesh_obj(sc, name, bm)
    set_mat(ob, pal, col)
    return ob


def emblem(sc, body, B, pal, outline, col, size=0.12, z=None, depth=0.008, rim=None, rim_w=0.012, x=0.0):
    """Chest emblem (+ an optional rim outline under it)."""
    z = z if z is not None else B.sh_z - B.chest[2] * 0.3
    out = []
    if rim:
        out.append(tag(decal(sc, body, "emblem_rim", outline, V((x, -0.6, z)), size + rim_w * 2, depth * 0.6, pal, rim, lift=0.004), 'copy'))
        out.append(tag(decal(sc, body, "emblem", outline, V((x, -0.6, z)), size, depth, pal, col, lift=0.006), 'copy'))
    else:
        out.append(tag(decal(sc, body, "emblem", outline, V((x, -0.6, z)), size, depth, pal, col, lift=0.004), 'copy'))
    return out

# ------------------------------------------------------------------------------------------------ head pieces

def head_shell(sc, B, body, pal, col, keep, offset=0.006, name="headshell", solid=0.0):
    """Shell over the head faces passing keep(p) (cowls, helmets, masks), rigid on the head."""
    return tag(shell(sc, body, name, lambda c: on_head(B, c) and keep(c), offset, pal, col, solid=solid), 'rigid:Head')


def domino(sc, B, body, pal, col, height=0.47, h=0.06, w=None, wing=0.0, wing_up=0.0, offset=0.005):
    """A domino mask band across the eyes; wing > 0 sweeps its outer ends up and back (flame / leaf shapes)."""
    hw = B.headw
    zc = B.chin_z + B.head * height
    w = w if w is not None else hw * 0.98
    def keep(c):
        if c.y > -hw * 0.05:                    # front half only (plus a little round the sides)
            return False
        ax = abs(c.x) / (w * 0.5)
        if ax > 1.0:
            return False
        lift = wing_up * max(0.0, ax - 0.55) / 0.45
        half = h * 0.5 * (1.0 + wing * max(0.0, ax - 0.5))
        dz = c.z - (zc + lift * h)
        # notch over the nose bridge
        if abs(c.x) < hw * 0.07 and dz < -h * 0.1:
            return False
        return abs(dz) < half
    return head_shell(sc, B, body, pal, col, keep, offset, "mask")


def spikes(sc, B, pal, col, specs, name="hair", base_r=0.03, mode='rigid:Head', seg=7):
    """Hair spikes / locks: each spec = (root, tip, radius, [bend vector]): a tapered, slightly bent cone."""
    out = []
    for sp in specs:
        root, tip, r = V(sp[0]), V(sp[1]), sp[2]
        bend = V(sp[3]) if len(sp) > 3 else V((0, 0, 0))
        pts, rad = [], []
        n = 5
        for i in range(n):
            t = i / (n - 1)
            p = root.lerp(tip, t) + bend * math.sin(t * math.pi) * 0.5 + bend * t * t * 0.5
            pts.append(p)
            rad.append(max(0.0015, r * (1 - t) ** 0.85))
        o = prim_tube(sc, name, pts, rad, seg=seg)
        set_mat(o, pal, col)
        out.append(tag(o, mode))
    return out


def scalp_point(B, body, theta, phi, inset=0.01):
    """Point on the skull surface: theta = angle round the vertical (0 = front, + toward the figure's left), phi =
    elevation from the head centre (0 = equator, 90 = top). Returns (point pushed inset INTO the skull, normal)."""
    c = B.head_c + V((0, 0.004, 0.02))
    d = V((math.sin(math.radians(theta)) * math.cos(math.radians(phi)), -math.cos(math.radians(theta)) * math.cos(math.radians(phi)), math.sin(math.radians(phi))))
    p, n = raycast_surface(body, c + d * 0.5, -d)
    return p - n * inset, n


def hair_cap(sc, B, body, pal, col, front_z=0.6, back_z=0.25, offset=0.012, side_z=0.42, solid=0.0, name="haircap"):
    """A hair volume hugging the skull above a line that runs from front_z (forehead) to back_z (nape)."""
    hw = B.headw
    def keep(c):
        if not on_head(B, c):
            return False
        # height of the hairline here: front -> side -> back by the direction round the head
        ang = math.atan2(abs(c.x), -c.y)       # 0 front, pi back
        t = ang / math.pi
        if t < 0.5:
            zl = front_z + (side_z - front_z) * (t / 0.5)
        else:
            zl = side_z + (back_z - side_z) * ((t - 0.5) / 0.5)
        return c.z > B.chin_z + B.head * zl
    return tag(shell(sc, body, name, keep, offset, pal, col, solid=solid), 'rigid:Head')

# ------------------------------------------------------------------------------------------------ capes / scarves

def cape(sc, B, pal, outer, inner, length, top_w=0.36, bot_w=0.7, top_z=None, back=0.0, folds=5, fold_amp=0.02,
         hem=None, thick=0.01, name="cape", wrap=0.55, tail=0.0):
    """A cloth sheet hanging from the shoulders down the back. hem(u) -> extra length at u in -1..1 (pointed tails,
    torn edges). Outer colour on the back side, inner colour toward the body."""
    top_z = top_z if top_z is not None else B.sh_z + 0.0
    cw, cd, ch = B.chest
    nu, nv = 24, 14
    bm = bmesh.new()
    grid = []
    for j in range(nv + 1):
        v = j / nv
        row = []
        for i in range(nu + 1):
            u = i / nu * 2 - 1
            w = top_w + (bot_w - top_w) * (v ** 0.8)
            extra = (hem(u) if hem else 0.0) + tail * max(0.0, 1 - abs(u) * 3)
            z = top_z - (length + extra) * v
            x = u * w * 0.5
            # curved round the back (more at the top where it sits on the shoulders)
            yb = cd * 0.5 + 0.02 + back * v + 0.05 * v
            curve = (1 - abs(u) ** 2) * (0.03 + 0.05 * (1 - v)) * wrap
            y = yb + curve + fold_amp * math.sin(u * math.pi * folds) * min(1.0, v * 2.5)
            # shoulders: the top corners wrap forward over the trapezius
            if v < 0.12:
                y -= (abs(u) ** 2) * 0.09 * (1 - v / 0.12)
            row.append(bm.verts.new((x, y, z)))
        grid.append(row)
    for j in range(nv):
        for i in range(nu):
            bm.faces.new((grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = mesh_obj(sc, name, bm)
    m = ob.modifiers.new("sol", 'SOLIDIFY')
    m.thickness = thick
    m.offset = 1.0
    apply_mods(ob)
    smooth(ob)
    ob.data.materials.append(pal.mat(outer))
    ob.data.materials.append(pal.mat(inner))
    for p in ob.data.polygons:
        p.material_index = 0 if p.normal.y > 0 else 1
    return tag(ob, 'cape')


def cape_info(B, top_z=None, length=1.0, spread=0.09):
    """Cape bone chains for bone_layout: two chains spread off the centre line."""
    top_z = top_z if top_z is not None else B.sh_z
    y = B.chest[1] * 0.5 + 0.03
    return dict(top_r=V((-spread, y, top_z)), top_l=V((spread, y, top_z)), len=length, back=0.03)


# ------------------------------------------------------------------------------------------------ fields (signed: > 0 inside)

def F_and(*fs):
    return lambda p: min(f(p) for f in fs)


def F_or(*fs):
    return lambda p: max(f(p) for f in fs)


def F_not(f):
    return lambda p: -f(p)


def F_head(B):
    return lambda p: p.z - (B.chin_z - 0.005)


def F_arm(B, t0=0.04, extra=1.7):
    """Inside the arms (beyond t0 along the arm, within extra x the arm radius of its line)."""
    def f(p):
        side = 'Left' if p.x > 0 else 'Right'
        t = arm_t(B, side, p)
        r = arm_radial(B, side, p)
        return min((t - t0) * 0.3, B.armr[0] * extra - r)
    return f


def F_torso(B):
    """Body minus head, arms and legs (above the crotch line)."""
    return F_and(lambda p: (B.chin_z - 0.005) - p.z, lambda p: p.z - (B.hip_z - 0.03), F_not(F_arm(B)))


def leg_angle(B, p):
    """Angle round the leg's own axis: 0 = outer side, +-pi/2 front / back, pi = inner side."""
    L = B.leg_['Left' if p.x > 0 else 'Right']
    return math.atan2(-p.y, abs(p.x) - abs(L['hip'].x))


def arm_angle(B, p):
    side = 'Left' if p.x > 0 else 'Right'
    a = B.arm[side]
    d = (a['wr'] - a['sh']).normalized()
    out = V((1 if side == 'Left' else -1, 0, 0))
    out = (out - d * out.dot(d)).normalized()
    q = V(p) - a['sh']
    q = q - d * q.dot(d)
    return math.atan2(q.dot(FWD), q.dot(out))


def F_domino(B, height, h, w=None, wing=0.0, wing_up=0.0):
    hw = B.headw
    zc = B.chin_z + B.head * height
    w = w if w is not None else hw * 0.98
    def f(p):
        ax = abs(p.x) / (w * 0.5)
        lift = wing_up * max(0.0, ax - 0.55) / 0.45
        half = h * 0.5 * (1.0 + wing * max(0.0, ax - 0.5))
        dz = p.z - (zc + lift * h)
        return min(half - abs(dz), w * 0.5 - abs(p.x), -hw * 0.02 - p.y, max(abs(p.x) - hw * 0.075, dz + h * 0.05),
                   p.z - (B.chin_z - 0.01))
    return f


def F_hairline(B, front_z, side_z, back_z):
    def f(p):
        ang = math.atan2(abs(p.x), -p.y)
        t = ang / math.pi
        zl = front_z + (side_z - front_z) * (t / 0.5) if t < 0.5 else side_z + (back_z - side_z) * ((t - 0.5) / 0.5)
        return min(p.z - (B.chin_z + B.head * zl), p.z - (B.chin_z - 0.01))
    return f


def domino_f(sc, B, body, pal, col, height=0.47, h=0.06, w=None, wing=0.0, wing_up=0.0, offset=0.006):
    return tag(shell_f(sc, body, "mask", F_domino(B, height, h, w, wing, wing_up), offset, pal, col, solid=0.003), 'rigid:Head')


def hair_f(sc, B, body, pal, col, front_z=0.6, side_z=0.42, back_z=0.25, offset=0.012, name="haircap"):
    return tag(shell_f(sc, body, name, F_hairline(B, front_z, side_z, back_z), offset, pal, col, solid=0.004), 'rigid:Head')


def head_f(sc, B, body, pal, col, f, offset=0.006, name="headshell", solid=0.003):
    return tag(shell_f(sc, body, name, F_and(f, F_head(B)), offset, pal, col, solid=solid), 'rigid:Head')


def lenses(sc, B, surf, pal, col, height=0.5, gap=None, size=1.0, tilt=14.0, w=0.027, h=0.019):
    """White mask lenses (no pupils), the outer corners tilted up: the classic masked-hero look."""
    gap = gap if gap is not None else B.headw * 0.21
    z = B.chin_z + B.head * height
    out = []
    for s in (1, -1):
        p, n = raycast_surface(surf, V((s * gap, -0.5, z)), V((0, 1, 0)))
        q = face_rot(n) @ Quaternion((0, 0, 1), math.radians(tilt * s))
        o = prim_ellipsoid(sc, "lens", p + n * 0.001, (w * size, h * size, 0.005), rot=q, seg=16, ring=8)
        set_mat(o, pal, col)
        out.append(tag(o, 'rigid:Head'))
    return out


def blade(sc, pal, col, root, tip, width, thick=0.008, normal=None, name="blade", mode='copy'):
    """A flat diamond plate from root to tip (sun rays, leaf points, crest spikes)."""
    root, tip = V(root), V(tip)
    d = (tip - root)
    n = V(normal) if normal is not None else d.orthogonal()
    side = d.cross(n).normalized() * width * 0.5
    nn = n.normalized() * thick * 0.5
    mid = root + d * 0.35
    bm = bmesh.new()
    vs = [bm.verts.new(root), bm.verts.new(mid + side), bm.verts.new(tip), bm.verts.new(mid - side)]
    top = bm.verts.new(mid + nn)
    bot = bm.verts.new(mid - nn)
    for i in range(4):
        a, b = vs[i], vs[(i + 1) % 4]
        bm.faces.new((a, b, top))
        bm.faces.new((b, a, bot))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = mesh_obj(sc, name, bm)
    set_mat(ob, pal, col)
    return tag(ob, mode)


# ------------------------------------------------------------------------------------------------ cloth pieces round the hips

def skirt(sc, B, pal, col, trim, top_z, length, flare=0.06, hem=None, name="skirt", offset=0.02, body=None):
    """A short skirt / tunic hem round the hips: its top hugs the body (rays from the axis), it flares out downward; hem(a)
    -> extra length at angle a (leaf points, tabs). Weights: 'skirt' (hips, the lower edge sharing in its own thigh)."""
    nu, nv = 40, 7
    bm = bmesh.new()
    tree = bvh(body)
    rows = []
    for j in range(nv + 1):
        v = j / nv
        row = []
        for i in range(nu):
            a = 2 * math.pi * i / nu
            d = V((math.sin(a), -math.cos(a), 0))
            o = V((0, 0.01, top_z))
            loc, _, _, _ = tree.ray_cast(o, d, 0.6)
            r0 = (loc - o).length if loc is not None else 0.18
            z = top_z - (length + (hem(a) if hem else 0.0)) * v
            r = r0 + offset + flare * v ** 0.9
            row.append(bm.verts.new(o * 0 + V((0, 0.01, z)) + d * r))
        rows.append(row)
    for j in range(nv):
        for i in range(nu):
            bm.faces.new((rows[j][i], rows[j][(i + 1) % nu], rows[j + 1][(i + 1) % nu], rows[j + 1][i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = mesh_obj(sc, name, bm)
    md = ob.modifiers.new("sol", 'SOLIDIFY'); md.thickness = 0.008; md.offset = -1
    apply_mods(ob)
    smooth(ob)
    ob.data.materials.append(pal.mat(col))
    ob.data.materials.append(pal.mat(trim or col))
    for p in ob.data.polygons:
        p.material_index = 1 if p.center.z > top_z - 0.025 else 0
    return tag(ob, 'skirt')


def panel(sc, B, pal, col, trim, top_z, length, width, body, front=True, offset=0.022, point=0.06, name="tabard"):
    """A hanging cloth panel (tabard) in front of / behind the hips from top_z down, pointed at the bottom, trimmed edges.
    It lies on the body's curve where there is body and hangs straight below the crotch. Weights: hips (rigid)."""
    nu, nv = 8, 10
    sgn = -1 if front else 1
    tree = bvh(body)
    bm = bmesh.new()
    rows = []
    last_y = [None] * (nu + 1)
    for j in range(nv + 1):
        v = j / nv
        row = []
        for i in range(nu + 1):
            u = i / nu * 2 - 1
            x = u * width * 0.5 * (1 - 0.12 * v)
            z = top_z - length * v - point * (1 - abs(u)) * (v ** 3)
            loc, _, _, _ = tree.ray_cast(V((x, sgn * 0.6, z)), V((0, -sgn, 0)))
            if loc is not None and abs(loc.y) < 0.4:
                y = loc.y + sgn * offset
                last_y[i] = y if last_y[i] is None else (min(y, last_y[i]) if front else max(y, last_y[i]))
            y = last_y[i] if last_y[i] is not None else sgn * 0.15
            row.append(bm.verts.new((x, y + sgn * 0.01 * v, z)))
        rows.append(row)
    for j in range(nv):
        for i in range(nu):
            bm.faces.new((rows[j][i], rows[j][i + 1], rows[j + 1][i + 1], rows[j + 1][i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = mesh_obj(sc, name, bm)
    md = ob.modifiers.new("sol", 'SOLIDIFY'); md.thickness = 0.009; md.offset = 0
    apply_mods(ob)
    smooth(ob)
    ob.data.materials.append(pal.mat(col))
    ob.data.materials.append(pal.mat(trim or col))
    for p in ob.data.polygons:
        c = p.center
        edge = abs(c.x) > width * 0.5 * (1 - 0.12 * (top_z - c.z) / length) - 0.018
        p.material_index = 1 if edge else 0
    return tag(ob, 'rigid:Hips')


def plate(sc, B, body, pal, col, f, offset=0.02, thick=0.012, name="plate", mode='copy'):
    """A rigid-looking armour plate: a thick shell over the region f > 0 standing offset off the suit."""
    return tag(shell_f(sc, body, name, f, offset, pal, col, solid=thick), mode)


# ------------------------------------------------------------------------------------------------ small gear

def pouch(sc, B, body, pal, col, x, z, size=(0.06, 0.035, 0.05), flap=None, name="pouch"):
    """A belt pouch: a rounded box sitting on the body surface at (x, z) facing out (+ an optional flap colour)."""
    p, n = raycast_surface(body, V((x * 0.6 if abs(x) > 0.05 else x, -0.6, z)), V((0, 1, 0))) if abs(x) < 0.12 else \
        raycast_surface(body, V((math.copysign(0.6, x), -0.1, z)), V((-math.copysign(1, x), 0.25, 0)))
    q = face_rot(n)
    w, d, h = size
    box = prim_box(sc, name, p + n * (d * 0.5 + 0.01), (w, h, d), rot=q, bevel=0.008, seg=2)
    smooth(box)
    set_mat(box, pal, col)
    out = [tag(box, 'copy')]
    if flap:
        fl = prim_box(sc, name + "flap", p + n * (d + 0.012) + (q.to_matrix() @ V((0, h * 0.28, 0))), (w * 1.04, h * 0.45, 0.006), rot=q, bevel=0.002, seg=1)
        set_mat(fl, pal, flap)
        out.append(tag(fl, 'copy'))
    return out


def pad(sc, pal, col, centre, radii, rot=None, mode='copy', name="pad"):
    o = prim_ellipsoid(sc, name, V(centre), radii, rot=rot, seg=14, ring=8)
    set_mat(o, pal, col)
    return tag(o, mode)


def joint_pads(sc, B, pal, col, knees=True, elbows=True, size=1.0):
    """Knee pads on the front of the knees and elbow pads on the back of the elbows."""
    out = []
    for side in ('Left', 'Right'):
        if knees:
            L = B.leg_[side]
            out.append(pad(sc, pal, col, L['knee'] + V((0, -B.legr[0] * 0.7, 0.01)), (0.055 * size, 0.018 * size, 0.065 * size), name="kneepad"))
        if elbows:
            a = B.arm[side]
            d = a['dir']
            back = V((0, 1, 0))
            out.append(pad(sc, pal, col, a['el'] + back * B.armr[1] * 0.75, (0.04 * size, 0.018 * size, 0.048 * size),
                           rot=V((0, 0, 1)).rotation_difference(d), name="elbowpad"))
    return out
