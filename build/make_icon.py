from PIL import Image, ImageDraw, ImageFilter
import math, os

S = 1024
img = Image.new('RGBA', (S, S), (0, 0, 0, 0))
d = ImageDraw.Draw(img)

# rounded black tile with a subtle vertical gradient
bg = Image.new('RGBA', (S, S), (0, 0, 0, 0))
bd = ImageDraw.Draw(bg)
for y in range(S):
    t = y / S
    r = int(10 + 6 * (1 - t))
    g = int(12 + 8 * (1 - t))
    b = int(16 + 14 * (1 - t))
    bd.line([(0, y), (S, y)], fill=(r, g, b, 255))
mask = Image.new('L', (S, S), 0)
md = ImageDraw.Draw(mask)
md.rounded_rectangle([24, 24, S - 24, S - 24], radius=220, fill=255)
img.paste(bg, (0, 0), mask)

# thin ring
d.rounded_rectangle([26, 26, S - 26, S - 26], radius=218, outline=(255, 255, 255, 34), width=6)

# glow behind bars
glow = Image.new('RGBA', (S, S), (0, 0, 0, 0))
gd = ImageDraw.Draw(glow)
gd.ellipse([170, 300, 854, 760], fill=(50, 120, 255, 55))
glow = glow.filter(ImageFilter.GaussianBlur(120))
img = Image.alpha_composite(img, glow)
d = ImageDraw.Draw(img)

bars = [
    (246, 0.42, (59, 130, 246)),   # blue
    (380, 0.66, (247, 249, 252)),  # white
    (514, 0.92, (34, 197, 94)),    # green
    (648, 0.66, (247, 249, 252)),  # white
    (782, 0.42, (239, 68, 68)),    # red
]
w = 74
for x, h, col in bars:
    bh = int(520 * h)
    top = (S - bh) // 2
    d.rounded_rectangle([x - w // 2, top, x + w // 2, top + bh], radius=w // 2, fill=col)

# small white play/mic accent at bottom? subtle dot row
for i, col in enumerate([(59, 130, 246), (255, 255, 255), (34, 197, 94)]):
    cx = 400 + i * 112
    d.ellipse([cx - 14, 822, cx + 14, 850], fill=col + (210,))

img.save(os.path.join(os.path.dirname(__file__), '..', 'assets', 'micboard-logo.png'))
ico_path = os.path.join(os.path.dirname(__file__), '..', 'src', 'MicBoard', 'Assets', 'MicBoard.ico')
img.save(ico_path, sizes=[(16,16),(20,20),(24,24),(32,32),(40,40),(48,48),(64,64),(128,128),(256,256)])
print('saved', ico_path)
