# Icons of the switches for the systems of the mill (the one for exhaust cleaning: icon_clean.py). White on nothing, like the icons
# of the game's own buttons. Run: python icon_options.py <folder for the icons> <sheet to look at>
import sys
from math import cos, pi, sin
from PIL import Image, ImageDraw
S = 1024
k = S / 128


class Pad:
    def __init__(self):
        self.im = Image.new("L", (S, S), 0)
        self.d = ImageDraw.Draw(self.im)

    def poly(self, p, f=255):
        self.d.polygon([(x * k, y * k) for x, y in p], fill=f)

    def disc(self, x, y, r, f=255):
        self.d.ellipse([(x - r) * k, (y - r) * k, (x + r) * k, (y + r) * k], fill=f)

    def box(self, x0, y0, x1, y1, r=0, f=255):
        self.d.rounded_rectangle([x0 * k, y0 * k, x1 * k, y1 * k], r * k, fill=f)

    def line(self, p, w, f=255):
        self.d.line([(x * k, y * k) for x, y in p], fill=f, width=int(w * k), joint="curve")
        for x, y in (p[0], p[-1]):
            self.disc(x, y, w / 2, f)


def bolt(p, x, y, s, f=255):
    p.poly([(x + a * s, y + b * s) for a, b in ((6, -22), (-12, 4), (-1, 4), (-6, 22), (12, -5), (1, -5))], f)


def electrodes(p):                                                 # three rods with threaded ends
    for x, y in ((22, 30), (52, 16), (82, 30)):
        p.box(x, y + 12, x + 24, 112, 3)
        p.box(x + 6, y, x + 18, y + 9, 2)
        p.box(x, y + 28, x + 24, y + 33, 0, 0)
        p.box(x, 98, x + 24, 102, 0, 0)


def arc(p):                                                        # vessel, electrodes, lightning
    for x in (42, 60, 78):
        p.box(x - 5, 10, x + 5, 48 if x == 60 else 44, 1)
    p.box(26, 48, 94, 57, 3)
    p.poly([(24, 61), (104, 61), (114, 54), (118, 60), (100, 76), (92, 108), (80, 118), (40, 118), (28, 108)])
    bolt(p, 60, 89, 1.05, 0)


def heat(p):                                                       # three streams of heat and a turbine wheel
    for x in (30, 64, 98):
        p.line([(x + 6 * sin(t / 24 * 2 * pi), 12 + t * 1.5) for t in range(0, 25)], 7)
    c, r = (64, 88), 33
    p.disc(*c, r)
    p.disc(*c, r - 6, 0)
    for i in range(8):
        a = i * pi / 4
        p.poly([(c[0] + q * cos(a + b), c[1] + q * sin(a + b)) for q, b in ((8, -0.5), (29, -0.12), (29, 0.42), (8, 0.7))])
    p.disc(*c, 10)
    p.disc(*c, 4, 0)


def cooling(p):                                                    # tower and its steam
    def r(y):
        return 19 * (1 + ((y - 74) / 30) ** 2) ** 0.5
    ys = [50 + i * 3.5 for i in range(20)]
    p.poly([(56 - r(y), y) for y in ys] + [(56 + r(y), y) for y in reversed(ys)])
    p.box(20, 104, 92, 109, 0, 0)
    for x in (34, 45, 56, 67, 78):
        p.box(x - 2, 104, x + 2, 118, 0, 0)
    for x, y, q in ((42, 32, 11), (57, 24, 15), (75, 30, 12)):
        p.disc(x, y, q)
    for x, y, q in ((42, 32, 5.5), (57, 24, 9.5), (75, 30, 6.5)):
        p.disc(x, y, q, 0)
    p.box(42, 28, 76, 34, 3, 0)
    p.poly([(108, 72), (99, 92), (117, 92)])                       # a drop comes back
    p.disc(108, 95, 10)


def crushing(p):                                                   # two toothed rolls, lumps above, grit below
    for c, s in (((40, 70), 1), ((88, 70), -1)):
        for i in range(10):
            a = i * pi / 5 + (0 if s > 0 else pi / 10)
            p.poly([(c[0] + q * cos(a + b), c[1] + q * sin(a + b)) for q, b in ((18, -0.3), (25.5, -0.14), (25.5, 0.14), (18, 0.3))])
        p.disc(*c, 20)
        p.disc(*c, 7, 0)
    p.poly([(44, 12), (60, 8), (68, 20), (60, 34), (44, 32), (38, 22)])
    p.poly([(74, 22), (86, 16), (94, 26), (88, 38), (76, 38)])
    for x, y, q in ((64, 100, 4.5), (52, 110, 4), (76, 109, 4.5), (64, 118, 3.5), (40, 117, 3.5), (90, 118, 3.5)):
        p.disc(x, y, q)


def automation(p):                                                 # a processor with a cog inside
    for i in range(4):
        q = 36 + i * 18.7
        for box in ((q - 3.5, 8, q + 3.5, 120), (8, q - 3.5, 120, q + 3.5)):
            p.box(*box, 2)
    p.box(18, 18, 110, 110, 9, 0)
    p.box(22, 22, 106, 106, 8)
    p.box(29, 29, 99, 99, 4, 0)
    for i in range(8):
        a = i * pi / 4
        p.poly([(64 + q * cos(a + b), 64 + q * sin(a + b)) for q, b in ((17, -0.32), (28, -0.2), (28, 0.2), (17, 0.32))])
    p.disc(64, 64, 20.5)
    p.disc(64, 64, 9, 0)


def acid(p):                                                       # a flask with a level, drops fall into it
    p.poly([(50, 40), (78, 40), (78, 62), (108, 110), (104, 118), (24, 118), (20, 110), (50, 62)])
    p.poly([(56.5, 46), (71.5, 46), (71.5, 64), (89, 92), (39, 92), (56.5, 64)], 0)
    p.box(44, 34, 84, 42, 3)
    for x, y, q in ((52, 104, 4.5), (74, 108, 3.5), (66, 99, 3)):
        p.disc(x, y, q, 0)
    p.poly([(64, 4), (57, 17), (71, 17)])
    p.disc(64, 20, 7.6)


def storage(p):                                                    # a low silo, a tall one, an arrow up
    for x0, x1, y in ((12, 46, 66), (52, 86, 24)):
        p.box(x0, y, x1, 104, 3)
        p.poly([(x0 + 2, y), ((x0 + x1) / 2, y - 12), (x1 - 2, y)])
        for z in range(y + 14, 104, 17):
            p.box(x0, z, x1, z + 4, 0, 0)
        for x in (x0 + 3, x1 - 9):
            p.box(x, 106, x + 6, 120)
    p.poly([(107, 14), (122, 36), (112, 36), (112, 104), (102, 104), (102, 36), (92, 36)])


show = Image.new("RGB", (820, 300), (52, 54, 60))
for n, (name, draw) in enumerate((("Electrodes", electrodes), ("Arc", arc), ("Heat", heat), ("Cooling", cooling), ("Crushing", crushing), ("Automation", automation), ("Acid", acid), ("Storage", storage))):
    pad = Pad()
    draw(pad)
    out = Image.new("RGBA", (128, 128), (255, 255, 255, 0))
    out.putalpha(pad.im.resize((128, 128), Image.LANCZOS))
    out.save(sys.argv[1] + "/" + name + ".png")
    for s, y in ((90, 20), (48, 130), (32, 200), (24, 250)):
        t = out.resize((s, s), Image.LANCZOS)
        show.paste(t, (10 + n * 100 + (90 - s) // 2, y), t)
show.save(sys.argv[2])
