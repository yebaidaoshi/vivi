import re
SCENE = r"D:\HE\unity\Git\GITUHUB\vivi\Assets\Scenes\Game content\Chapter One\Act two\Beach path.unity"
txt = open(SCENE, encoding="utf-8").read()
# 1) player prefab instance position overrides -> (8.6, -9.3)
PLAYER = "410ab7aa62c7b96409d710d3ca655c4e"
def patch_mod(txt, guid, px, py):
    # find the PrefabInstance block for this guid
    idx = txt.find("m_SourcePrefab: {fileID: 100100000, guid: " + guid)
    if idx < 0: return txt, False
    start = txt.rfind("PrefabInstance:", 0, idx)
    end = txt.find("\n--- !u!", idx)
    block = txt[start:end]
    block2 = re.sub(r"(propertyPath: m_LocalPosition\.x\n      value: )[-0-9.]+", r"\g<1>" + str(px), block)
    block2 = re.sub(r"(propertyPath: m_LocalPosition\.y\n      value: )[-0-9.]+", r"\g<1>" + str(py), block2)
    return txt[:start] + block2 + txt[end:], block2 != block
txt, ok1 = patch_mod(txt, PLAYER, 8.6, -9.3)
# 2) Main Camera position
m = re.search(r"m_Name: Main Camera", txt)
if m:
    seg_start = txt.rfind("--- !u!1 &", 0, m.start())
    seg_end = txt.find("\n--- !u!", m.end())
    seg = txt[seg_start:seg_end]
    for fm in re.finditer(r"component: \{fileID: (-?\d+)\}", seg):
        fid = fm.group(1)
        tm = re.search(r"--- !u!4 &" + fid + r"\n(.*?)(?=\n--- !u!|\Z)", txt, re.S)
        if tm:
            old = tm.group(0)
            new = re.sub(r"m_LocalPosition: \{x: [^,]+, y: [^,]+, z: [^}]+\}",
                         "m_LocalPosition: {x: 20.58, y: -2.3, z: -10}", old, count=1)
            txt = txt.replace(old, new)
            ok1 = ok1 or (old != new)
            break
open(SCENE, "w", encoding="utf-8", newline="\n").write(txt)
print("player overrides patched:", ok1)
