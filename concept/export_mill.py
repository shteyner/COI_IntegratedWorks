"""The mill for Unity: unity/MillExport/mill.bin. Executed by mill.py after the parts have been built (arguments "export yard").
Unity: (x, y, z) here -> (x, z, y) there, a mirror, so triangles go as (0, 2, 1). Origin: the middle of the 116 x 40 tiles of the
first mill; the bundle build moves the parts of the one with a yard (116 x 52) forward by half of the yard.
With "copper" as well only what a copper mill has of its own goes into mill_copper.bin; the rest is taken from the steel mill."""
import struct

exec(open(MODEL + "blender/texture.py", encoding="utf-8").read())
ORIGIN = Vector((W / 2, 38, 0))                                       # the footprint runs from y = -2 (columns of the roof) to 78
SLOT = ["BK_Yellow", "SX_cabinet", "BK_Railing", "BW_Dark", "BS_Wall", "BS_Roof", "BS_Concrete", "BS_Gravel", "SX_pane", "SX_hot", "SX_black", "SX_white",
        "SX_hazard", "SX_ore", "SX_black", "SX_white", "SX_lamp", "SX_red", "SX_tanwall", "SX_slab", "BW_Dark",
        "SX_frame", "SX_brown", "SX_shell", "SX_cream", "SX_base", "SX_blue", "SX_water", "SX_motor", "SX_cable", "SX_melt",
        "SX_copper", "BS_Roof", "SX_cuore", "SX_acid", "SX_sulfur", "SX_coldbox"]           # the bundle build turns the roofs of a copper mill into old copper
KEY = {"BK_Yellow": "yellow", "BK_Railing": "steel", "BW_Dark": "dark", "BS_Wall": "wall", "BS_Roof": "roof", "BS_Concrete": "concrete", "BS_Gravel": "gravel"}
PLANAR.update({"SX_pane": 12.0, "SX_hazard": 2.0, "SX_tanwall": 4.0, "SX_base": 6.0, "SX_ore": 4.0, "SX_slab": 3.0, "SX_cuore": 4.0, "SX_acid": 8.0, "SX_sulfur": 3.0, "SX_shell": 8.0, "SX_cream": 8.0, "SX_coldbox": 8.0, "SX_white": 8.0})
METALS |= {"SX_" + n for n in ("cabinet", "frame", "brown", "blue", "water", "motor", "red", "copper")}      # made from the metal sheets


def plate_uv(me, uv, poly, pts):
    """A wide facet of a tank or a big pipe: a piece of the plate part of the trim sheet, V down the wall."""
    n = poly.normal
    h = Vector((0, 0, 1)).cross(n)
    h = h.normalized() if h.length > 0.01 else Vector((1, 0, 0))
    s = n.cross(h).normalized()
    s = -s if s.z > 0 else s
    lo = min(p.dot(s) for p in pts)
    k = max(4.0, (max(p.dot(s) for p in pts) - lo) / 0.74)
    for li, p in zip(poly.loop_indices, pts):
        uv.data[li].uv = (p.dot(h) / 4.0, 0.997 - (p.dot(s) - lo) / k)


def subs(obj, origin):
    me = obj.data
    curved = round_faces(me)
    box_uv(obj)
    uv, wrap = me.uv_layers["UVMap"], me.uv_layers.get("Wrap")
    bm = bmesh.new()
    bm.from_mesh(me)
    loose = {f.index for f in bm.faces if all(len(e.link_faces) == 1 for e in f.edges)}      # single sheets are seen from both sides
    bm.free()
    for p in me.polygons:
        p.use_smooth = p.index in curved
        name = me.materials[p.material_index].name
        if wrap and name in ("SX_shell", "SX_cream", "BS_Concrete", "SX_coldbox", "SX_white") and any(wrap.data[i].uv.length > 0 for i in p.loop_indices):      # wrapped round by lathe() and build_oxygen()
            for i in p.loop_indices:
                uv.data[i].uv = wrap.data[i].uv
        if name in METALS and p.index in curved:
            pts = [me.vertices[i].co for i in p.vertices]
            if min((pts[(i + 1) % len(pts)] - pts[i]).length for i in range(len(pts))) > 0.35:
                plate_uv(me, uv, p, pts)
    me.calc_loop_triangles()
    out = {}
    for tri in me.loop_triangles:
        name = me.materials[tri.material_index].name
        verts, index, lookup = out.setdefault(KEY.get(name, name[3:]), ([], [], {}))
        for side in ((1, -1) if tri.polygon_index in loose else (1,)):
            for k in (0, 2, 1) if side > 0 else (0, 1, 2):
                c, n, t = me.vertices[tri.vertices[k]].co - origin, Vector(tri.split_normals[k]) * side, uv.data[tri.loops[k]].uv
                v = tuple(round(x, 4) for x in (c.x, c.z, c.y, n.x, n.z, n.y, t.x, t.y))
                i = lookup.get(v)
                if i is None:
                    i = lookup[v] = len(verts)
                    verts.append(v)
                index.append(i)
    return out


OPTIONAL = ("stock", "yard", "yard_sulfur", "yard_acid", "filter", "bypass", "blast", "arc", "control")      # and opt_*: MillMod.cs takes them away; all the rest becomes one mesh, "base", for the sake of speed


def export():
    """Groups; behind each its moving parts: name, places, where they are at three moments (matrices by columns, to check MillPoses.cs) and the mesh round its own origin."""
    mats = [bpy.data.materials.get(n) or material(n, (0.5, 0.5, 0.5)) for n in SLOT]
    col = collection("Export")
    path = HERE + "../unity/MillExport/" + ("mill_copper.bin" if COPPER else "mill.bin")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    base = bmesh.new()
    for name in [n for n in BMS if n not in OPTIONAL and not n.startswith("opt_")]:
        me = bpy.data.meshes.new("part")
        BMS.pop(name).to_mesh(me)
        base.from_mesh(me)
    BMS["base"] = base
    if COPPER:
        for name in [n for n in BMS if n not in ("base", "stock", "opt_storage", "opt_acid", "yard_acid")]:
            BMS.pop(name)
    total, bad = 0, 0
    flip = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
    with open(path, "wb") as f:
        def text(s):
            f.write(struct.pack("<i", len(s)) + s.encode("ascii"))

        def mesh(name, bm, origin):
            nonlocal total, bad
            s = subs(obj_from_bm(bm, "X_" + name, col, mats), origin)
            f.write(struct.pack("<i", len(s)))
            count = 0
            for key, (verts, index, _) in s.items():
                text(key)
                f.write(struct.pack("<i", len(verts)))
                f.write(b"".join(struct.pack("<8f", *v) for v in verts))
                f.write(struct.pack("<i%di" % len(index), len(index), *index))
                count += len(index) // 3
                for t in range(0, len(index), 3):                                  # every triangle must look where its normal does
                    a, b, c = (Vector(verts[i][:3]) for i in index[t:t + 3])
                    bad += (b - a).cross(c - a).dot(Vector(verts[index[t]][3:6])) < -1e-6
            total += count
            print("rendered", name, count, "triangles")

        f.write(struct.pack("<i", len(BMS)))
        group = {kind: g for g, kinds in WITH.items() for kind in kinds}
        for name, bm in BMS.items():
            text(name)
            mesh(name, bm, ORIGIN)
            own = [kind for kind in MOVE if group.get(kind, "base") == name]
            f.write(struct.pack("<i", len(own)))
            for kind in own:
                text(kind)
                places = MOVE[kind][1]
                f.write(struct.pack("<i", len(places)))
                for i, p in enumerate(places):
                    q = p - ORIGIN
                    f.write(struct.pack("<3f", q.x, q.z, q.y))
                    for t in (0.0, 7.3, 21.9):
                        m = flip @ pose(kind, i, t) @ flip
                        f.write(struct.pack("<16f", *(m[r][c] for c in range(4) for r in range(4))))
                mesh(kind, MOVE[kind][0], Vector((0, 0, 0)))
    print("rendered export:", total, "triangles, against their normals:", bad)


export()
