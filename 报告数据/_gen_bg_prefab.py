# -*- coding: utf-8 -*-
"""Build a background prefab for 'Beach path' from the original BeachForestnew scene.

Copies the original full-size textures, then emits a .prefab with plain
SpriteRenderers (no scripts, no masks) laid out at the original coordinates.
"""
import os, re, hashlib, json

ORIG = r'D:\unity\unityxiangmu\scene\Assets'
SCENE = os.path.join(ORIG, r'_Original\Scenes\__RealScenes\BeachForestnew.unity')
PROJ = r'D:\HE\unity\Git\GITUHUB\vivi'
TEXDIR = os.path.join(PROJ, r'Assets\Art\Textures\背景\BeachForest')
PREFAB = os.path.join(PROJ, r'Assets\Art\GameObject\BeachForest_Background.prefab')

GROUPS = ['Skies', 'Clouds', 'MountainLayer (1)', 'MountainLayer', 'TreeLayer', 'TreeLayer (2)']
GROUP_ORDER_OVERRIDE = {'MountainLayer': -63}
LAYERS = {'Skies': (4061090189, 3), 'Clouds': (4061090189, 3), 'MountainLayer (1)': (2796654987, 4), 'MountainLayer': (2012887761, 5), 'TreeLayer': (2796654987, 4), 'TreeLayer (2)': (2796654987, 4)}
LIT_MAT = 'f5fd9f919d9bd6840b32f5747b12af4d'

SPRITES = {
    '0b108fcfa6ea7fe44b1ffa407b9af9d4': 'Cloud_1',
    '1f51556b84e71244e997ab35a12bfe92': 'Mountain_1',
    '548282d1f00eb5e46b81085f143ef8a5': 'Square_0',
    '847b53e179269d144841d0f965ac4cb9': 'Sky',
    '9c8bac954416f654287a60ec304d8706': 'Mountain_2',
    '9ef91c93acb322c418a800f8ac75f35e': 'Trees_2',
    'c520c8f9108d9e14da1a948300c8a62f': 'Trees_3',
    'dbea06029396f6940a63f73e932d3930': 'Tower',
    'ee24258ae0424af49a89865b557591a5': 'Cloud_2',
    'fb2455713e3fa2642b4085f5254103f5': 'BeachGround',
}

META = '''fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 4096
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 8
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 3
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 4096
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    physicsShape: []
    bones: []
    spriteID: 5e97eb03825dee720800000000000000
    internalID: 0
    vertices: []
    indices: 
    edges: []
    weights: []
    secondaryTextures: []
    nameFileIdTable: {{}}
  mipmapLimitGroupName: 
  pSDRemoveMatte: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
'''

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


def guide(body, name):
    m = re.search(r'^  ' + re.escape(name) + r': \{fileID: -?\d+, guid: ([0-9a-f]{32})', body, re.M)
    return m.group(1) if m else None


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
            m = re.search(r'm_Children:\n((?:  - \{fileID: -?\d+\}\n)+)', body)
            kids = re.findall(r'- \{fileID: (-?\d+)\}', m.group(1)) if m else []
            tr[fid] = dict(go=go, pos=v3(body, 'm_LocalPosition'), scale=v3(body, 'm_LocalScale'),
                           kids=kids, father=f(body, 'm_Father').strip('{} ').split(':')[-1].strip(),
                           active=f(docs[go][1], 'm_IsActive') if go in docs else '1')
        elif cls == '1':
            comps[fid] = [c for c in re.findall(r'component: \{fileID: (-?\d+)\}', body) if c in docs]

    # texture resources
    os.makedirs(TEXDIR, exist_ok=True)
    texguid = {}
    for g, name in SPRITES.items():
        src = os.path.join(ORIG, '_Original', 'Texture2D', name + '.png')
        if not os.path.exists(src):
            print('MISSING TEXTURE', src)
            continue
        dst = os.path.join(TEXDIR, name + '.png')
        open(dst, 'wb').write(open(src, 'rb').read())
        tg = hashlib.md5(('beachforest_bg_' + name).encode()).hexdigest()
        texguid[name] = tg
        open(dst + '.meta', 'w', encoding='utf-8', newline='\n').write(META.format(guid=tg))
    print('textures:', len(texguid))

    nodes = []  # dict(name,pos,scale,sprite_guid,order,color,group,parent)

    def walk(tid, parent):
        t = tr[tid]
        if t['active'] == '0':
            return
        idx = len(nodes)
        node = dict(name=names.get(t['go'], '?'), pos=t['pos'], scale=t['scale'], sprite=None,
                    order=None, color=[1, 1, 1, 1], group=None, parent=parent)
        for c in comps.get(t['go'], []):
            ccls, cbody = docs[c]
            if ccls == '212':
                node['sprite'] = guide(cbody, 'm_Sprite')
                node['order'] = int(float(f(cbody, 'm_SortingOrder', '0') or 0))
                node['color'] = col(cbody)
            elif ccls == '210':
                node['group'] = int(float(f(cbody, 'm_SortingOrder', '0') or 0))
        if node['sprite'] and node['sprite'] not in SPRITES:
            node['sprite'] = None
        nodes.append(node)
        for k in t['kids']:
            if k in tr:
                walk(k, idx)

    for tid, t in tr.items():
        if t['father'] in ('0', '') and names.get(t['go']) in GROUPS:
            walk(tid, None)
    for n in nodes:
        if n['group'] is not None and n['name'] in GROUP_ORDER_OVERRIDE:
            n['group'] = GROUP_ORDER_OVERRIDE[n['name']]

    def group_of(idx):
        while nodes[idx]['parent'] is not None:
            idx = nodes[idx]['parent']
        return nodes[idx]['name']
    for i, n in enumerate(nodes):
        n['layer'] = LAYERS.get(group_of(i), (0, 0))

    # 云朵沿关卡重复，保证任何位置抬头都能看到云
    groups = {n['name']: i for i, n in enumerate(nodes) if n['parent'] is None}
    ci = groups.get('Clouds')
    if ci is not None:
        kids = [n for n in nodes if n['parent'] == ci]
        extra = []
        for k in range(1, 15):
            for n in kids:
                m = dict(n)
                m['pos'] = [n['pos'][0] + k * 62.0, n['pos'][1] + (k % 3) * 1.4, n['pos'][2]]
                m['parent'] = ci
                m['layer'] = n.get('layer', (0, 0))
                extra.append(m)
        nodes.extend(extra)
        print('clouds extended by', len(extra))

    # build prefab
    out = ['%YAML 1.1', '%TAG !u! tag:unity3d.com,2011:']
    root_go, root_tr = 100000000, 100000001
    # root node
    root_children = [i for i, n in enumerate(nodes) if n['parent'] is None]
    ids = {}

    def goid(i):
        return 200000000 + i * 4

    for i, n in enumerate(nodes):
        g, t = goid(i), goid(i) + 1
        child_ids = [goid(j) + 1 for j in range(len(nodes)) if nodes[j]['parent'] == i]
        comp_lines = ['  - component: {fileID: %d}' % t]
        if n['sprite']:
            comp_lines.append('  - component: {fileID: %d}' % (goid(i) + 2))
        if n['group'] is not None:
            comp_lines.append('  - component: {fileID: %d}' % (goid(i) + 3))
        out.append('--- !u!1 &%d' % g)
        out.append('GameObject:')
        out.append('  m_ObjectHideFlags: 0')
        out.append('  m_CorrespondingSourceObject: {fileID: 0}')
        out.append('  m_PrefabInstance: {fileID: 0}')
        out.append('  m_PrefabAsset: {fileID: 0}')
        out.append('  serializedVersion: 6')
        out.append('  m_Component:')
        out.extend(comp_lines)
        out.append('  m_Layer: 0')
        out.append('  m_Name: ' + n['name'].replace(':', ''))
        out.append('  m_TagString: Untagged')
        out.append('  m_Icon: {fileID: 0}')
        out.append('  m_NavMeshLayer: 0')
        out.append('  m_StaticEditorFlags: 0')
        out.append('  m_IsActive: 1')
        out.append('--- !u!4 &%d' % t)
        out.append('Transform:')
        out.append('  m_ObjectHideFlags: 0')
        out.append('  m_CorrespondingSourceObject: {fileID: 0}')
        out.append('  m_PrefabInstance: {fileID: 0}')
        out.append('  m_PrefabAsset: {fileID: 0}')
        out.append('  m_GameObject: {fileID: %d}' % g)
        out.append('  serializedVersion: 2')
        out.append('  m_LocalRotation: {x: 0, y: 0, z: 0, w: 1}')
        out.append('  m_LocalPosition: {x: %s, y: %s, z: %s}' % tuple(fmt(v) for v in n['pos']))
        out.append('  m_LocalScale: {x: %s, y: %s, z: %s}' % tuple(fmt(v) for v in n['scale']))
        out.append('  m_ConstrainProportionsScale: 0')
        if child_ids:
            out.append('  m_Children:')
            for cid in child_ids:
                out.append('  - {fileID: %d}' % cid)
        else:
            out.append('  m_Children: []')
        if n['parent'] is None:
            out.append('  m_Father: {fileID: %d}' % root_tr)
        else:
            out.append('  m_Father: {fileID: %d}' % (goid(n['parent']) + 1))
        out.append('  m_LocalEulerAnglesHint: {x: 0, y: 0, z: 0}')
        if n['sprite']:
            tg = texguid[SPRITES[n['sprite']]]
            c = n['color']
            out.append('--- !u!212 &%d' % (goid(i) + 2))
            out.append('SpriteRenderer:')
            out.append('  m_ObjectHideFlags: 0')
            out.append('  m_CorrespondingSourceObject: {fileID: 0}')
            out.append('  m_PrefabInstance: {fileID: 0}')
            out.append('  m_PrefabAsset: {fileID: 0}')
            out.append('  m_GameObject: {fileID: %d}' % g)
            out.append('  m_Enabled: 1')
            out.append('  m_CastShadows: 0')
            out.append('  m_ReceiveShadows: 0')
            out.append('  m_DynamicOccludee: 1')
            out.append('  m_StaticShadowCaster: 0')
            out.append('  m_MotionVectors: 1')
            out.append('  m_LightProbeUsage: 1')
            out.append('  m_ReflectionProbeUsage: 1')
            out.append('  m_RayTracingMode: 0')
            out.append('  m_RayTraceProcedural: 0')
            out.append('  m_RenderingLayerMask: 1')
            out.append('  m_RendererPriority: 0')
            out.append('  m_Materials:')
            out.append('  - {fileID: 2100000, guid: %s, type: 2}' % LIT_MAT)
            out.append('  m_StaticBatchInfo:')
            out.append('    firstSubMesh: 0')
            out.append('    subMeshCount: 0')
            out.append('  m_StaticBatchRoot: {fileID: 0}')
            out.append('  m_ProbeAnchor: {fileID: 0}')
            out.append('  m_LightProbeVolumeOverride: {fileID: 0}')
            out.append('  m_ScaleInLightmap: 1')
            out.append('  m_ReceiveGI: 1')
            out.append('  m_PreserveUVs: 0')
            out.append('  m_IgnoreNormalsForChartDetection: 0')
            out.append('  m_ImportantGI: 0')
            out.append('  m_StitchLightmapSeams: 0')
            out.append('  m_SelectedEditorRenderState: 3')
            out.append('  m_MinimumChartSize: 4')
            out.append('  m_AutoUVMaxDistance: 0.5')
            out.append('  m_AutoUVMaxAngle: 89')
            out.append('  m_LightmapParameters: {fileID: 0}')
            lid = n.get('layer', (0, 0))
            out.append('  m_SortingLayerID: %d' % lid[0])
            out.append('  m_SortingLayer: %d' % lid[1])
            out.append('  m_SortingOrder: %d' % (n['order'] or 0))
            out.append('  m_Sprite: {fileID: 21300000, guid: %s, type: 3}' % tg)
            out.append('  m_Color: {r: %s, g: %s, b: %s, a: %s}' % tuple(fmt(v) for v in c))
            out.append('  m_FlipX: 0')
            out.append('  m_FlipY: 0')
            out.append('  m_DrawMode: 0')
            out.append('  m_Size: {x: 1, y: 1}')
            out.append('  m_AdaptiveModeThreshold: 0.5')
            out.append('  m_SpriteTileMode: 0')
            out.append('  m_WasSpriteAssigned: 1')
            out.append('  m_MaskInteraction: 0')
            out.append('  m_SpriteSortPoint: 0')
        if n['group'] is not None:
            out.append('--- !u!210 &%d' % (goid(i) + 3))
            out.append('SortingGroup:')
            out.append('  m_ObjectHideFlags: 0')
            out.append('  m_CorrespondingSourceObject: {fileID: 0}')
            out.append('  m_PrefabInstance: {fileID: 0}')
            out.append('  m_PrefabAsset: {fileID: 0}')
            out.append('  m_GameObject: {fileID: %d}' % g)
            out.append('  m_Enabled: 1')
            lid = n.get('layer', (0, 0))
            out.append('  m_SortingLayerID: %d' % lid[0])
            out.append('  m_SortingLayer: %d' % lid[1])
            out.append('  m_SortingOrder: %d' % n['group'])

    # root GameObject holding the groups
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
    out.append('  m_Name: BeachForest_Background')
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
    for j in root_children:
        out.append('  - {fileID: %d}' % (goid(j) + 1))
    out.append('  m_Father: {fileID: 0}')
    out.append('  m_LocalEulerAnglesHint: {x: 0, y: 0, z: 0}')

    text = '\n'.join(out) + '\n'
    pg = hashlib.md5(b'beachforest_bg_prefab_v1').hexdigest()
    open(PREFAB, 'w', encoding='utf-8', newline='\n').write(text)
    open(PREFAB + '.meta', 'w', encoding='utf-8', newline='\n').write(PREFAB_META.format(guid=pg))
    print('prefab nodes=%d  sprites=%d  bytes=%d  guid=%s' % (
        len(nodes), sum(1 for n in nodes if n['sprite']), len(text), pg))


if __name__ == '__main__':
    main()
