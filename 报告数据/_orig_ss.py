import re,sys,os
sys.path.insert(0,r"D:\HE\unity\Git\GITUHUB\vivi\报告数据")
from _gen_props_prefab import load,f
docs=load(r"D:\unity\unityxiangmu\scene\Assets\_Original\Scenes\__RealScenes\BeachForestnew.unity")
names={fid:f(b,"m_Name") for fid,(c,b) in docs.items() if c=="1"}
for go,nm in names.items():
    if nm!="Ground": continue
    for c in re.findall(r"component: \{fileID: (-?\d+)\}",docs[go][1]):
        if c not in docs: continue
        cl,cb=docs[c]
        if cl=="114" and "SpriteShapeController" in cb or (cl=="114" and "m_FillTexture" in cb):
            keep=["m_SpriteShape","m_FillTexture","m_AngleThreshold","m_CornerMode","m_GenerateColliders","m_IsConvex","m_ConvexAngle","m_FillPixelsPerUnit","m_Offset","m_Height","m_DetailQuality","m_ColliderOffset","m_ColliderDetailOffset"]
            print("=== SpriteShapeController fields of Ground")
            for line in cb.splitlines():
                s=line.strip()
                if any(s.startswith(k+":") for k in keep): print("   ",s)
            spl=re.findall(r"- position: \{x: ([-0-9.eE]+), y: ([-0-9.eE]+), z: ([-0-9.eE]+)\}\n\s+leftTangent[^\n]*\n\s+rightTangent[^\n]*\n\s+mode: (\d+)",cb)
            sprites=re.findall(r"spriteIndex: (\d+)",cb)
            print("    control points:",len(sprites),"indices:",sorted(set(sprites)))
