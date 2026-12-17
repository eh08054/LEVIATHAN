"""New city buildings, look C (minimal sci-fi, no greenery; 2026-11-30, Tools/Art/painted/style_board/c_*.png).
Run headless in Blender 4.5 (free, no paid generation):

    "C:/Program Files/Blender Foundation/Blender 4.5/blender.exe" --background --python Tools/Art/blender/buildings.py -- <out_dir> [names...]

Builds each building in meters (origin at the centre of its footprint, ground at z = 0), saves <name>.blend and
<name>.glb, and renders four views around it (<name>_view0..3.png; Tools/Art/blender/contact.py makes a sheet).
Materials: white panels, light-grey trim, dark blue glass, cyan light strips (emission), dark metal for sensors.
"""
import math
import os
import sys

import bmesh
import bpy

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.abspath(argv[0] if argv else "out")
WANT = argv[1:]
os.makedirs(OUT, exist_ok=True)


# ------------------------------------------------------------------ scene helpers
def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


MATS = {}


def mat(name):
    if name in MATS:
        return MATS[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    spec = {
        "white": dict(color=(0.86, 0.87, 0.88), rough=0.42),
        "trim": dict(color=(0.62, 0.64, 0.67), rough=0.5),
        "glass": dict(color=(0.05, 0.09, 0.13), rough=0.06, metal=0.3),
        "cyan": dict(color=(0.2, 0.85, 0.95), rough=0.3, emit=(0.25, 0.9, 1.0), strength=6.0),
        "metal": dict(color=(0.18, 0.19, 0.21), rough=0.35, metal=0.8),
        "ground": dict(color=(0.55, 0.57, 0.6), rough=0.8),
    }[name]
    b.inputs["Base Color"].default_value = (*spec["color"], 1)
    b.inputs["Roughness"].default_value = spec["rough"]
    b.inputs["Metallic"].default_value = spec.get("metal", 0.0)
    if "emit" in spec:
        b.inputs["Emission Color"].default_value = (*spec["emit"], 1)
        b.inputs["Emission Strength"].default_value = spec["strength"]
    MATS[name] = m
    return m


def finish(bm, name, material, bevel=0.0):
    mesh = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.data.materials.append(mat(material))
    if bevel > 0:
        mod = obj.modifiers.new("bevel", "BEVEL")
        mod.width = bevel
        mod.segments = 1
        mod.limit_method = "ANGLE"
        mod.harden_normals = False
    return obj


def box(name, x0, y0, z0, x1, y1, z1, material, bevel=0.0):
    bm = bmesh.new()
    v = [bm.verts.new((x, y, z)) for z in (z0, z1) for y in (y0, y1) for x in (x0, x1)]
    for f in ((0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)):
        bm.faces.new([v[i] for i in f])
    return finish(bm, name, material, bevel)


def prism(name, sides, r0, r1, z0, z1, material, rot=None, bevel=0.0):
    """A ring of `sides` faces from radius r0 at z0 to r1 at z1 (a tapered column), capped."""
    rot = math.pi / sides if rot is None else rot
    bm = bmesh.new()
    bot = [bm.verts.new((r0 * math.cos(rot + 2 * math.pi * i / sides), r0 * math.sin(rot + 2 * math.pi * i / sides), z0)) for i in range(sides)]
    top = [bm.verts.new((r1 * math.cos(rot + 2 * math.pi * i / sides), r1 * math.sin(rot + 2 * math.pi * i / sides), z1)) for i in range(sides)]
    bm.faces.new(list(reversed(bot)))
    bm.faces.new(top)
    for i in range(sides):
        j = (i + 1) % sides
        bm.faces.new((bot[i], bot[j], top[j], top[i]))
    return finish(bm, name, material, bevel)


def ring(name, sides, r_in, r_out, z0, z1, material, rot=None, bevel=0.0):
    """A flat polygonal annulus (a platform ring) between radii r_in and r_out."""
    rot = math.pi / sides if rot is None else rot
    bm = bmesh.new()

    def loop(r, z):
        return [bm.verts.new((r * math.cos(rot + 2 * math.pi * i / sides), r * math.sin(rot + 2 * math.pi * i / sides), z)) for i in range(sides)]

    ib, ob, it, ot = loop(r_in, z0), loop(r_out, z0), loop(r_in, z1), loop(r_out, z1)
    for i in range(sides):
        j = (i + 1) % sides
        bm.faces.new((ob[i], ob[j], ot[j], ot[i]))      # outer wall
        bm.faces.new((ib[j], ib[i], it[i], it[j]))      # inner wall
        bm.faces.new((ot[i], ot[j], it[j], it[i]))      # top
        bm.faces.new((ib[i], ib[j], ob[j], ob[i]))      # bottom
    return finish(bm, name, material, bevel)


def fin(name, pts, thickness, material, bevel=0.0):
    """A flat plate along a polygon given in a vertical plane (list of (r, z)), extruded `thickness` across, then
    turned to angle `pts[0]`... the caller rotates the object."""
    bm = bmesh.new()
    h = thickness / 2
    a = [bm.verts.new((r, -h, z)) for r, z in pts]
    b = [bm.verts.new((r, h, z)) for r, z in pts]
    bm.faces.new(a)
    bm.faces.new(list(reversed(b)))
    n = len(pts)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((a[j], a[i], b[i], b[j]))
    return finish(bm, name, material, bevel)


def sphere(name, r, x, y, z, material):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=16, v_segments=8, radius=r)
    for v in bm.verts:
        v.co.x += x
        v.co.y += y
        v.co.z += z
    return finish(bm, name, material)


def join_all(name):
    objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        for m in list(o.modifiers):
            bpy.ops.object.modifier_apply(modifier=m.name)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    obj.name = name
    return obj


# ------------------------------------------------------------------ buildings
def ai_centre():
    """The city's landmark: an octagonal podium, four leaning blades holding a glass core, three platform rings with
    cyan edges, twin tip blades, sensor domes and a mast. About 190 m tall, podium 56 m across."""
    prism("plinth", 8, 34, 33, 0, 1.2, "trim", bevel=0.2)
    prism("podium_glass", 8, 27, 27, 1.2, 6.5, "glass")
    prism("podium_band", 8, 28.2, 28.2, 6.5, 10.5, "white", bevel=0.25)
    ring("podium_line", 8, 27.9, 28.35, 6.3, 6.6, "cyan")
    prism("podium_roof", 8, 23, 21, 10.5, 12.5, "white", bevel=0.25)
    # entrance cuts: four glass portals under the band
    for k in range(4):
        a = k * math.pi / 2
        o = box(f"portal{k}", 26.5, -5, 1.2, 29.5, 5, 9.5, "white", bevel=0.2)
        o.rotation_euler.z = a
        g = box(f"portal_glass{k}", 29.4, -3.6, 1.2, 29.6, 3.6, 8.0, "glass")
        g.rotation_euler.z = a
    # core: a tapering octagonal glass shaft with white edge ribs and four cyan lines
    prism("core", 8, 9, 5.2, 12.5, 152, "glass")
    for i in range(8):
        a = math.pi / 8 + 2 * math.pi * i / 8
        rib = box(f"rib{i}", -0.35, -0.35, 12.5, 0.35, 0.35, 152, "white")
        # lean the rib with the taper: place at mid radius and tilt
        r_mid = (9 + 5.2) / 2
        rib.location = (r_mid * math.cos(a) - 0, r_mid * math.sin(a), 0)
        rib.rotation_euler = (0, -math.atan2(9 - 5.2, 139.5) , a)
    # four blades leaning in from the podium corners to the core
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        b = fin(f"blade{k}", [(7.5, 12.5), (23, 12.5), (20, 30), (8.5, 118), (7.5, 118)], 2.6, "white", bevel=0.25)
        b.rotation_euler.z = a
        line = fin(f"blade_line{k}", [(22.6, 13), (23.1, 13), (8.9, 116), (8.4, 116)], 0.5, "cyan")
        line.rotation_euler.z = a
        line.location.z = 0.0
    # three platform rings, smaller going up, each with a cyan rim and a glass band under its deck
    for i, (z, r_in, r_out) in enumerate(((62, 11, 27), (92, 9.5, 22), (118, 8.5, 17))):
        ring(f"ring{i}", 8, r_in, r_out, z, z + 1.6, "white", bevel=0.2)
        ring(f"ring_glass{i}", 8, r_out - 3.5, r_out - 0.6, z - 2.4, z, "glass")
        ring(f"ring_under{i}", 8, r_in, r_out - 0.4, z - 2.8, z - 2.4, "trim")
        ring(f"ring_line{i}", 8, r_out - 0.05, r_out + 0.25, z + 0.55, z + 1.0, "cyan")
        # sensor domes on alternate corners of the top ring
        if i == 2:
            for k in range(4):
                a = k * math.pi / 2
                sphere(f"dome{k}", 1.3, (r_out - 1.6) * math.cos(a), (r_out - 1.6) * math.sin(a), z + 2.6, "white")
                box(f"dome_post{k}", (r_out - 1.6) * math.cos(a) - 0.25, (r_out - 1.6) * math.sin(a) - 0.25, z + 1.6,
                    (r_out - 1.6) * math.cos(a) + 0.25, (r_out - 1.6) * math.sin(a) + 0.25, z + 1.9, "metal")
    # the crown: twin blades above the core and a mast
    for k, (h, off) in enumerate(((186, 1.6), (172, -1.8))):
        b = fin(f"tip{k}", [(-3.2, 150), (3.2, 150), (0.6, h), (0.0, h)], 1.4, "white", bevel=0.15)
        b.location.y = off
    box("tip_line", -0.15, -0.2, 150, 0.15, 0.2, 183, "cyan")
    box("mast", -0.2, -0.2, 186, 0.2, 0.2, 196, "metal")


def residential():
    """A residential terrace block: ten floors stepping back on one side, balcony slabs with glass rails, window bands
    between white piers, a vertical core rising past the roof with a cyan line, a glass lobby, roof sensors."""
    W, D, FH = 42.0, 26.0, 3.4
    widths = [42, 42, 42, 42, 36, 36, 30, 30, 24, 24]   # floor 0 at the bottom
    x0, y0 = -W / 2, -D / 2
    # lobby: recessed glass with white columns
    box("lobby", x0 + 1.5, y0 + 1.5, 0, x0 + W - 1.5, y0 + D - 1.5, FH, "glass")
    for i in range(8):
        x = x0 + 1 + i * (W - 2) / 7
        for y in (y0 + 0.6, y0 + D - 1.4):
            box(f"col{i}_{y:.0f}", x - 0.4, y, 0, x + 0.4, y + 0.8, FH, "white")
    for f in range(1, len(widths)):
        w = widths[f]
        z = f * FH
        xe = x0 + w
        # balcony slab (front and back overhang) and a glass rail along it
        box(f"slab{f}", x0 - 0.4, y0 - 1.4, z - 0.35, xe, y0 + D + 1.4, z, "white", bevel=0.08)
        for y in (y0 - 1.4, y0 + D + 1.25):
            box(f"rail{f}_{y:.0f}", x0 - 0.3, y, z, xe - 0.1, y + 0.15, z + 1.05, "glass")
        # the floor's wall: glass band between piers every 6 m
        box(f"glass{f}", x0 + 0.3, y0 + 0.4, z, xe - 0.3, y0 + D - 0.4, z + FH - 0.35, "glass")
        n = int(w // 6)
        for i in range(n + 1):
            x = min(x0 + i * 6, xe - 0.5)
            box(f"pier{f}_{i}", x, y0 + 0.1, z, x + 0.5, y0 + D - 0.1, z + FH - 0.35, "white")
        if f % 3 == 0:
            box(f"line{f}a", x0 - 0.4, y0 - 1.45, z - 0.2, xe, y0 - 1.38, z - 0.1, "cyan")
            box(f"line{f}b", x0 - 0.4, y0 + D + 1.38, z - 0.2, xe, y0 + D + 1.45, z - 0.1, "cyan")
        # a terrace where the floor above steps back: its roof edge gets a rail
        if f + 1 < len(widths) and widths[f + 1] < w:
            box(f"terrace{f}", x0 + widths[f + 1], y0, z + FH - 0.35, xe, y0 + D, z + FH, "trim")
            box(f"terrace_rail{f}", xe - 0.15, y0, z + FH, xe, y0 + D, z + FH + 1.05, "glass")
    top = len(widths) * FH
    box("roof", x0 - 0.4, y0 - 1.4, top - 0.35, x0 + widths[-1], y0 + D + 1.4, top + 0.4, "white", bevel=0.1)
    # end walls: solid white with a vertical slot, so the block reads from every side
    for f in range(1, len(widths)):
        z = f * FH
        box(f"end{f}", x0 - 0.5, y0 + 0.2, z, x0 + 0.3, y0 + D - 0.2, z + FH - 0.35, "white")
    box("end_slot", x0 - 0.6, -1.2, FH, x0 - 0.45, 1.2, top - 1, "glass")
    # the vertical core on the stepped side, rising past the roof
    cx = x0 + widths[-1] - 7
    box("core", cx, y0 + D / 2 - 4, 0, cx + 7, y0 + D / 2 + 4, top + 7, "white", bevel=0.15)
    box("core_line", cx + 3.3, y0 + D / 2 - 4.08, FH, cx + 3.7, y0 + D / 2 - 4.0, top + 6, "cyan")
    box("core_line2", cx + 3.3, y0 + D / 2 + 4.0, FH, cx + 3.7, y0 + D / 2 + 4.08, top + 6, "cyan")
    # roof kit: plant boxes, a sensor dome, an antenna
    box("plant1", x0 + 3, y0 + 4, top + 0.4, x0 + 9, y0 + 9, top + 2.2, "trim", bevel=0.1)
    box("plant2", x0 + 3, y0 + 15, top + 0.4, x0 + 8, y0 + 21, top + 1.8, "trim", bevel=0.1)
    sphere("sensor", 1.1, cx + 3.5, y0 + D / 2, top + 8.2, "white")
    box("antenna", cx + 1, y0 + D / 2 - 0.15, top + 7, cx + 1.3, y0 + D / 2 + 0.15, top + 13, "metal")


BUILDINGS = {"ai_centre": ai_centre, "residential": residential}


# ------------------------------------------------------------------ render and export
def stage(obj):
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items.keys() else "BLENDER_EEVEE"
    sc.render.resolution_x, sc.render.resolution_y = 1000, 1000
    sc.view_settings.view_transform = "AgX"
    world = bpy.data.worlds.new("w")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.62, 0.66, 0.72, 1)
    world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.9
    sc.world = world
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy = 3.2
    sun.data.angle = math.radians(4)
    sun.rotation_euler = (math.radians(50), 0, math.radians(-35))
    sc.collection.objects.link(sun)
    ground = box("ground_plane", -400, -400, -0.3, 400, 400, 0, "ground")
    ground.hide_set(False)
    try:
        sc.eevee.use_shadows = True
    except Exception:
        pass
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.lens = 50
    sc.collection.objects.link(cam)
    sc.camera = cam
    dims = obj.dimensions
    size = max(dims.x, dims.y, dims.z)
    return cam, size, obj.location.z + dims.z * 0.45, ground


def render_views(name, obj):
    cam, size, cz, ground = stage(obj)
    dist = size * 2.3
    for i in range(4):
        a = math.radians(35 + 90 * i)
        el = math.radians(24)
        cam.location = (dist * math.cos(a) * math.cos(el), dist * math.sin(a) * math.cos(el), cz + dist * math.sin(el))
        d = (0 - cam.location.x, 0 - cam.location.y, cz - cam.location.z)
        cam.rotation_euler = (math.atan2(math.hypot(d[0], d[1]), -d[2]), 0, math.atan2(d[1], d[0]) - math.pi / 2)
        bpy.context.scene.render.filepath = os.path.join(OUT, f"{name}_view{i}.png")
        bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(ground, do_unlink=True)


for name, make in BUILDINGS.items():
    if WANT and name not in WANT:
        continue
    reset()
    MATS.clear()
    make()
    obj = join_all(name)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, f"{name}.blend"))
    bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, f"{name}.glb"), use_selection=False, export_apply=True)
    render_views(name, obj)
    print("built", name, tuple(round(v, 1) for v in obj.dimensions), flush=True)
