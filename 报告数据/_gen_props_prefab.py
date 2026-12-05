# -*- coding: utf-8 -*-
"""Extract decorative props (flowers / butterflies / stones / plants) from the original
BeachForestnew scene into a flat prefab (one sprite per object, world positions baked)."""
import os, re, hashlib, json

ORIG = r'D:\unity\unityxiangmu\scene\Assets'
SCENE = os.path.join(ORIG, r'_Original\Scenes\__RealScenes\BeachForestnew.unity')
PROJ = r'D:\HE\unity\Git\GITUHUB\vivi'
TEXDIR = os.path.join(PROJ, r'Assets\Art\Textures\背景\BeachForest\Props')
PREFAB = os.path.join(PROJ, r'Assets\Art\GameObject\BeachForest_Props.prefab')
LIT_MAT = 'f5fd9f919d9bd6840b32f5747b12af4d'
NAME_RE = re.compile(r'^(Flowers( \(\d+\))?|Butterfly( \(\d+\))?|StonePoint|_NeedlePlant)$')

META = open(os.path.join(PROJ, r'Assets\Art\Textures\背景\BeachForest\Sky.png.meta'), encoding='utf-8').read()
PREFAB_META = '''fileFormatVersion: 2
guid: {guid}
PrefabImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
'''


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


def v3(body, name):
    m = re.search(r'^  ' + re.escape(name) + r': \{x: ([-0-9.eE]+), y: ([-0-9.eE]+), z: ([-0-9.eE]+)\}', body, re.M)
    return [float(m.group(i)) for i in range(1, 4)] if m else [0.0, 0.0, 0.0]


def col(body):
    m = re.search(r'^  m_Color: \{r: ([-0-9.eE]+), g: ([-0-9.eE]+), b: ([-0-9.eE]+), a: ([-0-9.eE]+)\}', body, re.M)
    return [float(m.group(i)) for i in range(1, 5)] if m else [1, 1, 1, 1]


def fmt(x):
    s = ('%.4f' % x).rstrip('0').rstrip('.')
    return '0' if s in ('', '-0') else s


def main():
    docs = load(SCENE)
    names = {fid: f(body, 'm_Name') for fid, (cls, body) in docs.items() if cls == '1'}
    tr, comps = {}, {}
    for fid, (cls, body) in docs.items():
        if cls in ('4', '224'):
            go = f(body, 'm_GameObject').strip('{} ').split(':')[-1].strip()
            tr[fid] = dict(go=go, pos=v3(body, 'm_LocalPosition'), scale=v3(body, 'm_LocalScale'),
                           father=f(body, 'm_Father').strip('{} ').split(':')[-1].strip(),
                           goid=go)
        elif cls == '1':
            comps[fid] = [c for c in re.findall(r'component: \{fileID: (-?\d+)\}', body) if c in docs]
    # transform by gameobject
    trof = {t['goid']: t for t in tr.values()}

    def world(go_id):
        p = [0.0, 0.0, 0.0]
        s = [1.0, 1.0, 1.0]
        cur = go_id
        while cur in trof:
            t = trof[cur]
            p = [p[i] + t['pos'][i] * 1.0 for i in range(3)]
            s = [s[i] * t['scale'][i] for i in range(3)]
            if t['father'] in ('0', ''):
                break
            # father is transform id; find its go
            nxt = None
            for tid, tt in tr.items():
                if tt['goid'] == cur:
                    nxt = tt['father']
                    break
            if nxt is None or nxt not in docs:
                break
            cur = f(docs[nxt][1], 'm_GameObject').strip('{} ').split(':')[-1].strip()
        return p, s

    # sprite asset index (guid -> path) limited to _Original/Sprite
    spdir = os.path.join(ORIG, '_Original', 'Sprite')
    g2p = {}
    for fn in os.listdir(spdir):
        if fn.endswith('.meta'):
            head = open(os.path.join(spdir, fn), encoding='utf-8', errors='ignore').read(200)
            m = re.search(r'^guid: ([0-9a-f]{32})', head, re.M)
            if m:
                g2p[m.group(1)] = os.path.join(spdir, fn[:-5])

    found = []
    for go, name in names.items():
        if not NAME_RE.match(name):
            continue
        for c in comps.get(go, []):
            cl, cb = docs[c]
            if cl != '212':
                continue
            m = re.search(r'm_Sprite: \{fileID: 21300000, guid: ([0-9a-f]{32})', cb)
            if not m:
                continue
            p, s = world(go)
            found.append(dict(name=name, sprite=m.group(1), pos=p, scale=s,
                              order=int(float(f(cb, 'm_SortingOrder', '0') or 0)),
                              color=col(cb), active=f(docs[go][1], 'm_IsActive')))
    found.sort(key=lambda d: (d['name'], d['pos'][0]))
    print('found props:', len(found))

    os.makedirs(TEXDIR, exist_ok=True)
    tex = {}
    for d in found:
        g = d['sprite']
        if g in tex:
            continue
        sp = g2p.get(g)
        if not sp or not os.path.exists(sp):
            print('  no sprite asset for', g)
            continue
        body = open(sp, encoding='utf-8', errors='ignore').read()
        ppu = float(re.search(r'm_PixelsToUnits: ([-0-9.]+)', body).group(1))
        rect = re.search(r'm_Rect:\n(?:.*\n)*?    width: (\d+)\n    height: (\d+)', body)
        tguid = re.search(r'm_RD:[\s\S]*?texture: \{fileID: -?\d+, guid: ([0-9a-f]{32})', body).group(1)
        tpath = os.path.join(ORIG, '_Original', 'Texture2D', os.path.basename(sp)[:-6] + '.png')
        if not os.path.exists(tpath):
            print('  missing texture file for', sp)
            continue
        name = os.path.basename(sp)[:-6]
        dst = os.path.join(TEXDIR, name + '.png')
        open(dst, 'wb').write(open(tpath, 'rb').read())
        ng = hashlib.md5(('beachprops_' + name).encode()).hexdigest()
        meta = re.sub(r'^guid: [0-9a-f]{32}', 'guid: ' + ng, META, flags=re.M)
        meta = re.sub(r'spritePixelsToUnits: [0-9.]+', 'spritePixelsToUnits: ' + ('%g' % ppu), meta)
        open(dst + '.meta', 'w', encoding='utf-8', newline='\n').write(meta)
        tex[g] = dict(guid=ng, ppu=ppu, w=rect.group(1) if rect else '?', h=rect.group(2) if rect else '?', name=name)
        print('  tex %-14s ppu=%g %sx%s' % (name, ppu, tex[g]['w'], tex[g]['h']))

    out = ['%YAML 1.1', '%TAG !u! tag:unity3d.com,2011:']
    root_go, root_tr = 300000000, 300000001
    body = []
    child_ids = []
    for i, d in enumerate(found):
        g, t, srid = 300000010 + i * 4, 300000011 + i * 4, 300000012 + i * 4
        child_ids.append(t)
        nm = d['name'].replace(':', '') + '_%d' % i
        body.append('--- !u!1 &%d' % g)
        body.append('GameObject:')
        body.append('  m_ObjectHideFlags: 0')
        body.append('  m_CorrespondingSourceObject: {fileID: 0}')
        body.append('  m_PrefabInstance: {fileID: 0}')
        body.append('  m_PrefabAsset: {fileID: 0}')
        body.append('  serializedVersion: 6')
        body.append('  m_Component:')
        body.append('  - component: {fileID: %d}' % t)
        body.append('  - component: {fileID: %d}' % srid)
        body.append('  m_Layer: 0')
        body.append('  m_Name: ' + nm)
        body.append('  m_TagString: Untagged')
        body.append('  m_Icon: {fileID: 0}')
        body.append('  m_NavMeshLayer: 0')
        body.append('  m_StaticEditorFlags: 0')
        body.append('  m_IsActive: %d' % (1 if d['active'] == '1' else 0))
        body.append('--- !u!4 &%d' % t)
        body.append('Transform:')
        body.append('  m_ObjectHideFlags: 0')
        body.append('  m_CorrespondingSourceObject: {fileID: 0}')
        body.append('  m_PrefabInstance: {fileID: 0}')
        body.append('  m_PrefabAsset: {fileID: 0}')
        body.append('  m_GameObject: {fileID: %d}' % g)
        body.append('  serializedVersion: 2')
        body.append('  m_LocalRotation: {x: 0, y: 0, z: 0, w: 1}')
        body.append('  m_LocalPosition: {x: %s, y: %s, z: %s}' % tuple(fmt(v) for v in d['pos']))
        body.append('  m_LocalScale: {x: %s, y: %s, z: %s}' % tuple(fmt(v) for v in d['scale']))
        body.append('  m_ConstrainProportionsScale: 0')
        body.append('  m_Children: []')
        body.append('  m_Father: {fileID: %d}' % root_tr)
        body.append('  m_LocalEulerAnglesHint: {x: 0, y: 0, z: 0}')
        tinfo = tex.get(d['sprite'])
        if not tinfo:
            continue
        c = d['color']
        body.append('--- !u!212 &%d' % srid)
        body.append('SpriteRenderer:')
        body.append('  m_ObjectHideFlags: 0')
        body.append('  m_CorrespondingSourceObject: {fileID: 0}')
        body.append('  m_PrefabInstance: {fileID: 0}')
        body.append('  m_PrefabAsset: {fileID: 0}')
        body.append('  m_GameObject: {fileID: %d}' % g)
        body.append('  m_Enabled: 1')
        body.append('  m_CastShadows: 0')
        body.append('  m_ReceiveShadows: 0')
        body.append('  m_DynamicOccludee: 1')
        body.append('  m_StaticShadowCaster: 0')
        body.append('  m_MotionVectors: 1')
        body.append('  m_LightProbeUsage: 1')
        body.append('  m_ReflectionProbeUsage: 1')
        body.append('  m_RayTracingMode: 0')
        body.append('  m_RayTraceProcedural: 0')
        body.append('  m_RenderingLayerMask: 1')
        body.append('  m_RendererPriority: 0')
        body.append('  m_Materials:')
        body.append('  - {fileID: 2100000, guid: %s, type: 2}' % LIT_MAT)
        body.append('  m_StaticBatchInfo:')
        body.append('    firstSubMesh: 0')
        body.append('    subMeshCount: 0')
        body.append('  m_StaticBatchRoot: {fileID: 0}')
        body.append('  m_ProbeAnchor: {fileID: 0}')
        body.append('  m_LightProbeVolumeOverride: {fileID: 0}')
        body.append('  m_ScaleInLightmap: 1')
        body.append('  m_ReceiveGI: 1')
        body.append('  m_PreserveUVs: 0')
        body.append('  m_IgnoreNormalsForChartDetection: 0')
        body.append('  m_ImportantGI: 0')
        body.append('  m_StitchLightmapSeams: 0')
        body.append('  m_SelectedEditorRenderState: 3')
        body.append('  m_MinimumChartSize: 4')
        body.append('  m_AutoUVMaxDistance: 0.5')
        body.append('  m_AutoUVMaxAngle: 89')
        body.append('  m_LightmapParameters: {fileID: 0}')
        body.append('  m_SortingLayerID: 0')
        body.append('  m_SortingLayer: 0')
        body.append('  m_SortingOrder: %d' % d['order'])
        body.append('  m_Sprite: {fileID: 21300000, guid: %s, type: 3}' % tinfo['guid'])
        body.append('  m_Color: {r: %s, g: %s, b: %s, a: %s}' % tuple(fmt(v) for v in c))
        body.append('  m_FlipX: 0')
        body.append('  m_FlipY: 0')
        body.append('  m_DrawMode: 0')
        body.append('  m_Size: {x: 1, y: 1}')
        body.append('  m_AdaptiveModeThreshold: 0.5')
        body.append('  m_SpriteTileMode: 0')
        body.append('  m_WasSpriteAssigned: 1')
        body.append('  m_MaskInteraction: 0')
        body.append('  m_SpriteSortPoint: 0')

    out += body
    out.append('--- !u!1 &%d' % root_go)
    out.append('GameObject:')
    out.append('  m_ObjectHideFlags: 0')
    out.append('  m_CorrespondingSourceObject: {fileID: 0}')
    out.append('  m_PrefabInstance: {fileID: 0}')
    out.append('  m_PrefabAsset: {fileID: 0}')
    out.append('  serializedVersion: 6')
    out.append('  m_Component:')
    out.append('  - component: {fileID: %d}' % root_tr)
    out.append('  m_Layer: 0')
    out.append('  m_Name: BeachForest_Props')
    out.append('  m_TagString: Untagged')
    out.append('  m_Icon: {fileID: 0}')
    out.append('  m_NavMeshLayer: 0')
    out.append('  m_StaticEditorFlags: 0')
    out.append('  m_IsActive: 1')
    out.append('--- !u!4 &%d' % root_tr)
    out.append('Transform:')
    out.append('  m_ObjectHideFlags: 0')
    out.append('  m_CorrespondingSourceObject: {fileID: 0}')
    out.append('  m_PrefabInstance: {fileID: 0}')
    out.append('  m_PrefabAsset: {fileID: 0}')
    out.append('  m_GameObject: {fileID: %d}' % root_go)
    out.append('  serializedVersion: 2')
    out.append('  m_LocalRotation: {x: 0, y: 0, z: 0, w: 1}')
    out.append('  m_LocalPosition: {x: 0, y: 0, z: 0}')
    out.append('  m_LocalScale: {x: 1, y: 1, z: 1}')
    out.append('  m_ConstrainProportionsScale: 0')
    out.append('  m_Children:')
    for cid in child_ids:
        out.append('  - {fileID: %d}' % cid)
    out.append('  m_Father: {fileID: 0}')
    out.append('  m_LocalEulerAnglesHint: {x: 0, y: 0, z: 0}')

    text = '\n'.join(out) + '\n'
    open(PREFAB, 'w', encoding='utf-8', newline='\n').write(text)
    pg = hashlib.md5(b'beachforest_props_v1').hexdigest()
    open(PREFAB + '.meta', 'w', encoding='utf-8', newline='\n').write(PREFAB_META.format(guid=pg))
    print('prefab: %d objects, guid=%s' % (len(child_ids), pg))
    for d in found:
        print('   %-16s pos=(%.1f, %.1f) order=%d scale=(%.2f,%.2f)' % (
            d['name'], d['pos'][0], d['pos'][1], d['order'], d['scale'][0], d['scale'][1]))


if __name__ == '__main__':
    main()
