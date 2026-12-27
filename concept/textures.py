"""Textures of the mill for Unity: the kit of the excavator mod (only read) and a few plain colours -> SM_<name>_albedo, _normal, _ms.
ms: R metal, G glow (the game multiplies it by 20, at night by 40), A smoothness."""
import os
import shutil

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__)).replace("\\", "/") + "/"
SRC = "C:/work/COI_mods/BucketWheelExcavator/unity/Assets/BucketWheelExcavator/Textures/BWE_"
DST = HERE + "../unity/Assets/SteelMill/Textures/SM_"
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

# dirty glass: every pane of 1 m a little different, some lit from inside
soft = np.tile(rng.integers(0, 255, (6, 6), np.uint8), (3, 3))
soft = np.asarray(Image.fromarray(soft).resize((1536, 1536), Image.BICUBIC))[512:1024, 512:1024] / 255.0      # repeats without a seam
panes = np.kron(rng.random((8, 8)), np.ones((64, 64)))
lit = np.clip(0.75 * soft + 0.12 * panes - 0.12, 0, 0.75)[..., None]
rgb = (1 - lit) * (40, 50, 55) + lit * (128, 98, 64)
save("pane", rgb, ms((512, 512), 0.0, 0, 0.8) + np.concatenate([0 * lit, 3.0 * lit, 0 * lit, 0 * lit], axis=2))
print("textures ok")
