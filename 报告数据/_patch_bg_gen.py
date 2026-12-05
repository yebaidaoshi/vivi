p = "_gen_bg_prefab.py"
s = open(p, encoding="utf-8").read()
anchor = """    for i, n in enumerate(nodes):
        n['layer'] = LAYERS.get(group_of(i), (0, 0))
"""
add = anchor + """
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
"""
assert anchor in s
s = s.replace(anchor, add)
open(p, "w", encoding="utf-8", newline="\n").write(s)
print("generator patched")
