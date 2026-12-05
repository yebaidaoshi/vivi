# -*- coding: utf-8 -*-
"""把 _fx/*.png 拼成一张滤镜对照表。"""
import os, glob
from PIL import Image, ImageDraw, ImageFont

SRC = r'D:\HE\unity\Git\GITUHUB\vivi\_fx'
OUT = r'D:\beifen\交接\截图\2026-12-05_滤镜库对照表.png'

files = sorted(glob.glob(os.path.join(SRC, '[0-9][0-9]_*.png')))
files = [f for f in files if not f.endswith('done.txt')]
print('images:', len(files))

FONT = None
for cand in (r'C:\Windows\Fonts\msyh.ttc', r'C:\Windows\Fonts\segoeui.ttf', r'C:\Windows\Fonts\arial.ttf'):
    if os.path.exists(cand):
        FONT = cand
        break
title_font = ImageFont.truetype(FONT, 34) if FONT else ImageFont.load_default()
name_font = ImageFont.truetype(FONT, 17) if FONT else ImageFont.load_default()

COLS = 6
PAD = 12
LABEL_H = 26
TITLE_H = 60

sample = Image.open(files[0])
thumb_w = 360
thumb_h = int(sample.height * thumb_w / sample.width)
rows = (len(files) + COLS - 1) // COLS

W = COLS * (thumb_w + PAD) + PAD
H = TITLE_H + rows * (thumb_h + LABEL_H + PAD) + PAD
canvas = Image.new('RGB', (W, H), (18, 20, 26))
d = ImageDraw.Draw(canvas)
d.text((PAD + 4, 14), '原作 56 个滤镜 —— 逐个套在 forest 场景上的样子（按字母序）', font=title_font, fill=(240, 240, 240))

for i, f in enumerate(files):
    name = os.path.basename(f)[3:-4]
    im = Image.open(f).convert('RGB').resize((thumb_w, thumb_h), Image.LANCZOS)
    r, c = divmod(i, COLS)
    x = PAD + c * (thumb_w + PAD)
    y = TITLE_H + r * (thumb_h + LABEL_H + PAD)
    canvas.paste(im, (x, y))
    d.rectangle([x, y, x + thumb_w - 1, y + thumb_h], outline=(60, 64, 74))
    d.text((x + 3, y + thumb_h + 4), '%02d  %s' % (i, name), font=name_font, fill=(215, 215, 215))

canvas.save(OUT)
print('saved', OUT, canvas.size)
