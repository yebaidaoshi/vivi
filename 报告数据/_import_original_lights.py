# -*- coding: utf-8 -*-
"""把原作某个场景里的 Light2D 布置，导出成本工程的「场景灯光配置」资产。

用法：
    python _import_original_lights.py <原作场景名> <目标场景名> [选项]

    <原作场景名>  例如 NewForest1 / Beach / Village3（在 ExportedProject/Assets/Scenes 下按文件名找）
    <目标场景名>  生成的资产名 = Resources/Lighting/<目标场景名>.asset（要等于工程里场景的名字）

选项：
    --xscale S --xoffset O   把原作 X 坐标线性映射到工程坐标：x' = x * S + O
    --yscale S --yoffset O   同上，Y
    --keep-global            保留原作全局光的强度（默认会用它，但会乘 1.0）
    --default-radius R       没有点光半径的灯（Freeform/Sprite）用这个半径，默认 25
    --out PATH               直接指定输出路径

例：
    # 原样搬（坐标不动）
    python _import_original_lights.py NewForest1 forest_original

    # 把原作 2764 宽的走廊压到本工程 -30~970 的范围（缩放 0.36，Y 压到地面附近）
    python _import_original_lights.py NewForest1 forest_original --xscale 0.36 --xoffset 0.5 --yscale 0.1 --yoffset -3
"""
import os, re, sys, argparse

EXP = r'D:\HE\youxi\Veivei\wenjian\AssetRipper.GUI jiebao\vivi\ExportedProject\Assets'
SCENES = os.path.join(EXP, 'Scenes')
PROJ = r'D:\HE\unity\Git\GITUHUB\vivi'
PROFILE_SCRIPT_GUID = 'c1a7e5d90b3f4c2a8e6d1f4b7a9c0e23'

DOC_RE = re.compile(r'^--- !u!(\d+) &(-?\d+).*?$', re.M)


def split_docs(text):
    ms = list(DOC_RE.finditer(text))
    for i, m in enumerate(ms):
        s = m.start()
        e = ms[i + 1].start() if i + 1 < len(ms) else len(text)
        yield int(m.group(1)), m.group(2), text[s:e]


def get(doc, key):
    m = re.search(r'^\s*%s:\s*(.+?)\s*$' % re.escape(key), doc, re.M)
    return m.group(1) if m else None


def fnum(doc, key, default=0.0):
    v = get(doc, key)
    return float(v) if v is not None else default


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


def find_scene(name):
    for dirpath, _, files in os.walk(SCENES):
        for f in files:
            if f == name + '.unity':
                return os.path.join(dirpath, f)
    raise SystemExit('找不到原作场景: ' + name)


def load_lights(path):
    text = open(path, encoding='utf-8', errors='replace').read()
    tr, tr_go, gos = {}, {}, {}
    lights = []
    for cls, fid, doc in split_docs(text):
        if cls == 1:
            n = get(doc, 'm_Name')
            gos[fid] = (n or '').strip('"')
        elif cls == 4:
            tr[fid] = dict(go=fileid(doc, 'm_GameObject'), father=fileid(doc, 'm_Father'),
                           pos=vec(doc, 'm_LocalPosition'))
        elif cls == 114 and 'm_LightType:' in doc:
            lights.append(doc)

    tr_of_go = {v['go']: k for k, v in tr.items() if v['go']}

    def world(trid):
        x = y = z = 0.0
        seen = set()
        cur = trid
        while cur and cur in tr and cur not in seen:
            seen.add(cur)
            p = tr[cur]['pos']
            x += p[0]; y += p[1]
            z += p[2] if len(p) > 2 else 0.0
            cur = tr[cur]['father']
        return x, y

    out = []
    for doc in lights:
        go = fileid(doc, 'm_GameObject')
        trid = tr_of_go.get(go)
        wx, wy = world(trid) if trid else (0.0, 0.0)
        out.append(dict(
            name=gos.get(go, ''),
            type=int(fnum(doc, 'm_LightType', 3)),
            color=[fnum(doc, 'm_Color', 1.0) if False else 0.0],
            intensity=fnum(doc, 'm_Intensity', 1.0),
            falloff=fnum(doc, 'm_FalloffIntensity', 0.5),
            outerRadius=fnum(doc, 'm_PointLightOuterRadius', 1.0),
            innerRadius=fnum(doc, 'm_PointLightInnerRadius', 0.0),
            outerAngle=fnum(doc, 'm_PointLightOuterAngle', 360.0),
            innerAngle=fnum(doc, 'm_PointLightInnerAngle', 360.0),
            blend=int(fnum(doc, 'm_BlendStyleIndex', 0)),
            x=wx, y=wy,
            rgba=_rgba(doc),
        ))
    return out


def _rgba(doc):
    line = get(doc, 'm_Color')
    if not line:
        return (1.0, 1.0, 1.0)
    nums = [float(x) for x in re.findall(r'-?\d+(?:\.\d+)?', line)]
    return tuple(nums[:3]) if len(nums) >= 3 else (1.0, 1.0, 1.0)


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
  m_Name: {name}
  m_EditorClassIdentifier: 
  overrideGlobalLights: {override_global}
  globalIntensity: {global_int}
  globalColor: {{r: {gc[0]}, g: {gc[1]}, b: {gc[2]}, a: 1}}
  disableGlobalShadows: 1
  lights:
"""


def entry(e, args):
    x = e['x'] * args.xscale + args.xoffset
    y = e['y'] * args.yscale + args.yoffset
    radius = e['outerRadius']
    if e['type'] in (1, 2) or radius <= 1.01:
        radius = args.default_radius
    r, g, b = e['rgba']
    return (
        "  - position: {{x: {x:.3f}, y: {y:.3f}}}\n"
        "    color: {{r: {r:.4f}, g: {g:.4f}, b: {b:.4f}, a: 1}}\n"
        "    intensity: {i:.3f}\n"
        "    radius: {rad:.3f}\n"
        "    innerRadius: {ir:.3f}\n"
        "    falloff: {f:.3f}\n"
        "    blendStyle: {blend}\n"
        "    outerAngle: 360\n"
        "    innerAngle: 360\n"
        "    shadowsEnabled: 0\n"
        "    shadowIntensity: 0\n"
    ).format(x=x, y=y, r=r, g=g, b=b, i=e['intensity'], rad=radius,
             ir=e['innerRadius'], f=e['falloff'], blend=e['blend'] if e['blend'] <= 3 else 0)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('original')
    ap.add_argument('target')
    ap.add_argument('--xscale', type=float, default=1.0)
    ap.add_argument('--xoffset', type=float, default=0.0)
    ap.add_argument('--yscale', type=float, default=1.0)
    ap.add_argument('--yoffset', type=float, default=0.0)
    ap.add_argument('--default-radius', type=float, default=25.0)
    ap.add_argument('--out', default=None)
    args = ap.parse_args()

    src = find_scene(args.original)
    lights = load_lights(src)
    globals_ = [l for l in lights if l['type'] == 4]
    others = [l for l in lights if l['type'] != 4]

    if globals_:
        g = max(globals_, key=lambda l: l['intensity'])
        global_int = g['intensity']
        global_rgb = g['rgba']
        override = 1
    else:
        global_int = 0.85
        global_rgb = (1.0, 1.0, 1.0)
        override = 0

    out = TEMPLATE.format(script=PROFILE_SCRIPT_GUID, name=args.target,
                          override_global=override, global_int=global_int, gc=global_rgb)
    for e in others:
        out += entry(e, args)

    outp = args.out or os.path.join(PROJ, 'Assets', 'Resources', 'Lighting', args.target + '.asset')
    os.makedirs(os.path.dirname(outp), exist_ok=True)
    open(outp, 'w', encoding='utf-8', newline='\n').write(out)
    print('源场景 :', src)
    print('灯光   : %d 盏（Global %d，其余 %d）' % (len(lights), len(globals_), len(others)))
    print('全局光 : intensity %.3f  color %s' % (global_int, tuple(round(c, 3) for c in global_rgb)))
    print('坐标   : x\' = %.3f*x + %.3f   y\' = %.3f*y + %.3f' % (args.xscale, args.xoffset, args.yscale, args.yoffset))
    print('输出   :', outp)


if __name__ == '__main__':
    main()
