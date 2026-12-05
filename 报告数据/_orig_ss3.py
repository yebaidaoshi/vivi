import re,sys
sys.path.insert(0,r"D:\HE\unity\Git\GITUHUB\vivi\报告数据")
from _gen_props_prefab import load,f
docs=load(r"D:\unity\unityxiangmu\scene\Assets\_Original\Scenes\__RealScenes\BeachForestnew.unity")
names={fid:f(b,"m_Name") for fid,(c,b) in docs.items() if c=="1"}
for go,nm in names.items():
    if nm!="Ground": continue
    for c in re.findall(r"component: \{fileID: (-?\d+)\}",docs[go][1]):
        if c in docs and docs[c][0]=="114" and "m_Spline" in docs[c][1]:
            b=docs[c][1]
            for k in ("m_SpriteShape","m_FillTexture","m_GenerateColliders","m_ColliderOffset","m_FillPixelsPerUnit","m_Offset","m_DetailQuality","m_AngleThreshold","m_IsConvex"):
                m=re.search(r"^  "+k+r": (.*)$",b,re.M)
                if m: print("%-22s %s"%(k,m.group(1)))
            break
    break
