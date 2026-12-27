# Icon of the exhaust cleaning button: a chimney, its smoke, and a leaf. White lines on nothing, like the icons of the game's own buttons.
import sys
from PIL import Image, ImageDraw, ImageFilter
S = 1024
k = S / 128
im = Image.new("L", (S, S), 0)
d = ImageDraw.Draw(im)
def poly(p, f): d.polygon([(x * k, y * k) for x, y in p], fill=f)
def disc(x, y, r, f): d.ellipse([(x - r) * k, (y - r) * k, (x + r) * k, (y + r) * k], fill=f)
def line(p, w, f):
    d.line([(x * k, y * k) for x, y in p], fill=f, width=int(w * k), joint="curve")
    for x, y in (p[0], p[-1]): disc(x, y, w / 2, f)
# smoke: outline of a cloud
cloud = [(40, 34, 15), (58, 24, 19), (82, 28, 17), (99, 38, 12), (68, 36, 12)]
for x, y, r in cloud: disc(x, y, r, 255)
poly([(40, 42), (99, 42), (99, 50), (40, 49)], 255)
for x, y, r in cloud: disc(x, y, r - 6.5, 0)
poly([(40, 25.5), (58, 12), (82, 18), (99, 34), (98, 43.5), (40, 42.5)], 0)
# chimney
poly([(24, 60), (56, 60), (62, 120), (18, 120)], 255)
poly([(23.2, 71), (56.8, 71), (57.5, 78), (22.5, 78)], 0)
poly([(21.6, 89), (58.4, 89), (59.1, 96), (20.9, 96)], 0)
# leaf
from math import cos, sin, pi
leaf = Image.new("L", (S, S), 0)
a, b = Image.new("L", (S, S), 0), Image.new("L", (S, S), 0)
ImageDraw.Draw(a).ellipse([(66 - 0) * k, (52 - 0) * k, (66 + 62) * k, (52 + 62) * k], fill=255)
ImageDraw.Draw(b).ellipse([(66 + 14 - 22) * k, (52 + 14) * k, (66 + 40) * k, (52 + 14 + 62) * k], fill=255)
from PIL import ImageChops
leaf = ImageChops.multiply(a, b)
im = ImageChops.lighter(im, leaf)
d = ImageDraw.Draw(im)
line([(76, 106), (100, 78)], 5, 0)
line([(68, 120), (78, 106)], 7, 255)
im = im.resize((128, 128), Image.LANCZOS)
out = Image.new("RGBA", (128, 128), (255, 255, 255, 0)); out.putalpha(im)
out.save(sys.argv[1])
show = Image.new("RGB", (420, 200), (52, 54, 60))
big = out.resize((160, 160), Image.LANCZOS); show.paste(big, (15, 20), big)
for i, s in enumerate((48, 32, 24)):
    t = out.resize((s, s), Image.LANCZOS); show.paste(t, (200 + i * 70, 80), t)
show.save(sys.argv[2])
