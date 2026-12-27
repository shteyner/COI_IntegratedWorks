"""What is different in a copper mill; executed by mill.py with the argument "copper". Between the furnaces and the rails: an anode furnace, a casting wheel,
a tank with cooled anodes, and two blocks of electrolysis cells under the crane. The places are those of one line before it moves back behind the towers."""

WHEEL, DIP = 33.6, 27.8                                            # y of the axis of the casting wheel, of the tank where the crane takes the anodes
STEP = 22.5                                                        # degrees from mould to mould
BLOCK = (15.0, 26.2)                                               # y of the cells


def copper_bay(k, c, X):
    """One line, 20 m wide."""
    anode_furnace(k, c)
    b = M("wheel", c, WHEEL, 0)
    if b:
        lathe(b, (0, 0, 0), [(2.7, 1.5), (4.95, 1.5), (4.95, 1.95), (2.7, 1.95)], DK, 32, None, False)
        lathe(b, (0, 0, 0), [(0.0, 0.5), (1.1, 0.5), (1.1, 2.1), (0.6, 2.5), (0.0, 2.5)], GR, 20)
        for j in range(8):
            t = math.radians(45 * j)
            add_beam(b, (0.9 * math.cos(t), 0.9 * math.sin(t), 1.7), (2.9 * math.cos(t), 2.9 * math.sin(t), 1.7), 0.3, 0.34, YE)
        for j in range(16):                                                        # it is poured at +Y, cools down on its way round and is taken out at -Y; then the mould is empty
            m = R("Z", 90 + STEP * j)
            add_box(b, (2.85, -0.76, 1.95), (4.85, 0.76, 2.12), BR, m)
            if j < 9:
                hot = ME if j == 0 else HOT if j < 3 else SL if j < 5 else CU
                add_box(b, (3.0, -0.6, 2.06), (4.45, 0.6, 2.2), hot, m)
                for s in (-1, 1):                                                  # ears of the anode
                    add_box(b, (4.45, s * 0.42 - 0.16, 2.06), (4.7, s * 0.42 + 0.16, 2.2), hot, m)
    lathe(k, (c, WHEEL, 0), [(0.0, 0.2), (3.9, 0.2), (3.9, 0.7), (3.4, 0.7), (3.4, 1.4), (3.1, 1.4), (3.1, 0.6), (0.0, 0.6)], CO, 32)
    add_cyl(k, (c - 6.3, WHEEL - 2.2, 1.1), (c - 6.3, WHEEL - 0.6, 1.1), 0.5, MO, 14)
    add_box(k, (c - 6.8, WHEEL - 2.4, 0.2), (c - 5.4, WHEEL + 0.4, 0.6), CO)
    add_cyl(k, (c - 5.2, WHEEL, 0.6), (c - 5.2, WHEEL, 1.8), 0.35, DK, 12)
    x, y = c - 4.4, WHEEL + 1.0                                                    # hood over the spray that cools them
    add_prism(k, (x - 1.7, y - 2.0, x + 1.4, y + 2.0), 2.7, (x - 1.1, y - 1.0, x + 0.3, y + 1.0), 4.8, GR)
    for q in (-1.9, 1.9):
        add_box(k, (x - 1.75, y + q - 0.12, 0.2), (x - 1.5, y + q + 0.12, 2.8), FR)
    pipe(k, [(x - 0.4, y, 4.7), (x - 0.4, y, 6.4), (x - 2.9, y, 6.4), (x - 2.9, y, 14.6)], 0.5, CM, 14, 2.6)
    # tank with the anodes that wait for the crane
    add_box(k, (c - 5.3, DIP - 0.9, 0.2), (c + 5.3, DIP + 0.9, 1.7), CO)
    for q in (-0.98, 0.82):
        add_box(k, (c - 5.4, DIP + q, 1.7), (c + 5.4, DIP + q + 0.16, 2.2), OB)
    for q in (-5.4, 5.24):
        add_box(k, (c + q, DIP - 0.9, 1.7), (c + q + 0.16, DIP + 0.9, 2.2), OB)
    add_box(k, (c - 5.2, DIP - 0.8, 1.7), (c + 5.2, DIP + 0.8, 1.9), WB)
    plates(k, c - 4.6, 6, DIP, 0.75, CU, CU)
    # rectifiers beside the wheel, copper bars to the cells
    for q in range(4):
        add_box(k, (c + 6.1, 29.9 + q * 1.75, 0.2), (c + 8.3, 31.5 + q * 1.75, 3.4), GR)
        for z in (0.9, 1.5, 2.1, 2.7):
            add_box(k, (c + 6.04, 30.1 + q * 1.75, z), (c + 6.1, 31.3 + q * 1.75, z + 0.35), DK)
        for z in (3.4,):
            lathe(k, (c + 7.6, 30.7 + q * 1.75, z), [(0.16, 0), (0.24, 0.2), (0.16, 0.4), (0.24, 0.6), (0.1, 0.9)], RD, 10)
    for q in (0.0, 0.6):
        add_beam(k, (c + 7.3 + q, 37.0, 3.95 + q * 0.5), (c + 7.3 + q, 27.2, 3.95 + q * 0.5), 0.22, 0.34, CU)
        add_beam(k, (c + 7.3 + q, 27.3, 4.0 + q * 0.5), (c + 7.3 + q, 26.0, 2.6), 0.22, 0.34, CU)
        add_beam(k, (c + 7.3 + q, 27.2, 3.95 + q * 0.5), (c - 7.6 - q, 27.2 - q * 0.6, 3.95 + q * 0.5), 0.22, 0.34, CU)
        add_beam(k, (c - 7.6 - q, 27.2 - q * 0.6, 4.0 + q * 0.5), (c - 7.6 - q, 26.0, 2.6), 0.22, 0.34, CU)
    for s in (-1, 1):
        cells(k, min(c + s * 0.75, c + s * 8.5), max(c + s * 0.75, c + s * 8.5))
    add_box(k, (c - 0.7, BLOCK[0] - 0.6, 2.2), (c + 0.7, BLOCK[1] - 0.2, 2.35), ST)  # walkway between them
    for x in (c - 0.6, c + 0.6):
        add_handrail(k, (x, BLOCK[0] - 0.4, 2.35), (x, BLOCK[1] - 0.4, 2.35), YE, 1.1, 2.2)
    for x in (c - 0.4, c + 0.4):
        for y in (15.0, 19.0, 23.0):
            add_box(k, (x - 0.12, y, 0.2), (x + 0.12, y + 0.25, 2.2), FR)
    # crane with a rack of anodes
    b = M("tank_crane", c, 0, 0)
    if b:
        bridge(b, 10.0, 21.75)
    b = M("rack", c, 0, 0)
    if b:
        add_box(b, (-5.0, -0.3, 2.9), (5.0, 0.3, 3.5), YE)
        for q in (-0.75, 0.75):
            add_box(b, (-4.9, q - 0.1, 2.45), (4.9, q + 0.1, 2.75), YE)
        for q in (-3.2, 0.0, 3.2):
            add_box(b, (q - 0.12, -0.85, 2.6), (q + 0.12, 0.85, 3.0), YE)
        for j in range(12):
            add_box(b, (-4.65 + j * 0.8, -0.72, 0.3), (-4.5 + j * 0.8, 0.72, 2.3), CU)
            for q in (-0.75, 0.75):
                add_box(b, (-4.65 + j * 0.8, q - 0.12, 2.1), (-4.5 + j * 0.8, q + 0.12, 2.5), CU)
    b = M("rack_rope", c, 0, 0)                                                    # one metre long, stretched
    if b:
        for x in (-1.3, 1.3):
            for q in (-0.2, 0.2):
                add_cyl(b, (x, q, 0), (x, q, 1), 0.055, BK, 6)


def anode_furnace(k, c):
    """A drum on rollers that takes the molten copper of the furnace, burns the rest of the sulfur out of it and tips it onto the casting wheel."""
    y, z = 40.5, 6.0
    m = T(c - 5.4, y, z) @ R("Y", 90)
    lathe(k, (0, 0, 0), [(0.0, -0.25), (1.5, 0.0), (2.05, 0.5), (2.05, 10.3), (1.5, 10.8), (0.0, 11.05)], SH, 28, m)
    for q in (1.9, 8.9):
        lathe(k, (0, 0, 0), [(2.05, q - 0.35), (2.4, q - 0.3), (2.4, q + 0.3), (2.05, q + 0.35)], DK, 28, m)
        x = c - 5.4 + q
        add_prism(k, (x - 0.9, y - 1.9, x + 0.9, y + 1.9), 0.2, (x - 0.6, y - 1.6, x + 0.6, y + 1.6), 3.3, CO)
        for s in (-1.15, 1.15):
            add_cyl(k, (x - 0.4, y + s, 3.75), (x + 0.4, y + s, 3.75), 0.42, ST, 14)
    for q in (3.4, 5.4, 7.4):
        lathe(k, (0, 0, 0), [(2.05, q - 0.12), (2.15, q - 0.1), (2.15, q + 0.1), (2.05, q + 0.12)], FR, 28, m)
    add_box(k, (c + 5.7, y - 0.7, 0.2), (c + 7.5, y + 0.7, 5.0), CO)                 # burner and drive
    add_box(k, (c + 5.6, y - 0.6, 5.0), (c + 6.6, y + 0.6, 7.0), GR)
    add_cyl(k, (c + 6.6, y, 6.0), (c + 7.7, y, 6.0), 0.5, MO, 14)
    pipe(k, [(c + 6.1, y + 0.6, 6.4), (c + 6.1, y + 1.4, 6.4), (c + 6.1, y + 1.4, 0.4)], 0.16, WH, 8)
    add_box(k, (c - 1.1, y - 0.8, z + 1.85), (c + 1.1, y + 0.8, z + 2.1), SH)       # mouth, hood over it
    add_box(k, (c - 0.85, y - 0.55, z + 2.08), (c + 0.85, y + 0.55, z + 2.14), ME)
    add_prism(k, (c - 2.0, y - 1.7, c + 2.0, y + 1.7), 9.6, (c - 0.8, y - 0.7, c + 0.8, y + 0.7), 12.6, GR)
    for q in (-1.9, 1.9):
        for s in (-1.6, 1.6):
            add_beam(k, (c + q, y + s, 9.7), (c + q, y + s, 13.6), 0.1, 0.1, FR)
    pipe(k, [(c, y, 12.4), (c, y, 25.0), (c, 41.6, 33.7)], 0.9, CM, 16, 3.2)
    add_box(k, (c - 3.4, 41.7, 3.2), (c - 1.8, 42.7, 5.4), OB)                      # covered channel from the furnace
    # spout, spoon on its scale, the stream onto the first mould
    add_beam(k, (c, y - 1.6, 5.0), (c, y - 2.6, 4.2), 0.7, 0.5, SH)
    add_prism(k, (c - 0.6, 37.2, c + 0.6, 39.3), 3.1, (c - 0.9, 36.8, c + 0.9, 39.5), 3.9, SH)
    add_box(k, (c - 0.72, 37.0, 3.86), (c + 0.72, 39.35, 3.95), ME)
    add_cyl(k, (c, 37.4, 2.2), (c, 37.4, 3.2), 0.1, ME, 8)
    for q in (-1.3, 1.3):
        add_box(k, (c + q - 0.16, 38.9, 0.2), (c + q + 0.16, 39.3, 4.3), YE)
    add_box(k, (c - 1.4, 38.95, 3.3), (c + 1.4, 39.25, 3.6), YE)


def plates(k, x, n, y, half, first, second):
    """Plates that hang in a bath, their upper edges out of it."""
    for j in range(2 * n):
        add_box(k, (x + j * 0.8 - 0.07, y - half + 0.05, 1.4), (x + j * 0.8 + 0.07, y + half - 0.05, 2.5), second if j % 2 else first)


def cells(k, x0, x1):
    """A block of four electrolysis cells: concrete troughs with green electrolyte, plates of raw copper and thin cathodes in turn, copper bars on the walls."""
    y0, y1 = BLOCK
    n, w = 4, 0.4
    pitch = (y1 - y0 - w) / n
    add_box(k, (x0, y0, 0.2), (x1, y1, 1.5), CO)
    add_box(k, (x0 - 0.06, y0 - 0.06, 0.2), (x1 + 0.06, y1 + 0.06, 0.8), OB)
    for x in (x0, x1 - w):
        add_box(k, (x, y0, 1.5), (x + w, y1, 2.3), CO)
    add_box(k, (x0 + w, y0 + w, 1.5), (x1 - w, y1 - w, 1.98), AC)
    for i in range(n + 1):
        y = y0 + pitch * i
        add_box(k, (x0 + w, y, 1.5), (x1 - w, y + w, 2.3), CO)
        add_box(k, (x0 + 0.1, y + 0.08, 2.3), (x1 - 0.1, y + 0.32, 2.46), CU)
    for i in range(n):
        a, b = y0 + pitch * i + w, y0 + pitch * (i + 1)
        for j in range(12):
            x = x0 + w + 0.42 + j * (x1 - x0 - 2 * w - 0.84) / 11
            t = 0.07 if j % 2 else 0.05
            add_box(k, (x - t, a + 0.25, 1.7), (x + t, b - 0.25, 2.62), CU if j % 2 else ST)
            add_box(k, (x - 0.07, a - 0.25, 2.5), (x + 0.07, b + 0.25, 2.66), CU if j % 2 else ST)
    s = -0.35 if x0 % 20 < 10 else 0.35                                             # electrolyte comes and goes along the outer side
    x = x0 if s < 0 else x1
    for z in (0.7, 1.3):
        pipe(k, [(x + s, y0 + 0.2, z), (x + s, y1 + 0.2, z)], 0.17, WB if z < 1 else CM, 8)


def acid_plant():
    """Acid out of sulfur: reactor with a hopper over it, absorption tower; stands where a steel mill has its oxygen plant."""
    a = G("opt_acid")
    add_box(a, (220.4, 60.2, 0.2), (227.2, 70.0, 0.7), CO)
    lathe(a, (222.6, 62.6, 0), [(1.9, 0.7), (1.9, 6.4), (1.2, 7.2), (0.0, 7.4)], WH, 24)
    for z in (1.6, 5.4):
        lathe(a, (222.6, 62.6, 0), [(2.0, z), (2.0, z + 0.5)], FR, 24)
    for p in (-1.9, 1.9):
        for q in (-1.9, 1.9):
            add_box(a, (222.6 + p - 0.18, 62.6 + q - 0.18, 0.7), (222.6 + p + 0.18, 62.6 + q + 0.18, 15.4), FR)
    deck(a, 220.4, 60.4, 224.8, 64.8, 8.2)
    lathe(a, (222.6, 62.6, 0), [(0.4, 8.4), (1.7, 10.6), (1.7, 15.0), (0.0, 15.8)], ST, 24)
    lathe(a, (222.6, 62.6, 0), [(1.78, 12.2), (1.78, 13.8)], SU, 24)
    x, y = 223.2, 67.6
    lathe(a, (x, y, 0), [(2.3, 0.7), (2.3, 1.6), (2.0, 1.8), (2.0, 21.0), (1.0, 22.6), (0.5, 22.8), (0.5, 25.0)], CM, 26)
    for z in (6.5, 12.5, 18.5):
        lathe(a, (x, y, 0), [(2.0, z), (3.0, z), (3.0, z + 0.2), (2.0, z + 0.2)], ST, 24)
        for j in range(10):
            p, q = (Vector((x + 2.9 * math.cos(math.pi * n / 5), y + 2.9 * math.sin(math.pi * n / 5), z + 0.2)) for n in (j, j + 1))
            add_handrail(a, p, q, FR, 1.1, 3)
    pipe(a, [(224.5, 62.6, 5.6), (226.2, 62.6, 5.6), (226.2, 67.0, 5.6), (226.2, 67.0, 19.6), (225.2, 67.3, 19.6)], 0.35, CM, 10)
    pipe(a, [(221.2, 67.6, 2.6), (220.2, 67.6, 2.6), (220.2, 59.6, 2.6), (220.2, 59.6, 6.0)], 0.25, WB, 10)
    pipe(a, [(219.8, 78.6, 0.9), (221.0, 78.6, 0.9), (221.0, 78.6, 17.0), (221.0, 62.6, 17.0), (222.6, 62.6, 17.0), (222.6, 62.6, 15.6)], 0.22, SU, 8, 6)     # sulfur is blown up into its hopper
    p = G("yard_acid")                                                             # acid from outside, when it is not made here: port at tile 112
    pipe(p, [(ACID, 76.9, 1.0), (ACID, 102.0, 1.0)], 0.45, CM, 14, 6)
    add_cyl(p, (ACID, 101.4, 1.0), (ACID, 101.8, 1.0), 0.75, ST, 14)
    add_cyl(p, (ACID, 90.0, 1.0), (ACID, 91.6, 1.0), 0.5, AC, 14)
    for q in range(81, 102, 5):
        add_box(p, (ACID - 0.6, q - 0.2, 0.2), (ACID + 0.6, q + 0.2, 0.6), CO)


ACID = 225.0

def electrolyte(b):
    """Tanks of acid and electrolyte with their pumps, before they move back and east with the rest of the products."""
    for i in range(3):
        x = 164.4 + i * 5.6
        lathe(b, (x, 38.6, 0), [(2.4, 0.2), (2.4, 11.0), (1.4, 12.2), (0.0, 12.5)], CM, 26)
        lathe(b, (x, 38.6, 0), [(2.5, 7.6), (2.5, 9.4)], AC, 26)
        for z in (0.4, 5.0, 10.6):
            lathe(b, (x, 38.6, 0), [(2.5, z), (2.5, z + 0.35)], FR, 26)
        add_box(b, (x - 2.9, 35.7, 0.2), (x + 2.9, 41.5, 0.5), CO)
    pipe(b, [(164.4, 38.6, 12.4), (164.4, 38.6, 13.6), (178.6, 38.6, 13.6), (178.6, 38.6, 6.0), (180.2, 38.6, 6.0)], 0.35, WB, 10)
    add_box(b, (180, 36.5, 0.2), (190.5, 45, 5.6), GW)
    add_box(b, (179.95, 36.45, 0.2), (190.55, 45.05, 1.6), OB)
    add_box(b, (179.6, 36.1, 5.6), (190.9, 45.4, 6.0), RO)
    windows_y(b, 181.2, 189.4, 36.45, 2.8, 4.6, 1.6)
