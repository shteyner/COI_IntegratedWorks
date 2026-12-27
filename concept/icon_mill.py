"""Pictures of the mill in the toolbar: mill.py -- icon export, icon export filter, both again with copper, then this."""
from PIL import Image
import os
HERE = os.path.dirname(os.path.abspath(__file__)) + "/"
for name, to in (("icon", "Mill"), ("icon_clean", "MillClean"), ("icon_copper", "Copper"), ("icon_copper_clean", "CopperClean")):
    im = Image.open(HERE + "raw/" + name + ".png").convert("RGBA")
    assert im.getpixel((5, 5))[3] == 0, "the ground is in the picture: rendered without export"
    im = im.crop(im.getbbox())
    h = round(256 * im.height / im.width)
    im = im.convert("RGBa").resize((256, h), Image.LANCZOS).convert("RGBA")
    out = Image.new("RGBA", (256, 256))
    out.paste(im, (0, (256 - h) // 2))
    out.save(HERE + "../unity/Assets/IntegratedWorks/Icons/" + to + ".png")
