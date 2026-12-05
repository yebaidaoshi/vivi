import re,sys
sys.path.insert(0,r"D:\HE\unity\Git\GITUHUB\vivi\报告数据")
from _gen_props_prefab import load,f
docs=load(r"D:\unity\unityxiangmu\scene\Assets\_Original\Scenes\__RealScenes\BeachForestnew.unity")
names={fid:f(b,"m_Name") for fid,(c,b) in docs.items() if c=="1"}
for go,nm in names.items():
    if nm!="Ground": continue
    for c in re.findall(r"component: \{fileID: (-?\d+)\}",docs[go][1]):
        if c in docs and docs[c][0]=="114" and "m_Spline" in docs[c][1]:
            lines=[l for l in docs[c][1].splitlines() if not l.strip().startswith("- position") and "spriteIndex" not in l and "m_Spline" not in l]
            print("\n".join(lines[:40]))
            break
    break
