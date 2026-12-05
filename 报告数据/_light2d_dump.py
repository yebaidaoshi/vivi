# -*- coding: utf-8 -*-
"""Dump Light2D components from a Unity scene YAML (offline)."""
import re, sys, json, io

DOC_RE = re.compile(r'^--- !u!(\d+) &(\d+)(.*)$', re.M)


def split_docs(text):
    matches = list(DOC_RE.finditer(text))
    docs = []
    for i, m in enumerate(matches):
        start = m.start()
        end = matches[i + 1].start() if i + 1 < len(matches) else len(text)
        docs.append((int(m.group(1)), m.group(2), int(m.group(1)), text[start:end]))
    return docs


def get(doc, key):
    m = re.search(r'^\s*%s:\s*(.+?)\s*$' % re.escape(key), doc, re.M)
    return m.group(1) if m else None


def get_vec(doc, key):
    line = get(doc, key)
    if not line:
        return None
    nums = re.findall(r'-?\d+(?:\.\d+)?(?:e-?\d+)?', line)
    return [float(x) for x in nums]


def get_fileid(doc, key):
    line = get(doc, key)
    if not line:
        return None
    m = re.search(r'fileID:\s*(-?\d+)', line)
    return m.group(1) if m else None


def get_list(doc, key):
    """Return list of scalar values of a YAML flow list, e.g. m_ApplyToSortingLayers: 1,2,3"""
    line = get(doc, key)
    if not line:
        return []
    return [int(x) for x in re.findall(r'-?\d+', line)]


def main(path):
    text = open(path, 'r', encoding='utf-8', errors='replace').read()
    docs = split_docs(text)

    go_name = {}      # go fileID -> name
    tr_of_go = {}     # go fileID -> transform doc id
    tr_father = {}    # tr doc id -> father fileID
    tr_pos = {}       # tr doc id -> local pos
    tr_go = {}        # tr doc id -> go fileID
    lights = []

    for cls, fid, _, doc in docs:
        if cls == 1:  # GameObject
            n = get(doc, 'm_Name')
            go_name[fid] = n.strip('"') if n else ''
        elif cls == 4:  # Transform
            go = get_fileid(doc, 'm_GameObject')
            tr_go[fid] = go
            if go:
                tr_of_go[go] = fid
            tr_father[fid] = get_fileid(doc, 'm_Father')
            tr_pos[fid] = get_vec(doc, 'm_LocalPosition') or [0, 0, 0]
        elif cls == 114 and 'm_LightType:' in doc:
            lights.append((fid, doc))

    def world_pos(tr):
        x = y = z = 0.0
        seen = set()
        cur = tr
        while cur and cur in tr_pos and cur not in seen:
            seen.add(cur)
            p = tr_pos[cur]
            if len(p) >= 2:
                x += p[0]; y += p[1]
                z += p[2] if len(p) > 2 else 0.0
            cur = tr_father.get(cur)
        return (x, y, z)

    rows = []
    for fid, doc in lights:
        go = get_fileid(doc, 'm_GameObject')
        tr = tr_of_go.get(go)
        pos = world_pos(tr) if tr else (0, 0, 0)
        rows.append({
            'comp': fid,
            'go': go,
            'name': go_name.get(go, ''),
            'lightType': get(doc, 'm_LightType'),
            'blend': get(doc, 'm_BlendStyleIndex'),
            'color': get_vec(doc, 'm_Color'),
            'intensity': get(doc, 'm_Intensity'),
            'falloff': get(doc, 'm_FalloffIntensity'),
            'innerRadius': get(doc, 'm_InnerRadius'),
            'outerRadius': get(doc, 'm_OuterRadius'),
            'innerAngle': get(doc, 'm_InnerAngle'),
            'outerAngle': get(doc, 'm_OuterAngle'),
            'pointInner': get(doc, 'm_PointLightInnerRadius'),
            'pointOuter': get(doc, 'm_PointLightOuterRadius'),
            'pointInnerAngle': get(doc, 'm_PointLightInnerAngle'),
            'pointOuterAngle': get(doc, 'm_PointLightOuterAngle'),
            'sprite': get(doc, 'm_LightSprite'),  # not a real field, ignore
            'volumeIntensity': get(doc, 'm_VolumeIntensity'),
            'shadowIntensity': get(doc, 'm_ShadowIntensity'),
            'shadowVolume': get(doc, 'm_ShadowVolumeIntensity'),
            'sortingLayers': get_list(doc, 'm_ApplyToSortingLayers'),
            'pos': pos,
            'shadowShape': get(doc, 'm_ShadowShape'),
        })

    out = {
        'path': path,
        'count': len(rows),
        'lights': rows,
    }
    return out


if __name__ == '__main__':
    p = sys.argv[1]
    o = main(p)
    outp = sys.argv[2] if len(sys.argv) > 2 else None
    js = json.dumps(o, ensure_ascii=False, indent=1)
    if outp:
        open(outp, 'w', encoding='utf-8').write(js)
        print('wrote', outp, 'count', o['count'])
    else:
        print(js[:4000])
