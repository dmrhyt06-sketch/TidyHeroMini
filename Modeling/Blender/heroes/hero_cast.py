# The seven heroes. Each builder returns (Body, parts, palette, cape chain info or None).
# Look rules (CLAUDE.md): flat, mid-value, saturated (S 50-75 %, V 55-90 %), darks hue-shifted (never black), only small
# glowing bits (palette glow -> TripoFigure shader, capped under the bloom threshold). Archetypes only, our own shapes.
# Every painted region is a signed field (> 0 inside) cut exactly into the mesh (hero_lib.cut_iso): clean borders.

BODY_TRIS = 9500
HAND_TRIS = 520
OPEN_TRIS = 1100   # the open / relaxed hands keep their finger joints


def base(sc, B, pal, name, suit, skin, extra=None, body_tris=BODY_TRIS):
    body = build_body(sc, B, name + "_body", extra=extra)
    decimate(body, min(1.0, body_tris / max(1, tris(body))))
    set_mat(body, pal, suit)
    paint_fields(body, pal, [(skin, F_head(B))])
    return tag(body, 'skin')


def hands(sc, B, pal, col, glove=1.0, open_col=None):
    """Per hand: the fist, the open waving palm (fingers almost straight, thumb out) and the relaxed hand (fingers gently
    curled, thumb in) the other arm lets hang while waving; the game shows one of the three (TripoSkin)."""
    out = []
    for s in ('Left', 'Right'):
        sfx = "_L" if s == 'Left' else "_R"
        f = build_fist(sc, B, s, "fist" + s, glove)
        decimate(f, min(1.0, HAND_TRIS / max(1, tris(f))))
        set_mat(f, pal, col)
        o = build_open_hand(sc, B, s, "open" + s, glove, curl=0.07, spread=1.0, thumb_in=0.0)
        decimate(o, min(1.0, OPEN_TRIS / max(1, tris(o))))
        set_mat(o, pal, open_col or col)
        r = build_open_hand(sc, B, s, "relax" + s, glove, curl=0.28, spread=0.45, thumb_in=0.8)
        decimate(r, min(1.0, OPEN_TRIS / max(1, tris(r))))
        set_mat(r, pal, open_col or col)
        out += [tag(f, 'rigid:TH_Fist' + sfx), tag(o, 'rigid:TH_OpenHand' + sfx), tag(r, 'rigid:TH_RelaxHand' + sfx)]
    return out


def mouth(sc, B, surf, pal, col="mouth", width=0.05, smile=0.012, height=0.2, style='smile', teeth=None, tongue=None):
    """The mouth parts (a list), rigid on the head; see build_mouth for the styles."""
    return [tag(o, 'rigid:Head') for o in build_mouth(sc, B, surf, pal, col, width=width, smile=smile, height=height,
                                                       style=style, teeth=teeth, tongue=tongue)]


def collar(sc, B, body, pal, col, h=0.03, offset=0.006, flare=0.006):
    """A band round the base of the neck."""
    return [tag(band(sc, body, "collar", V((0, 0.012, B.sh_z + 0.01 + h * 0.5)), UP, h, pal, col, offset=offset, thick=0.012,
                     flare=flare, max_r=0.1), 'copy')]


def clasps(sc, B, body, pal, col, outline, size=0.06):
    out = []
    for s in (1, -1):
        out.append(tag(decal(sc, body, "clasp", outline, V((s * B.shoulder * 0.3, -0.6, B.sh_z - 0.02)), size, 0.012, pal, col, lift=0.006), 'copy'))
    return out


def tri_wave(x):
    f = x - math.floor(x)
    return 1 - 4 * abs(f - 0.5)

# ================================================================================================ TEAM

def build_team(sc):
    """The leader in the TRADITIONAL costume, in detail: a two-tone suit (violet with a dark violet yoke and side panels,
    gold piping along every seam), dark trunks over the tights, a wide gold belt with pouches, gold epaulettes holding a
    full cape with a gold lining, tall boots with gold cuffs and a front stripe, short flared gloves, a big hexagon-chevron
    emblem. Domino mask with white lenses, heavy brows, cleft chin and a confident toothy grin; neat hair with a front wave."""
    pal = Palette()
    pal.add("suit", "#7E3F9E"); pal.add("dark", "#5B2C78"); pal.add("gold", "#E2AA48"); pal.add("skin", "#B9805A")
    pal.add("mask", "#4A2466"); pal.add("hair", "#4A3046"); pal.add("lens", "#F4F0E8"); pal.add("mouth", "#5A2A36")
    pal.add("teeth", "#F4F0E8"); pal.add("brow", "#3E2840")
    pal.add("capeout", "#4B2E83"); pal.add("capein", "#E2AA48"); pal.add("embl", "#F2C760", glow=0.35)
    B = Body(height=1.9, head=0.3, headw=0.215, shoulder=0.47, chest=(0.45, 0.27, 0.35), waist=(0.3, 0.2), hips=(0.33, 0.22),
             armr=(0.062, 0.053, 0.043), legr=(0.096, 0.071, 0.052), delt=0.088, pecs=0.085, jaw=1.3, trap=1.2, neckr=1.15,
             hand=1.1, foot=(0.26, 0.1, 0.085), nose=0.95,
             face=dict(jaww=1.12, cleft=True, brow=1.2, nose_len=1.1, cheek=0.6))
    body = base(sc, B, pal, "team", "suit", "skin")
    torso = F_torso(B)
    def trunks(p):
        if p.z > B.hip_z + 0.1:
            return -1.0
        a = abs(leg_angle(B, p)) if p.z < B.hip_z + 0.02 else 0.0
        z_open = B.hip_z - 0.11 + 0.1 * (1.0 - a / math.pi)
        return min((B.hip_z + 0.07) - p.z, p.z - z_open, F_not(F_arm(B))(p))
    def yoke_z(p):
        return B.sh_z - 0.05 - max(0.0, 0.18 - abs(p.x)) * 0.9 if p.y < 0.02 else B.sh_z - 0.14
    yoke = lambda p: min(p.z - yoke_z(p), (B.chin_z - 0.005) - p.z)
    pipe_y = lambda p: min(0.009 - abs(p.z - yoke_z(p) + 0.012), (B.chin_z - 0.005) - p.z, p.z - (B.hip_z + 0.2))
    side_ang = lambda p: abs(math.atan2(p.y, abs(p.x)))
    sides = lambda p: min((0.3 - side_ang(p)) * 0.1, torso(p), yoke_z(p) - p.z)
    pipe_s = lambda p: min((0.05 - abs(side_ang(p) - 0.33)) * 0.1, torso(p), yoke_z(p) - p.z)
    leg_stripe = lambda p: min((0.06 - abs(abs(leg_angle(B, p)) - math.pi / 2)) * 0.1, (B.hip_z - 0.12) - p.z, -p.y)
    paint_fields(body, pal, [("dark", trunks), ("dark", yoke), ("dark", sides), ("gold", pipe_y), ("gold", pipe_s), ("gold", leg_stripe)])
    parts = [body]
    parts += boots(sc, B, body, pal, "dark", 0.43, cuff="gold", flare=0.03, cuff_h=0.04)
    parts += gloves(sc, B, body, pal, "dark", cuff_t=0.72, cuff="gold", flare=0.03)
    parts += belt(sc, B, body, pal, "gold", B.hip_z + 0.085, h=0.07, buckle="dark", buckle_shape=hexagon(0.5), buckle_size=0.085)
    for x in (-0.15, 0.15):
        parts += pouch(sc, B, body, pal, "dark", x, B.hip_z + 0.085, size=(0.055, 0.03, 0.06), flap="gold")
    parts += emblem(sc, body, B, pal, hexagon(0.5), "gold", size=0.2, z=B.sh_z - 0.17, rim="dark", rim_w=0.014)
    parts += emblem(sc, body, B, pal, scale_pts(CHEVRON, 0.6), "embl", size=0.2, z=B.sh_z - 0.17, depth=0.018)
    # epaulettes: a gold plate on each shoulder, fringed with three short tabs
    for side in ('Left', 'Right'):
        a = B.arm[side]
        s = 1 if side == 'Left' else -1
        c = a['sh'] + V((s * 0.0, 0, 0.05))
        parts.append(pad(sc, pal, "gold", c, (0.08, 0.075, 0.022), rot=Quaternion((0, 1, 0), math.radians(-24 * s)), name="epaulette"))
        for k in range(3):
            root = c + V((s * 0.06, (k - 1) * 0.04, -0.02))
            parts.append(blade(sc, pal, "gold", root, root + V((s * 0.02, 0, -0.045)), 0.022, thick=0.008, normal=V((s, 0, 0)), name="tab"))
    mask = domino_f(sc, B, body, pal, "mask", height=0.5, h=0.07, wing=0.3, wing_up=0.15)
    parts.append(mask)
    parts += lenses(sc, B, mask, pal, "lens", height=0.5, tilt=10, w=0.028, h=0.02)
    for o in build_brows(sc, B, mask, pal, "brow", height=0.63, tilt=-0.08, thick=0.011, length=0.05):
        parts.append(tag(o, 'rigid:Head'))
    parts += mouth(sc, B, body, pal, width=0.07, height=0.2, style='grin', teeth="teeth")
    parts.append(hair_f(sc, B, body, pal, "hair", front_z=0.72, side_z=0.56, back_z=0.3, offset=0.016))
    p0, n0 = scalp_point(B, body, -8, 66, inset=0.0)
    parts += spikes(sc, B, pal, "hair", [(p0 - n0 * 0.02, p0 + V((0.05, -0.035, 0.02)), 0.045, V((0.0, -0.02, 0.03)))])
    parts += hands(sc, B, pal, "dark", glove=1.05)
    parts.append(cape(sc, B, pal, "capeout", "capein", length=1.15, top_w=0.44, bot_w=0.9, folds=4, fold_amp=0.022))
    parts += clasps(sc, B, body, pal, "gold", hexagon(0.5), size=0.065)
    return B, parts, pal, cape_info(B, length=1.15)

# ================================================================================================ EMBER

def build_ember(sc):
    """Fire, the SPEEDSTER in a racing suit: a fully closed red cowl with amber racing goggles (no face, no hair shows;
    never a head of flame), yellow flames licking up from deep-red boots and gloves, a crossed chest harness with a flame
    buckle, shoulder / elbow / knee pads, vented forearm bracers, a belt with pouches and the two-tailed flame scarf."""
    pal = Palette()
    pal.add("suit", "#DE5937"); pal.add("deep", "#A8392E"); pal.add("flame", "#F2B33D"); pal.add("skin", "#D9A07A")
    pal.add("cowl", "#B8402F"); pal.add("frame", "#5E2630"); pal.add("lens", "#F7B24A", glow=0.55); pal.add("pad", "#7A2730")
    pal.add("strap", "#5E2630"); pal.add("scarf", "#F2B33D"); pal.add("scarf2", "#E8742F"); pal.add("embl", "#F7CE5A", glow=0.6)
    pal.add("tip", "#FFD978", glow=0.75); pal.add("ember", "#FFB15A", glow=0.6)
    B = Body(height=1.84, head=0.29, headw=0.2, shoulder=0.41, chest=(0.37, 0.22, 0.31), waist=(0.245, 0.175), hips=(0.29, 0.2),
             armr=(0.051, 0.045, 0.036), legr=(0.082, 0.062, 0.045), delt=0.07, pecs=0.072, jaw=0.95, hand=1.0,
             arml=(0.28, 0.26), leg=0.48, foot=(0.25, 0.09, 0.08), nose=0.7,
             face=dict(jaww=0.86, nose_len=0.8, nose_w=0.8, crown=0.97, ears=0.6))
    body = base(sc, B, pal, "ember", "suit", "cowl")
    def leg_flame(edge0, amp):
        def f(p):
            a = leg_angle(B, p)
            edge = edge0 + amp * tri_wave(a * 3 / math.pi + 0.25) + amp * 0.5 * tri_wave(a * 7 / math.pi)
            return min(edge - p.z, (B.hip_z - 0.06) - p.z)
        return f
    def arm_flame(t0, amp):
        def f(p):
            side = 'Left' if p.x > 0 else 'Right'
            t = arm_t(B, side, p)
            a = arm_angle(B, p)
            edge = t0 - amp * tri_wave(a * 3 / math.pi) - amp * 0.4 * tri_wave(a * 7 / math.pi + 0.3)
            return min((t - edge) * 0.3, F_arm(B, 0.3)(p))
        return f
    paint_fields(body, pal, [("flame", leg_flame(0.62, 0.09)), ("deep", leg_flame(0.48, 0.06)),
                             ("flame", arm_flame(0.5, 0.1)), ("deep", arm_flame(0.66, 0.06))])
    parts = [body]
    parts += boots(sc, B, body, pal, "deep", 0.2, offset=0.006)
    parts += hands(sc, B, pal, "deep", glove=1.0)
    for side in ('Left', 'Right'):
        a = B.arm[side]
        f = a['dir'].normalized()
        sfx = "_L" if side == 'Left' else "_R"
        c = a['wr'] + f * 0.128 * B.hand + FWD * 0.006
        kn = prim_ellipsoid(sc, "knuckle", c, (0.036, 0.026, 0.008), rot=_frame(f.cross(FWD), FWD, f), seg=12, ring=6)
        set_mat(kn, pal, "ember")
        parts.append(tag(kn, 'rigid:TH_Fist' + sfx))
        # vented bracer: three narrow bands on the forearm
        for k, t in enumerate((0.76, 0.83, 0.9)):
            parts.append(tag(band(sc, body, "vent", a['sh'].lerp(a['wr'], t), f, 0.018, pal, "pad" if k != 1 else "flame",
                                  offset=0.012, thick=0.012, max_r=0.12), 'copy'))
        # shoulder pad
        s = 1 if side == 'Left' else -1
        parts.append(pad(sc, pal, "pad", a['sh'] + V((s * 0.01, 0, 0.045)), (0.075, 0.08, 0.035),
                         rot=Quaternion((0, 1, 0), math.radians(-30 * s)), name="shpad"))
    parts += joint_pads(sc, B, pal, "pad", size=0.95)
    # crossed chest harness + flame buckle
    harness = lambda p: min(max(0.022 - abs((p.z - (B.sh_z - 0.16)) - (p.x) * 1.25), 0.022 - abs((p.z - (B.sh_z - 0.16)) + (p.x) * 1.25)),
                            F_torso(B)(p), p.z - (B.hip_z + 0.12), (B.sh_z + 0.0) - p.z)
    parts.append(plate(sc, B, body, pal, "strap", harness, offset=0.01, thick=0.006, name="harness"))
    parts += emblem(sc, body, B, pal, FLAME, "embl", size=0.09, z=B.sh_z - 0.16, rim="strap", rim_w=0.012)
    parts += belt(sc, B, body, pal, "strap", B.hip_z + 0.09, h=0.045, buckle="flame", buckle_shape=FLAME, buckle_size=0.06)
    for x in (-0.13, 0.13):
        parts += pouch(sc, B, body, pal, "pad", x, B.hip_z + 0.085, size=(0.05, 0.03, 0.05), flap="strap")
    # the closed cowl (the whole head, suit-red; no face, no hair), racing goggles on a strap, a low ridge over the crown
    hw = B.headw
    zc = B.chin_z + B.head * 0.5
    parts.append(head_f(sc, B, body, pal, "cowl", lambda p: 1.0, offset=0.008, name="cowl"))
    parts.append(head_f(sc, B, body, pal, "frame", lambda p: 0.024 - abs(p.z - zc - 0.004), offset=0.016, name="gogglestrap"))
    cowl_surf = parts[-2]
    for s in (1, -1):
        p, n = raycast_surface(cowl_surf, V((s * hw * 0.22, -0.5, zc)), V((0, 1, 0)))
        q = face_rot(n) @ Quaternion((0, 0, 1), math.radians(12 * s))
        fr = prim_ellipsoid(sc, "goggle", p + n * 0.012, (0.036, 0.027, 0.014), rot=q, seg=16, ring=8)
        set_mat(fr, pal, "frame")
        ln = prim_ellipsoid(sc, "gogglelens", p + n * 0.022, (0.028, 0.02, 0.008), rot=q, seg=16, ring=8)
        set_mat(ln, pal, "lens")
        parts += [tag(fr, 'rigid:Head'), tag(ln, 'rigid:Head')]
    parts.append(fin(sc, B, pal, "deep", [(0.0, -0.06, B.head_top - 0.02), (0.0, 0.05, B.head_top - 0.01), (0.0, 0.13, B.head_top - 0.09)],
                     [0.012, 0.02, 0.008], thick=0.022, mode='rigid:Head', up=V((0, 0.0, 1)), name="ridge"))
    parts += collar(sc, B, body, pal, "scarf", h=0.065, offset=0.014, flare=0.01)
    parts += scarf_tails(sc, B, pal, "scarf", "scarf2", "tip")
    return B, parts, pal, cape_info(B, top_z=B.sh_z + 0.03, length=0.95, spread=0.07)

def scarf_tails(sc, B, pal, col, col2, tip, length=0.95, width=0.11):
    """Two flat ribbon tails from a knot at the back of the neck, the ends torn into flame tongues."""
    out = []
    y0 = B.chest[1] * 0.5 - 0.01
    z0 = B.sh_z + 0.04
    for s, ln, sway in ((1, length, 0.035), (-1, length * 0.84, -0.045)):
        nv, nu = 14, 4
        bm = bmesh.new()
        rows = []
        for j in range(nv + 1):
            v = j / nv
            w = width * (1 - 0.2 * v)
            x = s * (0.03 + 0.06 * v) + sway * math.sin(v * 3.0)
            y = y0 + 0.03 + 0.12 * v + 0.015 * math.sin(v * 9)
            z = z0 - ln * v
            rows.append([bm.verts.new((x + (i / nu - 0.5) * w, y + 0.01 * math.sin(i / nu * math.pi), z)) for i in range(nu + 1)])
        for j in range(nv):
            for i in range(nu):
                bm.faces.new((rows[j][i], rows[j][i + 1], rows[j + 1][i + 1], rows[j + 1][i]))
        end = rows[-1]
        for i, h in enumerate((0.07, 0.13, 0.05, 0.1)):
            m = (end[i].co + end[i + 1].co) * 0.5 + V((0, 0.012, -h))
            bm.faces.new((end[i], end[i + 1], bm.verts.new(m)))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        ob = mesh_obj(sc, "scarf", bm)
        md = ob.modifiers.new("sol", 'SOLIDIFY'); md.thickness = 0.009; md.offset = 0
        apply_mods(ob)
        smooth(ob)
        for c in (col, col2, tip):
            ob.data.materials.append(pal.mat(c))
        for p in ob.data.polygons:
            q = (z0 - p.center.z) / ln
            p.material_index = 2 if q > 0.97 else 1 if q > 0.6 else 0
        out.append(tag(ob, 'cape'))
    return out

# ================================================================================================ TIDE

def build_tide(sc):
    """Water, the AQUATIC diver in light armour: a fully closed dive helmet (a smooth shell with a wide glowing aqua face
    visor, gill ridges and a dorsal fin crest; the dark ponytail out of the back), a deep-blue scale breastplate with a
    wave emblem, fanned shell pauldrons, hip fins, wrist / calf fins, fin-backed boots, and a foam wave rising up the legs."""
    pal = Palette()
    pal.add("suit", "#3D80CC"); pal.add("deep", "#2A5C9C"); pal.add("scale", "#3570B8"); pal.add("foam", "#DDF0F7")
    pal.add("aqua", "#6FCFD0"); pal.add("skin", "#2A5C9C"); pal.add("hair", "#2E3558"); pal.add("visor", "#9FEBE6", glow=0.7)
    pal.add("embl", "#DDF0F7", glow=0.4); pal.add("shell", "#2A5C9C"); pal.add("shell2", "#4D93D6")
    B = Body(height=1.8, head=0.29, headw=0.195, shoulder=0.38, chest=(0.33, 0.21, 0.28), waist=(0.225, 0.165), hips=(0.33, 0.215),
             armr=(0.044, 0.039, 0.032), legr=(0.086, 0.062, 0.043), delt=0.058, pecs=0.05, female=True, jaw=0.82, neckr=0.85,
             hand=0.95, arml=(0.27, 0.25), leg=0.5, foot=(0.24, 0.085, 0.075), legspread=0.1, trap=0.8, nose=0.8,
             face=dict(jaww=0.9, cheek=1.0, nose_len=0.9))
    body = base(sc, B, pal, "tide", "suit", "skin")
    def crest(p):
        a = leg_angle(B, p)
        return 0.62 + 0.05 * math.sin(a * 2 + 0.6)
    water = lambda p: min(crest(p) - 0.03 - p.z, (B.hip_z - 0.06) - p.z)
    foam = lambda p: min(0.024 - abs(p.z - (crest(p) - 0.006)), (B.hip_z - 0.06) - p.z)
    # scale rows on the breastplate area are a plate (below); the suit gets deep side seams
    seams = lambda p: min((0.2 - abs(math.atan2(p.y, abs(p.x)))) * 0.1, F_torso(B)(p))
    paint_fields(body, pal, [("deep", water), ("foam", foam), ("deep", seams)])
    parts = [body]
    parts += boots(sc, B, body, pal, "deep", 0.36, offset=0.007, cuff="aqua", flare=0.012, cuff_h=0.025)
    parts += gloves(sc, B, body, pal, "deep", cuff_t=0.66, cuff="aqua", flare=0.012, cuff_h=0.025)
    parts += hands(sc, B, pal, "deep", glove=0.95)
    # breastplate: one smooth shell over the chest (front + back), aqua rims, a big wave on it
    torso = F_torso(B)
    bp = plate(sc, B, body, pal, "shell", F_and(torso, lambda p: p.z - (B.hip_z + 0.33), lambda p: (B.sh_z - 0.01) - p.z),
               offset=0.016, thick=0.01, name="breastplate")
    parts.append(bp)
    parts.append(tag(band(sc, body, "bprim", V((0, 0.0, B.hip_z + 0.335)), UP, 0.018, pal, "aqua", offset=0.02, thick=0.012, max_r=0.4, seg=36), 'copy'))
    parts.append(tag(decal(sc, bp, "wave", WAVE, V((0, -0.6, B.sh_z - 0.13)), 0.14, 0.01, pal, "embl", lift=0.002), 'copy'))
    parts += belt(sc, B, body, pal, "aqua", B.hip_z + 0.09, h=0.03)
    # fanned shell pauldrons
    for side in ('Left', 'Right'):
        a = B.arm[side]
        s = 1 if side == 'Left' else -1
        for k in range(3):
            ang = math.radians(-25 + 25 * k)
            c = a['sh'] + V((s * (0.02 + 0.012 * k), 0.012 * (k - 1), 0.05 - 0.02 * k))
            parts.append(pad(sc, pal, "shell2" if k == 1 else "shell", c, (0.065 - 0.008 * k, 0.07, 0.026),
                             rot=Quaternion((0, 1, 0), math.radians(-35 * s)) @ Quaternion((0, 0, 1), ang), name="shellpad"))
    # hip fins
    for s in (1, -1):
        h0 = V((s * B.hips[0] * 0.52, 0.0, B.hip_z + 0.04))
        parts.append(fin(sc, B, pal, "aqua", [h0, h0 + V((s * 0.01, 0.03, -0.09)), h0 + V((s * 0.015, 0.07, -0.18))], [0.0, 0.06, 0.0],
                         thick=0.01, up=V((s, 0.3, 0)), mode='copy', name="hipfin"))
    # the closed dive helmet: a smooth shell (not following the face), a wide face visor, gill ridges, the crest
    hw = B.headw
    helm = prim_ellipsoid(sc, "divehelm", B.head_c + V((0, -0.01, -0.012)), (hw * 0.62, hw * 0.7, B.head * 0.6), seg=28, ring=18)
    set_mat(helm, pal, "deep")
    parts.append(tag(helm, 'rigid:Head'))
    hz = B.head_c.z
    visor = lambda p: min((hz + B.head * 0.16) - p.z, p.z - (hz - B.head * 0.2), -p.y - hw * 0.18,
                          1.0 - ((p.x / (hw * 0.5)) ** 2 + ((p.z - hz) / (B.head * 0.36)) ** 2) * 0.9)
    parts.append(tag(shell_f(sc, helm, "facevisor", visor, 0.006, pal, "visor", solid=0.004), 'rigid:Head'))
    for s in (1, -1):
        for k in range(3):
            g = V((s * hw * 0.6, 0.02 - k * 0.012, hz - 0.03 - k * 0.022))
            parts.append(pad(sc, pal, "aqua", g, (0.006, 0.03, 0.006), rot=Quaternion((0, 0, 1), math.radians(20 * s)), mode='rigid:Head', name="gill"))
    parts.append(fin(sc, B, pal, "aqua", [(0.0, -0.07, B.head_top - 0.02), (0.0, 0.02, B.head_top + 0.035), (0.0, 0.11, B.head_top - 0.03)],
                     [0.0, 0.085, 0.04], thick=0.016, mode='rigid:Head', up=V((0, 0.45, 1))))
    p, n = scalp_point(B, body, 180, 22, inset=0.0)
    p = p + V((0, 0.03, 0))
    pts = [p, p + V((0, 0.06, -0.04)), p + V((0, 0.1, -0.14)), p + V((0, 0.115, -0.26)), p + V((0, 0.1, -0.37))]
    pt = prim_tube(sc, "ponytail", pts, [0.03, 0.034, 0.03, 0.02, 0.004], seg=10)
    set_mat(pt, pal, "hair")
    parts.append(tag(pt, 'rigid:Head'))
    parts.append(tag(ring(sc, "hairband", p + V((0, 0.02, -0.01)), V((0, 0.6, -0.8)), 0.034, 0.024, 0.012, pal, "aqua"), 'rigid:Head'))
    for side in ('Left', 'Right'):
        a = B.arm[side]
        s = 1 if side == 'Left' else -1
        out = V((s, 0, 0)) - a['dir'] * V((s, 0, 0)).dot(a['dir'])
        out.normalize()
        p0 = a['el'].lerp(a['wr'], 0.2) + out * 0.03
        p1 = a['el'].lerp(a['wr'], 0.8) + out * 0.03
        parts.append(fin(sc, B, pal, "aqua", [p0, (p0 + p1) * 0.5, p1], [0.0, 0.085, 0.0], thick=0.012, up=out, mode='copy'))
        L = B.leg_[side]
        c0 = L['knee'].lerp(L['ankle'], 0.1) + V((0, 0.06, 0))
        c1 = L['knee'].lerp(L['ankle'], 0.55) + V((0, 0.05, 0))
        parts.append(fin(sc, B, pal, "aqua", [c0, (c0 + c1) * 0.5, c1], [0.0, 0.1, 0.0], thick=0.012, up=V((0.3 * s, 1, 0.2)), mode='copy'))
    return B, parts, pal, None

def fin(sc, B, pal, col, spine, heights, thick=0.01, up=UP, mode='copy', name="fin"):
    """A fin: a thin plate along a spine polyline rising heights[i] along `up`, swept back toward the spine's end."""
    spine = [V(p) for p in spine]
    up = V(up).normalized()
    bm = bmesh.new()
    n = 11
    base_v, top = [], []
    taper = heights[0] == 0 and heights[-1] == 0
    for i in range(n):
        t = i / (n - 1)
        k = t * (len(spine) - 1)
        i0 = min(int(k), len(spine) - 2)
        f = k - i0
        p = spine[i0].lerp(spine[i0 + 1], f)
        h = heights[i0] * (1 - f) + heights[i0 + 1] * f
        if taper:
            h = max(heights) * math.sin(math.pi * t) ** 0.8 * (0.6 + 0.4 * t)
        base_v.append(bm.verts.new(p))
        top.append(bm.verts.new(p + up * h + (spine[-1] - spine[0]).normalized() * h * 0.5))
    for i in range(n - 1):
        bm.faces.new((base_v[i], base_v[i + 1], top[i + 1], top[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = mesh_obj(sc, name, bm)
    md = ob.modifiers.new("sol", 'SOLIDIFY'); md.thickness = thick; md.offset = 0
    apply_mods(ob)
    smooth(ob)
    set_mat(ob, pal, col)
    return tag(ob, mode)

# ================================================================================================ GROVE

def build_grove(sc):
    """Nature, the RUSTIC woodsman: the team's gentle giant in a sleeveless leaf tunic with a pointed leaf hem over forest
    trousers, bare arms wound with vine bands, bark pauldrons / bracers / root boots, a leaf mantle and a hood of leaves.
    No mask: big friendly eyes, bushy brows, a broad nose and a full beard round a laughing open mouth."""
    pal = Palette()
    pal.add("suit", "#45AD53"); pal.add("dark", "#2F7D45"); pal.add("bark", "#7A4A2A"); pal.add("bark2", "#9A6236")
    pal.add("moss", "#93C65A"); pal.add("skin", "#D9A57A"); pal.add("beard", "#7A4A2A"); pal.add("vine", "#3F8C4A")
    pal.add("eyewhite", "#F6F2E6"); pal.add("pupil", "#3A2A24"); pal.add("mouth", "#5A2A2A"); pal.add("tongue", "#C8706A")
    pal.add("embl", "#D7E89A", glow=0.35); pal.add("leaf", "#3F9A4E"); pal.add("leaf2", "#7DBE58")
    B = Body(height=2.0, head=0.32, headw=0.25, shoulder=0.56, chest=(0.54, 0.34, 0.38), waist=(0.42, 0.29), hips=(0.4, 0.27),
             armr=(0.078, 0.068, 0.056), legr=(0.108, 0.086, 0.066), delt=0.105, pecs=0.1, jaw=1.3, trap=1.4, neckr=1.3,
             hand=1.25, leg=0.43, belly=0.02, arml=(0.28, 0.26), foot=(0.29, 0.12, 0.1), legspread=0.13, neck=0.05, nose=1.15,
             face=dict(nose_w=1.45, nose_len=0.9, cheek=1.3, brow=1.0, ears=1.15))
    body = base(sc, B, pal, "grove", "suit", "skin")
    arms_bare = F_arm(B, 0.1)
    def vines(p):
        side = 'Left' if p.x > 0 else 'Right'
        t = arm_t(B, side, p)
        return min(math.cos(arm_angle(B, p) + t * 15.0) - 0.72, arms_bare(p), (0.6 - t) * 0.3)
    paint_fields(body, pal, [("dark", lambda p: (B.hip_z + 0.02) - p.z), ("skin", arms_bare), ("vine", vines)])
    parts = [body]
    parts += boots(sc, B, body, pal, "bark", 0.36, offset=0.012, cuff="bark2", flare=0.03, cuff_h=0.05)
    parts += gloves(sc, B, body, pal, "bark", cuff_t=0.6, offset=0.012, cuff="bark2", flare=0.022, cuff_h=0.07)
    parts += hands(sc, B, pal, "skin", glove=1.2)
    parts += belt(sc, B, body, pal, "bark", B.hip_z + 0.1, h=0.07, buckle="moss", buckle_shape=LEAF, buckle_size=0.085)
    parts.append(skirt(sc, B, pal, "leaf", "dark", B.hip_z + 0.07, 0.26, flare=0.05, body=body, name="tunic",
                       hem=lambda a: 0.07 * abs(math.sin(a * 4.5))))
    parts += emblem(sc, body, B, pal, LEAF, "embl", size=0.15, z=B.sh_z - 0.17, rim="dark", rim_w=0.014)
    for side in ('Left', 'Right'):
        a = B.arm[side]
        s = 1 if side == 'Left' else -1
        for k, (dz, sz, col) in enumerate(((0.02, 1.0, "bark"), (-0.05, 0.85, "bark2"))):
            c = a['sh'] + V((s * 0.02 * k, 0, 0.04 + dz))
            pd = prim_ellipsoid(sc, "pad", c, (0.12 * sz, 0.13 * sz, 0.06 * sz), rot=Quaternion((0, 1, 0), math.radians(-28 * s)), seg=14, ring=8)
            set_mat(pd, pal, col)
            parts.append(tag(pd, 'copy'))
    hw = B.headw
    for o in build_eyes(sc, B, body, pal, "eyewhite", "pupil", height=0.52, w=0.022, h=0.025, pupil_size=1.15, look=(0, 0.2),
                        lid=0.0):
        parts.append(tag(o, 'rigid:Head'))
    for o in build_brows(sc, B, body, pal, "beard", height=0.67, tilt=-0.04, thick=0.016, length=0.06, arch=0.01):
        parts.append(tag(o, 'rigid:Head'))
    beard_f = lambda p: min((B.chin_z + B.head * 0.34) - p.z, hw * 0.12 - p.y,
                            max(abs(p.x) - 0.04, (B.chin_z + B.head * 0.15) - p.z, p.y + hw * 0.3))
    parts.append(head_f(sc, B, body, pal, "beard", beard_f, offset=0.018, name="beard"))
    parts += mouth(sc, B, body, pal, width=0.06, height=0.23, style='open', tongue="tongue")
    zc = B.chin_z + B.head * 0.5
    def hood(p):
        oval = (p.x / (hw * 0.44)) ** 2 + ((p.z - zc) / (B.head * 0.44)) ** 2
        return max(oval - 1.0, p.y + hw * 0.05) * 0.05
    parts.append(head_f(sc, B, body, pal, "leaf", F_and(hood, lambda p: p.z - (B.chin_z + B.head * 0.1)), offset=0.026, name="hood"))
    for k in range(7):
        ang = math.radians(-105 + 210 * k / 6)
        rootp = V((math.sin(ang) * hw * 0.42, -hw * 0.34, zc + math.cos(ang) * B.head * 0.42))
        outw = V((math.sin(ang), 0.35, math.cos(ang))).normalized()
        parts.append(blade(sc, pal, "leaf2" if k % 2 else "leaf", rootp, rootp + outw * 0.085, 0.09, thick=0.012, normal=V((0, -1, 0.2)), mode='rigid:Head'))
    tipr = V((0, hw * 0.45, B.head_top - 0.06))
    parts.append(blade(sc, pal, "leaf", tipr, tipr + V((0, 0.12, -0.06)), 0.09, thick=0.012, normal=V((0, 0, 1)), mode='rigid:Head'))
    parts.append(cape(sc, B, pal, "leaf", "dark", length=0.62, top_w=0.5, bot_w=0.72, folds=6, fold_amp=0.015,
                      hem=lambda u: 0.09 * abs(math.sin(u * math.pi * 3.0)), name="mantle"))
    return B, parts, pal, cape_info(B, length=0.62, spread=0.12)

# ================================================================================================ SPARK

def build_spark(sc):
    """Electricity, the STREETWEAR teen: a short indigo bomber jacket worn open over the yellow suit (yellow ribbed hem,
    cuffs and a popped collar, a glowing bolt on the chest), indigo zigzag bolts down the legs, copper coil bracers, high-top
    boots, a huge crown of static-charged hair, a glowing visor and a wide excited grin. No cape, no cowl."""
    pal = Palette()
    pal.add("suit", "#F0C63E"); pal.add("indigo", "#3E3A78"); pal.add("jacket", "#46418A"); pal.add("copper", "#C7773A")
    pal.add("skin", "#C88E66"); pal.add("hair", "#5A3A6A"); pal.add("hair2", "#8C64A0"); pal.add("mouth", "#5A2A3A")
    pal.add("teeth", "#F6F2EA"); pal.add("volt", "#FFF0A0", glow=0.75); pal.add("visor", "#FFF6C0", glow=0.7)
    B = Body(height=1.68, head=0.315, headw=0.215, shoulder=0.36, chest=(0.32, 0.2, 0.26), waist=(0.235, 0.165), hips=(0.27, 0.19),
             armr=(0.044, 0.038, 0.032), legr=(0.07, 0.055, 0.042), delt=0.056, pecs=0.06, jaw=0.85, neckr=0.85, trap=0.8,
             hand=1.15, leg=0.46, arml=(0.24, 0.22), foot=(0.24, 0.1, 0.09), legspread=0.09, nose=0.75,
             face=dict(crown=1.05, jaww=0.92, nose_len=0.8, ears=1.2, cheek=0.7))
    body = base(sc, B, pal, "spark", "suit", "skin")
    def leg_bolt(p):
        a = leg_angle(B, p)
        zz = 0.5 * tri_wave(p.z / 0.13)
        return min((0.36 - abs(a - zz)) * 0.1, (B.hip_z - 0.04) - p.z)
    paint_fields(body, pal, [("indigo", leg_bolt)])
    parts = [body]
    parts += boots(sc, B, body, pal, "indigo", 0.3, offset=0.01, cuff="suit", flare=0.014, cuff_h=0.035)
    parts += gloves(sc, B, body, pal, "indigo", cuff_t=0.62, offset=0.008)
    # the open bomber jacket: torso band + sleeves to mid forearm, open down the front
    hem_z = B.hip_z + 0.13
    arm_in = F_arm(B, -0.3, extra=2.2)
    def jacket(p):
        side = 'Left' if p.x > 0 else 'Right'
        t = arm_t(B, side, p)
        torso = min(p.z - hem_z, (B.sh_z + 0.03) - p.z, -F_arm(B, 0.04)(p))
        sleeve = min((0.56 - t) * 0.3, arm_in(p))
        opening = max(abs(p.x) - 0.04 - 0.08 * max(0.0, (B.sh_z - 0.12 - p.z)) , p.y + 0.02)
        return min(max(torso, sleeve), opening, (B.chin_z - 0.02) - p.z)
    jk = tag(shell_f(sc, body, "jacket", jacket, 0.02, pal, "jacket", solid=0.009), 'copy')
    parts.append(jk)
    parts.append(tag(band(sc, body, "jackethem", V((0, 0.0, hem_z + 0.014)), UP, 0.03, pal, "suit", offset=0.024, thick=0.016, max_r=0.4), 'copy'))
    for side in ('Left', 'Right'):
        a = B.arm[side]
        d = (a['wr'] - a['sh']).normalized()
        parts.append(tag(band(sc, body, "jcuff", a['sh'].lerp(a['wr'], 0.55), d, 0.03, pal, "suit", offset=0.026, thick=0.016, max_r=0.15), 'copy'))
        for k, t in enumerate((0.68, 0.78, 0.88)):
            parts.append(tag(band(sc, body, "coil", a['sh'].lerp(a['wr'], t), d, 0.022, pal, "volt" if k == 2 else "copper", offset=0.024, thick=0.016, max_r=0.12), 'copy'))
    parts.append(tag(band(sc, body, "collar", V((0, 0.02, B.sh_z + 0.03)), V((0, 0.25, 1)), 0.055, pal, "suit", offset=0.016, thick=0.012,
                          flare=0.02, max_r=0.12, arc=(math.radians(35), math.radians(325))), 'copy'))
    parts.append(tag(decal(sc, jk, "bolt", BOLT, V((-0.075, -0.6, B.sh_z - 0.14)), 0.08, 0.008, pal, "volt", lift=0.002), 'copy'))
    parts += hands(sc, B, pal, "indigo", glove=1.15)
    parts += belt(sc, B, body, pal, "indigo", B.hip_z + 0.06, h=0.04)
    hw = B.headw
    vz = B.chin_z + B.head * 0.5
    parts.append(head_f(sc, B, body, pal, "indigo", lambda p: min(0.036 - abs(p.z - vz), hw * 0.3 - p.y), offset=0.008, name="visorframe"))
    parts.append(head_f(sc, B, body, pal, "visor", lambda p: min(0.023 - abs(p.z - vz), -hw * 0.1 - p.y), offset=0.016, name="visor"))
    parts += mouth(sc, B, body, pal, width=0.072, height=0.21, style='grin', teeth="teeth")
    parts.append(hair_f(sc, B, body, pal, "hair", front_z=0.66, side_z=0.6, back_z=0.3, offset=0.014))
    import random
    rnd = random.Random(7)
    hs = []
    for ph in (86, 68, 50, 32):
        n = {86: 3, 68: 8, 50: 10, 32: 8}[ph]
        for k in range(n):
            th = 360 * k / n + rnd.uniform(-10, 10) + (20 if ph == 50 else 0)
            if ph < 55 and (th % 360 < 55 or th % 360 > 305):
                continue
            p, nrm = scalp_point(B, body, th, ph, inset=0.0)
            ln = rnd.uniform(0.1, 0.16) * (1.15 if ph > 60 else 1.0)
            tip = p + (nrm + V((0, 0, 0.7 if ph > 40 else 0.25))).normalized() * ln
            hs.append((p - nrm * 0.018, tip, rnd.uniform(0.028, 0.036), V((rnd.uniform(-0.02, 0.02), rnd.uniform(-0.02, 0.02), 0.0))))
    for i, h in enumerate(spikes(sc, B, pal, "hair", hs)):
        if i % 3 == 0:
            set_mat(h, pal, "hair2")
        parts.append(h)
    return B, parts, pal, None

# ================================================================================================ BRIGHTBOLT

def build_brightbolt(sc):
    """Bright energy, the ARMOURED brawler: teal armour plates over a dark teal undersuit (a chest / back plate with a
    glowing bolt, three belly bands, double pauldrons, thigh plates, knee caps, greaves) and huge orange energy gauntlets.
    A fully closed rounded helmet with an orange crest ridge (never wings), a dark jaw guard and an angled glowing visor
    (no face shows; the visor's slant is his determined look). Our own shapes: no round chest lamp, no slit faceplate."""
    pal = Palette()
    pal.add("under", "#1F5E6A"); pal.add("plate", "#2E8C93"); pal.add("plate2", "#3FA3A6"); pal.add("orange", "#E58A3A")
    pal.add("skin", "#1F5E6A"); pal.add("guard", "#1F5E6A"); pal.add("glow", "#FFC27A", glow=0.8); pal.add("visor", "#FFB25E", glow=0.75)
    B = Body(height=1.86, head=0.29, headw=0.218, shoulder=0.5, chest=(0.49, 0.3, 0.34), waist=(0.35, 0.235), hips=(0.35, 0.235),
             armr=(0.07, 0.062, 0.05), legr=(0.1, 0.078, 0.06), delt=0.098, pecs=0.092, jaw=1.35, trap=1.4, neckr=1.4,
             hand=1.0, leg=0.44, arml=(0.27, 0.25), foot=(0.28, 0.115, 0.1), legspread=0.12, nose=0.9)
    body = base(sc, B, pal, "brightbolt", "under", "skin")
    parts = [body]
    torso = F_torso(B)
    # chest + back plate, three belly bands (gaps show the undersuit)
    parts.append(plate(sc, B, body, pal, "plate", F_and(torso, lambda p: p.z - (B.hip_z + 0.34), lambda p: (B.sh_z + 0.01) - p.z),
                       offset=0.022, thick=0.014, name="chestplate"))
    for k, zc in enumerate((B.hip_z + 0.27, B.hip_z + 0.19, B.hip_z + 0.11)):
        parts.append(tag(band(sc, body, "band", V((0, 0.0, zc)), UP, 0.058, pal, "plate2" if k % 2 else "plate", offset=0.016,
                              thick=0.012, flare=0.006, max_r=0.4, seg=36), 'copy'))
    # thighs, knees, greaves
    def thigh(p):
        L = B.leg_['Left' if p.x > 0 else 'Right']
        return min((B.hip_z - 0.09) - p.z, p.z - (L['knee'].z + 0.07), (1.15 - abs(leg_angle(B, p) - math.pi / 2)) * 0.1)
    parts.append(plate(sc, B, body, pal, "plate", thigh, offset=0.018, thick=0.012, name="thighplate"))
    for side in ('Left', 'Right'):
        L = B.leg_[side]
        kp = prim_ellipsoid(sc, "kneecap", L['knee'] + V((0, -B.legr[0] * 0.75, 0)), (0.06, 0.035, 0.065), seg=14, ring=8)
        set_mat(kp, pal, "orange")
        parts.append(tag(kp, 'copy'))
    parts += boots(sc, B, body, pal, "plate", 0.42, offset=0.02, cuff="orange", flare=0.02, cuff_h=0.035)
    for side in ('Left', 'Right'):
        a = B.arm[side]
        s = 1 if side == 'Left' else -1
        for k, (dz, sz, col) in enumerate(((0.035, 1.0, "plate"), (-0.035, 0.86, "orange"))):
            c = a['sh'] + V((s * (0.015 + 0.03 * k), 0, 0.03 + dz))
            pd = prim_ellipsoid(sc, "pauldron", c, (0.13 * sz, 0.135 * sz, 0.07 * sz), rot=Quaternion((0, 1, 0), math.radians(-30 * s)), seg=16, ring=8)
            set_mat(pd, pal, col)
            parts.append(tag(pd, 'copy'))
        d = (a['wr'] - a['sh']).normalized()
        parts.append(tag(band(sc, body, "upperarm", a['sh'].lerp(a['wr'], 0.3), d, 0.09, pal, "plate", offset=0.014, thick=0.014, max_r=0.14), 'copy'))
        ctr = a['sh'].lerp(a['wr'], 0.8)
        parts.append(tag(band(sc, body, "gauntlet", ctr, d, 0.16, pal, "orange", offset=0.014, thick=0.02, flare=0.035, max_r=0.14), 'copy'))
        parts.append(tag(band(sc, body, "gauntrim", ctr + d * 0.07, d, 0.022, pal, "under", offset=0.05, thick=0.014, max_r=0.14), 'copy'))
    parts += gloves(sc, B, body, pal, "orange", cuff_t=0.68, offset=0.01)
    parts += hands(sc, B, pal, "orange", glove=1.45)
    for side in ('Left', 'Right'):
        a = B.arm[side]
        sfx = "_L" if side == 'Left' else "_R"
        f = a['dir'].normalized()
        k = 1.45 * B.hand
        c = a['wr'] + f * 0.125 * k + FWD * 0.008 * k
        pl = prim_ellipsoid(sc, "knuckles", c, (0.04 * k, 0.03 * k, 0.012 * k), rot=_frame(f.cross(FWD), FWD, f), seg=12, ring=6)
        set_mat(pl, pal, "glow")
        parts.append(tag(pl, 'rigid:TH_Fist' + sfx))
    parts += belt(sc, B, body, pal, "orange", B.hip_z + 0.045, h=0.045, buckle="glow", buckle_shape=hexagon(0.5, 0), buckle_size=0.06)
    # the closed helmet: the whole head, a jaw guard, an angled visor, the crest ridge
    hw = B.headw
    zc = B.chin_z + B.head * 0.5
    # a smooth egg of a helmet (never following the nose / eye sockets underneath), the visor and jaw guard cut from it
    helm = prim_ellipsoid(sc, "helmet", B.head_c + V((0, -0.012, -0.014)), (hw * 0.62, hw * 0.72, B.head * 0.6), seg=28, ring=18)
    set_mat(helm, pal, "plate")
    parts.append(tag(helm, 'rigid:Head'))
    hz = B.head_c.z
    visor = lambda p: min(0.019 - abs(p.z - (hz + 0.005 + abs(p.x) * 0.5)), -p.y - hw * 0.2, hw * 0.5 - abs(p.x))
    parts.append(tag(shell_f(sc, helm, "visor", visor, 0.006, pal, "visor", solid=0.004), 'rigid:Head'))
    guard = lambda p: min((hz - B.head * 0.2) - p.z, -p.y - hw * 0.05)
    parts.append(tag(shell_f(sc, helm, "jawguard", guard, 0.008, pal, "guard", solid=0.006), 'rigid:Head'))
    for k in range(3):
        gz = hz - B.head * 0.27 - k * 0.022
        parts.append(tag(shell_f(sc, helm, "grille", lambda p, gz=gz: min(0.005 - abs(p.z - gz), -p.y - hw * 0.4, hw * 0.16 - abs(p.x)),
                                 0.016, pal, "plate2", solid=0.004), 'rigid:Head'))
    parts.append(fin(sc, B, pal, "orange", [(0.0, -0.11, B.head_top - 0.045), (0.0, 0.0, B.head_top + 0.025), (0.0, 0.14, B.head_top - 0.07)],
                     [0.03, 0.045, 0.025], thick=0.034, mode='rigid:Head', up=V((0, 0.0, 1)), name="crest"))
    chest = parts[1]
    parts.append(tag(decal(sc, chest, "bolt", BOLT, V((0, -0.6, B.sh_z - 0.15)), 0.12, 0.012, pal, "glow", lift=0.002), 'copy'))
    return B, parts, pal, None

# ================================================================================================ SOLVANE

def build_solvane(sc):
    """The sun, the REGAL champion in gilded half-armour: a gold breastplate with a big glowing rayed sun, segmented gold
    vambraces and greaves, rayed pauldrons, a long gold tabard (violet edges) front and back from a wide violet sash, violet
    side panels and boots under it, a short deep-teal cape with a pointed tail, a gold circlet with a sun gem, long dark
    hair. No mask: high cheekbones, thin arched brows, glowing almond eyes, a calm, serene mouth. Never the high collar or
    the long white cape of the old source model."""
    pal = Palette()
    pal.add("suit", "#E2AE45"); pal.add("violet", "#7E3F9E"); pal.add("vdark", "#5B2C78"); pal.add("teal", "#2A6E78")
    pal.add("tealin", "#5B2C78"); pal.add("skin", "#B47E5A"); pal.add("hair", "#4A2C24"); pal.add("mouth", "#6A3A38")
    pal.add("sun", "#FFE08A", glow=0.8); pal.add("gold2", "#C98A2E"); pal.add("armour", "#E8B94E"); pal.add("eyes", "#FFE7A0", glow=0.85)
    pal.add("tabard", "#EDBE58"); pal.add("under", "#7E3F9E")
    B = Body(height=1.95, head=0.285, headw=0.2, shoulder=0.45, chest=(0.42, 0.26, 0.34), waist=(0.28, 0.2), hips=(0.31, 0.21),
             armr=(0.056, 0.048, 0.039), legr=(0.088, 0.067, 0.05), delt=0.078, pecs=0.08, jaw=1.0, trap=1.1, hand=1.0,
             leg=0.49, arml=(0.29, 0.27), foot=(0.26, 0.095, 0.08), neck=0.07, nose=0.9, legspread=0.11,
             face=dict(cheek=1.25, nose_len=1.15, nose_w=0.8, jaww=0.92, crown=1.03))
    body = base(sc, B, pal, "solvane", "under", "skin")
    torso = F_torso(B)
    parts = [body]
    # breastplate (front + back of the chest) with a rim, the sun on it
    bp = plate(sc, B, body, pal, "armour", F_and(torso, lambda p: p.z - (B.hip_z + 0.3), lambda p: (B.sh_z + 0.0) - p.z),
               offset=0.02, thick=0.014, name="breastplate")
    parts.append(bp)
    parts.append(tag(band(sc, body, "platerim", V((0, 0.0, B.hip_z + 0.305)), UP, 0.022, pal, "gold2", offset=0.026, thick=0.014, max_r=0.4, seg=36), 'copy'))
    parts.append(tag(decal(sc, bp, "sunrim", star_burst(0.26, 0.5, 12), V((0, -0.6, B.sh_z - 0.15)), 0.2, 0.006, pal, "gold2", lift=0.002), 'copy'))
    parts.append(tag(decal(sc, bp, "sun", star_burst(0.3, 0.5, 12), V((0, -0.6, B.sh_z - 0.15)), 0.17, 0.012, pal, "sun", lift=0.004), 'copy'))
    parts += boots(sc, B, body, pal, "violet", 0.44, offset=0.007, cuff="gold2", flare=0.016, cuff_h=0.03)
    # greaves: gold plates on the shins, a knee cop over each knee
    def shin(p):
        L = B.leg_['Left' if p.x > 0 else 'Right']
        return min((L['knee'].z - 0.05) - p.z, p.z - 0.18, (1.0 - abs(leg_angle(B, p) - math.pi / 2)) * 0.1)
    parts.append(plate(sc, B, body, pal, "armour", shin, offset=0.02, thick=0.012, name="greave"))
    for side in ('Left', 'Right'):
        L = B.leg_[side]
        parts.append(pad(sc, pal, "gold2", L['knee'] + V((0, -B.legr[0] * 0.72, 0.0)), (0.05, 0.018, 0.058), name="kneecop"))
    parts += gloves(sc, B, body, pal, "gold2", cuff_t=0.6, offset=0.01)
    for side in ('Left', 'Right'):
        a = B.arm[side]
        d = (a['wr'] - a['sh']).normalized()
        for k, t in enumerate((0.64, 0.74, 0.84)):
            parts.append(tag(band(sc, body, "vambrace", a['sh'].lerp(a['wr'], t), d, 0.05, pal, "armour" if k != 1 else "gold2",
                                  offset=0.014 + 0.003 * k, thick=0.014, flare=0.008, max_r=0.12), 'copy'))
    parts += hands(sc, B, pal, "gold2", glove=1.0)
    parts += belt(sc, B, body, pal, "vdark", B.hip_z + 0.1, h=0.075, buckle="sun", buckle_shape=star_burst(0.26, 0.5, 8), buckle_size=0.08)
    parts.append(panel(sc, B, pal, "tabard", "violet", B.hip_z + 0.08, 0.52, 0.2, body, front=True, name="tabard"))
    parts.append(panel(sc, B, pal, "tabard", "violet", B.hip_z + 0.08, 0.44, 0.2, body, front=False, name="tabardback"))
    for side in ('Left', 'Right'):
        a = B.arm[side]
        s = 1 if side == 'Left' else -1
        c = a['sh'] + V((s * 0.012, 0, 0.055))
        pd = prim_ellipsoid(sc, "plate", c, (0.1, 0.11, 0.045), rot=Quaternion((0, 1, 0), math.radians(-26 * s)), seg=14, ring=8)
        set_mat(pd, pal, "gold2")
        parts.append(tag(pd, 'copy'))
        for k in range(3):
            ang = math.radians(-35 + 35 * k)
            dirv = (V((s, 0, 0)) * math.cos(ang) + FWD * math.sin(ang) + V((0, 0, 0.35))).normalized()
            root = c + dirv * 0.07
            parts.append(blade(sc, pal, "armour", root, root + dirv * 0.075, 0.045, thick=0.012, normal=V((0, 0, 1)), name="ray"))
    parts.append(hair_f(sc, B, body, pal, "hair", front_z=0.72, side_z=0.36, back_z=0.02, offset=0.014))
    locks = []
    for th in (-155, -130, -105, 105, 130, 155, 180):
        p, n = scalp_point(B, body, th, 18, inset=0.0)
        ln = 0.24 if abs(th) > 120 else 0.17
        tip = p + V((math.sin(math.radians(th)) * 0.035, 0.05, -ln))
        locks.append((p - n * 0.012, tip, 0.04, V((0, 0.03, 0.0))))
    parts += spikes(sc, B, pal, "hair", locks, name="lock")
    cz = B.chin_z + B.head * 0.7
    parts.append(tag(band(sc, body, "circlet", V((0, 0.0, cz)), V((0, -0.18, 1)), 0.022, pal, "gold2", offset=0.02, thick=0.012, max_r=0.2), 'rigid:Head'))
    parts.append(tag(decal(sc, body, "gem", star_burst(0.24, 0.5, 6), V((0, -0.6, cz - 0.005)), 0.05, 0.008, pal, "sun", lift=0.03), 'rigid:Head'))
    for o in build_eyes(sc, B, body, pal, "eyes", None, height=0.47, w=0.027, h=0.013, tilt=9):
        parts.append(tag(o, 'rigid:Head'))
    for o in build_brows(sc, B, body, pal, "hair", height=0.6, tilt=0.18, thick=0.005, length=0.052, arch=0.008):
        parts.append(tag(o, 'rigid:Head'))
    parts += mouth(sc, B, body, pal, width=0.045, smile=0.008, style='calm')
    parts.append(cape(sc, B, pal, "teal", "tealin", length=0.78, top_w=0.42, bot_w=0.66, folds=4, fold_amp=0.02, tail=0.22))
    parts += clasps(sc, B, body, pal, "sun", star_burst(0.25, 0.5, 6), size=0.055)
    return B, parts, pal, cape_info(B, length=0.95)


HEROES = [("Team", build_team), ("Ember", build_ember), ("Tide", build_tide), ("Grove", build_grove),
          ("Spark", build_spark), ("Brightbolt", build_brightbolt), ("Solvane", build_solvane)]
