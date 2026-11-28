# -*- coding: utf-8 -*-
import os, re

f = r'D:\HE\unity\Git\GITUHUB\vivi\Assets\Scenes\Game content\Chapter One\Act One\beach\Cutscene_Stage.unity'
txt = open(f, encoding='utf-8', errors='replace').read()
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

# 找 DialogueManager 组件
dm = None
for fid, (cls, body) in blocks.items():
    if cls == '114' and 'dialogueRoot:' in body:
        dm = body
        break
if not dm:
    print('没找到 DialogueManager 组件')
    raise SystemExit

go = re.search(r'm_GameObject: \{fileID: (-?\d+)\}', dm).group(1)
print('DialogueManager 挂在:', names.get(go))

def ref(field):
    m = re.search(field + r': \{fileID: (-?\d+)', dm)
    return m.group(1) if m else None

for fld in ('dialogueRoot', 'speakerNameText', 'dialogueText', 'continueHint', 'clickCatcher', 'dialogueCanvasGroup', 'dimBackgroundSprite'):
    fid = ref(fld)
    if not fid or fid == '0':
        print('  %-20s = (空)' % fld)
        continue
    b = blocks.get(fid)
    if not b:
        print('  %-20s -> id %s 未找到' % (fld, fid))
        continue
    cls, body = b
    g = re.search(r'm_GameObject: \{fileID: (-?\d+)\}', body)
    print('  %-20s = %s  (class %s, GO=%s)' % (fld, names.get(g.group(1)) if g else '?', cls, g.group(1) if g else '?'))

# 打印 dialogueRoot 那个 GameObject 的子树 + Image 精灵
root = ref('dialogueRoot')
root_go = None
if root and root in blocks:
    g = re.search(r'm_GameObject: \{fileID: (-?\d+)\}', blocks[root][1])
    root_go = g.group(1) if g else None

if root_go:
    # 父子关系
    parent = {}
    for fid, (cls, body) in blocks.items():
        if cls in ('4', '224'):
            go2 = re.search(r'm_GameObject: \{fileID: (-?\d+)\}', body)
            fa = re.search(r'm_Father: \{fileID: (-?\d+)\}', body)
            if go2 and fa:
                parent[go2.group(1)] = fa.group(1)

    # transform id -> gameobject
    def children(go_id):
        out = []
        for fid, (cls, body) in blocks.items():
            if cls in ('4', '224'):
                g = re.search(r'm_GameObject: \{fileID: (-?\d+)\}', body)
                fa = re.search(r'm_Father: \{fileID: (-?\d+)\}', body)
                if g and fa and fa.group(1) in parent:
                    pass
        return out

    print('\n=== descendant images under dialogueRoot ===')
    # 建 transform 树
    tf_father = {}
    tf_go = {}
    for fid, (cls, body) in blocks.items():
        if cls in ('4', '224'):
            g = re.search(r'm_GameObject: \{fileID: (-?\d+)\}', body)
            fa = re.search(r'm_Father: \{fileID: (-?\d+)\}', body)
            if g:
                tf_go[fid] = g.group(1)
            if fa:
                tf_father[fid] = fa.group(1)

    # 自底向上求某个 go 的根
    def root_of(go_id):
        cur = go_id
        for _ in range(30):
            tf = next((t for t, gg in tf_go.items() if gg == cur), None)
            if tf is None:
                return cur
            fa = tf_father.get(tf)
            if not fa or fa == '0':
                return cur
            cur = tf_go.get(fa, cur)
        return cur

    for fid, (cls, body) in blocks.items():
        if cls != '114':
            continue
        sp = re.search(r'm_Sprite: \{fileID: (-?\d+), guid: (\w+)', body)
        if not sp:
            continue
        g = re.search(r'm_GameObject: \{fileID: (-?\d+)\}', body)
        if not g:
            continue
        if root_of(g.group(1)) != root_go:
            continue
        nm = names.get(g.group(1), '?')
        img = re.search(r'm_Type: (\d+)', body)
        print('  Image %-24s sprite guid=%s type=%s' % (nm, sp.group(2), img.group(1) if img else '?'))
