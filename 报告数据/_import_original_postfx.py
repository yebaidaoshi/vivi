# -*- coding: utf-8 -*-
"""把原作某个场景的 VolumeProfile 导成本工程的 `Resources/PostFX/<目标场景名>.asset`。

原作是「每个场景 1~7 个 Global Volume 叠着」，本工程是「每个场景一个 profile」，
所以默认会把这个场景用到的所有 profile 合成一份（排除 MENU —— 菜单压暗已经由 PauseMenu 单独处理）。

用法：
    python _import_original_postfx.py <原作场景名> <目标场景名> [--profile NAME] [--keep-menu]

    --profile NAME   只导这一个 profile（不合并）
    --keep-menu      连 MENU 一起合（一般不要）

例：
    python _import_original_postfx.py NewForest1 forest            # NewForest1 的 4 个森林 profile 合成一份
    python _import_original_postfx.py NewForest1 forest --profile Forest1   # 只导 Forest1

输出里会打印「场景 -> 每个 Volume 的 guid -> profile 资产 -> 组件」的对应关系，方便核对。
"""
import os, re, sys, argparse

EXP = r'D:\HE\youxi\Veivei\wenjian\AssetRipper.GUI jiebao\vivi\ExportedProject\Assets'
MONO = os.path.join(EXP, 'MonoBehaviour')
SCENES = os.path.join(EXP, 'Scenes')
PROJ = r'D:\HE\unity\Git\GITUHUB\vivi'

PROFILE_META = os.path.join(PROJ, 'Library', 'PackageCache', 'com.unity.render-pipelines.core@14.0.12',
                            'Runtime', 'Volume', 'VolumeProfile.cs.meta')
URP_OVERRIDES = os.path.join(PROJ, 'Library', 'PackageCache', 'com.unity.render-pipelines.universal@14.0.12',
                             'Runtime', 'Overrides')


def read_guid(meta_path):
    m = re.search(r'^guid: ([0-9a-f]{32})', open(meta_path, encoding='utf-8', errors='replace').read(300), re.M)
    return m.group(1) if m else None


def build_component_guid_map():
    """Bloom / Vignette / ... -> 本工程 URP 14 里的脚本 guid"""
    out = {}
    for f in os.listdir(URP_OVERRIDES):
        if f.endswith('.cs.meta'):
            g = read_guid(os.path.join(URP_OVERRIDES, f))
            if g:
                out[f[:-8]] = g
    return out


def build_asset_index():
    idx = {}
    for f in os.listdir(MONO):
        if not f.endswith('.meta'):
            continue
        g = read_guid(os.path.join(MONO, f))
        if g:
            idx[g] = f[:-5]
    return idx


def find_scene(name):
    for dirpath, _, files in os.walk(SCENES):
        if name + '.unity' in files:
            return os.path.join(dirpath, name + '.unity')
    raise SystemExit('找不到原作场景: ' + name)


def scene_volumes(path):
    """返回 [(priority, profile_guid, profile_name)]，按 priority 升序"""
    text = open(path, encoding='utf-8', errors='replace').read()
    out = []
    for m in re.finditer(r'^--- !u!114 &(-?\d+)\nMonoBehaviour:\n(.*?)(?=^--- |\Z)', text, re.M | re.S):
        body = m.group(2)
        if 'sharedProfile:' not in body:
            continue
        sp = re.search(r'sharedProfile: \{fileID: -?\d+, guid: ([0-9a-f]{32})', body)
        if not sp:
            continue
        pr = re.search(r'^\s*priority:\s*(-?[\d.]+)', body, re.M)
        out.append((float(pr.group(1)) if pr else 0.0, sp.group(1)))
    out.sort(key=lambda x: x[0])
    return out


def profile_components(profile_path):
    text = open(profile_path, encoding='utf-8', errors='replace').read()
    blocks = re.search(r'components:\n((?:  - .*\n)+)', text)
    comps = []
    if blocks:
        for line in blocks.group(1).splitlines():
            g = re.search(r'guid: ([0-9a-f]{32})', line)
            if g:
                comps.append(g.group(1))
    return comps


def component_body(asset_path):
    """返回 (type_name, 从 active: 开始的参数块)"""
    text = open(asset_path, encoding='utf-8', errors='replace').read()
    name = re.search(r'^\s*m_Name: (.+)$', text, re.M)
    name = name.group(1).strip() if name else '?'
    m = re.search(r'^\s*m_EditorClassIdentifier:\s*$', text, re.M)
    if not m:
        return name, ''
    body = text[m.end():]
    return name, body.lstrip('\n')


TEMPLATE_HEAD = """%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
"""

COMP_HEAD = """--- !u!114 &{fid}
MonoBehaviour:
  m_ObjectHideFlags: 3
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: 0}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {guid}, type: 3}}
  m_Name: {name}
  m_EditorClassIdentifier: 
"""

PROFILE_HEAD = """--- !u!114 &11400000
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: 0}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {guid}, type: 3}}
  m_Name: {name}
  m_EditorClassIdentifier: 
"""

META = """fileFormatVersion: 2
guid: {asset_guid}
NativeFormatImporter:
  externalObjects: {{}}
  mainObjectFileID: 11400000
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('original')
    ap.add_argument('target')
    ap.add_argument('--profile', default=None)
    ap.add_argument('--keep-menu', action='store_true')
    ap.add_argument('--out', default=None)
    args = ap.parse_args()

    comp_guids = build_component_guid_map()
    idx = build_asset_index()
    scene = find_scene(args.original)

    volumes = scene_volumes(scene)
    print('场景      :', scene)
    order = []
    for pr, g in volumes:
        name = idx.get(g, '??')
        p = os.path.join(MONO, name)
        comps = []
        if os.path.exists(p):
            comps = [idx.get(cg, cg) for cg in profile_components(p)]
        print('  Volume priority=%-6.2f guid=%s -> %-22s 组件: %s' % (pr, g, name, ', '.join(c[:-6] for c in comps)))
        order.append((name, p, comps))

    # 选哪些 profile
    if args.profile:
        chosen = [x for x in order if x[0] == args.profile + '.asset']
        if not chosen:
            raise SystemExit('这个场景里没有 profile: ' + args.profile)
    else:
        chosen = [x for x in order if args.keep_menu or x[0] != 'MENU.asset']

    # 合并：后处理的 volume(priority 高的) 覆盖前面的同类型组件
    merged = {}   # type_name -> (our_guid, body)
    for (pname, ppath, comps) in chosen:
        for cname in comps:
            cpath = os.path.join(MONO, cname)
            if not os.path.exists(cpath):
                continue
            tname, body = component_body(cpath)
            our = comp_guids.get(tname)
            if not our:
                print('  ! 跳过不认识的组件:', tname, '(', cname, ')')
                continue
            if tname in merged:
                # 同类型组件在多个 profile 里都出现：保留先出现的（场景里通常是主 profile），
                # 后面那些多半是复制出来的同一个副本。
                continue
            merged[tname] = (our, body, pname)

    out = TEMPLATE_HEAD
    fids = []
    docs = []
    for i, (tname, (our, body, pname)) in enumerate(sorted(merged.items())):
        fid = -3240000000000100000 - i
        fids.append(fid)
        docs.append(COMP_HEAD.format(fid=fid, guid=our, name=tname) + body)
    out += ''.join(docs)
    out += PROFILE_HEAD.format(guid=read_guid(PROFILE_META), name=args.target)
    out += '  components:\n'
    for fid in fids:
        out += '  - {fileID: %d}\n' % fid

    outp = args.out or os.path.join(PROJ, 'Assets', 'Resources', 'PostFX', args.target + '.asset')
    os.makedirs(os.path.dirname(outp), exist_ok=True)
    open(outp, 'w', encoding='utf-8', newline='\n').write(out)
    print('合并来源  :', ', '.join(x[0] for x in chosen))
    print('组件      :', ', '.join(sorted(merged.keys())))
    print('输出      :', outp)


if __name__ == '__main__':
    main()

