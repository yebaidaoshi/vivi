# -*- coding: utf-8 -*-
"""Extract background layers (SpriteRenderers) from an original scene into JSON."""
import re, sys, os, json

ORIG = r'D:\unity\unityxiangmu\scene\Assets'
ROOTS = ['Skies', 'Clouds', 'MountainLayer (1)', 'MountainLayer', 'BeachGraphics',
         'TreeLayer', 'TreeLayer (2)', 'Layer (3)']

def load(path):
    txt = open(path, encoding='utf-8', errors='ignore').read()
    heads = list(re.finditer(r'^--- !u!(\d+) &(-?\d+)[^\n]*\n', txt, re.M))
    docs = {}
    for i, m in enumerate(heads):
        start = m.end()
        end = heads[i + 1].start() if i + 1 < len(heads) else len(txt)
        docs[m.group(2)] = (m.group(1), txt[start:end])
    return docs

def f(body, name, default=''):
    m = re.search(r'^  ' + re.escape(name) + r': (.*)$', body, re.M)
    return m.group(1).strip() if m else default

def num(body, name, default=0.0):
    v = f(body, name, '')
    try:
        return float(v)
    except ValueError:
        return default

def vec3(body, name):
    m = re.search(r'^  ' + re.escape(name) + r': \{x: ([-0-9.eE]+), y: ([-0-9.eE]+), z: ([-0-9.eE]+)\}', body, re.M)
    return [float(m.group(i)) for i in range(1, 4)] if m else [0.0, 0.0, 0.0]

def col(body, name):
    m = re.search(r'^  ' + re.escape(name) + r': \{r: ([-0-9.eE]+), g: ([-0-9.eE]+), b: ([-0-9.eE]+), a: ([-0-9.eE]+)\}', body, re.M)
    return [float(m.group(i)) for i in range(1, 5)] if m else [1, 1, 1, 1]

def kids(body):
    m = re.search(r'm_Children:\n((?:  - \{fileID: -?\d+\}\n)+)', body)
    return re.findall(r'- \{fileID: (-?\d+)\}', m.group(1)) if m else []

def guid_of(body, name):
    m = re.search(r'^  ' + re.escape(name) + r': \{fileID: -?\d+, guid: ([0-9a-f]{32})', body, re.M)
    return m.group(1) if m else None

def main():
    scene = sys.argv[1]
    out = sys.argv[2]
    docs = load(scene)
    names = {fid: f(body, 'm_Name') for fid, (cls, body) in docs.items() if cls == '1'}
    tr = {}
    for fid, (cls, body) in docs.items():
        if cls in ('4', '224'):
            go = f(body, 'm_GameObject').strip('{} ').split(':')[-1].strip()
            tr[fid] = dict(go=go, pos=vec3(body, 'm_LocalPosition'), rot=vec3(body, 'm_LocalRotation'),
                           scale=vec3(body, 'm_LocalScale'), kids=kids(body),
                           father=f(body, 'm_Father').strip('{} ').split(':')[-1].strip(),
                           active=f(docs[go][1], 'm_IsActive') if go in docs else '?')
    # components by gameobject
    comps = {}
    for fid, (cls, body) in docs.items():
        if cls == '1':
            comps[fid] = [c for c in re.findall(r'component: \{fileID: (-?\d+)\}', body) if c in docs]
    nodes = []
    def walk(tid, parent_path):
        t = tr[tid]
        path = parent_path + '/' + names.get(t['go'], '?')
        node = dict(path=path, name=names.get(t['go'], '?'), pos=t['pos'], rot=t['rot'], scale=t['scale'],
                    active=t['active'], sprite=None, sortingLayerID=None, sortingOrder=None,
                    flipX=0, flipY=0, color=[1, 1, 1, 1], drawMode=0, size=[1, 1], mat=None,
                    mesh=0, group=None)
        for c in comps.get(t['go'], []):
            ccls, cbody = docs[c]
            if ccls == '212':
                node['sprite'] = guid_of(cbody, 'm_Sprite')
                node['sortingLayerID'] = int(num(cbody, 'm_SortingLayerID'))
                node['sortingOrder'] = int(num(cbody, 'm_SortingOrder'))
                node['flipX'] = int(num(cbody, 'm_FlipX'))
                node['flipY'] = int(num(cbody, 'm_FlipY'))
                node['color'] = col(cbody, 'm_Color')
                node['drawMode'] = int(num(cbody, 'm_DrawMode'))
                node['size'] = [num(cbody, 'm_Size', 1.0), num(cbody, 'm_Size', 1.0)]
                m = re.search(r'm_Size: \{x: ([-0-9.eE]+), y: ([-0-9.eE]+)\}', cbody)
                if m:
                    node['size'] = [float(m.group(1)), float(m.group(2))]
                node['mat'] = guid_of(cbody, 'm_Materials') or guid_of(cbody, 'm_Material')
                m2 = re.search(r'm_Materials:\n- \{fileID: -?\d+, guid: ([0-9a-f]{32})', cbody)
                if m2:
                    node['mat'] = m2.group(1)
            elif ccls == '210':
                node['group'] = int(num(cbody, 'm_SortingOrder'))
            elif ccls == '23':
                node['mesh'] = 1
        nodes.append(node)
        for k in t['kids']:
            if k in tr:
                walk(k, path)
    for tid, r in tr.items():
        if r['father'] in ('0', '') and names.get(r['go']) in ROOTS:
            walk(tid, '')
    json.dump(nodes, open(out, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    sprites = [n for n in nodes if n['sprite']]
    print('nodes=%d  with sprite=%d  meshes=%d  groups=%d' % (
        len(nodes), len(sprites), sum(1 for n in nodes if n['mesh']), sum(1 for n in nodes if n['group'] is not None)))
    for n in nodes:
        if n['group'] is not None:
            print('  GROUP %-24s order=%d' % (n['name'], n['group']))

if __name__ == '__main__':
    main()
