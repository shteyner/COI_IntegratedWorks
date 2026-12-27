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


for n in ("yellow", "steel", "dark", "wall", "roof", "concrete", "gravel"):
    for kind in ("albedo", "ms", "normal"):
        shutil.copyfile(f"{SRC}{n}_{kind}.png", f"{DST}{n}_{kind}.png")

wall = np.asarray(Image.open(SRC + "wall_albedo.png").convert("RGB")).astype(np.float32)
save("greenwall", wall * (0.36, 0.56, 0.45), np.asarray(Image.open(SRC + "wall_ms.png")), np.asarray(Image.open(SRC + "wall_normal.png").convert("RGB")))

grime = np.asarray(Image.fromarray(rng.integers(0, 255, (16, 16), np.uint8)).resize((256, 256), Image.BICUBIC)).astype(np.float32)[..., None] / 255
for n, rgb, metal, glow, smooth in (("green", (50, 90, 70), 0.0, 0, 0.35), ("white", (198, 201, 200), 0.0, 0, 0.35), ("black", (32, 32, 32), 0.0, 0, 0.3),
                                    ("red", (140, 56, 40), 0.0, 0, 0.3), ("hot", (255, 96, 22), 0.0, 26, 0.3), ("lamp", (225, 205, 165), 0.0, 16, 0.6)):
    k = 1.0 if glow else 0.96 + 0.06 * grime
    save(n, np.clip(np.ones((256, 256, 3)) * rgb * k, 0, 255), ms((256, 256), metal, glow, smooth))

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
