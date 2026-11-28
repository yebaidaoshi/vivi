# -*- coding: utf-8 -*-
"""分析 Backup 目录：有无被外部引用"""
import os, re, collections

A = r'D:\HE\unity\Git\GITUHUB\vivi\Assets'
B = os.path.join(A, 'Backup')

# 1) Backup 下的 guid -> 路径
backup_guids = {}
for root, dirs, files in os.walk(B):
    for f in files:
        if not f.endswith('.meta'):
            continue
        p = os.path.join(root, f)
        try:
            head = open(p, encoding='utf-8', errors='replace').read(200)
        except Exception:
            continue
        m = re.search(r'guid: ([0-9a-f]{32})', head)
        if m:
            backup_guids[m.group(1)] = p[:-5]

# 2) 外部文件里引用到的 guid
use_ext = ('.unity', '.prefab', '.asset', '.mat', '.controller', '.anim',
           '.overrideController', '.playable', '.renderTexture', '.spriteatlas')
refs = collections.defaultdict(list)
scanned = 0
for root, dirs, files in os.walk(A):
    if os.path.normpath(root).startswith(os.path.normpath(B)):
        continue
    for f in files:
        if not f.lower().endswith(use_ext):
            continue
        p = os.path.join(root, f)
        scanned += 1
        try:
            txt = open(p, encoding='utf-8', errors='replace').read()
        except Exception:
            continue
        for g in set(re.findall(r'guid: ([0-9a-f]{32})', txt)):
            if g in backup_guids:
                refs[g].append(p)

print('Backup 资产数:', len(backup_guids))
print('扫描外部文件:', scanned)
print('被引用的 Backup 资产:', len(refs))
for g, users in list(refs.items())[:15]:
    print('  ', os.path.basename(backup_guids[g]), '<-', [os.path.relpath(u, A) for u in users[:3]])

# 3) 目录构成
for d in sorted(os.listdir(B)):
    p = os.path.join(B, d)
    if not os.path.isdir(p):
        continue
    n = 0
    size = 0
    for root, dirs, files in os.walk(p):
        for f in files:
            if f.endswith('.meta'):
                continue
            n += 1
            size += os.path.getsize(os.path.join(root, f))
    print('%-16s %5d 个文件  %6.1f MB' % (d, n, size / 1048576))
