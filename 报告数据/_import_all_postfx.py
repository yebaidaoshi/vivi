# -*- coding: utf-8 -*-
"""把原作全部 VolumeProfile（56 个）批量导成工程里的滤镜库：Assets/Resources/PostFX/Library/*.asset

不用指定场景 —— 这是「滤镜库」，用来对比/挑选；选好之后按 §11.5 的方式挂到某个场景。

用法：
    python _import_all_postfx.py                # 全部导入
    python _import_all_postfx.py --list         # 只列出会导入什么
    python _import_all_postfx.py --only Forest1,Beach,NightForest   # 只导几个
"""
import os, re, sys, hashlib, argparse

EXP = r'D:\HE\youxi\Veivei\wenjian\AssetRipper.GUI jiebao\vivi\ExportedProject\Assets\MonoBehaviour'
PROJ = r'D:\HE\unity\Git\GITUHUB\vivi'
OUT_DIR = os.path.join(PROJ, 'Assets', 'Resources', 'PostFX', 'Library')

PROFILE_GUID = '57c9a3e5193e26c4b968cc86e528416d'   # 原作 VolumeProfile 脚本
URP_OVERRIDES = os.path.join(PROJ, 'Library', 'PackageCache',
                             'com.unity.render-pipelines.universal@14.0.12', 'Runtime', 'Overrides')
CORE_PROFILE_META = os.path.join(PROJ, 'Library', 'PackageCache',
                                 'com.unity.render-pipelines.core@14.0.12', 'Runtime', 'Volume',
                                 'VolumeProfile.cs.meta')


def read_guid(path):
    m = re.search(r'^guid: ([0-9a-f]{32})', open(path, encoding='utf-8', errors='replace').read(300), re.M)
    return m.group(1) if m else None


def component_guid_map():
    out = {}
    for f in os.listdir(URP_OVERRIDES):
        if f.endswith('.cs.meta'):
            g = read_guid(os.path.join(URP_OVERRIDES, f))
            if g:
                out[f[:-8]] = g
    return out


def asset_index():
    idx = {}
    for f in os.listdir(EXP):
        if f.endswith('.meta'):
            g = read_guid(os.path.join(EXP, f))
            if g:
                idx[g] = f[:-5]
    return idx


def profile_components(profile_path):
    text = open(profile_path, encoding='utf-8', errors='replace').read()
    m = re.search(r'components:\n((?:  - .*\n)+)', text)
    if not m:
        return []
    out = []
    for line in m.group(1).splitlines():
        g = re.search(r'guid: ([0-9a-f]{32})', line)
        if g:
            out.append(g.group(1))
    return out


def component_body(asset_path):
    text = open(asset_path, encoding='utf-8', errors='replace').read()
    name = re.search(r'^\s*m_Name: (.+)$', text, re.M)
    name = name.group(1).strip() if name else '?'
    m = re.search(r'^\s*m_EditorClassIdentifier:\s*$', text, re.M)
    body = text[m.end():].lstrip('\n') if m else ''
    return name, body


HEAD = """%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!114 &{fid}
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

PROFILE = """--- !u!114 &11400000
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
  components:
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


def stable_guid(name):
    return hashlib.md5(('vivi.postfx.library/' + name).encode('utf-8')).hexdigest()


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--list', action='store_true')
    ap.add_argument('--only', default=None)
    args = ap.parse_args()

    cg = component_guid_map()
    idx = asset_index()
    profile_guid = read_guid(CORE_PROFILE_META)

    profiles = []
    for f in sorted(os.listdir(EXP)):
        if not f.endswith('.asset'):
            continue
        p = os.path.join(EXP, f)
        if PROFILE_GUID not in open(p, encoding='utf-8', errors='replace').read():
            continue
        profiles.append(os.path.splitext(f)[0])

    if args.only:
        want = set(x.strip() for x in args.only.split(','))
        profiles = [p for p in profiles if p in want]

    if args.list:
        print('\n'.join(profiles))
        print('共', len(profiles), '个')
        return

    os.makedirs(OUT_DIR, exist_ok=True)
    made, skipped = [], []
    for name in profiles:
        comps = []
        for cg_guid in profile_components(os.path.join(EXP, name + '.asset')):
            cname = idx.get(cg_guid)
            if not cname:
                continue
            tname, body = component_body(os.path.join(EXP, cname))
            our = cg.get(tname)
            if not our:
                skipped.append((name, tname))
                continue
            comps.append((tname, our, body))

        out = ''
        fids = []
        for i, (tname, our, body) in enumerate(comps):
            fid = -3240000000000200000 - i
            fids.append(fid)
            out += HEAD.format(fid=fid, guid=our, name=tname) + body
        out += PROFILE.format(guid=profile_guid, name=name)
        for fid in fids:
            out += '  - {fileID: %d}\n' % fid

        safe = re.sub(r'[^0-9A-Za-z_\- ]', '_', name)
        path = os.path.join(OUT_DIR, safe + '.asset')
        open(path, 'w', encoding='utf-8', newline='\n').write(out)
        open(path + '.meta', 'w', encoding='utf-8', newline='\n').write(META.format(guid=stable_guid(name)))
        made.append((safe, len(comps)))

    print('导入 %d 个滤镜到 %s' % (len(made), OUT_DIR))
    for n, c in made:
        print('  %-28s %d 个组件' % (n, c))
    if skipped:
        print('跳过不认识的组件：', skipped)


if __name__ == '__main__':
    main()
