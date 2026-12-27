"""The mill for Unity: unity/MillExport/mill.bin. Executed by mill.py after the parts have been built (arguments "export yard").
Unity: (x, y, z) here -> (x, z, y) there, a mirror, so triangles go as (0, 2, 1). Origin: the middle of the 116 x 40 tiles of the
first mill; the bundle build moves the parts of the one with a yard (116 x 52) forward by half of the yard."""
import struct

exec(open(MODEL + "blender/texture.py", encoding="utf-8").read())
ORIGIN = Vector((W / 2, 38, 0))                                       # the footprint runs from y = -2 (columns of the roof) to 78
SLOT = ["BK_Yellow", "SX_green", "BK_Railing", "BW_Dark", "BS_Wall", "BS_Roof", "BS_Concrete", "BS_Gravel", "SX_pane", "SX_hot", "SX_black", "SX_white",
        "SX_hazard", "SX_red", "SX_black", "SX_white", "SX_lamp", "SX_red", "SX_greenwall", "SX_hot", "BW_Dark"]
KEY = {"BK_Yellow": "yellow", "BK_Railing": "steel", "BW_Dark": "dark", "BS_Wall": "wall", "BS_Roof": "roof", "BS_Concrete": "concrete", "BS_Gravel": "gravel"}
PLANAR.update({"SX_pane": 12.0, "SX_hazard": 2.0, "SX_greenwall": 4.0})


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


def subs(obj):
    me = obj.data
    curved = round_faces(me)
    box_uv(obj)
    uv = me.uv_layers["UVMap"]
    bm = bmesh.new()
    bm.from_mesh(me)
    loose = {f.index for f in bm.faces if all(len(e.link_faces) == 1 for e in f.edges)}      # single sheets are seen from both sides
    bm.free()
    for p in me.polygons:
        p.use_smooth = p.index in curved
        name = me.materials[p.material_index].name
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
                c, n, t = me.vertices[tri.vertices[k]].co - ORIGIN, Vector(tri.split_normals[k]) * side, uv.data[tri.loops[k]].uv
                v = tuple(round(x, 4) for x in (c.x, c.z, c.y, n.x, n.z, n.y, t.x, t.y))
                i = lookup.get(v)
                if i is None:
                    i = lookup[v] = len(verts)
                    verts.append(v)
                index.append(i)
    return out


def export():
    mats = [bpy.data.materials.get(n) or material(n, (0.5, 0.5, 0.5)) for n in SLOT]
    col = collection("Export")
    path = HERE + "../unity/MillExport/mill.bin"
    os.makedirs(os.path.dirname(path), exist_ok=True)
    total, bad = 0, 0
    with open(path, "wb") as f:
        def text(s):
            f.write(struct.pack("<i", len(s)) + s.encode("ascii"))
        f.write(struct.pack("<i", len(BMS)))
        for name, bm in BMS.items():
            s = subs(obj_from_bm(bm, "X_" + name, col, mats))
            text(name)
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
    print("rendered export:", total, "triangles, against their normals:", bad)


export()
