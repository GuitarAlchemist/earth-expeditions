"""Draws the app's letters once from DejaVu Sans: one RGBA picture and the place of each letter."""
import json, sys
from PIL import Image, ImageDraw, ImageFont
font = ImageFont.truetype(sys.argv[1], 40); chars = [chr(c) for c in (*range(33, 127), *range(161, 256))] + list("–—’“”…œŒ×→≈"); chars = [c for c in dict.fromkeys(chars) if c != "\xad"]
H, W = 52, 1024; place, x, y = {" ": [0, 0, 0, font.getlength(" ")]}, 2, 0
for c in chars:
    w = int(font.getlength(c)) + 6
    if x + w > W - 2: x, y = 2, y + H
    place[c] = [x, y, w, font.getlength(c)]; x += w + 2
mask = Image.new("L", (W, y + H), 0); draw = ImageDraw.Draw(mask)
for c in chars: draw.text((place[c][0] + 3, place[c][1] + 4), c, font=font, fill=255)
white = Image.new("L", mask.size, 255); Image.merge("RGBA", (white, white, white, mask)).save(sys.argv[2] + "/letters.png"); json.dump({"height": H, "glyphs": place}, open(sys.argv[2] + "/letters.json", "w"), ensure_ascii=False)
