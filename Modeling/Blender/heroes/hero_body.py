# Body, head, face and hands of a hero figure (see hero_lib.py for the conventions).

def build_body(sc, B, name, extra=None):
    """The suit body (head + neck + torso + arms + legs + feet) as one blended metaball mesh. Hands are separate."""
    mb = MB(sc, "MB_" + name, res=0.0105)
    hc = B.head_c
    hw = B.headw
    # ---- head: cranium, cheeks / jaw, chin, nose, ears (+ the face-structure knobs: cheekbones, brow ridge, chin cleft)
    F = B.face
    mb.ell(hc + V((0, 0.004, 0.02)), hw * 0.5, hw * 0.52, B.head * 0.42 * F.get('crown', 1.0))
    mb.ell(V((0, -0.012, B.chin_z + B.head * 0.25)), hw * 0.42 * F.get('jaww', 1.0), hw * 0.43, B.head * 0.27)
    mb.ball(V((0, -hw * 0.36, B.chin_z + B.head * 0.1)), hw * 0.16 * B_jaw(B))
    if F.get('cleft'):
        mb.ball(V((0, -hw * 0.5, B.chin_z + B.head * 0.06)), hw * 0.035, stiff=1.2, neg=True)
    nl, nw = F.get('nose_len', 1.0), F.get('nose_w', 1.0)
    mb.ell(V((0, -hw * (0.5 + 0.04 * nl), B.chin_z + B.head * 0.4)), hw * 0.05 * B.nose * nw, hw * 0.06 * B.nose * nl,
           hw * 0.075 * B.nose, stiff=1.5)  # nose
    if F.get('cheek'):
        for s_ in (1, -1):
            mb.ell(V((s_ * hw * 0.3, -hw * 0.36, B.chin_z + B.head * 0.36)), hw * 0.1 * F['cheek'], hw * 0.07, hw * 0.07, stiff=1.2)
    if F.get('brow'):
        mb.ell(V((0, -hw * 0.43, B.chin_z + B.head * 0.6)), hw * 0.38, hw * 0.08 * F['brow'], hw * 0.05, stiff=1.1)
    er = F.get('ears', 1.0)
    for s in (1, -1):
        mb.ell(V((s * hw * 0.5, 0.01, B.chin_z + B.head * 0.48)), hw * 0.06 * er, hw * 0.1 * er, hw * 0.14 * er, stiff=1.6)  # ears
    # ---- neck + trapezius
    mb.cap(V((0, 0.012, B.sh_z - 0.03)), V((0, 0.012, B.chin_z + 0.05)), 0.052 * B.neckr)
    for s in (1, -1):
        mb.cap(V((0, 0.02, B.sh_z + 0.0)), V((B.shoulder * 0.42 * s, 0.01, B.sh_z - 0.03)), 0.045 * B.trap)
    # ---- torso
    cw, cd, ch = B.chest
    cz = B.sh_z - ch * 0.42
    mb.ell(V((0, 0.0, cz)), cw * 0.5, cd * 0.5, ch * 0.5)
    ww, wd = B.waist
    mb.ell(V((0, 0.0, B.spine_p.z + 0.02)), ww * 0.5, wd * 0.5 + B.belly, (cz - B.hips_p.z) * 0.55)
    hw2, hd = B.hips
    mb.ell(V((0, 0.005, B.hip_z + 0.06)), hw2 * 0.5, hd * 0.5, 0.11)
    for s in (1, -1):
        if B.female:
            mb.ball(V((s * cw * 0.2, -cd * 0.36, cz + ch * 0.05)), B.pecs, stiff=1.8)
        else:
            mb.ell(V((s * cw * 0.2, -cd * 0.3, cz + ch * 0.12)), B.pecs * 1.15, B.pecs * 0.7, B.pecs * 0.85, stiff=1.7)
        mb.ball(V((s * hw2 * 0.22, hd * 0.25, B.hip_z + 0.02)), hd * 0.42, stiff=1.6)   # glutes
    if B.belly > 0:
        mb.ell(V((0, -wd * 0.3, B.spine_p.z + 0.03)), ww * 0.42, B.belly + 0.05, 0.12, stiff=1.6)
    # ---- arms (hands are their own meshes)
    r0, r1, r2 = B.armr
    for side in ('Left', 'Right'):
        a = B.arm[side]
        q = V((0, 0, 1)).rotation_difference(a['dir'])
        mb.ell(a['sh'] + V((0, 0.0, 0.012)), B.delt, B.delt * 0.95, B.delt * 0.9, stiff=2.0)
        mb.taper(a['sh'], a['el'], r0, r1, gap_b=True)
        mid = a['sh'].lerp(a['el'], 0.5) + V((0, -0.006, 0))
        mb.ell(mid, r0 * 1.02, r0 * 1.04, r0 * 1.5, rot=q, stiff=1.2)                    # biceps
        mb.taper(a['el'], a['wr'], r1, r2, gap_a=True)
        mb.ell(a['el'].lerp(a['wr'], 0.32), r1 * 1.08, r1 * 1.02, r1 * 1.55, rot=q, stiff=1.2)  # forearm muscle
    # ---- legs + feet
    t0, t1, t2 = B.legr
    for side in ('Left', 'Right'):
        L = B.leg_[side]
        mb.taper(L['hip'] + V((0, 0, 0.03)), L['knee'], t0 * 0.95, t0 * 0.7, gap_b=True)
        qt = V((0, 0, 1)).rotation_difference((L['knee'] - L['hip']).normalized())
        mb.ell(L['hip'].lerp(L['knee'], 0.35), t0 * 1.05, t0 * 1.05, t0 * 2.0, rot=qt, stiff=1.2)          # thigh
        mb.taper(L['knee'], L['ankle'], t0 * 0.66, t2, gap_a=True)
        mb.ell(L['knee'].lerp(L['ankle'], 0.3) + V((0, 0.012, 0)), t1, t1 * 1.05, t1 * 1.9, stiff=1.2)   # calf
        fl, fw, fh = B.foot
        mid = V((L['ankle'].x, L['ankle'].y - fl * 0.28, fh * 0.5))
        mb.ell(mid, fw * 0.5, fl * 0.5, fh * 0.55, stiff=2.2)
        mb.ball(V((L['ankle'].x, L['ankle'].y + 0.02, fh * 0.55)), fh * 0.55)
    if extra:
        extra(mb)
    ob = mb.to_mesh(sc, name)
    smooth(ob)
    return ob


def B_jaw(B):
    return getattr(B, 'jaw', 1.0)


# ------------------------------------------------------------------------------------------------ hands

def build_fist(sc, B, side, name, glove):
    """A closed fist (mitten-like knuckles + thumb) at the wrist, its knuckles along the arm direction."""
    a = B.arm[side]
    d = a['dir']
    s = 1 if side == 'Left' else -1
    k = B.hand * glove
    mb = MB(sc, "MBF_" + name, res=0.007)
    # hand frame: f = along the arm, o = outward (back of the hand faces outward/forward a bit)
    f = d.normalized()
    o = V((s, 0, 0)).cross(f).cross(f).normalized() * -1   # perpendicular in the arm plane, outward
    fw = FWD
    c = a['wr'] + f * 0.055 * k
    mb.ell(c, 0.045 * k, 0.05 * k, 0.045 * k, rot=V((0, 0, 1)).rotation_difference(f), stiff=2.0)
    mb.ell(c + f * 0.035 * k + fw * 0.01 * k, 0.046 * k, 0.034 * k, 0.04 * k, rot=V((0, 0, 1)).rotation_difference(f), stiff=2.2)  # knuckles
    mb.ell(c + fw * 0.04 * k - f * 0.005 * k + o * 0.005, 0.017 * k, 0.017 * k, 0.03 * k, stiff=1.6)  # thumb
    ob = mb.to_mesh(sc, name)
    smooth(ob)
    return ob


def build_open_hand(sc, B, side, name, glove, curl=0.12, spread=1.0, thumb_in=0.0):
    """A jointed hand: a slightly cupped palm with knuckle pads, four fingers of three tapering phalanges each (curling
    toward the palm by `curl` per joint, ring / pinky a little more, fanned by `spread`) and a two-joint thumb off the
    palm's side (`thumb_in` 0 = out like a waving hand, 1 = tucked along the index like a relaxed one). At rest the palm
    faces the figure's front (-Y) and the fingers point along the arm."""
    a = B.arm[side]
    f = a['dir'].normalized()
    s = 1 if side == 'Left' else -1
    k = B.hand * glove
    w = f.cross(FWD).normalized()
    if w.x * s < 0:
        w = -w                                   # w: across the palm, toward the little finger side (outward)
    palm_n = FWD                                 # the palm side
    mb = MB(sc, "MBO_" + name, res=0.0042)
    wr = a['wr']
    pc = wr + f * 0.05 * k
    mb.ell(pc - palm_n * 0.002, 0.037 * k, 0.04 * k, 0.0135 * k, rot=_frame(w, f, FWD), stiff=2.0)       # palm
    mb.ell(wr + f * 0.018 * k, 0.025 * k, 0.02 * k, 0.014 * k, rot=_frame(w, f, FWD), stiff=1.5)          # heel / wrist
    mb.ell(pc - w * 0.02 * k + palm_n * 0.006 * k - f * 0.01 * k, 0.014 * k, 0.022 * k, 0.01 * k, rot=_frame(w, f, FWD), stiff=1.3)  # thumb mound
    fingers = ((-0.024, 0.078, 0.0094, 1.0), (-0.008, 0.087, 0.0097, 1.05), (0.008, 0.081, 0.0093, 1.2), (0.023, 0.065, 0.0085, 1.4))
    for (off, ln, r, ck) in fingers:
        base = pc + f * 0.036 * k + w * off * k
        d = (f + w * off * 1.6 * spread).normalized()
        mb.ball(base, r * 1.05 * k, stiff=1.4)                                                              # knuckle
        p = base
        for j, share in enumerate((0.45, 0.31, 0.24)):
            ang = curl * ck * (0.8 + 0.25 * j)
            axis = d.cross(palm_n).normalized()
            d = (Quaternion(axis, ang) @ d).normalized()         # bend toward the palm (axis x d = the palm side)
            q = p + d * ln * share * k
            mb.cap(p, q, r * (1.0 - 0.13 * j) * k, stiff=2.0)
            p = q
    # thumb: from the mound, out and forward; tucked = swung in along the index
    tb = pc - w * 0.03 * k - f * 0.012 * k + palm_n * 0.005 * k
    td = (-w * (1.0 - 0.55 * thumb_in) + f * (0.75 + 0.4 * thumb_in) + palm_n * (0.35 + 0.25 * thumb_in)).normalized()
    p = tb
    for j, (ln, r) in enumerate(((0.028, 0.0108), (0.024, 0.0096))):
        axis = td.cross(palm_n).normalized()
        td = (Quaternion(axis, 0.15 + 0.25 * thumb_in) @ td).normalized()
        q = p + td * ln * k
        mb.cap(p, q, r * k, stiff=2.0)
        p = q
    ob = mb.to_mesh(sc, name)
    smooth(ob)
    return ob


def _frame(x, y, z):
    """Quaternion of the frame whose local axes are x, y, z (z recomputed orthogonal)."""
    x = V(x).normalized()
    y = V(y).normalized()
    z = x.cross(y).normalized()
    y = z.cross(x).normalized()
    return Matrix((x, y, z)).transposed().to_quaternion()


# ------------------------------------------------------------------------------------------------ face

def build_eyes(sc, B, body, pal, white, pupil, iris=None, size=1.0, gap=None, height=0.47, glow=False, lids=None,
               w=0.022, h=0.028, pupil_size=1.0, look=(0.0, 0.0), lid=0.0, lid_tilt=0.0, lid_col=None, tilt=0.0):
    """Cartoon eyes on the face: white ellipses (w x h) + pupils, and optional upper lids (skin over the top lid share of
    the eye, tilted lid_tilt degrees: + = inner corners down = determined / angry, - = sad / kind)."""
    hw = B.headw
    gap = gap if gap is not None else hw * 0.21
    z = B.chin_z + B.head * height
    out = []
    for s in (1, -1):
        p, n = raycast_surface(body, V((s * gap, -0.5, z)), V((0, 1, 0)))
        q = face_rot(n) @ Quaternion((0, 0, 1), math.radians(tilt * s))
        ew = prim_ellipsoid(sc, "eye", p + n * 0.002, (w * size, h * size, 0.006), rot=q, seg=14, ring=8)
        set_mat(ew, pal, white)
        out.append(ew)
        if pupil:
            off = q.to_matrix() @ V((-s * 0.003 + look[0] * 0.006, -0.002 + look[1] * 0.006, 0))
            pp = prim_ellipsoid(sc, "pupil", p + n * 0.006 + off, (0.009 * size * pupil_size, 0.012 * size * pupil_size, 0.004), rot=q, seg=10, ring=6)
            set_mat(pp, pal, pupil)
            out.append(pp)
        if lid > 0 and lid_col:
            ql = q @ Quaternion((0, 0, 1), math.radians(-lid_tilt * s))
            up = ql.to_matrix() @ V((0, 1, 0))
            lc = p + n * 0.008 + up * (h * size * (2.0 - 2.0 * lid))
            ld = prim_ellipsoid(sc, "lid", lc, (w * size * 1.25, h * size * 1.05, 0.006), rot=ql, seg=14, ring=8)
            set_mat(ld, pal, lid_col)
            out.append(ld)
    return out


def build_brows(sc, B, body, pal, col, height=0.6, gap=None, tilt=0.15, thick=0.008, length=0.045, arch=0.002):
    hw = B.headw
    gap = gap if gap is not None else hw * 0.21
    z = B.chin_z + B.head * height
    out = []
    for s in (1, -1):
        p, n = raycast_surface(body, V((s * gap, -0.5, z)), V((0, 1, 0)))
        side = V((s, 0, 0))
        a = p + n * 0.006 - side * length * 0.5 - UP * tilt * length * 0.5
        b = p + n * 0.006 + side * length * 0.5 + UP * tilt * length * 0.5
        ob = prim_tube(sc, "brow", [a, (a + b) * 0.5 + n * 0.002 + UP * arch, b], [thick * 0.8, thick, thick * 0.55], seg=6)
        set_mat(ob, pal, col)
        out.append(ob)
    return out


def build_mouth(sc, B, body, pal, col, height=0.2, width=0.05, smile=0.012, thick=0.0055, style='smile', teeth=None, tongue=None):
    """Mouth styles: smile (a curved line), smirk (one corner up), stern (flat, corners down), calm (short soft curve),
    grin (open D shape with a row of teeth), open (a laughing / shouting oval with a tongue). Returns a list of parts."""
    z = B.chin_z + B.head * height
    out = []
    if style in ('grin', 'open'):
        if style == 'grin':
            outline = [(-0.5, 0.18), (-0.25, 0.22), (0.0, 0.23), (0.25, 0.22), (0.5, 0.18), (0.38, -0.12), (0.18, -0.3),
                       (0.0, -0.34), (-0.18, -0.3), (-0.38, -0.12)]
        else:
            # a laughing D: the top lip curving up at the corners, a deep round bottom
            outline = [(-0.5, 0.24), (-0.25, 0.13), (0.0, 0.1), (0.25, 0.13), (0.5, 0.24)] +                       [(math.cos(a) * 0.5, math.sin(a) * 0.5 + 0.08) for a in [-k * math.pi / 10 for k in range(1, 10)]]
        m = decal(sc, body, "mouth", outline, V((0, -0.6, z)), width, 0.003, pal, col, lift=0.0015, subdiv=1)
        out.append(m)
        if style == 'grin' and teeth:
            tt = [(-0.42, 0.14), (0.42, 0.14), (0.36, -0.02), (-0.36, -0.02)]
            out.append(decal(sc, body, "teeth", tt, V((0, -0.6, z)), width, 0.002, pal, teeth, lift=0.004, subdiv=1))
        if style == 'open' and tongue:
            tg = [(math.cos(a) * 0.26, math.sin(a) * 0.11 - 0.26) for a in [k * math.pi / 6 for k in range(12)]]
            out.append(decal(sc, body, "tongue", tg, V((0, -0.6, z)), width, 0.002, pal, tongue, lift=0.004, subdiv=1))
        return out
    pts = []
    n = 7
    for i in range(n):
        t = i / (n - 1.0) - 0.5
        x = t * width
        if style == 'smirk':
            dz = smile * (2.6 * t * t - 0.2) + smile * 1.4 * t
        elif style == 'stern':
            dz = -abs(t) ** 2 * smile * 1.6
        elif style == 'calm':
            x *= 0.7
            dz = smile * 0.6 * (4 * t * t - 0.25) * 2
        else:
            dz = smile * (4 * t * t - 0.25) * 2
        p, nn = raycast_surface(body, V((x, -0.5, z + dz)), V((0, 1, 0)))
        pts.append(p + nn * 0.002)
    k = 1.25 if style == 'stern' else 1.0
    rad = [thick * k * (0.55 + 0.45 * math.sin(math.pi * i / (n - 1))) for i in range(n)]
    ob = prim_tube(sc, "mouth", pts, rad, seg=6)
    set_mat(ob, pal, col)
    out.append(ob)
    return out
