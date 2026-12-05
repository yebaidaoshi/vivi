import re,sys,collections
sys.path.insert(0,r"D:\HE\unity\Git\GITUHUB\vivi\报告数据")
from _gen_props_prefab import load,f
docs=load(r"D:\unity\unityxiangmu\scene\Assets\_Original\Scenes\__RealScenes\BeachForestnew.unity")
names={fid:f(b,"m_Name") for fid,(c,b) in docs.items() if c=="1"}
pairs=collections.Counter()
for fid,(cl,b) in docs.items():
    if cl in ("212","212","331"): pass
    if "m_SortingLayerID:" in b:
        p=(f(b,"m_SortingLayerID"),f(b,"m_SortingLayer"))
        pairs[p]+=1
for p,n in pairs.most_common(8): print("layerID=%-14s index=%-4s x%d"%(p[0],p[1],n))
print("--- Ground renderer ---")
for go,nm in names.items():
    if nm!="Ground": continue
    for c in re.findall(r"component: \{fileID: (-?\d+)\}",docs[go][1]):
        if c in docs and "m_SortingLayerID:" in docs[c][1]:
            b=docs[c][1]
            print("class",docs[c][0],"layerID",f(b,"m_SortingLayerID"),"index",f(b,"m_SortingLayer"),"order",f(b,"m_SortingOrder"))
