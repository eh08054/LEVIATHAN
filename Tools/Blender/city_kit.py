"""Building kit for the 3D city model (2026-11-30), after the chosen style board Tools/Art/painted/style_board/c2_v4.png
and its sheets (sheet_core/homes/civic/works.png): minimal sci-fi, white chamfered masses, thin cyan light lines.

Built from code so it can be rerun and changed. Units are Unity units (1 storey = 0.55, the model's 5.5 plan units x 0.1);
Blender Z is up. UVs are in world units (u along the wall, v = height), so a facade texture tiles by its span in Unity.
Material slots (by name, the Unity side maps them): shell (white walls), home (housing windows), glass (office glass),
shop (lit ground floors), glow (cyan light lines), dark (roof equipment).

    "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" --background --python Tools/Blender/city_kit.py -- [--render] [--export] [names...]

--export writes Assets/ModelCity/Resources/ModelCity/Kit/kit_<name>.fbx (one per building, children kept: the AI centre's rings are
separate objects so they can turn), --render writes Tools/Art/painted/model_kit/preview.png.
"""
import math
import os
import sys

import bmesh
import bpy

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
TEX = os.path.join(ROOT, "Assets", "ModelCity", "Resources", "ModelCity")
OUT_FBX = os.path.join(ROOT, "Assets", "ModelCity", "Resources", "ModelCity", "Kit")
OUT_PNG = os.path.join(ROOT, "Tools", "Art", "painted", "model_kit")
FLOOR = 0.55
MATS = ["shell", "home", "glass", "shop", "glow", "dark", "rail", "sign", "solar", "cont", "concrete", "crane"]


# ---------------------------------------------------------------- materials (for the preview; Unity uses its own)
def material(name, color, rough=0.5, emit=None, strength=0.0, tex=None, tex_emit=None, span=1.0, emit_strength=1.0):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    try:
        m.use_nodes = True
    except Exception:
        pass
    nt = m.node_tree
    b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (*color, 1)
    b.inputs["Roughness"].default_value = rough
    if emit:
        b.inputs["Emission Color"].default_value = (*emit, 1)
        b.inputs["Emission Strength"].default_value = strength
    if tex and os.path.exists(tex):
        tc = nt.nodes.new("ShaderNodeTexCoord")
        mp = nt.nodes.new("ShaderNodeMapping")
        mp.inputs["Scale"].default_value = (1 / span, 1 / span, 1)
        nt.links.new(tc.outputs["UV"], mp.inputs["Vector"])
        im = nt.nodes.new("ShaderNodeTexImage")
        im.image = bpy.data.images.load(tex, check_existing=True)
        nt.links.new(mp.outputs["Vector"], im.inputs["Vector"])
        mix = nt.nodes.new("ShaderNodeMix")
        mix.data_type = "RGBA"
        mix.blend_type = "MULTIPLY"
        mix.inputs["Factor"].default_value = 1.0
        mix.inputs["A"].default_value = (*color, 1)
        nt.links.new(im.outputs["Color"], mix.inputs["B"])
        nt.links.new(mix.outputs["Result"], b.inputs["Base Color"])
        if tex_emit and os.path.exists(tex_emit):
            ie = nt.nodes.new("ShaderNodeTexImage")
            ie.image = bpy.data.images.load(tex_emit, check_existing=True)
            nt.links.new(mp.outputs["Vector"], ie.inputs["Vector"])
            nt.links.new(ie.outputs["Color"], b.inputs["Emission Color"])
            b.inputs["Emission Strength"].default_value = emit_strength
    return m


def sock(node, name, kind=None, out=False):
    for s in (node.outputs if out else node.inputs):
        if s.name == name and (kind is None or s.type == kind) and s.enabled:
            return s
    return (node.outputs if out else node.inputs)[name]


def window_material(name, cell_w, frame_x, frame_y, lit, glass, frame, warm=(1.0, 0.78, 0.5), cool=(0.75, 0.88, 1.0)):
    """Windows drawn by the shader, not a repeating picture: the wall's world-unit UV is cut into cells (cell_w wide,
    one storey tall); each cell's own random number decides whether it is lit and how warm, so no pattern repeats.
    Frames (frame_x, frame_y: fraction of the cell) are white, the glass dark and glossy. The Unity shader does the same."""
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    try:
        m.use_nodes = True
    except Exception:
        pass
    nt = m.node_tree
    L = nt.links.new
    b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    tc = nt.nodes.new("ShaderNodeTexCoord")
    mp = nt.nodes.new("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = (1 / cell_w, 1 / FLOOR, 1)
    L(tc.outputs["UV"], mp.inputs["Vector"])
    fl = nt.nodes.new("ShaderNodeVectorMath"); fl.operation = "FLOOR"
    fr = nt.nodes.new("ShaderNodeVectorMath"); fr.operation = "FRACTION"
    L(mp.outputs["Vector"], fl.inputs[0]); L(mp.outputs["Vector"], fr.inputs[0])
    noise = nt.nodes.new("ShaderNodeTexWhiteNoise"); noise.noise_dimensions = "3D"
    L(sock(fl, "Vector", out=True), noise.inputs["Vector"])
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    L(sock(fr, "Vector", out=True), sep.inputs[0])

    def math(op, a, bv=None):
        n = nt.nodes.new("ShaderNodeMath"); n.operation = op
        for i, v in enumerate((a, bv)):
            if v is None:
                continue
            if isinstance(v, (int, float)):
                n.inputs[i].default_value = v
            else:
                L(v, n.inputs[i])
        return n.outputs[0]

    # frame: left edge of the cell and its bottom (sill/slab line)
    fx = math("LESS_THAN", sep.outputs["X"], frame_x)
    fy = math("LESS_THAN", sep.outputs["Y"], frame_y)
    is_frame = math("MAXIMUM", fx, fy)
    on = math("LESS_THAN", sock(noise, "Value", out=True), lit)
    glow = math("MULTIPLY", on, math("SUBTRACT", 1.0, is_frame))
    # a second random number per cell for the light's colour and brightness
    n2 = nt.nodes.new("ShaderNodeTexWhiteNoise"); n2.noise_dimensions = "4D"
    L(sock(fl, "Vector", out=True), n2.inputs["Vector"]); n2.inputs["W"].default_value = 3.7
    col = nt.nodes.new("ShaderNodeMix"); col.data_type = "RGBA"
    L(math("GREATER_THAN", sock(n2, "Value", out=True), 0.75), sock(col, "Factor", "VALUE"))
    sock(col, "A", "RGBA").default_value = (*warm, 1); sock(col, "B", "RGBA").default_value = (*cool, 1)
    L(sock(col, "Result", "RGBA", out=True), b.inputs["Emission Color"])
    L(math("MULTIPLY", glow, math("ADD", 0.25, math("MULTIPLY", sock(n2, "Value", out=True), 0.7))), b.inputs["Emission Strength"])
    base = nt.nodes.new("ShaderNodeMix"); base.data_type = "RGBA"
    L(is_frame, sock(base, "Factor", "VALUE"))
    sock(base, "A", "RGBA").default_value = (*glass, 1); sock(base, "B", "RGBA").default_value = (*frame, 1)
    L(sock(base, "Result", "RGBA", out=True), b.inputs["Base Color"])
    rough = nt.nodes.new("ShaderNodeMapRange")
    L(is_frame, rough.inputs["Value"]); rough.inputs["To Min"].default_value = 0.08; rough.inputs["To Max"].default_value = 0.5
    L(rough.outputs["Result"], b.inputs["Roughness"])
    met = nt.nodes.new("ShaderNodeMapRange")
    L(is_frame, met.inputs["Value"]); met.inputs["To Min"].default_value = 0.3; met.inputs["To Max"].default_value = 0.0
    L(met.outputs["Result"], b.inputs["Metallic"])
    return m


def make_materials():
    material("shell", (0.8, 0.8, 0.84), 0.42)
    window_material("home", 0.62, 0.1, 0.16, 0.26, glass=(0.16, 0.24, 0.36), frame=(0.82, 0.85, 0.88))
    window_material("glass", 1.0, 0.04, 0.06, 0.2, glass=(0.14, 0.24, 0.38), frame=(0.7, 0.76, 0.82), cool=(0.7, 0.9, 1.0))
    material("shop", (0.5, 0.55, 0.62), 0.2, emit=(1.0, 0.82, 0.6), strength=2.0)
    material("glow", (0.2, 0.8, 0.95), 0.3, emit=(0.21, 0.79, 0.91), strength=5.0)
    material("dark", (0.32, 0.35, 0.4), 0.6)
    r = material("rail", (0.1, 0.14, 0.2), 0.12)
    material("sign", (0.7, 0.9, 1.0), 0.3, emit=(0.75, 0.92, 1.0), strength=2.2)
    sl = material("solar", (0.04, 0.07, 0.16), 0.12)
    next(n for n in sl.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Metallic"].default_value = 0.6
    material("cont", (0.72, 0.33, 0.16), 0.55)
    material("concrete", (0.52, 0.53, 0.55), 0.8)
    material("crane", (0.95, 0.66, 0.16), 0.45)
    next(n for n in r.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Metallic"].default_value = 0.5


# ---------------------------------------------------------------- geometry helpers
class Part:
    """One mesh object built with bmesh; faces carry a material slot from MATS and world-unit UVs."""

    def __init__(self, name):
        self.name = name
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new("UVMap")

    def face(self, pts, mat, uvs):
        vs = [self.bm.verts.new(p) for p in pts]
        f = self.bm.faces.new(vs)
        f.material_index = MATS.index(mat)
        for loop, uv in zip(f.loops, uvs):
            loop[self.uv].uv = uv
        return f

    def loft(self, bottom, top, z0, z1, side, cap=None, edge_mats=None, base=False):
        """Walls from polygon `bottom` at z0 to `top` at z1 (same point count, counter-clockwise from above)."""
        n, u = len(bottom), 0.0
        for i in range(n):
            a, b = bottom[i], bottom[(i + 1) % n]
            c, d = top[(i + 1) % n], top[i]
            length = math.dist(a, b)
            m = edge_mats[i % len(edge_mats)] if edge_mats else side
            self.face([(a[0], a[1], z0), (b[0], b[1], z0), (c[0], c[1], z1), (d[0], d[1], z1)], m,
                      [(u, z0), (u + length, z0), (u + length, z1), (u, z1)])
            u += length
        if cap:
            self.face([(p[0], p[1], z1) for p in top], cap, [(p[0], p[1]) for p in top])
        if base:
            self.face([(p[0], p[1], z0) for p in reversed(bottom)], cap or side, [(p[0], p[1]) for p in reversed(bottom)])

    def prism(self, poly, z0, z1, side, cap="shell", **kw):
        self.loft(poly, poly, z0, z1, side, cap, **kw)

    def box(self, x0, y0, x1, y1, z0, z1, side="shell", cap="shell"):
        self.prism([(x0, y0), (x1, y0), (x1, y1), (x0, y1)], z0, z1, side, cap)

    def ring(self, rin, rout, z0, z1, outer="glow", inner="shell", cap="shell", n=64, cx=0.0, cy=0.0):
        out = circle(rout, n, cx, cy)
        inn = circle(rin, n, cx, cy)
        self.loft(out, out, z0, z1, outer)
        rev = list(reversed(inn))
        self.loft(rev, rev, z0, z1, inner)
        for i in range(n):
            a, b = out[i], out[(i + 1) % n]
            c, d = inn[(i + 1) % n], inn[i]
            for z, flip in ((z1, False), (z0, True)):
                pts = [(a[0], a[1], z), (b[0], b[1], z), (c[0], c[1], z), (d[0], d[1], z)]
                if flip:
                    pts.reverse()
                self.face(pts, cap, [(p[0], p[1]) for p in pts])

    def panel(self, mid, normal, width, z0, z1, mat="glow", off=0.012):
        """A flat vertical strip standing just off a wall (light lines)."""
        nx, ny = normal
        tx, ty = -ny, nx
        mx, my = mid[0] + nx * off, mid[1] + ny * off
        a = (mx - tx * width / 2, my - ty * width / 2)
        b = (mx + tx * width / 2, my + ty * width / 2)
        self.face([(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z1), (a[0], a[1], z1)], mat,
                  [(0, z0), (width, z0), (width, z1), (0, z1)])

    def build(self, parent=None, loc=(0, 0, 0), bevel=True):
        me = bpy.data.meshes.new(self.name)
        bmesh.ops.remove_doubles(self.bm, verts=self.bm.verts, dist=1e-4)
        self.bm.to_mesh(me)
        self.bm.free()
        for m in MATS:
            me.materials.append(bpy.data.materials[m])
        obj = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(obj)
        obj.location = loc
        if bevel:
            mod = obj.modifiers.new("bevel", "BEVEL")
            mod.width, mod.segments, mod.limit_method = 0.018, 1, "ANGLE"
            mod.angle_limit = math.radians(35)
        if parent:
            obj.parent = parent
        return obj


def circle(r, n, cx=0.0, cy=0.0, rot=0.0):
    return [(cx + r * math.cos(rot + i * 2 * math.pi / n), cy + r * math.sin(rot + i * 2 * math.pi / n)) for i in range(n)]


def chamfer(w, d, c, cx=0.0, cy=0.0):
    """A rectangle with its corners cut; edges 1, 3, 5, 7 are the cut corners."""
    x0, x1, y0, y1 = cx - w / 2, cx + w / 2, cy - d / 2, cy + d / 2
    return [(x0 + c, y0), (x1 - c, y0), (x1, y0 + c), (x1, y1 - c), (x1 - c, y1), (x0 + c, y1), (x0, y1 - c), (x0, y0 + c)]


def edge_mid_normal(poly, i):
    a, b = poly[i], poly[(i + 1) % len(poly)]
    dx, dy = b[0] - a[0], b[1] - a[1]
    length = math.hypot(dx, dy)
    return ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2), (dy / length, -dx / length)


def corner_lights(p, poly, z0, z1, width=0.07, edges=(1, 3, 5, 7)):
    for i in edges:
        mid, nrm = edge_mid_normal(poly, i)
        p.panel(mid, nrm, width, z0, z1)


def ccw(poly):
    area = sum(poly[i][0] * poly[(i + 1) % len(poly)][1] - poly[(i + 1) % len(poly)][0] * poly[i][1] for i in range(len(poly)))
    return poly if area > 0 else list(reversed(poly))


def offset(poly, d):
    """A convex counter-clockwise polygon grown outward by d."""
    n, out = len(poly), []
    for i in range(n):
        p0, p1, p2 = poly[i - 1], poly[i], poly[(i + 1) % n]
        n1 = edge_mid_normal([p0, p1], 0)[1]
        n2 = edge_mid_normal([p1, p2], 0)[1]
        k = d / (1 + n1[0] * n2[0] + n1[1] * n2[1])
        out.append((p1[0] + (n1[0] + n2[0]) * k, p1[1] + (n1[1] + n2[1]) * k))
    return out


def facade(p, poly, z0, z1, mat="home", solid=(), fin_step=1.2, fin_out=0.17, slab_out=0.13, slab_h=0.06, every=1):
    """A wall with depth: the glass core, a thin white slab sticking out at every floor (balcony edges) and white
    vertical fins along the window walls; edges listed in `solid` are plain white (cut corners)."""
    n = len(poly)
    p.prism(poly, z0, z1, mat, edge_mats=["shell" if i in solid else mat for i in range(n)])
    slab = offset(poly, slab_out)
    floors = int((z1 - z0) / FLOOR)
    for f in range(1, floors, every):
        z = z0 + f * FLOOR
        p.prism(slab, z - slab_h, z, "shell")
    for i in range(n):
        if i in solid:
            continue
        a, b = poly[i], poly[(i + 1) % n]
        length = math.dist(a, b)
        k = max(1, round(length / fin_step))
        tx, ty = (b[0] - a[0]) / length, (b[1] - a[1]) / length
        nx, ny = ty, -tx
        for j in range(1, k):
            cx, cy = a[0] + (b[0] - a[0]) * j / k, a[1] + (b[1] - a[1]) * j / k
            w = 0.05
            pts = [(cx - tx * w, cy - ty * w), (cx + tx * w, cy + ty * w),
                   (cx + tx * w + nx * fin_out, cy + ty * w + ny * fin_out), (cx - tx * w + nx * fin_out, cy - ty * w + ny * fin_out)]
            p.prism(ccw(pts), z0, z1, "shell")


def antennas(p, x, y, z, n=3, h=1.6):
    for i in range(n):
        ax, ay = x + (i - (n - 1) / 2) * 0.35, y
        p.box(ax - 0.03, ay - 0.03, ax + 0.03, ay + 0.03, z, z + h * (1 - 0.25 * i), "dark", "dark")


# ---------------------------------------------------------------- building parts
def rrect(c, t, half_w, out, inn=0.0):
    """A rectangle standing on a wall: centred on c, half_w along the wall direction t, out from it (and inn into it)."""
    tx, ty = t
    nx, ny = ty, -tx
    return ccw([(c[0] - tx * half_w - nx * inn, c[1] - ty * half_w - ny * inn),
                (c[0] + tx * half_w - nx * inn, c[1] + ty * half_w - ny * inn),
                (c[0] + tx * half_w + nx * out, c[1] + ty * half_w + ny * out),
                (c[0] - tx * half_w + nx * out, c[1] - ty * half_w + ny * out)])


def edge(poly, i):
    a, b = poly[i], poly[(i + 1) % len(poly)]
    length = math.dist(a, b)
    return a, b, length, ((b[0] - a[0]) / length, (b[1] - a[1]) / length)


def along(a, t, s):
    return (a[0] + t[0] * s, a[1] + t[1] * s)


def out_of(c, t, d):
    return (c[0] + t[1] * d, c[1] - t[0] * d)


def band(p, poly, d, z0, z1, mat="shell", cap="shell"):
    p.prism(offset(poly, d), z0, z1, mat, cap)


def glow_band(p, poly, d, z0, z1):
    p.prism(offset(poly, d), z0, z1, "glow", cap=None)


def podium(p, poly, z1, step=1.1):
    """Street level after the sheet: a plinth, a lit glass lobby framed by white mullions, a cyan line under a
    white cornice. Returns the cornice's top."""
    band(p, poly, 0.45, 0, 0.12)
    p.prism(poly, 0.12, z1, "shop", cap=None)
    for i in range(len(poly)):
        a, b, length, t = edge(poly, i)
        k = max(1, round(length / step))
        for j in range(k + 1):
            p.prism(rrect(along(a, t, length * j / k), t, 0.07, 0.13, 0.02), 0.12, z1, "shell")
    glow_band(p, poly, 0.17, z1 - 0.06, z1)
    band(p, poly, 0.22, z1, z1 + 0.24)
    return z1 + 0.24


def shaft(p, core, z0, floors, corners=(), bays=2, pil_out=0.24, bal_out=0.26, mid_glow=True, ten=10):
    """The tower body after the sheet: a recessed glass core; on cut corners a wide white mass with a cyan line in
    it; white pilasters splitting each face into bays; a balcony slab with a dark glass rail at every floor; a
    thicker white band every `ten` floors. Returns the top."""
    z1 = z0 + floors * FLOOR
    p.prism(core, z0, z1, "home", cap="shell")
    for i in range(len(core)):
        a, b, length, t = edge(core, i)
        mid = along(a, t, length / 2)
        if i in corners:
            p.prism(rrect(mid, t, length / 2 + 0.24, pil_out, 0.05), z0, z1, "shell")
            p.panel(out_of(mid, t, pil_out), (t[1], -t[0]), 0.08, z0 + 0.1, z1 - 0.1)
            continue
        for j in range(1, bays):
            c = along(a, t, length * j / bays)
            p.prism(rrect(c, t, 0.13, pil_out * 0.9, 0.05), z0, z1, "shell")
            if mid_glow:
                p.panel(out_of(c, t, pil_out * 0.9), (t[1], -t[0]), 0.045, z0 + 0.1, z1 - 0.1)
        for f in range(1, floors):
            z = z0 + f * FLOOR
            p.prism(rrect(mid, t, length / 2, bal_out), z - 0.05, z, "shell")
            p.panel(out_of(mid, t, bal_out), (t[1], -t[0]), length, z, z + 0.14, mat="rail", off=0.0)
    for f in range(ten, floors, ten):
        z = z0 + f * FLOOR
        band(p, core, pil_out + 0.05, z - 0.16, z + 0.02)
    return z1


def dish(p, x, y, z, r=0.28):
    p.prism(circle(0.04, 8, x, y), z, z + 0.25, "dark", cap=None)
    p.loft(circle(0.06, 14, x, y), circle(r, 14, x, y), z + 0.25, z + 0.38, "shell", cap="dark")


def crown(p, core, z, pent, d=0.3, dishes=((-0.9, 0.9), (0.9, -0.7)), masts=(0.3, 0.5)):
    """The top after the sheet: a cyan line under a white parapet, a set-back glass penthouse with its own line
    and cornice, dishes and masts."""
    glow_band(p, core, d + 0.02, z + 0.04, z + 0.12)
    band(p, core, d, z + 0.12, z + 0.5)
    p.prism(pent, z + 0.5, z + 1.25, "glass")
    glow_band(p, pent, 0.03, z + 1.12, z + 1.18)
    band(p, pent, 0.08, z + 1.25, z + 1.38)
    top = z + 1.38
    for x, y in dishes:
        dish(p, x, y, z + 0.5)
    if masts:
        antennas(p, masts[0], masts[1], top, n=3, h=1.4)
    return top


# ---------------------------------------------------------------- buildings
def res_a(floors=40, name="res_a"):
    """Housing tower, 40 floors (sheet_homes, first): square with cut corners, white corner masses with a cyan line,
    two bays a face, balconies, glass lobby, penthouse crown."""
    p = Part(name)
    z = podium(p, chamfer(5.0, 5.0, 0.9), 3 * FLOOR)
    core = chamfer(4.0, 4.0, 0.75)
    z = shaft(p, core, z, floors, corners=(1, 3, 5, 7))
    crown(p, core, z, chamfer(2.6, 2.6, 0.5))
    return [p]


def res_b(floors=30, name="res_b"):
    """Housing tower, 30 floors (sheet_homes, second): a twelve-sided drum ringed by white ribs, every other one
    with a cyan line."""
    p = Part(name)
    z = podium(p, circle(2.75, 12, rot=math.pi / 12), 3 * FLOOR, step=1.4)
    core = circle(2.15, 12, rot=math.pi / 12)
    z1 = shaft(p, core, z, floors, bays=1)
    for i, v in enumerate(core):
        r = math.hypot(*v)
        nx, ny = v[0] / r, v[1] / r
        t = (-ny, nx)
        p.prism(rrect(v, t, 0.12, 0.34, 0.05), z, z1 + 0.2, "shell")
        if i % 2 == 0:
            p.panel(out_of(v, t, 0.34), (nx, ny), 0.05, z + 0.1, z1)
    crown(p, core, z1, circle(1.5, 12, rot=math.pi / 12), dishes=((-0.6, 0.5), (0.6, 0.4)), masts=(0, -0.4))
    return [p]


def res_c():
    """Twin housing towers, 50 floors (sheet_homes, third), on one podium, joined by two glass sky bridges."""
    p = Part("res_c")
    z = podium(p, chamfer(10.6, 5.2, 0.9), 3 * FLOOR)
    for cx in (-2.8, 2.8):
        core = chamfer(3.6, 3.6, 0.65, cx)
        z1 = shaft(p, core, z, 50, corners=(1, 3, 5, 7))
        crown(p, core, z1, chamfer(2.3, 2.3, 0.45, cx), dishes=((cx - 0.7, 0.7),), masts=(cx + 0.4, -0.3))
    for f in (20, 38):
        zb = z + f * FLOOR
        p.box(-1.05, -0.62, 1.05, 0.62, zb, zb + 1.1, "glass", "shell")
        p.box(-1.05, -0.72, 1.05, 0.72, zb - 0.14, zb, "shell", "shell")
        p.box(-1.05, -0.72, 1.05, 0.72, zb + 1.1, zb + 1.26, "shell", "shell")
        p.box(-1.05, -0.74, 1.05, 0.74, zb + 1.02, zb + 1.08, "glow", None)
    return [p]


def res_low():
    """Low housing block, 8 floors over shops (sheet_homes, fourth): fills between the towers."""
    p = Part("res_low")
    z = podium(p, chamfer(6.8, 4.4, 0.6), 2 * FLOOR, step=1.2)
    core = chamfer(6.2, 3.8, 0.5)
    z = shaft(p, core, z, 8, corners=(1, 3, 5, 7), bays=3, ten=99)
    glow_band(p, core, 0.3, z + 0.04, z + 0.12)
    band(p, core, 0.28, z + 0.12, z + 0.45)
    p.box(-2.2, -0.9, -0.6, 0.7, z + 0.45, z + 1.0, "dark", "dark")
    p.box(0.8, -0.5, 2.1, 0.9, z + 0.45, z + 0.85, "shell", "shell")
    dish(p, 1.4, 0.2, z + 0.85, 0.22)
    return [p]


def blade(p, th, r0, r1, w, z0, h, rtop, wtop, glow=False):
    """A sharp blade of the AI centre: a diamond section from r0..r1 at z0 narrowing to a point near rtop at h."""
    c, s = math.cos(th), math.sin(th)

    def diamond(ra, rb, tw):
        rm = (ra + rb) / 2
        return ccw([(x * c - y * s, x * s + y * c) for x, y in ((ra, 0), (rm, -tw), (rb, 0), (rm, tw))])

    p.loft(diamond(r0, r1, w), diamond(rtop, rtop + 0.25, wtop), z0, h, "shell", cap="shell")
    if glow:
        p.loft(diamond(r1 - 0.02, r1 + 0.05, 0.05), diamond(rtop + 0.23, rtop + 0.28, 0.02), z0 + 0.3, h - 0.6, "glow")


def ai_centre():
    """The AI centre (administration, sheet_core first): a needle core with cyan lines, a crown of 36 sharp blades in
    three rings, three thin rings glowing inside and out, a three-tier round podium with radial ribs and glass.
    The rings are separate objects (ring1..3) so Unity can turn them."""
    p = Part("ai_centre")
    band(p, circle(13, 96), 0, 0, 0.25)
    for r0, z0, z1, ribs in ((11.5, 0.25, 1.7, 48), (9.2, 1.95, 3.2, 36)):
        poly = circle(r0, 96)
        p.prism(poly, z0, z1, "glass", cap=None)
        for i in range(ribs):
            a = i * 2 * math.pi / ribs
            v = (r0 * math.cos(a), r0 * math.sin(a))
            p.prism(rrect(v, (-math.sin(a), math.cos(a)), 0.1, 0.16, 0.02), z0, z1, "shell")
        p.ring(r0, r0 + 0.12, z1 - 0.1, z1 - 0.03, n=96)
        band(p, poly, 0.35, z1, z1 + 0.25)
    for k in range(4):
        a = k * math.pi / 2 + math.pi / 4
        v, t = (11.5 * math.cos(a), 11.5 * math.sin(a)), (-math.sin(a), math.cos(a))
        p.prism(rrect(v, t, 1.4, 0.9, 0.2), 0.25, 2.2, "shell")
        p.prism(rrect(out_of(v, t, 0.9), t, 0.95, 0.02, 0.0), 0.3, 1.7, "shop", cap=None)
        p.panel(out_of(v, t, 0.92), (t[1], -t[0]), 2.0, 1.85, 1.92)
    band(p, circle(8.6, 64), 0, 3.45, 4.2)
    p.ring(8.6, 8.7, 3.9, 3.98, n=64)
    # the needle: 16 glass faces, four of them light lines, up to a spike
    mats = ["glass", "glass", "glass", "glow"] * 4
    p.loft(circle(1.5, 16), circle(0.14, 16), 4.2, 74, "glass", cap=None, edge_mats=mats)
    p.loft(circle(0.14, 8), circle(0.01, 8), 74, 84, "shell")
    rng = [0.62, 0.15, 0.88, 0.37, 0.71, 0.04, 0.53, 0.94, 0.28, 0.81, 0.46, 0.19, 0.67, 0.33, 0.9, 0.08]
    for i in range(8):
        blade(p, math.radians(i * 45 + 22.5), 1.2, 4.6, 0.95, 4.2, 40 + 18 * rng[i], 0.5, 0.1, glow=i % 2 == 0)
    for i in range(12):
        blade(p, math.radians(i * 30), 3.6, 6.8, 0.75, 4.2, 20 + 18 * rng[(i + 3) % 16], 2.2, 0.08, glow=i % 3 == 0)
    for i in range(16):
        blade(p, math.radians(i * 22.5 + 11.25), 6.2, 8.4, 0.55, 4.2, 8 + 9 * rng[(i + 7) % 16], 5.2, 0.06, glow=i % 4 == 1)
    objs = [p]
    for j, (r, z) in enumerate(((8.0, 22), (8.4, 31), (7.2, 40))):
        q = Part(f"ring{j + 1}")
        q.ring(r - 1.0, r, -0.2, 0.2, outer="glow", inner="glow", cap="shell", n=120)
        objs.append((q, z))
    return objs


# ---------------------------------------------------------------- more parts (district buildings)
def ellipse(rx, ry, n, cx=0.0, cy=0.0):
    return [(cx + rx * math.cos(i * 2 * math.pi / n), cy + ry * math.sin(i * 2 * math.pi / n)) for i in range(n)]


def arc_poly(r0, r1, a0, a1, n=16, cx=0.0, cy=0.0):
    """A curved wing: the band between radii r0 and r1 from angle a0 to a1 (degrees), counter-clockwise."""
    outer = [(cx + r1 * math.cos(math.radians(a0 + (a1 - a0) * i / n)), cy + r1 * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]
    inner = [(cx + r0 * math.cos(math.radians(a1 - (a1 - a0) * i / n)), cy + r0 * math.sin(math.radians(a1 - (a1 - a0) * i / n))) for i in range(n + 1)]
    return outer + inner


def ring_poly(p, outer, inner, z0, z1, out_mat="shell", in_mat="shell", cap="shell"):
    """A band between two polygons with the same point count (an oval stadium roof)."""
    p.loft(outer, outer, z0, z1, out_mat)
    rev = list(reversed(inner))
    p.loft(rev, rev, z0, z1, in_mat)
    n = len(outer)
    for i in range(n):
        a, b, c, d = outer[i], outer[(i + 1) % n], inner[(i + 1) % n], inner[i]
        p.face([(a[0], a[1], z1), (b[0], b[1], z1), (c[0], c[1], z1), (d[0], d[1], z1)], cap,
               [a, b, c, d])


def office(p, poly, z0, floors, mat="glass", step=1.0, corners=(), spandrel=0.06):
    """An office or civic facade after the sheets: glass, thin white mullions, a white spandrel line every floor;
    edges in `corners` are solid white."""
    z1 = z0 + floors * FLOOR
    n = len(poly)
    p.prism(poly, z0, z1, mat, cap="shell", edge_mats=["shell" if i in corners else mat for i in range(n)])
    for i in range(n):
        if i in corners:
            continue
        a, b, length, t = edge(poly, i)
        k = max(1, round(length / step))
        for j in range(1, k):
            p.prism(rrect(along(a, t, length * j / k), t, 0.035, 0.07, 0.01), z0, z1, "shell")
    if spandrel:
        sp = offset(poly, spandrel)
        for f in range(1, floors):
            z = z0 + f * FLOOR
            p.prism(sp, z - 0.09, z, "shell")
    return z1


def corner_masses(p, core, z0, z1, out=0.26, edges=(1, 3, 5, 7)):
    for i in edges:
        a, b, length, t = edge(core, i)
        mid = along(a, t, length / 2)
        p.prism(rrect(mid, t, length / 2 + 0.24, out, 0.05), z0, z1, "shell")
        p.panel(out_of(mid, t, out), (t[1], -t[0]), 0.08, z0 + 0.1, z1 - 0.1)


def cornice(p, poly, z, d=0.25, h=0.3):
    glow_band(p, poly, d + 0.02, z, z + 0.07)
    band(p, poly, d, z + 0.07, z + h)
    return z + h


def dome(p, cx, cy, r, z, rings=5, seg=16, mat="shell", squash=0.9):
    prev, zp = circle(r, seg, cx, cy), z
    for k in range(1, rings + 1):
        a = (math.pi / 2) * k / rings
        cur, zz = circle(max(r * math.cos(a), 0.03), seg, cx, cy), z + r * math.sin(a) * squash
        p.loft(prev, cur, zp, zz, mat, cap=mat if k == rings else None)
        prev, zp = cur, zz
    return zp


def drum(p, cx, cy, r, z0, z1, mat="glass", ribs=24, seg=48):
    p.prism(circle(r, seg, cx, cy), z0, z1, mat, cap="shell")
    for i in range(ribs):
        a = i * 2 * math.pi / ribs
        v = (cx + r * math.cos(a), cy + r * math.sin(a))
        p.prism(rrect(v, (-math.sin(a), math.cos(a)), 0.06, 0.1, 0.02), z0, z1, "shell")


def tilted(p, x0, y0, x1, y1, z0, z1, mat="solar"):
    """A panel rising from the y0 edge (height z0) to the y1 edge (z1)."""
    p.face([(x0, y0, z0), (x1, y0, z0), (x1, y1, z1), (x0, y1, z1)], mat, [(x0, 0), (x1, 0), (x1, 1), (x0, 1)])


def mast(p, x, y, z, h, r=0.08):
    p.loft(circle(r, 6, x, y), circle(r * 0.4, 6, x, y), z, z + h, "dark")


# ---------------------------------------------------------------- district buildings
def com_crystal():
    """Commercial landmark (sheet_core, third): a faceted crystal of glass, white fins and cyan edges on a lit podium."""
    p = Part("com_crystal")
    z = podium(p, chamfer(7.4, 7.4, 1.3), 3 * FLOOR)
    secs = [(z, [2.7, 2.3, 2.8, 2.4, 2.7, 2.3], 15), (18, [3.0, 2.6, 2.5, 2.9, 2.4, 2.7], 23),
            (32, [2.1, 2.5, 1.8, 2.2, 2.3, 1.7], 31), (42, [0.7, 1.2, 0.5, 1.0, 0.8, 0.45], 36)]

    def pts(radii, rot):
        return [(r * math.cos(math.radians(rot + i * 60)), r * math.sin(math.radians(rot + i * 60))) for i, r in enumerate(radii)]

    rings = [(zz, pts(rr, rot)) for zz, rr, rot in secs]
    for (za, pa), (zb, pb) in zip(rings, rings[1:]):
        p.loft(pa, pb, za, zb, "glass", cap="shell" if zb == rings[-1][0] else None)
        for i in range(6):
            va, vb = pa[i], pb[i]

            def knob(v, s):
                r = math.hypot(*v) or 1
                nx, ny = v[0] / r, v[1] / r
                return ccw([(v[0] + nx * s * 1.4, v[1] + ny * s * 1.4), (v[0] - ny * s, v[1] + nx * s),
                            (v[0] - nx * s * 0.6, v[1] - ny * s * 0.6), (v[0] + ny * s, v[1] - nx * s)])

            p.loft(knob(va, 0.14), knob(vb, 0.1), za, zb, "shell" if i % 2 == 0 else "glow", cap=None)
    p.loft(circle(0.3, 6), circle(0.02, 6), rings[-1][0], rings[-1][0] + 6, "shell")
    return [p]


def com_sign():
    """Commercial tower (sheet_core, fourth): white with cut corners, glass between, a tall glowing blank sign panel."""
    p = Part("com_sign")
    z = podium(p, chamfer(6.6, 6.6, 1.0), 4 * FLOOR)
    core = chamfer(4.6, 4.6, 0.8)
    z1 = office(p, core, z, 62, corners=(1, 3, 5, 7), step=0.9)
    corner_masses(p, core, z, z1)
    for f in (16, 32, 48):
        zz = z + f * FLOOR
        band(p, core, 0.32, zz - 0.18, zz + 0.02)
    a, b, length, t = edge(core, 0)
    mid = along(a, t, length / 2)
    p.prism(rrect(mid, t, 1.25, 0.16), 11.5, 30.5, "shell")
    p.panel(out_of(mid, t, 0.16), (t[1], -t[0]), 2.2, 11.8, 30.2, mat="sign", off=0.01)
    z2 = cornice(p, core, z1)
    pent = chamfer(3.4, 3.4, 0.6)
    z3 = office(p, pent, z2, 3, step=1.1)
    cornice(p, pent, z3, 0.12, 0.2)
    mast(p, 0, 0, z3 + 0.2, 5, 0.12)
    dish(p, 1.0, -0.9, z2, 0.3)
    return [p]


def gov_hall():
    """Administration hall (sheet_core, second): a long civic block with cut corners, a white colonnade and steps in
    front, a glass dome on the roof."""
    p = Part("gov_hall")
    body = chamfer(14, 8, 0.9)
    band(p, body, 0.8, 0, 0.3)
    band(p, body, 0.4, 0.3, 0.6)
    z1 = office(p, body, 0.6, 4, step=1.1, corners=(1, 3, 5, 7))
    corner_masses(p, body, 0.6, z1, out=0.3)
    z2 = cornice(p, body, z1, 0.3, 0.35)
    for k in range(10):
        x = -5.0 + k * 10 / 9
        p.prism(circle(0.2, 10, x, -5.0), 0.6, z1, "shell")
    p.box(-5.7, -5.7, 5.7, -4.0, z1, z1 + 0.35, "shell", "shell")
    p.box(-5.7, -5.74, 5.7, -5.66, z1 - 0.06, z1, "glow", None)
    for k in range(4):
        p.box(-4.0, -7.4 + k * 0.45, 4.0, -5.7, 0, 0.15 * (k + 1), "shell", "shell")
    drum(p, 0, 0.6, 2.3, z2, z2 + 0.9, ribs=20)
    p.ring(2.3, 2.38, z2 + 0.8, z2 + 0.88, n=48)
    dome(p, 0, 0.6, 2.3, z2 + 0.9, mat="glass", seg=20)
    for x, y in ((-5.2, 2.6), (5.2, 2.6)):
        p.box(x - 0.6, y - 0.5, x + 0.6, y + 0.5, z2, z2 + 0.5, "dark", "dark")
    antennas(p, -5.2, 2.6, z2 + 0.5, n=2, h=1.0)
    return [p]


def edu_school():
    """Education (sheet_civic, first): a long low school block and a round glass library joined by a bridge."""
    p = Part("edu_school")
    block = chamfer(12, 4.4, 0.6, -2.5, -0.6)
    band(p, block, 0.3, 0, 0.15)
    z1 = office(p, block, 0.15, 3, step=1.0, corners=(1, 3, 5, 7))
    corner_masses(p, block, 0.15, z1, out=0.18)
    z2 = cornice(p, block, z1, 0.22, 0.25)
    p.box(-4.5, -3.6, -1.5, -2.8, 0.9, 1.05, "shell", "shell")
    p.box(-4.5, -3.64, -1.5, -3.56, 0.84, 0.9, "glow", None)
    drum(p, 6.4, 0.2, 3.0, 0.15, 0.15 + 3 * FLOOR + 0.3, ribs=28)
    zl = 0.15 + 3 * FLOOR + 0.3
    p.ring(3.0, 3.1, zl - 0.12, zl - 0.04, cx=6.4, cy=0.2, n=48)
    band(p, circle(3.0, 48, 6.4, 0.2), 0.25, zl, zl + 0.25)
    dome(p, 6.4, 0.2, 1.8, zl + 0.25, rings=3, seg=16, mat="glass", squash=0.5)
    p.box(3.3, -0.4, 3.6, 0.6, 0.15 + FLOOR, 0.15 + 2 * FLOOR, "glass", "shell")
    p.loft(chamfer(0.6, 0.6, 0.12, -7.0, 0.6), chamfer(0.25, 0.25, 0.05, -7.0, 0.6), z2, z2 + 4.5, "shell")
    dish(p, -5.5, 0.4, z2, 0.3)
    return [p]


def sci_lab():
    """Research (sheet_civic, second): a laboratory around a white geodesic dome, an annex and a slim antenna tower."""
    p = Part("sci_lab")
    slab = chamfer(12, 4.6, 0.7, 0, -2.6)
    band(p, slab, 0.3, 0, 0.15)
    z1 = office(p, slab, 0.15, 3, step=1.0, corners=(1, 3, 5, 7))
    corner_masses(p, slab, 0.15, z1, out=0.18)
    cornice(p, slab, z1, 0.22, 0.25)
    drum(p, 0.4, 2.0, 3.4, 0, 1.4, ribs=24)
    band(p, circle(3.4, 48, 0.4, 2.0), 0.2, 1.4, 1.6)
    p.ring(3.6, 3.68, 1.5, 1.58, cx=0.4, cy=2.0, n=48)
    dome(p, 0.4, 2.0, 3.2, 1.6, rings=6, seg=14, squash=0.95)
    annex = chamfer(3.2, 3.2, 0.5, 5.6, 2.2)
    p.prism(annex, 0, 2.6, "shell")
    for i in (0, 2, 4, 6):
        a, b, length, t = edge(annex, i)
        p.panel(out_of(along(a, t, length / 2), t, 0), (t[1], -t[0]), 0.08, 0.3, 2.4)
    tx, ty = -5.4, 2.4
    p.loft(circle(0.7, 8, tx, ty), circle(0.3, 8, tx, ty), 0, 13, "shell")
    for zz, r in ((7.0, 1.0), (10.0, 0.8)):
        p.ring(0.3, r, zz, zz + 0.2, cx=tx, cy=ty, n=24)
    mast(p, tx, ty, 13, 3.5, 0.1)
    for x in (-3.5, 3.2):
        dish(p, x, -2.4, z1 + 0.25, 0.4)
    return [p]


def culture():
    """Culture (sheet_civic, third): an oval arena with a glowing ring roof, and a museum of stacked offset cubes."""
    p = Part("culture")
    n = 48
    ax = -3.5
    band(p, ellipse(7.8, 6.0, n, ax), 0, 0, 0.3)
    drum_poly = ellipse(7.0, 5.2, n, ax)
    p.prism(drum_poly, 0.3, 1.7, "glass", cap=None)
    for i in range(0, n, 2):
        a = i * 2 * math.pi / n
        v = drum_poly[i]
        tx, ty = -7.0 * math.sin(a), 5.2 * math.cos(a)
        tl = math.hypot(tx, ty)
        p.prism(rrect(v, (tx / tl, ty / tl), 0.06, 0.12, 0.02), 0.3, 1.7, "shell")
    p.loft(drum_poly, ellipse(7.9, 6.1, n, ax), 1.7, 3.2, "shell")
    ring_poly(p, ellipse(7.9, 6.1, n, ax), ellipse(5.4, 3.8, n, ax), 3.2, 3.45, out_mat="glow", in_mat="glow")
    p.prism(ellipse(5.4, 3.8, n, ax), 0.3, 2.9, "rail")
    for k in range(3):
        p.box(ax - 2.0, -6.9 + k * 0.4, ax + 2.0, -5.4, 0, 0.12 * (k + 1), "shell", "shell")
    cubes = [(6.4, -0.6, 3.2, 0.0, 1.8), (7.2, 0.2, 2.7, 1.8, 3.3), (6.0, 0.9, 2.2, 3.3, 4.6)]
    for cx, cy, s, z0, z1 in cubes:
        p.box(cx - s / 2, cy - s / 2, cx + s / 2, cy + s / 2, z0, z1, "shell", "shell")
        p.face([(cx - s / 2 + 0.25, cy - s / 2 - 0.01, z0 + 0.3), (cx + s / 2 - 0.25, cy - s / 2 - 0.01, z0 + 0.3),
                (cx + s / 2 - 0.25, cy - s / 2 - 0.01, z1 - 0.25), (cx - s / 2 + 0.25, cy - s / 2 - 0.01, z1 - 0.25)], "glass",
               [(0, z0), (s, z0), (s, z1), (0, z1)])
        p.box(cx - s / 2, cy - s / 2 - 0.03, cx + s / 2, cy - s / 2 + 0.02, z1 - 0.1, z1 - 0.04, "glow", None)
    return [p]


def medical():
    """Medical and life science (sheet_civic, fourth): curved glass ward wings, a round core with a drone pad
    marked by a cyan cross, and a sealed white biolab."""
    p = Part("medical")
    for a0, a1 in ((-160, -95), (-85, -20)):
        wing = arc_poly(5.2, 7.6, a0, a1, 10, 0, 3.0)
        band(p, wing, 0.15, 0, 0.15)
        z1 = office(p, wing, 0.15, 6, step=1.2)
        cornice(p, wing, z1, 0.15, 0.25)
    core = circle(2.8, 32, 0, 3.0)
    z1 = office(p, core, 0, 8, step=99)
    z2 = cornice(p, core, z1, 0.3, 0.3)
    band(p, circle(2.4, 32, 0, 3.0), 0, z2, z2 + 0.12, "dark", "dark")
    p.ring(2.0, 2.1, z2 + 0.12, z2 + 0.16, cy=3.0, n=48)
    p.box(-0.18, 2.1, 0.18, 3.9, z2 + 0.12, z2 + 0.17, "glow", "glow")
    p.box(-0.9, 2.82, 0.9, 3.18, z2 + 0.12, z2 + 0.17, "glow", "glow")
    lab = chamfer(4.2, 4.2, 0.6, 7.6, 4.6)
    p.prism(lab, 0, 3.4, "shell")
    for i in range(0, 8, 2):
        a, b, length, t = edge(lab, i)
        for s in (0.3, 0.7):
            p.panel(out_of(along(a, t, length * s), t, 0), (t[1], -t[0]), 0.06, 0.3, 3.1)
    glow_band(p, lab, 0.02, 3.1, 3.18)
    for x, y in ((6.8, 4.0), (8.4, 5.2)):
        p.box(x - 0.4, y - 0.4, x + 0.4, y + 0.4, 3.4, 3.9, "dark", "dark")
    return [p]


def energy():
    """Energy (sheet_works, first): a doughnut fusion reactor on legs with a glowing inner rim and core, battery
    tanks and a solar array."""
    p = Part("energy")
    fx = -3.0
    band(p, circle(8.6, 64, fx), 0, 0, 0.25)
    for k in range(8):
        th = k * math.pi / 4 + math.pi / 8
        c, s = math.cos(th), math.sin(th)

        def sq(r, w):
            return ccw([(fx + (r - w) * c - w * s, (r - w) * s + w * c), (fx + (r + w) * c - w * s, (r + w) * s + w * c),
                        (fx + (r + w) * c + w * s, (r + w) * s - w * c), (fx + (r - w) * c + w * s, (r - w) * s - w * c)])

        p.loft(sq(8.0, 0.45), sq(6.8, 0.3), 0.25, 2.0, "shell", cap="shell")
    p.ring(4.6, 7.3, 1.8, 4.2, outer="shell", inner="glow", cap="shell", n=64, cx=fx)
    p.ring(7.3, 7.38, 2.9, 3.06, n=64, cx=fx)
    p.ring(4.5, 4.6, 4.2, 4.3, n=64, cx=fx)
    drum(p, fx, 0, 2.0, 0.25, 2.8, ribs=16, seg=32)
    p.prism(circle(0.6, 16, fx), 2.8, 5.0, "glow", cap="glow")
    for cx, cy in ((7.0, -3.2), (9.7, -3.2), (8.35, -0.8)):
        p.prism(circle(1.15, 24, cx, cy), 0, 3.0, "shell", cap=None)
        for zz in (1.0, 2.0):
            p.ring(1.15, 1.21, zz, zz + 0.08, cx=cx, cy=cy, n=24)
        dome(p, cx, cy, 1.15, 3.0, rings=3, seg=24, squash=0.35)
    for r in range(3):
        y = 2.6 + r * 1.6
        tilted(p, 5.6, y, 10.6, y + 1.2, 0.35, 0.95)
        p.box(5.6, y - 0.05, 10.6, y + 0.05, 0, 0.35, "dark", "dark")
    return [p]


def security():
    """Security (sheet_works, second): a tall white watch tower with a glass deck and a sensor ring, a fortified
    headquarters with glass slits, and a drone hangar."""
    p = Part("security")
    band(p, circle(2.8, 32), 0, 0, 0.4)
    p.loft(circle(1.6, 8, rot=math.pi / 8), circle(1.0, 8, rot=math.pi / 8), 0.4, 20, "shell", cap=None,
           edge_mats=["shell", "glass"])
    p.loft(circle(1.0, 24), circle(2.5, 24), 20, 21, "shell")
    p.prism(circle(2.5, 24), 21, 22.4, "glass", cap=None)
    p.ring(2.5, 2.58, 21.05, 21.15, n=48)
    p.loft(circle(2.7, 24), circle(1.2, 24), 22.4, 23.0, "shell", cap="shell")
    p.ring(1.3, 2.1, 23.3, 23.5, outer="glow", n=48)
    mast(p, 0, 0, 23.0, 4.5, 0.1)
    hq = chamfer(7.4, 5.0, 0.8, 7.0, -1.0)
    band(p, hq, 0.3, 0, 0.2)
    for z0, z1, m in ((0.2, 0.9, "shell"), (0.9, 1.2, "glass"), (1.2, 1.9, "shell"), (1.9, 2.2, "glass"), (2.2, 2.9, "shell")):
        p.prism(hq if m == "shell" else offset(hq, -0.08), z0, z1, m)
    corner_masses(p, hq, 0.2, 2.9, out=0.2)
    cornice(p, hq, 2.9, 0.15, 0.2)
    p.box(4.8, 2.8, 9.8, 6.4, 0, 2.3, "shell", "shell")
    p.face([(9.81, 3.4, 0.1), (9.81, 5.8, 0.1), (9.81, 5.8, 1.9), (9.81, 3.4, 1.9)], "rail", [(0, 0), (2.4, 0), (2.4, 1.8), (0, 1.8)])
    p.box(9.8, 3.3, 9.86, 5.9, 1.95, 2.02, "glow", None)
    p.ring(1.0, 1.08, 2.3, 2.36, cx=7.3, cy=4.6, n=32)
    dish(p, 5.4, -2.6, 3.1, 0.35)
    return [p]


def logistics():
    """Logistics and industry (sheet_works, third): an automated warehouse with drone pads on the roof, loading
    doors under a cyan line, stacks of containers."""
    p = Part("logistics")
    wh = chamfer(12, 8, 0.6)
    band(p, wh, 0.3, 0, 0.15)
    p.prism(wh, 0.15, 3.4, "shell", edge_mats=["shell"])
    p.prism(offset(wh, 0.01), 2.5, 2.9, "glass", cap=None)
    for i in range(0, 8, 2):
        a, b, length, t = edge(wh, i)
        k = round(length / 1.4)
        for j in range(1, k):
            p.prism(rrect(along(a, t, length * j / k), t, 0.08, 0.12, 0.01), 0.15, 3.4, "shell")
    a, b, length, t = edge(wh, 0)
    for j in range(5):
        c = along(a, t, length * (j + 0.75) / 5.5)
        p.panel(out_of(c, t, 0), (t[1], -t[0]), 1.1, 0.15, 1.5, mat="rail", off=0.015)
        p.panel(out_of(c, t, 0), (t[1], -t[0]), 1.1, 1.62, 1.68, off=0.02)
    cornice(p, wh, 3.4, 0.12, 0.2)
    for x in (-3.0, 3.0):
        band(p, circle(1.5, 32, x, 0.8), 0, 3.6, 3.7, "dark", "dark")
        p.ring(1.1, 1.2, 3.7, 3.74, cx=x, cy=0.8, n=32)
    p.box(-0.8, 1.8, 0.8, 3.2, 3.6, 4.4, "glass", "shell")
    mats = ["cont", "rail", "cont", "shell", "rail", "cont"]
    k = 0
    for row in range(2):
        for col in range(4):
            x0, y0 = -5.4 + col * 2.6, -7.6 + row * 0.6
            for lvl in range((col + row) % 3 + 1):
                p.box(x0, y0, x0 + 2.2, y0 + 0.48, lvl * 0.48, lvl * 0.48 + 0.46, mats[k % 6], mats[k % 6])
                k += 1
    return [p]


def site():
    """Construction site (sheet_works, fourth): white hoardings with a light line, a half-built concrete frame and a
    tower crane (its jib is a separate object, crane_jib, so Unity can turn it)."""
    p = Part("site")
    p.box(-5.6, -5.6, 5.6, 5.6, 0, 0.1, "concrete", "concrete")
    for x0, y0, x1, y1 in ((-5.6, -5.6, 5.6, -5.45), (-5.6, 5.45, 5.6, 5.6), (-5.6, -5.45, -5.45, 5.45), (5.45, -5.45, 5.6, 5.45)):
        p.box(x0, y0, x1, y1, 0, 1.3, "shell", "shell")
    for x0, y0, x1, y1 in ((-5.62, -5.64, 5.62, -5.6), (-5.62, 5.6, 5.62, 5.64), (-5.64, -5.6, -5.6, 5.6), (5.6, -5.6, 5.64, 5.6)):
        p.box(x0, y0, x1, y1, 1.12, 1.18, "glow", None)
    cols = [(-3 + i * 2, -2 + j * 2) for i in range(4) for j in range(3)]
    for f in range(4):
        z = 0.1 + f * FLOOR
        part = cols if f < 3 else cols[:6]
        xs = [c[0] for c in part]
        ys = [c[1] for c in part]
        if f > 0:
            p.box(min(xs) - 0.4, min(ys) - 0.4, max(xs) + 0.4, max(ys) + 0.4, z - 0.08, z, "concrete", "concrete")
        for x, y in part:
            p.box(x - 0.1, y - 0.1, x + 0.1, y + 0.1, z, z + FLOOR - 0.08, "concrete", "concrete")
    p.box(-1.2, 3.0, 0.8, 4.2, 0.1, 0.7, "cont", "cont")
    p.box(1.4, 3.2, 3.6, 4.4, 0.1, 0.55, "rail", "rail")
    cx, cy, h = 4.2, -3.8, 9.0
    p.box(cx - 0.5, cy - 0.5, cx + 0.5, cy + 0.5, 0.1, 0.5, "concrete", "concrete")
    for dx, dy in ((-0.22, -0.22), (0.22, -0.22), (0.22, 0.22), (-0.22, 0.22)):
        p.box(cx + dx - 0.04, cy + dy - 0.04, cx + dx + 0.04, cy + dy + 0.04, 0.5, h, "crane", "crane")
    for zz in range(1, int(h) * 2):
        z = 0.5 + zz * 0.45
        if z > h:
            break
        p.box(cx - 0.26, cy - 0.26, cx + 0.26, cy + 0.26, z, z + 0.04, "crane", None)
    jib = Part("crane_jib")
    jib.box(-2.2, -0.15, 6.0, 0.15, 0, 0.3, "crane", "crane")
    jib.box(-2.2, -0.35, -1.2, 0.35, -0.3, 0.3, "concrete", "concrete")
    jib.box(-0.35, -0.35, 0.35, 0.35, 0.3, 1.0, "crane", "crane")
    jib.box(-0.4, -0.38, 0.4, -0.34, 0.45, 0.85, "glass", None)
    jib.box(4.8, -0.02, 4.84, 0.02, -4.0, 0, "dark", "dark")
    jib.box(4.5, -0.3, 5.1, 0.3, -4.5, -4.0, "concrete", "concrete")
    jib.box(5.96, -0.06, 6.06, 0.06, 0.3, 0.42, "glow", "glow")
    return [p, (jib, h, (cx, cy))]


def off_mid():
    """Filler office, 14 floors: glass with white mullions and cut white corners on a lit podium."""
    p = Part("off_mid")
    z = podium(p, chamfer(8.8, 6.8, 1.0), 2 * FLOOR, step=1.2)
    core = chamfer(7.6, 5.6, 0.8)
    z1 = office(p, core, z, 14, corners=(1, 3, 5, 7), step=1.0)
    corner_masses(p, core, z, z1, out=0.22)
    z2 = cornice(p, core, z1, 0.25, 0.3)
    p.box(-2.4, -1.2, 0.4, 1.2, z2, z2 + 0.7, "dark", "dark")
    p.box(1.0, -0.8, 2.6, 1.6, z2, z2 + 0.45, "shell", "shell")
    dish(p, 1.8, 0.4, z2 + 0.45, 0.3)
    return [p]


def off_low():
    """Filler block, 5 floors: a wide low office or service building."""
    p = Part("off_low")
    body = chamfer(10, 7, 0.8)
    band(p, body, 0.3, 0, 0.15)
    z1 = office(p, body, 0.15, 5, corners=(1, 3, 5, 7), step=1.1)
    corner_masses(p, body, 0.15, z1, out=0.18)
    z2 = cornice(p, body, z1, 0.22, 0.28)
    for x in (-3.0, 0.0, 3.0):
        p.box(x - 0.8, -0.6, x + 0.8, 0.6, z2, z2 + 0.4, "dark", "dark")
    return [p]


def solar_field():
    """Energy filler: rows of tilted solar panels, two battery tanks and a control box."""
    p = Part("solar_field")
    p.box(-9.5, -9.5, 9.5, 9.5, 0, 0.08, "concrete", "concrete")
    for r in range(7):
        y = -8.6 + r * 2.0
        tilted(p, -8.8, y, 3.0, y + 1.3, 0.35, 1.0)
        p.box(-8.8, y - 0.05, 3.0, y + 0.05, 0.08, 0.35, "dark", "dark")
    for cx, cy in ((6.2, -5.5), (6.2, -2.4)):
        p.prism(circle(1.2, 24, cx, cy), 0.08, 3.0, "shell", cap=None)
        p.ring(1.2, 1.26, 1.6, 1.68, cx=cx, cy=cy, n=24)
        dome(p, cx, cy, 1.2, 3.0, rings=3, seg=24, squash=0.35)
    box = chamfer(4.2, 3.6, 0.4, 6.2, 3.6)
    p.prism(box, 0.08, 2.0, "shell")
    p.prism(offset(box, 0.01), 1.1, 1.5, "glass", cap=None)
    glow_band(p, box, 0.02, 1.86, 1.92)
    return [p]


BUILDINGS = {"res_a": res_a, "res_b": res_b, "res_c": res_c, "res_low": res_low, "ai_centre": ai_centre,
             "com_crystal": com_crystal, "com_sign": com_sign, "gov_hall": gov_hall, "edu_school": edu_school,
             "sci_lab": sci_lab, "culture": culture, "medical": medical, "energy": energy, "security": security,
             "logistics": logistics, "site": site, "off_mid": off_mid, "off_low": off_low, "solar_field": solar_field,
             "res_a28": lambda: res_a(28, "res_a28"), "res_a50": lambda: res_a(50, "res_a50"),
             "res_b20": lambda: res_b(20, "res_b20"), "res_b40": lambda: res_b(40, "res_b40")}
LAYOUT = {"ai_centre": (0, 0), "res_a": (22, 4), "res_b": (29, 6), "res_c": (38, 4), "res_low": (29, -4),
          "com_crystal": (-18, 6), "com_sign": (-26, 2), "gov_hall": (0, -22), "edu_school": (-30, -18),
          "sci_lab": (-48, -4), "culture": (-12, -40), "medical": (18, -22), "energy": (42, -22), "security": (-40, 20),
          "logistics": (12, -44), "site": (38, -42)}


def make(name):
    parts = BUILDINGS[name]()
    root = parts[0].build()
    for extra in parts[1:]:
        q, z, xy = (extra + ((0, 0),))[:3] if isinstance(extra, tuple) else (extra, 0, (0, 0))
        q.build(parent=root, loc=(xy[0], xy[1], z))
    return root


def export(root, name):
    os.makedirs(OUT_FBX, exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    root.select_set(True)
    for c in root.children_recursive:
        c.select_set(True)
    bpy.context.view_layer.objects.active = root
    loc = root.location.copy()
    root.location = (0, 0, 0)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT_FBX, f"kit_{name}.fbx"), use_selection=True,
                             apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                             bake_space_transform=True, object_types={"MESH"}, mesh_smooth_type="FACE",
                             path_mode="STRIP", embed_textures=False)
    root.location = loc


def render(cam_loc=(95, -150, 95), look=(-2, -12, 6), lens=40, name="preview", size=(1920, 1080), cut=False):
    """cut: transparent background and no ground (for UI cut-outs)."""
    scene = bpy.context.scene
    scene.render.film_transparent = cut
    for engine in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
        try:
            scene.render.engine = engine
            break
        except TypeError:
            continue
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.view_settings.view_transform = "Standard"
    for attr, val in (("taa_render_samples", 48), ("use_raytracing", True), ("use_shadows", True)):
        try:
            setattr(scene.eevee, attr, val)
        except Exception:
            pass
    world = bpy.data.worlds.new("dusk")
    scene.world = world
    try:
        world.use_nodes = True
    except Exception:
        pass
    bg = world.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = (0.05, 0.07, 0.14, 1)
    bg.inputs["Strength"].default_value = 0.6
    if not cut:
        ground = Part("ground")
        ground.box(-120, -120, 120, 120, -0.1, 0, "dark", "dark")
        ground.build(bevel=False)
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy = 3.0
    sun.data.color = (1.0, 0.9, 0.82)
    sun.rotation_euler = (math.radians(62), 0, math.radians(28))
    scene.collection.objects.link(sun)
    fill = bpy.data.objects.new("fill", bpy.data.lights.new("fill", "SUN"))
    fill.data.energy = 1.1
    fill.data.color = (0.55, 0.65, 1.0)
    fill.rotation_euler = (math.radians(60), 0, math.radians(-120))
    scene.collection.objects.link(fill)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.lens = lens
    cam.location = cam_loc
    scene.collection.objects.link(cam)
    target = bpy.data.objects.new("target", None)
    target.location = look
    scene.collection.objects.link(target)
    con = cam.constraints.new("TRACK_TO")
    con.target = target
    scene.camera = cam
    os.makedirs(OUT_PNG, exist_ok=True)
    scene.render.filepath = os.path.join(OUT_PNG, name + ".png")
    bpy.ops.render.render(write_still=True)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    names = [a for a in argv if not a.startswith("--")] or list(BUILDINGS)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    make_materials()
    roots = {}
    for n in names:
        roots[n] = make(n)
        if "--export" in argv:
            export(roots[n], n)
    for n, r in roots.items():
        r.location = (*LAYOUT.get(n, (0, 0)), 0)
    if "--render" in argv:
        render()
    if "--solo" in argv:
        n = names[0]
        for r in roots.values():
            r.location = (0, 0, 0)
        bpy.context.view_layer.update()
        pts = [o.matrix_world @ v.co for o in [roots[n], *roots[n].children] for v in o.data.vertices]
        lo = [min(v[i] for v in pts) for i in range(3)]
        hi = [max(v[i] for v in pts) for i in range(3)]
        cx, cy = (lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2
        h = max(hi[2] * 1.05, 1.5 * max(hi[0] - lo[0], hi[1] - lo[1]))
        look = hi[2] * 0.5
        cut = "--cut" in argv
        render((cx + h * 0.5, cy - h * 0.85, look + h * 0.37), (cx, cy, look), 30,
               "solo_" + n + ("_cut" if cut else ""), (600, 800) if cut else (1200, 1600), cut)
    if "--close" in argv:
        render((24, -26, 22), (12, 0, 15), 50, "preview_close")


main()
