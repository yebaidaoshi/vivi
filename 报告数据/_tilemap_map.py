# -*- coding: utf-8 -*-
"""Render a silhouette map of a Unity 2D Tilemap level from scene YAML, with markers."""
import re, sys, os, json
from PIL import Image, ImageDraw

DOC_RE = re.compile(r'^--- !u!(\d+) &(-?\d+)(.*)$', re.M)


def split_docs(text):
    ms = list(DOC_RE.finditer(text))
    for i, m in enumerate(ms):
        s = m.start()
        e = ms[i + 1].start() if i + 1 < len(ms) else len(text)
        yield int(m.group(1)), m.group(2), text[s:e]


def get(doc, key):
    m = re.search(r'^\s*%s:\s*(.+?)\s*$' % re.escape(key), doc, re.M)
    return m.group(1) if m else None


def vec(doc, key, default=(0.0, 0.0)):
    line = get(doc, key)
    if not line:
        return default
    nums = re.findall(r'-?\d+(?:\.\d+)?', line)
    return tuple(float(x) for x in nums[:2]) if len(nums) >= 2 else default


def fileid(doc, key):
    line = get(doc, key)
    if not line:
        return None
    m = re.search(r'fileID:\s*(-?\d+)', line)
    return m.group(1) if m else None


SCALE = 1.3


def main(scene_path, out_json, out_png):
    text = open(scene_path, 'r', encoding='utf-8', errors='replace').read()
    names, tr, tilemaps, markers = {}, {}, [], []
    cellsize = (1.0, 1.0)
    for cls, fid, doc in split_docs(text):
        if cls == 1:
            n = get(doc, 'm_Name')
            names[fid] = (n or '').strip('"')
        elif cls == 4:
            tr[fid] = dict(go=fileid(doc, 'm_GameObject'), father=fileid(doc, 'm_Father'),
                           pos=vec(doc, 'm_LocalPosition'))
        elif cls == 156049354:
            cs = get(doc, 'm_CellSize')
            if cs:
                nums = [float(x) for x in re.findall(r'-?\d+(?:\.\d+)?', cs)]
                if len(nums) >= 2:
                    cellsize = (nums[0], nums[1])
        elif cls == 1839735485:
            go = fileid(doc, 'm_GameObject')
            tiles = [(int(a), int(b)) for a, b in
                     re.findall(r'- first: \{x: (-?\d+), y: (-?\d+), z: -?\d+\}', doc)]
            tilemaps.append((go, tiles))
        elif cls == 1001:
            src = re.search(r'm_SourcePrefab: \{fileID: -?\d+, guid: [0-9a-f]{32}', doc)
            nm = re.search(r'propertyPath: m_Name\s*\n\s*value: (.*)', doc)
            px = re.search(r'propertyPath: m_LocalPosition\.x\s*\n\s*value: (-?[\d.]+)', doc)
            py = re.search(r'propertyPath: m_LocalPosition\.y\s*\n\s*value: (-?[\d.]+)', doc)
            if px:
                markers.append((float(px.group(1)), float(py.group(1)) if py else 0.0,
                                (nm.group(1) if nm else '')[:24]))

    tr_of_go = {v['go']: k for k, v in tr.items() if v['go']}

    def wpos(trid):
        x = y = 0.0
        seen = set()
        cur = trid
        while cur and cur in tr and cur not in seen:
            seen.add(cur)
            p = tr[cur]['pos']
            x += p[0]; y += p[1]
            cur = tr[cur]['father']
        return x, y

    pts, info = [], []
    for go, tiles in tilemaps:
        wx, wy = wpos(tr_of_go.get(go)) if tr_of_go.get(go) else (0, 0)
        info.append(dict(name=names.get(go, ''), tiles=len(tiles), pos=[wx, wy]))
        for (cx, cy) in tiles:
            pts.append((wx + cx * cellsize[0], wy + cy * cellsize[1]))

    xs = [p[0] for p in pts]; ys = [p[1] for p in pts]
    b = [min(xs), min(ys), max(xs), max(ys)]
    W = int((b[2] - b[0] + 2) * SCALE)
    H = int((b[3] - b[1] + 2) * SCALE)
    img = Image.new('RGB', (W, H), (14, 16, 22))
    d = ImageDraw.Draw(img)

    def to_px(x, y):
        return ((x - b[0]) * SCALE, H - (y - b[1]) * SCALE)

    for (x, y) in pts:
        px, py = to_px(x, y)
        d.rectangle([px, py - SCALE, px + SCALE, py], fill=(110, 160, 105))

    for (mx, my, nm) in markers:
        px, py = to_px(mx, my)
        d.ellipse([px - 3, py - 3, px + 3, py + 3], outline=(255, 90, 90), width=1)
        d.text((px + 4, py - 10), nm[:12], fill=(255, 160, 160))

    # ruler every 100 units
    x = int(b[0] // 100 * 100)
    while x <= b[2]:
        px, py = to_px(x, b[1])
        d.line([px, 0, px, H], fill=(50, 55, 70))
        d.text((px + 2, 2), str(x), fill=(150, 150, 170))
        x += 100

    img.save(out_png)
    json.dump(dict(bounds=b, cellsize=cellsize, count=len(pts), tilemaps=info, markers=markers),
              open(out_json, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    print('bounds', b, 'size', W, H, 'count', len(pts))
    print('saved', out_png)


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2], sys.argv[3])
