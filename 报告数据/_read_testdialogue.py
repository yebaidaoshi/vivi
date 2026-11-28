# -*- coding: utf-8 -*-
"""从 forest.unity 里读出 TestDialogue 上 InGameDialogue 的序列化参数"""
import re, os

A = r'D:\HE\unity\Git\GITUHUB\vivi\Assets'
scene = os.path.join(A, 'Scenes', 'Game content', 'beta version', 'forest.unity')
script_meta = os.path.join(A, 'Scripts', 'Player', 'Dialogue', 'InGameDialogue.cs.meta')

guid = re.search(r'guid: ([0-9a-f]{32})', open(script_meta, encoding='utf-8', errors='replace').read(200)).group(1)
print('InGameDialogue guid:', guid)

txt = open(scene, encoding='utf-8', errors='replace').read()
parts = re.split(r'(?m)^--- !u!', txt)
blocks = {}
for p in parts[1:]:
    m = re.match(r'(\d+) &(-?\d+)\n', p)
    if m:
        blocks[m.group(2)] = (m.group(1), p)

names = {}
for fid, (cls, body) in blocks.items():
    if cls == '1':
        nm = re.search(r'\n  m_Name: (.*)', body)
        if nm:
            names[fid] = nm.group(1).strip()

target_go = None
for fid, nm in names.items():
    if nm == 'TestDialogue':
        target_go = fid
        break
print('TestDialogue GO id:', target_go)

found = None
for fid, (cls, body) in blocks.items():
    if cls != '114':
        continue
    if guid not in body:
        continue
    g = re.search(r'm_GameObject: \{fileID: (-?\d+)\}', body)
    if g and g.group(1) == target_go:
        found = body
        break

if not found:
    print('没找到 TestDialogue 上的 InGameDialogue 组件')
    # 退而求其次：打印所有含该 guid 的组件所属物体名
    for fid, (cls, body) in blocks.items():
        if cls == '114' and guid in body:
            g = re.search(r'm_GameObject: \{fileID: (-?\d+)\}', body)
            print('  ->', names.get(g.group(1)) if g else '?')
else:
    print('\n===== 序列化参数 =====')
    for line in found.split('\n'):
        if re.match(r'^  \w+:', line) and 'm_ObjectHideFlags' not in line and 'm_CorrespondingSourceObject' not in line \
           and 'm_PrefabInstance' not in line and 'm_PrefabAsset' not in line and 'm_GameObject' not in line \
           and 'm_Enabled' not in line and 'm_EditorHideFlags' not in line and 'm_Script' not in line \
           and 'm_EditorClassIdentifier' not in line:
            print(line.rstrip())
