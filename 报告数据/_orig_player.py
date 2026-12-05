import re,sys,os
sys.path.insert(0,r"D:\HE\unity\Git\GITUHUB\vivi\报告数据")
from _gen_props_prefab import load,f,v3
ORIG=r"D:\unity\unityxiangmu\scene\Assets"
docs=load(os.path.join(ORIG,r"_Original\Scenes\__RealScenes\BeachForestnew.unity"))
names={fid:f(b,"m_Name") for fid,(c,b) in docs.items() if c=="1"}
tr={}
for fid,(c,b) in docs.items():
    if c in ("4","224"):
        go=f(b,"m_GameObject").strip("{} ").split(":")[-1].strip()
        tr[fid]=dict(go=go,scale=v3(b,"m_LocalScale"),pos=v3(b,"m_LocalPosition"))
TYPES={"61":"BoxCollider2D","62":"CircleCollider2D","70":"Rigidbody2D","4":"T","1":"GO","212":"SR"}
def walk(go,depth=0,limit=[0]):
    if limit[0]>40: return
    limit[0]+=1
    comps=[c for c in re.findall(r"component: \{fileID: (-?\d+)\}",docs[go][1]) if c in docs]
    info=[]
    for c in comps:
        cl,cb=docs[c]
        if cl=="61":
            sz=re.search(r"m_Size: \{x: ([-0-9.eE]+), y: ([-0-9.eE]+)\}",cb)
            off=re.search(r"m_Offset: \{x: ([-0-9.eE]+), y: ([-0-9.eE]+)\}",cb)
            info.append("BOX %s off %s"%(sz.groups() if sz else "?", off.groups() if off else "?"))
        elif cl=="62":
            r=re.search(r"m_Radius: ([-0-9.eE]+)",cb)
            info.append("CIRCLE r=%s"%(r.group(1) if r else "?"))
    # find transform for this go
    sc=None
    for tid,t in tr.items():
        if t["go"]==go: sc=t["scale"]
    print("  "*depth+"%-22s scale=%s %s"%(names.get(go,"?"),sc,", ".join(info)))
    m=re.search(r"m_Children:\n((?:  - \{fileID: -?\d+\}\n)+)",docs[go][1])
    if m:
        for kid in re.findall(r"- \{fileID: (-?\d+)\}",m.group(1)):
            if kid in tr and tr[kid]["go"] in names:
                walk(tr[kid]["go"],depth+1,limit)
for go,nm in names.items():
    if nm=="_HeroineParent":
        walk(go); break

