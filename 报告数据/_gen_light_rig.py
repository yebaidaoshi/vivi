# -*- coding: utf-8 -*-
"""Generate Assets/Resources/Lighting/forest.asset (LightRigProfile) from a design spec.

Edit the SPEC below and re-run to regenerate. Unity picks the asset up on refresh.
"""
import os

PROFILE_SCRIPT_GUID = 'c1a7e5d90b3f4c2a8e6d1f4b7a9c0e23'
OUT_ASSET = r'D:\HE\unity\Git\GITUHUB\vivi\Assets\Resources\Lighting\forest.asset'
OUT_META = OUT_ASSET + '.meta'
ASSET_GUID = 'd3f81a6c24b54e7fa9c0d5e2b8f4a671'

# ---- 设计参数（改这里再跑） ----
GLOBAL_INTENSITY = 0.85
GLOBAL_COLOR = (1.0, 1.0, 1.0)

# 区域光：(x, y, r, g, b, intensity, radius, falloff)
AREA = [
    # 森林入口：暖阳（地面大约 y = -4，光挂在地面上方 8~12）
    (-10, 8, 1.00, 0.90, 0.74, 1.36, 88, 0.05),
    (95, 9, 1.00, 0.88, 0.70, 1.23, 84, 0.06),
    (195, 8, 1.00, 0.84, 0.64, 1.28, 84, 0.06),
    # 密林：偏冷
    (300, 7, 0.80, 0.90, 1.00, 1.06, 80, 0.08),
    (400, 6, 0.68, 0.84, 1.00, 0.94, 80, 0.10),
    (500, 5, 0.60, 0.80, 1.00, 0.85, 82, 0.12),
    (600, 5, 0.60, 0.80, 1.00, 0.94, 82, 0.12),
    (690, 7, 0.74, 0.88, 1.00, 1.06, 80, 0.08),
    # 回程：暖起来
    (780, 8, 1.00, 0.88, 0.72, 1.19, 84, 0.06),
    (860, 8, 1.00, 0.86, 0.68, 1.19, 84, 0.06),
    (930, 9, 1.00, 0.82, 0.60, 1.23, 86, 0.06),
    # 终点：金色
    (1010, 11, 1.00, 0.78, 0.44, 1.15, 82, 0.08),
    (1100, 11, 1.00, 0.78, 0.44, 1.06, 82, 0.08),
]

# 发光小点：(x, y, r, g, b, intensity, radius) —— Additive（1 号混合样式）
GLOW = [
    (384.1, 4.0, 0.45, 1.00, 0.75, 0.28, 7),
    (444.5, 6.5, 0.45, 1.00, 0.75, 0.28, 7),
    (574.1, 5.5, 0.45, 1.00, 0.75, 0.28, 7),
    (677.2, 1.5, 0.45, 1.00, 0.75, 0.24, 7),
    (844.1, 2.5, 0.45, 1.00, 0.75, 0.24, 7),
    (908.6, 2.0, 0.45, 1.00, 0.75, 0.24, 7),
    (968.6, 14.0, 1.00, 0.80, 0.45, 0.45, 26),
    (30.6, 8.0, 0.80, 0.90, 1.00, 0.18, 16),
]

TEMPLATE = """%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!114 &11400000
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: 0}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {script}, type: 3}}
  m_Name: forest
  m_EditorClassIdentifier: 
  overrideGlobalLights: 1
  globalIntensity: {global_int}
  globalColor: {{r: {gc[0]}, g: {gc[1]}, b: {gc[2]}, a: 1}}
  disableGlobalShadows: 1
  lights:
"""

META = """fileFormatVersion: 2
guid: {guid}
NativeFormatImporter:
  externalObjects: {{}}
  mainObjectFileID: 11400000
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


def entry(x, y, r, g, b, intensity, radius, falloff, blend, inner=0.0, shadow=0.0, shadow_on=0):
    return (
        "  - position: {{x: {x}, y: {y}}}\n"
        "    color: {{r: {r}, g: {g}, b: {b}, a: 1}}\n"
        "    intensity: {intensity}\n"
        "    radius: {radius}\n"
        "    innerRadius: {inner}\n"
        "    falloff: {falloff}\n"
        "    blendStyle: {blend}\n"
        "    outerAngle: 360\n"
        "    innerAngle: 360\n"
        "    shadowsEnabled: {shadow_on}\n"
        "    shadowIntensity: {shadow}\n"
    ).format(x=x, y=y, r=r, g=g, b=b, intensity=intensity, radius=radius,
             inner=inner, falloff=falloff, blend=blend, shadow_on=shadow_on, shadow=shadow)


def main():
    os.makedirs(os.path.dirname(OUT_ASSET), exist_ok=True)
    out = TEMPLATE.format(script=PROFILE_SCRIPT_GUID, global_int=GLOBAL_INTENSITY, gc=GLOBAL_COLOR)
    for (x, y, r, g, b, i, rad, fall) in AREA:
        out += entry(x, y, r, g, b, i, rad, fall, blend=0)
    for (x, y, r, g, b, i, rad) in GLOW:
        out += entry(x, y, r, g, b, i, rad, 0.5, blend=1)
    open(OUT_ASSET, 'w', encoding='utf-8', newline='\n').write(out)
    open(OUT_META, 'w', encoding='utf-8', newline='\n').write(META.format(guid=ASSET_GUID))
    print('wrote', OUT_ASSET, len(out), 'chars;  area=%d glow=%d' % (len(AREA), len(GLOW)))


if __name__ == '__main__':
    main()
