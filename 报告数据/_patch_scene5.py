import re
SCENE = r"D:\HE\unity\Git\GITUHUB\vivi\Assets\Scenes\Game content\Chapter One\Act two\Beach path.unity"
PLAYER = "410ab7aa62c7b96409d710d3ca655c4e"
ROOT_TR = "5394063471216622440"
txt = open(SCENE, encoding="utf-8").read()
idx = txt.find("m_SourcePrefab: {fileID: 100100000, guid: " + PLAYER)
start = txt.rfind("PrefabInstance:", 0, idx)
end = txt.find("\n--- !u!", idx)
block = txt[start:end]
new_mods = ("    m_Modifications:\n"
            "    - target: {fileID: %s, guid: %s, type: 3}\n"
            "      propertyPath: m_LocalPosition.x\n"
            "      value: 8.6\n"
            "      objectReference: {fileID: 0}\n"
            "    - target: {fileID: %s, guid: %s, type: 3}\n"
            "      propertyPath: m_LocalPosition.y\n"
            "      value: -9.3\n"
            "      objectReference: {fileID: 0}\n"
            "    m_RemovedComponents: []\n") % (ROOT_TR, PLAYER, ROOT_TR, PLAYER)
block2 = re.sub(r"    m_Modifications:\n(?:.*\n)*?    m_RemovedComponents: \[\]\n", new_mods, block, count=1)
txt = txt[:start] + block2 + txt[end:]
open(SCENE, "w", encoding="utf-8", newline="\n").write(txt)
print("mods replaced:", block2 != block)
