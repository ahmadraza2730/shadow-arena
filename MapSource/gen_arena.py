#!/usr/bin/env python3
"""Generates Game/scenes/maps/arena.tscn (the gray-box TDM map) and
Docs/MAP.md (top-down diagram + dimensions).

The map is described here as a list of boxes and ramps in metres, so the
layout is easy to change and always symmetric: most pieces are added with
mirror=True, which also adds the same piece rotated 180 degrees about the
map centre, giving both teams an identical side.

Axes: +X = east, +Z = south, +Y = up. Team 0 spawns south (z = +55),
team 1 spawns north (z = -55).

Run:  python3 MapSource/gen_arena.py      (from the repo root)
"""
import math, os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT_SCENE = os.path.join(ROOT, "Game", "scenes", "maps", "arena.tscn")
OUT_DOC = os.path.join(ROOT, "Docs", "MAP.md")

# kind -> (material file, surface type used for bullet impact effects)
KINDS = {
    "ground": ("ground", "concrete"),
    "brick": ("brick", "brick"),
    "concrete": ("concrete", "concrete"),
    "plaster": ("plaster", "concrete"),
    "roof": ("roof", "concrete"),
    "ramp": ("ramp", "metal"),
    "metal_blue": ("metal_blue", "metal"),
    "metal_red": ("metal_red", "metal"),
    "metal_green": ("metal_green", "metal"),
    "wood": ("wood", "wood"),
    "barrel_red": ("barrel_red", "metal"),
    "barrel_blue": ("barrel_blue", "metal"),
    "rubber": ("rubber", "wood"),
    "pole": ("pole", "wood"),
    "plaster_pink": ("plaster_pink", "concrete"),
    "plaster_blue": ("plaster_blue", "concrete"),
    "plaster_green": ("plaster_green", "concrete"),
    "sandstone": ("sandstone", "brick"),
    "marble": ("marble", "concrete"),
    "rickshaw_green": ("rickshaw_green", "metal"),
    "rickshaw_yellow": ("rickshaw_yellow", "metal"),
}

boxes = []      # dicts: name kind c(x,y,z centre) s(size) cover visible
ramps = []      # dicts: name a b width
cyls = []       # upright cylinders with collision: name kind c r h cover
decor = []      # visual-only pieces (no collision): see decor_* helpers
spawns = [[], []]        # per team: (x, y, z, yaw_degrees)
sniper_spots = [[], []]  # per team: (x, y, z)
hotspots = []


def box(name, kind, x, y0, z, sx, sy, sz, cover=False, mirror=True, visible=True):
    """A box with its base at height y0, centred on (x, z).
    visible=False makes a collision-only box (decor draws the shape)."""
    boxes.append(dict(name=name, kind=kind, c=(x, y0 + sy / 2.0, z), s=(sx, sy, sz), cover=cover, visible=visible))
    if mirror:
        boxes.append(dict(name=name + "M", kind=kind, c=(-x, y0 + sy / 2.0, -z), s=(sx, sy, sz), cover=cover, visible=visible))


def cyl(name, kind, x, y0, z, radius, height, cover=False, mirror=True):
    """An upright cylinder with collision (barrels, tyres, poles)."""
    cyls.append(dict(name=name, kind=kind, c=(x, y0 + height / 2.0, z), r=radius, h=height, cover=cover))
    if mirror:
        cyls.append(dict(name=name + "M", kind=kind, c=(-x, y0 + height / 2.0, -z), r=radius, h=height, cover=cover))


def _yaw_rows(yaw_deg):
    c, s_ = math.cos(math.radians(yaw_deg)), math.sin(math.radians(yaw_deg))
    return (c, 0, s_, 0, 1, 0, -s_, 0, c)


def decor_box(name, material, x, y, z, sx, sy, sz, yaw=0.0, mirror=True):
    """Visual-only box centred on (x, y, z)."""
    decor.append(dict(name=name, mesh="box", material=material, rows=_yaw_rows(yaw), c=(x, y, z), s=(sx, sy, sz)))
    if mirror:
        decor.append(dict(name=name + "M", mesh="box", material=material, rows=_yaw_rows(yaw + 180), c=(-x, y, -z), s=(sx, sy, sz)))


def decor_cyl(name, material, x, y, z, radius, length, axis="y", mirror=True):
    """Visual-only cylinder whose length runs along the given axis."""
    rows = {"y": (1, 0, 0, 0, 1, 0, 0, 0, 1), "x": (0, 1, 0, -1, 0, 0, 0, 0, 1), "z": (1, 0, 0, 0, 0, -1, 0, 1, 0)}[axis]
    decor.append(dict(name=name, mesh="cyl", material=material, rows=rows, c=(x, y, z), s=(radius, length, 0)))
    if mirror:
        decor.append(dict(name=name + "M", mesh="cyl", material=material, rows=rows, c=(-x, y, -z), s=(radius, length, 0)))


def decor_quad(name, material, x, y, z, w, h, yaw, mirror=True):
    """A flat panel (sign). yaw 0 faces +Z (south), 90 faces +X (east)."""
    decor.append(dict(name=name, mesh="quad", material=material, rows=_yaw_rows(yaw), c=(x, y, z), s=(w, h, 0)))
    if mirror:
        decor.append(dict(name=name + "M", mesh="quad", material=material, rows=_yaw_rows(yaw + 180), c=(-x, y, -z), s=(w, h, 0)))


def wall_x(name, kind, x, z0, z1, h, t=0.4, y0=0.0, mirror=True):
    """A wall running north-south at the given x, from z0 to z1."""
    box(name, kind, x, y0, (z0 + z1) / 2.0, t, h, abs(z1 - z0), mirror=mirror)


def wall_z(name, kind, z, x0, x1, h, t=0.4, y0=0.0, mirror=True):
    """A wall running east-west at the given z, from x0 to x1."""
    box(name, kind, (x0 + x1) / 2.0, y0, z, abs(x1 - x0), h, t, mirror=mirror)


def ramp(name, a, b, width, mirror=True):
    """A walkable slope whose top surface runs from point a (low) to b (high)."""
    ramps.append(dict(name=name, a=a, b=b, width=width))
    if mirror:
        ramps.append(dict(name=name + "M", a=(-a[0], a[1], -a[2]), b=(-b[0], b[1], -b[2]), width=width))


def spawn(team, x, z, mirror=True):
    spawns[team].append((x, 0.05, z, 0.0 if team == 0 else 180.0))
    if mirror:
        other = 1 - team
        spawns[other].append((-x, 0.05, -z, 0.0 if other == 0 else 180.0))


def sniper(x, y, z):
    sniper_spots[0 if z > 0 else 1].append((x, y, z))
    sniper_spots[0 if -z > 0 else 1].append((-x, y, -z))


IDENTITY3 = (1, 0, 0, 0, 1, 0, 0, 0, 1)


def hotspot(x, y, z):
    hotspots.append((x, y, z))
    hotspots.append((-x, y, -z))


# ============================================================== LAYOUT
# ---- Ground and perimeter (180 x 120 m playable: the 120 m yard plus a
# Lahore-style bazaar district on each flank, x 60..90) ----
BAZAAR = 90.0
box("Ground", "ground", 0, -1, 0, 2 * BAZAAR + 2, 1, 122, mirror=False)
box("PerimeterN", "brick", 0, 0, -60.5, 2 * BAZAAR + 2, 6, 1, mirror=False)
box("PerimeterS", "brick", 0, 0, 60.5, 2 * BAZAAR + 2, 6, 1, mirror=False)
box("PerimeterW", "brick", -BAZAAR - 0.5, 0, 0, 1, 9, 120, mirror=False)
box("PerimeterE", "brick", BAZAAR + 0.5, 0, 0, 1, 9, 120, mirror=False)

# ---- Spawn zone (south; the mirror makes the north one) ----
# A 4 m wall at z = 42 with three 6 m exits: west, centre, east.
for i, (x0, x1) in enumerate([(-60, -23), (-17, -3), (3, 17), (23, 60)]):
    wall_z("SpawnWall%d" % i, "brick", 42, x0, x1, 4.0, t=0.6)
# A container behind each exit so nobody can shoot straight into spawn.
box("SpawnShieldC", "metal_blue", 0, 0, 47, 6, 2.6, 2.4, cover=True)
box("SpawnShieldW", "metal_red", -20, 0, 47, 6, 2.6, 2.4, cover=True)
box("SpawnShieldE", "metal_green", 20, 0, 47, 6, 2.6, 2.4, cover=True)
box("SpawnCrateA", "wood", -10, 0, 51, 1.5, 1.2, 1.5, cover=True)
box("SpawnCrateB", "wood", 10, 0, 50, 1.5, 1.5, 1.5, cover=True)
for x in (-21, -15, -9, -3, 3, 9, 15, 21):
    spawn(0, x, 55)
spawn(0, -50, 50)
spawn(0, 50, 50)

# ---- Sniper nest at the end of the centre lane ----
box("Nest", "concrete", 0, 0, 36, 8, 1.2, 4)
box("NestParapet", "concrete", 0, 1.2, 34.2, 8, 0.9, 0.4)
ramp("NestRampW", (-8, 0, 36), (-4, 1.2, 36), 3)
ramp("NestRampE", (8, 0, 36), (4, 1.2, 36), 3)
sniper(0, 1.2, 36.3)

# ---- Central yard: open, with a clear sniper lane along x = 0 ----
box("YardContainerA", "metal_red", -9, 0, 22, 2.4, 2.6, 6, cover=True)
box("YardContainerB", "metal_blue", 10, 0, 26, 6, 2.6, 2.4, cover=True)
box("YardCrateA", "wood", -6, 0, 30, 1.5, 1.5, 1.5, cover=True)
box("YardCrateB", "wood", 6, 0, 31, 1.2, 1.2, 1.2, cover=True)
box("YardCrateC", "wood", -13, 0, 14, 2, 1.2, 2, cover=True)
box("YardCrateD", "wood", 13, 0, 16, 1.5, 1.5, 1.5, cover=True)
box("YardCrateDTop", "wood", 13, 1.5, 16, 1.2, 1.2, 1.2)
box("YardBarrel", "metal_green", -15, 0, 28, 1, 1.2, 1, cover=True)
box("YardCrateE", "wood", 15, 0, 6, 1.6, 1.6, 1.6, cover=True)
box("YardLowWallA", "concrete", -7, 0, 10, 4, 1.1, 0.5, cover=True)
box("YardLowWallB", "concrete", 7, 0, 8, 0.5, 1.1, 4, cover=True)
box("YardBlock", "concrete", 5, 0, 18, 2, 1.4, 1, cover=True)
box("YardCrateF", "wood", -4.6, 0, 18, 1.5, 1.5, 1.5, cover=True)
box("YardCrateG", "wood", 4.6, 0, 12.5, 1.5, 1.2, 1.5, cover=True)
box("Truck", "metal_green", 7, 0, 1, 2.6, 2.8, 7, cover=True, visible=False)

# ---- Walls between the yard and the two flanks ----
wall_x("DividerWS", "brick", -20, 14, 34, 3.5, t=0.5)
wall_x("DividerES", "brick", 20, 14, 34, 3.5, t=0.5)
wall_x("DividerWMid", "brick", -20, -5, 5, 3.5, t=0.5)

# ---- Flank warehouse (west; mirrored to the east) ----
# Footprint x -52..-28, z -16..16. Ground floor 3.2 m high, flat roof on top
# reached by two outside ramps. Doors 2.4 m wide.
H = 3.2
wall_z("WhSouthA", "plaster", 16, -52, -41.2, H)
wall_z("WhSouthB", "plaster", 16, -38.8, -28, H)
wall_z("WhNorthA", "plaster", -16, -52, -48, H)
wall_z("WhNorthB", "plaster", -16, -45.6, -28, H)
wall_x("WhEastA", "plaster", -28, -16, -9, H)
wall_x("WhEastB", "plaster", -28, -7, -1.2, H)
wall_x("WhEastC", "plaster", -28, 1.2, 7, H)
wall_x("WhEastD", "plaster", -28, 9, 16, H)
for i, zc in enumerate((-8, 8)):                      # two windows facing the yard
    box("WhSill%d" % i, "plaster", -28, 0, zc, 0.4, 1.0, 2)
    box("WhLintel%d" % i, "plaster", -28, 2.2, zc, 0.4, 1.0, 2)
wall_x("WhWestA", "plaster", -52, -16, -1.2, H)
wall_x("WhWestB", "plaster", -52, 1.2, 16, H)
wall_z("WhInnerA", "plaster", 5, -52, -43, H)        # inner walls make 3 rooms
wall_z("WhInnerB", "plaster", 5, -40.6, -28, H)
wall_x("WhInnerC", "plaster", -40, -16, -7, H)
wall_x("WhInnerD", "plaster", -40, -4.6, 5, H)
box("WhRoof", "roof", -40, H, 0, 24.4, 0.3, 32.4)
box("WhLandingW", "roof", -53.475, H, -2.5, 2.55, 0.3, 3)
ramp("WhRampW", (-53.5, 0, -15), (-53.5, 3.5, -4), 2.5)
box("WhLandingN", "roof", -41.5, H, -17.475, 3, 0.3, 2.55)
ramp("WhRampN", (-29, 0, -17.5), (-40, 3.5, -17.5), 2.5)
P = 3.5                                               # roof surface height
wall_x("WhParapetE", "plaster", -27.95, -16.2, 16.2, 1.0, t=0.3, y0=P)
wall_z("WhParapetS", "plaster", 16.05, -52.2, -27.8, 1.0, t=0.3, y0=P)
wall_x("WhParapetWA", "plaster", -52.05, -16.2, -4, 1.0, t=0.3, y0=P)
wall_x("WhParapetWB", "plaster", -52.05, -1, 16.2, 1.0, t=0.3, y0=P)
wall_z("WhParapetNA", "plaster", -16.05, -52.2, -43, 1.0, t=0.3, y0=P)
wall_z("WhParapetNB", "plaster", -16.05, -40, -27.8, 1.0, t=0.3, y0=P)
box("WhRoofUnitA", "metal_green", -36, P, -6, 2, 1.2, 1.5)
box("WhRoofUnitB", "metal_green", -46, P, 8, 2, 1.2, 1.5)
box("WhCrateA", "wood", -34, 0, 10, 1.5, 1.2, 1.5, cover=True)
box("WhCrateB", "wood", -46, 0, -10, 1.5, 1.5, 1.5, cover=True)
box("WhCrateC", "wood", -45, 0, 10.5, 1.2, 1.2, 1.2, cover=True)
box("WhLowWall", "concrete", -33, 0, -11, 2, 1.1, 0.5, cover=True)
sniper(-29.3, P, 11)

# ---- Alley between the warehouse and the yard wall ----
box("AlleyLowWall", "concrete", -24, 0, 9, 0.5, 1.1, 3, cover=True)
box("AlleyCrate", "wood", -22, 0, -9, 1.5, 1.5, 1.5, cover=True)

# ---- South-west yard: a small shed and containers (close quarters) ----
S = 3.0
wall_z("ShedNorthA", "brick", 24, -56, -52.2, S)
wall_z("ShedNorthB", "brick", 24, -49.8, -46, S)
wall_z("ShedSouth", "brick", 34, -56, -46, S)
wall_x("ShedWest", "brick", -56, 24, 34, S)
wall_x("ShedEastA", "brick", -46, 24, 27.8, S)
wall_x("ShedEastB", "brick", -46, 30.2, 34, S)
box("ShedRoof", "roof", -51, S, 29, 10.4, 0.3, 10.4)
box("ShedCrate", "wood", -53.5, 0, 31.5, 1.5, 1.2, 1.5, cover=True)
box("SwContainerA", "metal_blue", -36, 0, 24, 2.4, 2.6, 6, cover=True)
box("SwContainerB", "metal_green", -33, 0, 31, 6, 2.6, 2.4, cover=True)
box("SwCrateA", "wood", -24, 0, 22, 1.5, 1.5, 1.5, cover=True)
box("SwCrateB", "wood", -27, 0, 37, 2, 1.2, 2, cover=True)
box("SwCrateC", "wood", -42, 0, 20, 1.5, 1.2, 1.5, cover=True)
box("SwCrateD", "wood", -41, 0, 37, 1.6, 1.6, 1.6, cover=True)
box("SwCrateE", "wood", -56, 0, 20, 1.2, 1.2, 1.2, cover=True)
box("SwLowWall", "concrete", -30, 0, 19, 4, 1.1, 0.5, cover=True)

# ---- North-west yard (its mirror is the south-east yard) ----
box("NwContainerA", "metal_red", -34, 0, -26, 6, 2.6, 2.4, cover=True)
box("NwContainerB", "metal_blue", -46, 0, -31, 2.4, 2.6, 6, cover=True)
box("NwCrateA", "wood", -40, 0, -37, 1.5, 1.5, 1.5, cover=True)
box("NwCrateB", "wood", -26, 0, -31, 1.6, 1.6, 1.6, cover=True)
box("NwCrateC", "wood", -55, 0, -24, 1.5, 1.2, 1.5, cover=True)
box("NwCrateD", "wood", -24, 0, -23, 2, 1.2, 2, cover=True)
box("NwLowWallA", "concrete", -52, 0, -38, 0.5, 1.1, 4, cover=True)
box("NwLowWallB", "concrete", -33, 0, -36, 4, 1.1, 0.5, cover=True)

# ---- Far west alley (behind the warehouse) ----
box("FarCrateA", "wood", -57, 0, 6, 1.5, 1.5, 1.5, cover=True)
box("FarCrateB", "wood", -58, 0, -8, 1.5, 1.5, 1.5, cover=True)

# ---- Bazaar district (west; the mirror builds the east one) ----
# Row A: shops backing onto the old yard (x -60.5..-66) with three gates.
# Street: x -66..-74, a 116 m bazaar lane with rickshaws and carts.
# Row B: deeper buildings (x -74..-86) cut by two galis, with a mosque in the
# middle (courtyard, prayer hall, dome, minarets). Back lane: x -86..-90.
SHOP_MATS = ["plaster", "plaster_pink", "brick", "plaster_blue", "sandstone", "plaster_green", "plaster"]
SHOP_HEIGHTS = [6.5, 8.2, 7.0, 9.6, 7.6, 10.4, 6.8, 8.8]
SIGNS = ["sign_bazaar_0", "sign_bazaar_1", "sign_bazaar_2", "sign_bazaar_3", "sign_bazaar_4", "sign_bazaar_5"]
CLOTHS = ["cloth_red", "cloth_green", "cloth_yellow", "cloth_blue"]
unit_counter = [0]


def shop_units(prefix, x0, x1, z0, z1, front_x, front_yaw):
    """Fills x0..x1, z0..z1 with shop buildings about 6 m wide, each with a
    shutter, a signboard, an awning, a balcony and a water tank."""
    count = max(1, int(round((z1 - z0) / 6.0)))
    width = (z1 - z0) / count
    depth = abs(x1 - x0)
    cx = (x0 + x1) / 2.0
    out = 1.0 if front_x > cx else -1.0
    for i in range(count):
        n = unit_counter[0]
        unit_counter[0] += 1
        zc = z0 + width * (i + 0.5)
        h = SHOP_HEIGHTS[n % len(SHOP_HEIGHTS)]
        mat = SHOP_MATS[n % len(SHOP_MATS)]
        name = "%s%d" % (prefix, i)
        box(name, mat, cx, 0, zc, depth, h, width - 0.04)
        fx = front_x + out * 0.03
        decor_quad(name + "Shutter", "shutter", fx, 1.35, zc, width * 0.62, 2.6, front_yaw)
        decor_quad(name + "Sign", SIGNS[n % len(SIGNS)], fx + out * 0.02, 3.35, zc, width * 0.86, 1.1, front_yaw)
        decor_box(name + "Awning", CLOTHS[n % len(CLOTHS)], front_x + out * 0.75, 2.75, zc, 1.5, 0.05, width * 0.72)
        if h > 7.0:
            decor_box(name + "Balcony", "concrete", front_x + out * 0.55, 4.4, zc, 1.1, 0.16, width * 0.5)
            decor_box(name + "Rail", "pipe", front_x + out * 1.07, 4.95, zc, 0.05, 0.9, width * 0.5)
            decor_quad(name + "Window", "glass", fx, 5.4, zc, width * 0.36, 1.2, front_yaw)
        if n % 2 == 0:
            decor_cyl(name + "Tank", "tank", cx + 0.8, h + 0.65, zc - 0.6, 0.58, 1.3)
        if n % 3 == 1:
            decor_box(name + "Ac", "shutter", fx + out * 0.25, 5.0 if h > 7 else 4.3, zc + width * 0.3, 0.5, 0.45, 0.8)
        if n % 4 == 2:
            decor_box(name + "Lamp", "lamp", fx + out * 0.12, 2.6, zc - width * 0.38, 0.2, 0.14, 0.4)


# Row A (x -60.5 .. -66), gates at z -36..-32, -2..2 and 36..40.
for k, (z0, z1) in enumerate([(-60, -36), (-32, -2), (2, 36), (40, 60)]):
    shop_units("ShopA%d_" % k, -60.5, -66, z0, z1, -66, -90)
for k, zc in enumerate((-34, 0, 38)):                      # gate arches over the openings
    box("GateArchA%d" % k, "sandstone", -63.25, 4.2, zc, 5.5, 1.6, 4.0)
# Row B (x -74 .. -86): galis at z -30..-27.5 and 26..28.5, mosque at -10..10.
for k, (z0, z1) in enumerate([(-60, -30), (-27.5, -10), (10, 26), (28.5, 60)]):
    shop_units("ShopB%d_" % k, -74, -86, z0, z1, -74, 90)

# Mosque: courtyard x -74..-80, prayer hall x -80..-86, z -10..10.
wall_x("MosqueFrontA", "sandstone", -74.3, -10, -1.6, 4.2, t=0.6, mirror=True)
wall_x("MosqueFrontB", "sandstone", -74.3, 1.6, 10, 4.2, t=0.6, mirror=True)
box("MosqueGateTop", "sandstone", -74.3, 3.2, 0, 0.6, 3.6, 3.2)
box("MosqueGateL", "sandstone", -74.3, 0, -2.4, 1.0, 7.2, 1.6)
box("MosqueGateR", "sandstone", -74.3, 0, 2.4, 1.0, 7.2, 1.6)
wall_z("MosqueSideN", "sandstone", -10, -74, -86, 4.2, t=0.6)
wall_z("MosqueSideS", "sandstone", 10, -74, -86, 4.2, t=0.6)
for k, (z0, z1) in enumerate([(-8, -5.5), (-3.5, -1.1), (1.1, 3.5), (5.5, 8)]):
    wall_x("HallFront%d" % k, "marble", -80, z0, z1, 6.0, t=0.6)
for k, zc in enumerate((-4.5, 0, 4.5)):
    box("HallArch%d" % k, "marble", -80, 3.0, zc, 0.6, 3.0, 2.2 if zc else 2.4)
wall_x("HallBack", "marble", -86, -8, 8, 6.0, t=0.6)
wall_z("HallSideN", "marble", -8, -80, -86, 6.0, t=0.6)
wall_z("HallSideS", "marble", 8, -80, -86, 6.0, t=0.6)
box("HallRoof", "marble", -83, 6.0, 0, 6.6, 0.4, 16.6)
box("MosquePool", "marble", -77, 0, 0, 2.6, 0.5, 4.0, cover=True)
cyl("MinaretN", "sandstone", -75.2, 0, -9.0, 0.75, 13.0)
cyl("MinaretS", "sandstone", -75.2, 0, 9.0, 0.75, 13.0)
decor.append(dict(name="Dome", mesh="dome", material="marble", rows=IDENTITY3, c=(-83, 6.4, 0), s=(3.3, 4.2, 0)))
decor.append(dict(name="DomeM", mesh="dome", material="marble", rows=IDENTITY3, c=(83, 6.4, 0), s=(3.3, 4.2, 0)))
for k, zc in enumerate((-5.6, 5.6)):
    decor.append(dict(name="DomeSmall%d" % k, mesh="dome", material="marble", rows=IDENTITY3, c=(-83, 6.4, zc), s=(1.4, 1.9, 0)))
    decor.append(dict(name="DomeSmall%dM" % k, mesh="dome", material="marble", rows=IDENTITY3, c=(83, 6.4, -zc), s=(1.4, 1.9, 0)))
for k, zc in enumerate((-9.0, 9.0)):
    decor_cyl("MinaretBalcony%d" % k, "marble", -75.2, 9.8, zc, 1.05, 0.35)
    decor_cyl("MinaretKiosk%d" % k, "marble", -75.2, 13.6, zc, 0.6, 1.2)
    decor.append(dict(name="MinaretDome%d" % k, mesh="dome", material="marble", rows=IDENTITY3, c=(-75.2, 14.2, zc), s=(0.68, 1.0, 0)))
    decor.append(dict(name="MinaretDome%dM" % k, mesh="dome", material="marble", rows=IDENTITY3, c=(75.2, 14.2, -zc), s=(0.68, 1.0, 0)))
decor_quad("MosqueSign", "sign_bazaar_mosque", -73.97, 5.3, 0, 3.0, 1.0, 90)
decor_box("MosqueLampL", "lamp", -73.9, 3.4, -1.9, 0.2, 0.14, 0.4)
decor_box("MosqueLampR", "lamp", -73.9, 3.4, 1.9, 0.2, 0.14, 0.4)


def rickshaw(name, x, z, yaw_deg, color):
    """Auto-rickshaw: a collision box plus a drawn body, canopy and wheels."""
    along_z = abs(math.sin(math.radians(yaw_deg))) < 0.5
    sx, sz = (1.4, 2.7) if along_z else (2.7, 1.4)
    box(name, color, x, 0, z, sx, 1.75, sz, cover=True, visible=False)
    decor_box(name + "Body", color, x, 0.85, z, 1.3, 0.62, 2.5, yaw=yaw_deg)
    decor_box(name + "Canopy", "tank", x, 1.5, z + 0.15 * (1 if along_z else 0), 1.36, 0.08, 1.9, yaw=yaw_deg)
    decor_box(name + "Back", "tank", x, 1.15, z + (0.9 if along_z else 0), 1.3, 0.7, 0.08, yaw=yaw_deg)
    decor_box(name + "Front", color, x, 1.2, z - (1.15 if along_z else 0), 0.9, 0.62, 0.12, yaw=yaw_deg)
    decor_quad(name + "Glass", "glass", x, 1.35, z - (1.22 if along_z else 0), 0.8, 0.4, 180 if along_z else 90)
    for k, (wx, wz) in enumerate(((0.0, -1.05), (-0.6, 0.75), (0.6, 0.75))):
        decor_cyl("%sWheel%d" % (name, k), "rubber", x + wx, 0.24, z + wz, 0.24, 0.16, axis="x")


def cart(name, x, z, fruit):
    """Rehri fruit cart: low wooden bed with a heap of fruit."""
    box(name, "wood", x, 0, z, 1.1, 0.9, 2.1, cover=True)
    for k in range(6):
        decor_box("%sFruit%d" % (name, k), fruit, x - 0.25 + 0.5 * (k % 2), 0.98 + 0.04 * (k % 3), z - 0.75 + 0.3 * (k // 2) * 1.6, 0.45, 0.16, 0.42)
    decor_cyl(name + "WheelL", "rubber", x - 0.62, 0.32, z, 0.32, 0.08, axis="x")
    decor_cyl(name + "WheelR", "rubber", x + 0.62, 0.32, z, 0.32, 0.08, axis="x")


rickshaw("RickshawA", -67.0, -46.0, 0, "rickshaw_green")
rickshaw("RickshawB", -73.1, 13.0, 0, "rickshaw_yellow")
rickshaw("RickshawC", -67.0, 50.0, 0, "rickshaw_green")
cart("CartA", -72.9, -22.0, "fruit_orange")
cart("CartB", -66.9, -8.0, "fruit_green")
cart("CartC", -72.9, 31.0, "fruit_orange")
box("ChaiCounter", "wood", -66.6, 0, 24.0, 1.0, 1.05, 2.6, cover=True)
box("ChaiBench", "wood", -67.6, 0, 24.0, 0.5, 0.45, 2.4)
decor_cyl("ChaiPot", "pipe", -66.6, 1.2, 23.6, 0.18, 0.3)
box("CrateStackA", "wood", -73.2, 0, -38.0, 1.4, 1.4, 1.4, cover=True)
box("CrateStackB", "wood", -66.7, 0, 6.5, 1.2, 1.2, 1.2, cover=True)
box("SackPile", "plaster", -73.3, 0, 42.0, 1.2, 0.8, 2.0, cover=True)
for k, pz in enumerate((-52.0, -26.0, 4.5, 30.0, 54.0)):
    cyl("StreetPole%d" % k, "pole", -66.5, 0, pz, 0.12, 7.4)
for k, (z0, dz, y) in enumerate(((-55, 6, 6.6), (-40, -5, 6.3), (-24, 7, 6.9), (-9, -4, 6.5), (6, 6, 6.8), (19, -6, 6.4), (33, 5, 6.7), (47, -7, 6.5))):
    length = math.hypot(8.0, dz)
    yaw = math.degrees(math.atan2(dz, 8.0))
    decor_box("StreetWire%d" % k, "rubber", -70.0, y, z0 + dz / 2.0, 8.0 * 1.0 / math.cos(math.radians(yaw)), 0.03, 0.03, yaw=-yaw)
    decor_box("StreetWireB%d" % k, "rubber", -70.0, y - 0.35, z0 + dz / 2.0 + 0.5, 8.0 * 1.0 / math.cos(math.radians(yaw)), 0.03, 0.03, yaw=-yaw)
decor_box("Banner", "cloth_green", -70.0, 5.2, -14.0, 7.6, 0.9, 0.04)
decor_quad("BannerText", "sign_bazaar_banner", -70.0, 5.2, -14.03, 7.4, 0.8, 180, mirror=True)
# Back lane clutter
box("LaneCrateA", "wood", -88.4, 0, -44.0, 1.4, 1.2, 1.4, cover=True)
box("LaneCrateB", "wood", -87.8, 0, 18.0, 1.5, 1.5, 1.5, cover=True)
cyl("LaneBarrel", "barrel_blue", -88.6, 0, -12.0, 0.3, 0.9, cover=True)

hotspot(-70, 0, -18)
hotspot(-70, 0, 22)
hotspot(-77.5, 0, 4)
hotspot(-88, 0, -36)
hotspot(-88, 0, 40)

# ================================================= SET DRESSING
# ---- A decorated cargo truck (drawn here; its collision is the "Truck" box) ----
TX, TZ = 7.0, 1.0
decor_box("TruckChassis", "rubber", TX, 0.72, TZ, 2.2, 0.3, 6.8)
decor_box("TruckCargo", "truck_green", TX, 1.9, TZ + 1.0, 2.5, 2.0, 4.7)
decor_box("TruckCab", "barrel_red", TX, 1.72, TZ - 2.55, 2.3, 1.7, 1.7)
decor_box("TruckCrown", "barrel_red", TX, 3.0, TZ - 1.75, 2.5, 0.9, 0.12)
decor_quad("TruckCrownArt", "truck_art", TX, 3.0, TZ - 1.82, 2.4, 0.8, 180)
decor_quad("TruckArtE", "truck_art", TX + 1.26, 1.9, TZ + 1.0, 4.5, 1.8, 90)
decor_quad("TruckArtW", "truck_art", TX - 1.26, 1.9, TZ + 1.0, 4.5, 1.8, -90)
decor_quad("TruckWindshield", "glass", TX, 2.05, TZ - 3.41, 2.0, 0.75, 180)
for i, wz in enumerate((-2.5, 1.7, 2.9)):
    for side in (-1, 1):
        decor_cyl("TruckWheel%d%s" % (i, "L" if side < 0 else "R"), "rubber", TX + side * 1.12, 0.5, TZ + wz, 0.5, 0.36, axis="x")

# ---- Door lintels (doors become 2.5 m openings instead of full-height gaps) ----
box("WhLintelS", "plaster", -40, 2.5, 16, 2.4, 0.7, 0.4)
box("WhLintelN", "plaster", -46.8, 2.5, -16, 2.4, 0.7, 0.4)
box("WhLintelE", "plaster", -28, 2.5, 0, 0.4, 0.7, 2.4)
box("WhLintelW", "plaster", -52, 2.5, 0, 0.4, 0.7, 2.4)
box("WhLintelInA", "plaster", -41.8, 2.5, 5, 2.4, 0.7, 0.4)
box("WhLintelInB", "plaster", -40, 2.5, -5.8, 0.4, 0.7, 2.4)
box("ShedLintelN", "brick", -51, 2.4, 24, 2.4, 0.6, 0.4)
box("ShedLintelE", "brick", -46, 2.4, 29, 0.4, 0.6, 2.4)

# ---- Signs ----
decor_quad("SignGodown", "sign_godown", -27.78, 2.15, 4.1, 3.2, 1.6, 90)
decor_quad("SignWorkshop", "sign_workshop", -53.9, 2.0, 23.78, 2.6, 1.3, 180)
decor_quad("SignDangerA", "sign_danger", -19.72, 2.1, 24, 1.8, 0.9, 90)
decor_quad("SignDangerB", "sign_danger", 10, 2.4, 41.68, 1.8, 0.9, 180)

# ---- Pipes, awnings and lamps on the buildings ----
decor_cyl("WhPipeW", "pipe", -52.32, 2.75, 5.5, 0.08, 20, axis="z")
decor_cyl("WhDrainA", "pipe", -27.72, 1.6, 15.6, 0.07, 3.2)
decor_cyl("WhDrainB", "pipe", -27.72, 1.6, -15.6, 0.07, 3.2)
decor_cyl("WhDrainC", "pipe", -40, 1.6, 16.28, 0.07, 3.2)
decor_box("WhAwningS", "awning", -40, 2.75, 16.9, 3.2, 0.06, 1.5)
decor_box("WhAwningE", "awning", -27.1, 2.75, 0, 1.5, 0.06, 3.2)
decor_box("ShedAwning", "awning", -45.2, 2.6, 29, 1.4, 0.06, 3.0)
decor_box("LampWhS", "lamp", -40, 2.95, 16.3, 0.4, 0.14, 0.2)
decor_box("LampWhE", "lamp", -27.7, 2.95, 0, 0.2, 0.14, 0.4)
decor_box("LampShed", "lamp", -45.7, 2.75, 29, 0.2, 0.14, 0.4)
decor_box("LampNest", "lamp", 0, 4.3, 41.6, 0.5, 0.14, 0.2)

# ---- Power poles and wires along the yard walls ----
for i, pz in enumerate((34.7, 13.3, 5.6)):
    cyl("PoleW%d" % i, "pole", -20, 0, pz, 0.13, 7.0)
    decor_box("PoleArmW%d" % i, "pole", -20, 6.6, pz, 1.3, 0.1, 0.1)
for a, b in ((34.7, 13.3), (13.3, 5.6), (5.6, -5.6)):
    for off in (-0.55, 0.55):
        decor_box("WireW%d%d" % (int(a), int(off * 10 + 10)), "rubber", -20 + off, 6.62, (a + b) / 2, 0.025, 0.025, abs(a - b))

# ---- Barrels, pallets and tyres: small cover that makes the yard feel used ----
BARRELS = [(17.2, 22.0), (17.9, 22.5), (17.3, 23.0), (-17.6, 8.0), (-17.5, 8.8), (-23.0, 30.0),
           (-22.3, 30.5), (-44.0, -22.0), (-44.7, -22.5), (-30.0, 39.5), (-58.4, 30.0), (-58.3, 30.8),
           (-50.6, 14.4), (-30.0, -14.2), (-12.0, 33.0), (3.6, 33.2)]
for i, (bx, bz) in enumerate(BARRELS):
    cyl("Barrel%d" % i, "barrel_red" if i % 3 else "barrel_blue", bx, 0, bz, 0.29, 0.88, cover=(i % 2 == 0))
for i, (px, pz, n) in enumerate([(12.0, 34.0, 3), (-38.0, -21.5, 2), (-25.0, 14.5, 3), (-55.0, 38.0, 2), (-35.0, -8.0, 2)]):
    for k in range(n):
        box("Pallet%d_%d" % (i, k), "wood", px, k * 0.16, pz, 1.2, 0.14, 1.0)
for i, (tx, tz) in enumerate([(10.4, 4.0), (-47.6, 21.6), (-21.5, -16.0)]):
    for k in range(3):
        cyl("Tyre%d_%d" % (i, k), "rubber", tx, k * 0.24, tz, 0.42, 0.24)

# ---- Objectives the bots roam between ----
hotspot(-12, 0, 6)
hotspot(9, 0, 20)
hotspot(0, 0, 21)
hotspot(-24, 0, 0)
hotspot(-34, 0, -3)
hotspot(-40, 0, 10)
hotspot(-41, 0, 28)
hotspot(-36, P, 4)
hotspot(-56, 0, 12)
hotspot(-22.5, 0, -29)


# ========================================================== VALIDATION
def footprint(b):
    (x, y, z), (sx, sy, sz) = b["c"], b["s"]
    return x - sx / 2, x + sx / 2, z - sz / 2, z + sz / 2, y - sy / 2, y + sy / 2


def blocked(x, z, margin=0.45, y_low=0.1, y_high=1.7):
    for b in boxes:
        if b["name"] == "Ground":
            continue
        x0, x1, z0, z1, y0, y1 = footprint(b)
        if y1 < y_low or y0 > y_high:
            continue
        if x0 - margin < x < x1 + margin and z0 - margin < z < z1 + margin:
            return True
    for r in ramps:
        ax, ay, az = r["a"]; bx, by, bz = r["b"]
        w = r["width"] / 2 + margin
        if min(ax, bx) - w < x < max(ax, bx) + w and min(az, bz) - w < z < max(az, bz) + w:
            return True
    for c in cyls:
        if math.hypot(x - c["c"][0], z - c["c"][2]) < c["r"] + margin:
            return True
    return False


cover_points = []
for b in boxes:
    if not b["cover"]:
        continue
    x0, x1, z0, z1, y0, y1 = footprint(b)
    if abs(y0) > 0.01:
        continue
    cx, cz = b["c"][0], b["c"][2]
    for px, pz in ((x0 - 0.9, cz), (x1 + 0.9, cz), (cx, z0 - 0.9), (cx, z1 + 0.9)):
        if abs(px) < BAZAAR - 2 and abs(pz) < 58 and not blocked(px, pz):
            cover_points.append((round(px, 2), 0.0, round(pz, 2)))

for c in cyls:                       # barrels give two cover points each
    if c["cover"]:
        cx, cz = c["c"][0], c["c"][2]
        for px, pz in ((cx - 0.9, cz), (cx + 0.9, cz), (cx, cz - 0.9), (cx, cz + 0.9)):
            if abs(px) < BAZAAR - 2 and abs(pz) < 58 and not blocked(px, pz):
                cover_points.append((round(px, 2), 0.0, round(pz, 2)))

for team in (0, 1):
    for (x, y, z, yaw) in spawns[team]:
        assert not blocked(x, z), "spawn inside geometry: %s" % ((x, z),)
for (x, y, z) in hotspots:
    if y < 1:
        assert not blocked(x, z), "hotspot inside geometry: %s" % ((x, z),)


# ============================================================== OUTPUT
def fmt(v):
    s = "%.4f" % v
    s = s.rstrip("0").rstrip(".")
    return "0" if s in ("-0", "") else s


def xform(basis_rows, origin):
    return "Transform3D(" + ", ".join(fmt(v) for v in list(basis_rows) + list(origin)) + ")"


IDENTITY = (1, 0, 0, 0, 1, 0, 0, 0, 1)


def ramp_transform(r):
    ax, ay, az = r["a"]; bx, by, bz = r["b"]
    f = (bx - ax, by - ay, bz - az)
    length = math.sqrt(sum(c * c for c in f))
    f = tuple(c / length for c in f)
    up = (0.0, 1.0, 0.0)
    rgt = (f[1] * up[2] - f[2] * up[1], f[2] * up[0] - f[0] * up[2], f[0] * up[1] - f[1] * up[0])
    n = math.sqrt(sum(c * c for c in rgt)); rgt = tuple(c / n for c in rgt)
    u = (rgt[1] * f[2] - rgt[2] * f[1], rgt[2] * f[0] - rgt[0] * f[2], rgt[0] * f[1] - rgt[1] * f[0])
    zax = (-f[0], -f[1], -f[2])
    thick = 0.3
    centre = tuple((a + b) / 2 - uu * thick / 2 for a, b, uu in zip(r["a"], r["b"], u))
    rows = (rgt[0], u[0], zax[0], rgt[1], u[1], zax[1], rgt[2], u[2], zax[2])
    return rows, centre, (r["width"], thick, length)


def write_scene():
    subs = []            # sub_resource text blocks
    sub_ids = {}
    def sub(kind, key, body):
        """Returns the id of a shared mesh/shape, creating it on first use."""
        k = (kind,) + tuple(round(v, 4) for v in key)
        if k not in sub_ids:
            sub_ids[k] = "%s_%d" % (kind, len(sub_ids))
            subs.append('[sub_resource type="%s" id="%s"]\n%s\n' % (body[0], sub_ids[k], body[1]))
        return sub_ids[k]

    def box_mesh(size):
        vec = "Vector3(%s, %s, %s)" % tuple(fmt(v) for v in size)
        return sub("boxmesh", size, ("BoxMesh", "size = " + vec))

    def box_shape(size):
        vec = "Vector3(%s, %s, %s)" % tuple(fmt(v) for v in size)
        return sub("boxshape", size, ("BoxShape3D", "size = " + vec))

    def cyl_mesh(radius, height):
        return sub("cylmesh", (radius, height), ("CylinderMesh",
                   "top_radius = %s\nbottom_radius = %s\nheight = %s\nradial_segments = 14\nrings = 1"
                   % (fmt(radius), fmt(radius), fmt(height))))

    def cyl_shape(radius, height):
        return sub("cylshape", (radius, height), ("CylinderShape3D",
                   "height = %s\nradius = %s" % (fmt(height), fmt(radius))))

    def quad_mesh(w, h):
        return sub("quadmesh", (w, h), ("QuadMesh", "size = Vector2(%s, %s)" % (fmt(w), fmt(h))))

    materials = set()
    nodes = []
    def add_body(name, kind, transform, mesh_id, shape_id):
        material, surface = KINDS[kind]
        nodes.append('[node name="%s" type="StaticBody3D" parent="Navigation"]\n'
                     'transform = %s\nmetadata/surface = "%s"\n' % (name, transform, surface))
        if mesh_id:
            materials.add(material)
            nodes.append('[node name="Mesh" type="MeshInstance3D" parent="Navigation/%s"]\n'
                         'mesh = SubResource("%s")\n'
                         'surface_material_override/0 = ExtResource("m_%s")\n' % (name, mesh_id, material))
        nodes.append('[node name="Shape" type="CollisionShape3D" parent="Navigation/%s"]\n'
                     'shape = SubResource("%s")\n' % (name, shape_id))

    used = {}
    def unique(name):
        used[name] = used.get(name, 0) + 1
        return name if used[name] == 1 else "%s%d" % (name, used[name])

    for b in boxes:
        add_body(unique(b["name"]), b["kind"], xform(IDENTITY, b["c"]),
                 box_mesh(b["s"]) if b["visible"] else None, box_shape(b["s"]))
    for r in ramps:
        rows, centre, size = ramp_transform(r)
        add_body(unique(r["name"]), "ramp", xform(rows, centre), box_mesh(size), box_shape(size))
    for c in cyls:
        add_body(unique(c["name"]), c["kind"], xform(IDENTITY, c["c"]),
                 cyl_mesh(c["r"], c["h"]), cyl_shape(c["r"], c["h"]))

    decor_nodes = ['[node name="Decor" type="Node3D" parent="."]\n']
    for d in decor:
        if d["mesh"] == "box":
            mesh_id = box_mesh(d["s"])
        elif d["mesh"] in ("cyl", "dome"):
            mesh_id = cyl_mesh(d["s"][0], d["s"][1])
        else:
            mesh_id = quad_mesh(d["s"][0], d["s"][1])
        materials.add(d["material"])
        decor_nodes.append('[node name="%s" type="MeshInstance3D" parent="Decor"]\n'
                           'transform = %s\nmesh = SubResource("%s")\n'
                           'surface_material_override/0 = ExtResource("m_%s")\n'
                           % (unique(d["name"]), xform(d["rows"], d["c"]), mesh_id, d["material"]))

    out = []
    out.append("[gd_scene load_steps=%d format=3]\n" % (len(materials) + len(subs) + 1))
    for m in sorted(materials):
        out.append('[ext_resource type="Material" path="res://assets/materials/%s.tres" id="m_%s"]' % (m, m))
    out.append("")
    out.extend(subs)
    out.append('[node name="Arena" type="Node3D"]\n')
    out.append('[node name="Navigation" type="NavigationRegion3D" parent="."]\n')
    out.extend(nodes)
    out.extend(decor_nodes)

    def packed(points):
        return "PackedVector3Array(" + ", ".join(fmt(v) for p in points for v in p) + ")"

    out.append('[node name="Markers" type="Node3D" parent="."]\n'
               'metadata/cover_points = %s\nmetadata/hotspots = %s\n'
               % (packed(cover_points), packed(hotspots)))
    for team in (0, 1):
        for i, (x, y, z, yaw) in enumerate(spawns[team]):
            out.append('[node name="Spawn%d_%d" type="Marker3D" parent="Markers" groups=["spawn_team_%d"]]\n'
                       'transform = %s\n' % (team, i, team, xform(_yaw_rows(yaw), (x, y, z))))
        for i, p in enumerate(sniper_spots[team]):
            out.append('[node name="Sniper%d_%d" type="Marker3D" parent="Markers" groups=["sniper_spot_%d"]]\n'
                       'transform = %s\n' % (team, i, team, xform(IDENTITY, p)))
    os.makedirs(os.path.dirname(OUT_SCENE), exist_ok=True)
    with open(OUT_SCENE, "w", newline="\n") as fh:
        fh.write("\n".join(out))


def ascii_map(cell=2.0):
    n = int(120 / cell)
    grid = [["." for _ in range(n)] for _ in range(n)]
    def paint(x0, x1, z0, z1, ch):
        for iz in range(n):
            for ix in range(n):
                cx = -60 + (ix + 0.5) * cell; cz = -60 + (iz + 0.5) * cell
                if x0 - 0.01 <= cx <= x1 + 0.01 and z0 - 0.01 <= cz <= z1 + 0.01:
                    grid[iz][ix] = ch
    def mark(x, z, ch):
        ix = min(n - 1, max(0, int((x + 60) / cell))); iz = min(n - 1, max(0, int((z + 60) / cell)))
        grid[iz][ix] = ch
    order = {"roof": 0, "concrete": 1, "wood": 2, "metal_blue": 3, "metal_red": 3, "metal_green": 3,
             "brick": 4, "plaster": 4}
    for b in sorted(boxes, key=lambda b: order.get(b["kind"], 0)):
        if b["name"] in ("Ground",) or b["name"].startswith("Perimeter") or "Lintel" in b["name"] \
                or b["name"].startswith("Pallet"):
            continue
        x0, x1, z0, z1, y0, y1 = footprint(b)
        k = b["kind"]
        # widen thin walls so they show up at 2 m per character
        if x1 - x0 < cell: x0, x1 = (x0 + x1) / 2 - cell / 2, (x0 + x1) / 2 + cell / 2
        if z1 - z0 < cell: z0, z1 = (z0 + z1) / 2 - cell / 2, (z0 + z1) / 2 + cell / 2
        ch = {"roof": "r", "concrete": "o", "wood": "c", "brick": "#", "plaster": "#"}.get(k, "C")
        if y0 > 3.4: continue
        paint(x0, x1, z0, z1, ch)
    for r in ramps:
        ax, _, az = r["a"]; bx, _, bz = r["b"]; w = r["width"] / 2
        paint(min(ax, bx) - (w if ax == bx else 0), max(ax, bx) + (w if ax == bx else 0),
              min(az, bz) - (w if az == bz else 0), max(az, bz) + (w if az == bz else 0), "/")
    for c in cyls:
        mark(c["c"][0], c["c"][2], "|" if c["kind"] == "pole" else "b")
    for team in (0, 1):
        for (x, y, z, yaw) in spawns[team]: mark(x, z, "A" if team == 0 else "B")
        for (x, y, z) in sniper_spots[team]: mark(x, z, "S")
    return "\n".join("".join(row) for row in grid)


def write_doc():
    text = """# Arena map (gray-box)

Generated by `MapSource/gen_arena.py`. Do not edit this file by hand: change
the generator and run it again.

- Size: 120 x 120 m, walled. 1 character below = 2 x 2 m. North is up.
- Team B (index 1) spawns at the top (north), team A (index 0) at the bottom.
- The layout is point-symmetric (rotate 180 degrees and it is identical),
  so both teams get exactly the same map.

```
%s
```

Legend: `#` wall, `r` flat roof you can stand on (over a building),
`C` shipping container / truck (2.6 m, full cover), `c` wooden crate,
`o` concrete block, low wall or platform, `b` barrels / tyres,
`|` power pole, `/` ramp, `A`/`B` spawn points,
`S` sniper spot, `.` open ground.

## Areas and dimensions

| Area | Position (x, z) | Size | Notes |
|---|---|---|---|
| Whole arena | -60..60, -60..60 | 120 x 120 m | 6 m perimeter wall |
| Spawn zone (each team) | -60..60, 42..60 | 120 x 18 m | 4 m wall with three 6 m exits (west, centre, east), a container behind each exit blocks the view in |
| Sniper nest (each team) | -4..4, 34..38 | 8 x 4 m, 1.2 m high | Ramps at both ends, 0.9 m parapet facing the lane |
| Sniper lane | -2.5..2.5, -34..34 | 5 x 68 m | The only long open sight line; nest to nest |
| Central yard | -20..20, -34..34 | 40 x 68 m | Crates, low walls, 2 containers and a truck per half; cover every 5-8 m |
| Yard / flank walls | x = -20 and x = 20 | 3.5 m high | Gaps at z 5..14 and 34..42 (and mirrored) link the yard to the flanks |
| Flank alley (each side) | -28..-20, -34..34 | 8 x 68 m | Between the warehouse and the yard wall |
| Warehouse (each side) | -52..-28, -16..16 | 24 x 32 m, 3.2 m ceiling | 3 rooms, 4 doors (2.4 m), 2 windows onto the alley |
| Warehouse roof | same footprint | 24 x 32 m at 3.5 m | 1 m parapet; reached by two outside ramps (west side and north side) |
| Far alley (each side) | -60..-52, -42..42 | 8 x 84 m | Behind the warehouse; hidden long flank |
| Shed (each team side) | -56..-46, 24..34 | 10 x 10 m, 3 m ceiling | 2 doors; shotgun range |
| Container yards | corners between spawn and warehouse | about 30 x 22 m | Containers and crates for SMG fights |

(Positions are for the west / south copy; the other copy is the same thing
rotated 180 degrees.)

## Routes between the spawns (3 lanes, each with branches)

1. **Centre**: centre exit, around the sniper nest, through the yard cover.
2. **West flank**: west exit, container yard, then the alley, through the
   warehouse, over its roof, or round the far alley behind it.
3. **East flank**: the same on the other side.

## Counts

- Boxes: %d, ramps: %d, barrels/tyres/poles: %d, decoration pieces: %d
- Spawn points: %d per team
- Cover points for bots: %d
- Bot objectives: %d
""" % (ascii_map(), len(boxes), len(ramps), len(cyls), len(decor), len(spawns[0]), len(cover_points), len(hotspots))
    with open(OUT_DOC, "w", newline="\n") as fh:
        fh.write(text)


# ======================================================== UNITY EXPORT
# The Unity version reads the same layout from JSON. Unity is left-handed
# with +Z forward, so every position has its Z flipped and every rotation
# matrix M becomes F*M*F with F = diag(1, 1, -1).
OUT_UNITY = os.path.join(ROOT, "Unity", "Assets", "ShadowArena", "Resources", "Data", "map.json")


def _unity_pos(p):
    return [round(p[0], 4), round(p[1], 4), round(-p[2], 4)]


def _unity_quat(rows):
    m = [[rows[0], rows[1], rows[2]], [rows[3], rows[4], rows[5]], [rows[6], rows[7], rows[8]]]
    f = [1, 1, -1]
    m = [[m[i][j] * f[i] * f[j] for j in range(3)] for i in range(3)]
    trace = m[0][0] + m[1][1] + m[2][2]
    if trace > 0:
        s4 = math.sqrt(trace + 1.0) * 2
        w = 0.25 * s4; x = (m[2][1] - m[1][2]) / s4; y = (m[0][2] - m[2][0]) / s4; z = (m[1][0] - m[0][1]) / s4
    elif m[0][0] > m[1][1] and m[0][0] > m[2][2]:
        s4 = math.sqrt(1.0 + m[0][0] - m[1][1] - m[2][2]) * 2
        w = (m[2][1] - m[1][2]) / s4; x = 0.25 * s4; y = (m[0][1] + m[1][0]) / s4; z = (m[0][2] + m[2][0]) / s4
    elif m[1][1] > m[2][2]:
        s4 = math.sqrt(1.0 + m[1][1] - m[0][0] - m[2][2]) * 2
        w = (m[0][2] - m[2][0]) / s4; x = (m[0][1] + m[1][0]) / s4; y = 0.25 * s4; z = (m[1][2] + m[2][1]) / s4
    else:
        s4 = math.sqrt(1.0 + m[2][2] - m[0][0] - m[1][1]) * 2
        w = (m[1][0] - m[0][1]) / s4; x = (m[0][2] + m[2][0]) / s4; y = (m[1][2] + m[2][1]) / s4; z = 0.25 * s4
    return [round(x, 5), round(y, 5), round(z, 5), round(w, 5)]


def write_unity_json():
    import json
    data = {"boxes": [], "ramps": [], "cyls": [], "decor": [], "spawns": [[], []], "snipers": [[], []],
            "cover": [], "hotspots": []}
    for b in boxes:
        material, surface = KINDS[b["kind"]]
        data["boxes"].append({"n": b["name"], "m": material, "surf": surface, "c": _unity_pos(b["c"]),
                              "s": [round(v, 4) for v in b["s"]], "v": b["visible"]})
    for r in ramps:
        rows, centre, size = ramp_transform(r)
        data["ramps"].append({"n": r["name"], "m": "ramp", "surf": "metal", "c": _unity_pos(centre),
                              "q": _unity_quat(rows), "s": [round(v, 4) for v in size]})
    for c in cyls:
        material, surface = KINDS[c["kind"]]
        data["cyls"].append({"n": c["name"], "m": material, "surf": surface, "c": _unity_pos(c["c"]),
                             "r": c["r"], "h": c["h"]})
    for d in decor:
        data["decor"].append({"n": d["name"], "mesh": d["mesh"], "m": d["material"], "c": _unity_pos(d["c"]),
                              "q": _unity_quat(d["rows"]), "s": [round(v, 4) for v in d["s"]]})
    for team in (0, 1):
        for (x, y, z, yaw) in spawns[team]:
            data["spawns"][team].append(_unity_pos((x, y, z)) + [(-yaw) % 360.0])
        for p in sniper_spots[team]:
            data["snipers"][team].append(_unity_pos(p))
    data["cover"] = [_unity_pos(p) for p in cover_points]
    data["hotspots"] = [_unity_pos(p) for p in hotspots]
    # Two drivable sedans, one in each bazaar street (generic models, no real badges).
    data["vehicles"] = [
        {"model": "Sedan_A", "name": "Sedan (Corolla-style)", "plate": "plate_a", "paint": [0.93, 0.93, 0.91],
         "c": _unity_pos((-70.0, 0.0, 34.0)), "yaw": 0.0},
        {"model": "Sedan_B", "name": "Sport sedan (Civic-style)", "plate": "plate_b", "paint": [0.62, 0.03, 0.05],
         "c": _unity_pos((70.0, 0.0, -34.0)), "yaw": 180.0},
    ]
    os.makedirs(os.path.dirname(OUT_UNITY), exist_ok=True)
    with open(OUT_UNITY, "w", newline="\n") as fh:
        json.dump(data, fh, separators=(",", ":"))


write_unity_json()


# The Godot scene and doc are no longer regenerated: the Godot build keeps the
# original 120 m map, and the Unity build reads map.json.
# write_scene()
# write_doc()
print("boxes", len(boxes), "ramps", len(ramps), "cover", len(cover_points),
      "spawns", len(spawns[0]), len(spawns[1]), "hotspots", len(hotspots))
