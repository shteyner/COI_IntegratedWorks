"""Concept of the modular steel mill, true proportions: 116 x 39 tiles = 232 x 78 m (the game adds a row for
the columns of the roof). X along the rails, Y from the rails to
the furnaces, Z up, metres. Run: blender -b -P mill.py -- <view,view> [cycles]"""
import math
import os
import random
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__)).replace("\\", "/") + "/"
MODEL = "C:/work/COI_mods/BucketWheelExcavator/model/"          # only read: helper functions and the texture kit
exec(open(MODEL + "blender/parts.py", encoding="utf-8").read())
bpy.ops.wm.read_factory_settings(use_empty=True)
random.seed(4)
sc = bpy.context.scene
GAME = "export" in sys.argv                                     # for the game: no rails and no unloaders, the vanilla station stands there
FY = -1.7 if GAME else 0.0                                      # its rails run 2 m behind the edge: the columns need a row of their own

LINES = 8
EAST = 20.0 * (LINES - 6)                                        # products, chimney and control room were drawn for six lines
W = 192.0 + EAST
TOWERS = 14.0                                                    # depth of the strip with the silo towers: all that is behind it moves back

YARD = 24.0 if "yard" in sys.argv else 0.0                        # strip at the back for the systems a player can add

NAMES = ["yellow", "green", "steel", "dark", "wall", "roof", "concrete", "gravel", "glass", "glow", "black", "white", "hazard",
         "rust", "coal", "lime", "lamp", "red", "greenwall", "slab", "slag"]
YE, GR, ST, DK, WA, RO, CO, GV, GL, HOT, BK, WH, HZ, RU, CL, LI, LA, RD, GW, SL, SG = range(len(NAMES))


def kit_mat(name, stem, size, tint=None, metal=0.0, rough=None):
    m = material("SM_" + name, (0.5, 0.5, 0.5), 0.7, metal)
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    co = nt.nodes.new("ShaderNodeTexCoord")
    mp = nt.nodes.new("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = (1 / size,) * 3
    nt.links.new(co.outputs["Object"], mp.inputs["Vector"])

    def tex(kind, raw):
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = img(KIT + stem + "_" + kind + ".png", raw)
        t.projection, t.projection_blend = "BOX", 0.1
        nt.links.new(mp.outputs["Vector"], t.inputs["Vector"])
        return t
    out = tex("albedo", False).outputs["Color"]
    if tint:
        mx = nt.nodes.new("ShaderNodeMix")
        mx.data_type, mx.blend_type = "RGBA", "MULTIPLY"
        mx.inputs[0].default_value = 1.0
        nt.links.new(out, mx.inputs[6])
        mx.inputs[7].default_value = (*tint, 1)
        out = mx.outputs[2]
    nt.links.new(out, b.inputs["Base Color"])
    if rough is None:
        inv = nt.nodes.new("ShaderNodeInvert")
        nt.links.new(tex("smooth", True).outputs["Color"], inv.inputs["Color"])
        nt.links.new(inv.outputs["Color"], b.inputs["Roughness"])
    else:
        b.inputs["Roughness"].default_value = rough
    return m


def glow(name, rgb, power):
    m = material("SM_" + name, rgb, 0.6)
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Emission Color"].default_value = (*rgb, 1)
    b.inputs["Emission Strength"].default_value = power
    return m


def pane():
    """Dirty industrial glass: dark, reflects the sky, a little warm light from inside, different from pane to pane."""
    m = material("SM_glass", (0.06, 0.085, 0.095), 0.12, 0.3)
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    co, vo, rp = nt.nodes.new("ShaderNodeTexCoord"), nt.nodes.new("ShaderNodeTexNoise"), nt.nodes.new("ShaderNodeValToRGB")
    vo.inputs["Scale"].default_value = 0.09
    rp.color_ramp.elements[0].color, rp.color_ramp.elements[0].position = (0.05, 0.035, 0.02, 1), 0.42
    rp.color_ramp.elements[1].color, rp.color_ramp.elements[1].position = (1.0, 0.46, 0.13, 1), 0.7
    nt.links.new(co.outputs["Object"], vo.inputs["Vector"])
    nt.links.new(vo.outputs["Fac"], rp.inputs["Fac"])
    nt.links.new(rp.outputs["Color"], b.inputs["Emission Color"])
    b.inputs["Emission Strength"].default_value = 0.32
    return m


def hazard():
    m = material("SM_hazard", (0.8, 0.5, 0.02), 0.6)
    nt = m.node_tree
    co = nt.nodes.new("ShaderNodeTexCoord")
    mp = nt.nodes.new("ShaderNodeMapping")
    mp.inputs["Rotation"].default_value = (0, math.radians(45), math.radians(45))
    wv = nt.nodes.new("ShaderNodeTexWave")
    wv.inputs["Scale"].default_value = 0.32
    rp = nt.nodes.new("ShaderNodeValToRGB")
    rp.color_ramp.interpolation = "CONSTANT"
    rp.color_ramp.elements[0].color = (0.02, 0.02, 0.02, 1)
    rp.color_ramp.elements[1].color, rp.color_ramp.elements[1].position = (0.75, 0.42, 0.02, 1), 0.5
    nt.links.new(co.outputs["Object"], mp.inputs["Vector"])
    nt.links.new(mp.outputs["Vector"], wv.inputs["Vector"])
    nt.links.new(wv.outputs["Fac"], rp.inputs["Fac"])
    nt.links.new(rp.outputs["Color"], nt.nodes["Principled BSDF"].inputs["Base Color"])
    return m


MATS = [kit_mat("yellow", "yellow", 5, rough=0.5), material("SM_green", (0.035, 0.105, 0.065), 0.55), kit_mat("steel", "steel", 5, metal=0.35),
        kit_mat("dark", "dark", 5), kit_mat("wall", "wall", 5), kit_mat("roof", "roof", 5), kit_mat("concrete", "concrete", 8),
        kit_mat("gravel", "gravel", 5), pane(), glow("hot", (1.0, 0.13, 0.0), 1.5),
        material("SM_black", (0.012, 0.012, 0.013), 0.9), material("SM_white", (0.62, 0.64, 0.64), 0.5), hazard(),
        kit_mat("rust", "gravel", 3, (0.75, 0.33, 0.2)), kit_mat("coal", "gravel", 3, (0.09, 0.09, 0.1)), kit_mat("lime", "gravel", 3, (1.5, 1.45, 1.3)),
        glow("lamp", (1.0, 0.86, 0.62), 12.0), kit_mat("red", "yellow", 5, (0.42, 0.16, 0.13), rough=0.6),
        kit_mat("greenwall", "wall", 5, (0.13, 0.31, 0.2)), glow("slab", (1.0, 0.07, 0.0), 0.9), kit_mat("slag", "gravel", 3, (0.42, 0.45, 0.52))]

BMS = {}


def G(name):
    """The mesh that collects one group of parts; groups are hidden or shown by view."""
    if name not in BMS:
        BMS[name] = bmesh.new()
    return BMS[name]


def lathe(bm, c, prof, mat, seg=28, m=None, cap=True):
    rings = []
    for r, z in prof:
        ring = [Vector((c[0] + r * math.cos(2 * math.pi * i / seg), c[1] + r * math.sin(2 * math.pi * i / seg), c[2] + z)) for i in range(seg)]
        rings.append([bm.verts.new(m @ p if m else p) for p in ring])
    for a, b in zip(rings, rings[1:]):
        for i in range(seg):
            f = bm.faces.new((a[i], a[(i + 1) % seg], b[(i + 1) % seg], b[i]))
            f.material_index, f.smooth = mat, True
    for r in (rings[0], rings[-1]) if cap else ():
        bm.faces.new(r).material_index = mat


def pipe(bm, pts, r, mat, seg=12, flange=None):
    pts = [Vector(p) for p in pts]
    for a, b in zip(pts, pts[1:]):
        add_cyl(bm, a, b, r, mat, seg)
        if flange:
            n = int((b - a).length // flange)
            for i in range(1, n + 1):
                p, d = a.lerp(b, i / (n + 1)), (b - a).normalized()
                add_cyl(bm, p - d * 0.12, p + d * 0.12, r * 1.16, mat, seg)
    for p in pts[1:-1]:
        lathe(bm, p, [(r * 1.03 * math.cos(t), r * 1.03 * math.sin(t)) for t in (-1.5, -1.0, -0.5, 0, 0.5, 1.0, 1.5)], mat, seg)


def gable(bm, x0, x1, y0, y1, z0, h, mat, over=0.8, t=0.35):
    """Pitched roof, ridge along X."""
    ym = (y0 + y1) / 2
    for s, ye in ((-1, y0 - over), (1, y1 + over)):
        ze = z0 - over * h / (ym - y0)
        v = [bm.verts.new(p) for p in ((x0 - over, ye, ze), (x1 + over, ye, ze), (x1 + over, ym, z0 + h), (x0 - over, ym, z0 + h),
                                       (x0 - over, ye, ze + t), (x1 + over, ye, ze + t), (x1 + over, ym, z0 + h + t), (x0 - over, ym, z0 + h + t))]
        for idx in BOX_FACES:
            bm.faces.new([v[i] for i in idx]).material_index = mat
    for x in (x0, x1):
        bm.faces.new([bm.verts.new(p) for p in ((x, y0, z0), (x, y1, z0), (x, ym, z0 + h))]).material_index = WA


def lantern(bm, x0, x1, ym, z, w=2.6, h=2.2):
    """Raised ventilator on the ridge with a glowing window band."""
    add_box(bm, (x0, ym - w / 2, z - 0.8), (x1, ym + w / 2, z + h), WA)
    for s in (-1, 1):
        n = round((x1 - x0) / 2.5)
        for i in range(n):
            a = x0 + (x1 - x0) * i / n
            add_box(bm, (a + 0.2, ym + s * w / 2 - 0.05, z + 0.5), (a + (x1 - x0) / n - 0.2, ym + s * w / 2 + 0.05, z + h - 0.4), GL)
    add_box(bm, (x0 - 0.4, ym - w / 2 - 0.6, z + h), (x1 + 0.4, ym + w / 2 + 0.6, z + h + 0.25), RO)


def windows_y(bm, x0, x1, y, z0, z1, step=2.0, out=-1):
    """Window band in a wall across Y: panes, mullions and a steel frame."""
    n = max(1, round((x1 - x0) / step))
    add_box(bm, (x0, y - 0.06, z0), (x1, y + 0.06, z1), GL)
    for i in range(n + 1):
        x = x0 + (x1 - x0) * i / n
        add_box(bm, (x - 0.09, y - 0.14, z0), (x + 0.09, y + 0.14, z1), DK)
    m = max(1, round((z1 - z0) / 1.8))
    for i in range(m + 1):
        z = z0 + (z1 - z0) * i / m
        add_box(bm, (x0, y - 0.13, z - 0.07), (x1, y + 0.13, z + 0.07), DK)


def windows_x(bm, x, y0, y1, z0, z1, step=2.0):
    n = max(1, round((y1 - y0) / step))
    add_box(bm, (x - 0.06, y0, z0), (x + 0.06, y1, z1), GL)
    for i in range(n + 1):
        y = y0 + (y1 - y0) * i / n
        add_box(bm, (x - 0.14, y - 0.09, z0), (x + 0.14, y + 0.09, z1), DK)
    for z in (z0, (z0 + z1) / 2, z1):
        add_box(bm, (x - 0.13, y0, z - 0.07), (x + 0.13, y1, z + 0.07), DK)


def deck(bm, x0, y0, x1, y1, z, rail=True):
    add_box(bm, (x0, y0, z - 0.2), (x1, y1, z), ST)
    if rail:
        for a, b in (((x0, y0), (x1, y0)), ((x1, y0), (x1, y1)), ((x1, y1), (x0, y1)), ((x0, y1), (x0, y0))):
            add_handrail(bm, (*a, z), (*b, z), YE, 1.1, 2.0)


def lattice(bm, a, b, h, w, mat, step=3.0, r=0.14):
    """Box truss from a to b (centre of the lower chord plane)."""
    a, b = Vector(a), Vector(b)
    d = (b - a).normalized()
    s = d.cross(Vector((0, 0, 1))).normalized() * (w / 2)
    up = Vector((0, 0, h))
    n = max(1, round((b - a).length / step))
    for o in (s, -s, s + up, -s + up):
        add_beam(bm, a + o, b + o, r * 2, r * 2, mat)
    for i in range(n + 1):
        p = a.lerp(b, i / n)
        for o in (s, -s):
            add_beam(bm, p + o, p + o + up, r, r, mat)
        if i < n:
            q = a.lerp(b, (i + 1) / n)
            for o in (s, -s):
                add_beam(bm, *((p + o, q + o + up) if i % 2 else (p + o + up, q + o)), r, r, mat)


def gallery(bm, a, b, w=3.0, h=2.8, legs=None):
    """Closed conveyor gallery on trestles: corrugated box, window strip, yellow lattice under it."""
    a, b = Vector(a), Vector(b)
    d = (b - a).normalized()
    s = d.cross(Vector((0, 0, 1))).normalized()
    up = Vector((0, 0, 1))
    add_beam(bm, a + up * h / 2, b + up * h / 2, w, h, GW)
    add_beam(bm, a + up * (h + 0.1), b + up * (h + 0.1), w + 0.6, 0.2, RO)
    for k in (-1, 1):
        o = s * (k * (w / 2 + 0.03)) + up * h * 0.62
        add_beam(bm, a + o, b + o, 0.08, 0.55, GL)
    lattice(bm, a - up * 1.3, b - up * 1.3, 1.3, w, YE, 2.6)
    n = legs if legs is not None else int((b - a).length // 16)
    for i in range(1, n + 1):
        p = a.lerp(b, i / (n + 1))
        for k in (-1, 1):
            add_beam(bm, Vector((p.x, p.y, 0)) + s * k * 2.6, p + s * k * 1.3 - up * 1.3, 0.45, 0.45, YE)
        z = 3.0
        while z < p.z - 3:
            t = z / p.z
            add_beam(bm, Vector((p.x, p.y, z)) + s * (2.6 - 1.3 * t), Vector((p.x, p.y, z + 3)) - s * (2.6 - 1.3 * t), 0.2, 0.2, YE)
            z += 4


DIGITS = {"1": "bc", "2": "abged", "3": "abgcd", "4": "fgbc", "5": "afgcd", "6": "afgedc", "7": "abc", "8": "abcdefg"}


def number(bm, ch, x, y, z, s, mat):
    """Seven segment number painted on a wall that looks to -Y; x, z = centre, s = height."""
    w, t = s * 0.5, s * 0.14
    seg = {"a": (-w / 2, s / 2 - t, w / 2, s / 2), "g": (-w / 2, -t / 2, w / 2, t / 2), "d": (-w / 2, -s / 2, w / 2, -s / 2 + t),
           "f": (-w / 2, 0, -w / 2 + t, s / 2), "b": (w / 2 - t, 0, w / 2, s / 2), "e": (-w / 2, -s / 2, -w / 2 + t, 0), "c": (w / 2 - t, -s / 2, w / 2, 0)}
    for c in DIGITS[ch]:
        a = seg[c]
        add_box(bm, (x + a[0], y - 0.08, z + a[1]), (x + a[2], y, z + a[3]), mat)


def silo(bm, c, r, h, cone, mat, bands=YE, leg=0.0):
    x, y = c
    lathe(bm, (x, y, leg), [(r, 0), (r, h)], mat, 36)
    lathe(bm, (x, y, leg + h), [(r + 0.35, 0), (r + 0.35, 0.35), (1.2, cone), (1.2, cone + 1.2)], RO, 36)
    for z in (0.12, 0.94):
        lathe(bm, (x, y, leg + h * z), [(r + 0.12, 0), (r + 0.12, 0.9)], bands, 36)
    for i in range(18):
        t = 2 * math.pi * i / 18
        p = Vector((x + (r + 0.1) * math.cos(t), y + (r + 0.1) * math.sin(t), leg))
        add_box(bm, (p.x - 0.12, p.y - 0.12, leg), (p.x + 0.12, p.y + 0.12, leg + h), DK)
    n = 20
    for i in range(n):                                                             # railing round the edge of the roof
        a, b = (Vector((x + (r + 0.2) * math.cos(2 * math.pi * k / n), y + (r + 0.2) * math.sin(2 * math.pi * k / n), leg + h + 0.35)) for k in (i, i + 1))
        add_handrail(bm, a, b, YE, 1.1, 3)
    for i in range(int((h + leg) / 0.9)):                                          # stair round the shell
        t = -2.4 + i * 0.9 / r
        q = Vector((math.cos(t), math.sin(t), 0))
        p = Vector((x, y, 0.45 + i * 0.9)) + q * (r + 0.7)
        add_box(bm, (p.x - 0.6, p.y - 0.6, p.z), (p.x + 0.6, p.y + 0.6, p.z + 0.14), YE)


# ---------------------------------------------------------------- site
def build_site():
    b = G("site")
    add_box(b, (0, 14 if GAME else 0, -0.5), (W, 64 + TOWERS + (0 if GAME else YARD), 0.2), CO)          # in the game the yard has a slab of its own
    if GAME:
        return
    add_box(b, (-110, 0.6, -0.3), (350, 8.4, 0.32), GV)
    for s in (-0.8, 0.8):
        add_box(b, (-110, 4.5 + s - 0.07, 0.42), (350, 4.5 + s + 0.07, 0.66), ST)
    x = -109.0
    while x < 349:
        add_box(b, (x, 2.9, 0.3), (x + 0.32, 6.1, 0.46), DK)
        x += 0.95
    for x in range(0, int(W) + 1, 4):                                                     # safety line on the platform
        add_box(b, (x + 0.3, 8.7, 0.2), (x + 2.9, 8.95, 0.23), YE)
    g = G("ground")
    add_box(g, (-900, -900, -1.0), (1100, 1100, -0.05), 0)


# ---------------------------------------------------------------- covered rail hall
def build_rail_hall():
    f, r, u = G("rail_frame"), G("rail_roof"), None if GAME else G("unload")
    H = 11.0
    last = round(W / 10)
    for i in range(0, last + 1):
        x = 1.0 + 10 * i
        if not (GAME and i in (0, last)):                                            # there the pillars of the gates stand
            add_box(f, (x - 0.45, FY + 0.2, 0.2 if FY == 0 else -0.5), (x + 0.45, FY + 1.0, H), YE)
            add_box(f, (x - 0.7, FY, 0.2 if FY == 0 else -0.5), (x + 0.7, FY + 1.3, 1.3), HZ)
            add_beam(f, (x, FY + 0.5, H), (x, 14, H + 1.7), 0.5, 0.9, YE)
            add_beam(f, (x, FY + 0.7, H - 2), (x, FY + 2.6, H + 0.1), 0.35, 0.35, YE)
            add_box(f, (x - 0.3, 3.6, H - 0.1), (x + 0.3, 4.4, H + 0.25), LA)
    add_box(f, (0, FY + 0.25, H - 0.6), (W, FY + 0.95, H + 0.1), YE)
    v = [r.verts.new(p) for p in ((-1.2, FY - 1.2, H + 0.25), (W + 1.2, FY - 1.2, H + 0.25), (W + 1.2, 14.2, H + 2.2), (-1.2, 14.2, H + 2.2),
                                  (-1.2, FY - 1.2, H + 0.6), (W + 1.2, FY - 1.2, H + 0.6), (W + 1.2, 14.2, H + 2.55), (-1.2, 14.2, H + 2.55))]
    for idx in BOX_FACES:
        r.faces.new([v[i] for i in idx]).material_index = RO
    add_box(r, (-1.25, FY - 1.3, H - 0.2), (W + 1.25, FY - 1.1, H + 0.75), GR)
    for i in range(last):                                                          # skylights
        x = 5 + i * (W - 10) / (last - 1)
        a, b = Vector((x - 2.6, 6, 0)), Vector((x + 2.6, 6, 0))
        for k in range(3):
            y = 2.5 + k * 3.6
            z = H + 0.66 + (y + 1.2 - FY) * 1.95 / (15.4 - FY)
            q = [r.verts.new(p) for p in ((x - 2.6, y, z), (x + 2.6, y, z), (x + 2.6, y + 2.8, z + 5.46 / (15.4 - FY)), (x - 2.6, y + 2.8, z + 5.46 / (15.4 - FY)))]
            r.faces.new(q).material_index = GL
    for x in (0.0, W):                                                         # gates of the train
        s = -1 if x == 0 else 1
        p = G("gate")
        add_box(p, (x - 0.6, FY - 0.2, -0.3), (x + 0.6, FY + 1.1, 8.4), HZ)
        add_box(p, (x - 0.6, 8.6, 0.2), (x + 0.6, 9.9, 8.4), HZ)
        y0, y1 = FY - 0.2, 9.9
        z0, z1 = (H + 0.35 + (y - FY + 1.2) * 1.95 / (15.4 - FY) for y in (y0, y1))   # the beam ends in the sheet of the sloping roof
        v = [p.verts.new(q) for q in ((x - 0.6, y0, 8.4), (x + 0.6, y0, 8.4), (x + 0.6, y1, 8.4), (x - 0.6, y1, 8.4), (x - 0.6, y0, z0), (x + 0.6, y0, z0), (x + 0.6, y1, z1), (x - 0.6, y1, z1))]
        for idx in BOX_FACES:
            p.faces.new([v[i] for i in idx]).material_index = YE
        add_box(p, (x - 0.5, 9.9, 0.2), (x + 0.5, 14, H + 2), WA)
        for y in (1.6, 4.75, 7.9):
            add_box(p, (x + s * 0.6, y - 0.35, 9.0), (x + s * 0.95, y + 0.35, 9.6), LA)
    for i in range(0 if GAME else 11):                                              # two modules of the station for every wagon
        x = 16 + i * 20
        add_box(u, (x - 6, 9.6, 0.2), (x + 6, 13.6, 4.4), GR)
        add_box(u, (x - 6.2, 9.4, 4.4), (x + 6.2, 13.8, 4.7), ST)
        add_box(u, (x - 6.0, 9.5, 0.2), (x + 6.0, 9.62, 1.0), HZ)
        if i > 7:                                                                  # steel
            continue
        add_prism(u, (x - 5, 9.8, x + 5, 13.4), 7.6, (x - 5.6, 8.4, x + 5.6, 13.6), 9.4, YE)
        add_prism(u, (x - 1.5, 10.8, x + 1.5, 12.6), 4.7, (x - 5, 9.8, x + 5, 13.4), 7.6, YE)
        for k in (-3.6, 3.6):
            add_box(u, (x + k - 0.5, 9.3, 1.6), (x + k + 0.5, 9.6, 3.6), DK)
            add_box(u, (x + k - 0.2, 6.6, 7.8), (x + k + 0.2, 9.8, 8.2), YE)


# ---------------------------------------------------------------- one furnace line, 20 m wide
def build_line(i):
    X = 40 + 20 * i
    c = X + 10
    n = str(i + 1)
    s, r, f, k = G("line_wall"), G("line_roof"), G("furnace"), G("inside")
    # casting hall: y 14..27, z 15
    add_box(s, (X, 14, 0.2), (X + 20, 14.5, 3.0), CO)
    add_box(s, (X, 14.05, 3.0), (X + 20, 14.45, 15.5), WA)
    add_box(s, (X, 13.95, 14.4), (X + 20, 14.1, 15.5), GR)
    windows_y(s, X + 7.2, X + 18.6, 14.0, 13.4 - 0.2, 14.3, 1.9)
    for x in (X, X + 20):
        add_box(s, (x - 0.35, 13.7, 0.2), (x + 0.35, 14.4, 15.8), DK)
    # sawtooth roof with glass to the front
    for q in range(2):
        y0 = 14.2 + q * 6.4
        v = [r.verts.new(p) for p in ((X, y0, 18.6), (X + 20, y0, 18.6), (X + 20, y0 + 6.4, 15.6), (X, y0 + 6.4, 15.6),
                                      (X, y0 - 0.3, 18.95), (X + 20, y0 - 0.3, 18.95), (X + 20, y0 + 6.4, 15.9), (X, y0 + 6.4, 15.9))]
        for idx in BOX_FACES:
            r.faces.new([v[j] for j in idx]).material_index = RO
        windows_y(r, X + 0.6, X + 19.4, y0, 15.6, 18.6, 2.1)
        for x in (X, X + 20):
            r.faces.new([r.verts.new(p) for p in ((x, y0, 15.5), (x, y0 + 6.4, 15.5), (x, y0, 18.6))]).material_index = WA
    # converter hall: y 27..42, z 26
    add_box(s, (X, 27, 15.6), (X + 20, 27.4, 26), WA)
    windows_y(s, X + 1.6, X + 13.2, 26.95, 19.6, 24.2, 2.0)
    add_box(s, (X + 14.2, 26.8, 18.8), (X + 19.0, 27.05, 25.0), GR)
    number(s, n, X + 16.6, 26.8, 21.9, 4.6, YE)
    add_box(s, (X, 41.6, 12), (X + 20, 42, 26), WA)
    for x in (X, X + 20):
        add_box(s, (x - 0.4, 26.7, 15.6), (x + 0.4, 27.4, 26.2), DK)
    gable(r, X + 0.8, X + 19.2, 27, 42, 26, 3.4, RO)
    add_box(r, (X - 0.3, 26, 26.0), (X + 0.3, 43, 26.5), YE)
    lantern(r, X + 2, X + 18, 34.5, 29.2)
    # frames and the crane in the halls
    for x in (X + 0.3, X + 19.7):
        for y in (15, 27, 41.5):
            add_box(k, (x - 0.35, y - 0.35, 0.2), (x + 0.35, y + 0.35, 15.4 if y < 20 else 25.6), YE)
    for y in (27.8, 41.0):
        add_box(k, (X, y - 0.3, 20.0), (X + 20, y + 0.3, 21.0), YE)
    for q in (-1.1, 1.1):
        add_box(k, (c + q - 0.35, 27.6, 21.0), (c + q + 0.35, 41.2, 22.3), YE)
    add_box(k, (c - 1.7, 30.2, 22.3), (c + 1.7, 33.4, 23.6), GR)
    for q in (-0.9, 0.9):
        add_cyl(k, (c + q, 31.6, 21.0), (c + q, 31.6, 17.4), 0.07, DK, 6)
    add_box(k, (c - 1.9, 31.3, 16.9), (c + 1.9, 31.9, 17.5), YE)
    lathe(k, (c, 31.6, 12.6), [(1.5, 0), (1.9, 3.7), (2.1, 3.75), (2.1, 4.1)], DK, 24)
    lathe(k, (c, 31.6, 16.5), [(1.75, 0), (1.75, 0.24)], HOT, 24)
    # converter in its ring, tilted, with the hood over it
    m = T(c, 37.4, 8.4) @ R("X", 24)
    lathe(k, (0, 0, 0), [(1.6, -3.9), (2.7, -3.0), (3.0, -1.6), (3.0, 1.5), (1.7, 3.9), (1.7, 4.2)], DK, 28, m)
    lathe(k, (0, 0, 0), [(3.35, -0.7), (3.35, 0.7)], YE, 28, m)
    lathe(k, (0, 0, 0), [(1.45, 4.15), (1.45, 4.3)], HOT, 24, m)
    for q in (-1, 1):
        add_cyl(k, (c + q * 3.2, 37.4, 8.4), (c + q * 5.2, 37.4, 8.4), 0.7, ST, 14)
        add_box(k, (c + q * 5.2 - 0.9, 36.0, 0.2), (c + q * 5.2 + 0.9, 38.8, 9.6), GR)
    add_prism(k, (c - 3.2, 34.8, c + 3.2, 40.6), 14.2, (c - 1.8, 36.4, c + 1.8, 40), 17.2, ST)
    pipe(k, [(c, 38.2, 17.2), (c, 38.2, 25.5)], 1.6, ST, 16)
    # continuous caster: tundish, bent strand, roller table to the rails
    add_box(k, (c - 3.4, 26.2, 10.4), (c + 3.4, 28.6, 11.8), GR)
    add_box(k, (c - 3.1, 26.5, 11.8), (c + 3.1, 28.3, 11.9), HOT)
    for q in (-3.6, 3.6):
        for y in (26, 28.8):
            add_box(k, (c + q - 0.3, y - 0.3, 0.2), (c + q + 0.3, y + 0.3, 10.4), YE)
    pts = [Vector((0, 26.6 - 8.2 * (1 - math.cos(t)), 1.8 + 8.4 * (1 - math.sin(t)))) for t in (math.pi / 2 * j / 10 for j in range(11))]
    pts = [Vector((0, 27.4, 10.4))] + [Vector((0, 27.4 - 8.0 * (1 - math.cos(j * math.pi / 20)), 9.6 - 7.8 * math.sin(j * math.pi / 20))) for j in range(1, 11)] + [Vector((0, 15.0, 1.8))]
    for q in (-1.7, 1.7):
        for a, b in zip(pts, pts[1:]):
            add_beam(k, a + Vector((c + q, 0, 0)), b + Vector((c + q, 0, 0)), 1.9, 0.34, SL)
    for j, p in enumerate(pts[1:-1]):
        add_cyl(k, (c - 3.3, p.y + 0.35, p.z + 0.4), (c + 3.3, p.y + 0.35, p.z + 0.4), 0.2, ST, 8)
    for j in range(5):
        add_cyl(k, (c - 3.2, 19 - j * 0.95, 1.4), (c + 3.2, 19 - j * 0.95, 1.4), 0.22, ST, 8)
    for q in (-3.3, 3.3):
        add_box(k, (c + q - 0.2, 14.8, 0.9), (c + q + 0.2, 20.5, 1.7), YE)
    # blast furnace, a group of its own: arc furnaces stand here instead after that upgrade
    f = G("blast")
    # blast furnace, y 44..58: four columns, hearth, bosh, stack, charging top
    F = Vector((c - 2.6, 50.5, 0))
    lathe(f, F, [(4.3, 0.2), (4.3, 7.0), (4.9, 8.4), (5.2, 11.5), (5.1, 13.0), (3.4, 27.0), (3.0, 28.4), (1.9, 30.2), (1.9, 32.6)], DK, 32)
    for z, rr in ((7.2, 4.75), (13.2, 5.3), (17.6, 4.75), (22.0, 4.2), (26.4, 3.65)):
        lathe(f, F, [(rr, z), (rr, z + 0.5)], ST, 32)
    lathe(f, F, [(6.0, 8.9), (6.35, 9.3), (6.35, 10.3), (6.0, 10.7), (5.6, 10.3), (5.6, 9.3)], GR, 32)          # hot blast ring
    for j in range(14):
        t = 2 * math.pi * j / 14
        d = Vector((math.cos(t), math.sin(t), 0))
        add_cyl(f, F + d * 5.8 + Vector((0, 0, 9.2)), F + d * 4.4 + Vector((0, 0, 7.3)), 0.22, ST, 6)
    for a in (-1, 1):
        for q in (-1, 1):
            p = F + Vector((a * 5.7, q * 5.7, 0))
            add_box(f, (p.x - 0.4, p.y - 0.4, 0.2), (p.x + 0.4, p.y + 0.4, 33.5), YE)
    for z in (12.6, 19.6, 26.6, 33.5):
        x0, x1, y0, y1 = F.x - 6.3, F.x + 6.3, F.y - 6.3, F.y + 6.3
        for lo, hi in (((x0, y0), (x1, y0 + 1.7)), ((x0, y1 - 1.7), (x1, y1)), ((x0, y0), (x0 + 1.7, y1)), ((x1 - 1.7, y0), (x1, y1))):
            add_box(f, (*lo, z - 0.25), (*hi, z), ST)
        for p, q in (((x0, y0), (x1, y0)), ((x1, y0), (x1, y1)), ((x1, y1), (x0, y1)), ((x0, y1), (x0, y0))):
            add_handrail(f, (*p, z), (*q, z), YE, 1.1, 2.1)
    for z0, z1 in ((12.6, 19.6), (19.6, 26.6), (26.6, 33.5)):
        for q in (-5.7, 5.7):
            add_beam(f, F + Vector((-5.7, q, z0)), F + Vector((5.7, q, z1)), 0.28, 0.28, YE)
            add_beam(f, F + Vector((q, 5.7, z0)), F + Vector((q, -5.7, z1)), 0.28, 0.28, YE)
    add_prism(f, (F.x - 1.4, F.y - 1.4, F.x + 1.4, F.y + 1.4), 34.0, (F.x - 2.7, F.y - 2.7, F.x + 2.7, F.y + 2.7), 37.0, GR)
    add_box(f, (F.x - 3.0, F.y - 3.0, 37.0), (F.x + 3.0, F.y + 3.0, 40.4), GW)
    add_box(f, (F.x - 3.3, F.y - 3.3, 40.4), (F.x + 3.3, F.y + 3.3, 40.7), RO)
    # gas uptakes, downcomer, dust catcher
    for a in (-1, 1):
        pipe(f, [F + Vector((a * 1.5, -1.2, 29.2)), F + Vector((a * 2.9, -2.6, 32.5)), F + Vector((a * 2.9, -2.6, 42.5)), F + Vector((2.9, -2.6, 42.5 if a > 0 else 42.5))], 0.75, ST, 12)
    D = Vector((c + 6.9, 46.6, 0))
    pipe(f, [F + Vector((2.9, -2.6, 42.5)), D + Vector((0, 0, 25.5)), D + Vector((0, 0, 21))], 0.95, ST, 14, 5)
    lathe(f, D, [(0.6, 7.2), (2.4, 11.0), (2.4, 19.0), (1.0, 21.6)], GR, 24)
    lathe(f, D, [(2.52, 14.6), (2.52, 15.2)], YE, 24)
    for a in (-1.7, 1.7):
        for q in (-1.7, 1.7):
            add_box(f, (D.x + a - 0.2, D.y + q - 0.2, 0.2), (D.x + a + 0.2, D.y + q + 0.2, 11.5), YE)
    # hot stoves
    for j in range(2):
        S = Vector((c + 6.9, 52.4 + j * 5.2, 0))
        lathe(f, S, [(2.25, 0.2), (2.25, 23.5), (2.45, 23.6), (2.45, 25.0), (2.1, 26.4), (1.3, 27.5), (0.5, 27.9)], WH, 26)
        for z in (6, 12, 18, 23.4):
            lathe(f, S, [(2.36, z), (2.36, z + 0.35)], YE if z == 23.4 else ST, 26)
        pipe(f, [S + Vector((-2.2, 0, 5)), S + Vector((-3.4, 0, 5)), (S.x - 3.4, F.y + 1.5, 9.8)], 0.55, GR, 10)
    # tap channel glowing in front of the hearth
    add_box(f, (F.x - 0.45, 42, 3.2), (F.x + 0.45, 46.6, 3.5), HOT)
    add_box(f, (X + 0.8, 42, 0.2), (X + 13.6, 45.6, 3.2), CO)
    # charging conveyor from the feed gallery at the back to the top
    lattice(f, (F.x, 63.0, 15.0), (F.x, 53.2, 38.2), 1.5, 2.8, YE, 2.4, 0.16)                                # skip hoist: bridge, rails, two skips
    A, B = Vector((F.x, 63.0, 16.6)), Vector((F.x, 53.2, 39.8))
    for q in (-1.1, -0.2, 0.2, 1.1):
        add_beam(f, A + Vector((q, 0, 0)), B + Vector((q, 0, 0)), 0.12, 0.16, ST)
    for q, at in ((-0.65, 0.3), (0.65, 0.78)):
        p, e = A.lerp(B, at) + Vector((q, 0.45, 0.2)), (B - A).normalized()
        add_beam(f, p, p + e * 2.6, 1.0, 1.1, RD)
        add_beam(f, p + e * 2.6, B + Vector((q, 0.45, 0.2)), 0.06, 0.06, DK)
    add_box(f, (F.x - 1.9, 60.0, 13.4), (F.x + 1.9, 63.9, 16.0), GR)
    # duct of the converter to the collecting main
    pipe(r, [(c + 4.2, 38.2, 27.5), (c + 4.2, 38.2, 33.7), (c + 4.2, 41.6, 33.7)], 1.05, ST, 14)


def build_duct(f, x0, x1, r):
    pipe(f, [(x0, 41.6, 33.7), (x1, 41.6, 33.7)], r, ST, 18, 6)


def build_common():
    f = G("furnace")
    w = G("line_wall")
    build_duct(f, 38, 120, 1.4)                                                    # the duct of the exhaust grows on its way to the chimney
    lathe(f, (0, 0, 0), [(1.4, 0), (2.2, 5)], ST, 20, T(120, 41.6, 33.7) @ R("Y", 90))
    pipe(f, [(125, 41.6, 33.7), (204, 41.6, 33.7)], 2.2, ST, 20, 6)                 # from here on: build_bypass or build_filter
    for x in (45, 85, 145, 185):                                                   # yellow rings: this one carries the exhaust
        r = 1.52 if x < 120 else 2.32
        add_cyl(f, (x, 41.6, 33.7), (x + 1.6, 41.6, 33.7), r, YE, 20)
    pipe(f, [(38, 42.9, 29.6), (200, 42.9, 29.6)], 0.55, YE, 10, 8)
    pipe(f, [(38, 44.1, 28.8), (221.8, 44.1, 28.8), (221.8, 48.6, 28.8)], 0.45, WH, 10, 8)                              # oxygen
    pipe(f, [(45, 42.5, 27.4), (219.2, 42.5, 27.4), (219.2, 58.2, 27.4), (225.5, 58.2, 27.4), (225.5, 60.9, 27.4), (225.5, 60.9, 5.4)], 0.4, GR, 10, 8)     # water
    for x in range(40, 201, 20):
        add_box(f, (x - 0.35, 42.4, 0.2), (x + 0.35, 43.0, 31.4), YE)
        add_box(f, (x - 0.4, 39.4, 31.0), (x + 0.4, 45.2, 31.5), YE)
    gallery(f, (30, 61.8, 13.0), (200, 61.8, 13.0), 3.4, 3.0, 9)                                               # feed gallery behind the furnaces
    for x in (40, 200):                                                            # end walls of the halls
        add_box(w, (x - 0.2, 14, 0.2), (x + 0.2, 27, 15.6), WA)
        add_box(w, (x - 0.2, 27, 0.2), (x + 0.2, 42, 26), WA)
        windows_x(w, x, 29, 40, 19.5, 24.0)
        w.faces.new([w.verts.new(p) for p in ((x, 27, 26), (x, 42, 26), (x, 34.5, 29.3))]).material_index = WA


# ---------------------------------------------------------------- silo towers, one behind every bulk module, y 14..28
BULK = [RU] * 4 + [DK] * 4 + [LI] * 2 + [CL] * 2 + [SG] * 4                   # ore, scrap, limestone, coal, slag
CHIMNEY = (209.5, 57.4, 95.0)                                      # axis (before it moves back with the rest), height
TY, TR, T0, T1 = 21.0, 4.3, 9.0, 30.0                              # axis, radius, lower and upper edge of the shell


def build_towers():
    s, f, g = G("tower"), G("tower_frame"), G("tower_top")
    for i, load in enumerate(BULK):
        x = 11.0 + 10 * i
        lathe(s, (x, TY, 0), [(0.7, 4.4), (0.7, 5.0), (TR, T0), (TR, T1), (TR - 0.5, T1 + 0.5)], ST, 32)
        for k in range(1, 7):                                                      # rings of the shell
            z = T0 + (T1 - T0) * k / 7
            lathe(f, (x, TY, 0), [(TR + 0.02, z), (TR + 0.14, z + 0.06), (TR + 0.14, z + 0.26), (TR + 0.02, z + 0.32)], DK, 32)
        for z, h, m in ((T0 - 0.1, 0.9, YE), (T1 - 0.9, 0.9, YE), (T1 - 4.6, 2.2, load)):       # the wide band shows what is inside
            lathe(f, (x, TY, 0), [(TR + 0.03, z), (TR + 0.18, z), (TR + 0.18, z + h), (TR + 0.03, z + h)], m, 32)
        for k in range(8):                                                         # legs
            t = math.pi * (k + 0.5) / 4
            px, py = x + (TR - 0.25) * math.cos(t), TY + (TR - 0.25) * math.sin(t)
            add_box(f, (px - 0.28, py - 0.28, 0.2), (px + 0.28, py + 0.28, T0 + 0.5), YE)
        for k in range(16):                                                        # railing of the roof
            a, b = (Vector((x + (TR - 0.1) * math.cos(math.pi * q / 8), TY + (TR - 0.1) * math.sin(math.pi * q / 8), T1 + 0.45)) for q in (k, k + 1))
            add_handrail(f, a, b, YE, 1.1, 3)
        add_box(f, (x - 1.0, TY - 1.0, 2.9), (x + 1.0, TY + 1.0, 4.5), GR)         # feeder on the belt below
    add_box(f, (5, TY - 1.0, 1.5), (167, TY + 1.0, 2.9), GW)                       # belt that takes everything to the crusher
    for x in range(6, 167, 10):
        add_box(f, (x - 0.25, TY - 0.8, 0.2), (x + 0.25, TY + 0.8, 1.5), YE)
    for q in (26.1, 28.0):                                                         # roller table: slabs from the casters to the store
        add_box(f, (42, q - 0.12, 1.0), (169, q + 0.12, 1.5), YE)
    for x in range(42, 169, 2):
        add_cyl(f, (x + 0.5, 26.1, 1.45), (x + 0.5, 28.0, 1.45), 0.2, ST, 8)
        if x % 10 == 2:
            add_box(f, (x + 0.2, 26.0, 0.2), (x + 0.8, 28.1, 1.0), DK)
    for x in (47, 68, 90, 112, 131, 152):
        add_box(f, (x, 26.4, 1.65), (x + 7, 27.7, 2.1), SL)
    # gallery that fills the towers, with a house over every kind of load
    gallery(g, (4, TY, 32.0), (166, TY, 32.0), 3.4, 3.0, 0)
    for x0, x1 in ((6.6, 15.4), (76.6, 85.4), (156.6, 165.4)):
        add_box(g, (x0, TY - 3.0, T1 + 0.5), (x1, TY + 3.0, 37.4), GW)
        add_box(g, (x0 - 0.3, TY - 3.3, 37.4), (x1 + 0.3, TY + 3.3, 37.8), RO)
        windows_y(g, x0 + 1.2, x1 - 1.2, TY - 3.05, 33.8, 36.2, 1.6)
        for x in (x0, x1):
            windows_x(g, x, TY - 1.9, TY + 1.9, 35.3, 36.7, 1.3)
    # stair shafts in the gaps between the kinds of load
    for x in (46.0, 86.0, 106.0, 126.0):
        y = 15.7
        for a in (-1.15, 1.15):
            for q in (-1.15, 1.15):
                add_box(f, (x + a - 0.12, y + q - 0.12, 0.2), (x + a + 0.12, y + q + 0.12, T1 + 2.2), YE)
        n = 8
        for k in range(n):
            z0, z1 = 0.4 + (T1 + 0.2) * k / n, 0.4 + (T1 + 0.2) * (k + 1) / n
            q = -1.15 if k % 2 else 1.15
            add_beam(f, (x - q, y, z0), (x + q, y, z1), 1.0, 0.16, ST)
            for w in (-1.15, 1.15):
                add_beam(f, (x - q, y + w, z0), (x + q, y + w, z1), 0.12, 0.12, YE)
                add_beam(f, (x - 1.15, y + w, z1), (x + 1.15, y + w, z1), 0.12, 0.12, YE)
            for w in (-1.15, 1.15):
                add_beam(f, (x + w, y - 1.15, z1), (x + w, y + 1.15, z1), 0.12, 0.12, YE)
        deck(f, x - 1.2, y, x + 1.2, TY, T1 + 0.6)


def build_lift():
    """How the raw materials get up: belt from under the station, sloping gallery, transfer tower on a lattice, bridge to the towers."""
    b = G("lift")
    y, z = 44.0, 30.0
    for a, q in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        add_beam(b, (11 + a * 5.0, y + q * 5.0, 0.2), (11 + a * 3.0, y + q * 3.0, z), 0.6, 0.6, YE)
    n = 5
    for k in range(n):
        w0, w1 = 5.0 - 2.0 * k / n, 5.0 - 2.0 * (k + 1) / n
        z0, z1 = z * k / n, z * (k + 1) / n
        c0 = [Vector((11 + a * w0, y + q * w0, max(z0, 0.3))) for a, q in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        c1 = [Vector((11 + a * w1, y + q * w1, z1)) for a, q in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        for j in range(4):
            add_beam(b, c1[j], c1[(j + 1) % 4], 0.34, 0.34, YE)
            add_beam(b, c0[j], c1[(j + 1) % 4], 0.26, 0.26, YE)
            add_beam(b, c0[(j + 1) % 4], c1[j], 0.26, 0.26, YE)
    add_box(b, (7.4, y - 3.6, z), (14.6, y + 3.6, 41), GW)
    add_box(b, (7.1, y - 3.9, 41), (14.9, y + 3.9, 41.4), RO)
    windows_y(b, 8.4, 13.6, y - 3.65, 37.0, 39.6, 1.7)
    windows_x(b, 7.35, y - 2.6, y + 2.6, 37.0, 39.6, 1.7)
    windows_x(b, 14.65, y - 2.6, y + 2.6, 37.0, 39.6, 1.7)
    gallery(b, (11, y - 3.4, 33.6), (11, TY + 2.8, 33.6), 3.0, 2.8, 0)
    gallery(b, (11, 75.5, 4.0), (11, y + 3.4, 32.0), 3.0, 2.8, 2)
    add_box(b, (7.2, 71.5, 0.2), (14.8, 77.6, 7.6), GR)
    add_box(b, (6.9, 71.2, 7.6), (15.1, 77.8, 8.0), ST)
    # from the belt under the towers to the crusher
    gallery(b, (19, TY + 1.2, 3.4), (19, 45.0, 13.0), 2.6, 2.4, 1)
    add_box(b, (17.2, 43.6, 0.2), (22.9, 48.4, 17), GW)
    add_box(b, (16.9, 43.3, 17), (22.9, 48.7, 17.4), RO)


def build_dock():
    """The store of steel reaches to the station behind its last four modules."""
    b, r, k = G("dock"), G("dock_roof"), G("dock_in")
    x0, x1 = 167.4, W - 0.4
    for x in (x0, 183.4, 199.4, 215.4, W - 0.8):
        add_box(b, (x - 0.4, 14.2, 0.2), (x + 0.4, 15.0, 14), YE)
        add_box(b, (x - 0.4, 27.4, 0.2), (x + 0.4, 28.2, 14), YE)
    add_box(b, (x0, 14.2, 11.6), (x1, 14.7, 14), GR)
    windows_y(b, x0 + 1, x1 - 1, 14.15, 12.0, 13.6, 1.9)
    add_box(b, (x0 - 0.2, 14.4, 0.2), (x0 + 0.2, 28, 14), WA)
    add_box(b, (W - 0.7, 14.4, 0.2), (W - 0.3, 28, 14), WA)
    windows_x(b, W - 0.25, 17, 26, 9.5, 12.5)
    gable(r, x0, x1, 14.2, 28.2, 14, 2.8, RO)
    lantern(r, x0 + 4, x1 - 4, 21.2, 16.7)
    for a in range(8):
        for z in range(2 + a % 3):
            add_box(k, (169.5 + a * 7.6, 17.5, 0.3 + z * 0.75), (175.3 + a * 7.6, 21.1, 0.92 + z * 0.75), ST)


# ---------------------------------------------------------------- raw materials, x 0..40
def build_raw():
    b = G("raw")
    # crusher tower
    add_box(b, (22.5, 24, 0.2), (37.5, 43, 4), CO)
    add_box(b, (22.8, 24.3, 4), (37.2, 42.7, 24), WA)
    add_box(b, (22.6, 24.1, 21.6), (37.4, 42.9, 24), GR)
    windows_y(b, 24.2, 35.8, 24.25, 15.5, 20.4, 2.0)
    windows_y(b, 24.2, 35.8, 24.25, 7.5, 10.5, 2.0)
    windows_x(b, 22.75, 26, 41, 15.5, 20.4)
    gable(b, 22.8, 37.2, 24.3, 42.7, 24, 3.4, RO)
    lantern(b, 25, 35, 33.5, 27.2)
    add_box(b, (27, 23.6, 0.2), (33, 24.3, 6.4), HZ)
    add_box(b, (27.6, 23.4, 0.2), (32.4, 24.1, 5.8), DK)
    # electrics and dust filter in front
    add_box(b, (22.5, 15, 0.2), (38, 21.5, 7.5), GR)
    add_box(b, (22.2, 14.7, 7.5), (38.3, 21.8, 7.9), ST)
    for i in range(5):
        add_prism(b, (23.6 + i * 2.9, 16, 25.6 + i * 2.9, 20.4), 7.9, (24.2 + i * 2.9, 17, 25.0 + i * 2.9, 19.4), 9.8, ST)
    pipe(b, [(30, 18.3, 9.8), (30, 18.3, 13), (30, 25, 13)], 0.8, ST, 12)
    gallery(b, (32, 42, 11.5), (32, 60.5, 13.0), 2.8, 2.6, 0)
    add_box(b, (28.6, 59.2, 0.2), (33.8, 63.8, 22), GW)
    add_box(b, (28.3, 58.9, 22), (34.1, 64.0, 22.4), RO)


# ---------------------------------------------------------------- products, oxygen, exhaust cleaning, x 160..192
def build_product():
    b, r, k = G("prod"), G("prod_roof"), G("prod_in")
    # steel store: open front, travelling crane
    for x in (161, 171, 181, 191):
        add_box(b, (x - 0.4, 14.2, 0.2), (x + 0.4, 15.0, 14), YE)
        add_box(b, (x - 0.4, 33.2, 0.2), (x + 0.4, 34.0, 14), YE)
    add_box(b, (160.6, 34, 0.2), (191.6, 34.4, 14), WA)
    add_box(b, (191.3, 14.4, 0.2), (191.7, 34, 14), WA)
    windows_x(b, 191.75, 17, 32, 9.5, 12.5)
    add_box(b, (160.6, 14.2, 11.6), (191.6, 14.7, 14), GR)
    windows_y(b, 162, 190.5, 14.15, 12.0, 13.6, 1.9)
    gable(r, 160.6, 191.6, 14.2, 34.2, 14, 3.6, RO)
    lantern(r, 164, 188, 24.2, 17.5)
    for y in (15.4, 33.0):
        add_box(k, (160.6, y - 0.3, 10.2), (191.4, y + 0.3, 11), YE)
    add_box(k, (175, 15.2, 11), (176, 33.2, 12.2), YE)
    add_box(k, (177.6, 15.2, 11), (178.6, 33.2, 12.2), YE)
    add_box(k, (174.8, 21, 12.2), (178.8, 24, 13.3), GR)
    for a in range(4):                                                             # stacks of slabs
        for q in range(3):
            for z in range(3 + (a + q) % 3):
                x, y = 162.6 + a * 7.2, 16.4 + q * 5.4
                add_box(k, (x, y, 0.3 + z * 0.75), (x + 5.8, y + 3.6, 0.92 + z * 0.75), SL if (z == 2 and a == 0) else ST)
    # oxygen plant: cold box and tanks
    add_box(b, (180.5, 48.5, 0.2), (188.5, 56.5, 35), WH)
    for z in (0.2, 11.8, 23.4, 34.4):
        add_box(b, (180.3, 48.3, z), (188.7, 56.7, z + 0.7), GR)
    for x in (180.4, 188.6):
        for y in (48.4, 56.6):
            add_box(b, (x - 0.3, y - 0.3, 0.2), (x + 0.3, y + 0.3, 35.6), YE)
    deck(b, 180, 48, 189, 57, 35.7)
    number(b, "2", 185.8, 48.3, 28.2, 2.4, GR)
    for q in ((-2.1, 29.2), (0.2, 29.2)):                                          # "O2" as two rings
        pass
    lathe(b, (0, 0, 0), [(1.55, 0), (1.55, 0.12), (1.1, 0.12), (1.1, 0)], GR, 28, T(183.4, 48.32, 29.4) @ R("X", 90))
    for i in range(3):
        lathe(b, (164.4 + i * 5.6, 38.6, 0), [(2.2, 1.0), (2.4, 1.8), (2.4, 14), (1.6, 15.2), (0.4, 15.6)], WH, 24)
        lathe(b, (164.4 + i * 5.6, 38.6, 0), [(2.5, 9.0), (2.5, 10.2)], GR, 24)
    lathe(b, (0, 0, 0), [(1.1, 0), (1.1, 0.14)], WH, 28, T(183.4, 48.32, 29.4) @ R("X", 90))
    pipe(b, [(164.4, 38.6, 15.6), (164.4, 38.6, 17), (178.6, 38.6, 17), (178.6, 38.6, 9.9), (184.5, 38.6, 9.9), (184.5, 48.4, 9.9)], 0.35, YE, 8)
    add_box(b, (180, 36.5, 0.2), (190.5, 45, 7), GR)
    add_box(b, (179.7, 36.2, 7), (190.8, 45.3, 7.4), ST)
    for i in range(3):
        lathe(b, (182 + i * 3.3, 42.4, 7.4), [(1.3, 0), (1.3, 1.3)], DK, 18)
    # water: pumps and a tank at the back, where the pipe of the player comes in
    add_box(b, (182, 58.8, 0.2), (191, 63.0, 5.0), GW)
    add_box(b, (181.7, 58.5, 5.0), (191.3, 63.3, 5.4), RO)
    windows_y(b, 183, 190, 63.0, 2.6, 4.2, 1.7)
    add_box(b, (182, 62.95, 0.2), (191, 63.05, 1.0), GR)
    for q in (184.0, 187.0):
        lathe(b, (q, 60.9, 5.4), [(0.9, 0), (0.9, 1.1), (0.4, 1.5)], GR, 16)
    add_cyl(b, (WATER - EAST, 63.0, 1.0), (WATER - EAST, 64.0, 1.0), 0.55, GR, 14)
    add_cyl(b, (WATER - EAST, 63.0, 1.0), (WATER - EAST, 63.25, 1.0), 0.85, ST, 14)
    # control tower: the automation option
    add_box(b, (163.5, 43.4, 0.2), (169.5, 47.6, 14), CO)


WATER = 229.0                                                      # the port for water: tile 114 of the last row


def build_chimney():
    """The way out of the whole exhaust: one chimney of 95 m, the highest thing on the site."""
    c = G("chimney")
    x, y, h = CHIMNEY
    r = lambda z: 5.0 - 1.7 * (z / h) ** 0.7
    lathe(c, (x, y, 0), [(6.0, 0.2), (6.0, 2.6), (5.3, 3.2)], CO, 40)
    lathe(c, (x, y, 0), [(r(z), z) for z in (2.6, 10, 20, 30, 40, 50, 60, h - 25)], CO, 40)
    for i in range(5):                                                             # day marking
        z = h - 25 + 5 * i
        lathe(c, (x, y, 0), [(r(z), z), (r(z + 5), z + 5)], WH if i % 2 else RD, 40, None, False)      # no lids: the top is open
    lathe(c, (x, y, 0), [(r(h) + 0.05, h - 1.2), (r(h) + 0.35, h - 1.0), (r(h) + 0.35, h), (r(h) - 0.5, h), (r(h) - 0.5, h - 1.5)], DK, 40, None, False)
    lathe(c, (x, y, 0), [(0.0, h - 16.3), (r(h) - 0.3, h - 16.3), (r(h) - 0.3, h - 1.4), (r(h) - 0.51, h - 1.4), (r(h) - 0.6, h - 16), (0.0, h - 16)], BK, 40, None, False)        # the bore, black with soot; a closed shell, or its faces get turned outwards
    lathe(c, (x, y, 29.6), [(r(33) + 0.1, 0), (r(33) + 0.7, 0.6), (r(33) + 0.7, 7.4), (r(33) + 0.1, 8)], YE, 40)       # collar where the duct comes in
    for z in (h - 27, h - 52):                                                     # platforms with lamps
        q = r(z)
        lathe(c, (x, y, z), [(q - 0.1, 0), (q + 1.3, 0), (q + 1.3, 0.25), (q - 0.1, 0.25)], ST, 32)
        for k in range(16):
            a, b = (Vector((x + (q + 1.2) * math.cos(math.pi * j / 8), y + (q + 1.2) * math.sin(math.pi * j / 8), z + 0.25)) for j in (k, k + 1))
            add_handrail(c, a, b, YE, 1.1, 3)
        for k in range(4):
            t = math.pi * (k + 0.5) / 2
            add_box(c, (x + (q + 0.9) * math.cos(t) - 0.25, y + (q + 0.9) * math.sin(t) - 0.25, z + 0.3), (x + (q + 0.9) * math.cos(t) + 0.25, y + (q + 0.9) * math.sin(t) + 0.25, z + 0.9), HOT)
    z = 3.0
    while z < h - 3:                                                               # ladder in its cage, on the side of the rails
        q, e = y - r(z) - 0.35, min(z + 6, h - 2)
        q1 = y - r(e) - 0.35
        for a in (-0.45, 0.45):
            add_beam(c, (x + a, q, z), (x + a, q1, e), 0.12, 0.12, YE)
        for j in range(3):
            w = z + (e - z) * j / 3
            v = y - r(w) - 0.35
            add_box(c, (x - 0.6, v - 0.75, w), (x + 0.6, v - 0.65, w + 0.12), YE)
            for a in (-0.6, 0.5):
                add_box(c, (x + a, v - 0.7, w), (x + a + 0.1, v + 0.3, w + 0.12), YE)
        z = e if e < h - 2 else h
    for z in range(8, int(h) - 26, 6):
        lathe(c, (x, y, 0), [(r(z) + 0.02, z), (r(z) + 0.12, z + 0.1), (r(z + 0.5) + 0.02, z + 0.5)], ST, 40)


# ---------------------------------------------------------------- exhaust cleaning: an upgrade of the mill; places as they are in the end
FILTER = "filter" in sys.argv or "yard" in sys.argv                                      # pictures show one of the two, the export has both
SCRUB = (214.6, 62.7)
SULFUR = 219.0                                                     # the port for sulfur: tile 109 of the last row


def build_bypass():
    """Without the upgrade: straight into the chimney, and the foundation of the scrubber stays empty."""
    b = G("bypass")
    pipe(b, [(204, 55.6, 33.7), (209.5, 55.6, 33.7), (209.5, 67.5, 33.7)], 2.2, ST, 20, 6)
    lathe(b, (*SCRUB, 0), [(4.3, 0.2), (4.3, 1.0), (0.0, 1.0)], CO, 32)
    for k in range(12):
        t = math.pi * k / 6
        add_cyl(b, (SCRUB[0] + 3.7 * math.cos(t), SCRUB[1] + 3.7 * math.sin(t), 1.0), (SCRUB[0] + 3.7 * math.cos(t), SCRUB[1] + 3.7 * math.sin(t), 1.5), 0.1, ST, 6)


def build_filter():
    """Bag filter over the compressors takes the dust, the scrubber the sulfur; the clean gas goes into the same chimney."""
    f = G("filter")
    x, y = SCRUB
    pipe(f, [(204, 55.6, 33.7), (225.5, 55.6, 33.7), (225.5, 55.6, 27.6)], 2.2, ST, 20, 6)
    add_cyl(f, (206.5, 55.6, 33.7), (208.1, 55.6, 33.7), 2.32, YE, 20)
    add_box(f, (211.2, 55.3, 0.2), (211.8, 55.9, 31.6), YE)
    # bag filter: legs, hoppers, body with ribs, plenum
    x0, y0, x1, y1 = 219.4, 49.9, 231.2, 59.7
    for a in (x0, x1):
        for q in (y0, y1):
            add_box(f, (a - 0.3, q - 0.3, 0.2), (a + 0.3, q + 0.3, 15.4), YE)
        add_box(f, (a - 0.25, y0, 11.0), (a + 0.25, y1, 11.6), YE)
        add_beam(f, (a, y0, 1.0), (a, y1, 11.0), 0.3, 0.3, YE)
    for q in (y0, y1):
        add_box(f, (x0, q - 0.25, 11.0), (x1, q + 0.25, 11.6), YE)
    dx, dy = (x1 - x0) / 3, (y1 - y0) / 2
    for i in range(3):
        for k in range(2):
            a, q = x0 + dx * i, y0 + dy * k
            add_prism(f, (a + dx / 2 - 0.4, q + dy / 2 - 0.4, a + dx / 2 + 0.4, q + dy / 2 + 0.4), 11.9, (a + 0.1, q + 0.1, a + dx - 0.1, q + dy - 0.1), 15.5, ST)
    for k in range(2):
        add_cyl(f, (x0 + 0.8, y0 + dy * (k + 0.5), 11.7), (x1 - 0.8, y0 + dy * (k + 0.5), 11.7), 0.42, DK, 12)
    add_box(f, (x0 - 0.2, y0 - 0.2, 15.4), (x1 + 0.2, y1 + 0.2, 23.6), GW)
    add_box(f, (x0 - 0.35, y0 - 0.35, 15.3), (x1 + 0.35, y1 + 0.35, 15.8), YE)
    for i in range(7):
        a = x0 + (x1 - x0) * i / 6
        for q in (y0 - 0.3, y1 + 0.3):
            add_box(f, (a - 0.12, q - 0.12, 15.8), (a + 0.12, q + 0.12, 23.6), YE)
    for i in range(6):
        q = y0 + (y1 - y0) * i / 5
        for a in (x0 - 0.3, x1 + 0.3):
            add_box(f, (a - 0.12, q - 0.12, 15.8), (a + 0.12, q + 0.12, 23.6), YE)
    add_box(f, (x0 - 0.4, y0 - 0.4, 23.6), (x1 + 0.4, y1 + 0.4, 25.8), ST)
    deck(f, x0 - 0.8, y0 - 0.8, x1 + 0.7, y1 + 0.8, 26.0)
    add_prism(f, (222.0, 52.3, 229.0, 58.9), 26.0, (223.6, 53.7, 227.4, 57.5), 28.2, ST)
    for i in range(5):                                                             # pulse valves of the bags
        add_cyl(f, (x0 + 0.6 + i * 0.55, y0 + 0.5, 26.6), (x0 + 0.6 + i * 0.55, y1 - 0.5, 26.6), 0.16, YE, 8)
    # from the filter into the scrubber, gas rises against the spray, out at the top into the chimney
    pipe(f, [(220.6, 56.4, 19.6), (x, y, 19.6)], 1.7, ST, 20)
    lathe(f, (x, y, 0), [(4.3, 0.2), (4.3, 1.0), (3.9, 1.0)], CO, 32)
    lathe(f, (x, y, 0), [(4.0, 1.0), (4.0, 10), (4.0, 19), (4.0, 28), (4.0, 37), (3.0, 39.4), (0.9, 40.2), (0.9, 41.4), (0, 41.4)], GR, 36)
    for z in (1.0, 9.0, 17.0, 29.4, 36.6):
        lathe(f, (x, y, 0), [(4.0, z), (4.14, z), (4.14, z + 0.5), (4.0, z + 0.5)], YE, 36)
    pipe(f, [(x, y, 33.7), (209.5, 71.4, 33.7)], 2.2, ST, 20)
    for i, z in enumerate((22.0, 24.2, 26.4)):                                     # three levels of spray, each with its own pump
        lathe(f, (x, y, 0), [(4.0, z), (4.45, z), (4.45, z + 0.45), (4.0, z + 0.45)], ST, 36)
        a = 211.8 + i * 1.6
        add_box(f, (a - 0.55, 56.5, 0.2), (a + 0.55, 57.7, 0.7), CO)
        add_cyl(f, (a, 56.5, 1.25), (a, 57.7, 1.25), 0.5, GR, 14)
        pipe(f, [(a, 57.7, 1.25), (a, 58.05, 1.25), (a, 58.05, z + 0.2), (a, 59.4, z + 0.2)], 0.22, ST, 10)
    lathe(f, (x, y, 28.6), [(4.0, 0), (5.2, 0), (5.2, 0.2), (4.0, 0.2)], ST, 32)
    for k in range(16):
        a, b = (Vector((x + 5.1 * math.cos(math.pi * j / 8), y + 5.1 * math.sin(math.pi * j / 8), 28.8)) for j in (k, k + 1))
        add_handrail(f, a, b, YE, 1.1, 3)
    # limestone slurry on one side, sulfur on the other
    lathe(f, (206.6, 63.8, 0), [(1.5, 0.2), (1.5, 5.6), (0.0, 5.9)], ST, 24)
    lathe(f, (206.6, 63.8, 0), [(1.6, 4.4), (1.6, 5.0)], YE, 24)
    add_box(f, (206.2, 63.4, 5.8), (207.0, 64.2, 6.9), DK)
    pipe(f, [(207.9, 63.8, 4.0), (211.0, 63.8, 4.0)], 0.25, GR, 10)
    lathe(f, (SULFUR, 73.8, 0), [(0.5, 2.2), (2.1, 5.2), (2.1, 12.6), (1.2, 13.8), (0.0, 14.0)], ST, 28)
    for z in (5.2, 11.9):
        lathe(f, (SULFUR, 73.8, 0), [(2.2, z), (2.2, z + 0.6)], YE, 28)
    for a in (-1.6, 1.6):
        for q in (-1.6, 1.6):
            add_box(f, (SULFUR + a - 0.18, 73.8 + q - 0.18, 0.2), (SULFUR + a + 0.18, 73.8 + q + 0.18, 6.4), YE)
    pipe(f, [(218.4, 64.0, 11.0), (219.7, 64.0, 11.0), (219.7, 70.4, 11.0), (219.7, 70.4, 15.2), (219.0, 73.8, 15.2), (219.0, 73.8, 13.8)], 0.3, YE, 10)
    add_box(f, (SULFUR - 0.75, 72.8, 0.7), (SULFUR + 0.75, 78.0, 1.0), DK)          # belt to the port
    for a in (-0.85, 0.7):
        add_box(f, (SULFUR + a, 72.8, 0.5), (SULFUR + a + 0.15, 78.0, 1.35), YE)


def build_control():
    """Glass control room on the roof between the lines and the store; belongs to the automation option."""
    c = G("control")
    add_box(c, (161.0, 29.0, 14), (168.6, 36.0, 19.4), GW)
    add_box(c, (160.6, 27.4, 19.4), (172.6, 37.4, 20.0), YE)
    add_box(c, (161.2, 28.0, 20.0), (172.0, 36.8, 23.2), BK)
    windows_y(c, 161.2, 172.0, 27.95, 20.4, 22.9, 1.35)
    windows_x(c, 172.05, 28, 36.8, 20.4, 22.9, 1.45)
    windows_x(c, 161.15, 28, 36.8, 20.4, 22.9, 1.45)
    add_box(c, (160.4, 27.2, 23.2), (172.8, 37.6, 23.7), GR)
    lathe(c, (169.5, 34.6, 23.7), [(0.25, 0), (0.25, 1.4)], ST, 10)
    lathe(c, (0, 0, 0), [(0.2, 0), (1.3, 0.35), (1.7, 0.8)], WH, 20, T(169.5, 34.6, 25.1) @ R("Y", 40))
    add_cyl(c, (163, 35.4, 23.7), (163, 35.4, 31), 0.09, ST, 6)


# ---------------------------------------------------------------- systems a player can add; the yard at the back, y 78..102, places as they are in the end
CRUSH, POWER, HEAT, ELECTRODE, COOL, SERVER = 32.0, 72.0, 118.0, 160.0, 191.0, 210.0        # middle of each along x
GRAPHITE = 173.0                                                   # its port
LOTS = ((20.0, 50.4), (52.0, 92.0), (97.0, 137.0), (145.0, 177.6), (180.2, 201.8), (203.8, 217.0))


def build_arc(i):
    """Electric arc furnace instead of the blast furnace: vessel, roof with three electrodes on a mast, transformer house, scrap and ore chute."""
    a = G("arc")
    X = 40 + 20 * i
    x, y = X + 8.4, 50.5
    add_box(a, (x - 6.4, 44.2, 0.2), (x + 6.4, 57.2, 5.0), CO)                      # working platform
    for s, e in (((x - 6.4, 44.2), (x + 6.4, 44.2)), ((x + 6.4, 44.2), (x + 6.4, 57.2)), ((x - 6.4, 57.2), (x - 6.4, 44.2))):
        add_handrail(a, (*s, 5.0), (*e, 5.0), YE, 1.1, 2.1)
    lathe(a, (x, y, 0), [(3.4, 5.0), (4.5, 6.6), (4.6, 10.2), (4.8, 10.4), (4.8, 11.0), (4.3, 11.2), (3.2, 12.4), (1.9, 12.9), (1.9, 13.2)], DK, 32)
    lathe(a, (x, y, 0), [(4.68, 7.6), (4.68, 8.5)], YE, 32)
    lathe(a, (x, y, 0), [(4.86, 10.35), (4.86, 10.6)], HOT, 32)                    # the gap under the roof glows
    add_prism(a, (x - 1.2, 43.2, x + 1.2, 46.8), 6.3, (x - 1.2, 43.2, x + 1.2, 46.8), 7.0, DK)
    add_box(a, (x - 0.5, 42.0, 7.0), (x + 0.5, 46.8, 7.15), HOT)                   # tap
    m = (x + 5.4, y + 3.2)                                                         # mast of the electrodes
    add_box(a, (m[0] - 0.7, m[1] - 0.7, 5.0), (m[0] + 0.7, m[1] + 0.7, 22.5), YE)
    for k in range(3):
        t = 2 * math.pi * k / 3 + 0.4
        q = Vector((x + 1.1 * math.cos(t), y + 1.1 * math.sin(t), 0))
        z = 19.2 + 0.7 * k
        add_cyl(a, q + Vector((0, 0, 11.8)), q + Vector((0, 0, z + 2.4)), 0.36, BK, 14)
        add_beam(a, Vector((m[0], m[1], z)), q + Vector((0, 0, z)), 0.45, 0.6, ST)
        add_cyl(a, q + Vector((0, 0, z - 0.5)), q + Vector((0, 0, z + 0.5)), 0.62, GR, 14)
        pipe(a, [(m[0] + 0.3, m[1] + 0.9, z), (m[0] + 0.3, 57.4, z - 2.4), (x + 1 + k, 58.0, 12.2)], 0.16, BK, 8)
    # transformer house behind it, its radiators to the side
    add_box(a, (x - 3.6, 57.2, 0.2), (x + 7.0, 60.6, 13.0), GW)
    add_box(a, (x - 3.9, 56.9, 13.0), (x + 7.3, 60.9, 13.4), RO)
    add_box(a, (x - 2.6, 57.1, 1.0), (x + 1.0, 57.25, 4.8), HZ)
    # fourth hole: water-cooled elbow, duct into the collecting main
    pipe(a, [(x - 2.4, y - 0.6, 12.0), (x - 2.4, y - 0.6, 15.6), (x - 5.2, y - 0.6, 15.6), (x - 5.2, 44.0, 24.0), (x - 5.2, 41.6, 32.6)], 0.95, ST, 14, 4)
    lathe(a, (x - 5.2, y - 0.6, 0), [(1.1, 14.4), (1.1, 15.2)], YE, 16)
    # chute from the feed gallery
    add_prism(a, (x - 5.6, 59.0, x - 3.0, 61.4), 11.6, (x - 6.0, 58.4, x - 2.6, 61.8), 14.2, GR)
    add_beam(a, (x - 4.3, 60.0, 12.0), (x - 2.0, 53.0, 12.8), 1.5, 1.2, GR)
    # four columns and a crane girder over the vessel
    for q in (-6.2, 9.2):
        for w in (45.0, 57.0):
            add_box(a, (x + q - 0.35, w - 0.35, 0.2), (x + q + 0.35, w + 0.35, 25.6), YE)
        add_box(a, (x + q - 0.4, 44.0, 24.6), (x + q + 0.4, 58.0, 25.6), YE)
    for w in (49.4, 51.6):
        add_box(a, (x - 6.4, w - 0.35, 25.6), (x + 9.4, w + 0.35, 26.8), YE)
    add_box(a, (x - 1.7, 48.9, 26.8), (x + 1.7, 52.1, 28.0), GR)


def build_power():
    """Substation of the arc furnaces."""
    p = G("opt_power")
    x0 = POWER - 20
    add_box(p, (x0, 81.0, 0.2), (x0 + 40, 100.0, 0.45), GV)
    for i in range(4):
        x = x0 + 5 + i * 10
        add_box(p, (x - 2.2, 84.0, 0.45), (x + 2.2, 90.0, 5.0), GR)
        add_box(p, (x - 2.5, 83.7, 5.0), (x + 2.5, 90.3, 5.4), ST)
        for s in (-1, 1):
            for k in range(7):
                add_box(p, (x + s * 2.4 - 0.0, 84.4 + k * 0.8, 1.2), (x + s * 3.6, 84.7 + k * 0.8, 4.6), ST) if s > 0 else add_box(p, (x - 3.6, 84.4 + k * 0.8, 1.2), (x - 2.4, 84.7 + k * 0.8, 4.6), ST)
        add_cyl(p, (x - 1.6, 91.0, 6.4), (x + 1.6, 91.0, 6.4), 0.7, WH, 16)
        for k in (-1.4, 0, 1.4):
            lathe(p, (x + k, 86.0, 5.4), [(0.3, 0), (0.42, 0.4), (0.3, 0.8), (0.42, 1.2), (0.3, 1.6), (0.12, 2.6)], RD, 12)
            pipe(p, [(x + k, 86.0, 8.0), (x + k, 95.0, 11.6)], 0.06, DK, 6)
        add_box(p, (x + 4.6, 82.6, 0.45), (x + 5.0, 91.4, 6.6), CO) if i < 3 else None
    for y in (95.0,):                                                              # gantry
        for i in range(5):
            x = x0 + i * 10
            lattice(p, (x, y - 0.01, 0.4), (x + 0.01, y, 0.41), 12.4, 0.9, ST, 3.0, 0.1)
            add_box(p, (x - 0.35, y - 0.35, 0.4), (x + 0.35, y + 0.35, 12.8), ST)
        lattice(p, (x0, y, 11.8), (x0 + 40, y, 11.8), 1.0, 0.9, ST, 2.0, 0.09)
    add_box(p, (x0 + 30, 96.0, 0.2), (x0 + 39, 99.6, 4.6), GW)
    add_box(p, (x0 + 29.7, 95.7, 4.6), (x0 + 39.3, 99.9, 5.0), RO)
    for k in range(3):                                                             # bus bars under the feed gallery to the furnaces
        pipe(p, [(x0 + 2 + k * 0.8, 84.0, 7.4), (x0 + 2 + k * 0.8, 79.4 - k * 0.6, 7.4), (x0 + 2 + k * 0.8, 79.4 - k * 0.6, 9.6)], 0.16, YE, 8)
        pipe(p, [(41, 79.4 - k * 0.6, 9.6), (199, 79.4 - k * 0.6, 9.6)], 0.16, YE, 8)


def build_crush():
    """Crushers for the ore: hopper, crusher house, screen, a silo and a belt back to the towers."""
    c = G("opt_crush")
    x = CRUSH
    add_box(c, (x - 8, 84, 0.2), (x + 8, 98, 5.0), CO)
    add_box(c, (x - 7.6, 84.4, 5.0), (x + 7.6, 97.6, 16.0), GW)
    windows_y(c, x - 6.4, x + 6.4, 97.65, 11.6, 14.2, 2.0)
    gable(c, x - 7.6, x + 7.6, 84.4, 97.6, 16.0, 2.8, RO)
    add_box(c, (x - 2.6, 97.5, 0.2), (x + 2.6, 98.2, 4.4), HZ)
    add_box(c, (x - 2.1, 97.9, 0.2), (x + 2.1, 98.4, 3.9), DK)
    gallery(c, (x + 16, 80.6, 8.4), (x + 6.0, 88.0, 13.0), 2.6, 2.4, 0)
    add_box(c, (x + 14.0, 78.6, 0.2), (x + 18.4, 82.8, 11.6), GR)
    lathe(c, (x + 13.6, 92.6, 0), [(0.6, 2.4), (3.0, 5.6), (3.0, 15.0), (2.4, 16.0)], ST, 28)          # crushed ore waits here
    for z in (5.6, 13.6):
        lathe(c, (x + 13.6, 92.6, 0), [(3.12, z), (3.12, z + 0.8)], YE, 28)
    lathe(c, (x + 13.6, 92.6, 0), [(3.1, 10.4), (3.1, 12.4)], RU, 28)
    for a in (-2.2, 2.2):
        for q in (-2.2, 2.2):
            add_box(c, (x + 13.6 + a - 0.25, 92.6 + q - 0.25, 0.2), (x + 13.6 + a + 0.25, 92.6 + q + 0.25, 7.0), YE)
    gallery(c, (x + 7.0, 94.0, 9.0), (x + 13.2, 92.8, 16.4), 2.0, 2.0, 0)


def build_heat():
    """Waste-heat boiler on the gas and a low-pressure turbine with its generator."""
    h = G("opt_heat")
    x = HEAT
    # boiler: casing on legs, drum on top, duct of hot gas from the main over the roofs and back
    bx = x - 14
    for a in (-4.4, 4.4):
        for q in (82.0, 90.0, 98.0):
            add_box(h, (bx + a - 0.35, q - 0.35, 0.2), (bx + a + 0.35, q + 0.35, 24.0), YE)
        for z in (8.0, 16.0, 23.6):
            add_box(h, (bx + a - 0.25, 82.0, z), (bx + a + 0.25, 98.0, z + 0.5), YE)
        add_beam(h, (bx + a, 82.0, 0.5), (bx + a, 90.0, 8.0), 0.3, 0.3, YE)
        add_beam(h, (bx + a, 98.0, 0.5), (bx + a, 90.0, 8.0), 0.3, 0.3, YE)
    add_prism(h, (bx - 0.8, 89.2, bx + 0.8, 90.8), 3.0, (bx - 3.8, 83.0, bx + 3.8, 97.0), 8.4, ST)
    add_box(h, (bx - 3.8, 83.0, 8.4), (bx + 3.8, 97.0, 21.4), ST)
    for k in range(8):
        q = 83.0 + k * 2.0
        add_box(h, (bx - 4.0, q - 0.15, 8.4), (bx + 4.0, q + 0.15, 21.6), GR)
    add_cyl(h, (bx, 82.6, 25.6), (bx, 97.4, 25.6), 1.4, WH, 24)
    for q in (84.6, 90.0, 95.4):
        add_cyl(h, (bx, q - 0.3, 25.6), (bx, q + 0.3, 25.6), 1.5, YE, 24)
    deck(h, bx - 4.8, 81.6, bx + 4.8, 98.4, 24.2)
    pipe(h, [(bx - 2.2, 55.6, 33.7), (bx - 2.2, 55.6, 45.0), (bx - 2.2, 86.0, 45.0), (bx - 2.2, 86.0, 21.4)], 1.5, ST, 18, 7)
    pipe(h, [(bx + 2.2, 94.0, 21.4), (bx + 2.2, 94.0, 41.0), (bx + 2.2, 55.6, 41.0), (bx + 2.2, 55.6, 33.7)], 1.3, ST, 18, 7)
    for q in (78.8,):
        for s in (-3.6, 3.6):
            add_box(h, (bx + s - 0.35, q - 0.35, 0.2), (bx + s + 0.35, q + 0.35, 43.0), YE)
        add_box(h, (bx - 4.0, q - 0.4, 38.6), (bx + 4.0, q + 0.4, 39.4), YE)
        add_box(h, (bx - 4.0, q - 0.4, 42.6), (bx + 4.0, q + 0.4, 43.4), YE)
    # turbine hall
    x0, x1 = x - 6.5, x + 17.5
    add_box(h, (x0, 83.0, 0.2), (x1, 98.0, 2.4), CO)
    add_box(h, (x0 + 0.2, 83.2, 2.4), (x1 - 0.2, 97.8, 12.0), WA)
    add_box(h, (x0, 83.0, 10.6), (x1, 98.0, 12.0), GR)
    windows_y(h, x0 + 1.6, x1 - 1.6, 97.9, 4.6, 9.4, 2.0)
    windows_x(h, x1 - 0.1, 85.0, 96.0, 4.6, 9.4)
    gable(h, x0 + 0.2, x1 - 0.2, 83.2, 97.8, 12.0, 3.0, RO)
    lantern(h, x0 + 3, x1 - 3, 90.5, 14.8)
    pipe(h, [(bx + 0.4, 97.4, 25.6), (bx + 0.4, 100.0, 25.6), (bx + 0.4, 100.0, 8.4), (x0 + 5, 100.0, 8.4), (x0 + 5, 97.8, 8.4)], 0.5, WH, 12, 5)


def build_electrode():
    """Electrodes out of carbon dioxide: two synthesis columns, press and baking hall, finished rods at the port."""
    e = G("opt_electrode")
    x = ELECTRODE
    x0, x1 = x - 8.0, x + 17.0
    add_box(e, (x0, 82.0, 0.2), (x1 - 3.0, 94.0, 2.0), CO)
    add_box(e, (x0 + 0.2, 82.2, 2.0), (x1 - 3.2, 93.8, 11.0), WA)
    add_box(e, (x0, 82.0, 9.8), (x1 - 3.0, 94.0, 11.0), GR)
    windows_y(e, x0 + 1.4, x1 - 5.0, 93.9, 5.0, 8.8, 2.0)
    gable(e, x0 + 0.2, x1 - 3.2, 82.2, 93.8, 11.0, 2.6, RO)
    for k in range(4):                                                             # vents of the baking furnaces
        lathe(e, (x0 + 4 + k * 4.2, 88.0, 13.0), [(0.7, 0), (0.7, 2.6), (1.0, 2.7), (1.0, 3.1)], ST, 16)
    for k in range(2):                                                             # columns
        c = (x0 - 4.0, 84.6 + k * 7.0)
        lathe(e, (*c, 0), [(2.0, 0.2), (2.0, 1.4), (1.7, 1.6), (1.7, 24.0), (1.0, 25.4), (0.5, 25.6), (0.5, 27.0)], WH, 24)
        for z in (6.0, 12.0, 18.0):
            lathe(e, (*c, 0), [(1.7, z), (2.7, z), (2.7, z + 0.2), (1.7, z + 0.2)], ST, 24)
            for j in range(10):
                p, q = (Vector((c[0] + 2.6 * math.cos(math.pi * n / 5), c[1] + 2.6 * math.sin(math.pi * n / 5), z + 0.2)) for n in (j, j + 1))
                add_handrail(e, p, q, YE, 1.1, 3)
        lathe(e, (*c, 0), [(1.8, 22.6), (1.8, 23.4)], GR, 24)
        pipe(e, [(c[0], c[1], 26.6), (c[0] + 5.6, c[1], 26.6), (c[0] + 5.6, c[1], 12.0)], 0.4, YE, 10)
    pipe(e, [(214.6, 66.7, 31.0), (214.6, 79.2, 31.0), (x0 - 4.0, 79.2, 31.0), (x0 - 4.0, 79.2, 3.0), (x0 - 4.0, 83.0, 3.0)], 0.7, YE, 12, 8)         # carbon dioxide from the scrubber
    for q in (178.0, 200.5):
        add_box(e, (q - 0.3, 78.9, 0.2), (q + 0.3, 79.5, 30.4), YE)
    for a in range(3):                                                             # rods in racks
        for z in range(3):
            for k in range(3):
                add_cyl(e, (x0 + 1 + a * 5.6, 96.2 + k * 0.95, 0.9 + z * 0.9), (x0 + 5.6 + a * 5.6, 96.2 + k * 0.95, 0.9 + z * 0.9), 0.4, BK, 12)
        for q in (1.8, 4.6):
            add_box(e, (x0 + a * 5.6 + q, 95.4, 0.2), (x0 + a * 5.6 + q + 0.25, 98.9, 3.6), YE)
    add_box(e, (GRAPHITE - 1.0, 92.0, 0.7), (GRAPHITE + 1.0, 102.0, 1.0), DK)      # belt to the port
    for a in (-1.1, 0.95):
        add_box(e, (GRAPHITE + a, 92.0, 0.5), (GRAPHITE + a + 0.15, 102.0, 1.35), YE)


def build_cooling():
    """Cooling tower with natural draught: shell on slanted columns over a basin, hot water up, cold water back to the pump house."""
    c = G("opt_cool")
    x, y = COOL, 90.2
    lathe(c, (x, y, 0), [(10.4, 0.2), (10.4, 1.4), (10.0, 1.4), (10.0, 0.9), (0.0, 0.9)], CO, 48)
    r = lambda z: 6.1 * math.sqrt(1 + ((z - 24.0) / 16.5) ** 2)
    n = 24
    for k in range(n):
        for s in (-1, 1):
            t0, t1 = 2 * math.pi * k / n, 2 * math.pi * (k + 0.5 * s) / n
            add_beam(c, (x + 9.8 * math.cos(t0), y + 9.8 * math.sin(t0), 0.9), (x + r(4.6) * math.cos(t1), y + r(4.6) * math.sin(t1), 4.6), 0.34, 0.34, CO)
    zs = [4.4, 8, 12, 16, 20, 24, 28, 31, 34]
    lathe(c, (x, y, 0), [(r(z), z) for z in zs] + [(r(34) - 0.4, 34)] + [(r(z) - 0.4, z) for z in reversed(zs)], CO, 48, None, False)
    lathe(c, (x, y, 0), [(r(33.0) + 0.1, 32.6), (r(33.6) + 0.35, 33.0), (r(34) + 0.35, 34.05), (r(34) - 0.5, 34.05), (r(33.0) - 0.45, 32.8)], YE, 48, None, False)
    lathe(c, (x, y, 0), [(r(7.0) - 0.45, 6.6), (0.0, 6.7)], DK, 40)                 # fill
    for z in (13.0, 25.0):
        lathe(c, (x, y, 0), [(r(z) + 0.02, z), (r(z) + 0.14, z + 0.1), (r(z + 0.5) + 0.02, z + 0.5)], ST, 48, None, False)
    pipe(c, [(x + 9.0, y - 7.6, 1.2), (x + 11.6, y - 7.6, 1.2), (x + 11.6, 78.7, 1.2), (x + 11.6, 78.7, 2.6), (222.0, 78.7, 2.6), (222.0, 77.0, 2.6)], 0.5, GR, 12, 6)     # over the belt with sulfur
    pipe(c, [(223.4, 77.0, 3.9), (223.4, 79.9, 3.9), (x + 12.8, 79.9, 3.9), (x + 12.8, y - 3.0, 3.9), (x + 6.4, y - 3.0, 5.6)], 0.5, RD, 12, 6)
    for q in (205.0, 211.0, 216.6, 221.0):
        add_box(c, (q - 0.2, 78.4, 0.2), (q + 0.2, 80.3, 2.1), ST)
        add_box(c, (q - 0.2, 79.4, 2.1), (q + 0.2, 80.4, 3.4), ST)


def build_server():
    """Automation: a block with server racks behind glass, coolers and an aerial on its roof."""
    s = G("opt_server")
    x0, x1, y0, y1 = SERVER - 5.6, SERVER + 6.4, 83.0, 100.0
    add_box(s, (x0, y0, 0.2), (x1, y1, 1.0), CO)
    add_box(s, (x0 + 0.2, y0 + 0.2, 1.0), (x1 - 0.2, y1 - 0.2, 11.0), GW)
    add_box(s, (x0, y0, 5.6), (x1, y1, 6.2), YE)
    windows_y(s, x0 + 1.0, x1 - 1.0, y1 - 0.15, 1.8, 4.9, 1.5)
    windows_y(s, x0 + 1.0, x1 - 1.0, y1 - 0.15, 7.0, 10.1, 1.5)
    windows_x(s, x0 + 0.15, y0 + 1.5, y1 - 1.5, 7.0, 10.1, 1.5)
    add_box(s, (x0 - 0.3, y0 - 0.3, 11.0), (x1 + 0.3, y1 + 0.3, 11.5), GR)
    for k in range(3):                                                             # coolers with fans
        q = y0 + 2.0 + k * 4.6
        add_box(s, (x0 + 1.2, q, 11.9), (x0 + 7.0, q + 3.4, 13.9), WH)
        for a in (2.7, 5.5):
            lathe(s, (x0 + a, q + 1.7, 13.9), [(1.15, 0), (1.15, 0.5)], DK, 20)
    lattice(s, (x1 - 2.4, y1 - 2.4, 11.5), (x1 - 2.39, y1 - 2.4, 11.51), 11.0, 0.9, YE, 3.0, 0.1)
    add_box(s, (x1 - 2.7, y1 - 2.7, 11.5), (x1 - 2.1, y1 - 2.1, 24.0), YE)
    for z in (17.0, 21.0):
        lathe(s, (0, 0, 0), [(0.2, 0), (1.1, 0.3), (1.4, 0.7)], WH, 20, T(x1 - 2.4, y1 - 1.9, z) @ R("X", -80))
    pipe(s, [(x0 + 2, y0, 8.6), (x0 + 2, 79.2, 8.6), (x0 + 2, 79.2, 18.0)], 0.3, YE, 10)


def build_yard():
    """What the back edge needs: ports for water and sulfur move with it."""
    b = G("yard")
    if GAME:
        add_box(b, (0, 78, -0.5), (W, 102, 0.2), CO)
    for x0, x1 in LOTS:                                                            # a lot for every system: gravel in a yellow frame until something stands there
        add_box(b, (x0, 80.6, 0.2), (x1, 100.9, 0.26), GV)
        for lo, hi in (((x0 - 0.3, 80.3), (x1 + 0.3, 80.6)), ((x0 - 0.3, 100.9), (x1 + 0.3, 101.2)), ((x0 - 0.3, 80.6), (x0, 100.9)), ((x1, 80.6), (x1 + 0.3, 100.9))):
            add_box(b, (*lo, 0.2), (*hi, 0.29), YE)
    pipe(b, [(WATER, 77.6, 1.0), (WATER, 102.0, 1.0)], 0.55, GR, 14, 6)
    add_cyl(b, (WATER, 101.4, 1.0), (WATER, 101.8, 1.0), 0.85, ST, 14)
    q = 81.0
    while q < 102:
        add_box(b, (WATER - 0.7, q - 0.2, 0.2), (WATER + 0.7, q + 0.2, 0.6), CO)
        q += 5
    s = G("yard_sulfur")                                                           # goes with "filter"
    add_box(s, (SULFUR - 0.75, 78.0, 0.7), (SULFUR + 0.75, 102.0, 1.0), DK)
    for a in (-0.85, 0.7):
        add_box(s, (SULFUR + a, 78.0, 0.5), (SULFUR + a + 0.15, 102.0, 1.35), YE)
    build_power(), build_crush(), build_heat(), build_electrode(), build_cooling(), build_server()
    for i in range(LINES):
        build_arc(i)


# ---------------------------------------------------------------- train
def bogie(bm, x, y, z):
    for a in (-0.95, 0.95):
        for q in (-0.8, 0.8):
            add_cyl(bm, (x + a, y + q - 0.09, z + 0.46), (x + a, y + q + 0.09, z + 0.46), 0.46, ST, 16)
        add_cyl(bm, (x + a, y - 1.05, z + 0.46), (x + a, y + 1.05, z + 0.46), 0.1, DK, 8)
    for q in (-1.08, 1.08):
        add_box(bm, (x - 1.6, y + q - 0.1, z + 0.35), (x + 1.6, y + q + 0.1, z + 0.75), DK)


def build_train(head, steel=True):
    t = G("train")
    y, z = 4.5, 0.66
    x1 = head
    x0 = x1 - 19.0
    bogie(t, x0 + 3.2, y, z), bogie(t, x1 - 3.2, y, z)
    add_box(t, (x0, y - 1.5, z + 1.0), (x1, y + 1.5, z + 1.5), DK)
    add_box(t, (x0 + 0.4, y - 1.15, z + 1.5), (x1 - 6.2, y + 1.15, z + 4.1), GR)
    add_box(t, (x0 + 0.4, y - 1.18, z + 2.2), (x1 - 6.2, y + 1.18, z + 2.6), YE)
    for i in range(7):
        add_box(t, (x0 + 1.2 + i * 1.6, y - 1.2, z + 2.9), (x0 + 2.2 + i * 1.6, y + 1.2, z + 3.8), DK)
    for i in range(3):
        lathe(t, (x0 + 2.4 + i * 2.4, y, z + 4.1), [(0.75, 0), (0.75, 0.3)], DK, 16)
    add_box(t, (x1 - 6.2, y - 1.5, z + 1.5), (x1 - 2.8, y + 1.5, z + 4.7), GR)
    add_box(t, (x1 - 6.4, y - 1.6, z + 4.7), (x1 - 2.6, y + 1.6, z + 4.9), DK)
    add_box(t, (x1 - 5.7, y - 1.53, z + 3.3), (x1 - 3.3, y + 1.53, z + 4.3), BK)
    add_box(t, (x1 - 6.22, y - 1.2, z + 3.4), (x1 - 2.78, y + 1.2, z + 4.3), BK)
    add_box(t, (x1 - 2.8, y - 1.2, z + 1.5), (x1 - 0.3, y + 1.2, z + 3.2), YE)
    add_box(t, (x1 - 0.32, y - 1.2, z + 0.4), (x1 - 0.1, y + 1.2, z + 1.6), HZ)
    for q in (-0.8, 0.8):
        add_cyl(t, (x1 - 0.35, y + q, z + 2.7), (x1 - 0.2, y + q, z + 2.7), 0.2, LA, 10)
    for i in range(10):
        b = head - 20 * (i + 1)
        a = b - 19.0
        bogie(t, a + 3.0, y, z), bogie(t, b - 3.0, y, z)
        add_box(t, (a, y - 1.3, z + 1.0), (b, y + 1.3, z + 1.35), DK)
        add_prism(t, (a + 3.4, y - 1.0, b - 3.4, y + 1.0), z + 1.35, (a + 0.6, y - 1.6, b - 0.6, y + 1.6), z + 2.5, RD)
        for lo, hi in (((a + 0.6, y - 1.6), (b - 0.6, y - 1.48)), ((a + 0.6, y + 1.48), (b - 0.6, y + 1.6)),
                       ((a + 0.6, y - 1.6), (a + 0.75, y + 1.6)), ((b - 0.75, y - 1.6), (b - 0.6, y + 1.6))):
            add_box(t, (*lo, z + 2.5), (*hi, z + 4.3), RD)
        for j in range(9):
            x = a + 1.2 + j * (16.6 / 8)
            for q in (-1, 1):
                add_box(t, (x - 0.09, y + q * 1.68 - 0.1, z + 2.4), (x + 0.09, y + q * 1.68 + 0.1, z + 4.3), DK)
        for q in (-1.62, 1.62):
            add_box(t, (a + 0.5, y + q - 0.12, z + 4.2), (b - 0.5, y + q + 0.12, z + 4.42), DK)
        if i < 2 and steel:
            for j in range(3):
                for q in range(3):
                    add_box(t, (a + 1.2 + j * 5.7, y - 1.2, z + 2.6 + q * 0.62), (a + 6.4 + j * 5.7, y + 1.2, z + 3.1 + q * 0.62), ST)
            continue
        load = (SG, SG, CL, LI)[i - 2] if steel and i < 6 else RU
        n = 14                                                                    # heaped load
        rows = []
        for j in range(n + 1):
            x = a + 0.75 + (b - a - 1.5) * j / n
            e = math.sin(math.pi * j / n) ** 0.5
            rows.append([t.verts.new((x, y + q * 1.48, z + 3.5 + e * (1.25 * (1 - abs(q) ** 1.6)) * random.uniform(0.85, 1.1))) for q in (-1, -0.5, 0, 0.5, 1)])
        for r0, r1 in zip(rows, rows[1:]):
            for j in range(4):
                t.faces.new((r0[j], r1[j], r1[j + 1], r0[j + 1])).material_index = load
        add_box(t, (b, y - 0.15, z + 1.05), (b + 1.0, y + 0.15, z + 1.3), DK)


HEAD = {"yard": 226.0, "yard_top": 226.0, "yard_arc": 226.0, "yard_west": 226.0, "front": 226.0, "gate": 252.0, "cut": 226.0, "back": 226.0, "plan": 226.0, "game": 226.0, "module": 74.0, "clean": 226.0, "clean_back": 226.0, "evening": 257.0, "icon": 226.0}
VIEWS = {   # camera, target, lens, hidden groups
    "front": ((338, -160, 118), (124, 34, 21), 41, ()),
    "gate": ((236, -21, 8.5), (176, 14, 12.0), 27, ()),
    "cut": ((160, -96, 84), (93, 23, 6), 40, ("line_roof", "rail_roof", "prod_roof", "dock_roof", "tower_top")),
    "back": ((-92, 240, 118), (116, 50, 27), 40, ()),
    "module": ((-76, 27, 27), (50, 40.5, 19.5), 43, ()),
    "evening": ((292, -37, 9), (203, 24, 33.0), 26, ()),
    "clean": ((262, -4, 62), (217, 62, 20), 38, ("train",)),
    "clean_back": ((176, 158, 60), (217, 64, 18), 40, ("train",)),
    "yard": ((-70, 282, 165), (112, 62, 20), 40, ("train",)),
    "yard_top": ((116, 49.9, 420), (116, 50, 0), 62, ("train", "rail_roof")),
    "yard_arc": ((62, 150, 62), (98, 62, 12), 38, ("train", "opt_power", "opt_heat", "opt_crush")),
    "yard_west": ((262, 214, 104), (176, 78, 12), 42, ("train",)),
    "icon": ((390, -230, 225), (119, 30, 19), 49, ("train",)),
    "game": ((96, -140, 175), (96, 28, 6), 45, ()),
}


BEHIND = ("line_wall", "line_roof", "furnace", "blast", "arc", "inside", "raw", "prod", "prod_roof", "prod_in", "control", "chimney")


def set_back():
    """Everything behind the towers was drawn right behind the station."""
    for name in BEHIND:
        if name in BMS:
            bmesh.ops.translate(BMS[name], verts=BMS[name].verts[:], vec=(EAST if name.startswith("prod") or name == "control" else 0, TOWERS, 0))


def finish(view):
    col = collection("Mill")
    for name, bm in BMS.items():
        if name in VIEWS[view][3] or name == ("bypass" if FILTER else "filter") or name == ("blast" if YARD else "arc"):
            continue
        o = obj_from_bm(bm, name, col, [material("SM_ground", (0.17, 0.16, 0.085), 1.0)] if name == "ground" else MATS)
        if name not in ("ground", "train", "site"):
            b = o.modifiers.new("Bevel", "BEVEL")
            b.width, b.segments, b.limit_method, b.angle_limit = 0.05, 1, "ANGLE", math.radians(60)
    if "ground" not in BMS:
        return
    g = bpy.data.materials["SM_ground"].node_tree
    if "NZ" not in g.nodes:
        nz = g.nodes.new("ShaderNodeTexNoise")
        nz.name = "NZ"
        nz.inputs["Scale"].default_value, nz.inputs["Detail"].default_value = 0.05, 14
        co = g.nodes.new("ShaderNodeTexCoord")
        rp = g.nodes.new("ShaderNodeValToRGB")
        rp.color_ramp.elements[0].color, rp.color_ramp.elements[0].position = (0.10, 0.11, 0.05, 1), 0.35
        rp.color_ramp.elements[1].color, rp.color_ramp.elements[1].position = (0.19, 0.16, 0.10, 1), 0.7
        g.links.new(co.outputs["Object"], nz.inputs["Vector"])
        g.links.new(nz.outputs["Fac"], rp.inputs["Fac"])
        g.links.new(rp.outputs["Color"], g.nodes["Principled BSDF"].inputs["Base Color"])


def light_and_camera(view, cycles):
    loc, target, lens, _ = VIEWS[view]
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    sc.collection.objects.link(cam)
    cam.location, cam.data.lens, cam.data.clip_end = loc, lens, 4000
    cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    sc.camera = cam
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
    sc.collection.objects.link(sun)
    eve = view == "evening"
    sun.data.energy, sun.data.angle, sun.data.color = 1.1 if eve else 4.0, 0.015, (1.0, 0.45, 0.2) if eve else (1.0, 0.86, 0.68)
    x0, x1 = (40, 60) if view == "module" else (0, int(W))
    spots = [(x + 5, 5.5, 10.3, 9, 5, 900) for x in range(x0, x1, 10)]
    spots += [(x + 10, y + TOWERS, z, 14, 6, e) for x in range(40, 60 if view == "module" else 200, 20) for y, z, e in ((21, 14.5, 1500), (33, 19.0, 2600), (48, 12.0, 1500))]
    for i, (x, y, z, sx, sy, e) in enumerate(spots):
        l = bpy.data.lights.new("L%d" % i, "AREA")
        l.shape, l.size, l.size_y, l.energy, l.color = "RECTANGLE", sx, sy, e * (1.6 if eve else 1.0), (1.0, 0.72, 0.42)
        o = bpy.data.objects.new("L%d" % i, l)
        o.location = (x, y, z)
        sc.collection.objects.link(o)
    sun.rotation_euler = (math.radians(84 if eve else 50), 0, math.radians({"yard": 200, "yard_arc": 200, "yard_west": 160, "back": 200, "clean_back": 200, "evening": 62, "module": -62}.get(view, 24)))
    w = bpy.data.worlds.new("W")
    sc.world = w
    w.use_nodes = True
    nt = w.node_tree
    bg = nt.nodes["Background"]
    co, sp, rp = nt.nodes.new("ShaderNodeTexCoord"), nt.nodes.new("ShaderNodeSeparateXYZ"), nt.nodes.new("ShaderNodeValToRGB")
    rp.color_ramp.elements[0].color, rp.color_ramp.elements[0].position = (0.66, 0.62, 0.55, 1), 0.0
    rp.color_ramp.elements[1].color, rp.color_ramp.elements[1].position = (0.17, 0.29, 0.47, 1), 0.45
    nt.links.new(co.outputs["Generated"], sp.inputs[0])
    nt.links.new(sp.outputs["Z"], rp.inputs["Fac"])
    nt.links.new(rp.outputs["Color"], bg.inputs["Color"])
    bg.inputs["Strength"].default_value = 0.75
    if eve:
        rp.color_ramp.elements[0].color = (0.62, 0.36, 0.22, 1)
        rp.color_ramp.elements[1].color = (0.05, 0.10, 0.22, 1)
        bg.inputs["Strength"].default_value = 0.42
        rp.color_ramp.elements[1].position = 0.3
        MATS[GL].node_tree.nodes["Principled BSDF"].inputs["Emission Strength"].default_value = 1.6
    if cycles:
        sc.render.engine = "CYCLES"
        sc.cycles.device = "CPU"
        sc.cycles.samples = 40
        sc.cycles.use_denoising = True
        sc.cycles.max_bounces = 4
        sc.render.threads_mode, sc.render.threads = "FIXED", max(4, (os.cpu_count() or 8) - 4)       # leave cores for the user
    else:
        sc.render.engine = "BLENDER_EEVEE_NEXT"
        sc.eevee.taa_render_samples, sc.eevee.shadow_pool_size = 48, "1024"
        sc.eevee.use_raytracing = True
    sc.view_settings.view_transform = "AgX"
    sc.view_settings.look = "AgX - Medium High Contrast"
    sc.view_settings.exposure = 0.35
    sc.render.resolution_x, sc.render.resolution_y = 1920, 1080
    sc.render.film_transparent = view == "icon"


# label, the point it shows, where the text stands (share of the picture)
LABELS = {
    "front": [("Навес и станция", (60, 0, 11), 0.27, 0.83), ("Башни: 4 руды, 4 лома, 2 известняка,\n2 угля, 4 шлака", (61, 17, 27), 0.125, 0.30), ("Галерея загрузки", (92, 21, 35), 0.335, 0.175),
              ("8 линий", (150, 41, 25), 0.55, 0.12), ("Общая труба\nдля выхлопа, 95 м", (208, 71, 88), 0.765, 0.055), ("Коллектор выхлопа", (170, 55.6, 35.5), 0.66, 0.19),
              ("Пультовая\n(опция)", (210, 41.5, 22), 0.94, 0.52), ("Склад стали", (205, 16, 15.5), 0.84, 0.90)],
    "back": [("Общая труба", (209.5, 71.4, 80), 0.10, 0.17), ("Насосная: ввод воды", (227, 77, 4), 0.13, 0.62), ("Доменные печи", (87, 67, 30), 0.60, 0.17), ("Подъём сырья\nк башням", (11, 60, 20), 0.88, 0.84),
             ("Башни", (31, 23, 31), 0.92, 0.24), ("Подача сырья к печам", (90, 77.5, 14), 0.46, 0.95), ("Дробление", (30, 50, 27), 0.74, 0.13)],
    "module": [("Подача", (40, 75.8, 14.5), 0.07, 0.50), ("Доменная печь", (43, 64.5, 20), 0.09, 0.86), ("Конвертер", (47.5, 50.5, 8), 0.36, 0.95),
               ("Разливка стали", (47, 35, 3), 0.55, 0.95), ("Башня с рудой", (41, 20, 20), 0.60, 0.20), ("Загрузка сверху", (41, 21, 33.5), 0.86, 0.17),
               ("Выдача снизу", (41, 21, 2.2), 0.74, 0.95), ("Разгрузка\nвагонов", (44, 11, 8), 0.90, 0.42), ("Поезд", (48, 4.5, 4), 0.94, 0.93)],
    "evening": [],
    "yard": [("Дробление руды", (32, 91, 18), 0.86, 0.90), ("Подстанция\nдуговых печей", (72, 90, 9), 0.70, 0.95), ("Утилизация тепла:\nкотёл и турбина", (108, 90, 26), 0.50, 0.93), ("Электроды из\nуглекислого газа", (162, 90, 13), 0.29, 0.80),
             ("Градирня", (191, 90, 33), 0.15, 0.60), ("Автоматизация:\nсерверный блок", (210, 92, 13), 0.09, 0.44), ("Дуговые печи", (108, 64, 27), 0.52, 0.10), ("Газоочистка", (214.6, 62.7, 40), 0.24, 0.09)],
    "yard_top": [("Дробление руды", (32, 91, 18), 0.13, 0.10), ("Подстанция дуговых печей", (72, 90, 5), 0.31, 0.10), ("Утилизация тепла", (108, 90, 20), 0.485, 0.10), ("Электроды из\nуглекислого газа", (160, 90, 13), 0.655, 0.10),
                 ("Градирня", (191, 90, 30), 0.79, 0.10), ("Серверный блок", (210, 92, 11), 0.925, 0.10), ("Восемь дуговых печей", (128, 64.5, 12), 0.56, 0.44), ("Газоочистка", (225, 49.6, 19), 0.93, 0.55), ("Станция", (116, 5, 8), 0.50, 0.93)],
    "yard_west": [("Автоматизация:\nсерверный блок", (210, 96, 11), 0.40, 0.95), ("Градирня", (191, 95, 20), 0.56, 0.86), ("Электроды из\nуглекислого газа", (166, 93, 8), 0.72, 0.76), ("Утилизация тепла:\nтурбина и котёл", (122, 97, 8), 0.87, 0.65),
                  ("Газоочистка", (214.6, 62.7, 36), 0.10, 0.17), ("Дуговые печи", (150, 64, 27), 0.66, 0.06)],
    "clean": [("Рукавный фильтр:\nпыль", (225, 49.6, 19), 0.86, 0.80), ("Скруббер: сера", (213.6, 59.0, 37), 0.62, 0.05), ("Коллектор выхлопа", (190, 55.6, 35.5), 0.12, 0.20), ("Кислородная\nустановка", (228.6, 64, 31), 0.84, 0.26)],
    "clean_back": [("Бункер серы\nи выход конвейера", (219, 76, 7), 0.20, 0.88), ("Насосная: ввод воды", (227, 77, 4), 0.12, 0.66)],
}


def project(view):
    import json
    from bpy_extras.object_utils import world_to_camera_view
    bpy.context.view_layer.update()
    rows = []
    for text, p, lx, ly in LABELS.get(view, []):
        q = world_to_camera_view(sc, sc.camera, Vector(p))
        rows.append((text, q.x * 1920, (1 - q.y) * 1080, lx * 1920, ly * 1080))
    json.dump(rows, open(HERE + "raw/" + view + ".json", "w", encoding="utf-8"), ensure_ascii=False)


if GAME:
    build_site(), build_rail_hall(), build_common(), build_raw(), build_product(), build_chimney(), build_bypass(), build_filter(), build_control(), build_towers(), build_lift(), build_dock()
    for i in range(LINES):
        build_line(i)
    if YARD:
        build_yard()
    set_back()
    if "icon" not in sys.argv:
        exec(open(HERE + "export_mill.py", encoding="utf-8").read())
        sys.exit()
args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["front"]
for view in args[0].split(","):
    BMS.clear()
    if view == "module":                                                           # one line cut out of the building
        build_line(0)
        build_site(), build_rail_hall()
        x0, x1 = 40.0, 60.0
        build_duct(G("furnace"), x0, x1, 1.4)
        pipe(G("furnace"), [(x0, 42.9, 29.6), (x1, 42.9, 29.6)], 0.55, YE, 10, 8)
        gallery(G("furnace"), (x0, 61.8, 13.0), (x1, 61.8, 13.0), 3.4, 3.0, 1)
        bm = BMS["inside"]                                                         # the near drive and columns would hide the vessel
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(45.85, 0, 0), plane_no=(-1, 0, 0), clear_outer=True)
        for n in ("site", "rail_frame", "rail_roof", "unload", "gate"):
            bm = BMS[n]
            for co, no in (((x0, 0, 0), (-1, 0, 0)), ((x1, 0, 0), (1, 0, 0))):
                cut = bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=co, plane_no=no, clear_outer=True)
                edges = [e for e in cut["geom_cut"] if isinstance(e, bmesh.types.BMEdge)]
                if edges:
                    bmesh.ops.holes_fill(bm, edges=edges)
        build_towers()
        for n, co, no in (("tower", 41.0, -1), ("tower", 60.0, 1), ("tower_frame", 41.0, -1), ("tower_frame", 60.0, 1), ("tower_top", 41.0, -1), ("tower_top", 60.0, 1)):
            bm = BMS[n]
            cut = bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(co, 0, 0), plane_no=(no, 0, 0), clear_outer=True)
            edges = [e for e in cut["geom_cut"] if isinstance(e, bmesh.types.BMEdge)]
            if n == "tower" and edges:                                             # the tower is full of ore
                for face in bmesh.ops.holes_fill(bm, edges=edges)["faces"]:
                    face.material_index = RU
    else:
        build_site(), build_rail_hall(), build_common(), build_raw(), build_product(), build_chimney(), build_bypass(), build_filter(), build_control(), build_towers(), build_lift(), build_dock()
        for i in range(LINES):
            build_line(i)
        if YARD:
            build_yard()
    set_back()
    build_train(HEAD[view], view != "module")
    if view == "module":
        bm = BMS["train"]
        for co, no in (((36, 0, 0), (-1, 0, 0)), ((54.6, 0, 0), (1, 0, 0))):
            bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=co, plane_no=no, clear_outer=True)
    finish(view)
    light_and_camera(view, "cycles" in args)
    os.makedirs(HERE + "raw", exist_ok=True)
    project(view)
    sc.render.filepath = HERE + "raw/" + view + ("_clean" if FILTER and view == "icon" else "") + ".png"
    bpy.ops.render.render(write_still=True)
    print("rendered", view)
