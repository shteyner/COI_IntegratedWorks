"""Russian labels on the renders: raw/*.png -> concept_*.png. Points come from raw/<view>.json (projected by mill.py)."""
import json
import os

from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__)) + "/"
F = ImageFont.truetype("C:/Windows/Fonts/arialbd.ttf", 25)
H = ImageFont.truetype("C:/Windows/Fonts/arialbd.ttf", 36)
OUT = {"front": ("concept_1_front", "Вид со стороны железной дороги"), "back": ("concept_2_back", "Вид сзади: доменные печи и подъём сырья"),
       "module": ("concept_3_section", "Разрез: от поезда через башню к печи"), "evening": ("concept_4_evening", "Поезд выезжает из цеха"), "clean": ("concept_5_filter", "Улучшение: газоочистка"),
       "clean_back": ("concept_6_filter_back", "Газоочистка сзади: выход серы"),
       "yard": ("concept_7_systems", "Все системы включены, вид сзади"), "yard_west": ("concept_8_systems_west", "Системы со стороны трубы"),
       "yard_top": ("concept_9_systems_plan", "План: 116 × 52 клетки, новая полоса сверху")}

for view, (name, title) in OUT.items():
    im = Image.open(HERE + "raw/" + view + ".png").convert("RGB")
    d = ImageDraw.Draw(im, "RGBA")
    w = d.textlength(title, font=H)
    x0 = im.width - w - 60 if view == "back" else 0                               # the chimneys stand at the left there
    d.rectangle((x0, 0, x0 + w + 60, 66), fill=(20, 24, 27, 225))
    d.rectangle((x0, 0, x0 + 10, 66), fill=(240, 180, 40, 255))
    d.text((x0 + 32, 12), title, font=H, fill="white")
    for text, px, py, lx, ly in json.load(open(HERE + "raw/" + view + ".json", encoding="utf-8")):
        tw = max(d.textlength(t, font=F) for t in text.split("\n"))
        th = 31 * len(text.split("\n"))
        d.line((px, py, lx, ly), fill=(255, 205, 60, 255), width=3)
        d.ellipse((px - 7, py - 7, px + 7, py + 7), fill=(255, 205, 60, 255), outline=(20, 24, 27, 255), width=2)
        d.rectangle((lx - tw / 2 - 12, ly - th / 2 - 6, lx + tw / 2 + 12, ly + th / 2 + 6), fill=(20, 24, 27, 225))
        d.multiline_text((lx, ly), text, font=F, fill="white", anchor="mm", align="center", spacing=6)
    im.save(HERE + name + ".png")
    print(name)
