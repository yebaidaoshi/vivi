# -*- coding: utf-8 -*-
"""Scan the original export: per-scene Light2D counts, LightingSettings asset, VolumeProfiles."""
import os, re, json, collections

ROOT = r'D:\HE\youxi\Veivei\wenjian\AssetRipper.GUI jiebao\vivi\ExportedProject\Assets'
SCENES = os.path.join(ROOT, 'Scenes')

light_re = re.compile(r'^\s*m_LightType:\s*(\d+)', re.M)
glob_re = re.compile(r'm_LightingSettings:\s*\{fileID: -?\d+, guid: ([0-9a-f]{32})')
vol_re = re.compile(r'sharedProfile:\s*\{fileID: -?\d+, guid: ([0-9a-f]{32})')
# Light2D light types: 0 Parametric, 1 Freeform, 2 Sprite, 3 Point, 4 Global


def main():
    guids = {}
    for dirpath, _, files in os.walk(ROOT):
        for f in files:
            if not f.endswith('.meta'):
                continue
            p = os.path.join(dirpath, f)
            try:
                head = open(p, encoding='utf-8', errors='replace').read(400)
            except OSError:
                continue
            m = re.search(r'^guid: ([0-9a-f]{32})', head, re.M)
            if m:
                guids[m.group(1)] = os.path.relpath(p[:-5], ROOT)

    rows = []
    for dirpath, _, files in os.walk(SCENES):
        for f in files:
            if not f.endswith('.unity'):
                continue
            p = os.path.join(dirpath, f)
            txt = open(p, encoding='utf-8', errors='replace').read()
            types = [int(x) for x in light_re.findall(txt)]
            cnt = collections.Counter(types)
            ls = glob_re.search(txt)
            vols = sorted(set(vol_re.findall(txt)))
            rows.append(dict(
                scene=os.path.relpath(p, SCENES).replace('\\', '/'),
                lights=len(types),
                point=cnt.get(3, 0), freeform=cnt.get(1, 0), sprite=cnt.get(2, 0),
                param=cnt.get(0, 0), glob=cnt.get(4, 0),
                lighting=ls.group(1) if ls else None,
                lighting_asset=guids.get(ls.group(1)) if ls else None,
                volumes=[guids.get(g, g) for g in vols],
            ))

    rows.sort(key=lambda r: r['scene'])
    json.dump(rows, open(r'D:\HE\unity\Git\GITUHUB\vivi\报告数据\_orig_scene_lighting.json', 'w', encoding='utf-8'),
              ensure_ascii=False, indent=1)

    print('scenes with lights:', sum(1 for r in rows if r['lights'] > 0), '/', len(rows))
    uniqls = {r['lighting'] for r in rows}
    print('distinct LightingSettings assets:', len(uniqls))
    print('scenes w/o LightingSettings:', sum(1 for r in rows if not r['lighting']))
    print()
    print('%-42s %5s %5s %5s %5s  %-38s %s' % ('scene', 'lts', 'pt', 'free', 'glob', 'lightingSettings', 'volumes'))
    for r in rows:
        print('%-42s %5d %5d %5d %5d  %-38s %s' % (
            r['scene'][-42:], r['lights'], r['point'], r['freeform'], r['glob'],
            (r['lighting_asset'] or '-')[-38:], ','.join(v.split('/')[-1] for v in r['volumes'])[:60]))


if __name__ == '__main__':
    main()
