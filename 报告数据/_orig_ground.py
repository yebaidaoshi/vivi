import re,sys,os
sys.path.insert(0,r"D:\HE\unity\Git\GITUHUB\vivi\报告数据")
from _gen_props_prefab import load,f,v3
ORIG=r"D:\unity\unityxiangmu\scene\Assets\_Original\Scenes\__RealScenes\BeachForestnew.unity"
docs=load(ORIG)
names={fid:f(b,"m_Name") for fid,(c,b) in docs.items() if c=="1"}
# transform map: go -> (pos,rot,scale,father)
tr={}
for fid,(c,b) in docs.items():
    if c in ("4","224"):
        go=f(b,"m_GameObject").strip("{} ").split(":")[-1].strip()
        tr[fid]=dict(go=go,pos=v3(b,"m_LocalPosition"),scale=v3(b,"m_LocalScale"),
                     father=f(b,"m_Father").strip("{} ").split(":")[-1].strip())
tid_of={}
for tid,t in tr.items(): tid_of.setdefault(t["go"],tid)
def wpos(go):
    p=[0.0,0.0,0.0]; cur=go
    for _ in range(30):
        if cur not in tid_of: break
        tid=tid_of[cur]; t=tr[tid]
        p=[p[i]+t["pos"][i] for i in range(3)]
        fa=t["father"]
        if fa in ("0","") or fa not in tr: break
        cur=tr[fa]["go"]
    return p
for go,nm in names.items():
    if nm in ("Ground","NarrowGround"):
        print("GO",nm,"local",tr[tid_of[go]]["pos"],"world",[round(x,2) for x in wpos(go)])
        for c in re.findall(r"component: \{fileID: (-?\d+)\}",docs[go][1]):
            if c in docs and docs[c][0]=="114" and "m_Spline" in docs[c][1]:
                b=docs[c][1]
                pts=re.findall(r"- position: \{x: ([-0-9.eE]+), y: ([-0-9.eE]+), z: ([-0-9.eE]+)\}",b)
                hs=re.findall(r"height: ([-0-9.eE]+)",b)
                print("  spline points:",len(pts))
                xs=[float(p[0]) for p in pts]; ys=[float(p[1]) for p in pts]
                print("  local x %.1f..%.1f  y %.1f..%.1f  heights %s"%(min(xs),max(xs),min(ys),max(ys),hs[:3]))
                w=wpos(go)
                print("  world x %.1f..%.1f  y %.1f..%.1f"%(min(xs)+w[0],max(xs)+w[0],min(ys)+w[1],max(ys)+w[1]))
