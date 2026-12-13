"""Draws the game's UI icons: white silhouettes the UI tints at runtime.

Usage (from the repository root):  python tools/make_icons.py
Writes Assets/_Project/Resources/Icons/<name>.png (256 x 256). Shapes are authored on a 256-unit grid
and rendered 4x larger, then downsampled, so edges stay smooth.
"""
import math
import os
from PIL import Image, ImageDraw

OUT = os.path.join("Assets", "_Project", "Resources", "Icons")
S = 4          # supersampling
N = 256        # output size


class Icon:
    def __init__(self):
        self.img = Image.new("L", (N * S, N * S), 0)
        self.d = ImageDraw.Draw(self.img)

    @staticmethod
    def _p(points):
        return [(x * S, y * S) for x, y in points]

    def poly(self, pts, on=True):
        self.d.polygon(self._p(pts), fill=255 if on else 0)

    def rect(self, x0, y0, x1, y1, r=0, on=True, width=None):
        box = [x0 * S, y0 * S, x1 * S, y1 * S]
        if width:
            self.d.rounded_rectangle(box, radius=r * S, outline=255 if on else 0, width=width * S)
        else:
            self.d.rounded_rectangle(box, radius=r * S, fill=255 if on else 0)

    def circle(self, cx, cy, r, on=True, width=None):
        box = [(cx - r) * S, (cy - r) * S, (cx + r) * S, (cy + r) * S]
        if width:
            self.d.ellipse(box, outline=255 if on else 0, width=width * S)
        else:
            self.d.ellipse(box, fill=255 if on else 0)

    def ellipse(self, cx, cy, rx, ry, on=True):
        self.d.ellipse([(cx - rx) * S, (cy - ry) * S, (cx + rx) * S, (cy + ry) * S], fill=255 if on else 0)

    def line(self, pts, w, on=True, round_caps=True):
        p = self._p(pts)
        self.d.line(p, fill=255 if on else 0, width=w * S, joint="curve")
        if round_caps:
            for x, y in (p[0], p[-1]):
                r = w * S / 2
                self.d.ellipse([x - r, y - r, x + r, y + r], fill=255 if on else 0)

    def arc(self, cx, cy, r, start, end, w, on=True):
        self.d.arc([(cx - r) * S, (cy - r) * S, (cx + r) * S, (cy + r) * S], start, end, fill=255 if on else 0, width=w * S)

    def bolt(self, cx, cy, scale, on=True):
        pts = [(10, -50), (-26, 6), (-2, 6), (-14, 50), (26, -8), (2, -8), (16, -50)]
        self.poly([(cx + x * scale, cy + y * scale) for x, y in pts], on)

    def cross(self, cx, cy, arm, thick, on=True):
        self.rect(cx - thick / 2, cy - arm, cx + thick / 2, cy + arm, 2, on)
        self.rect(cx - arm, cy - thick / 2, cx + arm, cy + thick / 2, 2, on)

    def save(self, name):
        alpha = self.img.resize((N, N), Image.LANCZOS)
        out = Image.new("RGBA", (N, N), (255, 255, 255, 0))
        out.putalpha(alpha)
        out.save(os.path.join(OUT, name + ".png"))


ICONS = {}


def icon(fn):
    ICONS[fn.__name__] = fn
    return fn


# ---------------------------------------------------------------- weapons
@icon
def weapon_pistol(i):
    i.rect(36, 78, 220, 118, 8)
    i.rect(200, 86, 232, 108, 4)
    i.poly([(46, 112), (104, 112), (94, 214), (34, 214)])
    i.circle(124, 132, 22, width=9)
    i.rect(60, 88, 200, 96, 3, on=False)


@icon
def weapon_shotgun(i):
    i.rect(70, 92, 236, 110, 6)
    i.rect(70, 112, 210, 122, 4)
    i.rect(150, 116, 204, 140, 8)
    i.poly([(84, 92), (84, 128), (44, 174), (16, 160), (18, 128), (60, 96)])
    i.circle(104, 136, 14, width=7)


@icon
def weapon_axe(i):
    i.line([(64, 226), (170, 48)], 20)
    i.poly([(150, 30), (206, 20), (236, 80), (214, 108), (172, 80)])
    i.poly([(152, 36), (110, 46), (124, 78), (164, 74)])
    i.line([(84, 192), (100, 166)], 10, on=False)


@icon
def weapon_nailgun(i):
    i.rect(30, 66, 200, 122, 20)
    i.rect(196, 80, 236, 108, 6)
    i.poly([(88, 116), (138, 116), (128, 214), (78, 214)])
    i.rect(140, 122, 196, 146, 6)
    for x in (152, 166, 180):
        i.line([(x, 126), (x, 142)], 4, on=False, round_caps=False)
    i.rect(48, 84, 120, 92, 3, on=False)


@icon
def weapon_taser(i):
    i.bolt(128, 128, 2.2)


@icon
def weapon_drone(i):
    for dx, dy in ((-1, -1), (1, -1), (-1, 1), (1, 1)):
        i.line([(128, 128), (128 + dx * 62, 128 + dy * 62)], 14)
        i.circle(128 + dx * 62, 128 + dy * 62, 34, width=8)
        i.ellipse(128 + dx * 62, 128 + dy * 62, 30, 7)
    i.circle(128, 128, 30)
    i.circle(128, 128, 10, on=False)


# ---------------------------------------------------------------- passives
@icon
def passive_kevlar(i):
    i.poly([(70, 32), (106, 32), (128, 70), (150, 32), (186, 32), (214, 82), (204, 228), (52, 228), (42, 82)])
    i.circle(30, 120, 34, on=False)
    i.circle(226, 120, 34, on=False)
    i.line([(70, 160), (186, 160)], 7, on=False, round_caps=False)
    i.line([(70, 194), (186, 194)], 7, on=False, round_caps=False)
    i.line([(128, 92), (128, 228)], 6, on=False, round_caps=False)


@icon
def passive_sneakers(i):
    i.poly([(24, 196), (24, 118), (64, 110), (96, 66), (142, 70), (150, 118), (212, 146), (234, 178), (234, 196)])
    i.line([(24, 176), (234, 176)], 7, on=False, round_caps=False)
    for x, y in ((104, 94), (118, 112), (132, 128)):
        i.line([(x - 10, y + 6), (x + 10, y - 6)], 6, on=False)


@icon
def passive_energy(i):
    i.rect(74, 30, 182, 228, 16)
    i.rect(88, 22, 168, 38, 6)
    i.bolt(128, 132, 1.25, on=False)


@icon
def passive_magnet(i):
    i.circle(128, 116, 92)
    i.circle(128, 116, 42, on=False)
    i.rect(0, 116, 256, 256, on=False)
    i.rect(36, 112, 86, 220, 4)
    i.rect(170, 112, 220, 220, 4)
    i.line([(30, 180), (92, 180)], 8, on=False, round_caps=False)
    i.line([(164, 180), (226, 180)], 8, on=False, round_caps=False)


@icon
def passive_firstaid(i):
    i.rect(30, 72, 226, 216, 18)
    i.rect(92, 40, 164, 84, 10, width=14)
    i.cross(128, 144, 46, 28, on=False)


@icon
def passive_scope(i):
    i.circle(128, 128, 88, width=16)
    i.line([(128, 20), (128, 236)], 10, round_caps=False)
    i.line([(20, 128), (236, 128)], 10, round_caps=False)
    i.circle(128, 128, 26, on=False)
    i.circle(128, 128, 10)


# ---------------------------------------------------------------- supply items
@icon
def item_fuel(i):
    i.rect(56, 54, 204, 230, 16)
    i.poly([(56, 76), (56, 40), (96, 20), (112, 36), (80, 60)])
    i.rect(132, 64, 186, 84, 8, on=False)
    i.line([(86, 112), (174, 204)], 9, on=False)
    i.line([(174, 112), (86, 204)], 9, on=False)


@icon
def item_sparkplug(i):
    i.rect(114, 12, 142, 44, 4)
    i.rect(98, 40, 158, 120, 12)
    i.rect(78, 120, 178, 160, 6)
    i.rect(104, 160, 152, 214, 4)
    for y in (172, 186, 200):
        i.line([(104, y), (152, y)], 4, on=False, round_caps=False)
    i.line([(128, 214), (128, 238), (154, 238)], 9)


@icon
def item_battery(i):
    i.rect(26, 78, 230, 218, 14)
    i.rect(56, 52, 98, 80, 4)
    i.rect(158, 52, 200, 80, 4)
    i.cross(78, 146, 22, 10, on=False)
    i.rect(156, 141, 200, 151, 2, on=False)


@icon
def item_circuit(i):
    i.rect(66, 66, 190, 190, 14)
    for k in range(4):
        o = 84 + k * 30
        i.rect(o - 6, 30, o + 6, 66)
        i.rect(o - 6, 190, o + 6, 226)
        i.rect(30, o - 6, 66, o + 6)
        i.rect(190, o - 6, 226, o + 6)
    i.rect(94, 94, 162, 162, 8, on=False)
    i.circle(128, 128, 18)


@icon
def item_bandage(i):
    i.rect(112, 176, 238, 204, 6)
    i.circle(112, 124, 82)
    i.circle(112, 124, 56, width=6, on=False)
    i.circle(112, 124, 28, on=False)


@icon
def item_antiseptic(i):
    i.rect(70, 94, 186, 232, 20)
    i.rect(104, 56, 152, 100, 4)
    i.rect(94, 22, 162, 60, 8)
    i.cross(128, 162, 34, 20, on=False)


@icon
def item_scrap(i):
    i.poly([(30, 96), (118, 44), (150, 76), (214, 56), (230, 150), (182, 168), (200, 216), (84, 212), (62, 172), (22, 164)])
    for cx, cy in ((84, 112), (174, 114), (134, 180)):
        i.circle(cx, cy, 12, on=False)
    i.line([(110, 132), (150, 148)], 6, on=False)


@icon
def item_gunpowder(i):
    i.rect(54, 52, 202, 228, 46)
    i.line([(54, 96), (202, 96)], 11, on=False, round_caps=False)
    i.line([(54, 184), (202, 184)], 11, on=False, round_caps=False)
    i.line([(128, 54), (146, 30), (166, 22)], 8)
    for a in range(0, 360, 60):
        r = math.radians(a)
        i.line([(176, 16), (176 + 16 * math.cos(r), 16 + 16 * math.sin(r))], 5)


@icon
def item_antenna(i):
    i.line([(128, 86), (128, 210)], 14, round_caps=False)
    i.poly([(82, 236), (174, 236), (146, 200), (110, 200)])
    i.circle(128, 76, 16)
    for r in (40, 72):
        i.arc(128, 76, r, 140, 220, 11)
        i.arc(128, 76, r, -40, 40, 11)


@icon
def item_ammo(i):
    i.rect(30, 104, 226, 224, 10)
    i.rect(22, 84, 234, 114, 6)
    i.rect(96, 50, 160, 92, 8, width=12)
    i.rect(116, 114, 140, 148, 4, on=False)
    i.line([(54, 184), (202, 184)], 6, on=False, round_caps=False)


# ---------------------------------------------------------------- stations
@icon
def station_radio(i):
    i.rect(28, 96, 228, 220, 18)
    i.line([(70, 100), (42, 24)], 10)
    i.circle(94, 158, 40, on=False)
    i.circle(94, 158, 26)
    i.circle(94, 158, 12, on=False)
    i.rect(148, 122, 206, 146, 5, on=False)
    i.circle(160, 186, 13, on=False)
    i.circle(196, 186, 13, on=False)


@icon
def station_generator(i):
    i.rect(24, 60, 232, 214, 18)
    i.rect(40, 210, 72, 234, 4)
    i.rect(184, 210, 216, 234, 4)
    i.bolt(128, 137, 1.35, on=False)


@icon
def station_medtent(i):
    i.poly([(128, 26), (240, 214), (16, 214)])
    i.cross(128, 150, 34, 22, on=False)


@icon
def station_armory(i):
    i.poly([(128, 20), (218, 54), (210, 142), (128, 236), (46, 142), (38, 54)])
    i.rect(110, 98, 146, 184, 6, on=False)
    i.ellipse(128, 100, 18, 26, on=False)
    i.rect(104, 176, 152, 192, 3, on=False)


# ---------------------------------------------------------------- HUD glyphs
@icon
def hud_skull(i):
    i.circle(128, 110, 84)
    i.rect(78, 140, 178, 214, 18)
    i.circle(96, 114, 24, on=False)
    i.circle(160, 114, 24, on=False)
    i.poly([(128, 140), (114, 166), (142, 166)], on=False)
    for x in (106, 128, 150):
        i.line([(x, 186), (x, 214)], 7, on=False, round_caps=False)


@icon
def hud_heart(i):
    i.circle(88, 96, 60)
    i.circle(168, 96, 60)
    i.poly([(32, 120), (224, 120), (128, 230)])


@icon
def hud_arrow(i):
    i.poly([(128, 16), (228, 222), (128, 172), (28, 222)])


@icon
def hud_helipad(i):
    i.circle(128, 128, 104, width=16)
    i.rect(78, 70, 104, 186, 3)
    i.rect(152, 70, 178, 186, 3)
    i.rect(78, 116, 178, 140, 3)


@icon
def hud_dash(i):
    for x in (36, 112):
        i.poly([(x, 40), (x + 60, 40), (x + 124, 128), (x + 60, 216), (x, 216), (x + 64, 128)])


@icon
def hud_person(i):
    i.circle(128, 74, 48)
    i.rect(52, 136, 204, 236, 50)
    i.rect(0, 222, 256, 256, on=False)


# ------------------------------------------------------------------ main menu

@icon
def menu_host(i):
    # A mast broadcasting: dot on a tower with waves either side.
    i.circle(128, 96, 22)
    i.poly([(128, 110), (176, 236), (152, 236), (128, 170), (104, 236), (80, 236)])
    for r in (52, 88):
        i.arc(128, 96, r, 140, 220, 16)
        i.arc(128, 96, r, -40, 40, 16)


@icon
def menu_join(i):
    # Arrow entering a door frame.
    i.line([(150, 40), (210, 40), (210, 216), (150, 216)], 20)
    i.line([(36, 128), (150, 128)], 22)
    i.poly([(112, 76), (168, 128), (112, 180)])


@icon
def menu_server(i):
    for y in (36, 104, 172):
        i.rect(36, y, 220, y + 52, 10)
        i.circle(70, y + 26, 9, on=False)
        i.rect(110, y + 20, 190, y + 32, 4, on=False)


@icon
def menu_settings(i):
    for k in range(8):
        a = k * math.pi / 4
        cx, cy = 128 + 92 * math.cos(a), 128 + 92 * math.sin(a)
        i.poly([(cx + 22 * math.cos(a + d), cy + 22 * math.sin(a + d)) for d in (math.pi / 2, -math.pi / 2)]
               + [(128 + 60 * math.cos(a - 0.35), 128 + 60 * math.sin(a - 0.35)), (128 + 60 * math.cos(a + 0.35), 128 + 60 * math.sin(a + 0.35))])
    i.circle(128, 128, 78)
    i.circle(128, 128, 34, on=False)


@icon
def menu_quit(i):
    i.arc(128, 136, 88, -55, 235, 24)
    i.line([(128, 28), (128, 124)], 26)


@icon
def menu_guide(i):
    # Open book.
    i.poly([(24, 60), (118, 76), (118, 220), (24, 204)])
    i.poly([(138, 76), (232, 60), (232, 204), (138, 220)])
    for y in (110, 140, 170):
        i.line([(46, y - 14), (96, y - 6)], 8, on=False)
        i.line([(160, y - 6), (210, y - 14)], 8, on=False)


@icon
def menu_solo(i):
    i.circle(128, 70, 46)
    i.rect(56, 128, 200, 236, 48)
    i.rect(0, 226, 256, 256, on=False)
    i.circle(196, 196, 40, on=False)
    i.bolt(196, 196, 0.6)


@icon
def menu_waves(i):
    i.circle(128, 128, 22)
    for r in (58, 96):
        i.arc(128, 128, r, 140, 220, 18)
        i.arc(128, 128, r, -40, 40, 18)


@icon
def menu_edit(i):
    i.poly([(176, 32), (224, 80), (96, 208), (48, 160)])
    i.poly([(40, 172), (84, 216), (28, 232)])


def main():
    os.makedirs(OUT, exist_ok=True)
    for name, fn in ICONS.items():
        ic = Icon()
        fn(ic)
        ic.save(name)
    print(f"wrote {len(ICONS)} icons to {OUT}")


if __name__ == "__main__":
    main()
