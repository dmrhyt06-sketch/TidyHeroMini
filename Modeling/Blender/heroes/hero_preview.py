# Quick look renders (Workbench, flat material colours, outline) for checking the figures while building them.

def preview(sc, path, objs=None, views=('front', 'side', 'back'), res=(1800, 900), ortho=2.3, center_z=0.95, spacing=1.2):
    """Renders all figures in the scene in a row (each view a separate image: path_<view>.png)."""
    cam_d = bpy.data.cameras.get("TH_PrevCam") or bpy.data.cameras.new("TH_PrevCam")
    cam = bpy.data.objects.get("TH_PrevCam") or bpy.data.objects.new("TH_PrevCam", cam_d)
    if cam.name not in sc.collection.objects:
        sc.collection.objects.link(cam)
    cam_d.type = 'ORTHO'
    sc.camera = cam
    sc.render.engine = 'BLENDER_WORKBENCH'
    sh = sc.display.shading
    sh.light = 'STUDIO'
    sh.color_type = 'TEXTURE'
    sh.show_object_outline = True
    sh.object_outline_color = (0.15, 0.12, 0.2)
    sh.show_cavity = False
    sh.show_shadows = False
    sh.background_type = 'VIEWPORT'
    sh.background_color = (0.62, 0.78, 0.9)
    sc.render.film_transparent = False
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.resolution_percentage = 100
    sc.display_settings.display_device = 'sRGB'
    sc.view_settings.view_transform = 'Standard'
    try:
        sc.world = sc.world or bpy.data.worlds.new("TH_World")
        sc.world.color = (0.62, 0.78, 0.9)
    except Exception:
        pass
    n = max(1, len([o for o in sc.objects if o.get('th_root') and not o.hide_render]))
    width = n * spacing + 0.3
    # ortho_scale spans the larger image side: fit both the row width and `ortho` metres of height
    if res[0] >= res[1]:
        cam_d.ortho_scale = max(width, ortho * res[0] / res[1])
    else:
        cam_d.ortho_scale = max(ortho, width * res[1] / res[0])
    out = []
    for v in views:
        if v == 'front':
            cam.location = (0, -10, center_z); cam.rotation_euler = (math.radians(90), 0, 0)
        elif v == 'back':
            cam.location = (0, 10, center_z); cam.rotation_euler = (math.radians(90), 0, math.radians(180))
        elif v == 'side':
            cam.location = (10, 0, center_z); cam.rotation_euler = (math.radians(90), 0, math.radians(90))
        elif v == 'three':
            cam.location = (6.5, -8, center_z + 1.5); cam.rotation_euler = (math.radians(82), 0, math.radians(39))
        sc.render.filepath = path + "_" + v + ".png"
        bpy.ops.render.render(write_still=True)
        out.append(sc.render.filepath)
    return out


def color_preview(mesh, png):
    """Gives the (material-less, palette-UV'd) mesh a preview material showing the palette image (Workbench TEXTURE)."""
    img = bpy.data.images.load(png, check_existing=True)
    mat = bpy.data.materials.new("prev_" + mesh.name)
    try:
        mat.use_nodes = True
    except Exception:
        pass
    nt = mat.node_tree
    tex = nt.nodes.new('ShaderNodeTexImage')
    tex.image = img
    tex.interpolation = 'Closest'
    bsdf = [n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'][0]
    nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
    nt.nodes.active = tex
    mesh.data.materials.clear()
    mesh.data.materials.append(mat)


def sheet(sc, arm, mesh, path, angles=(0, 35, 90, 180), spacing=1.0, res=(2000, 1000), zoom=1.0):
    """One image of a figure seen from several sides (copies rotated about z, the others hidden)."""
    hidden = []
    for o in sc.objects:
        if not o.hide_render:
            o.hide_render = True
            hidden.append(o)
    copies = []
    n = len(angles)
    for i, ang in enumerate(angles):
        a2 = arm.copy()
        sc.collection.objects.link(a2)
        a2.location = ((i - (n - 1) * 0.5) * spacing, 0, 0)
        a2.rotation_euler = (0, 0, math.radians(ang))
        a2.hide_render = False
        m2 = mesh.copy()
        sc.collection.objects.link(m2)
        m2.parent = a2
        m2.matrix_parent_inverse = mesh.matrix_parent_inverse.copy()
        for md in m2.modifiers:
            if md.type == 'ARMATURE':
                md.object = a2
        m2.hide_render = False
        copies += [a2, m2]
    top = max((mesh.matrix_world @ v.co).z for v in mesh.data.vertices)
    f = preview(sc, path, views=('front',), res=res, ortho=(top + 0.2) / zoom, center_z=(top + 0.1) * 0.5, spacing=spacing)
    for o in copies:
        bpy.data.objects.remove(o, do_unlink=True)
    for o in hidden:
        o.hide_render = False
    return f[0]


def row(sc, roots, spacing=1.2):
    """Lines the figure roots up along x (left to right as seen from the front)."""
    n = len(roots)
    for i, r in enumerate(roots):
        r.location.x = (i - (n - 1) * 0.5) * spacing
