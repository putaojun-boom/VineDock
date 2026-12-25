from PIL import Image, ImageDraw
import os

BASE = os.path.dirname(os.path.abspath(__file__))
os.chdir(BASE)

S = 256
img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
d = ImageDraw.Draw(img)

# graphite rounded square
d.rounded_rectangle([8, 8, S - 8, S - 8], radius=54, fill=(14, 18, 24, 255), outline=(48, 60, 72, 255), width=2)
# subtle inner highlight
d.rounded_rectangle([14, 14, S - 14, S - 14], radius=48, outline=(255, 255, 255, 18), width=1)

# four widget dots in the corners
dots = [
    (58, 56, (76, 201, 240, 255)),
    (198, 56, (155, 93, 229, 255)),
    (58, 200, (255, 209, 102, 255)),
    (198, 200, (6, 214, 160, 255)),
]
for cx, cy, col in dots:
    d.ellipse([cx - 13, cy - 13, cx + 13, cy + 13], fill=col)

# vine / V mark
mint = (125, 226, 196, 255)
d.line([(78, 72), (128, 188)], fill=mint, width=19, joint="curve")
d.line([(178, 72), (128, 188)], fill=mint, width=19, joint="curve")
# rounded caps
for p in [(78, 72), (178, 72), (128, 188)]:
    d.ellipse([p[0] - 9.5, p[1] - 9.5, p[0] + 9.5, p[1] + 9.5], fill=mint)
# small leaf at the vertex
d.ellipse([128 - 15, 188 - 15, 128 + 15, 188 + 15], fill=(14, 18, 24, 255), outline=mint, width=4)
d.ellipse([128 - 7, 188 - 7, 128 + 7, 188 + 7], fill=(6, 214, 160, 255))

os.makedirs("assets", exist_ok=True)
img.save("assets/VineWidget-256.png")
img.save("assets/VineWidget.ico", sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])
print("wrote assets/VineWidget-256.png and assets/VineWidget.ico")
