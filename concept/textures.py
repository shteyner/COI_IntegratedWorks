"""Textures of the mill for Unity: the kit of the excavator mod (only read) and a few plain colours -> SM_<name>_albedo, _normal, _ms.
ms: R metal, G glow (the game multiplies it by 20, at night by 40), A smoothness."""
import os
import shutil

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__)).replace("\\", "/") + "/"
SRC = "C:/work/COI_mods/BucketWheelExcavator/unity/Assets/BucketWheelExcavator/Textures/BWE_"
DST = HERE + "../unity/Assets/IntegratedWorks/Textures/SM_"
os.makedirs(os.path.dirname(DST), exist_ok=True)
rng = np.random.default_rng(7)


def save(name, albedo, ms, normal=None):
    h, w = albedo.shape[:2]
    if normal is None:
        normal = np.full((h, w, 3), (128, 128, 255), np.uint8)
    for kind, a in (("albedo", albedo), ("ms", ms), ("normal", normal)):
        Image.fromarray(np.ascontiguousarray(a.astype(np.uint8))).save(f"{DST}{name}_{kind}.png")


def ms(shape, metal, glow, smooth):
    out = np.zeros((*shape, 4), np.float32)
    out[..., 0], out[..., 1], out[..., 3] = metal * 255, glow, smooth * 255
    return out


for n in ("steel", "dark", "concrete", "gravel"):
    for kind in ("albedo", "ms", "normal"):
        shutil.copyfile(f"{SRC}{n}_{kind}.png", f"{DST}{n}_{kind}.png")



def kit(name, kind="albedo"):
    im = Image.open(f"{SRC}{name}_{kind}.png")
    return np.asarray(im if kind == "ms" else im.convert("RGB")).astype(np.float32)


def noise(size, cells, down=1):
    """Clouds that repeat without a seam, 0..1; down > 1: stretched along the wall, as rain draws them."""
    a = rng.integers(0, 255, (max(2, cells // down), cells), np.uint8)
    (h, w), e = a.shape, 3
    a = np.pad(a, e, mode="wrap")
    a = Image.fromarray(a).resize((size, size), Image.BICUBIC, (e, e, e + w, e + h))
    return np.asarray(a).astype(np.float32) / 255


def worn(name, base, rgb, rust, dirt=0.25, tint=None):
    """A sheet of the kit in a colour of the furnaces and crushers of the game: the light and dark of the sheet stays, dirt in
    clouds, rust where two kinds of clouds meet. Colours were only measured on pictures of the game, nothing is copied from it."""
    a, m = kit(base), kit(base, "ms")
    n = a.shape[0]
    light = a.mean(2, keepdims=True)
    light = light / light.mean()
    cloud = 0.5 * noise(n, 3) + 0.32 * noise(n, 11) + 0.18 * noise(n, 50, 3)
    out = np.array(rgb, np.float32) * light * (1 - dirt * np.clip(cloud * 1.5 - 0.4, 0, 1))[..., None]
    spots = 0.34 * noise(n, 7) + 0.24 * noise(n, 28) + 0.22 * noise(n, 90, 5) + 0.2 * noise(n, 220)
    k = np.clip((spots - np.quantile(spots, 1 - rust)) * 5, 0, 1)[..., None] * 0.7
    out = out * (1 - k) + np.array(tint or (104, 66, 46), np.float32) * (0.75 + 0.5 * noise(n, 90)[..., None]) * k
    m[..., 0:1] *= 1 - k
    m[..., 3:4] *= 1 - 0.6 * k
    save(name, np.clip(out, 0, 255), m, kit(base, "normal"))


# the palette: tan corrugated walls over a rusty orange base, dark lattices, brown portals; yellow is left for what lifts
worn("yellow", "yellow", (204, 172, 92), 0.14, 0.35, (86, 74, 56))
worn("wall", "wall", (172, 156, 130), 0.10, 0.3)
worn("tanwall", "wall", (150, 132, 106), 0.22, 0.35)
worn("roof", "roof", (122, 113, 102), 0.24, 0.35)
worn("base", "concrete", (142, 88, 62), 0.22, 0.45, (184, 150, 116))
worn("cabinet", "steel", (142, 150, 142), 0.05, 0.25)
worn("frame", "steel", (78, 84, 88), 0.18, 0.3)
worn("brown", "steel", (104, 88, 77), 0.25, 0.3)
# both are made anew at the end; without these two lines the clouds of all that follow would change
worn("shell", "steel", (98, 84, 74), 0.32, 0.4, (78, 50, 34))
worn("cream", "steel", (200, 188, 166), 0.30, 0.35, (150, 92, 58))
worn("blue", "steel", (66, 88, 124), 0.10, 0.35)
worn("water", "steel", (130, 160, 184), 0.12, 0.25)
worn("motor", "steel", (58, 94, 108), 0.05, 0.3)
worn("red", "steel", (122, 58, 50), 0.12, 0.35)

gravel = kit("gravel")
save("ore", np.clip(gravel * (0.86, 0.60, 0.48), 0, 255), kit("gravel", "ms"), kit("gravel", "normal"))

grime = np.asarray(Image.fromarray(rng.integers(0, 255, (16, 16), np.uint8)).resize((256, 256), Image.BICUBIC)).astype(np.float32)[..., None] / 255
for n, rgb, metal, glow, smooth in (("white", (198, 196, 188), 0.0, 0, 0.35), ("black", (32, 32, 32), 0.0, 0, 0.3), ("cable", (206, 122, 38), 0.0, 0, 0.3),
                                    ("hot", (255, 84, 18), 0.0, 15, 0.3), ("melt", (255, 160, 44), 0.0, 26, 0.3), ("lamp", (225, 205, 165), 0.0, 16, 0.6)):
    k = 1.0 if glow else 0.96 + 0.06 * grime
    save(n, np.clip(np.ones((256, 256, 3)) * rgb * k, 0, 255), ms((256, 256), metal, glow, smooth))

# a slab that cools down: dull red under a crust of scale
crust = np.clip((0.5 * noise(512, 5) + 0.3 * noise(512, 22) + 0.2 * noise(512, 90) - 0.42) * 4, 0, 1)[..., None]
red = ms((512, 512), 0.0, 0, 0.2)
red[..., 1:2] = 12 * (1 - 0.8 * crust)
save("slab", (1 - crust) * (214, 50, 12) + crust * (96, 34, 22), red)

x, y = np.meshgrid(np.arange(256), np.arange(256))
stripe = (((x + y) // 64) % 2)[..., None]
save("hazard", np.where(stripe, (212, 152, 26), (30, 30, 31)) * (0.88 + 0.2 * grime), ms((256, 256), 0.0, 0, 0.35))

# the glass is made at the end now; these two draws stay, or the clouds of all that follow would change
rng.integers(0, 255, (6, 6), np.uint8), rng.random((8, 8))
# the copper mill: what it makes, its roofs, its ore, the electrolyte, sulfur; at the end, so that the clouds of the others stay as they are
worn("copper", "steel", (190, 104, 66), 0.10, 0.35, (104, 60, 44))
worn("patina", "roof", (98, 134, 118), 0.20, 0.35, (84, 72, 58))
for n, tint in (("cuore", (0.60, 0.74, 0.62)), ("sulfur", (1.45, 1.25, 0.42))):
    save(n, np.clip(gravel * tint, 0, 255), kit("gravel", "ms"), kit("gravel", "normal"))
save("acid", np.clip(np.array((38, 118, 122), np.float32) * (0.85 + 0.3 * noise(256, 5)[..., None]), 0, 255), ms((256, 256), 0.0, 0, 0.85))


def plates(name, rgb, soot, rust, spread, riveted=True):
    """A vessel of steel plates, 8 x 8 m: four courses of two plates, welded round and riveted along the joints. Soot in soft clouds,
    rust only where water stands: at the joints, with short runs below them. lathe() in mill.py wraps it round without stretching."""
    n, rows, cols = 1024, 4, 2
    y, x = np.mgrid[0:n, 0:n].astype(np.float32)
    high, wide = n / rows, n / cols
    row = (y // high).astype(int)
    shift = (row % 2) * wide / 2
    col = (((x + shift) % n) // wide).astype(int)
    below = y % high                                                       # pixels under the round joint, and from the nearest joints
    dy = np.minimum(below, high - below)
    dx = (x + shift) % wide
    dx = np.minimum(dx, wide - dx)
    joint = np.clip(1.6 - np.minimum(dy, dx) / 2.2, 0, 1)
    step = 32.0                                                            # rivets every 25 cm on both sides of the round joints
    rx, ry = (x + 16) % step - step / 2, dy - 11.0
    rivet = np.clip(1.5 - np.hypot(rx, ry) / 3.0, 0, 1)
    vx, vy = dx - 11.0, (y + 16) % step - step / 2
    rivet = np.maximum(rivet, np.clip(1.5 - np.hypot(vx, vy) / 3.0, 0, 1) * (dy > 18))
    if not riveted:                                                        # painted and welded: the seams are thin and stand out a little
        rivet, joint = 0 * rivet, 0.55 * np.clip(1.4 - np.minimum(dy, dx) / 2.6, 0, 1)
    tone = 1 + (0.09 if riveted else 0.04) * (rng.random((rows, cols)) - 0.5)[row, col] * 2
    fine, cloud = noise(n, 160), 0.6 * noise(n, 4) + 0.4 * noise(n, 13)
    far = high * (0.15 + 1.1 * np.clip(noise(n, 24, 12) * 1.6 - 0.5, 0, 1))           # rain draws dirt down from the joint, not everywhere as far
    runs = (0.55 * noise(n, 45, 9) + 0.45 * noise(n, 130, 26)) * np.clip(1 - below / far, 0, 1)
    wet = np.clip(1.15 - dy / 26, 0, 1)
    dirt = np.clip(soot * np.clip(cloud * 1.7 - 0.55, 0, 1) + 0.30 * np.clip(runs * 1.5 - 0.42, 0, 1) + 0.10 * wet, 0, 0.75)
    out = np.array(rgb, np.float32) * (tone * (0.95 + 0.1 * fine) * (1 - dirt) * (1 - 0.42 * joint) * (1 + 0.10 * rivet))[..., None]
    spots = 0.45 * noise(n, 9) + 0.3 * noise(n, 40) + 0.25 * noise(n, 170) + 0.13 * wet + 0.10 * runs
    k = (np.clip((spots - np.quantile(spots, 1 - rust)) * spread, 0, 1) * 0.6)[..., None]
    out = out * (1 - k) + np.array((112, 72, 50), np.float32) * (0.8 + 0.4 * noise(n, 90))[..., None] * k
    m = ms((n, n), 0.25 if riveted else 0.0, 0, 0.42)
    m[..., 3] *= (1 - 0.55 * k[..., 0]) * (1 - 0.5 * dirt)
    height = 2.2 * rivet + (-1.6 if riveted else 2.4) * joint + 0.5 * fine
    gx, gy = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) / 2, (np.roll(height, -1, 0) - np.roll(height, 1, 0)) / 2
    v = np.stack([-gx, gy, np.full_like(gx, 1.6)], 2)
    save(name, np.clip(out, 0, 255), m, (v / np.linalg.norm(v, axis=2, keepdims=True) * 0.5 + 0.5) * 255)


plates("cream", (186, 175, 153), 0.24, 0.07, 5)                    # hot stoves and gas pipes
plates("shell", (98, 88, 80), 0.45, 0.14, 4)                      # blast furnaces, ladles


def coldbox():
    """The cold box of an oxygen plant, one section of a wall, 8 x 10.9 m: sixteen painted steel panels bolted to a frame. The ribs over
    the joints are real (build_oxygen() in mill.py); here is what the paint shows: bolts, dirt along the ribs, runs below them, a little rust."""
    n, cells = 1024, 4
    y, x = np.mgrid[0:n, 0:n].astype(np.float32)
    size = n / cells
    row, col = (y // size).astype(int), (x // size).astype(int)
    below, side = y % size, x % size
    dy, dx = np.minimum(below, size - below), np.minimum(side, size - side)
    edge = np.minimum(dx, dy)
    step = size / 10                                                       # ten bolts along a side of a panel
    bolt = np.clip(1.6 - np.hypot((x + step / 2) % step - step / 2, dy - 15) / 2.6, 0, 1) * (dx > 12)
    bolt = np.maximum(bolt, np.clip(1.6 - np.hypot(dx - 15, (y + step / 2) % step - step / 2) / 2.6, 0, 1) * (dy > 12))
    tone = 1 + 0.07 * (rng.random((cells, cells)) - 0.5)[row, col] * 2
    warm = (0.04 * (rng.random((cells, cells)) - 0.3))[row, col]             # paint of different years
    fine, cloud = noise(n, 180), 0.6 * noise(n, 5) + 0.4 * noise(n, 17)
    far = size * (0.2 + 1.0 * np.clip(noise(n, 30, 30) * 1.7 - 0.55, 0, 1))
    runs = (0.5 * noise(n, 60, 12) + 0.5 * noise(n, 170, 40)) * np.clip(1 - below / far, 0, 1)
    dirt = 0.16 * np.clip(cloud * 1.7 - 0.5, 0, 1) + 0.42 * np.clip(runs * 1.6 - 0.40, 0, 1) + 0.26 * np.clip(1 - edge / 24, 0, 1) + 0.10 * np.clip(1 - (size - below) / 60, 0, 1)
    dirt = np.clip(dirt, 0, 0.7)
    out = np.array((190, 192, 186), np.float32) * (tone * (0.97 + 0.06 * fine) * (1 - dirt) * (1 - 0.22 * bolt))[..., None]
    out *= np.stack([1 + 0 * warm, 1 - warm, 1 - 2.2 * warm], 2)
    spots = 0.4 * noise(n, 26) + 0.3 * noise(n, 110) + 0.34 * np.clip(1 - edge / 30, 0, 1) + 0.42 * runs
    k = (np.clip((spots - np.quantile(spots, 0.94)) * 5, 0, 1) * 0.6)[..., None]
    out = out * (1 - k) + np.array((126, 82, 56), np.float32) * (0.8 + 0.4 * noise(n, 90))[..., None] * k
    m = ms((n, n), 0.0, 0, 0.40)
    m[..., 3] *= (1 - 0.6 * k[..., 0]) * (1 - 0.6 * dirt)
    height = 1.6 * bolt + 0.35 * fine + 7.0 * np.sin(np.pi * side / size) * np.sin(np.pi * below / size)          # thin sheet is never quite flat
    gx, gy = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) / 2, (np.roll(height, -1, 0) - np.roll(height, 1, 0)) / 2
    v = np.stack([-gx, gy, np.full_like(gx, 1.6)], 2)
    save("coldbox", np.clip(out, 0, 255), m, (v / np.linalg.norm(v, axis=2, keepdims=True) * 0.5 + 0.5) * 255)


def glass():
    """Windows in the blue of the windows of the game, 12 x 12 m, under the dust of a steel mill: grey in clouds, washed down in runs."""
    n = 1024
    cloud, runs, fine = 0.6 * noise(n, 5) + 0.4 * noise(n, 19), 0.5 * noise(n, 70, 14) + 0.5 * noise(n, 200, 40), noise(n, 200)
    dust = np.clip(0.55 * np.clip(cloud * 1.8 - 0.6, 0, 1) + 0.35 * np.clip(runs * 1.8 - 0.6, 0, 1) + 0.06 * fine, 0, 0.6)[..., None]
    blue = np.array((20, 75, 98), np.float32) * (0.85 + 0.3 * noise(n, 9))[..., None]
    m = ms((n, n), 0.0, 0, 0.78)
    m[..., 3] *= 1 - 0.8 * dust[..., 0]
    save("pane", np.clip(blue * (1 - dust) + np.array((96, 96, 86), np.float32) * dust, 0, 255), m)


coldbox()
glass()
plates("white", (200, 200, 194), 0.20, 0.035, 5, riveted=False)    # tanks, columns, pipes and housings painted white
print("textures ok")
