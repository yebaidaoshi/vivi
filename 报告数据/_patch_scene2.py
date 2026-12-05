import re, sys
SCENE = r"D:\HE\unity\Git\GITUHUB\vivi\Assets\Scenes\Game content\Chapter One\Act two\Beach path.unity"
PROPS_GUID = "fbf4c06fb45783ba1c1b96e5bf4854cd"
txt = open(SCENE, encoding="utf-8").read()
heads = list(re.finditer(r"^--- !u!(\d+) &(-?\d+)[^\n]*\n", txt, re.M))
docs = {}
for i, m in enumerate(heads):
    s = m.end(); e = heads[i+1].start() if i+1 < len(heads) else len(txt)
    docs[m.group(2)] = [m.group(1), txt[s:e]]
def f(body, name):
    m = re.search(r"^  " + re.escape(name) + r": (.*)$", body, re.M)
    return m.group(1).strip() if m else ""
def setf(body, name, val):
    return re.sub(r"^  " + re.escape(name) + r": .*$", "  " + name + ": " + val, body, count=1, flags=re.M)
changed = []
for fid, (cls, body) in docs.items():
    if cls != "1":
        continue
    nm = f(body, "m_Name")
    if nm not in ("GroundArt", "GroundCollider"):
        continue
    comps = re.findall(r"component: \{fileID: (-?\d+)\}", body)
    for c in comps:
        if c not in docs:
            continue
        ccls, cb = docs[c]
        if ccls == "4":
            if nm == "GroundArt":
                cb = setf(cb, "m_LocalScale", "{x: 2.5, y: 2.5, z: 1}")
            else:
                cb = re.sub(r"(m_LocalPosition: \{x: [^,]+, y: )[-0-9.]+", r"\g<1>-12.85", cb)
            docs[c][1] = cb; changed.append(nm + " transform")
        elif ccls == "212":
            cb = re.sub(r"m_Size: \{x: [0-9.eE]+, y: [0-9.eE]+\}", "m_Size: {x: 360, y: 10.28}", cb, count=1)
            docs[c][1] = cb; changed.append(nm + " sprite size")
        elif ccls == "61":
            cb = re.sub(r"m_Size: \{x: [0-9.eE]+, y: [0-9.eE]+\}", "m_Size: {x: %s, y: %s}" % (("360", "10.28") if nm == "GroundArt" else ("900", "25.7")), cb, count=1)
            docs[c][1] = cb; changed.append(nm + " box size")

# strip props prefab overrides
for fid, (cls, body) in docs.items():
    if cls == "1001" and PROPS_GUID in body:
        new = re.sub(r"    m_Modifications:\n(?:.*\n)*?    m_RemovedComponents:", "    m_Modifications: []\n    m_RemovedComponents:", body)
        docs[fid][1] = new
        changed.append("props overrides cleared")
out = []
for m in heads:
    fid = m.group(2)
    out.append(m.group(0))
    out.append(docs[fid][1])
open(SCENE, "w", encoding="utf-8", newline="\n").write("".join(out))
print("changed:", changed)

