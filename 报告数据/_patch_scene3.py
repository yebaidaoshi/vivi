import re
SCENE = r"D:\HE\unity\Git\GITUHUB\vivi\Assets\Scenes\Game content\Chapter One\Act two\Beach path.unity"
txt = open(SCENE, encoding="utf-8").read()
m0 = re.match(r"(%YAML[^\n]*\n%TAG[^\n]*\n)", txt)
preamble = m0.group(1) if m0 else "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n"
heads = list(re.finditer(r"^--- !u!(\d+) &(-?\d+)[^\n]*\n", txt, re.M))
docs = {}
for i, m in enumerate(heads):
    s = m.end(); e = heads[i+1].start() if i+1 < len(heads) else len(txt)
    docs[m.group(2)] = [m.group(1), txt[s:e]]
def f(body, name):
    m = re.search(r"^  " + re.escape(name) + r": (.*)$", body, re.M)
    return m.group(1).strip() if m else ""
changed = []
TARGETS = {"GroundArt": (87.1, -36.5), "GroundCollider": (87.1, -36.5)}
for fid, (cls, body) in docs.items():
    if cls != "1":
        continue
    nm = f(body, "m_Name")
    if nm not in TARGETS:
        continue
    px, py = TARGETS[nm]
    for c in re.findall(r"component: \{fileID: (-?\d+)\}", body):
        if c not in docs:
            continue
        ccls, cb = docs[c]
        if ccls == "4":
            cb = re.sub(r"m_LocalPosition: \{x: [^,]+, y: [^,]+, z: [^}]+\}",
                        "m_LocalPosition: {x: %s, y: %s, z: 0}" % (px, py), cb, count=1)
            docs[c][1] = cb
        elif ccls == "61":
            size = (900, 25.7) if nm == "GroundCollider" else (360, 10.28)
            cb = re.sub(r"m_Size: \{x: [0-9.eE]+, y: [0-9.eE]+\}",
                        "m_Size: {x: %s, y: %s}" % size, cb, count=1)
            docs[c][1] = cb
    changed.append(nm)
out = [preamble]
for m in heads:
    out.append(m.group(0))
    out.append(docs[m.group(2)][1])
open(SCENE, "w", encoding="utf-8", newline="\n").write("".join(out))
print("changed:", changed)
