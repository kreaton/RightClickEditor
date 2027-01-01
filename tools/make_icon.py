"""Draws the app icon: a right-click menu with the chosen line marked by a pencil. Run: python tools/make_icon.py"""
from pathlib import Path
from PIL import Image, ImageDraw

S = 1024
img = Image.new("RGBA", (S, S))
d = ImageDraw.Draw(img)
d.rounded_rectangle((32, 32, 992, 992), 210, fill="#C2410C")
d.rounded_rectangle((190, 170, 834, 854), 60, fill="white")
d.rounded_rectangle((230, 400, 794, 624), 44, fill="#FDBA74")
for y, w in ((262, 400), (718, 330)):
    d.rounded_rectangle((290, y, 290 + w, y + 56), 28, fill="#D6D3D1")
d.rounded_rectangle((480, 484, 730, 540), 28, fill="#7C2D12")
# the pencil, drawn upright and turned
p = Image.new("RGBA", (S, S))
q = ImageDraw.Draw(p)
q.rectangle((480, 410, 544, 560), fill="#7C2D12")
q.polygon(((480, 575), (544, 575), (512, 630)), fill="#7C2D12")
p = p.rotate(-45, center=(512, 512), resample=Image.BICUBIC)
img.alpha_composite(p.crop((160, 0, S, S)), (0, 0))
out = Path(__file__).parent.parent / "src/RightClickEditor/Assets/app.ico"
img.resize((256, 256), Image.LANCZOS).save(out, sizes=[(n, n) for n in (16, 20, 24, 32, 48, 64, 128, 256)])
