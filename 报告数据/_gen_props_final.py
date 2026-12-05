# -*- coding: utf-8 -*-
"""Rebuild BeachForest_Props.prefab: 1 flower bed + 1 beach rock + 2 animated butterflies."""
import os, re, hashlib

PROJ = r'D:\HE\unity\Git\GITUHUB\vivi'
PROPS = os.path.join(PROJ, r'Assets\Art\Textures\背景\BeachForest\Props')
PREFAB = os.path.join(PROJ, r'Assets\Art\GameObject\BeachForest_Props.prefab')
LIT_MAT = 'f5fd9f919d9bd6840b32f5747b12af4d'
BUTTERFLY_SCRIPT = '7c3d1a4e9b2f4d84af6e5c1b8d7e2f03'
META_TEMPLATE = os.path.join(PROJ, r'Assets\Art\Textures\背景\BeachForest\Sky.png.meta')
PREFAB_META = '''fileFormatVersion: 2
guid: {guid}
PrefabImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
'''

# name, png, x, y, scale, order, script?
ENTRIES = [
    ('Flowers', 'Flowers 1', 212.9, -4.63, 2.0, -25, False),
    ('BeachRock', 'BeachRock', 97.41, -2.66, 3.0, -30, False),
    ('Butterfly_A', 'Butterfly_0', 209.04, -1.77, 2.0, 5, True),
    ('Butterfly_B', 'Butterfly_0', 220.03, 0.0, 2.0, 5, True),
]


def fmt(x):
    s = ('%.4f' % x).rstrip('0').rstrip('.')
    return '0' if s in ('', '-0') else s


def ensure_meta(png_name):
    guid = hashlib.md5(('beachprops_' + png_name).encode()).hexdigest()
    tpl = open(META_TEMPLATE, encoding='utf-8').read()
    tpl = re.sub(r'^guid: [0-9a-f]{32}', 'guid: ' + guid, tpl, count=1, flags=re.M)
    tpl = re.sub(r'spritePixelsToUnits: [0-9.]+', 'spritePixelsToUnits: 100', tpl)
    open(os.path.join(PROPS, png_name + '.png.meta'), 'w', encoding='utf-8', newline='\n').write(tpl)
    return guid


def main():
    guids = {}
    frame_guids = []
    for i in range(5):
        key = 'Butterfly_%d' % i
        guids[key] = ensure_meta(key)
        frame_guids.append(guids[key])
    for _, png, *_ in ENTRIES:
        if png not in guids:
            guids[png] = ensure_meta(png)

    out = ['%YAML 1.1', '%TAG !u! tag:unity3d.com,2011:']
    root_go, root_tr = 300000000, 300000001
    child_trs = []
    for i, (name, png, x, y, s, order, has_script) in enumerate(ENTRIES):
        g, t, srid, mid = 300000010 + i * 8, 300000011 + i * 8, 300000012 + i * 8, 300000013 + i * 8
        child_trs.append(t)
        comps = ['  - component: {fileID: %d}' % t, '  - component: {fileID: %d}' % srid]
        if has_script:
            comps.append('  - component: {fileID: %d}' % mid)
        out += ['--- !u!1 &%d' % g, 'GameObject:']
        out += ['  m_ObjectHideFlags: 0', '  m_CorrespondingSourceObject: {fileID: 0}',
                '  m_PrefabInstance: {fileID: 0}', '  m_PrefabAsset: {fileID: 0}',
                '  serializedVersion: 6', '  m_Component:']
        out += comps
        out += ['  m_Layer: 0', '  m_Name: ' + name, '  m_TagString: Untagged',
                '  m_Icon: {fileID: 0}', '  m_NavMeshLayer: 0', '  m_StaticEditorFlags: 0',
                '  m_IsActive: 1']
        out += ['--- !u!4 &%d' % t, 'Transform:']
        out += ['  m_ObjectHideFlags: 0', '  m_CorrespondingSourceObject: {fileID: 0}',
                '  m_PrefabInstance: {fileID: 0}', '  m_PrefabAsset: {fileID: 0}',
                '  m_GameObject: {fileID: %d}' % g, '  serializedVersion: 2',
                '  m_LocalRotation: {x: 0, y: 0, z: 0, w: 1}',
                '  m_LocalPosition: {x: %s, y: %s, z: 0}' % (fmt(x), fmt(y)),
                '  m_LocalScale: {x: %s, y: %s, z: 1}' % (fmt(s), fmt(s)),
                '  m_ConstrainProportionsScale: 0', '  m_Children: []',
                '  m_Father: {fileID: %d}' % root_tr,
                '  m_LocalEulerAnglesHint: {x: 0, y: 0, z: 0}']
        out += ['--- !u!212 &%d' % srid, 'SpriteRenderer:']
        out += ['  m_ObjectHideFlags: 0', '  m_CorrespondingSourceObject: {fileID: 0}',
                '  m_PrefabInstance: {fileID: 0}', '  m_PrefabAsset: {fileID: 0}',
                '  m_GameObject: {fileID: %d}' % g, '  m_Enabled: 1',
                '  m_CastShadows: 0', '  m_ReceiveShadows: 0', '  m_DynamicOccludee: 1',
                '  m_StaticShadowCaster: 0', '  m_MotionVectors: 1', '  m_LightProbeUsage: 1',
                '  m_ReflectionProbeUsage: 1', '  m_RayTracingMode: 0', '  m_RayTraceProcedural: 0',
                '  m_RenderingLayerMask: 1', '  m_RendererPriority: 0', '  m_Materials:',
                '  - {fileID: 2100000, guid: %s, type: 2}' % LIT_MAT,
                '  m_StaticBatchInfo:', '    firstSubMesh: 0', '    subMeshCount: 0',
                '  m_StaticBatchRoot: {fileID: 0}', '  m_ProbeAnchor: {fileID: 0}',
                '  m_LightProbeVolumeOverride: {fileID: 0}', '  m_ScaleInLightmap: 1',
                '  m_ReceiveGI: 1', '  m_PreserveUVs: 0', '  m_IgnoreNormalsForChartDetection: 0',
                '  m_ImportantGI: 0', '  m_StitchLightmapSeams: 0', '  m_SelectedEditorRenderState: 3',
                '  m_MinimumChartSize: 4', '  m_AutoUVMaxDistance: 0.5', '  m_AutoUVMaxAngle: 89',
                '  m_LightmapParameters: {fileID: 0}', '  m_SortingLayerID: 0', '  m_SortingLayer: 0',
                '  m_SortingOrder: %d' % order,
                '  m_Sprite: {fileID: 21300000, guid: %s, type: 3}' % guids[png],
                '  m_Color: {r: 1, g: 1, b: 1, a: 1}',
                '  m_FlipX: 0', '  m_FlipY: 0', '  m_DrawMode: 0', '  m_Size: {x: 1, y: 1}',
                '  m_AdaptiveModeThreshold: 0.5', '  m_SpriteTileMode: 0', '  m_WasSpriteAssigned: 1',
                '  m_MaskInteraction: 0', '  m_SpriteSortPoint: 0']
        if has_script:
            out += ['--- !u!114 &%d' % mid, 'MonoBehaviour:']
            out += ['  m_ObjectHideFlags: 0', '  m_CorrespondingSourceObject: {fileID: 0}',
                    '  m_PrefabInstance: {fileID: 0}', '  m_PrefabAsset: {fileID: 0}',
                    '  m_GameObject: {fileID: %d}' % g, '  m_Enabled: 1', '  m_EditorHideFlags: 0',
                    '  m_Script: {fileID: 11500000, guid: %s, type: 3}' % BUTTERFLY_SCRIPT,
                    '  m_Name: ', '  m_EditorClassIdentifier: ',
                    '  frames:'] + ['  - {fileID: 21300000, guid: %s, type: 3}' % g for g in frame_guids] + [
                    '  fps: 9', '  spriteFacesRight: 0', '  swaySpeed: 0.25', '  swayRadius: 2.5', '  riseAmount: 0.8']
    out += ['--- !u!1 &%d' % root_go, 'GameObject:']
    out += ['  m_ObjectHideFlags: 0', '  m_CorrespondingSourceObject: {fileID: 0}',
            '  m_PrefabInstance: {fileID: 0}', '  m_PrefabAsset: {fileID: 0}',
            '  serializedVersion: 6', '  m_Component:', '  - component: {fileID: %d}' % root_tr,
            '  m_Layer: 0', '  m_Name: BeachForest_Props', '  m_TagString: Untagged',
            '  m_Icon: {fileID: 0}', '  m_NavMeshLayer: 0', '  m_StaticEditorFlags: 0',
            '  m_IsActive: 1']
    out += ['--- !u!4 &%d' % root_tr, 'Transform:']
    out += ['  m_ObjectHideFlags: 0', '  m_CorrespondingSourceObject: {fileID: 0}',
            '  m_PrefabInstance: {fileID: 0}', '  m_PrefabAsset: {fileID: 0}',
            '  m_GameObject: {fileID: %d}' % root_go, '  serializedVersion: 2',
            '  m_LocalRotation: {x: 0, y: 0, z: 0, w: 1}',
            '  m_LocalPosition: {x: 0, y: 0, z: 0}',
            '  m_LocalScale: {x: 1, y: 1, z: 1}', '  m_ConstrainProportionsScale: 0',
            '  m_Children:']
    for t in child_trs:
        out.append('  - {fileID: %d}' % t)
    out += ['  m_Father: {fileID: 0}', '  m_LocalEulerAnglesHint: {x: 0, y: 0, z: 0}']

    open(PREFAB, 'w', encoding='utf-8', newline='\n').write('\n'.join(out) + '\n')
    pg = hashlib.md5(b'beachforest_props_v1').hexdigest()
    open(PREFAB + '.meta', 'w', encoding='utf-8', newline='\n').write(PREFAB_META.format(guid=pg))
    print('props rebuilt: %d entries, guid=%s' % (len(ENTRIES), pg))
    for e in ENTRIES:
        print('   %-12s %-12s (%.2f, %.2f) x%.2f order=%d script=%s' % (e[0], e[1], e[2], e[3], e[4], e[5], e[6]))


if __name__ == '__main__':
    main()
